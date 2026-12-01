using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using FoundationStrip;

internal static class BlockAxisTests
{
    internal static void Run(string root,List<string> passes)
    {
        using(var db=new Database(true,true)){
            ObjectId instance,attributeId;AxisPlan grid;
            using(var tx=db.TransactionManager.StartTransaction()){
                var table=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);var inner=new BlockTableRecord{Name="TEST_AXES"};table.Add(inner);tx.AddNewlyCreatedDBObject(inner,true);
                Action<Entity> add=e=>{inner.AppendEntity(e);tx.AddNewlyCreatedDBObject(e,true);};
                foreach(double x in new[]{0.0,4000,8000})add(new Line(new Point3d(x,-1000,0),new Point3d(x,7000,0)));
                foreach(double y in new[]{0.0,6000})add(new Line(new Point3d(-1000,y,0),new Point3d(9000,y,0)));
                add(new Line(new Point3d(3500,4000,0),new Point3d(9000,4000,0)));
                var head=new BlockTableRecord{Name="TEST_HEAD"};table.Add(head);tx.AddNewlyCreatedDBObject(head,true);var circle=new Circle(Point3d.Origin,Vector3d.ZAxis,100);head.AppendEntity(circle);tx.AddNewlyCreatedDBObject(circle,true);var bubble=new BlockReference(new Point3d(0,-1000,0),head.ObjectId);inner.AppendEntity(bubble);tx.AddNewlyCreatedDBObject(bubble,true);var attribute=new AttributeReference{Tag="AXIS",TextString="AX-1",Position=new Point3d(50,-1000,0),Height=100};bubble.AttributeCollection.AppendAttribute(attribute);tx.AddNewlyCreatedDBObject(attribute,true);attributeId=attribute.ObjectId;
                var outer=new BlockTableRecord{Name="TEST_NESTED_AXES"};table.Add(outer);tx.AddNewlyCreatedDBObject(outer,true);var nested=new BlockReference(new Point3d(1000,2000,0),inner.ObjectId);outer.AppendEntity(nested);tx.AddNewlyCreatedDBObject(nested,true);
                var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var block=new BlockReference(new Point3d(20000,30000,0),outer.ObjectId){ScaleFactors=new Scale3d(-2,3,1),Rotation=Math.PI/2};ms.AppendEntity(block);tx.AddNewlyCreatedDBObject(block,true);instance=block.ObjectId;
                grid=GridReader.Scan(db,tx,new[]{instance});if(grid.Axes.Count!=6||grid.Sources.Count!=6||!grid.Axes.Any(a=>grid.Nodes(a).Count==2))throw new Exception("Nested mirrored/non-uniform block scan lost finite local axis");
                if(Math.Abs(grid.Sources[0].A.X-17000)>.01||Math.Abs(grid.Sources[0].A.Y-28000)>.01)throw new Exception("Nested transform order incorrect");if(!grid.Axes.Any(a=>a.Label=="AX-1"&&a.SourceLabel))throw new Exception("Nested ATT label not recognized at head centre");GridReader.Verify(db,tx,grid);tx.Commit();
            }
            using(var tx=db.TransactionManager.StartTransaction()){var block=(BlockReference)tx.GetObject(instance,OpenMode.ForWrite);block.Position+=new Vector3d(500,0,0);((AttributeReference)tx.GetObject(attributeId,OpenMode.ForWrite)).TextString="AX-2";tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction()){bool rejected=false;try{GridReader.Verify(db,tx,grid);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Changed source block not detected");var updated=GridReader.Refresh(db,tx,grid);if(Math.Abs(updated.Sources[0].A.X-grid.Sources[0].A.X-500)>.01)throw new Exception("Block refresh did not use new transform");if(!updated.Axes.Any(a=>a.Label=="AX-2"))throw new Exception("Changed ATT label not refreshed");var p=new Project{Grid=updated};Cad.Save(db,tx,p);tx.Commit();}
            db.SaveAs(Path.Combine(root,"nested-axis-fixture.dwg"),DwgVersion.Current);
        }
        passes.Add("PASS nested block axes, mirrored/non-uniform transforms, finite partial axis, source change guard and refresh");
    }
}
