using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 internal static class ExportNamesChecks
 {
  static void Fixture(string file,string name, bool conflict=false)
  {
   using(var db=new Database(true,true))
   {
    using(var tx=db.TransactionManager.StartTransaction())
    {
     var layers=(LayerTable)tx.GetObject(db.LayerTableId,OpenMode.ForWrite);var layer=new LayerTableRecord{Name="LAYER_MAU",Color=Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci,(short)(conflict?1:4))};layers.Add(layer);tx.AddNewlyCreatedDBObject(layer,true);
     var styles=(TextStyleTable)tx.GetObject(db.TextStyleTableId,OpenMode.ForWrite);var style=new TextStyleTableRecord{Name="CHU_MAU",FileName="romans.shx"};styles.Add(style);tx.AddNewlyCreatedDBObject(style,true);((TextStyleTableRecord)tx.GetObject(db.Textstyle,OpenMode.ForWrite)).FileName="romans.shx";
     var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);var def=new BlockTableRecord{Name=name};blocks.Add(def);tx.AddNewlyCreatedDBObject(def,true);var circle=new Circle(Point3d.Origin,Vector3d.ZAxis,100){LayerId=layer.ObjectId};def.AppendEntity(circle);tx.AddNewlyCreatedDBObject(circle,true);
     var ad=new AttributeDefinition(Point3d.Origin,"1","TRUC","",style.ObjectId){Height=50};def.AppendEntity(ad);tx.AddNewlyCreatedDBObject(ad,true);
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var block=new BlockReference(Point3d.Origin,def.ObjectId){LayerId=layer.ObjectId};model.AppendEntity(block);tx.AddNewlyCreatedDBObject(block,true);var attr=new AttributeReference();attr.SetAttributeFromBlock(ad,block.BlockTransform);attr.TextString="A";block.AttributeCollection.AppendAttribute(attr);tx.AddNewlyCreatedDBObject(attr,true);
     var text=new DBText{Position=new Point3d(200,200,0),Height=50,TextStyleId=style.ObjectId,LayerId=layer.ObjectId,TextString="A"};model.AppendEntity(text);tx.AddNewlyCreatedDBObject(text,true);using(var field=new Field("%<\\AcObjProp Object(%<\\_ObjId "+attr.ObjectId.OldIdPtr.ToInt64()+">%).TextString>%")){text.SetField(field);}tx.Commit();
    }
    db.SaveAs(file,DwgVersion.AC1032);
   }
  }
  static void Verify(string file,bool framed)
  {
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);
    using(var tx=db.TransactionManager.StartTransaction())
    {
     foreach(var tableId in new[]{db.LayerTableId,db.BlockTableId,db.TextStyleTableId,db.DimStyleTableId,db.LinetypeTableId})
     {
      var names=((SymbolTable)tx.GetObject(tableId,OpenMode.ForRead)).Cast<ObjectId>().Select(id=>((SymbolTableRecord)tx.GetObject(id,OpenMode.ForRead)).Name).ToArray();
      Tests.Check(names.All(n=>StructuralDetails.Native.CadLayers.OriginalName(n)==n),"Export has no mangled resource names: "+tableId.ObjectClass.Name);
     }
     var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead);Tests.Check(blocks.Has("TRUC_MAU")&&(!framed||blocks.Has("KHUNG_TEN_MAU")),"Original axis and title-frame block names retained");
     var layer=(LayerTable)tx.GetObject(db.LayerTableId,OpenMode.ForRead);Tests.Check(layer.Has("LAYER_MAU")&&((LayerTableRecord)tx.GetObject(layer["LAYER_MAU"],OpenMode.ForRead)).Color.ColorIndex==4,"Original layer name and color retained");
     var ids=blocks.Cast<ObjectId>().Select(id=>(BlockTableRecord)tx.GetObject(id,OpenMode.ForRead)).Where(b=>!b.IsLayout||b.ObjectId==SymbolUtilityServices.GetBlockModelSpaceId(db)).SelectMany(b=>b.Cast<ObjectId>()).ToArray();StructuralDetails.Native.CadEngine.Evaluate(db,tx,ids);var fields=ids.SelectMany(id=>StructuralDetails.Native.CadEngine.Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)).Where(o=>o.HasFields).ToArray();Tests.Check(fields.Length>=2&&fields.All(o=>((Field)tx.GetObject(o.GetField(),OpenMode.ForRead)).EvaluationStatus.Status==FieldEvaluationStatus.Success),"FIELD links retained and evaluate after standalone save/reopen");tx.Commit();
    }
   }
  }
  internal static void Native(string dir)
  {
   var jobs=new List<Job>();for(int i=0;i<2;i++){var name="NAMES-"+i;Fixture(Path.Combine(dir,name+".dwg"),"TRUC_MAU");jobs.Add(new Job{Name=name,Beam=new BeamDetailInput{PlanId="NAME-TEST",ComponentId=name}});}
   var main=Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Database;var before=Release0120Checks.MainState(main);var previous=HostApplicationServices.WorkingDatabase;
   try
   {
    HostApplicationServices.WorkingDatabase=main;var file=DetailRunner.SaveSingle(jobs,dir,Path.Combine(dir,"names-preserved.dwg"),new BeamExportSettings());Verify(file,false);Tests.Check(Release0120Checks.MainState(main)==before&&HostApplicationServices.WorkingDatabase==main,"Name-preserving standalone export leaves main drawing unchanged");
    var frameFile=Path.Combine(dir,"name-frame.dwg");Fixture(frameFile,"KHUNG_TEN_MAU");var frame=new DetailFrameSettings{Enabled=true,Drawing=Convert.ToBase64String(File.ReadAllBytes(frameFile)),Width=10000,Height=8000,X=0,Y=0,RegionWidth=10000,RegionHeight=8000};
    var framed=DetailRunner.SaveSingle(jobs,dir,Path.Combine(dir,"names-frame-preserved.dwg"),new BeamExportSettings{Frame=frame},(db,tx)=>db.LayerZero);Verify(framed,true);Tests.Check(Release0120Checks.MainState(main)==before&&HostApplicationServices.WorkingDatabase==main,"Frame and detail merge leaves main layer/style/block state unchanged");
    var hash=Store.HashFile(file);Fixture(Path.Combine(dir,jobs[1].Name+".dwg"),"TRUC_MAU",true);bool rejected=false;try{DetailRunner.SaveSingle(jobs,dir,file,new BeamExportSettings());}catch(StructuralDetails.Native.ResourceConflictException){rejected=true;}Tests.Check(rejected&&Store.HashFile(file)==hash&&Release0120Checks.MainState(main)==before,"Real same-name definition conflict cannot rename resources or replace existing output");
   }finally{HostApplicationServices.WorkingDatabase=previous;}
   var actual=Path.Combine(dir,"source-jobs.json");if(File.Exists(actual))
   {
    var real=StructuralDetails.Protocol.Json.Read<List<Job>>(File.ReadAllText(actual));var expected=new HashSet<string>();
    foreach(var job in real)
    {
     StructuralDetails.Native.CadEngine.Generate(job,Path.Combine(dir,job.Name+".dwg"));
     using(var db=new Database(false,true))
     {
      db.ReadDwgFile(Path.Combine(dir,job.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);
      using(var tx=db.TransactionManager.StartOpenCloseTransaction())foreach(ObjectId id in (BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead))
       if(tx.GetObject(id,OpenMode.ForRead) is BlockReference b){var definition=(BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead);if(!definition.Name.StartsWith("*"))expected.Add(definition.Name);}
     }
    }
    var file=DetailRunner.SaveSingle(real,dir,Path.Combine(dir,"actual-names-preserved.dwg"),new BeamExportSettings());
    using(var db=new Database(false,true))
    {
     db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);
     using(var tx=db.TransactionManager.StartTransaction())
     {
      var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead);Tests.Check(expected.Count>0&&expected.All(blocks.Has),"Real warehouse title/axis/section blocks retain their exact source names");
      foreach(var tid in new[]{db.BlockTableId,db.LayerTableId,db.TextStyleTableId,db.DimStyleTableId})Tests.Check(((SymbolTable)tx.GetObject(tid,OpenMode.ForRead)).Cast<ObjectId>().Select(id=>((SymbolTableRecord)tx.GetObject(id,OpenMode.ForRead)).Name).All(n=>StructuralDetails.Native.CadLayers.OriginalName(n)==n),"Real warehouse batch has no renamed resource definitions");
      var ids=blocks.Cast<ObjectId>().Select(id=>(BlockTableRecord)tx.GetObject(id,OpenMode.ForRead)).Where(b=>!b.IsLayout||b.ObjectId==SymbolUtilityServices.GetBlockModelSpaceId(db)).SelectMany(b=>b.Cast<ObjectId>()).ToArray();StructuralDetails.Native.CadEngine.Evaluate(db,tx,ids);Tests.Check(ids.SelectMany(id=>StructuralDetails.Native.CadEngine.Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)).Any(o=>o.HasFields),"Real warehouse FIELD graph retained and evaluated after batch export");tx.Commit();
     }
    }
    Tests.Check(Release0120Checks.MainState(main)==before,"Real warehouse export leaves active drawing unchanged");
   }
  }
 }
}
