using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 internal static class Release0120Checks
 {
  static Trace L(double x,double y,double a,double b)=>new Trace{A=new Point(x,y),B=new Point(a,b)};
  static List<Trace> Box(double x,double y,double w,double h)=>PlanGeometry.Ring(new[]{new Point(x,y),new Point(x+w,y),new Point(x+w,y+h),new Point(x,y+h)});
  internal static void Domain()
  {
   void Check(bool value,string label)=>Tests.Check(value,"0.12: "+label);
   var p=new Plan();p.Axes.AddRange(new[]{L(0,0,0,6000),L(4000,0,4000,2000),L(4000,4000,4000,6000),L(8000,0,8000,6000),L(0,0,8000,0),L(0,6000,8000,6000),L(0,3000,2000,3000)});
   var before=p.Axes.Select(a=>new[]{a.A,a.B}).ToArray();Check(AxisScope.Segments(p.Axes).Count==7,"disjoint and short source segments preserved");
   p.Automatic(p.Types.First());Check(p.Beams.All(b=>!AxisScope.SameLine(b.Route,L(4000,0,4000,6000))||b.Route.At(.5).Y<2000||b.Route.At(.5).Y>4000),"no automatic beam over interrupted axis gap");
   var local=p.Beams.Single(b=>AxisScope.SameLine(b.Route,L(0,3000,2000,3000)));Check(local.Route.B.X<=2000.1,"local axis stops at true dead end");
   Check(p.Axes.Select((a,i)=>a.A==before[i][0]&&a.B==before[i][1]).All(x=>x),"topology never mutates source endpoints");
   var main=new Member{RoleOverride="Chính",Route=L(0,0,1000,0)};var secondary=new Member{RoleOverride="Phụ",Route=L(0,1000,1000,1000)};p.ShowMainBeamLabels=false;Check(!p.BeamLabelsVisible(main)&&p.BeamLabelsVisible(secondary),"main label visibility independent of secondary");var copy=Plan.Copy(p);Check(!copy.ShowMainBeamLabels&&copy.ShowSecondaryBeamLabels,"display switches survive snapshot");
   var bounded=new Plan();bounded.Axes.AddRange(new[]{L(0,0,0,6000),L(4000,0,4000,6000),L(8000,0,8000,6000),L(0,0,8000,0),L(0,3000,8000,3000),L(0,6000,8000,6000)});bounded.Automatic(bounded.Types.First());
   var edited=bounded.Beams.First(b=>b.Route.A.X>7000);edited.Edited=true;var manual=new Member{Route=L(10000,0,10000,6000)};bounded.Beams.Add(manual);bounded.Borders.Add(Box(-110,-110,4220,6220));bounded.Automatic(bounded.Types.First());
   Check(bounded.Beams.Any(b=>b.Id==edited.Id)&&bounded.Beams.Any(b=>b.Id==manual.Id)&&bounded.LayoutWarnings.Count>0,"manual/edited beams outside floor retained with warning");Check(bounded.Beams.Where(b=>b.AxisKey!=null&&!b.Edited).All(b=>!AxisScope.Outside(bounded,b)),"automatic footprint stays inside slab border");
   var concave=new Plan();concave.Borders.Add(PlanGeometry.Ring(new[]{new Point(0,0),new Point(6000,0),new Point(6000,2000),new Point(3000,2000),new Point(3000,6000),new Point(0,6000)}));var clips=AxisScope.Clip(concave,new Member{Route=L(-1000,4000,7000,4000),Width=220});Check(clips.Count==1&&Math.Abs(clips[0].A.X)<.1&&Math.Abs(clips[0].B.X-3000)<.1,"concave slab clips actual beam footprint");
   var names=new Plan();names.Axes.AddRange(new[]{L(0,0,0,2000),L(0,4000,0,6000),L(4000,0,4000,6000)});names.AxisNames.AddRange(new[]{"1","1","2"});var warnings=new List<string>();
   var result=AxisNames.Match(names,new[]{new AxisNames.Head{Point=new Point(0,-100),Tag="NAME",Text="2′"},new AxisNames.Head{Point=new Point(0,6100),Tag="NAME",Text="2′"},new AxisNames.Head{Point=new Point(4000,-100),Tag="NAME",Text="A1"}},500,warnings);Check(result.SequenceEqual(new[]{"2′","2′","A1"})&&warnings.Count==0,"ATT names with primes match disjoint segments");
   warnings.Clear();AxisNames.Match(names,new[]{new AxisNames.Head{Point=new Point(0,-100),Text="X"},new AxisNames.Head{Point=new Point(0,6100),Text="Y"}},500,warnings);Check(warnings.Count>0,"conflicting endpoint names reported");
   names.AxisNameOverrides[AxisScope.Key(names.Axes[0])]="2′";Check(Plan.Copy(names).AxisNameOverrides[AxisScope.Key(L(0,-1000,0,7000))]=="2′","manual name survives changed endpoints and JSON");
   var columns=new Plan();ColumnSources.Merge(columns,new Dictionary<string,List<List<Trace>>>{{"A",new List<List<Trace>>{Box(0,0,220,400)}}},new[]{"A"},false);ColumnSources.Merge(columns,new Dictionary<string,List<List<Trace>>>{{"B",new List<List<Trace>>{Box(3000,0,220,400)}}},new[]{"B"},false);Check(columns.Columns.Count==2,"add column retains unselected source");
   ColumnSources.Merge(columns,new Dictionary<string,List<List<Trace>>>{{"A",new List<List<Trace>>{Box(100,0,300,400)}}},new[]{"A"},false);Check(columns.Columns.Count==2&&columns.ColumnFootprints["A"][0][0].A.X==100,"same column source updates without duplicate");
   var conflicts=ColumnSources.Merge(columns,new Dictionary<string,List<List<Trace>>>{{"C",new List<List<Trace>>{Box(200,0,300,400)}}},new[]{"C"},false);Check(conflicts.Count==1&&columns.Columns.Count==2,"different overlapping source flagged");ColumnSources.Merge(columns,new Dictionary<string,List<List<Trace>>>{{"D",new List<List<Trace>>{Box(3000,0,220,400)}}},new[]{"D"},false);Check(columns.Columns.Count==2,"same column footprint not duplicated");
  }
  internal static string MainState(Database db)
  {
   using(var tx=db.TransactionManager.StartOpenCloseTransaction())
   {
    var layers=(LayerTable)tx.GetObject(db.LayerTableId,OpenMode.ForRead);var styles=(TextStyleTable)tx.GetObject(db.TextStyleTableId,OpenMode.ForRead);var dims=(DimStyleTable)tx.GetObject(db.DimStyleTableId,OpenMode.ForRead);var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
    return StructuralDetails.Protocol.Json.Write(new{Layer=db.Clayer.Handle.ToString(),Text=db.Textstyle.Handle.ToString(),Dim=db.Dimstyle.Handle.ToString(),Layers=layers.Cast<ObjectId>().Select(id=>(LayerTableRecord)tx.GetObject(id,OpenMode.ForRead)).Select(l=>new{l.Name,l.IsOff,l.IsLocked,l.IsFrozen,l.IsPlottable,Color=l.Color.ToString(),l.LineWeight,LineType=l.LinetypeObjectId.Handle.ToString()}).OrderBy(l=>l.Name).ToArray(),Styles=styles.Cast<ObjectId>().Select(id=>(TextStyleTableRecord)tx.GetObject(id,OpenMode.ForRead)).Select(s=>new{s.Name,s.FileName,s.BigFontFileName,s.XScale,s.TextSize}).OrderBy(s=>s.Name).ToArray(),Dims=dims.Cast<ObjectId>().Select(id=>(DimStyleTableRecord)tx.GetObject(id,OpenMode.ForRead)).Select(d=>new{d.Name,d.Dimtxt,d.Dimscale}).OrderBy(d=>d.Name).ToArray(),Entities=model.Cast<ObjectId>().Select(id=>id.Handle.ToString()).OrderBy(x=>x).ToArray()});
   }
  }
  internal static void Native(string directory)
  {
   var p=new Plan{Name="Mặt bằng 1"};p.Axes.AddRange(new[]{L(0,0,0,6000),L(4000,0,4000,2000),L(4000,4000,4000,6000),L(8000,0,8000,6000),L(0,0,8000,0),L(0,6000,8000,6000),L(0,3000,2000,3000)});p.AxisNames.AddRange(new[]{"1","2′","2′","3","A","C","B"});p.Automatic(p.Types.First());
   var panel=new Panel(_=>{});panel.Load(p,new List<Plan>());ReviewFixtures.Save(panel,Path.Combine(directory,"finite-axes.png"),1350,900);panel.Preview.Fit();ReviewFixtures.Save(panel,Path.Combine(directory,"finite-axes.png"),1350,900);
   var incoming=AxisNames.Resolve(panel,p.Axes,p.AxisNames,new Dictionary<string,string>{{AxisScope.Key(p.Axes[1]),"2′"}},new List<string>());Tests.Check(incoming[1]=="2′"&&incoming[2]=="2′","manual axis name retained on both finite segments after source refresh");
   using(var db=new Database(true,true))using(var tx=db.TransactionManager.StartTransaction())
   {
    var table=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);var child=new BlockTableRecord{Name="ATT_AXIS_CHILD"};table.Add(child);tx.AddNewlyCreatedDBObject(child,true);var ad=new AttributeDefinition(Point3d.Origin,"X","AXIS_NAME","",db.Textstyle){Height=100};child.AppendEntity(ad);tx.AddNewlyCreatedDBObject(ad,true);
    var parent=new BlockTableRecord{Name="ATT_AXIS_PARENT"};table.Add(parent);tx.AddNewlyCreatedDBObject(parent,true);var head=new BlockReference(new Point3d(100,200,0),child.ObjectId);parent.AppendEntity(head);tx.AddNewlyCreatedDBObject(head,true);var attr=new AttributeReference();attr.SetAttributeFromBlock(ad,head.BlockTransform);attr.TextString="2′";head.AttributeCollection.AppendAttribute(attr);tx.AddNewlyCreatedDBObject(attr,true);var top=new BlockReference(new Point3d(1000,2000,0),parent.ObjectId){Rotation=.2};var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);model.AppendEntity(top);tx.AddNewlyCreatedDBObject(top,true);
    var heads=new List<AxisNames.Head>();AxisNames.ReadHeads(top,tx,Matrix3d.Identity,heads);var expected=head.Position.TransformBy(top.BlockTransform);Tests.Check(heads.Count==1&&heads[0].Text=="2′"&&(heads[0].Point-new Point(expected.X,expected.Y)).Length<.001,"nested ATT axis names read with true insertion transform");
   }
  }
  internal static void ExportIsolation(string dir,IList<Job> jobs,DetailFrameSettings frame)
  {
   var main=Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Database;var prior=HostApplicationServices.WorkingDatabase;
   using(var tx=main.TransactionManager.StartTransaction())
   {
    var layers=(LayerTable)tx.GetObject(main.LayerTableId,OpenMode.ForWrite);if(!layers.Has("MAIN_SENTINEL")){var layer=new LayerTableRecord{Name="MAIN_SENTINEL",Color=Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci,4),IsLocked=true};layers.Add(layer);tx.AddNewlyCreatedDBObject(layer,true);}var styles=(TextStyleTable)tx.GetObject(main.TextStyleTableId,OpenMode.ForWrite);if(!styles.Has("SAME_STYLE")){var style=new TextStyleTableRecord{Name="SAME_STYLE",FileName="simplex.shx"};styles.Add(style);tx.AddNewlyCreatedDBObject(style,true);}tx.Commit();
   }
   var before=MainState(main);HostApplicationServices.WorkingDatabase=main;
   try
   {
    bool conflict=false;try{StructuralDetails.Native.BeamDetailPlacement.Insert(main,jobs,dir,Point3d.Origin,1000,false);}catch(StructuralDetails.Native.ResourceConflictException){conflict=true;}Tests.Check(conflict&&MainState(main)==before,"Resource conflict preflight leaves original DWG untouched before separate export");
    DetailRunner.SaveSingle(jobs,dir,Path.Combine(dir,"isolated-export.dwg"),new BeamExportSettings());Tests.Check(HostApplicationServices.WorkingDatabase==main&&MainState(main)==before,"Standalone export leaves main DWG layer/style/dim/current layer unchanged");
    DetailRunner.SaveSingle(jobs,dir,Path.Combine(dir,"isolated-framed-export.dwg"),new BeamExportSettings{Frame=frame},(db,tx)=>db.LayerZero);Tests.Check(HostApplicationServices.WorkingDatabase==main&&MainState(main)==before,"Framed standalone export leaves main DWG unchanged");
    bool failed=false;var invalid=StructuralDetails.Protocol.Json.Copy(jobs[0]);invalid.Name="missing";try{DetailRunner.SaveSingle(new[]{invalid},dir,Path.Combine(dir,"never.dwg"),new BeamExportSettings());}catch(FileNotFoundException){failed=true;}catch(Autodesk.AutoCAD.Runtime.Exception){failed=true;}Tests.Check(failed&&HostApplicationServices.WorkingDatabase==main&&MainState(main)==before,"Failed export restores original database and all resource state");
    File.WriteAllText(Path.Combine(dir,"release0120-result.txt"),"PASS finite axes / slab boundary / ATT names / incremental columns / separate beam label switches / warehouse axis blocks / main DWG layer-style-dim unchanged for standalone, framed and failed export");
   }finally{HostApplicationServices.WorkingDatabase=prior;}
  }
 }
}
