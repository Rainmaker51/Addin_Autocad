using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using FoundationStrip;
using Section=FoundationStrip.Section;

internal static class ComponentTests
{
    internal static void Run(string root,string app,Dictionary<string,Binding> bindings,List<string> passes)
    {
        using(var db=new Database(true,true)){
            db.Insunits=UnitsValue.Millimeters;db.DisableUndoRecording(false);var p=new Project{Bindings=bindings};
            p.Footings.Add(new Footing{A=new V(2500,-2000),B=new V(2500,2000)});
            var beam=new Footing{A=new V(0,0),B=new V(5000,0),BeamOnly=true,Section=Project.NewBeamPreset("D1"),LeanStart=55,LeanEnd=55};p.Footings.Add(beam);
            p.Footings.Add(new Footing{A=new V(10000,0),B=new V(11000,0),PadOnly=true,Section=p.PadPreset.Copy()});
            p.Footings.Add(new Footing{A=new V(0,6000),B=new V(2500,6000),BeamOnly=true,Stair=true,Section=p.StairPreset.Copy(),LeanStart=55,LeanEnd=55});p.Normalize();
            using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,0,assets);tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                var saved=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,saved);var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var entities=PlanEntities.Read(ms,tx).ToList();
                if(saved.Schema!=9||saved.Footings.Count!=4||entities.OfType<Table>().Any()||entities.OfType<AlignedDimension>().Count()!=1||Math.Abs(entities.OfType<AlignedDimension>().Single().Measurement-1000)>.01)throw new Exception("Default plan omits schedules/length dimensions but retains pad width");
                var centerLines=entities.OfType<Line>().Where(l=>l.LinetypeId==db.ByLayerLinetype&&Math.Abs(l.StartPoint.X)<.01&&Math.Abs(l.EndPoint.X-(Math.Abs(l.StartPoint.Y-6000)<.01?2500:5000))<.01).ToList();if(centerLines.Count!=2||centerLines.Any(l=>Math.Abs(l.StartPoint.Y-l.EndPoint.Y)>.01))throw new Exception("Independent beam/stair centre lines missing or not axial");
                var rails=entities.OfType<Line>().Where(l=>Math.Max(l.StartPoint.X,l.EndPoint.X)<5000.01&&Math.Abs(l.StartPoint.Y-l.EndPoint.Y)<0.01&&Math.Abs(Math.Abs(l.StartPoint.Y)-110)<0.01).ToList();if(rails.Count!=4||rails.Any(l=>Math.Max(l.StartPoint.X,l.EndPoint.X)>2350.01&&Math.Min(l.StartPoint.X,l.EndPoint.X)<2649.99))throw new Exception("Native DM rails remain beneath footing");
                if(saved.Footings.Single(f=>f.Group=="beam").Length!=5000||saved.Footings.Single(f=>f.Group=="stair").Section.Lean!=100||saved.Footings.Single(f=>f.Group=="pad").Width!=1000)throw new Exception("Component parameters/length lost");
            }
            db.SaveAs(Path.Combine(root,"components-fixture.dwg"),DwgVersion.Current);
            using(var tx=db.TransactionManager.StartTransaction()){var clear=Cad.Clear(db,tx,p,p.Revision);if(clear.Footings.Count!=0||clear.NextPadNumber!=1||clear.NextStairNumber!=1||clear.BeamPreset.Overhang!=55)throw new Exception("Clear component state failed");tx.Commit();}
        }
        using(var db=new Database(false,true)){db.ReadDwgFile(Path.Combine(root,"components-fixture.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var p=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,p);if(p.Footings.Select(f=>f.Group).Distinct().Count()!=4)throw new Exception("Reopen lost component kinds");}}
        passes.Add("PASS native independent beam/pad/stair data, default schedules/length dimensions omitted; pad width retained, ByLayer centre lines, hidden beam rails and unchanged scheduled length");
        using(var db=new Database(true,true)){
            using(var tx=db.TransactionManager.StartTransaction()){var old=new Project{Schema=3};old.Footings.Add(new Footing{A=new V(0,0),B=new V(1000,0),BeamOnly=true,Section=new Section{Width=220,Beam=220,Height=300,Edge=200,Root=200,Lean=0,Overhang=0}});Cad.Save(db,tx,old);tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var migrated=Cad.Load(db,tx);var beam=migrated.Footings.Single();if(migrated.Schema!=9||beam.Section.Beam!=220||beam.Section.Height!=300||beam.Section.Lean!=100||beam.Section.Overhang!=55)throw new Exception("Schema 3 beam lean migration failed");}
        }
        passes.Add("PASS schema 3 migration keeps beam dimensions and adds default 55 mm lean allowances");
        using(var db=new Database(true,true)){db.Insunits=UnitsValue.Millimeters;var p=new Project{Bindings=bindings};var b=Codec.Clone(p.BrickProfiles[0]);p.Footings.Add(new Footing{A=new V(0,0),B=new V(5000,0),Brick=b,Section=new Section{Name=b.Name,Width=b.Width,Beam=b.Beam,Height=b.Height,Root=140,Edge=140,Sloped=false}});p.Normalize();using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,0,assets);tx.Commit();}using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,saved);if(saved.Footings.Single().Code!="MG-01"||saved.Footings.Single().Brick.Courses.Count!=3||saved.NextBrickNumber!=2)throw new Exception("Native masonry plan lost course geometry or numbering");}using(var tx=db.TransactionManager.StartTransaction()){var cleared=Cad.Clear(db,tx,p,p.Revision);if(cleared.NextBrickNumber!=1)throw new Exception("Clear did not reset MG numbering");tx.Commit();}}
        passes.Add("PASS masonry plan generates stepped outlines, persists courses and MG numbering; clear resets MG01");
    }
}
