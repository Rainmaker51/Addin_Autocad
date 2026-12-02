using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using FoundationStrip;
internal static class UpdateTests
{
    internal static void Run(string root,string app,Dictionary<string,Binding> bindings,List<string> passes)
    {
        string file=Path.Combine(root,"move-plan-fixture.dwg");
        using(var db=new Database(true,true)){
            db.DisableUndoRecording(false);var p=new Project{Bindings=bindings,ShowTable=true,ShowDim=true};
            p.Footings.Add(new Footing{A=new V(320000,440000),B=new V(326000,440000)});
            ObjectId background;using(var tx=db.TransactionManager.StartTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var line=new Line(new Point3d(330000,430000,0),new Point3d(331000,430000,0));model.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);background=line.ObjectId;p.Background=Cad.BackgroundLines(line,tx,new List<string>());tx.Commit();}
            var sources=new List<BackgroundLine>();using(var tx=db.TransactionManager.StartTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);foreach(var l in new[]{new BackgroundLine{A=new V(320000,439000),B=new V(320000,446000)},new BackgroundLine{A=new V(326000,439000),B=new V(326000,446000)},new BackgroundLine{A=new V(319000,440000),B=new V(327000,440000)},new BackgroundLine{A=new V(319000,445000),B=new V(327000,445000)}}){var entity=new Line(new Point3d(l.A.X,l.A.Y,0),new Point3d(l.B.X,l.B.Y,0));model.AppendEntity(entity);tx.AddNewlyCreatedDBObject(entity,true);sources.AddRange(Cad.Lines(entity,tx));}tx.Commit();}p.Grid=AxisPlan.Recognize(sources);p.Normalize();
            using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,0,assets);tx.Commit();}
            var before=new Dictionary<string,Point3d>();string reference=p.GeometryReference,definition=p.GeometryDefinition;var handles=p.Outputs.Select(o=>o.Handle).ToArray();
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){foreach(var o in p.Outputs){var e=Cad.Resolve(db,tx,o.Handle);if(e.OwnerId==SymbolUtilityServices.GetBlockModelSpaceId(db))before[o.Handle]=e.GeometricExtents.MinPoint;}if(p.Outputs.Any(o=>o.Role.StartsWith("axis")))throw new Exception("Apply duplicated source axes");}
            var delta=new V(7500,-2400);Project moved;using(var tx=db.TransactionManager.StartTransaction()){moved=Cad.MovePlan(db,tx,p.Revision,delta);tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){Cad.VerifyExisting(db,tx,moved);if(moved.GeometryReference!=reference||moved.GeometryDefinition!=definition||!handles.SequenceEqual(moved.Outputs.Select(o=>o.Handle)))throw new Exception("Move rebuilt or replaced owned geometry");foreach(var kv in before){var actual=Cad.Resolve(db,tx,kv.Key).GeometricExtents.MinPoint;var expected=kv.Value+new Vector3d(delta.X,delta.Y,0);if(actual.DistanceTo(expected)>.02)throw new Exception("Owned annotation/axis/table did not move: "+kv.Key);}if(((BlockReference)Cad.Resolve(db,tx,reference)).Position.DistanceTo(new Point3d(delta.X+p.GeometryAnchor.X,delta.Y+p.GeometryAnchor.Y,0))>.001)throw new Exception("Block position incorrect");}
            // Abort a second move: neither graphics nor metadata may be committed.
            using(var tx=db.TransactionManager.StartTransaction())Cad.MovePlan(db,tx,moved.Revision,new V(9999,0));
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var after=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,after);if(after.Origin.X!=moved.Origin.X||after.Revision!=moved.Revision)throw new Exception("Aborted move changed saved data");}
            // Continue editing at new location, then move again without rebuilding.
            moved.Footings[0].Section.Width=1400;using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,moved,moved.Revision,assets);tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction()){moved=Cad.MovePlan(db,tx,moved.Revision,new V(-1000,500));tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction()){var line=(Entity)tx.GetObject(background,OpenMode.ForWrite);line.TransformBy(Matrix3d.Displacement(new Vector3d(10000,10000,0)));tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction())if(Cad.ChangedBackground(db,tx,moved)==null)throw new Exception("Moved background was not detected");
            moved.Background.Clear();using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,moved,moved.Revision,assets);tx.Commit();}
            db.SaveAs(file,DwgVersion.Current);
        }
        using(var db=new Database(false,true)){db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var p=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,p);if(p.Origin.X!=6500||p.Origin.Y!=-1900||p.Footings[0].Width!=1400)throw new Exception("Move/reapply position lost after reopen");}}
        passes.Add("PASS whole-plan two-point move primitive: original handles/block retained, source axes not duplicated; table/labels translated, abort rolls back, edit/reapply/repeated move and DWG reopen keep new position; moved reference background can be detected and detached without blocking Apply");
    }
}
