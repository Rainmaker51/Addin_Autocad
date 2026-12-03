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
    using(var place=db.TransactionManager.StartTransaction())
    {
     var model=(BlockTableRecord)place.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
     foreach(var job in jobs)
     {
      using(var source=new Database(false,true))
      {
       source.ReadDwgFile(Path.Combine(directory,job.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);
       using(var read=source.TransactionManager.StartOpenCloseTransaction())
       {
        var sm=(BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead);var ids=sm.Cast<ObjectId>().ToArray();ResourceNames.Verify(source,read,db);
        var table=(BlockTable)place.GetObject(db.BlockTableId,OpenMode.ForWrite);var def=new BlockTableRecord{Name="BS_DETAIL_"+Guid.NewGuid().ToString("N")};table.Add(def);place.AddNewlyCreatedDBObject(def,true);created.Add(def.ObjectId);
        using(var mapping=new IdMapping())
        {
         source.WblockCloneObjects(new ObjectIdCollection(ids),def.ObjectId,mapping,DuplicateRecordCloning.Ignore,false);
         foreach(IdPair pair in mapping)if(pair.IsCloned)created.Add(pair.Value);
        }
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
        CadEngine.Evaluate(db,place,def.Cast<ObjectId>());
        x+=bounds.MaxPoint.X-bounds.MinPoint.X+gap;
       }
      }
     }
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
