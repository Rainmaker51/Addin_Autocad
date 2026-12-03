using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using StructuralDetails.Protocol;
namespace StructuralDetails.Native
{
 internal static partial class CadEngine
 {
  internal static List<Tuple<Template,string>> RegisterBeamModels(string sourceFile,string directory)
  {
   Directory.CreateDirectory(directory);var result=new List<Tuple<Template,string>>();var seen=new HashSet<string>();
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(sourceFile,FileOpenMode.OpenForReadAndAllShare,true,null);
    using(var tx=db.TransactionManager.StartOpenCloseTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
     var entities=model.Cast<ObjectId>().Select(id=>(Entity)tx.GetObject(id,OpenMode.ForRead)).ToArray();
     var titles=entities.OfType<BlockReference>().Where(b=>Attributes(b,tx).ContainsKey("TCK") && Attributes(b,tx).ContainsKey("CD") && Attributes(b,tx).ContainsKey("DK")).ToArray();
     foreach(var core in entities.OfType<BlockReference>().Where(b=>b.IsDynamicBlock))
     {
      var props=core.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().GroupBy(p=>p.PropertyName).ToDictionary(g=>g.Key,g=>g.First().Value);
      if(!props.ContainsKey("CAO DAM")||!props.ContainsKey("RONG DAM"))continue;
      double scale=4,B=Convert.ToDouble(props["RONG DAM"])/scale,H=Convert.ToDouble(props["CAO DAM"])/scale;
      var key=B.ToString("0.###",CultureInfo.InvariantCulture)+"x"+H.ToString("0.###",CultureInfo.InvariantCulture);if(seen.Contains(key))continue;
      var title=titles.Where(b=>core.Position.X-b.Position.X>=-500 && core.Position.X-b.Position.X<5000 && core.Position.Y-b.Position.Y>0 && core.Position.Y-b.Position.Y<5000).OrderBy(b=>core.Position.DistanceTo(b.Position)).FirstOrDefault();
      if(title==null)continue;
      var selected=entities.Where(e=>!(e is DBPoint)&&!(e is Wipeout)).Where(e=>
      {
       try{if(e is Line pageLine && pageLine.Length>4500)return false;if(e is Polyline page && page.Closed && (page.GeometricExtents.MaxPoint.X-page.GeometricExtents.MinPoint.X>4500||page.GeometricExtents.MaxPoint.Y-page.GeometricExtents.MinPoint.Y>5000))return false;var b=e.GeometricExtents;var c=b.MinPoint+(b.MaxPoint-b.MinPoint)/2;return c.X>=title.Position.X-650 && c.X<=title.Position.X+5000 && c.Y>=title.Position.Y-100 && c.Y<title.Position.Y+5000;}catch{return false;}
      }).Select(e=>e.ObjectId).ToList();
      if(!selected.Contains(core.ObjectId)||!selected.Contains(title.ObjectId))continue;
      var t=new Template{Category="beam-slab",Family="beam-slab-section",Form="any",Name="Mặt cắt dầm "+key,BeamWidth=B,MinB=B,MaxB=B,MinH=150,MaxH=2000,ExactB=true,ExactH=false,Fallback=true,TemplateRole="prototype"};
      var titleAttributes=Attributes(title,tx);if(titleAttributes.TryGetValue("COS",out var cos)&&double.TryParse(cos.TextString.Replace("%%p",""),NumberStyles.Float,CultureInfo.InvariantCulture,out var sourceLevel))t.Source["LEVEL"]=sourceLevel*1000;
      t.Source["B"]=t.Source["BD"]=B;t.Source["H"]=H;t.Source["S"]=scale;t.Source["L"]=5000;t.Source["D"]=0;
      t.Recipe.Kind="beam-section";t.Recipe.Title=title.Handle.ToString();t.Recipe.PadObjects["beam-core"]=core.Handle.ToString();t.Recipe.OriginX=core.Position.X+B*scale/2;t.Recipe.OriginY=core.Position.Y;
      foreach(var block in selected.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>())
      {
       var attrs=Attributes(block,tx);if(!attrs.TryGetValue("SH",out var sh))continue;
       if(attrs.TryGetValue("SL",out var sl)&&double.TryParse(sl.TextString,out var count))
       {if(sh.TextString=="1")t.Source["BOTTOMCOUNT"]=count;if(sh.TextString=="2")t.Source["TOPCOUNT"]=count;}
       if(sh.TextString=="3"&&attrs.TryGetValue("DK",out var dk)&&double.TryParse(dk.TextString,out var diameter))t.Source["STIRRUP"]=diameter;
       if(sh.TextString=="3"&&attrs.TryGetValue("THEPDAI",out var a)&&double.TryParse(a.TextString.TrimStart('A','a'),out var spacing))t.Source["A"]=spacing;
      }
      foreach(var bar in selected.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>())
      {
       var name=((BlockTableRecord)tx.GetObject(bar.BlockTableRecord,OpenMode.ForRead)).Name;if(name!="QA_KH_THEP")continue;
       double dx=bar.Position.X-(core.Position.X+B*scale/2);if(Math.Abs(dx)>B*scale/2)continue;
       if(Math.Abs(bar.Position.Y-(core.Position.Y-25*scale))<2)t.Recipe.TopBars.Add(bar.Handle.ToString());
       if(Math.Abs(bar.Position.Y-(core.Position.Y-(H-25)*scale))<2)t.Recipe.BottomBars.Add(bar.Handle.ToString());
      }
      string file=Path.Combine(directory,"MC-"+key+".dwg");var captured=Capture(db,selected,t,file);captured.Recipe.GeometryRevision=4;
      var values=new Dictionary<string,double>(captured.Source);values["LEVEL"]=3900;
      var input=new BeamDetailInput{LeftLevel=3900,RightLevel=3600,SectionForm=6,Spans={new BeamSpan{Length=4500,B=B,H=H,Level=3900}}};
      string test=Path.Combine(directory,"test-"+key+".dwg");Generate(new Job{Template=captured,Asset=file,AssetHash=Store.HashFile(file),Values=values,Code="THU-"+key,Beam=input},test);
      result.Add(Tuple.Create(captured,file));
      var longitudinal=Protocol.Json.Copy(captured);longitudinal.Id=Guid.NewGuid().ToString("N");longitudinal.Family="beam-slab-line";longitudinal.Name="Chi tiết dọc dầm "+key;longitudinal.Recipe.Kind="beam-line";
      input.Longitudinal=true;input.Spans.Add(new BeamSpan{Length=2700,B=B,H=H,Level=3900});
      Generate(new Job{Template=longitudinal,Asset=file,AssetHash=Store.HashFile(file),Values=values,Code="THU-DOC-"+key,Beam=input},Path.Combine(directory,"test-doc-"+key+".dwg"));
      result.Add(Tuple.Create(longitudinal,file));seen.Add(key);
     }
    }
   }
   if(result.Count==0)throw new InvalidOperationException("Không tìm thấy cụm mẫu QA_KH_DAM có block tên và các FIELD liên quan.");
   return result;
  }
 }
}
