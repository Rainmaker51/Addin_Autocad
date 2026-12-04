using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace StructuralDetails.Native
{
 internal static class BeamDetailPlacement
 {
  internal static void Insert(Database db,IList<Job> jobs,string directory,Point3d point,double gap,bool update)
  {
   var created=new List<ObjectId>();var references=new List<ObjectId>();var previous=HostApplicationServices.WorkingDatabase;
   try
   {
    HostApplicationServices.WorkingDatabase=db;double x=point.X,y=point.Y;bool mode=jobs.First().Beam.Longitudinal;
    foreach(var job in jobs)using(var source=new Database(false,true))
    {source.ReadDwgFile(Path.Combine(directory,job.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);using(var read=source.TransactionManager.StartOpenCloseTransaction())ResourceNames.Verify(source,read,db);}
    var prepared=new List<Tuple<Job,ObjectId>>();
    foreach(var job in jobs)using(var source=new Database(false,true))
    {
     source.ReadDwgFile(Path.Combine(directory,job.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);
     ObjectId[] ids;using(var read=source.TransactionManager.StartOpenCloseTransaction())
     {ResourceNames.Verify(source,read,db);ids=((BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead)).Cast<ObjectId>().ToArray();}
     ObjectId owner;using(var create=db.TransactionManager.StartTransaction())
     {
      var table=(BlockTable)create.GetObject(db.BlockTableId,OpenMode.ForWrite);var def=new BlockTableRecord{Name="BS_DETAIL_"+Guid.NewGuid().ToString("N")};table.Add(def);create.AddNewlyCreatedDBObject(def,true);owner=def.ObjectId;created.Add(owner);create.Commit();
     }
     // Close target records before cloning into them. Shared original names must
     // be reusable; no target table or definition may remain open for write.
     using(var mapping=new IdMapping())
     {
      try{source.WblockCloneObjects(new ObjectIdCollection(ids),owner,mapping,DuplicateRecordCloning.Ignore,false);}
      finally{foreach(IdPair pair in mapping)if(pair.IsCloned)created.Add(pair.Value);}
     }
     prepared.Add(Tuple.Create(job,owner));
    }
    using(var place=db.TransactionManager.StartTransaction())
    {
     var evaluate=new List<ObjectId>();
     var model=(BlockTableRecord)place.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
     foreach(var item in prepared)
     {
      var job=item.Item1;var def=(BlockTableRecord)place.GetObject(item.Item2,OpenMode.ForRead);
        var bounds=new Extents3d();bool have=false;foreach(ObjectId id in def){if(place.GetObject(id,OpenMode.ForRead) is Entity e && e.Visible)try{bounds.AddExtents(e.GeometricExtents);have=true;}catch{}}
        if(!have)throw new InvalidOperationException("Chi tiết không có hình hiển thị.");
        var normalize=Matrix3d.Displacement(new Vector3d(-bounds.MinPoint.X,-bounds.MaxPoint.Y,0));
        foreach(ObjectId id in def)if(place.GetObject(id,OpenMode.ForWrite) is Entity entity)entity.TransformBy(normalize);
        BlockReference existing=null;
        if(update)foreach(ObjectId id in model)
        {
         if(!(place.GetObject(id,OpenMode.ForRead) is BlockReference b)||b.ExtensionDictionary.IsNull)continue;
         var d=(DBDictionary)place.GetObject(b.ExtensionDictionary,OpenMode.ForRead);if(!d.Contains("BEAM_SLAB_DETAIL"))continue;
         using(var buffer=((Xrecord)place.GetObject(d.GetAt("BEAM_SLAB_DETAIL"),OpenMode.ForRead)).Data)
         {
          var old=StructuralDetails.Protocol.Json.Read<BeamDetailInput>(string.Concat(buffer.AsArray().Select(v=>(string)v.Value)));
          if(old.PlanId==job.Beam.PlanId&&old.ComponentId==job.Beam.ComponentId){existing=b;break;}
         }
        }
        if(job.Beam.Longitudinal!=mode){y-=6000+gap;x=point.X;mode=job.Beam.Longitudinal;}
        BlockReference reference;
        if(existing!=null){existing.UpgradeOpen();existing.BlockTableRecord=def.ObjectId;reference=existing;}
        else {reference=new BlockReference(new Point3d(x,y,point.Z),def.ObjectId);model.AppendEntity(reference);place.AddNewlyCreatedDBObject(reference,true);references.Add(reference.ObjectId);}
        if(reference.ExtensionDictionary.IsNull)reference.CreateExtensionDictionary();
        var dictionary=(DBDictionary)place.GetObject(reference.ExtensionDictionary,OpenMode.ForWrite);Xrecord record;
        if(dictionary.Contains("BEAM_SLAB_DETAIL"))record=(Xrecord)place.GetObject(dictionary.GetAt("BEAM_SLAB_DETAIL"),OpenMode.ForWrite);else {record=new Xrecord();dictionary.SetAt("BEAM_SLAB_DETAIL",record);place.AddNewlyCreatedDBObject(record,true);}
        using(var buffer=new ResultBuffer()){var json=StructuralDetails.Protocol.Json.Write(job.Beam);for(int i=0;i<json.Length;i+=120)buffer.Add(new TypedValue(1,json.Substring(i,Math.Min(120,json.Length-i))));record.Data=buffer;}
        evaluate.Add(def.ObjectId);
        x+=bounds.MaxPoint.X-bounds.MinPoint.X+gap;
     }
     // Evaluation opens nested shared definitions for write. Complete all clones
     // before opening those records, otherwise the next Ignore clone can fail
     // with eWasOpenForWrite when it reuses the original block/style names.
     foreach(var id in evaluate)CadEngine.Evaluate(db,place,((BlockTableRecord)place.GetObject(id,OpenMode.ForRead)).Cast<ObjectId>());
     place.Commit();
    }
   }
   catch
   {
    using(var tx=db.TransactionManager.StartTransaction()){foreach(var id in references.Concat(created).Distinct().Where(id=>id.IsValid&&!id.IsErased))try{tx.GetObject(id,OpenMode.ForWrite).Erase();}catch{}tx.Commit();}throw;
   }
   finally{HostApplicationServices.WorkingDatabase=previous;}
  }
 }
}
