using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using FoundationStrip;
internal static class LeanJunctionTests
{
    internal static void Run(string root,string app,Dictionary<string,Binding> bindings,List<string> passes)
    {
        var p=new Project{Bindings=bindings};p.Footings.AddRange(new[]{new Footing{A=new V(0,0),B=new V(6000,0),BeamOnly=true,Section=Project.NewBeamPreset("D"),LeanStart=55,LeanEnd=55},new Footing{A=new V(3000,2500),B=new V(3000,0),BeamOnly=true,Section=Project.NewBeamPreset("D"),LeanStart=55,LeanEnd=55}});p.Normalize();double length=p.Footings.Sum(f=>f.Length);string file=Path.Combine(root,"beam-lean-junction.dwg");
        using(var db=new Database(true,true)){using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,0,assets);tx.Commit();}db.SaveAs(file,DwgVersion.Current);}
        using(var db=new Database(false,true)){db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,saved);var lines=saved.Outputs.Where(o=>o.Role=="lean").Select(o=>Cad.Resolve(db,tx,o.Handle)).OfType<Line>().ToList();Func<V,bool> present=point=>lines.Any(l=>V.Distance(point,new V(l.StartPoint.X,l.StartPoint.Y),new V(l.EndPoint.X,l.EndPoint.Y))<.01);if(!present(new V(3000,-165))||present(new V(3000,165))||saved.Footings.Sum(f=>f.Length)!=length)throw new Exception("Beam-to-beam lean exterior gap/internal seam or changed scheduled length");}}
        passes.Add("PASS native beam-to-beam lean exterior remains continuous, internal junction seam removed, original route lengths retained after DWG save/reopen");
    }
}
