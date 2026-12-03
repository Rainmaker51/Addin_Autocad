using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
namespace BeamSlab
{
 internal static class BeamNativeChecks
 {
  internal static void Run(string root)
  {
   Tests.Check(new BeamSpan{Length=4500}.Reinforcement==1100,"Clear quarter span rounds up to 100");
   Tests.Check(new BeamSpan{Length=3000}.Reinforcement==700&&!new BeamSpan{Length=3000}.Through,"Exactly 3000 uses clear quarter rule");
   Tests.Check(new BeamSpan{Length=4000.00000001}.Reinforcement==1000,"Quarter rounding tolerates CAD floating point noise");
   Tests.Check(new BeamSpan{Length=2999}.Through,"Short span uses through reinforcement and dense ties");
   var p=new Plan{Top=3900};p.Axes.Add(new Trace{A=new Point(0,0),B=new Point(5000,0)});
   var main=new Member{Code="D01",Route=new Trace{A=new Point(0,0),B=new Point(5000,0)},Top=3900};
   var secondary=new Member{Code="D02",Route=new Trace{A=new Point(1000,1000),B=new Point(1000,4000)},Width=300,Top=3900};p.Beams.AddRange(new[]{secondary,main});
   Tests.Check(BeamRoles.Role(p,main)=="Chính"&&BeamRoles.Role(p,secondary)=="Phụ","Axis aligned beams are primary");
   main.RoleOverride="Phụ";Tests.Check(BeamRoles.Role(p,main)=="Phụ","Manual beam role overrides auto recognition");
   var movement=new Panel(_=>{});var movePlan=new Plan();var first=new Member{Group="continuous",Route=new Trace{A=new Point(0,0),B=new Point(2000,0)}};var second=new Member{Group="continuous",Route=new Trace{A=new Point(2000,0),B=new Point(4000,0)}};movePlan.Beams.AddRange(new[]{first,second});movement.Load(movePlan,new List<Plan>());
   movement.MoveGrip(first.Id,2,new Point(1000,750));
   Tests.Check(movement.Plan.Beams.All(b=>Math.Abs(b.Route.A.Y-750)<.01&&Math.Abs(b.Length-2000)<.01),"Midpoint displacement moves complete beam group without changing lengths");
   string input=Path.Combine(root,"beam-models.json");if(!File.Exists(input))return;
   var models=StructuralDetails.Protocol.Json.Read<List<MaintenanceUpdate>>(File.ReadAllText(input));var store=new Store(Path.Combine(root,"beam-library"));store.Create();
   foreach(var model in models)store.Publish(model.Template,model.Asset,store.Read().Revision,true);
   var snapshot=store.Read();Tests.Check(snapshot.Items.Any(t=>t.Family=="beam-slab-line")&&snapshot.Items.Any(t=>t.Family=="beam-slab-section"),"Both new template families publish through StructuralDetails store");
   var template=store.Select(snapshot,new Query{Category="beam-slab",Family="beam-slab-section",Form="any",B=220,H=450,BD=220}).Template;
   var jobs=new List<Job>();
   for(int form=1;form<=7;form++)
   {
    var data=new BeamDetailInput{PlanId="fixture-plan",ComponentId="beam-"+form,SectionForm=form};BeamExportData.SetForm(data,form,3900,450);
    var values=new Dictionary<string,double>(template.Source){["B"]=220,["H"]=450,["L"]=5220,["LEVEL"]=3900,["DK"]=20};
    var job=new Job{Name="MC-"+form,Code="D"+form,Asset=store.InRoot(template.Asset),AssetHash=template.AssetHash,Template=store.Resolve(template),Values=values,Beam=data};
    CadEngine.Generate(job,Path.Combine(root,job.Name+".dwg"));CheckFields(Path.Combine(root,job.Name+".dwg"));jobs.Add(job);
   }
   var stretched=jobs[0];stretched.Name="MC-STRETCH";stretched.Values["H"]=525;CadEngine.Generate(stretched,Path.Combine(root,"MC-STRETCH.dwg"));CheckFields(Path.Combine(root,"MC-STRETCH.dwg"));
   using(var checkDb=new Database(false,true))
   {
    checkDb.ReadDwgFile(Path.Combine(root,"MC-STRETCH.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);
    using(var tx=checkDb.TransactionManager.StartOpenCloseTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(checkDb),OpenMode.ForRead);
     Tests.Check(model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<RotatedDimension>().Any(d=>Math.Abs(d.Measurement-525)<.1),"One prototype stretches to intermediate height 525 with live dimensions");
    }
   }
   stretched.Values["H"]=450;stretched.Name="MC-1";
   var line=store.Select(snapshot,new Query{Category="beam-slab",Family="beam-slab-line",Form="any",B=220,H=450,BD=220}).Template;
   var dataLong=new BeamDetailInput{Longitudinal=true,PlanId="fixture-plan",ComponentId="beam-main",LeftLevel=3900,RightLevel=3750,SectionForm=6,Spans={new BeamSpan{Length=4500,B=220,H=450,Level=3900},new BeamSpan{Length=2700,B=220,H=450,Level=3900}}};
   var longJob=new Job{Name="MAIN",Code="DC01",Asset=store.InRoot(line.Asset),AssetHash=line.AssetHash,Template=store.Resolve(line),Values=new Dictionary<string,double>(line.Source){["B"]=220,["H"]=450,["L"]=7420,["LEVEL"]=3900,["DK"]=20},Beam=dataLong};
   CadEngine.Generate(longJob,Path.Combine(root,"MAIN.dwg"));CheckFields(Path.Combine(root,"MAIN.dwg"));
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(Path.Combine(root,"MAIN.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);
    using(var tx=db.TransactionManager.StartOpenCloseTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
     Tests.Check(model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<RotatedDimension>().Any(d=>Math.Abs(d.Measurement-1100)<.1),"Longitudinal support tie zone uses rounded clear quarter from support face");
     Tests.Check(model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<RotatedDimension>().Any(d=>Math.Abs(d.Measurement-2480)<.1),"Short span tie zone covers entire clear span");
     DetailScan.Read(db,tx,root);
    }
   }
   jobs=new List<Job>{jobs[0],longJob};
   var target=new Database(true,true);
   using(target)
   {
    BeamDetailPlacement.Insert(target,jobs,root,new Point3d(1000,1000,0),1000,false);
    using(var tx=target.TransactionManager.StartOpenCloseTransaction())
    {
     var m=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(target),OpenMode.ForRead);Tests.Check(m.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Count()==2,"Place both detail groups in one batch");
    }
    BeamDetailPlacement.Insert(target,jobs,root,new Point3d(5000,5000,0),1000,true);
    using(var tx=target.TransactionManager.StartOpenCloseTransaction())
    {
     var m=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(target),OpenMode.ForRead);Tests.Check(m.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Count()==2,"Update by plan/component ID does not duplicate drawings");
    }
    target.SaveAs(Path.Combine(root,"beam-details-placed.dwg"),DwgVersion.AC1032);
   }
   main.RoleOverride=null;secondary.Width=220;
   var panel=new Panel(_=>{});p.DetailSettings.Root=store.Root;p.DetailSettings.LibraryId=snapshot.LibraryId;panel.Load(p,new List<Plan>());
   var window=new BeamDetailWindow(panel);ReviewFixtures.Save((System.Windows.FrameworkElement)window.Content,Path.Combine(root,"beam-export.png"),1280,760);window.Close();
   var workerJobs=new List<Job>{longJob};var worker=Path.Combine(root,"worker-proof");
   var output=DetailRunner.Run(workerJobs,worker).GetAwaiter().GetResult();Tests.Check(File.Exists(Path.Combine(output,"MAIN.dwg")),"Embedded Core worker exports real detail job");CheckFields(Path.Combine(output,"MAIN.dwg"));
   File.WriteAllText(Path.Combine(root,"beam-detail-result.txt"),"PASS warehouse registration, seven sections, longitudinal quarter/short spans, FIELD save/reopen, placement/update, worker");
  }
  static void CheckFields(string file)
  {
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var ids=model.Cast<ObjectId>().ToArray();
     var before=ids.SelectMany(id=>CadEngine.Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)).Count(o=>o.HasFields);
     CadEngine.Evaluate(db,tx,ids);Tests.Check(before>10,"Live source FIELD relationships preserved after save/reopen");tx.Commit();
    }
   }
  }
 }
}
