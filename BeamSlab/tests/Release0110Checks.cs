using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Native;
using StructuralDetails.Protocol;
using Newtonsoft.Json.Linq;
namespace BeamSlab
{
 internal static class Release0110Checks
 {
  internal static void Domain()
  {
   Tests.Check(new[]{4679.88,4789.786,3435,3431}.Select(BeamMeasures.DisplayLength).SequenceEqual(new[]{4680d,4790,3440,3430}),"10 mm rounding uses nearest; midpoint rounds upward");
   var p=new Plan();var b=new Member{ExactLength=true,Route=new Trace{A=new Point(),B=new Point(4679.88,0)}};p.Beams.Add(b);
   Tests.Check(p.BeamCaption(b.Group).EndsWith("L=4680")&&b.Route.Length==4679.88,"Caption rounded without moving concrete geometry");
   Tests.Check(PlanPreview.BeamTagBrush(true,false)!=PlanPreview.BeamTagBrush(false,false)&&PlanPreview.BeamTagBrush(true,true)==PlanPreview.BeamTagBrush(false,true),"Primary tag differs; selected tags use same highlight");
   p.Axes.AddRange(new[]{new Trace{A=new Point(0,0),B=new Point(0,5000)},new Trace{A=new Point(4000,0),B=new Point(4000,5000)},new Trace{A=new Point(),B=new Point(4000,0)},new Trace{A=new Point(0,5000),B=new Point(4000,5000)}});
   Tests.Check(p.Axes.Select((a,i)=>p.AxisDisplayName(i)).SequenceEqual(new[]{"1","2","A","B"}),"Detail axis fallback matches preview labels");p.AxisNames.AddRange(new[]{"3a","5","B-1","C"});Tests.Check(p.AxisDisplayName(0)=="3a"&&p.AxisDisplayName(2)=="B-1","Original grid labels retained");
   var bow=new Zone{Code="bad",Kind=ZoneKind.Lowered,Loops={PlanGeometry.Ring(new[]{new Point(),new Point(100,100),new Point(0,100),new Point(100,0)})}};
   bool rejected=false;try{PlanGeometry.HatchBoundaries(bow,p);}catch(InvalidOperationException){rejected=true;}Tests.Check(rejected,"Self-intersecting hatch rejected");
  }
  internal static void Native(string dir)=>Tests.Revision0110Native(dir);
 }
 public sealed partial class Tests
 {
  internal static void Revision0110Native(string dir)
  {
   List<Trace> Box(double x,double y,double w,double h)=>PlanGeometry.Ring(new[]{new Point(x,y),new Point(x+w,y),new Point(x+w,y+h),new Point(x,y+h)});
   using(var db=new Database(true,true))
   {
    var p=new Plan();p.Borders.Add(Box(0,0,8000,5000));p.Zones.Add(new Zone{Code="S01",Kind=ZoneKind.Lowered,Loops={Box(0,0,8000,5000)}});p.Openings.Add(new Zone{Code="Ô THÔNG TẦNG",Kind=ZoneKind.Opening,Loops={Box(1000,1000,2000,2000)}});
    using(var tx=db.TransactionManager.StartTransaction())
    {
     var assets=FixtureAssets(db,tx);assets.HatchParameters["lowered"]=new JObject{["pattern"]="ANSI32",["scale"]=17,["angle"]=.2};
     Drawing.Apply(db,tx,p,false,assets);tx.Commit();
    }
    using(var tx=db.TransactionManager.StartOpenCloseTransaction())
    {
     var def=(BlockTableRecord)tx.GetObject(((BlockReference)tx.GetObject(Drawing.Resolve(db,p.Output),OpenMode.ForRead)).BlockTableRecord,OpenMode.ForRead);
     var hatches=def.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Hatch>().ToArray();
     var slab=hatches.Single(h=>h.PatternName=="ANSI32");var opening=hatches.Single(h=>h.PatternName=="ANSI31");
     Check(slab.NumberOfLoops==2&&Math.Abs(Drawing.HatchBoundaryArea(slab)-36000000)<1,"Slab hatch excludes opening instead of filling triangle/whole bay");
     Check(slab.PatternScale==17&&opening.PatternScale==20&&Math.Abs(slab.PatternAngle-.2)<.001,"Slab and opening use chosen patterns/scales/angles");
     Check(Drawing.HatchBoundaryArea(opening)>0&&Drawing.HatchBoundaryArea(opening)<2000000,"Only tapered opening band is hatched, center stays empty");
    }
    db.SaveAs(Path.Combine(dir,"hatch-regression.dwg"),DwgVersion.AC1032);
    p.Openings[0].Loops=new List<List<Trace>>{Box(1000,1000,3000,2000)};
    using(var tx=db.TransactionManager.StartTransaction()){var assets=FixtureAssets(db,tx);assets.HatchParameters["lowered"]=new JObject{["pattern"]="ANSI32",["scale"]=17};Drawing.Apply(db,tx,p,false,assets);tx.Commit();}
    using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var def=(BlockTableRecord)tx.GetObject(((BlockReference)tx.GetObject(Drawing.Resolve(db,p.Output),OpenMode.ForRead)).BlockTableRecord,OpenMode.ForRead);var slab=def.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Hatch>().Single(h=>h.PatternName=="ANSI32");Check(Math.Abs(Drawing.HatchBoundaryArea(slab)-34000000)<1,"Changing opening rebuilds retained slab hatch to exclude new hole");}
    using(var tx=db.TransactionManager.StartTransaction()){var assets=FixtureAssets(db,tx);assets.HatchParameters["lowered"]=new JObject{["pattern"]="ANSI33",["scale"]=33};Drawing.Apply(db,tx,p,false,assets);tx.Commit();}
    using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var def=(BlockTableRecord)tx.GetObject(((BlockReference)tx.GetObject(Drawing.Resolve(db,p.Output),OpenMode.ForRead)).BlockTableRecord,OpenMode.ForRead);Check(def.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Hatch>().Any(h=>h.PatternName=="ANSI33"&&h.PatternScale==33),"Changing selected hatch resource updates existing hatch while preserving unrelated presentation");}
   }
   var input=Path.Combine(dir,"assembly-model.json");if(!File.Exists(input))return;
   var update=StructuralDetails.Protocol.Json.Read<MaintenanceUpdate>(File.ReadAllText(input));var jobs=new List<Job>();
   string warehouseAxisName;
   using(var source=new Database(false,true)){source.ReadDwgFile(update.Asset,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=source.TransactionManager.StartOpenCloseTransaction()){var handle=update.Template.Recipe.BeamAssembly.Parts.Single(p=>p.Role=="support").Objects["axis"];var axis=(BlockReference)tx.GetObject(source.GetObjectId(false,new Handle(Convert.ToInt64(handle,16)),0),OpenMode.ForRead);warehouseAxisName=((BlockTableRecord)tx.GetObject(axis.IsDynamicBlock?axis.DynamicBlockTableRecord:axis.BlockTableRecord,OpenMode.ForRead)).Name;}}
   for(int i=0;i<2;i++)
   {
    var beam=new BeamDetailInput{Longitudinal=true,PlanId="test",ComponentId="beam-"+i,Spans={new BeamSpan{Length=4459.88,B=220,H=450,Level=3900,LeftAxis="B-1",RightAxis="3a"}}};
    var job=new Job{Name="R11-"+i,Code="D1-"+(i+1),Asset=update.Asset,AssetHash=update.AssetHash,Template=update.Template,Beam=beam,Values=new Dictionary<string,double>(update.Template.Source){["B"]=220,["BD"]=220,["H"]=450,["L"]=4679.88,["DK"]=20,["LEVEL"]=3900,["Q"]=1}};
    CadEngine.Generate(job,Path.Combine(dir,job.Name+".dwg"));jobs.Add(job);
   }
   for(int i=0;i<2;i++)using(var db=new Database(false,true))
   {
    var file=Path.Combine(dir,jobs[i].Name+".dwg");db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);
    using(var tx=db.TransactionManager.StartTransaction())
    {
     var space=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
     var blocks=space.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().ToArray();
     var names=blocks.SelectMany(b=>b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead))).Where(a=>a.Tag=="TRUC").Select(a=>a.TextString).ToArray();
     Check(names.SequenceEqual(new[]{"B-1","3a"}),"Warehouse grid block retained with exact plan axis names");
     var axisBlocks=blocks.Where(b=>b.AttributeCollection.Cast<ObjectId>().Any(a=>((AttributeReference)tx.GetObject(a,OpenMode.ForRead)).Tag=="TRUC")).ToArray();
     Check(axisBlocks.All(b=>StructuralDetails.Native.CadLayers.OriginalName(((BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead)).Name)==warehouseAxisName),"Exported axis uses actual warehouse block definition, never a CAD replacement");
     Check(Math.Abs(axisBlocks[0].Position.X-update.Template.Recipe.BeamAssembly.FirstAxis)<.01&&Math.Abs(axisBlocks[1].Position.X-axisBlocks[0].Position.X-4459.88)<.01,"Axis blocks lie on true support axes, not rounded length positions");
     var title=blocks.SelectMany(b=>b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead))).First(a=>a.Tag=="CD");Check(title.TextString=="4680","Main beam title length rounded to 10 mm");
     var styles=(TextStyleTable)tx.GetObject(db.TextStyleTableId,OpenMode.ForWrite);var style=new TextStyleTableRecord{Name="SAME_STYLE",FileName=i==0?"txt.shx":"romans.shx"};styles.Add(style);tx.AddNewlyCreatedDBObject(style,true);
     var layers=(LayerTable)tx.GetObject(db.LayerTableId,OpenMode.ForWrite);var layer=new LayerTableRecord{Name="SAME_LAYER",Color=Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci,(short)(i+1))};layers.Add(layer);tx.AddNewlyCreatedDBObject(layer,true);
     var text=new DBText{TextString="STYLE-"+i,Height=100,TextStyleId=style.ObjectId,LayerId=layer.ObjectId,Position=new Point3d(0,-7000,0)};space.AppendEntity(text);tx.AddNewlyCreatedDBObject(text,true);
     var dims=(DimStyleTable)tx.GetObject(db.DimStyleTableId,OpenMode.ForWrite);var dimStyle=new DimStyleTableRecord{Name="SAME_DIM",Dimtxt=100+i*50};dims.Add(dimStyle);tx.AddNewlyCreatedDBObject(dimStyle,true);var dim=new RotatedDimension(0,new Point3d(0,-7500,0),new Point3d(1000,-7500,0),new Point3d(0,-8000,0),"",dimStyle.ObjectId);space.AppendEntity(dim);tx.AddNewlyCreatedDBObject(dim,true);dim.RecomputeDimensionBlock(true);tx.Commit();
    }
    db.SaveAs(file,DwgVersion.AC1032);
   }
   bool namesConflict=false;try{DetailRunner.SaveSingle(jobs,dir,Path.Combine(dir,"name-conflict-must-not-exist.dwg"),new BeamExportSettings());}catch(ResourceConflictException){namesConflict=true;}
   Check(namesConflict&&!File.Exists(Path.Combine(dir,"name-conflict-must-not-exist.dwg")),"Same-name different definitions reported without renaming or writing output");
   // Align only the deliberately conflicting test resources. Production sources
   // are never edited to hide a conflict.
   foreach(var job in jobs)using(var db=new Database(false,true))
   {
    var file=Path.Combine(dir,job.Name+".dwg");db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);
    using(var tx=db.TransactionManager.StartTransaction())
    {
     var styles=(TextStyleTable)tx.GetObject(db.TextStyleTableId,OpenMode.ForRead);((TextStyleTableRecord)tx.GetObject(styles["SAME_STYLE"],OpenMode.ForWrite)).FileName="txt.shx";
     var layers=(LayerTable)tx.GetObject(db.LayerTableId,OpenMode.ForRead);((LayerTableRecord)tx.GetObject(layers["SAME_LAYER"],OpenMode.ForWrite)).Color=Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci,4);
     var dims=(DimStyleTable)tx.GetObject(db.DimStyleTableId,OpenMode.ForRead);((DimStyleTableRecord)tx.GetObject(dims["SAME_DIM"],OpenMode.ForWrite)).Dimtxt=100;tx.Commit();
    }
    db.SaveAs(file,DwgVersion.AC1032);
   }
   var output=DetailRunner.SaveSingle(jobs,dir,Path.Combine(dir,"all-details.dwg"),new BeamExportSettings());
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(output,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var details=model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().ToArray();Check(details.Length==2,"Exactly two jobs arranged in one standalone DWG");
     var fonts=new List<string>();var layerColors=new List<short>();var dimSizes=new List<double>();int fields=0;
     foreach(var reference in details)
     {
      var def=(BlockTableRecord)tx.GetObject(reference.BlockTableRecord,OpenMode.ForRead);var ids=def.Cast<ObjectId>().ToArray();
      CadEngine.Evaluate(db,tx,ids);
      foreach(var id in ids)
      {
       var e=(Entity)tx.GetObject(id,OpenMode.ForRead);if(e is DBText text&&text.TextString.StartsWith("STYLE-")){fonts.Add(((TextStyleTableRecord)tx.GetObject(text.TextStyleId,OpenMode.ForRead)).FileName);layerColors.Add(((LayerTableRecord)tx.GetObject(text.LayerId,OpenMode.ForRead)).Color.ColorIndex);}
       if(e is Dimension dim&&((DimStyleTableRecord)tx.GetObject(dim.DimensionStyle,OpenMode.ForRead)).Name.EndsWith("SAME_DIM"))dimSizes.Add(((DimStyleTableRecord)tx.GetObject(dim.DimensionStyle,OpenMode.ForRead)).Dimtxt);
       foreach(var o in CadEngine.Objects(e,tx).Where(o=>o.HasFields)){var f=(Field)tx.GetObject(o.GetField(),OpenMode.ForRead);Check(f.EvaluationStatus.Status==FieldEvaluationStatus.Success,"FIELD remapped and evaluated after isolated clone");fields++;}
      }
     }
     Check(fields>10&&fonts.Distinct().Count()==1&&layerColors.Distinct().Count()==1&&dimSizes.Distinct().Count()==1,"Original shared names, consistent definitions and FIELD graphs preserved");tx.Commit();
    }
   }
   DetailFrameSettings frame;
   using(var db=new Database(true,true))
   {
    ObjectId head,region;
    using(var tx=db.TransactionManager.StartTransaction())
    {
     var bt=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);var def=new BlockTableRecord{Name="ACTUAL_FRAME"};bt.Add(def);tx.AddNewlyCreatedDBObject(def,true);
     Polyline Rect(double x,double y,double w,double h){var p=new Polyline();foreach(var pt in new[]{new Point2d(x,y),new Point2d(x+w,y),new Point2d(x+w,y+h),new Point2d(x,y+h)})p.AddVertexAt(p.NumberOfVertices,pt,0,0,0);p.Closed=true;return p;}
     var outline=Rect(0,0,21000,29700);def.AppendEntity(outline);tx.AddNewlyCreatedDBObject(outline,true);var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var block=new BlockReference(Point3d.Origin,def.ObjectId);model.AppendEntity(block);tx.AddNewlyCreatedDBObject(block,true);head=block.ObjectId;var area=Rect(100,100,20800,29500);model.AppendEntity(area);tx.AddNewlyCreatedDBObject(area,true);region=area.ObjectId;tx.Commit();
    }
    frame=DetailFrames.Capture(db,head,region);
   }
   var framed=DetailRunner.SaveSingle(jobs,dir,Path.Combine(dir,"all-details-framed.dwg"),new BeamExportSettings{Frame=frame},(db,tx)=>db.LayerZero);
   using(var db=new Database(false,true)){db.ReadDwgFile(framed,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);Check(model.Cast<ObjectId>().Count(id=>tx.GetObject(id,OpenMode.ForRead) is BlockReference)==3,"One frame and two correctly arranged details in one DWG despite internal resource conflicts");}}
   var hash=Store.HashFile(output);bool failed=false;try{var invalid=StructuralDetails.Protocol.Json.Copy(jobs[0]);invalid.Name="missing";DetailRunner.SaveSingle(new[]{invalid},dir,output,new BeamExportSettings());}catch(FileNotFoundException){failed=true;}catch(Autodesk.AutoCAD.Runtime.Exception){failed=true;}
   Check(failed&&Store.HashFile(output)==hash&&!Directory.GetFiles(dir,".bs-export-*").Any(),"Failed export keeps existing DWG unchanged and removes temporary output");
   Release0120Checks.ExportIsolation(dir,jobs,frame);
   File.WriteAllText(Path.Combine(dir,"release0110-result.txt"),"PASS rounding / tag colors / hatch boundaries / actual axis block and position / original resource names and explicit internal conflicts / FIELD after reopen / framed layout / atomic failure");
  }
 }
}
