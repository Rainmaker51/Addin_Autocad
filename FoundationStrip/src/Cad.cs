using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace FoundationStrip
{
    internal static partial class Cad
    {
        const string Key="FOUNDATION_STRIP_V1";
        internal static Project Load(Database db,Transaction tx)
        {
            var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForRead);if(!nod.Contains(Key))return new Project{SharedNaming=true};
            var rec=(Xrecord)tx.GetObject(nod.GetAt(Key),OpenMode.ForRead);using(var data=rec.Data){var p=Codec.Read<Project>(string.Concat(data.AsArray().Select(v=>(string)v.Value)));if(p.Schema<1||p.Schema>9)throw new InvalidOperationException("DWG dùng schema móng chưa được hỗ trợ.");if(p.Schema<4)foreach(var f in p.Footings.Where(f=>f.BeamOnly)){f.Section.Lean=100;f.Section.Overhang=55;f.LeanStart=f.LeanEnd=55;}if(p.Schema<7)p.SharedNaming=false;p.Schema=9;p.RebuildMergedComponents();TypeLibrary.Migrate(p);return p;}
        }
        internal static void Save(Database db,Transaction tx,Project p)
        {
            TypeLibrary.Migrate(p);p.RebuildMergedComponents();
            var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForRead);Xrecord rec;
            if(nod.Contains(Key))rec=(Xrecord)tx.GetObject(nod.GetAt(Key),OpenMode.ForWrite);else{nod.UpgradeOpen();rec=new Xrecord();nod.SetAt(Key,rec);tx.AddNewlyCreatedDBObject(rec,true);}
            var json=Codec.Write(p);using(var data=new ResultBuffer()){for(int i=0;i<json.Length;i+=120)data.Add(new TypedValue(1,json.Substring(i,Math.Min(120,json.Length-i))));rec.Data=data;}
        }
        internal static int SaveDetailSettings(Database db,Transaction tx,DetailSettings settings,int expected)
        {
            var saved=Load(db,tx);
            if(saved.Revision!=expected)throw new InvalidOperationException("Dữ liệu DWG đã đổi. Đọc lại trước khi lưu cấu hình chi tiết.");
            if(Codec.Write(saved.DetailSettings)!=Codec.Write(settings)&&saved.Footings.Count>0)saved.NeedsApply=true;saved.DetailSettings=Codec.Clone(settings);saved.Revision++;Save(db,tx,saved);PlanStore.Sync(db,tx,saved);return saved.Revision;
        }
        internal static Entity Resolve(Database db,Transaction tx,string handle)
        {ObjectId id;long value;if(!long.TryParse(handle,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value)||!db.TryGetObjectId(new Handle(value),out id)||id.IsErased)return null;return tx.GetObject(id,OpenMode.ForRead) as Entity;}
        // AutoCAD may move derived dimension points by a few floating-point ULPs on commit/regen.
        // This tolerance is for change detection only; design coordinates retain full precision.
        static string N(double x)=>Math.Round(x,6).ToString("0.######",CultureInfo.InvariantCulture);
        static string P(Point3d p)=>N(p.X)+","+N(p.Y)+","+N(p.Z);
        internal static string State(Entity e,Transaction tx)
        {
            string s=e.GetType().Name+"|"+e.Layer+"|"+e.Color+"|"+e.LineWeight+"|"+e.Linetype+"|"+N(e.LinetypeScale)+"|"+e.Visible;
            if(e is Line l)s+="|"+P(l.StartPoint)+"|"+P(l.EndPoint);
            else if(e is Polyline poly)s+="|"+poly.Closed+"|"+poly.Elevation+"|"+poly.Normal+"|"+string.Join(";",Enumerable.Range(0,poly.NumberOfVertices).Select(i=>P(poly.GetPoint3dAt(i))+","+N(poly.GetBulgeAt(i))+","+N(poly.GetStartWidthAt(i))+","+N(poly.GetEndWidthAt(i))));
            else if(e is Polyline2d old)s+="|"+old.Closed+"|"+old.PolyType+"|"+string.Join(";",old.Cast<ObjectId>().Select(id=>(Vertex2d)tx.GetObject(id,OpenMode.ForRead)).Select(v=>P(v.Position)+","+N(v.Bulge)));
            else if(e is Arc arc)s+="|"+P(arc.Center)+"|"+P(new Point3d(arc.Normal.X,arc.Normal.Y,arc.Normal.Z))+"|"+N(arc.Radius)+"|"+N(arc.StartAngle)+"|"+N(arc.EndAngle)+"|"+N(arc.Thickness);
            else if(e is DBText t)s+="|"+P(t.Position)+"|"+P(t.AlignmentPoint)+"|"+t.TextString+"|"+N(t.Height)+"|"+N(t.Rotation)+"|"+N(t.WidthFactor)+"|"+Library.SymbolSignature(tx,(TextStyleTableRecord)tx.GetObject(t.TextStyleId,OpenMode.ForRead));
            else if(e is AlignedDimension d){using(var style=d.GetDimstyleData())s+="|"+P(d.XLine1Point)+"|"+P(d.XLine2Point)+"|"+P(d.DimLinePoint)+"|"+(d.UsingDefaultTextPosition?"auto":P(d.TextPosition))+"|"+d.DimensionText+"|"+Library.SymbolSignature(tx,style);}
            else if(e is Table table){s+="|"+P(table.Position)+"|"+table.Rows.Count+"|"+table.Columns.Count;for(int r=0;r<table.Rows.Count;r++){s+="|h="+N(table.Rows[r].Height);for(int c=0;c<table.Columns.Count;c++)s+="|"+table.Cells[r,c].TextString+"|"+N(r==0&&c>0?0:table.Cells[r,c].TextHeight??0)+"|"+N(table.Columns[c].Width);}}
            else if(e is BlockReference b){s+="|"+b.BlockTransform+"|"+b.BlockTableRecord.Handle;foreach(ObjectId attributeId in b.AttributeCollection){var attribute=tx.GetObject(attributeId,OpenMode.ForRead) as AttributeReference;if(attribute!=null)s+="|att:"+attribute.Tag+":"+attribute.TextString+":"+P(attribute.Position);}var block=(BlockTableRecord)tx.GetObject(b.BlockTableRecord,OpenMode.ForRead);if(block.Cast<ObjectId>().Count()>2000)throw new InvalidOperationException("Block nền quá lớn.");foreach(ObjectId id in block){var child=tx.GetObject(id,OpenMode.ForRead) as Entity;if(child==null)continue;s+="|"+(CanReadState(child)?Signature(child,tx):"ignored:"+child.GetType().Name+":"+child.Handle);}}
            else if(e is Circle c)s+="|"+P(c.Center)+"|"+c.Radius;
            else throw new InvalidOperationException("Đối tượng chưa hỗ trợ kiểm tra: "+e.GetType().Name);
            return s;
        }
        internal static string Signature(Entity e,Transaction tx){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(State(e,tx)))).Replace("-","").ToLowerInvariant();}
        internal static string GeometrySignature(Entity entity,Transaction tx){using(var copy=(Entity)entity.Clone()){copy.ColorIndex=256;return Signature(copy,tx);}}
        internal static void RefreshSignature(OutputRef output,Entity entity,Transaction tx){output.Signature=Signature(entity,tx);output.GeometrySignature=GeometryRole(output.Role)?GeometrySignature(entity,tx):null;}
        static bool ByBlockFormatting(Database db,Transaction tx,Project saved,OutputRef output,Entity entity)
        {
            if(!GeometryRole(output.Role)||entity.ColorIndex!=0||string.IsNullOrEmpty(saved.GeometryDefinition))return false;
            var owner=tx.GetObject(entity.OwnerId,OpenMode.ForRead) as BlockTableRecord;
            return owner?.Handle.ToString()==saved.GeometryDefinition&&GeometrySignature(entity,tx)==(output.GeometrySignature??output.Signature);
        }
        static bool CanReadState(Entity e)=>e is Line||e is Polyline||e is Polyline2d||e is Arc||e is Circle||e is DBText||e is AlignedDimension||e is Table||e is BlockReference;
        static bool CanDrawBackground(Entity e)=>e is Line||e is Polyline||e is Polyline2d||e is Arc||e is Circle||e is BlockReference;
        internal static List<BackgroundLine> BackgroundLines(Entity e,Transaction tx,List<string> skipped)
        {
            var result=new List<BackgroundLine>();if(!CanDrawBackground(e)){skipped.Add(e.GetType().Name+" #"+e.Handle);return result;}
            Extract(e,tx,Matrix3d.Identity,result,0,true,skipped);if(result.Count==0)return result;var signature=Signature(e,tx);foreach(var line in result){line.Handle=e.Handle.ToString();line.Signature=signature;line.Caption=e.Layer;}return result;
        }
        internal static void VerifyExisting(Database db,Transaction tx,Project saved)
        {
            VerifyBlock(db,tx,saved);foreach(var o in saved.Outputs){if(Editable(o))continue;var e=Resolve(db,tx,o.Handle);if(e==null||Signature(e,tx)!=o.Signature&&!ByBlockFormatting(db,tx,saved,o,e))throw new InvalidOperationException("Hình móng đã sửa/xóa ngoài addin (#"+o.Handle+" · "+(e?.GetType().Name??"đã xóa")+"). Dùng Khôi phục hình để dựng lại từ dữ liệu, hoặc Xóa toàn bộ để làm lại.");}
            foreach(var b in saved.Background.GroupBy(b=>b.Handle).Select(g=>g.First())){var e=Resolve(db,tx,b.Handle);if(e==null||Signature(e,tx)!=b.Signature)throw new InvalidOperationException("Nền CAD đã thay đổi (#"+b.Handle+"). Chọn lại nền, kiểm tra tuyến móng rồi áp dụng.");}
        }
        internal static List<BackgroundLine> Lines(Entity e,Transaction tx)
        {
            var result=new List<BackgroundLine>();var signature=Signature(e,tx);Extract(e,tx,Matrix3d.Identity,result,0);
            foreach(var line in result){line.Handle=e.Handle.ToString();line.Signature=signature;line.Caption=e.Layer;}return result;
        }
        static void Extract(Entity e,Transaction tx,Matrix3d matrix,List<BackgroundLine> output,int depth,bool background=false,List<string> skipped=null)
        {
            if(depth>8||output.Count>10000)throw new InvalidOperationException("Nền quá lớn hoặc block lồng quá sâu.");
            Action<Point3d,Point3d> add=(a,b)=>{a=a.TransformBy(matrix);b=b.TransformBy(matrix);if(Math.Abs(a.Z-b.Z)>0.01)throw new InvalidOperationException("Nền phải là hình 2D nằm ngang.");output.Add(new BackgroundLine{A=new V(a.X,a.Y),B=new V(b.X,b.Y)});};
            if(e is Line line)add(line.StartPoint,line.EndPoint);
            else if(e is Polyline2d old){var points=old.Cast<ObjectId>().Select(id=>(Vertex2d)tx.GetObject(id,OpenMode.ForRead)).ToArray();if(old.PolyType!=Poly2dType.SimplePoly){if(background){skipped?.Add("Polyline2d fit/spline #"+old.Handle);return;}throw new InvalidOperationException("Chỉ nhận Polyline2d thẳng, không fit/spline.");}for(int i=0;i<points.Length-(old.Closed?0:1);i++){if(Math.Abs(points[i].Bulge)>1e-9){if(!background)throw new InvalidOperationException("Tuyến móng/trục chỉ nhận cạnh thẳng. Cung có thể dùng làm Nền CAD.");SampleCurve(old,old.StartParam+i,old.StartParam+i+1,Math.Abs(4*Math.Atan(points[i].Bulge)),matrix,output);}else add(points[i].Position,points[(i+1)%points.Length].Position);}}
            else if(e is Polyline poly){for(int i=0;i<(poly.Closed?poly.NumberOfVertices:poly.NumberOfVertices-1);i++){if(Math.Abs(poly.GetBulgeAt(i))>1e-9){if(!background)throw new InvalidOperationException("Tuyến móng/trục chỉ nhận cạnh thẳng. Cung có thể dùng làm Nền CAD.");SampleCurve(poly,i,i+1,Math.Abs(4*Math.Atan(poly.GetBulgeAt(i))),matrix,output);}else add(poly.GetPoint3dAt(i),poly.GetPoint3dAt((i+1)%poly.NumberOfVertices));}}
            else if(e is BlockReference block){var record=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);foreach(ObjectId id in record){var child=tx.GetObject(id,OpenMode.ForRead) as Entity;if(child==null)continue;if(background){if(CanDrawBackground(child))Extract(child,tx,matrix*block.BlockTransform,output,depth+1,true,skipped);else skipped?.Add(child.GetType().Name+" #"+child.Handle);}else if(child is Line||child is Polyline||child is BlockReference||child is Circle)Extract(child,tx,matrix*block.BlockTransform,output,depth+1);}}
            else if(e is Arc arc&&background)SampleCurve(arc,arc.StartParam,arc.EndParam,arc.TotalAngle,matrix,output);
            else if(e is Circle curved&&background)SampleCurve(curved,curved.StartParam,curved.EndParam,Math.PI*2,matrix,output);
            else if(e is Circle circle){for(int i=0;i<24;i++)add(circle.Center+new Vector3d(Math.Cos(i*Math.PI/12)*circle.Radius,Math.Sin(i*Math.PI/12)*circle.Radius,0),circle.Center+new Vector3d(Math.Cos((i+1)*Math.PI/12)*circle.Radius,Math.Sin((i+1)*Math.PI/12)*circle.Radius,0));}
            else throw new InvalidOperationException("Chọn Line, Polyline cạnh thẳng hoặc block cột/trục 2D.");
        }
        // Curves are only approximated for reference display/snap, never converted into footing axes.
        // Check chord error after the block transform (including non-uniform scale).
        static void SampleCurve(Curve curve,double from,double to,double sweep,Matrix3d matrix,List<BackgroundLine> output)
        {
            Func<double,Point3d> point=t=>curve.GetPointAtParameter(t).TransformBy(matrix);
            Action<double,double,int> sample=null;sample=(a,b,depth)=>{var p=point(a);var q=point(b);var mid=point((a+b)/2);var chord=p+(q-p)*0.5;if(mid.DistanceTo(chord)>2&&depth<12){sample(a,(a+b)/2,depth+1);sample((a+b)/2,b,depth+1);return;}if(Math.Abs(p.Z-q.Z)>0.01)throw new InvalidOperationException("Nền phải là hình 2D nằm ngang.");if(output.Count>=10000)throw new InvalidOperationException("Nền quá nhiều đoạn. Chọn phạm vi nhỏ hơn.");output.Add(new BackgroundLine{A=new V(p.X,p.Y),B=new V(q.X,q.Y)});};
            int count=Math.Max(1,(int)Math.Ceiling(sweep/(Math.PI/18)));for(int i=0;i<count;i++)sample(from+(to-from)*i/count,from+(to-from)*(i+1)/count,0);
        }
        internal static void EraseOwned(Database db,Transaction tx,Project saved)
        {
            foreach(var output in saved.Outputs){var entity=Resolve(db,tx,output.Handle);if(entity==null)continue;if(entity.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(db)&&entity.OwnerId.Handle.ToString()!=saved.GeometryDefinition)throw new InvalidOperationException("Đối tượng quản lý đã đổi không gian. Kiểm tra #"+output.Handle);tx.GetObject(entity.ObjectId,OpenMode.ForWrite,false,true).Erase();}
            if(saved.GeometryDefinition!=null){var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead);var definition=blocks.Cast<ObjectId>().Select(id=>(BlockTableRecord)tx.GetObject(id,OpenMode.ForRead)).FirstOrDefault(b=>b.Handle.ToString()==saved.GeometryDefinition);if(definition!=null)foreach(ObjectId id in definition){var child=tx.GetObject(id,OpenMode.ForWrite);child.Erase();}}
            var reference=Resolve(db,tx,saved.GeometryReference);if(reference!=null){reference.UpgradeOpen();reference.Erase();}
        }
        internal static Project Clear(Database db,Transaction tx,Project draft,int expected)
        {
            var saved=Load(db,tx);if(saved.Revision!=expected)throw new InvalidOperationException("Dữ liệu DWG đã đổi. Đọc lại trước khi xóa.");EraseOwned(db,tx,saved);
            var clean=Codec.Clone(draft);clean.Footings.Clear();clean.RepeatLabels.Clear();clean.Outputs.Clear();clean.GeometryReference=null;clean.GeometryDefinition=saved.GeometryDefinition;clean.NextNumber=clean.NextBeamNumber=clean.NextPadNumber=clean.NextStairNumber=clean.NextBrickNumber=1;clean.Schema=9;clean.Revision=saved.Revision+1;Save(db,tx,clean);PlanStore.Sync(db,tx,clean);return clean;
        }
        internal static void Apply(Database db,Transaction tx,Project draft,int expected,Library.Resolved assets,bool restore=false)
        {
            var previous=HostApplicationServices.WorkingDatabase;try{HostApplicationServices.WorkingDatabase=db;ApplyCore(db,tx,draft,expected,assets,restore);}finally{HostApplicationServices.WorkingDatabase=previous;}
        }
        static void WriteTables(Database db,Transaction tx,Project draft,Library.Resolved assets,Action<Entity,string,string> put,Func<V,Point3d> point)
        {
            double tableY=draft.Footings.Count==0?0:draft.Footings.SelectMany(f=>f.Outline("lean")).Max(v=>v.Y);
            if(draft.ShowTable)foreach(string group in new[]{"strip","beam","pad","stair","brick"}){var subset=new Project{Footings=draft.Footings.Where(f=>f.Group==group).ToList(),DetailSettings=draft.DetailSettings,SharedNaming=draft.SharedNaming};if(subset.Footings.Count==0)continue;var rows=Schedule.Rows(subset);var table=new Table();table.SetDatabaseDefaults(db);table.SetSize(rows.Length+3,Schedule.Headers.Length);table.SetRowHeight(8*draft.Scale);table.SetColumnWidth(28*draft.Scale);var all=draft.Footings.SelectMany(f=>f.Outline("lean")).ToList();table.Position=point(new V(all.Max(v=>v.X)+1000,tableY));
                table.Cells[0,0].TextString=group=="brick"?"THỐNG KÊ MÓNG GẠCH":group=="beam"?"THỐNG KÊ DẦM MÓNG RIÊNG":group=="pad"?"THỐNG KÊ MÓNG ĐƠN":group=="stair"?"THỐNG KÊ DẦM CHÂN THANG":"THỐNG KÊ CHIỀU DÀI MÓNG";for(int c=0;c<Schedule.Headers.Length;c++)table.Cells[1,c].TextString=Schedule.HeadersFor(group)[c];for(int r=0;r<rows.Length;r++)for(int c=0;c<Schedule.Headers.Length;c++)table.Cells[r+2,c].TextString=rows[r][c];table.Cells[rows.Length+2,1].TextString=group=="pad"?"TỔNG SỐ MÓNG: "+subset.Footings.Count:"TỔNG L (gồm đoạn giao)";table.Cells[rows.Length+2,8].TextString=group=="pad"?"":(subset.Footings.Sum(f=>f.Length)/1000).ToString("0.000",CultureInfo.InvariantCulture);
                for(int r=0;r<table.Rows.Count;r++)for(int c=0;c<table.Columns.Count;c++){table.Cells[r,c].TextHeight=2.5*draft.Scale;table.Cells[r,c].TextStyleId=assets.Ids["text"];}
                table.GenerateLayout();double tableHeight=table.Height;put(table,"annotation",null);tableY-=tableHeight+500;
            }
        }
        static void ApplyCore(Database db,Transaction tx,Project draft,int expected,Library.Resolved assets,bool restore)
        {
            var saved=Load(db,tx);if(saved.Revision!=expected)throw new InvalidOperationException("DWG đã thay đổi dữ liệu móng. Đọc lại trước khi áp dụng.");
            GridReader.Verify(db,tx,draft.Grid);
            // Outputs must match; background is checked against the current draft to permit explicit re-selection.
            var check=Codec.Clone(saved);check.Background=draft.Background;if(restore){check.Outputs.Clear();check.GeometryReference=null;}VerifyExisting(db,tx,check);
            draft.Normalize();var errors=draft.Validate();if(errors.Count>0)throw new InvalidOperationException(string.Join("\n",errors));
            var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
            var output=new PlanOutput(db,tx,draft,saved,restore);output.SetAssets(assets.Ids);
            draft.Outputs.Clear();
            Func<V,Point3d> point=v=>new Point3d(v.X+draft.Origin.X,v.Y+draft.Origin.Y,0);
            Action<Entity,string,string> put=output.Put;
            // Axes and axis dimensions are preview/source data, never duplicated by Apply.
            foreach(string role in new[]{"lean","base","beam"}){if(role=="lean"&&!draft.ShowLean)continue;foreach(var line in Shapes.DrawingLines(draft.Footings,role,draft.DetailSettings))put(new Line(point(line.Item1),point(line.Item2)),role,null);}
            if(draft.ShowSlope)foreach(var slope in Shapes.SlopeNetwork(draft.Footings,draft.DetailSettings))put(new Line(point(slope.Item1),point(slope.Item2)),"slope",null);
            foreach(var f in draft.Footings){
                if(draft.ShowBeamCenter&&(f.BeamOnly||f.Brick!=null)){var center=new Line(point(f.A),point(f.B));put(center,"centerline",f.Id);center.LinetypeId=db.ByLayerLinetype;}
                if(draft.ShowLabel&&draft.IsRepresentative(f)){var text=new DBText{Position=point((f.A+f.B)*0.5+f.Offset(f.LabelOffset)),TextString=f.DisplayLabel,Height=2.5*draft.Scale};put(text,"annotation",f.Id);text.TextStyleId=assets.Ids["text"];}
                if(f.PadOnly){var col=f.ColumnOutline();for(int i=0;i<4;i++){put(new Line(point(col[i]),point(col[(i+1)%4])),"beam",f.Id);if(f.Section.Sloped){var neck=f.NeckOutline();put(new Line(point(neck[i]),point(neck[(i+1)%4])),"beam",f.Id);if(draft.ShowSlope&&(f.Outline("base")[i]-neck[i]).Length>.01)put(new Line(point(f.Outline("base")[i]),point(neck[i])),"slope",f.Id);}}}
            }
            foreach(var label in draft.RepeatLabels){var f=draft.Footings.FirstOrDefault(f=>f.Id==label.FootingId);if(f==null||!draft.ShowLabel)continue;var text=new DBText{Position=point((f.A+f.B)*.5+f.Offset(label.Offset)),TextString=f.DisplayLabel,Height=2.5*draft.Scale};put(text,"annotation-repeat",label.Id);text.TextStyleId=assets.Ids["text"];}
            WriteTables(db,tx,draft,assets,put,point);
            output.Finish();assets.Verify();draft.NeedsApply=false;draft.Revision=saved.Revision+1;Save(db,tx,draft);
            foreach(var o in draft.Outputs){var entity=Resolve(db,tx,o.Handle);if(entity!=null)RefreshSignature(o,entity,tx);}
            Save(db,tx,draft);PlanStore.Sync(db,tx,draft);
        }
    }
}
