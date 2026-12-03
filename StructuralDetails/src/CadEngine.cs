using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace StructuralDetails.Native
{
    internal static partial class CadEngine
    {
        internal static Entity Resolve(Database db,Transaction tx,string handle){if(string.IsNullOrEmpty(handle))return null;if(!long.TryParse(handle,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out long h)||!db.TryGetObjectId(new Handle(h),out ObjectId id)||id.IsErased)return null;return tx.GetObject(id,OpenMode.ForRead) as Entity;}
        internal static IEnumerable<DBObject> Objects(Entity e,Transaction tx){yield return e;if(e is BlockReference b)foreach(ObjectId id in b.AttributeCollection)yield return tx.GetObject(id,OpenMode.ForRead);}
        internal static double MainSteelDiameter(BlockReference title,Transaction tx)
        {
            var attributes=title.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Where(a=>string.Equals(a.Tag,"DK",StringComparison.OrdinalIgnoreCase)).ToList();
            if(attributes.Count!=1)throw new InvalidOperationException("Block tên chi tiết cần đúng một ATT DK thép chủ.");
            var attribute=attributes[0];string value=attribute.HasFields?Convert.ToString(((Field)tx.GetObject(attribute.GetField(),OpenMode.ForRead)).Value,CultureInfo.InvariantCulture):attribute.TextString;
            if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double diameter)||diameter<=0||double.IsNaN(diameter)||double.IsInfinity(diameter))throw new InvalidOperationException("ATT DK của mẫu không có đường kính thép chủ hợp lệ.");
            return diameter;
        }
        internal static void Evaluate(Database db,Transaction tx,IEnumerable<ObjectId> ids)
        {
            var objects=ids.Where(id=>!id.IsErased).SelectMany(id=>Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)).ToList();
            for(int pass=0;pass<3;pass++){
            foreach(var o in objects.Where(o=>o.HasFields)){
                var f=(Field)tx.GetObject(o.GetField(),OpenMode.ForWrite);f.SetFieldCode(f.GetFieldCode(FieldCodeFlags.AddMarkers));f.Evaluate((int)FieldEvaluationContext.Demand,db);
                if(pass==2&&f.EvaluationStatus.Status!=FieldEvaluationStatus.Success)throw new InvalidOperationException("FIELD không cập nhật được #"+o.Handle);
            }
            // Evaluation updates Field.Value; AutoCAD 2021 can retain the previous text
            // graphics (or internal _FldId placeholders) after cloning nested fields.
            // Refresh only the display cache. The attached field dictionary stays live.
            foreach(var o in objects.Where(o=>o.HasFields)){
                var f=(Field)tx.GetObject(o.GetField(),OpenMode.ForRead);if(f.Value==null)continue;
                string value=Convert.ToString(f.Value,CultureInfo.InvariantCulture);if(o is AttributeReference zero&&zero.Tag=="COS_CD"&&value.StartsWith("%%p0."))value="%%p0.00";if(!o.IsWriteEnabled)o.UpgradeOpen();
                if(o is DBText text){text.TextString=value;text.AdjustAlignment(db);}else if(o is MText mt)mt.Contents=value;
                if(!o.HasFields)throw new InvalidOperationException("Mất FIELD khi cập nhật chữ #"+o.Handle);
                ((Entity)o).RecordGraphicsModified(true);
            }
            }
        }
        internal static List<ObjectId> Closure(Database db,Transaction tx,IEnumerable<ObjectId> input)
        {
            var result=new HashSet<ObjectId>(input);var queue=new Queue<ObjectId>(result);while(queue.Count>0){if(result.Count>10000)throw new InvalidOperationException("Mỗi mẫu tối đa 10.000 đối tượng.");var e=tx.GetObject(queue.Dequeue(),OpenMode.ForRead) as Entity;if(e==null)continue;foreach(var o in Objects(e,tx).Where(v=>v.HasFields)){var field=(Field)tx.GetObject(o.GetField(),OpenMode.ForRead);foreach(System.Text.RegularExpressions.Match match in Regex.Matches(field.GetFieldCode(FieldCodeFlags.AddMarkers),@"Object\((\d+)\)")){var id=new ObjectId(new IntPtr(long.Parse(match.Groups[1].Value)));var linked=tx.GetObject(id,OpenMode.ForRead);if(linked is AttributeReference)id=linked.OwnerId;var target=tx.GetObject(id,OpenMode.ForRead) as Entity;if(target==null||target.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(db))throw new InvalidOperationException("FIELD tham chiếu ngoài nhóm Model; đưa đủ đối tượng nguồn vào mẫu.");if(result.Add(id))queue.Enqueue(id);}}}return result.ToList();
        }
        internal static Template Capture(Database source,IEnumerable<ObjectId> selected,Template spec,string file)
        {
            using(var tx=source.TransactionManager.StartOpenCloseTransaction()){
                var ids=Closure(source,tx,selected);if(ids.Count==0)throw new InvalidOperationException("Chọn cụm chi tiết trong Model.");foreach(var id in ids){var e=tx.GetObject(id,OpenMode.ForRead) as Entity;if(e==null||e.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(source))throw new InvalidOperationException("Chọn đối tượng trực tiếp trong Model.");CheckSupported(e);}
                using(var target=new Database(true,true))using(var map=new IdMapping()){
                    target.Insunits=source.Insunits;source.WblockCloneObjects(new ObjectIdCollection(ids.ToArray()),SymbolUtilityServices.GetBlockModelSpaceId(target),map,DuplicateRecordCloning.Replace,false);
                    Func<string,string> remap=h=>{if(string.IsNullOrEmpty(h))return h;var e=Resolve(source,tx,h)??throw new InvalidOperationException("Đối tượng vai trò đã mất.");if(!map.Contains(e.ObjectId))throw new InvalidOperationException("Vai trò không nằm trong cụm mẫu được chọn.");return map[e.ObjectId].Value.Handle.ToString();};
                    var t=StructuralDetails.Protocol.Json.Copy(spec);t.Recipe.GeometryRevision=2;t.Recipe.Title=remap(t.Recipe.Title);t.Recipe.Outline=remap(t.Recipe.Outline);t.Recipe.LeanOutline=remap(t.Recipe.LeanOutline);t.Recipe.CourseOutline=remap(t.Recipe.CourseOutline);t.Recipe.Note=remap(t.Recipe.Note);t.Recipe.Tag4=remap(t.Recipe.Tag4);t.Recipe.TopBars=t.Recipe.TopBars.Select(remap).ToList();t.Recipe.BottomBars=t.Recipe.BottomBars.Select(remap).ToList();t.Recipe.Dots=t.Recipe.Dots.Select(remap).ToList();t.Recipe.Rigid=t.Recipe.Rigid.Select(remap).ToList();t.Recipe.PadObjects=t.Recipe.PadObjects.ToDictionary(p=>p.Key,p=>remap(p.Value));
                    if(t.Recipe.BeamAssembly!=null)foreach(var part in t.Recipe.BeamAssembly.Parts){part.Handles=part.Handles.Select(remap).ToList();part.Objects=part.Objects.ToDictionary(p=>p.Key,p=>remap(p.Value));}
                    using(var read=target.TransactionManager.StartTransaction()){var model=(BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(target),OpenMode.ForRead);Evaluate(target,read,model.Cast<ObjectId>());var title=Resolve(target,read,t.Recipe.Title) as BlockReference??throw new InvalidOperationException("Chọn block tên chi tiết có ATT DK.");t.Source["DK"]=MainSteelDiameter(title,read);t.Preview=Sketch(target,read,model.Cast<ObjectId>());read.Commit();}target.SaveAs(file,DwgVersion.AC1032);return t;
                }
            }
        }
        static void CheckSupported(Entity e){if(!(e is Line||e is Polyline||e is Circle||e is Arc||e is DBText||e is MText||e is BlockReference||e is RotatedDimension||e is AlignedDimension||e is Leader||e is Hatch||e is AttributeDefinition||e is Solid))throw new InvalidOperationException("Chưa hỗ trợ đối tượng trong mẫu: "+e.GetType().Name);}
        static partial void TryGenerateBeam(Job job,string output,ref bool handled);
        internal static void Generate(Job job,string output)
        {
            bool handled=false;TryGenerateBeam(job,output,ref handled);if(handled)return;
            job.Template.Validate();if(Store.HashFile(job.Asset)!=job.AssetHash)throw new InvalidOperationException("DWG mẫu sai hash.");var t=job.Template;var values=new Dictionary<string,double>(t.Source);foreach(var pair in job.Values)values[pair.Key]=pair.Value;
            if(values.Values.Any(n=>double.IsNaN(n)||double.IsInfinity(n))||values["DK"]<=0||values["A"]<=0||values["S"]!=t.Source["S"])throw new InvalidOperationException("Thông số xuất không hợp lệ; tỷ lệ giữ theo mẫu.");
            if(new[]{"strip","beam","stair"}.Contains(t.Category)){
                if((t.Source["TOPCOUNT"]>0&&(values["TOPCOUNT"]!=t.Source["TOPCOUNT"]||values["DK"]!=t.Source["DK"])&&t.Recipe.TopBars.Count==0)||(values["BOTTOMCOUNT"]!=t.Source["BOTTOMCOUNT"]||values["DK"]!=t.Source["DK"])&&t.Recipe.BottomBars.Count==0)throw new InvalidOperationException("Mẫu chưa gán đủ chấm thép chủ để đổi số lượng/đường kính.");
                if(t.Category=="strip"&&values["A"]!=t.Source["A"]&&t.Recipe.Dots.Count==0)throw new InvalidOperationException("Mẫu chưa gán chấm thép ngang để đổi bước.");
            }
            if(t.Category=="pad"&&t.Recipe.Kind=="fixed"&&Math.Abs(values["L"]-t.Source["L"])>.001)throw new InvalidOperationException("Fixed MC requires the exact original length; use a prototype for resizing.");double b=values["B"],h=values["H"];if(b<t.MinB||b>t.MaxB||h<t.MinH||h>=t.MaxH||t.ExactB&&Math.Abs(b-t.Source["B"])>.001||t.ExactH&&Math.Abs(h-t.Source["H"])>.001)throw new InvalidOperationException("Kích thước vượt phạm vi mẫu.");
            using(var db=new Database(false,true)){
                db.ReadDwgFile(job.Asset,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);var previous=HostApplicationServices.WorkingDatabase;
                try{HostApplicationServices.WorkingDatabase=db;using(var tx=db.TransactionManager.StartTransaction()){
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var ids=model.Cast<ObjectId>().ToList();var x=t.Recipe.Kind=="grid"?new AxisMap(t.Recipe.X,values):null;var y=t.Recipe.Kind=="grid"?new AxisMap(t.Recipe.Y,values):null;
                    var pad=t.Recipe.Kind=="pad"?new PadStretch(t,values):null;
                    var masonry=t.Recipe.Kind=="masonry"?new MasonryStretch(t,values,job.Masonry):null;Func<Point3d,Point3d> point=p=>pad!=null?pad.Point(p):masonry!=null?masonry.Map(p):x==null?p:new Point3d(t.Recipe.OriginX+x.Map(p.X-t.Recipe.OriginX),t.Recipe.OriginY+y.Map(p.Y-t.Recipe.OriginY),p.Z);
                    pad?.Prepare(db,tx,ids);var barTargets=new Dictionary<string,Point3d>();
                    if(t.Recipe.Kind=="grid")foreach(var layer in new[]{Tuple.Create(t.Recipe.TopBars,true),Tuple.Create(t.Recipe.BottomBars,false),Tuple.Create(t.Recipe.Dots,false)})foreach(var handle in layer.Item1){
                        var e=Resolve(db,tx,handle)??throw new InvalidOperationException("Thiếu chấm thép đã gán vai trò #"+handle);var c=Center(e);var mapped=point(c);
                        double targetY=layer.Item2?t.Recipe.OriginY+values["H"]*values["S"]-(t.Recipe.OriginY+t.Source["H"]*t.Source["S"]-c.Y):t.Recipe.OriginY+(c.Y-t.Recipe.OriginY);
                        if(layer.Item1!=t.Recipe.Dots&&(c.Y<=t.Recipe.OriginY||c.Y>=t.Recipe.OriginY+t.Source["H"]*t.Source["S"]))throw new InvalidOperationException("Mẫu đang gán lẫn thép giằng vào thép chủ dầm móng. Cập nhật mẫu trước khi xuất.");
                        barTargets[handle]=masonry!=null?mapped:new Point3d(mapped.X,targetY,c.Z);
                    }
                    var hatches=(t.Recipe.Kind=="grid"||masonry!=null||pad!=null)?ids.Select(id=>tx.GetObject(id,OpenMode.ForWrite)).OfType<Hatch>().Where(h=>!t.Recipe.Rigid.Contains(h.Handle.ToString())).Select(h=>new HatchStretch(h)).ToList():new List<HatchStretch>();
                    foreach(var id in ids){var entity=(Entity)tx.GetObject(id,OpenMode.ForWrite);CheckSupported(entity);if((t.Recipe.Kind=="grid"||masonry!=null||pad!=null)&&!(entity is Hatch))Move(entity,tx,point,t.Recipe.Rigid.Contains(entity.Handle.ToString()));}
                    foreach(var hatch in hatches)hatch.Apply((Hatch)tx.GetObject(hatch.Id,OpenMode.ForWrite),point);
                    foreach(var target in barTargets){var e=Resolve(db,tx,target.Key);Translate(e,tx,target.Value-Center(e));}
                    if(t.Recipe.Kind=="grid")foreach(var hatch in ids.Select(id=>tx.GetObject(id,OpenMode.ForWrite)).OfType<Hatch>().Where(h=>t.Recipe.Rigid.Contains(h.Handle.ToString())))Move(hatch,tx,point,true);
                    if(t.Recipe.Kind=="dynamic")foreach(var block in ids.Select(id=>tx.GetObject(id,OpenMode.ForWrite)).OfType<BlockReference>().Where(v=>v.IsDynamicBlock))foreach(DynamicBlockReferenceProperty property in block.DynamicBlockReferencePropertyCollection)if(t.Recipe.Dynamic.TryGetValue(property.PropertyName,out string expression)){if(property.ReadOnly)throw new InvalidOperationException("Tham số block chỉ đọc: "+property.PropertyName);property.Value=Expression.Eval(expression,values);}
                    if(masonry!=null)masonry.Rebuild(db,tx,ids);
                    var title=Resolve(db,tx,t.Recipe.Title) as BlockReference??throw new InvalidOperationException("Chọn block tên chi tiết có ATT.");foreach(ObjectId aid in title.AttributeCollection){var a=(AttributeReference)tx.GetObject(aid,OpenMode.ForWrite);if(!t.Recipe.Attributes.TryGetValue(a.Tag,out string parameter))continue;if(a.HasFields)throw new InvalidOperationException("ATT đầu vào đang là FIELD: "+a.Tag);if(parameter=="Code")a.TextString=job.Code;else if(values.TryGetValue(parameter,out double number))a.TextString=parameter=="LEVEL"?(Math.Abs(number)<.001?"%%p0.00":(number/1000).ToString("0.000",CultureInfo.InvariantCulture)):number.ToString("0.###",CultureInfo.InvariantCulture);}
                    var note=Resolve(db,tx,t.Recipe.Note);if(note!=null){note.UpgradeOpen();note.Visible=job.ShowNote;}
                    foreach(var id in ids)foreach(var obj in Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)){
                        if(obj.HasFields){var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForWrite);var before=field.GetFieldCode(FieldCodeFlags.AddMarkers);string spacing=t.Source["A"].ToString("0.########",CultureInfo.InvariantCulture);field.SetFieldCode(Regex.Replace(before,@"/\s*"+Regex.Escape(spacing)+@"(?![\d.])","/"+values["A"].ToString("0.########",CultureInfo.InvariantCulture)));}
                        if(masonry!=null&&obj is AttributeReference elevation&&elevation.Tag=="COS_CD"){
                            if(elevation.HasFields){var field=(Field)tx.GetObject(elevation.GetField(),OpenMode.ForWrite);field.SetFieldCode(Regex.Replace(field.GetFieldCode(FieldCodeFlags.AddMarkers),@"\(\s*0\s*-","("+(values["LEVEL"]/1000).ToString("0.########",CultureInfo.InvariantCulture)+"-"));}
                            else{elevation.UpgradeOpen();elevation.TextString=Math.Abs(values["LEVEL"])<.001?"%%p0.00":(values["LEVEL"]/1000).ToString("0.000",CultureInfo.InvariantCulture);}
                        }
                    }
                    if(pad!=null)pad.RefreshSteel(db,tx,ids);Evaluate(db,tx,ids);Rebars(db,tx,model,t,values,ids);Evaluate(db,tx,ids);
                    foreach(var obj in ids.Where(i=>!i.IsErased).SelectMany(i=>Objects((Entity)tx.GetObject(i,OpenMode.ForRead),tx)).OfType<AttributeReference>().Where(a=>a.Tag=="COS_CD")){
                        if(obj.HasFields){var f=(Field)tx.GetObject(obj.GetField(),OpenMode.ForRead);if(Convert.ToString(f.Value,CultureInfo.InvariantCulture).StartsWith("%%p0.")){obj.UpgradeOpen();obj.TextString="%%p0.00";}}
                        else if(obj.TextString.StartsWith("%%p0.")){obj.UpgradeOpen();obj.TextString="%%p0.00";}
                    }
                    if(!string.IsNullOrEmpty(t.Recipe.Tag4)){var tag=Resolve(db,tx,t.Recipe.Tag4) as BlockReference;var dots=t.Recipe.Dots.Select(k=>Resolve(db,tx,k)).Where(e=>e!=null&&!e.IsErased).ToList();if(tag!=null&&dots.Count>0){var tip=Arrow(tag);var nearest=dots.Select(Center).OrderBy(p=>p.DistanceTo(tip)).First();Translate(tag,tx,nearest-tip);}}
                    foreach(var id in ids.Where(i=>!i.IsErased)){var e=(Entity)tx.GetObject(id,OpenMode.ForRead);var shape=e.GeometricExtents;if(double.IsNaN(shape.MinPoint.X)||double.IsInfinity(shape.MaxPoint.Y))throw new InvalidOperationException("Hình mẫu không hợp lệ sau khi kéo.");}tx.Commit();}
                    db.SaveAs(output,DwgVersion.AC1032);
                }finally{HostApplicationServices.WorkingDatabase=previous;}
            }
            using(var reopened=new Database(false,true)){reopened.ReadDwgFile(output,FileOpenMode.OpenForReadAndAllShare,false,null);reopened.CloseInput(true);using(var tx=reopened.TransactionManager.StartTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(reopened),OpenMode.ForRead);Evaluate(reopened,tx,model.Cast<ObjectId>());tx.Commit();}reopened.SaveAs(output,DwgVersion.AC1032);}
        }
        internal static Point3d Center(Entity e){var b=e.GeometricExtents;return b.MinPoint+(b.MaxPoint-b.MinPoint)*.5;}
        internal static Point3d Arrow(BlockReference b){if(b.IsDynamicBlock){var ps=b.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().ToArray();int i=Array.FindIndex(ps,p=>p.PropertyName=="Angle1");if(i>=0&&i+1<ps.Length&&ps[i+1].Value is Point3d point)return point.TransformBy(b.BlockTransform);}return b.Position;}
        // TransformBy already transforms owned AttributeReferences in AutoCAD 2021.
        // Applying the same displacement to them again separates SH/DK from the tag.
        static void Translate(Entity e,Transaction tx,Vector3d delta){e.UpgradeOpen();e.TransformBy(Matrix3d.Displacement(delta));}
        static void Move(Entity e,Transaction tx,Func<Point3d,Point3d> map,bool rigid)
        {
            if(rigid||e is Solid||e is BlockReference||e is Circle||e is Arc||e is DBText||e is MText){var anchor=e is BlockReference b?Arrow(b):e is MText m?m.Location:e is DBText text?text.Position:e is Circle c?c.Center:e is Arc a?a.Center:Center(e);Translate(e,tx,map(anchor)-anchor);return;}
            if(e is Line line){line.StartPoint=map(line.StartPoint);line.EndPoint=map(line.EndPoint);return;}
            if(e is Polyline poly){if(poly.Closed&&poly.NumberOfVertices>0&&Enumerable.Range(0,poly.NumberOfVertices).Any(i=>Math.Abs(poly.GetBulgeAt(i))>.001)&&poly.GeometricExtents.MaxPoint.DistanceTo(poly.GeometricExtents.MinPoint)<200){var p=Center(poly);Translate(poly,tx,map(p)-p);return;}for(int i=0;i<poly.NumberOfVertices;i++){var p=map(poly.GetPoint3dAt(i));poly.SetPointAt(i,new Point2d(p.X,p.Y));}return;}
            if(e is Leader leader){for(int i=0;i<leader.NumVertices;i++)leader.SetVertexAt(i,map(leader.VertexAt(i)));return;}
            if(e is RotatedDimension dim){var text=map(dim.TextPosition);bool automatic=dim.UsingDefaultTextPosition;dim.XLine1Point=map(dim.XLine1Point);dim.XLine2Point=map(dim.XLine2Point);dim.DimLinePoint=map(dim.DimLinePoint);if(!automatic)dim.TextPosition=text;dim.RecomputeDimensionBlock(true);return;}
            if(e is AlignedDimension aligned){aligned.XLine1Point=map(aligned.XLine1Point);aligned.XLine2Point=map(aligned.XLine2Point);aligned.DimLinePoint=map(aligned.DimLinePoint);aligned.RecomputeDimensionBlock(true);return;}
            if(e is Hatch hatch){var loops=new List<Tuple<HatchLoopTypes,Point2dCollection,DoubleCollection>>();for(int i=0;i<hatch.NumberOfLoops;i++){var loop=hatch.GetLoopAt(i);var points=new Point2dCollection();var bulges=new DoubleCollection();if(loop.IsPolyline)foreach(BulgeVertex v in loop.Polyline){var p=map(new Point3d(v.Vertex.X,v.Vertex.Y,0));points.Add(new Point2d(p.X,p.Y));bulges.Add(v.Bulge);}else foreach(Curve2d c in loop.Curves){if(!(c is LineSegment2d segment))throw new InvalidOperationException("Hatch cong cần khai báo giữ hình.");var p=map(new Point3d(segment.StartPoint.X,segment.StartPoint.Y,0));points.Add(new Point2d(p.X,p.Y));bulges.Add(0);}loops.Add(Tuple.Create(loop.LoopType,points,bulges));}hatch.Associative=false;while(hatch.NumberOfLoops>0)hatch.RemoveLoopAt(0);foreach(var l in loops)hatch.AppendLoop(l.Item1,l.Item2,l.Item3);hatch.EvaluateHatch(true);}
        }
        static void Rebars(Database db,Transaction tx,BlockTableRecord model,Template t,Dictionary<string,double> p,List<ObjectId> ids)
        {
            int dotCount=0;
            if(t.Recipe.Dots.Count>0){
                var tag=Resolve(db,tx,t.Recipe.Tag4) as BlockReference;
                var quantity=tag?.AttributeCollection.Cast<ObjectId>().Select(i=>(AttributeReference)tx.GetObject(i,OpenMode.ForRead)).SingleOrDefault(a=>a.Tag=="SL");
                if(quantity==null||!quantity.HasFields)throw new InvalidOperationException("Mẫu phải gán tag số4 có FIELD số lượng để tạo chấm thép.");
                var field=(Field)tx.GetObject(quantity.GetField(),OpenMode.ForRead);double value;
                if(!double.TryParse(Convert.ToString(field.Value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out value)||Math.Abs(value-Math.Round(value))>.001)throw new InvalidOperationException("FIELD số lượng chấm thép không phải số nguyên.");
                dotCount=(int)Math.Round(value);
            }
            foreach(var pair in new[]{Tuple.Create(t.Recipe.TopBars,"TOPCOUNT"),Tuple.Create(t.Recipe.BottomBars,"BOTTOMCOUNT"),Tuple.Create(t.Recipe.Dots,"DOTCOUNT")}){
                var old=pair.Item1.Select(h=>Resolve(db,tx,h)).Where(e=>e!=null&&!e.IsErased).ToList();if(old.Count==0)continue;int count=pair.Item2=="DOTCOUNT"?dotCount:(int)p[pair.Item2];if(count<1||count>2000)throw new InvalidOperationException("Số thanh/chấm thép vượt giới hạn.");
                var centers=old.Select(Center).OrderBy(v=>v.X).ToList();if(centers.Max(v=>v.Y)-centers.Min(v=>v.Y)>Math.Max(2,p["S"]*.5))throw new InvalidOperationException("Vai trò chấm thép chứa nhiều cao độ; gán lại từng lớp riêng trong mẫu.");var first=centers.First();var last=centers.Last();var prototype=(Entity)old[0].Clone();var origin=Center(prototype);foreach(var e in old){e.UpgradeOpen();e.Erase();ids.Remove(e.ObjectId);}pair.Item1.Clear();for(int i=0;i<count;i++){var e=(Entity)prototype.Clone();var target=count==1?(first+(last-first)*.5):first+(last-first)*(i/(count-1.0));e.TransformBy(Matrix3d.Scaling(p[pair.Item2=="DOTCOUNT"?"BASE":"DK"]/t.Source[pair.Item2=="DOTCOUNT"?"BASE":"DK"],origin));e.TransformBy(Matrix3d.Displacement(target-origin));model.AppendEntity(e);tx.AddNewlyCreatedDBObject(e,true);pair.Item1.Add(e.Handle.ToString());ids.Add(e.ObjectId);}prototype.Dispose();
            }
            foreach(var b in ids.Where(i=>!i.IsErased).Select(i=>tx.GetObject(i,OpenMode.ForRead)).OfType<BlockReference>()){var at=b.AttributeCollection.Cast<ObjectId>().Select(i=>(AttributeReference)tx.GetObject(i,OpenMode.ForWrite)).ToList();string n=at.FirstOrDefault(a=>a.Tag=="SH")?.TextString;if(n==null)continue;string role;if(!t.Recipe.SteelTags.TryGetValue(n,out role))continue;bool longitudinal=role=="top"||role=="bottom";foreach(var a in at.Where(a=>!a.HasFields)){if(a.Tag=="THEPDAI"&&!(t.Category=="pad"&&role=="stirrup"))a.TextString=longitudinal?"":"A"+p["A"].ToString("0.###",CultureInfo.InvariantCulture);if(a.Tag=="DK")a.TextString=(longitudinal?p["DK"]:role=="stirrup"?p["STIRRUP"]:p["BASE"]).ToString("0.###",CultureInfo.InvariantCulture);if(a.Tag=="SL"&&longitudinal)a.TextString=((int)p[role=="bottom"?"BOTTOMCOUNT":"TOPCOUNT"]).ToString();}}
        }
        internal static List<Segment> Sketch(Database db,Transaction tx,IEnumerable<ObjectId> ids){var result=new List<Segment>();Action<Entity,Matrix3d,int> draw=null;draw=(e,m,depth)=>{if(depth>8||result.Count>25000)return;if(e is BlockReference b){foreach(ObjectId id in (BlockTableRecord)tx.GetObject(b.BlockTableRecord,OpenMode.ForRead))if(tx.GetObject(id,OpenMode.ForRead) is Entity child)draw(child,m*b.BlockTransform,depth+1);return;}if(e is Curve curve){int count=e is Line?1:40;try{for(int n=0;n<count;n++){var a=curve.GetPointAtParameter(curve.StartParam+(curve.EndParam-curve.StartParam)*n/count).TransformBy(m);var c=curve.GetPointAtParameter(curve.StartParam+(curve.EndParam-curve.StartParam)*(n+1)/count).TransformBy(m);result.Add(new Segment{X1=a.X,Y1=a.Y,X2=c.X,Y2=c.Y});}}catch{}}};foreach(var id in ids)if(tx.GetObject(id,OpenMode.ForRead) is Entity e)draw(e,Matrix3d.Identity,0);return result;}
    }
}
