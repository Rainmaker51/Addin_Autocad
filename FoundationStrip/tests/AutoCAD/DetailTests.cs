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
            bool conflictBlocked=false;try{using(var ignored=DetailCad.Prepare(db,directory,jobs)){} }catch(InvalidOperationException ex){conflictBlocked=ex.Message.Contains("DH_TAGTHEP");}if(!conflictBlocked)throw new InvalidOperationException("Different block definition must be rejected without renaming or overwriting");
            using(var tx=db.TransactionManager.StartTransaction()){var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead);var original=(BlockTableRecord)tx.GetObject(blocks["DH_TAGTHEP"],OpenMode.ForWrite);if(original.Cast<ObjectId>().Any())throw new InvalidOperationException("Pre-existing conflicting block overwritten");original.Erase();tx.Commit();}
            passes.Add("PASS original resource names: conflicting block rejected; existing definition and drawing unchanged");
            using(var batch=DetailCad.Prepare(db,directory,jobs))using(var tx=db.TransactionManager.StartTransaction())batch.Place(tx,new Point3d(10000,20000,0),2,500);
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                var names=((BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead)).Cast<ObjectId>().Where(id=>!id.IsErased).Select(id=>((BlockTableRecord)tx.GetObject(id,OpenMode.ForRead)).Name).ToList();var count=((BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead)).Cast<ObjectId>().Count(id=>!id.IsErased);
                if(names.Any(n=>n.StartsWith("FSM_DETAIL_"))||count!=1)throw new InvalidOperationException("Detail insertion rollback left detail blocks/entities: "+count+"; "+string.Join(",",names.Where(n=>n.StartsWith("FSM_DETAIL_"))));
            }passes.Add("PASS direct CAD detail insertion transaction rollback removes entire visible batch and detail definitions");
            var inserted=DetailCad.Insert(db,directory,jobs,new Point3d(10000,20000,0),2,500);if(inserted.Count!=jobs.Count)throw new InvalidOperationException("Missing details");
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var refs=PlanEntities.Read(model,tx).OfType<BlockReference>().ToList();if(refs.Count!=jobs.Count||tx.GetObject(foreign,OpenMode.ForRead).IsErased)throw new InvalidOperationException("Insertion changed existing CAD.");
                var boxes=refs.Select(r=>r.GeometricExtents).ToList();
                double rowTop=20000;foreach(string group in new[]{"strip","beam","stair","pad","brick"}){var members=Enumerable.Range(0,jobs.Count).Where(i=>jobs[i].Group==group).OrderBy(i=>jobs[i].Code,StringComparer.OrdinalIgnoreCase).ToList();if(members.Count==0)continue;double x=10000,bottom=rowTop;foreach(int i in members){if(Math.Abs(boxes[i].MinPoint.X-x)>.1||Math.Abs(boxes[i].MaxPoint.Y-rowTop)>.1)throw new InvalidOperationException("Detail category row, code order, extents gap or point placement failed.");x=boxes[i].MaxPoint.X+500;bottom=Math.Min(bottom,boxes[i].MinPoint.Y);}rowTop=bottom-500;}
            }
            db.SaveAs(Path.Combine(root,"details-in-current-drawing.dwg"),DwgVersion.Current);
        }
        using(var db=new Database(false,true)){
            db.ReadDwgFile(Path.Combine(root,"details-in-current-drawing.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);HostApplicationServices.WorkingDatabase=db;
            using(var tx=db.TransactionManager.StartTransaction()){
                var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);int details=0;
                foreach(var reference in PlanEntities.Read(model,tx).OfType<BlockReference>()){
                    var definition=(BlockTableRecord)tx.GetObject(reference.BlockTableRecord,OpenMode.ForRead);var ids=definition.Cast<ObjectId>().ToList();DetailCad.Evaluate(db,tx,ids);
                    var entities=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Entity>().ToList();
                    var tags=entities.OfType<BlockReference>().Where(b=>b.IsDynamicBlock&&((BlockTableRecord)tx.GetObject(b.DynamicBlockTableRecord,OpenMode.ForRead)).Name.Contains("DH_TAGTHEP")).ToList();
                    bool brick=jobs[details].Template.StartsWith("brick");bool isBeam=jobs[details].Template.StartsWith("beam")||jobs[details].Template=="stair"||brick;
                    if(tags.Count!=(jobs[details].Template=="brick2"?2:isBeam?3:5)||(!brick&&entities.OfType<Hatch>().Count()!=(isBeam?2:3)))throw new InvalidOperationException("Imported detail lost original dynamic tags/hatches after reopen.");
                    var attributes=entities.OfType<BlockReference>().SelectMany(b=>b.AttributeCollection.Cast<ObjectId>()).Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToList();var job=jobs[details];
                    if(((BlockReference)tx.GetObject(attributes.Single(a=>a.Tag=="TCK").OwnerId,OpenMode.ForRead)).AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Single(a=>a.Tag=="SL").TextString!=job.Quantity.ToString())throw new InvalidOperationException("Grouped detail lost quantity");
                    if(attributes.Single(a=>a.Tag=="TCK").TextString!=job.Code||Math.Abs(double.Parse(attributes.Single(a=>a.Tag=="CD").TextString,System.Globalization.CultureInfo.InvariantCulture)-job.Length)>.001)throw new InvalidOperationException("Imported detail title changed after reopen.");
                    if(!brick&&(!isBeam||Math.Abs(job.TopLevel)<.0001)&&!attributes.Where(a=>a.Tag=="COS_CD").Any(a=>a.TextString=="%%p0.00"))throw new InvalidOperationException("Lost plus/minus datum after import.");
                    if(isBeam&&!brick&&Math.Abs(job.TopLevel)>.0001&&Math.Abs(double.Parse(attributes.Single(a=>a.Tag=="COS_CD").TextString,System.Globalization.CultureInfo.InvariantCulture)*1000-job.TopLevel)>.001)throw new InvalidOperationException("Beam level changed after import.");
                    var titleBlock=(BlockReference)tx.GetObject(attributes.Single(a=>a.Tag=="TCK").OwnerId,OpenMode.ForRead);var titleDiameter=titleBlock.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Single(a=>a.Tag=="DK");if(titleDiameter.TextString!=job.MainDiameter.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture))throw new InvalidOperationException("Title main-steel ATT mismatch");
                    if(!brick&&job.Steel!=null){var bars=entities.OfType<BlockReference>().Where(b=>((BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead)).Name.Contains("QA_KH_THEP")).ToList();if(bars.Count!=job.Steel.TopCount+job.Steel.BottomCount)throw new InvalidOperationException("Saved steel profile did not change actual bar marker count");}
                    if(!isBeam){var tag4=tags.Single(b=>b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Any(a=>a.Tag=="SH"&&a.TextString=="4"));var props=tag4.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().ToArray();int angle=Array.FindIndex(props,p=>p.PropertyName=="Angle1");var tip=((Point3d)props[angle+1].Value).TransformBy(tag4.BlockTransform);var dots=entities.OfType<Polyline>().Where(p=>p.Closed&&p.NumberOfVertices>0&&Enumerable.Range(0,p.NumberOfVertices).Any(i=>Math.Abs(p.GetBulgeAt(i))>.001)&&p.GeometricExtents.MaxPoint.DistanceTo(p.GeometricExtents.MinPoint)<200).ToList();if(dots.Count==0||dots.Min(p=>(p.GeometricExtents.MinPoint+(p.GeometricExtents.MaxPoint-p.GeometricExtents.MinPoint)*.5).DistanceTo(tip))>.02)throw new InvalidOperationException("Steel tag 4 arrow is not on a real bar dot after import/reopen");}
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
