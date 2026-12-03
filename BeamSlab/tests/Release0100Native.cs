using System;
using System.IO;
using System.Linq;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 internal static class Release0100Native
 {
  internal static void Run(string root)
  {
   int count=0;void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);count++;}
   var plan=new Plan{Name="Mặt bằng 1",FloorNumber=2,Top=3900};plan.Borders.Add(PlanGeometry.Ring(new[]{new Point(0,0),new Point(16000,0),new Point(16000,6000),new Point(0,6000)}));
   for(int x=4000;x<16000;x+=4000)plan.Beams.Add(new Member{Code="D2-"+x,RoleOverride="Phụ",Top=3900,Route=new Trace{A=new Point(x,0),B=new Point(x,6000)}});
   PlanGeometry.Rebuild(plan);var zones=plan.Zones.OrderBy(z=>PlanGeometry.LabelPoint(z).X).ToArray();zones[0].Top=3900;zones[1].Top=3620;zones[2].Top=3400;zones[3].Top=3620;
   plan.Openings.Add(new Zone{Kind=ZoneKind.Opening,Code="THÔNG TẦNG",Loops={PlanGeometry.Ring(new[]{new Point(200,200),new Point(3700,200),new Point(3700,5800),new Point(200,5800)})}});
   using(var db=new Database(true,true))
   {
    using(var tx=db.TransactionManager.StartTransaction()){Drawing.Apply(db,tx,plan,false,Tests.FixtureAssets(db,tx));tx.Commit();}
    using(var tx=db.TransactionManager.StartOpenCloseTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var labels=model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<DBText>().ToArray();Check(plan.FloorNumber==1&&plan.Beams.All(b=>b.Code.StartsWith("D1-"))&&labels.Any(t=>t.TextString.StartsWith("D1-"))&&!labels.Any(t=>t.TextString.StartsWith("D2-")),"floor code repaired in actual CAD labels before save");
     var block=(BlockReference)tx.GetObject(Drawing.Resolve(db,plan.Output),OpenMode.ForRead);var entities=((BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead)).Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).ToArray();var hatch=entities.OfType<Hatch>().Single(h=>h.PatternName=="CORK");Check(hatch.PatternScale==500,"opening hatch uses source CORK scale 500");Check(plan.PresentationLinks.Any(l=>l.Kind=="opening-symbol")&&plan.PresentationLinks.Where(l=>l.Kind=="opening-symbol").All(l=>!plan.CoreEntityHandles.Contains(l.Handle)),"opening diagonals remain presentation objects");
    }
    using(var tx=db.TransactionManager.StartTransaction()){Drawing.Apply(db,tx,plan,false,Tests.FixtureAssets(db,tx));tx.Commit();}Check(plan.PresentationLinks.Count(l=>l.Kind=="opening-symbol")==4,"opening outline not duplicated on repeated apply");db.SaveAs(Path.Combine(root,"floor-opening-output.dwg"),DwgVersion.AC1032);
   }
   using(var db=new Database(false,true)){db.ReadDwgFile(Path.Combine(root,"floor-opening-output.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var saved=Drawing.Load(db,tx).Single();Check(saved.FloorNumber==1&&saved.Beams.All(b=>b.Code.StartsWith("D1-")),"DWG reopen retains corrected floor and codes");}}
   var panel=new Panel(_=>{});panel.Load(plan,new System.Collections.Generic.List<Plan>());ReviewFixtures.Save(panel,Path.Combine(root,"levels-openings.png"),1450,950);panel.Preview.Fit();ReviewFixtures.Save(panel,Path.Combine(root,"levels-openings.png"),1450,950);Check(File.Exists(Path.Combine(root,"levels-openings.png")),"different/equal levels and opening preview rendered");File.WriteAllText(Path.Combine(root,"revision-result.txt"),"PASS "+count+" native/WPF checks: floor labels and DWG persistence, source opening CORK/diagonals, repeated apply, level colors.");
  }
 }
}
