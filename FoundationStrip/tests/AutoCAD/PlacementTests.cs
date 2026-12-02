using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using FoundationStrip;
public sealed class PlacementTests
{
    [CommandMethod("FSMPLACETEST")]
    public void Command()
    {
        string root=Environment.GetEnvironmentVariable("FSM_TEST_ROOT"),app=Environment.GetEnvironmentVariable("FSM_APP_ROOT");
        try{
            var options=Rainmaker.Library.Reader.LibraryReader.Open(app).Read().ListResources();var bindings=new Dictionary<string,Binding>();
            foreach(var role in Library.Specs){var r=options.First(x=>x.Key.Kind==role.Kind&&(role.Kind=="layers"?x.Name=="QA_KT_Dim":role.Kind=="dims"?x.Name=="DIM":x.Name=="QA_Arial"));bindings[role.Role]=new Binding{Id=r.Key.Id,SourceId=r.Key.SourceId,Kind=r.Key.Kind,Name=r.Name,Code=r.Code};}
            using(var db=new Database(true,true)){
                var p=new Project{Bindings=bindings};p.Footings.Add(new Footing{A=new V(320000,-440000),B=new V(326000,-440000)});p.Normalize();
                Action apply=()=>{using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,p.Revision,assets);tx.Commit();}};
                apply();string reference=p.GeometryReference,definition=p.GeometryDefinition;
                Point3d label;using(var tx=db.TransactionManager.StartOpenCloseTransaction()){label=((DBText)Cad.Resolve(db,tx,p.Outputs.First(o=>o.Role=="annotation").Handle)).Position;}
                p.Origin=new V(5000,8000);p.Placed=true;apply();
                using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                    Cad.VerifyExisting(db,tx,p);var block=(BlockReference)Cad.Resolve(db,tx,reference);var text=(DBText)Cad.Resolve(db,tx,p.Outputs.First(o=>o.Role=="annotation").Handle);
                    if(p.GeometryReference!=reference||p.GeometryDefinition!=definition||block.Position.DistanceTo(new Point3d(5000+p.GeometryAnchor.X,8000+p.GeometryAnchor.Y,0))>.001||text.Position.DistanceTo(label+new Vector3d(5000,8000,0))>.001)throw new InvalidOperationException("Placement did not translate both geometry and labels");
                }
                db.SaveAs(Path.Combine(root,"placement-fixture.dwg"),DwgVersion.Current);
            }
            File.WriteAllText(Path.Combine(root,"placement-result.txt"),"PASS existing placement applies a nonzero origin to a large-coordinate plan; geometry and label both move, block identity retained");
        }catch(System.Exception ex){File.WriteAllText(Path.Combine(root,"placement-result.txt"),"FAIL "+ex);}
    }
}
