using System;
using System.IO;
using System.Linq;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
namespace BeamSlab
{
    public sealed partial class Tests
    {
        static void OpeningApplyRegression(string dir)
        {
            using (var db = new Database(true, true))
            {
                var plan = new Plan();
                var loop = PlanGeometry.Ring(new[] {new Point(0,0),new Point(4000,0),new Point(4000,3000),new Point(0,3000)});
                plan.Borders.Add(loop);
                foreach (var route in loop) plan.Beams.Add(new Member {Route=Plan.Copy(route),Top=plan.Top});
                plan.Openings.Add(new Zone {Kind=ZoneKind.Opening,Code="Ô CHỜ THANG",Loops={Plan.Copy(loop)}});
                PlanGeometry.Rebuild(plan);
                var scene = PlanGeometry.Scene(plan);
                Check(!scene.Any(e=>e.Role=="opening"),"Regression fixture: beam-covered opening boundary emits no opening Scene edge");
                Check(Drawing.RequiredResources(plan,scene).Contains("opening"),"Opening hatch symbol requires its layer independently of Scene edges");
                CadResources Imported(Transaction tx)
                {
                    var assets=FixtureAssets(db,tx);
                    var required=Drawing.RequiredResources(plan,PlanGeometry.Scene(plan));
                    foreach(var key in assets.Symbols.Keys.Where(k=>!required.Contains(k)).ToArray())assets.Symbols.Remove(key);
                    return assets;
                }
                using(var tx=db.TransactionManager.StartTransaction())
                {
                    Drawing.Apply(db,tx,plan,false,Imported(tx));tx.Commit();
                }
                plan.Openings[0].Code="Ô THÔNG TẦNG";plan.Openings[0].OpeningInsetX=240;plan.Openings[0].OpeningInsetY=180;
                using(var tx=db.TransactionManager.StartTransaction())
                {
                    Drawing.Apply(db,tx,plan,false,Imported(tx));tx.Commit();
                }
                using(var tx=db.TransactionManager.StartOpenCloseTransaction())
                {
                    var saved=Drawing.Load(db,tx).Single();
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
                    Check(saved.Openings.Single().Code=="Ô THÔNG TẦNG" && model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<DBText>().Any(t=>t.TextString=="Ô THÔNG TẦNG"),"Edit opening caption and tapered symbol then reapply succeeds with imported-only resources");
                    var failed=false;var missing=Imported(tx);missing.Symbols.Remove("opening");
                    try{Drawing.Apply(db,tx,Plan.Copy(saved),false,missing);}catch(InvalidOperationException ex){failed=ex.Message.Contains("Layer biên ô chờ");}
                    Check(failed,"Missing opening layer reports Vietnamese resource name instead of dictionary exception");
                }
                db.SaveAs(Path.Combine(dir,"opening-apply.dwg"),DwgVersion.Current);
            }
        }
    }
}
