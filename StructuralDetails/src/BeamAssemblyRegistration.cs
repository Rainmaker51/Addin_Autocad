using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace StructuralDetails.Native
{
 internal static partial class CadEngine
 {
  static string BeamBlockName(BlockReference b,Transaction tx)=>((BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead)).Name;
  static List<Entity> BeamFieldTargets(AttributeReference a,Transaction tx)
  {
   var list=new List<Entity>();if(a==null||!a.HasFields)return list;
   var field=(Field)tx.GetObject(a.GetField(),OpenMode.ForRead);
   foreach(System.Text.RegularExpressions.Match match in Regex.Matches(field.GetFieldCode(FieldCodeFlags.AddMarkers),@"Object\((\d+)\)"))
   {var obj=tx.GetObject(new ObjectId(new IntPtr(long.Parse(match.Groups[1].Value))),OpenMode.ForRead) as Entity;if(obj!=null)list.Add(obj);}
   return list;
  }
  internal static Tuple<Template,string> RegisterBeamAssembly(string sourceFile,string directory)
  {
   Directory.CreateDirectory(directory);
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(sourceFile,FileOpenMode.OpenForReadAndAllShare,true,null);
    using(var tx=db.TransactionManager.StartOpenCloseTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
     var entities=model.Cast<ObjectId>().Select(id=>(Entity)tx.GetObject(id,OpenMode.ForRead)).Where(e=>!(e is DBPoint)&&!(e is Wipeout)&&!(e is AttributeDefinition)).ToArray();
     var blocks=entities.OfType<BlockReference>().ToArray();
     var titles=blocks.Where(b=>Attributes(b,tx).ContainsKey("TCK")).ToArray();
     if(titles.Length!=1)throw new InvalidOperationException("Chọn DWG chứa đúng một cụm dầm chính đầy đủ, gồm công xôn và các mặt cắt.");
     var title=titles[0];var axes=blocks.Where(b=>BeamBlockName(b,tx)=="QA_KH_TRUC").OrderBy(b=>b.Position.X).ToArray();
     if(axes.Length<3)throw new InvalidOperationException("Mẫu cần ít nhất hai nhịp và ba trục để nhận cụm nhịp/gối.");
     var tags=blocks.Where(b=>Attributes(b,tx).ContainsKey("L1")&&Attributes(b,tx).ContainsKey("SH")&&BeamBlockName(b,tx)!="DH_TAGTHEPDAI").ToArray();
     BlockReference Tag(string mark)=>tags.Single(b=>Attributes(b,tx)["SH"].TextString==mark);
     Entity Target(BlockReference b,string key)=>BeamFieldTargets(Attributes(b,tx)[key],tx).FirstOrDefault(e=>e is Curve)??throw new InvalidOperationException("Tag thép thiếu FIELD hình học "+key);
     var topTag=Tag("2");var bottomTag=Tag("1");var mainLine=Target(topTag,"L1") as Line??throw new InvalidOperationException("Thép chủ mẫu phải có đoạn thẳng nguồn.");
     double x1=Math.Min(mainLine.StartPoint.X,mainLine.EndPoint.X),x2=Math.Max(mainLine.StartPoint.X,mainLine.EndPoint.X);
     var heightDim=entities.OfType<RotatedDimension>().Where(d=>Math.Abs(Math.Sin(d.Rotation))>.9&&d.Measurement>100&&d.Measurement<2000&&d.DimLinePoint.Y>mainLine.StartPoint.Y-1000).OrderBy(d=>Math.Abs(d.Measurement-400)).FirstOrDefault()??throw new InvalidOperationException("Thiếu dim H trên hình dọc.");
     double h=heightDim.Measurement,top=Math.Max(heightDim.XLine1Point.Y,heightDim.XLine2Point.Y);
     double lineScale=Math.Abs(heightDim.XLine2Point.Y-heightDim.XLine1Point.Y)/h;
     if(Math.Abs(lineScale-1)>.001)throw new InvalidOperationException("Mẫu dọc cần hình học mm tỷ lệ 1 như Mau dam co Cong Xon.dwg.");
     var recipe=new BeamAssemblyRecipe{FirstAxis=axes.First().Position.X,LastAxis=axes.Last().Position.X,Top=top,Height=h};
     BeamNativePart Part(string role,IEnumerable<Entity> es,double a,double b,double ytop=double.NaN,double ybottom=double.NaN)
     {
      var p=new BeamNativePart{Role=role,Handles=es.Select(e=>e.Handle.ToString()).Distinct().ToList(),X1=a,X2=b,Top=double.IsNaN(ytop)?top:ytop,Bottom=double.IsNaN(ybottom)?top-h:ybottom};recipe.Parts.Add(p);return p;
     }
     var bottomLine=entities.OfType<Curve>().Where(e=>e.Layer==mainLine.Layer&&e!=mainLine&&Math.Abs(e.GeometricExtents.MinPoint.Y-e.GeometricExtents.MaxPoint.Y)<.1&&Math.Abs(e.GeometricExtents.MinPoint.Y-(top-h+25))<2&&e.GeometricExtents.MaxPoint.X-e.GeometricExtents.MinPoint.X>(x2-x1)*.9).FirstOrDefault()??throw new InvalidOperationException("Mẫu thiếu nét thép chủ dưới.");
     var mainEntities=new Entity[]{mainLine,bottomLine,Target(topTag,"L2"),Target(topTag,"L3"),topTag,bottomTag}.Distinct().ToList();
     var main=Part("main",mainEntities,x1,x2);main.Objects["line"]=mainLine.Handle.ToString();main.Objects["top-tag"]=topTag.Handle.ToString();main.Objects["bottom-tag"]=bottomTag.Handle.ToString();main.Objects["left-hook"]=Target(topTag,"L2").Handle.ToString();main.Objects["right-hook"]=Target(topTag,"L3").Handle.ToString();
     main.Objects["bottom-line"]=bottomLine.Handle.ToString();
     var body=entities.Where(e=>!mainEntities.Contains(e)&&(
      e is Polyline p&&p.Closed&&p.GeometricExtents.MaxPoint.X-p.GeometricExtents.MinPoint.X>recipe.LastAxis-recipe.FirstAxis&&Math.Abs(p.GeometricExtents.MaxPoint.Y-top)<2||
      e is RotatedDimension d&&Math.Abs(Math.Sin(d.Rotation))>.9&&Math.Abs(d.Measurement-h)<.01&&d.DimLinePoint.Y>top-h-500||
      e is BlockReference b&&BeamBlockName(b,tx)=="QA_KH_COS"&&b.Position.Y>top-h-500)).ToList();
     if(body.Count<2)throw new InvalidOperationException("Không nhận đủ nét bê tông/cốt/dim H của mẫu.");Part("body",body,x1-25,x2+25);
     foreach(var tag in tags.Where(b=>b!=topTag&&b!=bottomTag))
     {
      var attrs=Attributes(tag,tx);var bar=Target(tag,"L1") as Curve;var bounds=bar.GeometricExtents;var hasHook=attrs.TryGetValue("L2",out var l2)&&l2.HasFields;
      var p=Part(hasHook?"reinforcement-hook":"reinforcement-straight",new Entity[]{bar,tag},bounds.MinPoint.X,bounds.MaxPoint.X);p.Objects["line"]=bar.Handle.ToString();p.Objects["tag"]=tag.Handle.ToString();
      if(hasHook)p.Objects["hook"]=Target(tag,"L2").Handle.ToString();
      foreach(var notch in entities.OfType<Curve>().Where(e=>e!=bar&&(e is Line||e is Polyline poly&&!poly.Closed)&&e.Layer==bar.Layer&&e.GeometricExtents.MaxPoint.X-e.GeometricExtents.MinPoint.X<150&&e.GeometricExtents.MaxPoint.Y-e.GeometricExtents.MinPoint.Y<150&&Math.Abs(e.GeometricExtents.MaxPoint.Y-mainLine.StartPoint.Y)<2&&Math.Min(Math.Abs(e.GeometricExtents.MaxPoint.X-bounds.MaxPoint.X),Math.Abs(e.GeometricExtents.MinPoint.X-bounds.MinPoint.X))<2))
      {p.Handles.Add(notch.Handle.ToString());p.Objects["break-"+notch.Handle]=notch.Handle.ToString();}
     }
     var tie=blocks.First(b=>BeamBlockName(b,tx)=="DH_TAGTHEPDAI"&&Attributes(b,tx)["KCTHEPDAI"].TextString=="150");
     var tieDim=BeamFieldTargets(Attributes(tie,tx)["SL"],tx).OfType<RotatedDimension>().First();
     var tiePart=Part("tie",new Entity[]{tie,tieDim},Math.Min(tieDim.XLine1Point.X,tieDim.XLine2Point.X),Math.Max(tieDim.XLine1Point.X,tieDim.XLine2Point.X));tiePart.Objects["tag"]=tie.Handle.ToString();tiePart.Objects["dim"]=tieDim.Handle.ToString();
     var horizontal=entities.OfType<RotatedDimension>().Where(d=>Math.Abs(Math.Sin(d.Rotation))<.1&&d.DimLinePoint.Y<top-h&&d.DimLinePoint.Y>top-3500).ToArray();
     var spanDim=horizontal.First(d=>Math.Abs(d.Measurement-(axes[1].Position.X-axes[0].Position.X))<.01);
     var totalDim=horizontal.OrderByDescending(d=>d.Measurement).First();
     Part("span-dim",new[]{spanDim},Math.Min(spanDim.XLine1Point.X,spanDim.XLine2Point.X),Math.Max(spanDim.XLine1Point.X,spanDim.XLine2Point.X));
     Part("total-dim",new[]{totalDim},Math.Min(totalDim.XLine1Point.X,totalDim.XLine2Point.X),Math.Max(totalDim.XLine1Point.X,totalDim.XLine2Point.X));
     var endDim=horizontal.Where(d=>Math.Abs(d.Measurement-1110)<.1||Math.Abs(d.Measurement-110)<.1).OrderBy(d=>d.DimLinePoint.X).FirstOrDefault();
     if(endDim==null)throw new InvalidOperationException("Mẫu thiếu dim đầu dầm từ tim gối.");
     Part("end-dim",new[]{endDim},Math.Min(endDim.XLine1Point.X,endDim.XLine2Point.X),Math.Max(endDim.XLine1Point.X,endDim.XLine2Point.X));
     // A complete internal support is copied; its axis and both faces move together.
     double axis=axes[1].Position.X;
     var support=entities.Where(e=>
     {
      if(e is BlockReference b)return b==axes[1];
      if(!(e is Line||e is Polyline||e is RotatedDimension))return false;
      var box=e.GeometricExtents;return box.MaxPoint.X-box.MinPoint.X<900&&Math.Abs((box.MinPoint.X+box.MaxPoint.X)/2-axis)<300&&box.MinPoint.Y>top-3300&&box.MaxPoint.Y<top+3000&&!(e is RotatedDimension d&&Math.Abs(d.Measurement-220)>.01);
     }).ToList();
     var supportPart=Part("support",support,axis-110,axis+110);supportPart.Objects["axis"]=axes[1].Handle.ToString();
     var cuts=blocks.Where(b=>BeamBlockName(b,tx)=="QA_GC_MC").OrderBy(b=>b.Position.X).ThenByDescending(b=>b.Position.Y).ToArray();
     var firstCut=cuts[0];Part("cut",cuts.Where(b=>Math.Abs(b.Position.X-firstCut.Position.X)<.1),firstCut.Position.X,firstCut.Position.X);
     // Section boundaries follow the actual section labels rather than fixed handles/coordinates.
     var labels=entities.OfType<DBText>().Where(e=>Regex.IsMatch(e.TextString,@"^\d-\d$")&&e.Position.Y<top-1000).OrderBy(e=>e.Position.X).ToArray();
     if(labels.Length<2)throw new InvalidOperationException("Mẫu thiếu mặt cắt ngang đầy đủ.");
     foreach(int index in new[]{0,1})
     {
      double left=index==0?double.NegativeInfinity:(labels[index-1].Position.X+labels[index].Position.X)/2;
      double right=index==labels.Length-1?double.PositiveInfinity:(labels[index].Position.X+labels[index+1].Position.X)/2;
      var section=entities.Where(e=>e!=title).Where(e=>{var c=Center(e);return c.X>=left&&c.X<right&&c.Y<top-3300&&c.Y>title.Position.Y+100;}).ToList();
      if(!section.Contains(labels[index]))section.Add(labels[index]);
      var dims=section.OfType<RotatedDimension>().ToArray();var hd=dims.Where(d=>Math.Abs(Math.Sin(d.Rotation))>.9).OrderByDescending(d=>d.Measurement).First();
      var wd=dims.Where(d=>Math.Abs(Math.Sin(d.Rotation))<.1).OrderByDescending(d=>d.Measurement).First();
      if(Math.Abs(wd.Measurement-220)>.1)throw new InvalidOperationException("Mặt cắt mẫu phải có b=220.");
      var p=Part(index==0?"section-reinforced":"section-plain",section,Math.Min(wd.XLine1Point.X,wd.XLine2Point.X),Math.Max(wd.XLine1Point.X,wd.XLine2Point.X),Math.Max(hd.XLine1Point.Y,hd.XLine2Point.Y),Math.Min(hd.XLine1Point.Y,hd.XLine2Point.Y));p.Objects["label"]=labels[index].Handle.ToString();
      var wingDepths=section.OfType<Polyline>().Where(poly=>poly.Closed&&poly.GeometricExtents.MaxPoint.X-poly.GeometricExtents.MinPoint.X>p.X2-p.X1+1).SelectMany(poly=>Enumerable.Range(0,poly.NumberOfVertices).Select(i=>poly.GetPoint3dAt(i))).Where(point=>(point.X<p.X1-.1||point.X>p.X2+.1)&&point.Y<=p.Top+.1&&point.Y>=p.Bottom).Select(point=>p.Top-point.Y).ToArray();
      p.FixedTopDepth=wingDepths.Length>0?wingDepths.Max():120*(p.Top-p.Bottom)/h;
     }
     recipe.Validate();
     var t=new Template{Category="beam-slab",Family="beam-slab-line",Form="any",Name="Dầm chính b220 · cụm mẫu đầy đủ",BeamWidth=220,MinB=220,MaxB=220,MinH=150,MaxH=2000,ExactB=true,TemplateRole="prototype"};
     t.Source["B"]=t.Source["BD"]=220;t.Source["H"]=h;t.Source["S"]=1;t.Source["TOPCOUNT"]=2;t.Source["BOTTOMCOUNT"]=3;t.Source["STIRRUP"]=6;t.Source["A"]=150;t.Source["L"]=x2-x1+50;
     var master=Attributes(title,tx);t.Source["LEVEL"]=double.Parse(master["COS"].TextString,CultureInfo.InvariantCulture)*1000;
     t.Recipe.Kind="beam-line";t.Recipe.Title=title.Handle.ToString();t.Recipe.BeamAssembly=recipe;t.Recipe.OriginX=recipe.FirstAxis;t.Recipe.OriginY=top;
     t.Recipe.BeamExample=new BeamDetailInput{Longitudinal=true,LeftCantilever=recipe.FirstAxis-(x1-25),RightCantilever=x2+25-recipe.LastAxis};
     for(int i=0;i<axes.Length-1;i++)t.Recipe.BeamExample.Spans.Add(new BeamSpan{Length=axes[i+1].Position.X-axes[i].Position.X,B=220,H=h,Level=t.Source["LEVEL"],LeftAxis=Attributes(axes[i],tx)["TRUC"].TextString,RightAxis=Attributes(axes[i+1],tx)["TRUC"].TextString});
     var file=Path.Combine(directory,"beam-main-b220.dwg");var captured=Capture(db,entities.Select(e=>e.ObjectId),t,file);captured.Recipe.GeometryRevision=6;captured.Validate();
     Generate(new Job{Template=captured,Asset=file,AssetHash=Store.HashFile(file),Code="THU-DAM-CHINH",Values=new Dictionary<string,double>(captured.Source),Beam=Protocol.Json.Copy(captured.Recipe.BeamExample)},Path.Combine(directory,"proof-main-b220.dwg"));
     return Tuple.Create(captured,file);
    }
   }
  }
 }
}
