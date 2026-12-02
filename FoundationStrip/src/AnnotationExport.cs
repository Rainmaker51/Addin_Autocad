using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
namespace FoundationStrip
{
    internal sealed class AnnotationRequest
    {
        internal Footing Footing;internal Point3d Position;
    }
    internal static class AnnotationExport
    {
        internal static List<AnnotationRequest> ReadPositions(Database db,Transaction tx,Project p,IEnumerable<string> selection)
        {
            var ids=p.ExpandComponents(selection);var result=new List<AnnotationRequest>();
            foreach(var o in p.Outputs.Where(o=>o.Role=="annotation"||o.Role=="annotation-repeat")){
                var repeat=o.Role=="annotation-repeat"?p.RepeatLabels.FirstOrDefault(l=>l.Id==o.FootingId):null;var f=p.Footings.FirstOrDefault(f=>f.Id==(repeat?.FootingId??o.FootingId));if(f==null||!ids.Contains(f.Id))continue;
                var text=Cad.Resolve(db,tx,o.Handle) as DBText;if(text!=null)result.Add(new AnnotationRequest{Footing=f,Position=text.Position});
            }return result;
        }
        internal static string SectionText(Footing f)=>f.PadOnly?N(f.Width)+"x"+N(f.Length):f.BeamOnly?N(f.Section.Beam/10)+"X"+N(f.Section.Height/10):N(f.Width);
        static string N(double n)=>n.ToString("0.###",CultureInfo.InvariantCulture);
        // The annotation stroke follows the text, not the block's short internal line.
        // Extend into the actual member footprint; label spacing must not shorten it.
        internal static Tuple<V,V> Leader(Footing member,V position,double angle,double height,double textStart,double textEnd,V drawingOrigin=default(V))
        {
            var direction=new V(Math.Cos(angle),Math.Sin(angle));var origin=position-direction.Normal()*(height*.6);
            var outline=member.Outline("base").Select(p=>p+drawingOrigin).ToArray();var crossings=new List<double>();
            for(int i=0;i<outline.Length;i++){
                var a=outline[i]-origin;var edge=outline[(i+1)%outline.Length]-outline[i];double denominator=direction.Cross(edge);
                if(Math.Abs(denominator)<1e-9)continue;double t=a.Cross(edge)/denominator,s=a.Cross(direction)/denominator;
                if(s>=-1e-8&&s<=1+1e-8)crossings.Add(t);
            }
            // A label dragged past the member's ends still keeps a straight stroke.
            double target=crossings.Count>1?(crossings.Min()+crossings.Max())*.5:(outline.Aggregate(new V(),(sum,p)=>sum+p)/outline.Length-origin).Dot(direction);
            return Tuple.Create(origin+direction*Math.Min(textStart,target),origin+direction*Math.Max(textEnd,target));
        }
        static Tuple<V,V> Leader(Footing member,AttributeReference display,V drawingOrigin)
        {
            double start,end;using(var text=(DBText)display.Clone()){
                if(text.HasFields)text.RemoveField();text.TransformBy(Matrix3d.Rotation(-display.Rotation,Vector3d.ZAxis,display.Position));
                var bounds=text.GeometricExtents;start=bounds.MinPoint.X-display.Position.X;end=bounds.MaxPoint.X-display.Position.X;
            }
            return Leader(member,new V(display.Position.X,display.Position.Y),display.Rotation,display.Height,start,end,drawingOrigin);
        }
        internal static List<ObjectId> Export(Database target,Project p,List<AnnotationRequest> requests,ObjectId blockLayer,ObjectId leaderLayer)
        {
            if(requests.Count==0)throw new InvalidOperationException("Không có text cấu kiện đang tồn tại trong CAD để xuất. Áp dụng mặt bằng và bật nhãn trước.");
            if(target.TransactionManager.NumberOfActiveTransactions!=0)throw new InvalidOperationException("Kết thúc giao dịch trước khi xuất block ATT.");
            var store=new AnnotationStore(Panel.AnnotationRoot(p));var snapshot=store.Read();if(!string.IsNullOrEmpty(p.AnnotationSettings.LibraryId)&&snapshot.LibraryId!=p.AnnotationSettings.LibraryId)throw new InvalidOperationException("Kho nhãn khác kho đã chọn. Chọn lại kho trong Tài nguyên CAD.");
            var templates=new Dictionary<string,AnnotationTemplate>();foreach(var group in requests.Select(r=>r.Footing.Group).Distinct()){
                p.AnnotationSettings.Templates.TryGetValue(group,out var pin);var id=pin?.Id??store.Latest().Where(t=>!t.Retired&&t.Group==group).OrderBy(t=>t.Code).Select(t=>t.Id).FirstOrDefault();
                if(id==null)throw new InvalidOperationException("Kho chưa có nhãn cho nhóm "+group+". Đăng ký/chọn mẫu trong kho kết cấu.");var t=store.Resolve(id,pin?.Revision);if(t.Group!=group)throw new InvalidOperationException("Mẫu nhãn không đúng nhóm cấu kiện.");templates[group]=t;
            }
            var sources=new Dictionary<string,Database>();var selected=new Dictionary<string,ObjectId>();var cloned=new HashSet<ObjectId>();var visible=new List<ObjectId>();bool keep=false;
            var previous=HostApplicationServices.WorkingDatabase;
            try{
                HostApplicationServices.WorkingDatabase=target;
                foreach(var pair in templates){var db=new Database(false,true);sources[pair.Key]=db;db.ReadDwgFile(store.InRoot(pair.Value.Asset),FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                    var id=AnnotationCad.Reference(db,tx,pair.Value.BlockHandle);var block=tx.GetObject(id,OpenMode.ForRead) as BlockReference;if(block==null)throw new InvalidOperationException("Mất block trong mẫu nhãn.");var definition=(BlockTableRecord)tx.GetObject(block.IsDynamicBlock?block.DynamicBlockTableRecord:block.BlockTableRecord,OpenMode.ForRead);if(definition.Name!=pair.Value.BlockName)throw new InvalidOperationException("Tên block mẫu nhãn đã đổi.");
                    var tags=block.AttributeCollection.Cast<ObjectId>().Select(a=>(AttributeReference)tx.GetObject(a,OpenMode.ForRead)).Select(a=>a.Tag).ToList();foreach(var tag in new[]{"TCK","TD","CD",pair.Value.DisplayTag})if(tags.Count(v=>v==tag)!=1)throw new InvalidOperationException("Mẫu nhãn thiếu/trùng ATT "+tag+".");
                    ResourceNames.Verify(db,tx,target);selected[pair.Key]=id;
                }}
                var placed=new List<Tuple<AnnotationRequest,AnnotationTemplate,ObjectId>>();
                foreach(var request in requests){var group=request.Footing.Group;using(var mapping=new IdMapping()){
                    try{sources[group].WblockCloneObjects(new ObjectIdCollection(new[]{selected[group]}),SymbolUtilityServices.GetBlockModelSpaceId(target),mapping,DuplicateRecordCloning.Ignore,false);}
                    finally{foreach(IdPair item in mapping)if(item.IsCloned)cloned.Add(item.Value);}
                    var id=mapping[selected[group]].Value;visible.Add(id);placed.Add(Tuple.Create(request,templates[group],id));
                }}
                using(var tx=target.TransactionManager.StartTransaction()){
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(target),OpenMode.ForWrite);var batch=Guid.NewGuid().ToString("N");
                    foreach(var item in placed){var request=item.Item1;var spec=item.Item2;var reference=(BlockReference)tx.GetObject(item.Item3,OpenMode.ForWrite);var def=(BlockTableRecord)tx.GetObject(reference.IsDynamicBlock?reference.DynamicBlockTableRecord:reference.BlockTableRecord,OpenMode.ForRead);if(def.Name!=spec.BlockName)throw new InvalidOperationException("Không được đổi tên block ATT khi xuất.");reference.LayerId=blockLayer;
                        var attrs=reference.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForWrite)).ToList();var f=request.Footing;var data=new Dictionary<string,string>{{"TCK",f.Code},{"TD",SectionText(f)},{"CD",N(DetailData.RoundedLength(f.ReportedLength))}};
                        foreach(var pair in data){var a=attrs.Single(v=>v.Tag==pair.Key);if(a.HasFields)a.RemoveField();a.TextString=pair.Value;if(a.IsMTextAttribute)a.UpdateMTextAttribute();}
                        var display=attrs.Single(a=>a.Tag==spec.DisplayTag);double angle=Math.Atan2(f.Direction.Y,f.Direction.X)+(f.Group=="beam"?0:Math.PI/2);while(angle>Math.PI/2+.000001)angle-=Math.PI;while(angle<=-Math.PI/2)angle+=Math.PI;double delta=angle-display.Rotation;
                        var from=display.Position;var transform=Matrix3d.Displacement(request.Position-from)*Matrix3d.Rotation(delta,Vector3d.ZAxis,from);var positions=attrs.ToDictionary(a=>a.ObjectId,a=>a.Position.TransformBy(transform));reference.TransformBy(transform);
                        foreach(var a in attrs){if(a.Position.DistanceTo(positions[a.ObjectId])>.001)a.TransformBy(transform);if(a.Position.DistanceTo(positions[a.ObjectId])>.001)throw new InvalidOperationException("Vị trí ATT sau biến đổi không khớp mẫu.");}
                        DetailCad.Evaluate(target,tx,new[]{reference.ObjectId});reference.RecordGraphicsModified(true);
                        if(f.Group!="beam"){
                            var stroke=Leader(f,display,p.Origin);var a=stroke.Item1;var b=stroke.Item2;
                            var line=new Polyline();line.SetDatabaseDefaults(target);line.LayerId=leaderLayer;line.AddVertexAt(0,new Point2d(a.X,a.Y),0,30,30);line.AddVertexAt(1,new Point2d(b.X,b.Y),0,30,30);line.ConstantWidth=30;model.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);visible.Add(line.ObjectId);
                        }
                        if(reference.ExtensionDictionary.IsNull)reference.CreateExtensionDictionary();var dictionary=(DBDictionary)tx.GetObject(reference.ExtensionDictionary,OpenMode.ForWrite);if(dictionary.Contains("FOUNDATION_NOTE_EXPORT")){tx.GetObject(dictionary.GetAt("FOUNDATION_NOTE_EXPORT"),OpenMode.ForWrite).Erase();dictionary.Remove("FOUNDATION_NOTE_EXPORT");}var record=new Xrecord();dictionary.SetAt("FOUNDATION_NOTE_EXPORT",record);tx.AddNewlyCreatedDBObject(record,true);using(var dataBuffer=new ResultBuffer(new TypedValue(1,Codec.Write(new{Batch=batch,Template=spec.Id,spec.Revision,Code=f.Code,Length=DetailData.RoundedLength(f.ReportedLength),OneWay=true}))))record.Data=dataBuffer;
                    }
                    if(store.Read().Revision!=snapshot.Revision)throw new InvalidOperationException("Kho nhãn vừa đổi trong khi xuất. Đọc lại rồi xuất lại.");foreach(var t in templates.Values)store.Resolve(t.Id,t.Revision);tx.Commit();
                }keep=true;p.AnnotationSettings.Root=store.Root;p.AnnotationSettings.LibraryId=snapshot.LibraryId;foreach(var pair in templates)if(!p.AnnotationSettings.Templates.ContainsKey(pair.Key))p.AnnotationSettings.Templates[pair.Key]=new AnnotationPin{Id=pair.Value.Id};return visible;
            }finally{try{
                foreach(var db in sources.Values)db.Dispose();if(!keep&&cloned.Count>0)using(var tx=target.TransactionManager.StartTransaction()){
                    foreach(var id in visible.Concat(cloned.Reverse()).Distinct()){if(id.IsNull||!id.IsValid||id.IsErased)continue;try{tx.GetObject(id,OpenMode.ForWrite).Erase();}catch(Autodesk.AutoCAD.Runtime.Exception){}}tx.Commit();
                }
            }finally{HostApplicationServices.WorkingDatabase=previous;}}
        }
    }
}
