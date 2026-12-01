using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using FoundationStrip;
internal static class PlanTests
{
    internal static void Run(List<string> passes)
    {
        using(var db=new Database(true,true)){db.DisableUndoRecording(false);var p=new Project();p.Footings.Add(new Footing{A=new V(0,0),B=new V(5000,0)});ObjectId original;
            using(var tx=db.TransactionManager.StartTransaction()){var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var line=new Line(Point3d.Origin,new Point3d(5000,0,0));ms.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);original=line.ObjectId;p.Outputs.Add(new OutputRef{Handle=line.Handle.ToString(),Signature=Cad.Signature(line,tx)});Cad.Save(db,tx,p);tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction()){p=PlanStore.Execute(db,tx,p,p.Revision,"save",null,"Tầng 1");tx.Commit();}string first=p.PlanId;
            using(var tx=db.TransactionManager.StartTransaction()){p=PlanStore.Execute(db,tx,p,p.Revision,"copy",null,"Phương án 2");tx.Commit();}string second=p.PlanId;if(p.Outputs.Count!=0||!p.NeedsApply)throw new Exception("New plan retained shared output ownership");p.Footings[0].Section.Width=1500;
            using(var tx=db.TransactionManager.StartTransaction()){p=PlanStore.Execute(db,tx,p,p.Revision,"save",second,"Phương án 2");tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction()){p=PlanStore.Execute(db,tx,p,p.Revision,"open",first,null);tx.Commit();}if(p.Footings[0].Width!=1200||p.Outputs.Count!=1||p.NeedsApply)throw new Exception("Open lost independent plan snapshot/output handles");
            p.DetailSettings.Overrides[p.Footings[0].Id]=new DetailOverride{MainDiameter=22};using(var tx=db.TransactionManager.StartTransaction()){p=PlanStore.Execute(db,tx,p,p.Revision,"save",first,p.PlanName);tx.Commit();}if(!p.NeedsApply)throw new Exception("DK-only plan edit lost pending Apply flag");
            using(var tx=db.TransactionManager.StartTransaction()){p=PlanStore.Execute(db,tx,p,p.Revision,"rename",first,"Mặt bằng chính");tx.Commit();}if(p.PlanName!="Mặt bằng chính")throw new Exception("Plan rename lost name");
            using(var tx=db.TransactionManager.StartTransaction()){p=PlanStore.Execute(db,tx,p,p.Revision,"delete",second,null);tx.Commit();}using(var tx=db.TransactionManager.StartOpenCloseTransaction()){if(tx.GetObject(original,OpenMode.ForRead).IsErased||PlanStore.Read(db,tx).Count!=1)throw new Exception("Deleting other plan erased active output");}
            using(var tx=db.TransactionManager.StartTransaction()){PlanStore.Execute(db,tx,p,p.Revision,"delete",first,null);}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){if(PlanStore.Read(db,tx).Count!=1||tx.GetObject(original,OpenMode.ForRead).IsErased)throw new Exception("Plan-delete rollback lost data");}
            using(var tx=db.TransactionManager.StartTransaction()){p=PlanStore.Execute(db,tx,p,p.Revision,"delete",first,null);tx.Commit();}if(p.Footings.Count!=0||p.PlanId!=null)throw new Exception("Delete active plan failed");
        }passes.Add("PASS named plans save/copy/open/rename/delete, separate output ownership, preserved other plan and transaction rollback");
    }
}
