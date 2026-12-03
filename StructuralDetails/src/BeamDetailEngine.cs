using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
using W=System.Windows;
using M=System.Windows.Media;
namespace StructuralDetails.Native
{
 internal static partial class CadEngine
 {
  static partial void TryGenerateBeam(Job job,string output,ref bool handled)
  {
   if(job.Template?.Recipe?.Kind!="beam-section"&&job.Template?.Recipe?.Kind!="beam-line")return;
   GenerateBeamDetail(job,output);handled=true;
  }
  static string Ref(DBObject o,string property)=>"%<\\AcObjProp Object("+o.ObjectId.OldIdPtr.ToInt64()+")."+property+" \\f \"%lu2%pr0\">%";
  static void Value(AttributeReference a,string text){if(!a.IsWriteEnabled)a.UpgradeOpen();if(a.HasFields)a.RemoveField();a.TextString=text;}
  static void Bind(AttributeReference a,string code){if(!a.IsWriteEnabled)a.UpgradeOpen();if(a.HasFields)a.RemoveField();using(var f=new Field(code))a.SetField(f);}
  static Dictionary<string,AttributeReference> Attributes(BlockReference b,Transaction tx)=>b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToDictionary(a=>a.Tag,StringComparer.OrdinalIgnoreCase);
  static void GenerateBeamDetail(Job job,string output)
  {
   job.Template.Validate();job.Beam?.Validate();if(job.Beam==null)throw new InvalidOperationException("Thiếu dữ liệu dầm sàn.");
   if(Store.HashFile(job.Asset)!=job.AssetHash)throw new InvalidOperationException("DWG mẫu không đúng hash kho.");
   var t=job.Template;var v=new Dictionary<string,double>(t.Source);foreach(var p in job.Values)v[p.Key]=p.Value;
   v["A"]=job.Beam.DenseSpacing;
   if(v.Values.Any(n=>double.IsNaN(n)||double.IsInfinity(n))||v["S"]!=t.Source["S"]||v["DK"]<=0||v["B"]<=0||v["H"]<=job.Beam.Cover*2||v["L"]<=0)throw new InvalidOperationException("Kiểm tra thông số dầm.");
   if(v["B"]<t.MinB||v["B"]>t.MaxB||v["H"]<t.MinH||v["H"]>=t.MaxH||t.ExactB&&Math.Abs(v["B"]-t.Source["B"])>.01)throw new InvalidOperationException("Tiết diện vượt phạm vi mẫu kho.");
   foreach(var side in new[]{Tuple.Create(job.Beam.LeftLevel,job.Beam.LeftDepth),Tuple.Create(job.Beam.RightLevel,job.Beam.RightDepth)})
    if(side.Item1.HasValue&&(side.Item1.Value-side.Item2>v["LEVEL"]+.05 || side.Item1.Value<v["LEVEL"]-v["H"]-.05))throw new InvalidOperationException("Cốt tai sàn đang tách khỏi thân dầm. Kiểm tra cốt dầm và sàn trước khi xuất.");
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(job.Asset,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);var previous=HostApplicationServices.WorkingDatabase;
    try{HostApplicationServices.WorkingDatabase=db;using(var tx=db.TransactionManager.StartTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var ids=model.Cast<ObjectId>().ToList();
     var title=Resolve(db,tx,t.Recipe.Title) as BlockReference??throw new InvalidOperationException("Mẫu thiếu block tên.");
     if(!t.Recipe.PadObjects.TryGetValue("beam-core",out var coreHandle))throw new InvalidOperationException("Mẫu chưa hiệu chuẩn thân dầm.");
     var core=Resolve(db,tx,coreHandle) as BlockReference??throw new InvalidOperationException("Thiếu block động thân dầm.");
     double S=t.Source["S"],cx=t.Recipe.OriginX,top=t.Recipe.OriginY;
     double X(double x)
     {
      double sign=x<cx?-1:1,dist=Math.Abs(x-cx),old=t.Source["B"]*S/2,next=v["B"]*S/2;
      return cx+sign*(dist>=old-job.Beam.Cover*S?next-(old-dist):dist/Math.Max(1,old-job.Beam.Cover*S)*(next-job.Beam.Cover*S));
     }
     double Y(double y)
     {
      double old=t.Source["H"]*S,next=v["H"]*S,dist=top-y,c=job.Beam.Cover*S;
      if(dist<=c)return y;if(dist>=old-c)return y-(next-old);
      return top-c-(dist-c)*(next-2*c)/(old-2*c);
     }
     Func<Point3d,Point3d> map=p=>new Point3d(X(p.X),Y(p.Y),p.Z);
     foreach(var id in ids)
     {
      var e=(Entity)tx.GetObject(id,OpenMode.ForWrite);if(e.ObjectId==core.ObjectId)continue;
      Move(e,tx,map,false);
     }
     foreach(DynamicBlockReferenceProperty property in core.DynamicBlockReferencePropertyCollection)
     {
      if(property.ReadOnly)continue;
      if(property.PropertyName=="CAO DAM")property.Value=v["H"]*S;
      if(property.PropertyName=="RONG DAM")property.Value=v["B"]*S;
      if(property.PropertyName=="KI HIEU")property.Value="KH-7";
     }
     // Keep the calibrated native dynamic driver and IDs; draw the actual section envelope independently.
     // This avoids a fixed visibility-state slab thickness controlling the engineering geometry.
     core.UpgradeOpen();core.Visible=false;
     var master=Attributes(title,tx);
     foreach(var p in new Dictionary<string,string>{{"TCK",job.Code},{"CD",v["L"].ToString("0.###",CultureInfo.InvariantCulture)},{"SL",v["Q"].ToString("0")},{"DK",v["DK"].ToString("0.###",CultureInfo.InvariantCulture)},{"COS",(v["LEVEL"]/1000).ToString("+0.###;-0.###;0",CultureInfo.InvariantCulture)}})
      if(master.TryGetValue(p.Key,out var a))Value(a,p.Value);
     foreach(var id in ids)foreach(var obj in Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx))
      if(obj is AttributeReference a && !a.HasFields && (a.Tag=="THEPDAI"||a.Tag=="KCTHEPDAI"))Value(a,a.Tag=="THEPDAI"?"A"+job.Beam.DenseSpacing:job.Beam.DenseSpacing.ToString("0.###",CultureInfo.InvariantCulture));
     foreach(var id in ids)foreach(var obj in Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx).Where(o=>o.HasFields))
     {
      var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForWrite);
      field.SetFieldCode(System.Text.RegularExpressions.Regex.Replace(field.GetFieldCode(FieldCodeFlags.AddMarkers),@"/\s*"+System.Text.RegularExpressions.Regex.Escape(t.Source["A"].ToString("0.########",CultureInfo.InvariantCulture))+@"(?![\d.])","/"+job.Beam.DenseSpacing.ToString("0.########",CultureInfo.InvariantCulture)));
     }
     var steelTemplate=Protocol.Json.Copy(t);Rebars(db,tx,model,steelTemplate,v,ids);
     DrawSection(db,tx,model,core.LayerId,cx,top,v["B"]*S,v["H"]*S,v["LEVEL"],S,job.Beam);
     if(job.Beam.Longitudinal)DrawLongitudinal(db,tx,model,t,ids,title,master,v,job.Beam);
     Evaluate(db,tx,model.Cast<ObjectId>());
     if(title.ExtensionDictionary.IsNull)title.CreateExtensionDictionary();var dict=(DBDictionary)tx.GetObject(title.ExtensionDictionary,OpenMode.ForWrite);var record=new Xrecord();dict.SetAt("BEAM_DETAIL_INPUT",record);tx.AddNewlyCreatedDBObject(record,true);
     using(var buffer=new ResultBuffer()){var json=Protocol.Json.Write(job.Beam);for(int i=0;i<json.Length;i+=120)buffer.Add(new TypedValue(1,json.Substring(i,Math.Min(120,json.Length-i))));record.Data=buffer;}
     tx.Commit();
    }db.SaveAs(output,DwgVersion.AC1032);}finally{HostApplicationServices.WorkingDatabase=previous;}
   }
  }
  static void DrawSection(Database db,Transaction tx,BlockTableRecord model,ObjectId layer,double cx,double top,double width,double height,double level,double scale,BeamDetailInput data)
  {
   M.Geometry area=new M.RectangleGeometry(new W.Rect(cx-width/2,top-height,width,height));
   foreach(bool left in new[]{true,false})
   {
    var z=left?data.LeftLevel:data.RightLevel;if(!z.HasValue)continue;double depth=(left?data.LeftDepth:data.RightDepth)*scale;
    double y=top+(z.Value-level)*scale,edge=cx+(left?-1:1)*width/2,w=data.WingWidth*scale;
    area=M.Geometry.Combine(area,new M.RectangleGeometry(new W.Rect(left?edge-w:edge,y-depth,w,depth)),M.GeometryCombineMode.Union,null);
   }
   foreach(var figure in area.GetFlattenedPathGeometry(.01,M.ToleranceType.Absolute).Figures)
   {
    var points=new List<W.Point>{figure.StartPoint};foreach(var segment in figure.Segments){if(segment is M.PolyLineSegment p)points.AddRange(p.Points);else if(segment is M.LineSegment l)points.Add(l.Point);}
    for(int i=points.Count-1;i>0;i--)if((points[i]-points[i-1]).Length<.000001)points.RemoveAt(i);
    if(points.Count>1&&(points.Last()-points[0]).Length<.000001)points.RemoveAt(points.Count-1);
    var poly=new Polyline();for(int i=0;i<points.Count;i++)poly.AddVertexAt(i,new Point2d(points[i].X,points[i].Y),0,0,0);poly.Closed=true;poly.LayerId=layer;model.AppendEntity(poly);tx.AddNewlyCreatedDBObject(poly,true);
   }
  }
  static void DrawLongitudinal(Database db,Transaction tx,BlockTableRecord model,Template template,List<ObjectId> originals,BlockReference title,Dictionary<string,AttributeReference> master,Dictionary<string,double> v,BeamDetailInput data)
  {
   double scale=v["S"],x=template.Recipe.OriginX,y=template.Recipe.OriginY+v["H"]*scale+1800*scale;
   var sampleDim=originals.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<RotatedDimension>().FirstOrDefault();
   var samples=originals.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Where(b=>b.AttributeCollection.Cast<ObjectId>().Select(a=>(AttributeReference)tx.GetObject(a,OpenMode.ForRead)).Any(a=>a.Tag=="SH")).ToArray();
   var layer=Resolve(db,tx,template.Recipe.PadObjects["beam-core"]).LayerId;
   var annotationLayer=title.LayerId;
   var steelLayer=template.Recipe.TopBars.Select(h=>Resolve(db,tx,h)).FirstOrDefault(e=>e!=null)?.LayerId??layer;
   var textStyle=master.Values.FirstOrDefault()?.TextStyleId??db.Textstyle;
   void Add(Entity e,bool concrete=false){e.LayerId=concrete?layer:e is Dimension?sampleDim?.LayerId??annotationLayer:e is DBText||e is MText||e is Leader||e is BlockReference?annotationLayer:steelLayer;model.AppendEntity(e);tx.AddNewlyCreatedDBObject(e,true);}
   void Text(string text,double xx,double yy){Add(new DBText{TextString=text,Position=new Point3d(xx,yy,0),Height=45*scale,TextStyleId=textStyle});}
   Line Bar(double a,double b,double yy,bool concrete=false){var line=new Line(new Point3d(a,yy,0),new Point3d(b,yy,0));Add(line,concrete);return line;}
   RotatedDimension Dim(double a,double b,double yy,string label=null)
   {
    var dim=new RotatedDimension(0,new Point3d(a,y,0),new Point3d(b,y,0),new Point3d(a,yy,0),label??"",sampleDim?.DimensionStyle??db.Dimstyle);dim.Dimlfac=1/scale;Add(dim);dim.RecomputeDimensionBlock(true);return dim;
   }
   void Tag(string role,int number,Entity geometry,double xx,double yy,int count,double spacing=0,Line hookLeft=null,Line hookRight=null)
   {
    var sample=samples.FirstOrDefault(b=>Attributes(b,tx).TryGetValue("SH",out var a)&&a.TextString==(role=="bottom"?"1":role=="top"?"2":"3"))??samples.FirstOrDefault();
    if(sample==null)throw new InvalidOperationException("Mẫu thiếu tag thép.");
    var block=new BlockReference(new Point3d(xx,yy,0),sample.BlockTableRecord){ScaleFactors=sample.ScaleFactors,Rotation=sample.Rotation};Add(block);
    foreach(var original in Attributes(sample,tx).Values)
    {
     var a=(AttributeReference)original.Clone();a.TransformBy(Matrix3d.Displacement(block.Position-sample.Position));block.AttributeCollection.AppendAttribute(a);tx.AddNewlyCreatedDBObject(a,true);
    }
    var attrs=Attributes(block,tx);
    foreach(var a in attrs.Values)
    {
     if(a.Tag=="CK")Bind(a,Ref(master["TCK"],"TextString"));
     else if(a.Tag=="SLCK")Bind(a,Ref(master["SL"],"TextString"));
     else if(a.Tag=="DK") {if(role=="stirrup")Value(a,v["STIRRUP"].ToString("0.###",CultureInfo.InvariantCulture));else Bind(a,Ref(master["DK"],"TextString"));}
     else if(a.Tag=="SH")Value(a,number.ToString());
     else if(a.Tag=="HD"&&role!="stirrup")Value(a,hookLeft!=null||hookRight!=null?"1":"2");
     else if(a.Tag=="SL") {if(role=="stirrup")Bind(a,"%<\\AcExpr ("+Ref(geometry,"Measurement")+"/"+spacing.ToString(CultureInfo.InvariantCulture)+") \\f \"%lu2%pr0\">%");else Value(a,count.ToString());}
     else if(a.Tag=="L1")Bind(a,geometry is Curve?"%<\\AcExpr ("+Ref(geometry,"Length")+"/"+scale.ToString(CultureInfo.InvariantCulture)+") \\f \"%lu2%pr0\">%":Ref(geometry,"Measurement"));
     else if(a.Tag=="THEPDAI")Value(a,role=="stirrup"?"A"+spacing:"");
     else if((a.Tag=="L2"&&hookLeft!=null)||(a.Tag=="L3"&&hookRight!=null))
      Bind(a,"%<\\AcExpr ("+Ref(a.Tag=="L2"?hookLeft:hookRight,"Length")+"/"+scale.ToString(CultureInfo.InvariantCulture)+") \\f \"%lu2%pr0\">%");
     else if(a.Tag.StartsWith("L"))Value(a,"");
    }
   }
   double total=data.Spans.Sum(s=>s.Length),start=x-data.Spans[0].LeftSupport*scale/2,end=x+(total+data.Spans.Last().RightSupport/2)*scale;
   double outlineStation=0;BeamSpan prior=null;
   foreach(var span in data.Spans)
   {
    double a=x+outlineStation*scale,b=a+span.Length*scale,yy=y+(span.Level-v["LEVEL"])*scale;
    if(prior==null)a=start;if(span==data.Spans.Last())b=end;
    Bar(a,b,yy,true);Bar(a,b,yy-span.H*scale,true);
    if(prior!=null){Bar(a,a,yy);var topStep=new Line(new Point3d(a,y+(prior.Level-v["LEVEL"])*scale,0),new Point3d(a,yy,0));Add(topStep);Add(new Line(new Point3d(a,y+(prior.Level-v["LEVEL"]-prior.H)*scale,0),new Point3d(a,yy-span.H*scale,0)));}
    prior=span;outlineStation+=span.Length;
   }
   Polyline Continuous(bool lower)
   {
    var poly=new Polyline();int index=0;double cursor=0;
    foreach(var span in data.Spans)
    {
     double a=x+cursor*scale,b=a+span.Length*scale,yy=y+(span.Level-v["LEVEL"]-(lower?span.H-data.Cover:data.Cover))*scale;
     if(index==0)a=start+data.Cover*scale;if(span==data.Spans.Last())b=end-data.Cover*scale;
     poly.AddVertexAt(index++,new Point2d(a,yy),0,0,0);poly.AddVertexAt(index++,new Point2d(b,yy),0,0,0);cursor+=span.Length;
    }
    Add(poly);return poly;
   }
   var bottom=Continuous(true);Tag("bottom",1,bottom,(start+end)/2,y-v["H"]*scale-120*scale,(int)v["BOTTOMCOUNT"]);
   var top=Continuous(false);
   Line Hook(Point3d point,double height){var hook=new Line(point,point-new Vector3d(0,(height-2*data.Cover)*scale,0));Add(hook);return hook;}
   var topLeftHook=Hook(top.StartPoint,data.Spans.First().H);var topRightHook=Hook(top.EndPoint,data.Spans.Last().H);
   Tag("top",2,top,(start+end)/2,y+500*scale,(int)v["TOPCOUNT"],0,topLeftHook,topRightHook);
   double station=0;int mark=3;
   for(int i=0;i<data.Spans.Count;i++)
   {
    var span=data.Spans[i];double a=x+station*scale,b=a+span.Length*scale;
    void Support(double center,double width,string label)
    {
     double yy=y+(span.Level-v["LEVEL"])*scale;
     foreach(int sign in new[]{-1,1})Add(new Line(new Point3d(center+sign*width*scale/2,yy+50*scale,0),new Point3d(center+sign*width*scale/2,yy-span.H*scale-70*scale,0)));
     Add(new Line(new Point3d(center,yy+100*scale,0),new Point3d(center,yy-span.H*scale-450*scale,0)));
     Add(new Circle(new Point3d(center,yy-span.H*scale-450*scale,0),Vector3d.ZAxis,75*scale));
     Text(label,center-25*scale,yy-span.H*scale-470*scale);
    }
    Support(a,span.LeftSupport,span.LeftAxis??(i+1).ToString());Dim(a,b,y-v["H"]*scale-200*scale);
    if(i==data.Spans.Count-1)Support(b,span.RightSupport,span.RightAxis??(i+2).ToString());
    double q=span.Reinforcement;
    if(span.Through)
    {
     var dim=Dim(a,b,y+1000*scale);Tag("stirrup",mark++,dim,(a+b)/2,y+1300*scale,0,data.DenseSpacing);
    }
    else
    {
     var dl=Dim(a,a+q*scale,y+1000*scale);Tag("stirrup",mark++,dl,a+q*scale/2,y+1300*scale,0,data.DenseSpacing);
     var dr=Dim(b-q*scale,b,y+1000*scale);Tag("stirrup",mark++,dr,b-q*scale/2,y+1300*scale,0,data.DenseSpacing);
     if(span.Length>2*q){var dm=Dim(a+q*scale,b-q*scale,y+1000*scale);Tag("stirrup",mark++,dm,(a+b)/2,y+1300*scale,0,data.NormalSpacing);}
    }
    station+=span.Length;
   }
   // One layer / common DK: merge contiguous support reinforcement, including short spans.
   var intervals=new List<Tuple<double,double,double>>();double cursor=0;
   foreach(var span in data.Spans)
   {
    if(span.Through)intervals.Add(Tuple.Create(cursor,cursor+span.Length,span.Level));
    else {intervals.Add(Tuple.Create(cursor,cursor+span.Reinforcement,span.Level));intervals.Add(Tuple.Create(cursor+span.Length-span.Reinforcement,cursor+span.Length,span.Level));}
    cursor+=span.Length;
   }
   var merged=new List<Tuple<double,double,double>>();
   foreach(var item in intervals.OrderBy(i=>i.Item1))
   {
    var last=merged.LastOrDefault();if(last!=null && Math.Abs(last.Item3-item.Item3)<.01 && item.Item1<=last.Item2+.01)
       merged[merged.Count-1]=Tuple.Create(last.Item1,Math.Max(last.Item2,item.Item2),last.Item3);
    else merged.Add(item);
   }
   foreach(var item in merged)
   {
    double a=x+item.Item1*scale,b=x+item.Item2*scale,yy=y+(item.Item3-v["LEVEL"])*scale+100*scale;
    if(item.Item1<.01)a=start+data.Cover*scale;if(Math.Abs(item.Item2-total)<.01)b=end-data.Cover*scale;
    var bar=Bar(a,b,yy);Line hl=null,hr=null;
    if(item.Item1<.01)hl=Hook(bar.StartPoint,data.Spans.First().H);
    if(Math.Abs(item.Item2-total)<.01)hr=Hook(bar.EndPoint,data.Spans.Last().H);
    Tag("top",mark++,bar,(a+b)/2,yy+550*scale,1,0,hl,hr);
   }
   // A support section accompanies the original calibrated midspan section.
   double mcX=x+1600*scale,mcY=template.Recipe.OriginY;
   DrawSection(db,tx,model,layer,mcX,mcY,v["B"]*scale,v["H"]*scale,v["LEVEL"],scale,data);
   Text("MC GỐI",mcX-v["B"]*scale/2,mcY+300*scale);
   Text("MC NHỊP",template.Recipe.OriginX-v["B"]*scale/2,mcY+300*scale);
   foreach(bool upper in new[]{true,false})
   {
    int count=(int)v[upper?"TOPCOUNT":"BOTTOMCOUNT"]+(upper?1:0);
    double yy=mcY-(upper?data.Cover:v["H"]-data.Cover)*scale;
    for(int i=0;i<count;i++)
    {
     double xx=count==1?mcX:mcX-(v["B"]/2-data.Cover)*scale+(v["B"]-2*data.Cover)*scale*i/(count-1);
     Add(new Circle(new Point3d(xx,yy,0),Vector3d.ZAxis,v["DK"]*scale/2));
    }
    var leader=new Leader();leader.AppendVertex(new Point3d(mcX,yy,0));leader.AppendVertex(new Point3d(mcX+(v["B"]/2+150)*scale,yy+150*scale,0));Add(leader);
    var text=new MText{Location=new Point3d(mcX+(v["B"]/2+150)*scale,yy+150*scale,0),TextHeight=45*scale,TextStyleId=textStyle};Add(text);
    using(var field=new Field(count+"%%c"+Ref(master["DK"],"TextString")))text.SetField(field);
   }
   var bw=new RotatedDimension(0,new Point3d(mcX-v["B"]*scale/2,mcY-v["H"]*scale,0),new Point3d(mcX+v["B"]*scale/2,mcY-v["H"]*scale,0),new Point3d(mcX,mcY-(v["H"]+150)*scale,0),"",sampleDim?.DimensionStyle??db.Dimstyle){Dimlfac=1/scale};Add(bw);bw.RecomputeDimensionBlock(true);
   var bh=new RotatedDimension(Math.PI/2,new Point3d(mcX-v["B"]*scale/2,mcY-v["H"]*scale,0),new Point3d(mcX-v["B"]*scale/2,mcY,0),new Point3d(mcX-(v["B"]/2+150)*scale,mcY,0),"",sampleDim?.DimensionStyle??db.Dimstyle){Dimlfac=1/scale};Add(bh);bh.RecomputeDimensionBlock(true);
   Dim(start,end,y-v["H"]*scale-600*scale);
  }
 }
}
