using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using FoundationStrip;

internal static class DetailTests
{
    internal static void Run(string root,List<string> passes)
    {
        var evidence=Path.Combine(root,"details");if(!Directory.Exists(evidence)){passes.Add("SKIP direct CAD details: run tools/Test-Details.ps1 with the approved template to create the owned fixture.");return;}
        var directory=Directory.GetDirectories(evidence).Single(d=>File.Exists(Path.Combine(d,"complete.txt")));
        var project=Codec.Read<Project>(File.ReadAllText(Path.Combine(root,"detail-source-project.json")));
        var jobs=DetailData.Create(project,project.DetailSettings,project.Footings.Select(f=>f.Id));var previous=HostApplicationServices.WorkingDatabase;
        try{using(var db=new Database(true,true)){
            HostApplicationServices.WorkingDatabase=db;db.DisableUndoRecording(false);db.Insunits=UnitsValue.Millimeters;ObjectId foreign;
            using(var tx=db.TransactionManager.StartTransaction()){
                var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var line=new Line(Point3d.Origin,new Point3d(1000,0,0));model.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);foreign=line.ObjectId;
                var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);var conflict=new BlockTableRecord{Name="DH_TAGTHEP"};blocks.Add(conflict);tx.AddNewlyCreatedDBObject(conflict,true);tx.Commit();
            }
            int blocksBefore;using(var tx=db.TransactionManager.StartOpenCloseTransaction())blocksBefore=((BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead)).Cast<ObjectId>().Count();
            using(var batch=DetailCad.Prepare(db,directory,jobs))using(var tx=db.TransactionManager.StartTransaction())batch.Place(tx,new Point3d(10000,20000,0),2,500);
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                var names=((BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead)).Cast<ObjectId>().Where(id=>!id.IsErased).Select(id=>((BlockTableRecord)tx.GetObject(id,OpenMode.ForRead)).Name).ToList();var count=((BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead)).Cast<ObjectId>().Count(id=>!id.IsErased);
                if(names.Any(n=>n.StartsWith("FSM_DETAIL_"))||count!=1)throw new InvalidOperationException("Detail insertion rollback left detail blocks/entities: "+count+"; "+string.Join(",",names.Where(n=>n.StartsWith("FSM_DETAIL_"))));
            }passes.Add("PASS direct CAD detail insertion transaction rollback removes entire visible batch and detail definitions");
            var inserted=DetailCad.Insert(db,directory,jobs,new Point3d(10000,20000,0),2,500);if(inserted.Count!=jobs.Count)throw new InvalidOperationException("Missing details");
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var refs=model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().ToList();if(refs.Count!=jobs.Count||tx.GetObject(foreign,OpenMode.ForRead).IsErased)throw new InvalidOperationException("Insertion changed existing CAD.");
                var boxes=refs.Select(r=>r.GeometricExtents).ToList();
                if(Math.Abs(boxes[0].MinPoint.X-10000)>.1||Math.Abs(boxes[0].MaxPoint.Y-20000)>.1||boxes[1].MinPoint.X<boxes[0].MaxPoint.X+499||boxes[2].MaxPoint.Y>boxes[0].MinPoint.Y-499)throw new InvalidOperationException("Detail grid overlaps or point placement failed.");
            }
            db.SaveAs(Path.Combine(root,"details-in-current-drawing.dwg"),DwgVersion.Current);
        }
        using(var db=new Database(false,true)){
            db.ReadDwgFile(Path.Combine(root,"details-in-current-drawing.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);HostApplicationServices.WorkingDatabase=db;
            using(var tx=db.TransactionManager.StartTransaction()){
                var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);int details=0;
                foreach(var reference in model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>()){
                    var definition=(BlockTableRecord)tx.GetObject(reference.BlockTableRecord,OpenMode.ForRead);var ids=definition.Cast<ObjectId>().ToList();DetailCad.Evaluate(db,tx,ids);
                    var entities=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Entity>().ToList();
                    var tags=entities.OfType<BlockReference>().Where(b=>b.IsDynamicBlock&&((BlockTableRecord)tx.GetObject(b.DynamicBlockTableRecord,OpenMode.ForRead)).Name.Contains("DH_TAGTHEP")).ToList();
                    bool isBeam=jobs[details].Template.StartsWith("beam")||jobs[details].Template=="stair";
                    if(tags.Count!=(isBeam?3:5)||entities.OfType<Hatch>().Count()!=(isBeam?2:3))throw new InvalidOperationException("Imported detail lost original dynamic tags/hatches after reopen.");
                    var attributes=entities.OfType<BlockReference>().SelectMany(b=>b.AttributeCollection.Cast<ObjectId>()).Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToList();var job=jobs[details];
                    if(attributes.Single(a=>a.Tag=="TCK").TextString!=job.Code||Math.Abs(double.Parse(attributes.Single(a=>a.Tag=="CD").TextString,System.Globalization.CultureInfo.InvariantCulture)-job.Length)>.001)throw new InvalidOperationException("Imported detail title changed after reopen.");
                    if((!isBeam||Math.Abs(job.TopLevel)<.0001)&&!attributes.Where(a=>a.Tag=="COS_CD").Any(a=>a.TextString=="%%p0.00"))throw new InvalidOperationException("Lost plus/minus datum after import.");
                    if(isBeam&&Math.Abs(job.TopLevel)>.0001&&Math.Abs(double.Parse(attributes.Single(a=>a.Tag=="COS_CD").TextString,System.Globalization.CultureInfo.InvariantCulture)*1000-job.TopLevel)>.001)throw new InvalidOperationException("Beam level changed after import.");
                    if(job.Template=="stair")foreach(double required in new[]{330.0,140,530,100})if(!entities.OfType<RotatedDimension>().Any(d=>Math.Abs(d.Measurement-required)<.001))throw new InvalidOperationException("Approved stair base/lean dimensions changed after import.");
                    if(reference.ExtensionDictionary.IsNull||!((DBDictionary)tx.GetObject(reference.ExtensionDictionary,OpenMode.ForRead)).Contains("FOUNDATION_STRIP_DETAIL"))throw new InvalidOperationException("Detail input metadata missing.");
                    details++;
                }
                if(details!=jobs.Count)throw new InvalidOperationException("Missing detail block after reopen");tx.Commit();
            }
            db.SaveAs(Path.Combine(root,"details-in-current-drawing-reopened.dwg"),DwgVersion.Current);
        }}finally{HostApplicationServices.WorkingDatabase=previous;}
        passes.Add("PASS "+jobs.Count+" footing/B30/B22/stair details inserted into one current CAD database, selected top-left point and non-overlapping 2-column grid, existing CAD preserved");
        passes.Add("PASS direct CAD save/reopen: original dynamic steel tags/ATT values, all FIELD evaluations, per-template hatch counts and input metadata retained with symbol-name conflicts; stair top zero and original 330x140 masonry/530x100 lean checked");
    }
}
