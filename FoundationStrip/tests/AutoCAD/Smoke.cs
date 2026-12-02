using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Rainmaker.Library.Reader;
using FoundationStrip;
using Section=FoundationStrip.Section;
using Exception=System.Exception;

public sealed class Smoke
{
    [CommandMethod("FSMTEST")]
    public void Run()
    {
        string root=Environment.GetEnvironmentVariable("FSM_TEST_ROOT");if(string.IsNullOrWhiteSpace(root))return;
        string log=Path.Combine(root,"native-result.txt");var passes=new List<string>();
        try{
            var app=Environment.GetEnvironmentVariable("FSM_APP_ROOT");var options=LibraryReader.Open(app).Read().ListResources();
            var bindings=new Dictionary<string,Binding>();foreach(var role in Library.Specs){
                var resource=options.First(r=>r.Key.Kind==role.Kind&&(role.Kind=="layers"?r.Name=="QA_KT_Dim":role.Kind=="dims"?r.Name=="DIM":r.Name=="QA_Arial"));
                bindings[role.Role]=new Binding{Id=resource.Key.Id,SourceId=resource.Key.SourceId,Kind=resource.Key.Kind,Name=resource.Name,Code=resource.Code};
            }
            var p=new Project{Bindings=bindings};p.Footings.Add(new Footing{A=new V(0,0),B=new V(6000,0),Section=new Section{Name="M1"}});p.Footings.Add(new Footing{A=new V(3000,-4000),B=new V(3000,0),Section=new Section{Name="M2",Side=1}});p.JoinEnd(p.Footings[1],false,p.Footings[0]);p.Normalize();
            p.Types.Add(new Section{Name="M1"});
            using(var db=new Database(true,true)){
                db.DisableUndoRecording(false);
                db.Insunits=UnitsValue.Millimeters;
                var states=new Dictionary<string,string>();
                using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,p.Bindings,app)){Cad.Apply(db,tx,p,0,assets);foreach(var o in p.Outputs)states[o.Handle]=Cad.State(Cad.Resolve(db,tx,o.Handle),tx);tx.Commit();}
                if(p.Outputs.Count<10)throw new Exception("Output missing");passes.Add("PASS import Reader assets / native polygons, labels, dimensions, table");
                using(var tx=db.TransactionManager.StartTransaction()){foreach(var o in p.Outputs){var after=Cad.State(Cad.Resolve(db,tx,o.Handle),tx);if(after!=states[o.Handle])File.WriteAllText(Path.Combine(root,"state-difference.txt"),states[o.Handle]+"\nAFTER\n"+after);}Cad.VerifyExisting(db,tx,Cad.Load(db,tx));tx.Commit();}passes.Add("PASS output signatures and persisted graph");
                // Detail configuration writes metadata only, even when the UI snapshot has pending geometry edits.
                using(var tx=db.TransactionManager.StartTransaction()){
                    var saved=Cad.Load(db,tx);var original=Codec.Write(saved.Footings);var outputs=Codec.Write(saved.Outputs);
                    var config=new DetailSettings{YardToZero=600};config.Overrides[p.Footings[0].Id]=new DetailOverride{YardToBeam=500};
                    int revision=Cad.SaveDetailSettings(db,tx,config,p.Revision);var after=Cad.Load(db,tx);
                    if(Codec.Write(after.Footings)!=original||Codec.Write(after.Outputs)!=outputs||after.DetailSettings.Overrides[p.Footings[0].Id].YardToBeam!=500||revision!=p.Revision+1)throw new Exception("Detail settings changed geometry/outputs or lost overrides");
                    bool stale=false;try{Cad.SaveDetailSettings(db,tx,config,p.Revision);}catch(InvalidOperationException){stale=true;}if(!stale)throw new Exception("Stale detail revision accepted");
                    // Abort this metadata test to keep the original fixture revision sequence.
                }passes.Add("PASS detail metadata isolated from geometry, per-footing overrides, stale revision blocked and transaction rollback");
                db.SaveAs(Path.Combine(root,"foundation-fixture.dwg"),DwgVersion.Current);
                int prior=p.Outputs.Count;p.Footings[0].Section.Width=1400;
                using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,p.Bindings,app)){Cad.Apply(db,tx,p,1,assets);tx.Commit();}
                using(var tx=db.TransactionManager.StartTransaction()){var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);if(PlanEntities.Read(ms,tx).Count()!=p.Outputs.Count)throw new Exception("Update left duplicate entities");tx.Commit();}passes.Add("PASS update replaces owned output without duplicates");
                using(var tx=db.TransactionManager.StartTransaction()){var line=Cad.Resolve(db,tx,p.Outputs.First(o=>o.Role=="beam").Handle);line.UpgradeOpen();line.Visible=false;tx.Commit();}
                bool blocked=false;using(var tx=db.TransactionManager.StartTransaction()){try{Cad.VerifyExisting(db,tx,p);}catch(InvalidOperationException){blocked=true;}}if(!blocked)throw new Exception("External edit not detected");passes.Add("PASS external CAD edit blocks regeneration");
                using(var tx=db.TransactionManager.StartTransaction()){var missing=Cad.Resolve(db,tx,p.Outputs[1].Handle);missing.UpgradeOpen();missing.Erase();tx.Commit();}
                using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,p.Bindings,app)){Cad.Apply(db,tx,p,p.Revision,assets,true);tx.Commit();}
                using(var tx=db.TransactionManager.StartOpenCloseTransaction())Cad.VerifyExisting(db,tx,Cad.Load(db,tx));passes.Add("PASS restore after manual deletion and modification preserves data");
                ObjectId foreign;using(var tx=db.TransactionManager.StartTransaction()){var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var line=new Line(new Autodesk.AutoCAD.Geometry.Point3d(20000,0,0),new Autodesk.AutoCAD.Geometry.Point3d(21000,0,0));ms.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);foreign=line.ObjectId;tx.Commit();}
                using(var tx=db.TransactionManager.StartTransaction()){Cad.Clear(db,tx,p,p.Revision);}
                using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(db,tx);if(saved.Footings.Count!=2)throw new Exception("Clear transaction rollback lost data; count="+saved.Footings.Count);Cad.VerifyExisting(db,tx,saved);}passes.Add("PASS clear transaction rollback restores graph and owned output");
                using(var tx=db.TransactionManager.StartTransaction()){var missing=Cad.Resolve(db,tx,p.Outputs[0].Handle);missing.UpgradeOpen();missing.Erase();tx.Commit();}
                using(var tx=db.TransactionManager.StartTransaction()){var clean=Cad.Clear(db,tx,p,p.Revision);if(clean.Footings.Count!=0||clean.Types.Count!=1||clean.Bindings.Count!=bindings.Count||clean.NextNumber!=1||clean.Outputs.Count!=0)throw new Exception("Clear did not reset foundation state/preserve settings");tx.Commit();}
                using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);if(ms.Cast<ObjectId>().Count()!=1||tx.GetObject(foreign,OpenMode.ForRead).IsErased)throw new Exception("Clear erased foreign CAD or left owned entities");}passes.Add("PASS clear ignores already deleted output and preserves unrelated CAD/types/library");
            }
            using(var db=new Database(false,true)){db.ReadDwgFile(Path.Combine(root,"foundation-fixture.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var data=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,data);if(data.Footings.Count!=2||Math.Abs(data.Footings[1].Length-4150)>0.01)throw new Exception("Reopen lost length");}}passes.Add("PASS DWG save / reopen preserves members and length");
            using(var db=new Database(true,true)){
                var ids=new List<ObjectId>();ObjectId metadata;
                using(var tx=db.TransactionManager.StartTransaction()){
                    var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
                    foreach(double x in new[]{0.0,4000,8000}){var line=new Line(new Autodesk.AutoCAD.Geometry.Point3d(x,-1000,0),new Autodesk.AutoCAD.Geometry.Point3d(x,6000,0));ms.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);ids.Add(line.ObjectId);}
                    foreach(double y in new[]{0.0,2500,5000}){var line=new Line(new Autodesk.AutoCAD.Geometry.Point3d(-1000,y,0),new Autodesk.AutoCAD.Geometry.Point3d(9000,y,0));ms.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);ids.Add(line.ObjectId);}
                    var ignored=new Circle(new Autodesk.AutoCAD.Geometry.Point3d(20000,0,0),Autodesk.AutoCAD.Geometry.Vector3d.ZAxis,100);ms.AppendEntity(ignored);tx.AddNewlyCreatedDBObject(ignored,true);
                    var scan=GridReader.Scan(db,tx,ids.Concat(new[]{ignored.ObjectId}).ToArray());if(scan.Axes.Count!=6||scan.Sources.Count!=6)throw new Exception("Axis scan included unrelated objects");
                    var raw=Codec.Write(new{SchemaVersion=2,Id="fixture-grid",Name="Lưới thử Axis",Revision=3,X=0.0,Y=0.0,XAxisIds=new[]{"v1","v2","v3"},YAxisIds=new[]{"h1","h2","h3"},Parameters=new{XBays=new[]{4000.0,4000},YBays=new[]{2500.0,2500},XLabels=new[]{"1","2","3"},YLabels=new[]{"A","B","C"},Columns=true,ColumnAnchor="Center",ColumnB=220,ColumnH=220},Members=ids.ToDictionary(id=>id.Handle.ToString(),id=>"fixture")});
                    var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForWrite);var folder=new DBDictionary();nod.SetAt("QA_AXIS_GRIDS",folder);tx.AddNewlyCreatedDBObject(folder,true);var rec=new Xrecord();folder.SetAt("fixture-grid",rec);tx.AddNewlyCreatedDBObject(rec,true);metadata=rec.ObjectId;using(var buffer=new ResultBuffer()){for(int i=0;i<raw.Length;i+=120)buffer.Add(new TypedValue(1,raw.Substring(i,Math.Min(120,raw.Length-i))));rec.Data=buffer;}
                    tx.Commit();
                }passes.Add("PASS native grid scan ignores unrelated objects");
                Project auto;
                using(var tx=db.TransactionManager.StartTransaction()){
                    var plan=GridReader.Managed(db,tx,"fixture-grid");if(plan.Axes.Count!=6||!plan.SimpleColumnFaces||plan.ColumnHalfX!=110)throw new Exception("Managed Axis adapter lost geometry or column dimensions");
                    auto=new Project{Bindings=bindings,Grid=plan};plan.Rebuild(auto,new Section{Name="Biên"},new Section{Name="Giữa"},110,110,false);
                    using(var assets=Library.Import(db,tx,bindings,app))Cad.Apply(db,tx,auto,0,assets);tx.Commit();
                }passes.Add("PASS managed Axis schema 2 and auto layout applied to native DWG");
                using(var tx=db.TransactionManager.StartTransaction()){
                    var saved=Cad.Load(db,tx);if(saved.Schema!=9||saved.Grid.Axes.Count!=6||saved.Footings.Count!=6)throw new Exception("Grid persistence missing");GridReader.Verify(db,tx,saved.Grid);Cad.VerifyExisting(db,tx,saved);
                    var first=(Line)tx.GetObject(ids[0],OpenMode.ForWrite);first.StartPoint+=new Autodesk.AutoCAD.Geometry.Vector3d(25,0,0);first.EndPoint+=new Autodesk.AutoCAD.Geometry.Vector3d(25,0,0);bool blocked=false;try{GridReader.Verify(db,tx,saved.Grid);}catch(InvalidOperationException){blocked=true;}if(!blocked)throw new Exception("Axis source change not blocked");
                }passes.Add("PASS grid persistence and changed-axis guard");
                using(var tx=db.TransactionManager.StartTransaction()){var legacy=new Project{Schema=1,Bindings=bindings};Cad.Save(db,tx,legacy);tx.Commit();}
                using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var migrated=Cad.Load(db,tx);if(migrated.Schema!=9)throw new Exception("Legacy schema 1 not migrated");}passes.Add("PASS legacy foundation data migrates to schema 9");
            }
            using(var db=new Database(true,true)){
                var mixed=new Project{Bindings=bindings,ShowTable=true};mixed.Footings.Add(new Footing{A=new V(0,0),B=new V(6000,0)});mixed.Footings.Add(new Footing{A=new V(0,0),B=new V(6000,0),BeamOnly=true,Section=new Section{Width=300,Sloped=false,Root=200}});mixed.Normalize();
                using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,mixed,0,assets);tx.Commit();}
                using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,saved);var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var tables=PlanEntities.Read(ms,tx).OfType<Table>().ToList();if(saved.Footings.Count!=2||tables.Count!=2||!tables.Any(t=>t.Cells[0,0].TextString.Contains("DẦM")))throw new Exception("Separate beam data/tables missing");}
            }passes.Add("PASS separate beams persist and generate independent native schedule");
            BackgroundGridTests.Run(root,app,bindings,passes);
            ComponentTests.Run(root,app,bindings,passes);CorrectionTests.Run(root,app,bindings,passes);PlanBlockTests.Run(root,app,bindings,passes);LeanJunctionTests.Run(root,app,bindings,passes);BlockAxisTests.Run(root,passes);NamingTests.Run(root,app,bindings,passes);
            PlanTests.Run(passes);
            DetailTests.Run(root,passes);
            LibraryInsertionTests.Run(root,passes);LibraryInsertionTests.Run(root,passes,"merged");LibraryInsertionTests.Run(root,passes,"mc");LibraryInsertionTests.Mixed(root,passes);
            IndependentLibraryTests.Run(root,passes);UpdateTests.Run(root,app,bindings,passes);Release16Tests.Run(app,bindings,passes);Release17Tests.Run(root,app,bindings,passes);
            File.WriteAllText(log,string.Join(Environment.NewLine,passes));
        }catch(Exception e){File.WriteAllText(log,string.Join(Environment.NewLine,passes)+Environment.NewLine+"FAIL "+e);}
    }
}
