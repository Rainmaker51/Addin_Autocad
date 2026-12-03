using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
[assembly:CommandClass(typeof(BeamSlab.BeamAssemblyChecks))]
namespace BeamSlab
{
 public sealed class BeamAssemblyChecks
 {
  static int count;
  static double sourceRightGap;
  static void Check(bool answer,string text){if(!answer)throw new InvalidOperationException(text);count++;}
  static BeamDetailInput Input(string pattern,double left=0,double right=0,double height=525)
   =>new BeamDetailInput{Longitudinal=true,LeftCantilever=left,RightCantilever=right,Spans=pattern.Select(c=>new BeamSpan{Length=c=='A'?4500:2500,B=220,H=height,Level=3900}).ToList()};
  internal static void Domain()
  {
   Check(new BeamSpan{Length=4500}.Reinforcement==1100,"4500 with 220 supports: clear quarter rounds UP to 1100");
   Check(!new BeamSpan{Length=3000}.Through&&new BeamSpan{Length=3000}.Reinforcement==700,"3000 is A, clear quarter 695 rounds to 700");
   var aba=BeamAssemblyLayout.Create(Input("ABA"),20);Check(aba.Bars.Count==3,"ABA merges reinforcement across the B span and both supports");
   Check(Math.Abs(aba.Bars[1].Start-3290)<.01&&Math.Abs(aba.Bars[1].End-8210)<.01,"ABA exact endpoints measured from support faces");
   Check(BeamAssemblyLayout.Create(Input("BBB"),20).Bars.Count==1,"BBB one full hooked run");
   Check(BeamAssemblyLayout.Create(Input("ABBA"),20).Bars.Count==3,"ABBA one merged internal run");
   var beamOnly=Input("A");beamOnly.Spans[0].LeftKind=beamOnly.Spans[0].RightKind=BeamSupportKind.Beam;var beamLayout=BeamAssemblyLayout.Create(beamOnly,20);
   Check(beamLayout.Bars.Count==0&&beamLayout.Zones.Count==1&&beamLayout.Zones[0].Spacing==200,"Beam supports produce no L/4 reinforcement or dense quarter zones");
   var mixed=Input("AA");mixed.Spans[0].RightKind=mixed.Spans[1].LeftKind=BeamSupportKind.Beam;var mixedLayout=BeamAssemblyLayout.Create(mixed,20);
   Check(mixedLayout.Bars.Count==2&&mixedLayout.Bars[0].End<2000&&mixedLayout.Bars[1].Start>7000,"Only outer column supports create quarter reinforcement; central beam support does not");
   for(int n=1;n<=8;n++)for(int mask=0;mask<(1<<n);mask++)for(int ends=0;ends<4;ends++)
   {
    var pattern=new string(Enumerable.Range(0,n).Select(i=>(mask&(1<<i))==0?'A':'B').ToArray());
    var input=Input(pattern,(ends&1)!=0?1110:0,(ends&2)!=0?1610:0);var layout=BeamAssemblyLayout.Create(input,20);
    Check(layout.Axes.Count==n+1&&layout.Bars.All(b=>b.End>b.Start)&&layout.Zones.All(z=>z.End>z.Start),"Valid layout "+pattern+"/"+ends);
    Check(layout.Bars.First().LeftHook&&layout.Bars.Last().RightHook&&layout.Bars.First().Mark==3,"End reinforcement/numbering "+pattern);
    Check(layout.Sections.All(s=>s.Stations.Count>0)&&layout.Sections.SelectMany(s=>s.Stations).Count()==layout.Zones.Count,"All tie zones have matching cuts");
    Check(layout.Bars.Select(b=>b.Mark).Distinct().OrderBy(m=>m).SequenceEqual(Enumerable.Range(3,layout.Bars.Select(b=>b.Mark).Distinct().Count())),"Contiguous fabrication marks");
   }
  }
  [CommandMethod("BSASSEMBLYTEST")]
  public void Run()
  {
   string root=Environment.GetEnvironmentVariable("BEAMSLAB_DIAG_ROOT");if(string.IsNullOrEmpty(root))return;
   try
   {
    count=0;Domain();var model=StructuralDetails.Protocol.Json.Read<List<MaintenanceUpdate>>(File.ReadAllText(Path.Combine(root,"registered.json"))).Single();
    using(var sample=new Database(false,true)){sample.ReadDwgFile(model.Asset,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=sample.TransactionManager.StartOpenCloseTransaction()){
     var body=model.Template.Recipe.BeamAssembly.Parts.Single(p=>p.Role=="body");var rightDim=body.Handles.Select(h=>tx.GetObject(sample.GetObjectId(false,new Handle(Convert.ToInt64(h,16)),0),OpenMode.ForRead)).OfType<RotatedDimension>().Where(d=>Math.Abs(Math.Sin(d.Rotation))>.9).OrderByDescending(d=>d.DimLinePoint.X).First();sourceRightGap=rightDim.DimLinePoint.X-body.X2;
     var boxes=model.Template.Recipe.BeamAssembly.Parts.Where(p=>p.Role.StartsWith("section-")).Select(p=>new{p.Role,Entities=p.Handles.Select(h=>{var e=(Entity)tx.GetObject(sample.GetObjectId(false,new Handle(Convert.ToInt64(h,16)),0),OpenMode.ForRead);var box=CadEngine.BeamVisibleBounds(e,tx);return new{Handle=h,Type=e.GetType().Name,box.MinPoint,box.MaxPoint};}).ToArray()}).ToArray();File.WriteAllText(Path.Combine(root,"section-bounds.json"),StructuralDetails.Protocol.Json.Write(boxes));
    }}
    var jobs=new List<Job>();
    foreach(var entry in new[]{Tuple.Create("AAA",1110.0,1110.0),Tuple.Create("ABA",0.0,0.0),Tuple.Create("BBB",1110.0,0.0),Tuple.Create("ABABABAB",1110.0,1610.0),Tuple.Create("AABA",1110.0,1110.0)})
    {
     var data=Input(entry.Item1,entry.Item2,entry.Item3);data.PlanId="assembly-proof";data.ComponentId=entry.Item1;
     var layout=BeamAssemblyLayout.Create(data,20);var job=new Job{Name=entry.Item1,Code="DC-"+entry.Item1,Template=model.Template,Asset=model.Asset,AssetHash=model.AssetHash,Values=new Dictionary<string,double>(model.Template.Source){["H"]=525,["B"]=220,["DK"]=20,["LEVEL"]=3900,["L"]=layout.End-layout.Start},Beam=data};
     var file=Path.Combine(root,entry.Item1+".dwg");CadEngine.Generate(job,file);Verify(file,layout,job.Code);jobs.Add(job);
    }
    using(var target=new Database(true,true))
    {
     BeamDetailPlacement.Insert(target,jobs,root,new Point3d(0,0,0),1000,false);target.SaveAs(Path.Combine(root,"placed.dwg"),DwgVersion.AC1032);
    }
    var separate=DetailRunner.SaveDrawings(jobs,root,root);foreach(var job in jobs)Check(Store.HashFile(Path.Combine(root,job.Name+".dwg"))==Store.HashFile(Path.Combine(separate,job.Name+"-"+job.Code+".dwg")),"Separate DWG fallback preserves original block definitions and FIELD byte for byte");
    var tall=StructuralDetails.Protocol.Json.Copy(jobs[0]);tall.Name="H800";tall.Code="DC-H800";tall.Values["H"]=800;foreach(var span in tall.Beam.Spans)span.H=800;
    CadEngine.Generate(tall,Path.Combine(root,"H800.dwg"));Verify(Path.Combine(root,"H800.dwg"),BeamAssemblyLayout.Create(tall.Beam,20),tall.Code);
    foreach(bool onlyBeam in new[]{true,false})
    {
     var bearing=StructuralDetails.Protocol.Json.Copy(jobs[0]);bearing.Name=onlyBeam?"BEAM-SUPPORTS":"MIXED-SUPPORTS";bearing.Code=bearing.Name;bearing.Beam=Input(onlyBeam?"A":"AA");
     if(onlyBeam)bearing.Beam.Spans[0].LeftKind=bearing.Beam.Spans[0].RightKind=BeamSupportKind.Beam;else bearing.Beam.Spans[0].RightKind=bearing.Beam.Spans[1].LeftKind=BeamSupportKind.Beam;
     var bearingLayout=BeamAssemblyLayout.Create(bearing.Beam,20);bearing.Values["L"]=bearingLayout.End-bearingLayout.Start;
     CadEngine.Generate(bearing,Path.Combine(root,bearing.Name+".dwg"));Verify(Path.Combine(root,bearing.Name+".dwg"),bearingLayout,bearing.Code);
    }
    var wide=StructuralDetails.Protocol.Json.Copy(jobs[0]);wide.Name="COLUMN-WIDTHS";wide.Code=wide.Name;wide.Beam=Input("A");wide.Beam.Spans[0].LeftSupport=400;wide.Beam.Spans[0].RightSupport=500;wide.Values["L"]=4950;var wideLayout=BeamAssemblyLayout.Create(wide.Beam,20);CadEngine.Generate(wide,Path.Combine(root,wide.Name+".dwg"));Verify(Path.Combine(root,wide.Name+".dwg"),wideLayout,wide.Code);
    var eccentric=StructuralDetails.Protocol.Json.Copy(wide);eccentric.Name=eccentric.Code="ECCENTRIC-COLUMNS";var es=eccentric.Beam.Spans[0];es.LeftSupport=es.RightSupport=300;es.LeftEccentricity=100;es.RightEccentricity=-50;es.LeftAxis="2";es.RightAxis="3";var el=BeamAssemblyLayout.Create(eccentric.Beam,20);eccentric.Values["L"]=el.End-el.Start;CadEngine.Generate(eccentric,Path.Combine(root,eccentric.Name+".dwg"));Verify(Path.Combine(root,eccentric.Name+".dwg"),el,eccentric.Code);
    using(var db=new Database(false,true)){db.ReadDwgFile(Path.Combine(root,eccentric.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var blocks=((BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead)).Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().ToArray();var axes=blocks.Where(b=>Attrs(b,tx).ContainsKey("TRUC")).Select(b=>Attrs(b,tx)["TRUC"].TextString).OrderBy(s=>s).ToArray();Check(axes.SequenceEqual(new[]{"2","3"}),"Only actual grid axis names; no synthetic cantilever end axis");}}
    var models=new List<MaintenanceUpdate>{model};var sectionSource=Environment.GetEnvironmentVariable("BEAMSLAB_SECTION_SOURCE");
    if(!string.IsNullOrEmpty(sectionSource))
    {
     var sections=CadEngine.RegisterBeamModels(sectionSource,Path.Combine(root,"registered-sections"));Check(sections.Count==1,"One secondary prototype for b220, independent of H");
     foreach(var entry in sections)models.Add(new MaintenanceUpdate{Template=entry.Item1,Asset=entry.Item2,AssetHash=Store.HashFile(entry.Item2)});
     var section=sections.Single();
     for(int form=1;form<=7;form++)
     {
      var input=new BeamDetailInput();BeamExportData.SetForm(input,form,3900,525);
      var file=Path.Combine(root,"secondary-"+form+".dwg");
      CadEngine.Generate(new Job{Template=section.Item1,Asset=section.Item2,AssetHash=Store.HashFile(section.Item2),Code="DP-"+form,Values=new Dictionary<string,double>(section.Item1.Source){["H"]=525,["DK"]=20,["LEVEL"]=3900},Beam=input},file);
      using(var db=new Database(false,true)){db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartTransaction()){
       var m=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var ids=m.Cast<ObjectId>().ToArray();var core=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Single(b=>b.IsDynamicBlock&&b.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().Any(p=>p.PropertyName=="CAO DAM"));
       Check(core.Visible,"Original dynamic concrete block remains visible");Check(core.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().Any(p=>p.PropertyName=="CAO DAM"&&Math.Abs(Convert.ToDouble(p.Value)-2100)<.01),"Native H property stretches to 525 at source scale");
       Check(core.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().Any(p=>p.PropertyName=="KI HIEU"&&(string)p.Value=="KH-"+form),"Native wing visibility state preserved");CadEngine.Evaluate(db,tx,ids);tx.Commit();
      }}
     }
     var store=new Store(Path.Combine(root,"proof-library"));store.Create();foreach(var entry in models)store.Publish(entry.Template,entry.Asset,store.Read().Revision,true);
     var plan=new Plan{Top=3900};plan.DetailSettings.Root=store.Root;plan.DetailSettings.LibraryId=store.Read().LibraryId;
     plan.Beams.Add(new Member{Code="DC01",RoleOverride="Chính",Route=new Trace{A=new System.Windows.Point(-1110,0),B=new System.Windows.Point(12610,0)},Top=3900,Depth=525});
     plan.Beams.Add(new Member{Code="DP01",RoleOverride="Phụ",Route=new Trace{A=new System.Windows.Point(0,2000),B=new System.Windows.Point(4000,2000)},Top=3900,Depth=525});
     foreach(double x in new[]{0.0,4500,7000,11500}){plan.Axes.Add(new Trace{A=new System.Windows.Point(x,-1000),B=new System.Windows.Point(x,3000)});plan.AxisNames.Add((plan.Axes.Count).ToString());}
     var panel=new Panel(_=>{});panel.Load(plan,new List<Plan>());var window=new BeamDetailWindow(panel);ReviewFixtures.Save((System.Windows.FrameworkElement)window.Content,Path.Combine(root,"beam-export.png"),1280,760);window.Close();
    }
    File.WriteAllText(Path.Combine(root,"beam-models.json"),StructuralDetails.Protocol.Json.Write(models));
    var workerOutput=DetailRunner.Run(new List<Job>{jobs[1]},Path.Combine(root,"worker-proof")).GetAwaiter().GetResult();Verify(Path.Combine(workerOutput,jobs[1].Name+".dwg"),BeamAssemblyLayout.Create(jobs[1].Beam,20),jobs[1].Code);
    File.WriteAllText(Path.Combine(root,"assembly-result.txt"),"PASS "+count+" checks: exhaustive A/B and C ends for 1..8 spans; source component cloning, H525, support-face quarter, main/reinforcement marks, sections, live FIELD save/reopen and placement.");
   }
   catch(System.Exception e){File.WriteAllText(Path.Combine(root,"assembly-result.txt"),"FAIL "+e);}
  }
  static Dictionary<string,AttributeReference> Attrs(BlockReference b,Transaction tx)=>b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToDictionary(a=>a.Tag);
  static void Verify(string file,BeamAssemblyLayout layout,string code)
  {
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);
    using(var tx=db.TransactionManager.StartTransaction())
    {
     var m=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var ids=m.Cast<ObjectId>().ToArray();var blocks=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().ToArray();
     var title=blocks.Single(b=>Attrs(b,tx).ContainsKey("TCK"));var master=Attrs(title,tx);Check(master["TCK"].TextString==code,"One master beam title");
     CadEngine.Evaluate(db,tx,ids);var all=ids.SelectMany(id=>CadEngine.Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)).ToList();
     Check(all.Count(o=>o.HasFields)>(layout.Bars.Count>0?20:10),"Preserve source FIELD graph, including plain sections without extra bars");
     foreach(var obj in all.Where(o=>o.HasFields))
     {
      var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForRead);
      foreach(System.Text.RegularExpressions.Match match in Regex.Matches(field.GetFieldCode(FieldCodeFlags.AddMarkers),@"Object\((\d+)\)"))
      {var id=new ObjectId(new IntPtr(long.Parse(match.Groups[1].Value)));Check(id.IsValid&&!id.IsErased&&tx.GetObject(id,OpenMode.ForRead)!=null,"FIELD targets live cloned object");}
     }
     var primary=blocks.Where(b=>Attrs(b,tx).TryGetValue("L1",out var a)&&Attrs(b,tx).TryGetValue("SH",out var mark)&&(mark.TextString=="1"||mark.TextString=="2")).ToArray();
     Check(primary.Length==2,"Exactly two main bar tags");
     Check(primary.All(b=>Math.Abs(double.Parse(Attrs(b,tx)["L1"].TextString)-(layout.End-layout.Start-50))<.51),"Main lengths FIELD reflect stretched geometry, not stale source cache");
     foreach(var tag in blocks.Where(b=>Attrs(b,tx).TryGetValue("HD",out var hd)&&hd.TextString=="3"))Check(Attrs(tag,tx).TryGetValue("L2",out var hook)&&hook.HasFields&&double.Parse(hook.TextString)>0,"One-hook source shape keeps its L2 FIELD on either end");
     var dims=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<RotatedDimension>().ToArray();Check(dims.Any(d=>Math.Abs(d.Measurement-1100)<.1)||layout.Zones.All(z=>z.Spacing==150)||layout.SupportKinds.All(k=>k==BeamSupportKind.Beam),"A zones measured 1100 only at columns");
     if(code=="DC-H800")Check(dims.Count(d=>Math.Abs(d.Measurement-800)<.1)>=2,"H above 700 stretches current prototype and stays consistent in longitudinal/sections");
     Check(dims.Any(d=>Math.Abs(d.Measurement-Math.Abs(layout.Start))<.1)&&dims.Any(d=>Math.Abs(d.Measurement-(layout.End-layout.Axes.Last()))<.1),"Axis to outer edge dimensions at both ends");
     var curves=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Curve>().ToArray();
     Check(curves.OfType<Line>().Count(l=>Math.Abs(l.StartPoint.Y-l.EndPoint.Y)<.01&&l.Length>layout.End-layout.Start-100)>=2,"Both top and bottom continuous steel lines exist");
     var notches=curves.OfType<Line>().Where(c=>{var box=c.GeometricExtents;double dx=box.MaxPoint.X-box.MinPoint.X,dy=box.MaxPoint.Y-box.MinPoint.Y;return dx>85&&dx<95&&dy>40&&dy<50;}).ToArray();
     Check(notches.Length==layout.Bars.Sum(bar=>(bar.LeftHook?0:1)+(bar.RightHook?0:1)),"Exactly one source break at each free reinforcement end, none at hooked ends");
     var topLine=curves.OfType<Line>().Where(l=>Math.Abs(l.StartPoint.Y-l.EndPoint.Y)<.01&&l.Length>layout.End-layout.Start-100).OrderByDescending(l=>l.StartPoint.Y).First();double firstAxis=Math.Min(topLine.StartPoint.X,topLine.EndPoint.X)-layout.Start-25;
     var rightHeight=dims.Where(d=>Math.Abs(Math.Sin(d.Rotation))>.9&&d.DimLinePoint.Y>topLine.StartPoint.Y-2000).OrderByDescending(d=>d.DimLinePoint.X).First();Check(Math.Abs(rightHeight.DimLinePoint.X-(firstAxis+layout.End)-sourceRightGap-100)<.1,"Right height dimension keeps source gap plus 100 without moving measurement points");
     if(code=="COLUMN-WIDTHS")Check(dims.Any(d=>Math.Abs(d.Measurement-400)<.1)&&dims.Any(d=>Math.Abs(d.Measurement-500)<.1),"Native support dimensions use actual 400/500 column sections");
     foreach(var bar in layout.Bars)foreach(bool left in new[]{true,false})if(!(left?bar.LeftHook:bar.RightHook))Check(notches.Any(n=>Math.Abs((left?n.GeometricExtents.MinPoint.X:n.GeometricExtents.MaxPoint.X)-(firstAxis+(left?bar.Start:bar.End)))<.1),"Free-end break is placed on the correct physical end and faces inward");
     int expectedZigzags=layout.SupportKinds.Count(k=>k==BeamSupportKind.Column)*2;
     var columnWidths=layout.Supports.Where((w,i)=>layout.SupportKinds[i]==BeamSupportKind.Column).ToArray();
     Check(curves.OfType<Polyline>().Count(poly=>!poly.Closed&&columnWidths.Any(w=>Math.Abs(poly.GeometricExtents.MaxPoint.X-poly.GeometricExtents.MinPoint.X-w-330)<.1))==expectedZigzags,"Only actual columns have zigzags above and below, stretched to actual column width");
     var cutBlocks=blocks.Where(b=>b.IsDynamicBlock&&b.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().Any(p=>p.PropertyName=="Angle1")).ToArray();
     foreach(var cut in cutBlocks){var grips=new Point3dCollection();cut.GetGripPoints(grips,new IntegerCollection(),new IntegerCollection());Check(grips.Count>0,"Cut block exposes valid grips after save/reopen");}
     Check(ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<DBText>().Count(t=>Regex.IsMatch(t.TextString,@"^\d+-\d+$"))==layout.Sections.Count,"Complete section case labels");
     master["DK"].UpgradeOpen();master["DK"].TextString="22";master["COS"].UpgradeOpen();master["COS"].TextString="+4.200";CadEngine.Evaluate(db,tx,ids);
     Check(primary.All(b=>Attrs(b,tx)["DK"].TextString=="22"),"All main DK FIELD follow master title after reopen");
     Check(all.OfType<AttributeReference>().Where(a=>a.Tag=="COS_CD").All(a=>a.TextString.Contains("4.200")),"Elevation FIELD follows master title");
     // Restore the proof drawing to requested values before delivery.
     master["DK"].TextString="20";master["COS"].TextString="+3.900";CadEngine.Evaluate(db,tx,ids);
     Check(all.OfType<AttributeReference>().Where(a=>a.Tag=="THEP"&&a.HasFields).All(a=>!a.TextString.Contains("22")),"Nested section steel FIELD display refreshes in the same evaluation");
     var preview=Path.Combine(Path.GetDirectoryName(file),"preview-"+Path.GetFileNameWithoutExtension(file));Directory.CreateDirectory(preview);DetailScan.Read(db,tx,preview);tx.Commit();
    }
    db.SaveAs(file,DwgVersion.AC1032);
   }
  }
 }
}
