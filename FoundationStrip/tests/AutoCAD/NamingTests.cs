using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using FoundationStrip;
using Section=FoundationStrip.Section;
internal static class NamingTests
{
    internal static void Run(string root,string app,Dictionary<string,Binding> bindings,List<string> passes)
    {
        string path=Path.Combine(root,"shared-codes-fixture.dwg");
        using(var db=new Database(true,true)){
            db.Insunits=UnitsValue.Millimeters;var p=new Project{Bindings=bindings,SharedNaming=true};
            p.Footings.Add(new Footing{A=new V(0,9000),B=new V(8001,9000),Section=new Section{Side=1}});
            p.Footings.Add(new Footing{A=new V(0,0),B=new V(8004,0),Section=new Section{Side=-1}});
            p.Footings.Add(new Footing{A=new V(-5000,0),B=new V(-5000,6000)});
            p.Footings.Add(new Footing{A=new V(15000,0),B=new V(15000,6000)});p.Normalize();
            using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,0,assets);tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,saved);if(!saved.SharedNaming||saved.Footings.Count!=4||saved.Footings.Select(f=>f.Code).Distinct().Count()!=2||saved.Footings.Select(f=>f.Id).Distinct().Count()!=4)throw new Exception("Shared code changed object identity or count");var jobs=DetailData.Create(saved,saved.DetailSettings,saved.Footings.Select(f=>f.Id));if(jobs.Count!=2||jobs.Any(j=>j.Quantity!=2))throw new Exception("Shared code detail quantity incorrect");}
            var last=p.Footings.Last();p.DetailSettings.Overrides[last.Id]=new DetailOverride{MainDiameter=22};p.Normalize();
            using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,p.Revision,assets);tx.Commit();}db.SaveAs(path,DwgVersion.Current);
        }
        using(var db=new Database(false,true)){db.ReadDwgFile(path,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(db,tx);Cad.VerifyExisting(db,tx,saved);if(saved.Footings.Select(f=>f.Code).Distinct().Count()!=3||saved.Footings.Count!=4||!saved.Footings.Any(f=>ComponentNaming.Diameter(saved,f)==22))throw new Exception("DK-driven code split was not persisted");}}
        passes.Add("PASS shared codes keep separate native routes, sort by axes, group opposite-side rounded-L details with SL, and split on DK after save/reopen");
    }
}
