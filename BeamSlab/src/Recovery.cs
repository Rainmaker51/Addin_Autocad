using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;

namespace BeamSlab
{
    internal static partial class Drawing
    {
        static string RecordText(Xrecord record)
        {
            using(var buffer=record.Data)return string.Concat(buffer.AsArray().Select(v=>v.Value as string));
        }
        internal static string GridId(Entity entity,Transaction tx)
        {
            if(entity.ExtensionDictionary.IsNull)return null;
            var dict=(DBDictionary)tx.GetObject(entity.ExtensionDictionary,OpenMode.ForRead);
            return dict.Contains("QA_AXIS_GRID")?RecordText((Xrecord)tx.GetObject(dict.GetAt("QA_AXIS_GRID"),OpenMode.ForRead)):null;
        }
        static string ManagedRaw(Database db,Transaction tx,string id)
        {
            var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForRead);
            if(!nod.Contains("QA_AXIS_GRIDS"))throw new InvalidOperationException("Không còn lưới Axis.");
            var grids=(DBDictionary)tx.GetObject(nod.GetAt("QA_AXIS_GRIDS"),OpenMode.ForRead);
            if(!grids.Contains(id))throw new InvalidOperationException("Lưới Axis đã bị xóa.");
            return RecordText((Xrecord)tx.GetObject(grids.GetAt(id),OpenMode.ForRead));
        }
        internal static void ReadManaged(Database db,Transaction tx,Plan plan,string id)
        {
            var raw=ManagedRaw(db,tx,id);
            var data=JObject.Parse(raw);
            if((int?)data["SchemaVersion"]!=1 && (int?)data["SchemaVersion"]!=2)
                throw new InvalidOperationException("Schema lưới Axis chưa hỗ trợ.");
            var p=data["Parameters"]??throw new InvalidOperationException("Thiếu thông số lưới.");
            var xs=new List<double>{(double?)data["X"]??0};var ys=new List<double>{(double?)data["Y"]??0};
            foreach(var b in p["XBays"].Values<double>())xs.Add(xs.Last()+b);
            foreach(var b in p["YBays"].Values<double>())ys.Add(ys.Last()+b);
            var axes=new List<Trace>();var names=new List<string>();
            for(int family=0;family<2;family++)
            {
                var labels=p[family==0?"XLabels":"YLabels"].Values<string>().ToArray();
                var positions=family==0?xs:ys;
                if(labels.Length!=positions.Count)throw new InvalidOperationException("Thông số tên trục không khớp.");
                var topology=p["Topology"]?[family==0?"Vertical":"Horizontal"] as JArray;
                for(int i=0;i<labels.Length;i++)
                {
                    Trace route;
                    if(topology!=null && topology.Count==labels.Length)
                    {
                        var t=topology[i];
                        route=new Trace{A=new Point(xs[0]+(double)t["X1"],ys[0]+(double)t["Y1"]),
                            B=new Point(xs[0]+(double)t["X2"],ys[0]+(double)t["Y2"])};
                    }
                    else route=family==0?new Trace{A=new Point(xs[i],ys[0]),B=new Point(xs[i],ys.Last())}:
                        new Trace{A=new Point(xs[0],ys[i]),B=new Point(xs.Last(),ys[i])};
                    axes.Add(route);names.Add(labels[i]);
                }
            }
            var handles=new List<string>();
            var actual=new List<Trace>();
            foreach(var prop in (data["Members"] as JObject)?.Properties()??Enumerable.Empty<JProperty>())
            {
                var oid=Resolve(db,prop.Name);
                if(oid.IsNull || !(tx.GetObject(oid,OpenMode.ForRead) is Entity entity))continue;
                var lines=Curves(entity,Matrix3d.Identity).Where(t=>!t.IsArc).Where(t=>axes.Any(a=>
                    Math.Abs(Vector.CrossProduct(t.A-a.A,a.B-a.A))/Math.Max(.001,(a.B-a.A).Length)<.01 &&
                    Math.Abs(Vector.CrossProduct(t.B-a.A,a.B-a.A))/Math.Max(.001,(a.B-a.A).Length)<.01)).ToArray();
                if(lines.Length==0)continue;actual.AddRange(lines);handles.Add(prop.Name);
            }
            var matched=new List<Trace>();var matchedNames=new List<string>();
            for(int i=0;i<axes.Count;i++)
            {
                var a=axes[i];var u=a.B-a.A;u.Normalize();
                var ranges=actual.Where(t=>Math.Abs(Vector.CrossProduct(t.A-a.A,u))<.01 &&
                    Math.Abs(Vector.CrossProduct(t.B-a.A,u))<.01).Select(t=>
                    new[]{Vector.Multiply(t.A-a.A,u),Vector.Multiply(t.B-a.A,u)}).Select(r=>(Start:r.Min(),End:r.Max())).OrderBy(r=>r.Start).ToArray();
                if(ranges.Length==0)throw new InvalidOperationException("Trục nguồn thiếu nét. Cập nhật Axis hoặc quét nhận lại.");
                double end=ranges[0].End;
                foreach(var r in ranges.Skip(1)){if(r.Start>end+.01)throw new InvalidOperationException("Trục nguồn có đoạn hở.");end=Math.Max(end,r.End);}
                matched.Add(new Trace{A=a.A+u*ranges[0].Start,B=a.A+u*end});matchedNames.Add(names[i]);
            }
            FoundationStrip.AxisGridRecognition.Read(matched.Select(a=>new FoundationStrip.AxisSegment(a.A.X,a.A.Y,a.B.X,a.B.Y)));
            foreach(var old in plan.AxisSources.Where(h=>!plan.BackgroundSources.Contains(h)&&!plan.ColumnSources.Contains(h)))plan.SourceSignatures.Remove(old);
            plan.AxisSources=handles.Distinct().ToList();
            foreach(var handle in plan.AxisSources)plan.SourceSignatures[handle]=SourceSignature((Entity)tx.GetObject(Resolve(db,handle),OpenMode.ForRead),tx);
            plan.Axes=matched;plan.AxisNames=matchedNames;plan.AxisLayers.Clear();
            plan.ManagedGridId=id;plan.ManagedGridSignature=Hash(raw);
        }
        internal static void ReadHeads(Entity entity,Transaction tx,Matrix3d transform,List<Tuple<Point,string>> heads,int depth=0)
        {
            if(depth>16)throw new InvalidOperationException("Block trục lồng quá sâu.");
            if(!(entity is BlockReference block))return;
            var definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);
            if(definition.IsFromExternalReference)throw new InvalidOperationException("Chọn block nội bộ để nhận trục.");
            var attributes=block.AttributeCollection.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead))
                .OfType<AttributeReference>().Where(a=>!string.IsNullOrWhiteSpace(a.TextString) &&
                    a.TextString.Trim().Length<=12 && a.TextString.Trim().All(c=>char.IsLetterOrDigit(c)||c=='-'||c=='.'||c=='\'')).ToArray();
            if(attributes.Length==1)heads.Add(Tuple.Create(XY(block.Position.TransformBy(transform)),attributes[0].TextString.Trim()));
            foreach(ObjectId id in definition)
                if(tx.GetObject(id,OpenMode.ForRead) is Entity child)ReadHeads(child,tx,transform*block.BlockTransform,heads,depth+1);
        }

        internal static string SourceSignature(Entity entity,Transaction tx,Vector3d displacement=default(Vector3d))
        {
            var lines=new List<(string Layer,Trace Curve)>();
            var heads=new List<Tuple<Point,string>>();
            var transform=Matrix3d.Displacement(displacement);
            ReadNested(entity,tx,transform,null,lines);
            ReadHeads(entity,tx,transform,heads);
            return Hash(new {lines=lines.Select(x=>new{x.Layer,x.Curve.A,x.Curve.B,x.Curve.Bulge}).ToArray(),
                heads=heads.Select(x=>new{x.Item1,x.Item2}).ToArray()});
        }

        internal static void VerifySources(Database db,Transaction tx,Plan plan)
        {
            if(plan.ManagedGridId!=null && Hash(ManagedRaw(db,tx,plan.ManagedGridId))!=plan.ManagedGridSignature)
                throw new InvalidOperationException("Lưới Axis đã đổi. Cập nhật trục trước khi áp dụng.");
            foreach(var source in plan.SourceSignatures.Where(x=>plan.AxisSources.Contains(x.Key)||plan.ColumnSources.Contains(x.Key)))
            {
                var id=Resolve(db,source.Key);
                if(id.IsNull || !(tx.GetObject(id,OpenMode.ForRead) is Entity entity) || SourceSignature(entity,tx)!=source.Value)
                    throw new InvalidOperationException("Nguồn trục/cột đã đổi (#"+source.Key+"). Cập nhật trục hoặc cột trước khi áp dụng/xuất chi tiết.");
            }
        }

        internal static void SyncLabels(Database db,Transaction tx,Plan plan)
        {
            foreach(var link in plan.Annotations.Where(x=>x.Kind=="label"))
            {
                var id=Resolve(db,link.Handle);
                if(id.IsNull || !(tx.GetObject(id,OpenMode.ForRead) is DBText text))continue;
                var p=XY(text.Position)-(plan.Placement-new Point());
                var repeat=plan.ExtraLabels.FirstOrDefault(x=>x.Id==link.Key);
                if(repeat!=null)repeat.Position=p;
                else plan.Labels[link.Key]=p;
            }
        }

        static void RefreshSignatures(Database db,Transaction tx,Plan plan)
        {
            var id=Resolve(db,plan.Output);
            if(id.IsNull)return;
            var block=(BlockReference)tx.GetObject(id,OpenMode.ForRead);
            plan.OutputSignature=Signature(block,tx);
            plan.GeometrySignature=Signature(block,tx,true);
            if(plan.CoreEntityHandles.Count>0)plan.CriticalSignature=Critical(block,tx,plan);
        }

        internal static void Reconnect(Database db,Transaction tx,Plan plan,ObjectId selected)
        {
            if(Resolve(db,plan.Output)!=selected)throw new InvalidOperationException("Chọn đúng block gốc của mặt bằng, kể cả khi có bản COPY.");
            var block=tx.GetObject(selected,OpenMode.ForRead) as BlockReference;
            if(block==null || Math.Abs(block.Rotation)>1e-8 || block.ScaleFactors!=new Scale3d(1) || Math.Abs(block.Position.Z)>.001)
                throw new InvalidOperationException("Kết nối lại áp dụng cho MOVE trên WCS XY với tỷ lệ 1.");
            var position=XY(block.Position)-(plan.Anchor-new Point());
            var delta=position-plan.Placement;
            using(var prior=(BlockReference)block.GetTransformedCopy(Matrix3d.Displacement(new Vector3d(-delta.X,-delta.Y,0))))
                if(!MatchesSignature(prior,tx,plan))
                    throw new InvalidOperationException("Hình học block đã sửa. Khôi phục hình hoặc kiểm tra lại.");
            var axisMoved=new List<bool>();
            var movedSources=new HashSet<string>();
            foreach(var source in plan.SourceSignatures.ToArray())
            {
                var id=Resolve(db,source.Key);
                if(id.IsNull)throw new InvalidOperationException("Nguồn CAD bị mất: "+source.Key);
                var entity=(Entity)tx.GetObject(id,OpenMode.ForRead);
                bool moved=SourceSignature(entity,tx,new Vector3d(-delta.X,-delta.Y,0))==source.Value;
                if(!moved && SourceSignature(entity,tx)!=source.Value)throw new InvalidOperationException("Nguồn CAD đã sửa ngoài phép MOVE.");
                if(plan.AxisSources.Contains(source.Key))axisMoved.Add(moved);
                if(moved){plan.SourceSignatures[source.Key]=SourceSignature(entity,tx);movedSources.Add(source.Key);}
            }
            if(axisMoved.Any(x=>x) && axisMoved.Any(x=>!x))throw new InvalidOperationException("Trục nguồn di chuyển một phần. Cập nhật lại trục.");
            if(!axisMoved.Any(x=>x))foreach(var t in plan.Axes){t.A-=delta;t.B-=delta;}
            bool backgroundMoved=plan.BackgroundSources.Count>0 && plan.BackgroundSources.All(movedSources.Contains);
            if(plan.BackgroundSources.Any(movedSources.Contains) && !backgroundMoved)
                throw new InvalidOperationException("Nền nguồn chỉ di chuyển một phần. Chọn lại nền trước khi kết nối.");
            if(!backgroundMoved){foreach(var t in plan.Background){t.A-=delta;t.B-=delta;}foreach(var t in plan.WallLines.Concat(plan.WallReviewLines)){t.A-=delta;t.B-=delta;}}
            bool columnsMoved=plan.ColumnSources.Count>0&&plan.ColumnSources.All(movedSources.Contains);
            if(plan.ColumnSources.Any(movedSources.Contains)&&!columnsMoved)throw new InvalidOperationException("Nguồn cột chỉ di chuyển một phần; cập nhật lại cột.");
            if(!columnsMoved)foreach(var t in plan.Columns.SelectMany(c=>c)){t.A-=delta;t.B-=delta;}
            if(axisMoved.Any(x=>x)){plan.ManagedGridId=null;plan.ManagedGridSignature=null;}
            // Keep source coordinates relative to the original CAD source origin.
            plan.Placement=position;plan.Origin=position;
            SyncLabels(db,tx,plan);
            RefreshSignatures(db,tx,plan);
            Save(db,tx,plan);
        }

        internal static void Move(Database db,Transaction tx,Plan plan,Vector delta,ObjectId[] additional)
        {
            CheckOld(db,tx,plan,false);
            var id=Resolve(db,plan.Output);
            if(id.IsNull)throw new InvalidOperationException("Áp dụng mặt bằng trước khi di chuyển.");
            var transform=Matrix3d.Displacement(new Vector3d(delta.X,delta.Y,0));
            var owned=new HashSet<ObjectId>{id};
            foreach(var link in plan.Annotations)
            {
                var aid=Resolve(db,link.Handle);
                if(!aid.IsNull)owned.Add(aid);
            }
            foreach(var item in owned.Concat(additional??Array.Empty<ObjectId>()).Distinct())
            {
                var entity=tx.GetObject(item,OpenMode.ForWrite) as Entity;
                if(entity?.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(db))throw new InvalidOperationException("Chỉ di chuyển đối tượng trong Model.");
                entity.TransformBy(transform);
            }
            Reconnect(db,tx,plan,id);
        }

        internal static void SetAnchor(Database db,Transaction tx,Plan plan,Point world)
        {
            CheckOld(db,tx,plan,false);
            var id=Resolve(db,plan.Output);
            if(id.IsNull)throw new InvalidOperationException("Áp dụng mặt bằng trước khi đổi điểm chèn.");
            var block=(BlockReference)tx.GetObject(id,OpenMode.ForRead);
            var next=world-(plan.Placement-new Point());
            var delta=plan.Anchor-next;
            var definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);
            foreach(ObjectId child in definition)
                ((Entity)tx.GetObject(child,OpenMode.ForWrite)).TransformBy(Matrix3d.Displacement(new Vector3d(delta.X,delta.Y,0)));
            foreach(ObjectId reference in definition.GetBlockReferenceIds(true,false))
            {
                var insert=(BlockReference)tx.GetObject(reference,OpenMode.ForWrite);
                insert.Position-=new Vector3d(delta.X,delta.Y,0).TransformBy(insert.BlockTransform);
            }
            plan.Anchor=next;RefreshSignatures(db,tx,plan);Save(db,tx,plan);
        }

        internal static void ResetAnnotations(Database db,Transaction tx,Plan plan,bool labels,bool tables,CadResources fixture=null)
        {
            CheckOld(db,tx,plan,false);
            var assets=fixture??CadResources.Import(db,tx,new[]{"label","text"});
            var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
            void Reset(string key,string caption,Point position)
            {
                var link=plan.Annotations.FirstOrDefault(x=>x.Key==key);
                var id=Resolve(db,link?.Handle);
                DBText text;
                if(id.IsNull)
                {
                    text=new DBText();text.SetDatabaseDefaults(db);text.LayerId=assets.Symbols["label"];text.TextStyleId=assets.Symbols["text"];
                    text.Height=2.5*plan.Scale;text.TextString=caption;
                    model.AppendEntity(text);tx.AddNewlyCreatedDBObject(text,true);
                    plan.Annotations.RemoveAll(x=>x.Key==key);
                    plan.Annotations.Add(new OutputLink{Handle=text.Handle.ToString(),Key=key,Kind="label"});
                }
                else text=tx.GetObject(id,OpenMode.ForWrite) as DBText??throw new InvalidOperationException("Nhãn đã đổi loại.");
                text.Position=At(position+(plan.Placement-new Point()));
                var repeat=plan.ExtraLabels.FirstOrDefault(x=>x.Id==key);
                if(repeat==null)plan.Labels[key]=position;else repeat.Position=position;
            }
            if(labels)
            {
                foreach(var g in plan.Beams.Where(b=>plan.ShowBeamLabels).GroupBy(b=>b.Group))
                {
                    var p=BeamClassification.LabelPoint(plan,g.Key);
                    Reset(g.Key,plan.BeamCaption(g.Key),p);
                    foreach(var extra in plan.ExtraLabels.Where(x=>x.Owner==g.Key))Reset(extra.Id,plan.BeamCaption(g.Key),p);
                }
                foreach(var z in plan.Zones.Concat(plan.Openings).Where(z=>z.Kind==ZoneKind.Opening?plan.ShowOpeningLabels:plan.ShowSlabLabels))
                {
                    var p=PlanGeometry.LabelPoint(z);var caption=z.Kind==ZoneKind.Opening?z.Code:plan.SlabCaption(z);
                    Reset(z.Id,caption,p);
                    foreach(var extra in plan.ExtraLabels.Where(x=>x.Owner==z.Id))Reset(extra.Id,caption,p);
                }
            }
            if(tables && plan.ShowTable)
            {
                var id=Resolve(db,plan.Annotations.FirstOrDefault(x=>x.Key=="schedule")?.Handle);
                if(id.IsNull)
                {
                    var fresh=new Table();fresh.SetDatabaseDefaults(db);fresh.LayerId=assets.Symbols["label"];
                    model.AppendEntity(fresh);tx.AddNewlyCreatedDBObject(fresh,true);
                    var rows=plan.Beams.GroupBy(b=>b.Group).Select(g=>new[]{g.First().Code,"Dầm",plan.BeamCaption(g.Key)})
                        .Concat(plan.Zones.Select(z=>new[]{z.Code,"Sàn",plan.SlabCaption(z)})).ToArray();
                    fresh.SetSize(rows.Length+2,3);fresh.SetRowHeight(8*plan.Scale);fresh.SetColumnWidth(75*plan.Scale);
                    fresh.Cells[0,0].TextString="THỐNG KÊ DẦM SÀN · "+plan.Name;
                    for(int c=0;c<3;c++)fresh.Cells[1,c].TextString=new[]{"Mã","Nhóm","Thông số"}[c];
                    for(int r=0;r<rows.Length;r++)for(int c=0;c<3;c++)fresh.Cells[r+2,c].TextString=rows[r][c];
                    for(int r=0;r<fresh.Rows.Count;r++)for(int c=0;c<3;c++)
                    {fresh.Cells[r,c].TextHeight=2.5*plan.Scale;fresh.Cells[r,c].TextStyleId=assets.Symbols["text"];}
                    fresh.GenerateLayout();id=fresh.ObjectId;
                    plan.Annotations.RemoveAll(x=>x.Key=="schedule");
                    plan.Annotations.Add(new OutputLink{Handle=fresh.Handle.ToString(),Key="schedule",Kind="table"});
                }
                var table=tx.GetObject(id,OpenMode.ForWrite) as Table??throw new InvalidOperationException("Bảng đã đổi loại.");
                var bounds=PlanGeometry.Path(plan.AllBorders).Bounds;
                table.Position=new Point3d((bounds.IsEmpty?1000:bounds.Right+1000)+plan.Placement.X,
                    (bounds.IsEmpty?0:bounds.Bottom)+plan.Placement.Y,0);
            }
            assets.Snapshot?.VerifyUnchanged();Save(db,tx,plan);
        }

        internal static void Clear(Database db,Transaction tx,Plan plan)
        {
            EraseOld(db,tx,plan);
            plan.Beams.Clear();plan.Zones.Clear();plan.Openings.Clear();plan.Borders.Clear();plan.AutomaticBorder.Clear();
            plan.Labels.Clear();plan.ExtraLabels.Clear();plan.Annotations.Clear();plan.SuppressedSpans.Clear();
            plan.Output=null;plan.OutputSignature=null;plan.GeometrySignature=null;
            Save(db,tx,plan);
        }
    }
}
