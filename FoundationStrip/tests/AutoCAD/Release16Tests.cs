using System;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using FoundationStrip;
internal static class Release16Tests
{
    internal static void Run(string app,Dictionary<string,Binding> bindings,List<string> passes)
    {
        using(var db=new Database(true,true)){
            var p=new Project{Bindings=bindings,ShowTable=true};p.Footings.Add(new Footing{A=new V(320000,440000),B=new V(326000,440000)});p.Normalize();ObjectId extra;
            using(var tx=db.TransactionManager.StartTransaction()){var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var line=new Line(new Point3d(320000,440000,0),new Point3d(326000,440000,0));ms.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);extra=line.ObjectId;p.Background.AddRange(Cad.Lines(line,tx));tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,0,assets);tx.Commit();}
            var reference=p.GeometryReference;var geometric=p.Outputs.Where(o=>Cad.GeometryRole(o.Role)).Select(o=>o.Handle).ToArray();
            using(var tx=db.TransactionManager.StartTransaction()){p=Cad.MovePlan(db,tx,p.Revision,new V(3000,500),new[]{extra});tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){Cad.VerifyExisting(db,tx,p);if(((Line)tx.GetObject(extra,OpenMode.ForRead)).StartPoint.X!=323000)throw new Exception("Extra CAD object failed to move");}
            // Change insertion point without changing a single world-space geometry point.
            Point3d before;using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var b=(BlockReference)Cad.Resolve(db,tx,reference);var line=(Line)Cad.Resolve(db,tx,geometric[0]);before=line.StartPoint.TransformBy(b.BlockTransform);}
            using(var tx=db.TransactionManager.StartTransaction()){p=Cad.SetAnchor(db,tx,p.Revision,new V(324000,440900));tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var b=(BlockReference)Cad.Resolve(db,tx,reference);var line=(Line)Cad.Resolve(db,tx,geometric[0]);if(before.DistanceTo(line.StartPoint.TransformBy(b.BlockTransform))>.001)throw new Exception("Changing insertion point displaced geometry");}
            // Simulate accidental native MOVE of the original block only; annotations stay.
            using(var tx=db.TransactionManager.StartTransaction()){var b=(BlockReference)Cad.Resolve(db,tx,reference);b.UpgradeOpen();b.TransformBy(Matrix3d.Displacement(new Vector3d(12000,-8000,0)));tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction()){p=Cad.Reconnect(db,tx,p.Revision,Cad.Resolve(db,tx,reference).ObjectId);tx.Commit();}
            var annotation=p.Outputs.First(o=>o.Role=="annotation"&&o.FootingId!=null);var annotationHandle=annotation.Handle;
            using(var tx=db.TransactionManager.StartTransaction()){var text=(DBText)Cad.Resolve(db,tx,annotationHandle);text.UpgradeOpen();text.Position=new Point3d(900000,800000,0);if(!Cad.SyncLabels(db,tx,p))throw new Exception("Far label move not detected");tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){p=Cad.ResetAnnotations(db,tx,p.Revision,"all-annotations",assets);tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){Cad.VerifyExisting(db,tx,p);if(!geometric.SequenceEqual(p.Outputs.Where(o=>Cad.GeometryRole(o.Role)).Select(o=>o.Handle)))throw new Exception("Annotation reset rebuilt geometry");if(p.Outputs.First(o=>o.FootingId==annotation.FootingId&&o.Role=="annotation").Handle!=annotationHandle)throw new Exception("Annotation reset duplicated existing label");}
            // Missing label is recreated, existing tables reset without rebuilding foundations.
            using(var tx=db.TransactionManager.StartTransaction()){var text=Cad.Resolve(db,tx,annotationHandle);text.UpgradeOpen();text.Erase();tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){p=Cad.ResetAnnotations(db,tx,p.Revision,"labels",assets);tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){Cad.VerifyExisting(db,tx,p);if(p.Outputs.Count(o=>o.FootingId==annotation.FootingId&&o.Role=="annotation")!=1)throw new Exception("Missing label restoration created duplicates");}
        }
        passes.Add("PASS 0.16 additional CAD selection move, source signatures, stable world geometry after base-point change, original-block reconnect after native MOVE, far label sync, annotation reset and missing-label recovery without geometry rebuild");
    }
}
