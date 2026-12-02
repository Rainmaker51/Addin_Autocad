using System;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
namespace FoundationStrip
{
    internal static partial class Cad
    {
        internal static Project MovePlan(Database db,Transaction tx,int expected,V delta,ObjectId[] additional=null)
        {
            var p=Load(db,tx);if(p.Revision!=expected)throw new InvalidOperationException("DWG đã đổi. Đọc lại trước khi di chuyển.");
            if(p.Footings.Count==0)throw new InvalidOperationException("Chưa có mặt bằng móng để di chuyển.");
            if(double.IsNaN(delta.X)||double.IsInfinity(delta.X)||double.IsNaN(delta.Y)||double.IsInfinity(delta.Y))throw new InvalidOperationException("Khoảng dịch không hợp lệ.");
            var verify=Codec.Clone(p);verify.Background.Clear();VerifyExisting(db,tx,verify);
            var transform=Matrix3d.Displacement(new Vector3d(delta.X,delta.Y,0));
            // Block children stay in local coordinates. All separately owned annotations,
            // dimensions, tables and copied axes move in the same transaction.
            if(p.GeometryReference!=null){var block=Resolve(db,tx,p.GeometryReference);if(block==null)throw new InvalidOperationException("Mất block mặt bằng; khôi phục hình trước.");block.UpgradeOpen();block.TransformBy(transform);}
            foreach(var output in p.Outputs){var e=Resolve(db,tx,output.Handle);if(e==null)throw new InvalidOperationException("Thiếu hình mặt bằng #"+output.Handle);if(e.OwnerId==SymbolUtilityServices.GetBlockModelSpaceId(db)){e.UpgradeOpen();e.TransformBy(transform);}}
            var owned=new System.Collections.Generic.HashSet<string>(p.Outputs.Select(o=>o.Handle));owned.Add(p.GeometryReference);var moved=new System.Collections.Generic.HashSet<string>();
            foreach(var id in additional??new ObjectId[0]){var e=tx.GetObject(id,OpenMode.ForRead) as Entity;if(e==null||owned.Contains(e.Handle.ToString()))continue;if(e.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(db))throw new InvalidOperationException("Chỉ chọn đối tượng trực tiếp trong Model.");e.UpgradeOpen();e.TransformBy(transform);moved.Add(e.Handle.ToString());}
            foreach(var b in p.Background.Where(b=>moved.Contains(b.Handle)))b.Signature=Signature(Resolve(db,tx,b.Handle),tx);
            foreach(var b in p.Background.Where(b=>!moved.Contains(b.Handle))){b.A-=delta;b.B-=delta;}
            if(p.Grid!=null&&p.Grid.Sources.Any(b=>moved.Contains(b.Handle))&&p.Grid.Sources.Any(b=>!moved.Contains(b.Handle)))throw new InvalidOperationException("Hệ trục chỉ được chọn một phần. Chọn đủ các đối tượng trục nguồn hoặc bỏ chọn toàn bộ trục để giữ liên kết chính xác.");
            if(p.Grid!=null&&!p.Grid.Sources.Any(b=>moved.Contains(b.Handle)))GridReader.Localize(p.Grid,delta);
            if(p.Grid!=null){foreach(var b in p.Grid.Sources.Where(b=>moved.Contains(b.Handle))){b.A+=delta;b.B+=delta;b.Signature=Signature(Resolve(db,tx,b.Handle),tx);}foreach(var b in p.Grid.ScanReferences.Where(b=>moved.Contains(b.Handle)))b.Signature=Signature(Resolve(db,tx,b.Handle),tx);if(p.Grid.Sources.Any(b=>moved.Contains(b.Handle)))p.Grid.ManagedId=null;}
            p.Origin+=delta;p.Placed=true;p.Revision++;foreach(var output in p.Outputs)RefreshSignature(output,Resolve(db,tx,output.Handle),tx);
            Save(db,tx,p);PlanStore.Sync(db,tx,p);return p;
        }
        internal static Project Reconnect(Database db,Transaction tx,int expected,ObjectId selected)
        {
            var p=Load(db,tx);if(p.Revision!=expected)throw new InvalidOperationException("Đọc lại DWG trước khi kết nối.");var block=tx.GetObject(selected,OpenMode.ForRead) as BlockReference;
            if(block==null||block.Handle.ToString()!=p.GeometryReference||block.BlockTableRecord.Handle.ToString()!=p.GeometryDefinition)throw new InvalidOperationException("Chọn đúng block mặt bằng gốc; không dùng bản COPY.");
            if(Math.Abs(block.Rotation)>.000001||block.ScaleFactors!=new Scale3d(1)||Math.Abs(block.Position.Z)>.001)throw new InvalidOperationException("Chỉ kết nối lại mặt bằng tịnh tiến trên WCS XY, không xoay hoặc đổi tỷ lệ.");
            var next=new V(block.Position.X-p.GeometryAnchor.X,block.Position.Y-p.GeometryAnchor.Y);var delta=next-p.Origin;
            foreach(var group in p.Background.GroupBy(b=>b.Handle)){var e=Resolve(db,tx,group.Key);if(e!=null&&TranslatedSource(e,tx,group.First().Signature,delta)){var signature=Signature(e,tx);foreach(var b in group)b.Signature=signature;}else foreach(var b in group){b.A-=delta;b.B-=delta;}}
            if(p.Grid!=null){
                var groups=p.Grid.Sources.GroupBy(b=>b.Handle).ToList();var translated=groups.Where(g=>{var e=Resolve(db,tx,g.Key);return e!=null&&TranslatedSource(e,tx,g.First().Signature,delta);}).ToList();
                if(translated.Count>0&&translated.Count!=groups.Count)throw new InvalidOperationException("Trục nguồn đã di chuyển không đồng bộ. Quét nhận/cập nhật lại trục trước khi kết nối mặt bằng.");
                foreach(var group in translated){var signature=Signature(Resolve(db,tx,group.Key),tx);foreach(var b in group){b.A+=delta;b.B+=delta;b.Signature=signature;}}
                foreach(var b in p.Grid.ScanReferences){var e=Resolve(db,tx,b.Handle);if(e!=null&&TranslatedSource(e,tx,b.Signature,delta))b.Signature=Signature(e,tx);}
                if(translated.Count>0)p.Grid.ManagedId=null;else GridReader.Localize(p.Grid,delta);
            }
            p.Origin=next;var verify=Codec.Clone(p);verify.Background.Clear();VerifyExisting(db,tx,verify);SyncLabels(db,tx,p);p.Revision++;Save(db,tx,p);PlanStore.Sync(db,tx,p);return p;
        }
        static bool TranslatedSource(Entity entity,Transaction tx,string signature,V delta)
        {
            if(delta.Length<.001||Signature(entity,tx)==signature)return false;
            try{using(var copy=entity.GetTransformedCopy(Matrix3d.Displacement(new Vector3d(-delta.X,-delta.Y,0))))return Signature(copy,tx)==signature;}
            catch(InvalidCastException){return false;}catch(Autodesk.AutoCAD.Runtime.Exception){return false;}
        }
        internal static bool SyncLabels(Database db,Transaction tx,Project p)
        {
            bool changed=false;foreach(var o in p.Outputs.Where(o=>(o.Role=="annotation"||o.Role=="annotation-repeat")&&o.FootingId!=null)){var text=Resolve(db,tx,o.Handle) as DBText;var repeat=o.Role=="annotation-repeat"?p.RepeatLabels.FirstOrDefault(l=>l.Id==o.FootingId):null;var f=p.Footings.FirstOrDefault(f=>f.Id==(repeat?.FootingId??o.FootingId));if(text==null||f==null)continue;var delta=new V(text.Position.X-p.Origin.X,text.Position.Y-p.Origin.Y)-(f.A+f.B)*.5;var offset=new V(delta.Dot(f.Direction),delta.Dot(f.N));if((offset-(repeat?.Offset??f.LabelOffset)).Length>.001){if(repeat==null)f.LabelOffset=offset;else repeat.Offset=offset;changed=true;}}return changed;
        }
        internal static Project SetAnchor(Database db,Transaction tx,int expected,V world)
        {
            var p=Load(db,tx);if(p.Revision!=expected)throw new InvalidOperationException("Đọc lại DWG.");VerifyExisting(db,tx,p);var next=world-p.Origin;var delta=p.GeometryAnchor-next;var block=(BlockReference)Resolve(db,tx,p.GeometryReference);if(block==null)throw new InvalidOperationException("Chưa có block mặt bằng.");var definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);foreach(ObjectId id in definition){var e=(Entity)tx.GetObject(id,OpenMode.ForWrite);e.TransformBy(Matrix3d.Displacement(new Vector3d(delta.X,delta.Y,0)));}foreach(ObjectId id in definition.GetBlockReferenceIds(true,false)){var reference=tx.GetObject(id,OpenMode.ForWrite) as BlockReference;if(reference!=null)reference.Position-=new Vector3d(delta.X,delta.Y,0).TransformBy(reference.BlockTransform);}p.GeometryAnchor=next;p.Revision++;
            foreach(var o in p.Outputs){var entity=Resolve(db,tx,o.Handle);if(entity!=null)RefreshSignature(o,entity,tx);var key=o.GeneratedKey?.Split('|');if(GeometryRole(o.Role)&&key?.Length==5){var ends=key.Skip(3).Select(value=>{var n=value.Split(',').Select(v=>double.Parse(v,System.Globalization.CultureInfo.InvariantCulture)).ToArray();return P(new Point3d(n[0]+delta.X,n[1]+delta.Y,n[2]));}).OrderBy(v=>v,StringComparer.Ordinal);o.GeneratedKey=string.Join("|",key.Take(3).Concat(ends));}}
            Save(db,tx,p);PlanStore.Sync(db,tx,p);return p;
        }
        internal static string ChangedBackground(Database db,Transaction tx,Project p)
        {
            foreach(var b in p.Background.Where(x=>!string.IsNullOrEmpty(x.Handle)).GroupBy(x=>x.Handle).Select(g=>g.First())){var e=Resolve(db,tx,b.Handle);if(e==null||Signature(e,tx)!=b.Signature)return b.Handle;}return null;
        }
    }
}
