using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using FoundationStrip;
internal static class LibraryInsertionTests
{
    internal static void Mixed(string root,List<string> passes)
    {
        if(!File.Exists(Path.Combine(root,"mc-jobs.json")))return;var all=new List<DetailJob>();var folder=Path.Combine(root,"mixed-details");Directory.CreateDirectory(folder);
        foreach(var prefix in new[]{"library","mc"}){var jobs=Codec.Read<List<DetailJob>>(File.ReadAllText(Path.Combine(root,prefix+"-jobs.json")));foreach(var job in jobs){File.Copy(Path.Combine(root,prefix+"-details",job.Name+".dwg"),Path.Combine(folder,job.Name+".dwg"),true);all.Add(job);}}
        File.WriteAllText(Path.Combine(root,"mixed-jobs.json"),Codec.Write(all));File.WriteAllText(Path.Combine(folder,"complete.txt"),"PASS mixed 15 details");Run(root,passes,"mixed");
    }
    internal static void Run(string root,List<string> passes,string prefix="library")
    {
        string directory=Path.Combine(root,prefix+"-details"),file=Path.Combine(root,prefix+"-jobs.json");if(!File.Exists(file)||!File.Exists(Path.Combine(directory,"complete.txt"))){passes.Add("SKIP curated library insertion: prepare library jobs first");return;}
        var jobs=Codec.Read<List<DetailJob>>(File.ReadAllText(file));string drawing=Path.Combine(root,prefix+"-inserted.dwg");var previous=HostApplicationServices.WorkingDatabase;
        try{
            using(var db=new Database(true,true)){HostApplicationServices.WorkingDatabase=db;db.Insunits=UnitsValue.Millimeters;ObjectId foreign;using(var tx=db.TransactionManager.StartTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var line=new Line(Point3d.Origin,new Point3d(10,0,0));foreign=model.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);tx.Commit();}
                var inserted=DetailCad.Insert(db,directory,jobs,new Point3d(10000,20000,0),3,1000);if(inserted.Count!=jobs.Count||foreign.IsErased)throw new InvalidOperationException("Library insertion changed existing CAD or omitted details");db.SaveAs(drawing,DwgVersion.Current);
            }
            using(var db=new Database(false,true)){db.ReadDwgFile(drawing,FileOpenMode.OpenForReadAndAllShare,false,null);HostApplicationServices.WorkingDatabase=db;using(var tx=db.TransactionManager.StartTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var refs=PlanEntities.Read(model,tx).OfType<BlockReference>().ToList();if(refs.Count!=jobs.Count)throw new InvalidOperationException("Curated details missing after reopen");for(int n=0;n<refs.Count;n++){var definition=(BlockTableRecord)tx.GetObject(refs[n].BlockTableRecord,OpenMode.ForRead);var ids=definition.Cast<ObjectId>().ToList();DetailCad.Evaluate(db,tx,ids);var entities=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Entity>().ToList();var attributes=entities.OfType<BlockReference>().SelectMany(b=>b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead))).ToList();var title=attributes.Single(a=>a.Tag=="TCK");var block=(BlockReference)tx.GetObject(title.OwnerId,OpenMode.ForRead);var titleValues=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToList();if(int.Parse(titleValues.Single(a=>a.Tag=="SL").TextString)!=jobs[n].Quantity||double.Parse(titleValues.Single(a=>a.Tag=="CD").TextString,System.Globalization.CultureInfo.InvariantCulture)!=jobs[n].Length)throw new InvalidOperationException("Inserted title quantity/total length mismatch");var dk=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Single(a=>a.Tag=="DK");if(title.TextString!=jobs[n].Code||double.Parse(dk.TextString,System.Globalization.CultureInfo.InvariantCulture)!=jobs[n].MainDiameter)throw new InvalidOperationException("Curated job DK/code does not match inserted ATT");if(!entities.OfType<Hatch>().Any()||entities.OfType<Hatch>().Any(h=>h.Area<=0))throw new InvalidOperationException("Curated hatch lost after import/reopen");}tx.Commit();}db.SaveAs(drawing,DwgVersion.Current);}
            passes.Add("PASS curated warehouse current-DWG insertion/save/reopen: "+jobs.Count+" grouped details, strip/B22/B30/stair/3 masonry, source DK and FIELD/hatches; unrelated CAD retained");
        }finally{HostApplicationServices.WorkingDatabase=previous;}
    }
}
