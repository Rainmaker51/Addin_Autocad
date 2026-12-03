using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
[assembly:CommandClass(typeof(BeamSlab.OpeningSurvey))]
namespace BeamSlab
{
 public sealed class OpeningSurvey
 {
  [CommandMethod("BSOPENINGSURVEY")]
  public void Run()
  {
   string root=Environment.GetEnvironmentVariable("BS090_ROOT");if(root==null)return;
   try{using(var db=new Database(false,true)){db.ReadDwgFile(Path.Combine(root,"source-copy.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
    var shapes=new List<object>();foreach(ObjectId bid in (BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead)){
     var def=(BlockTableRecord)tx.GetObject(bid,OpenMode.ForRead);foreach(ObjectId id in def){var e=tx.GetObject(id,OpenMode.ForRead);if(e is Hatch h){var loops=new List<object>();for(int i=0;i<h.NumberOfLoops;i++){var loop=h.GetLoopAt(i);if(loop.IsPolyline)loops.Add(loop.Polyline.Cast<BulgeVertex>().Select(v=>new[]{v.Vertex.X,v.Vertex.Y,v.Bulge}).ToArray());}shapes.Add(new{Owner=def.Name,Kind="Hatch",h.PatternName,h.PatternScale,Loops=loops});}else if(e is Polyline p&&p.Closed&&p.NumberOfVertices<=8)shapes.Add(new{Owner=def.Name,Kind="Polyline",Points=Enumerable.Range(0,p.NumberOfVertices).Select(i=>new[]{p.GetPoint2dAt(i).X,p.GetPoint2dAt(i).Y,p.GetBulgeAt(i)}).ToArray()});}}
    File.WriteAllText(Path.Combine(root,"opening-survey.json"),Newtonsoft.Json.JsonConvert.SerializeObject(shapes,Newtonsoft.Json.Formatting.Indented));
   }}}catch(System.Exception ex){File.WriteAllText(Path.Combine(root,"opening-survey-error.txt"),ex.ToString());}
  }
 }
}
