using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace FoundationStrip
{
    internal static class DetailCad
    {
        internal sealed class Prepared
        {
            internal ObjectId Definition;
            internal Extents3d Bounds;
            internal DetailJob Job;
        }
        internal sealed class Batch : IDisposable
        {
            internal readonly Database Target;
            internal readonly List<Prepared> Items=new List<Prepared>();
            internal readonly HashSet<ObjectId> Cloned=new HashSet<ObjectId>();
            internal readonly List<ObjectId> References=new List<ObjectId>();
            internal readonly string Id=Guid.NewGuid().ToString("N");
            internal bool Keep;
            internal Batch(Database target){Target=target;}
            internal List<ObjectId> Place(Transaction tx,Point3d topLeft,int columns,double gap)
            {
                var positions=DetailLayout.Arrange(Items.Select(p=>new DetailBox{Group=p.Job.Group??(p.Job.Pad!=null?"pad":p.Job.Brick!=null?"brick":p.Job.Template=="stair"?"stair":p.Job.Code.StartsWith("DM-CT",StringComparison.Ordinal)?"stair":p.Job.Code.StartsWith("DM-",StringComparison.Ordinal)?"beam":"strip"),Code=p.Job.Code,Width=p.Bounds.MaxPoint.X-p.Bounds.MinPoint.X,Height=p.Bounds.MaxPoint.Y-p.Bounds.MinPoint.Y}).ToList(),gap);
                var destination=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(Target),OpenMode.ForWrite);var result=new List<ObjectId>();
                for(int i=0;i<Items.Count;i++){
                    var p=Items[i];var anchor=topLeft+new Vector3d(positions[i].X,positions[i].Y,0);
                    var position=new Point3d(anchor.X-p.Bounds.MinPoint.X,anchor.Y-p.Bounds.MaxPoint.Y,topLeft.Z);
                    var reference=new BlockReference(position,p.Definition);reference.SetDatabaseDefaults(Target);reference.LayerId=Target.LayerZero;
                    destination.AppendEntity(reference);References.Add(reference.ObjectId);tx.AddNewlyCreatedDBObject(reference,true);
                    reference.CreateExtensionDictionary();var dictionary=(DBDictionary)tx.GetObject(reference.ExtensionDictionary,OpenMode.ForWrite);var record=new Xrecord();dictionary.SetAt("FOUNDATION_STRIP_DETAIL",record);tx.AddNewlyCreatedDBObject(record,true);
                    var json=Codec.Write(new{Batch=Id,CreatedUtc=DateTime.UtcNow.ToString("o"),Input=p.Job});
                    using(var buffer=new ResultBuffer()){for(int n=0;n<json.Length;n+=120)buffer.Add(new TypedValue(1,json.Substring(n,Math.Min(120,json.Length-n))));record.Data=buffer;}
                    result.Add(reference.ObjectId);
                }return result;
            }
            public void Dispose()
            {
                if(Keep)return;
                using(var tx=Target.TransactionManager.StartTransaction()){
                    foreach(var id in References.Concat(Items.Select(p=>p.Definition)).Concat(Cloned).Distinct()){
                        if(id.IsNull||!id.IsValid||id.IsErased)continue;
                        try{var obj=tx.GetObject(id,OpenMode.ForWrite);obj.Erase();}catch(Autodesk.AutoCAD.Runtime.Exception){}
                    }tx.Commit();
                }
            }
        }
        internal static List<ObjectId> Insert(Database target,string directory,IList<DetailJob> jobs,Point3d topLeft,int columns,double gap)
        {
            using(var batch=Prepare(target,directory,jobs)){
                List<ObjectId> result;
                using(var tx=target.TransactionManager.StartTransaction()){result=batch.Place(tx,topLeft,columns,gap);tx.Commit();}
                batch.Keep=true;return result;
            }
        }
        internal static Batch Prepare(Database target,string directory,IList<DetailJob> jobs)
        {
            if(jobs==null||jobs.Count==0)throw new InvalidOperationException("Chưa chọn móng.");
            if(target.TransactionManager.NumberOfActiveTransactions!=0)throw new InvalidOperationException("Kết thúc giao dịch CAD trước khi chuẩn bị chi tiết.");
            var previous=HostApplicationServices.WorkingDatabase;
            var batch=new Batch(target);
            try{
                HostApplicationServices.WorkingDatabase=target;
                foreach(var job in jobs){
                    using(var source=new Database(false,true)){
                        source.ReadDwgFile(Path.Combine(directory,job.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);
                        using(var warm=source.TransactionManager.StartTransaction()){
                            var model=(BlockTableRecord)warm.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead);Evaluate(source,warm,model.Cast<ObjectId>());warm.Commit();
                        }
                        using(var read=source.TransactionManager.StartOpenCloseTransaction()){
                            var model=(BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead);
                            var ids=model.Cast<ObjectId>().ToArray();if(ids.Length==0)throw new InvalidOperationException(job.Code+": chi tiết trống.");
                            StructuralDetails.Native.ResourceNames.Verify(source,read,target);
                            var bounds=new Extents3d();bool hasBounds=false;
                            foreach(var id in ids){var entity=(Entity)read.GetObject(id,OpenMode.ForRead);try{bounds.AddExtents(entity.GeometricExtents);hasBounds=true;}catch(Autodesk.AutoCAD.Runtime.Exception){}}
                            if(!hasBounds)throw new InvalidOperationException(job.Code+": không xác định được khung chi tiết.");
                            ObjectId definitionId;
                            using(var setup=target.TransactionManager.StartTransaction()){
                                var definitions=(BlockTable)setup.GetObject(target.BlockTableId,OpenMode.ForWrite);
                                var definition=new BlockTableRecord{Name="FSM_DETAIL_"+batch.Id+"_"+batch.Items.Count.ToString("000",CultureInfo.InvariantCulture)};
                                definitions.Add(definition);setup.AddNewlyCreatedDBObject(definition,true);definitionId=definition.ObjectId;setup.Commit();
                            }
                            batch.Items.Add(new Prepared{Definition=definitionId,Bounds=bounds,Job=job});
                            using(var mapping=new IdMapping()){
                                // Clone the whole graph together. AutoCAD remaps the FIELD object references;
                                // Keep original names. Conflicting definitions are rejected before cloning.
                                // Prepare definitions before the transaction that places all references.
                                try{source.WblockCloneObjects(new ObjectIdCollection(ids),definitionId,mapping,DuplicateRecordCloning.Ignore,false);}
                                finally{foreach(IdPair pair in mapping)if(pair.IsCloned)batch.Cloned.Add(pair.Value);}
                                var mapped=ids.Select(id=>mapping[id].Value).ToList();
                                using(var tx=target.TransactionManager.StartTransaction()){
                                Evaluate(target,tx,mapped);
                                foreach(var id in ids){
                                    var original=read.GetObject(id,OpenMode.ForRead) as BlockReference;
                                    if(original==null)continue;
                                    var clone=(BlockReference)tx.GetObject(mapping[id].Value,OpenMode.ForRead);
                                    var a=original.AttributeCollection.Cast<ObjectId>().Select(x=>(AttributeReference)read.GetObject(x,OpenMode.ForRead)).ToList();
                                    var b=clone.AttributeCollection.Cast<ObjectId>().Select(x=>(AttributeReference)tx.GetObject(x,OpenMode.ForRead)).ToList();
                                    if(!a.Select(x=>x.Tag).SequenceEqual(b.Select(x=>x.Tag)))throw new InvalidOperationException(job.Code+": tag ATT bị thay đổi khi chèn.");
                                    if(original.IsDynamicBlock&&!clone.IsDynamicBlock)throw new InvalidOperationException(job.Code+": mất block động khi chèn.");
                                    for(int i=0;i<a.Count;i++)if(a[i].TextString!=b[i].TextString)throw new InvalidOperationException(job.Code+": giá trị ATT/FIELD thay đổi khi chèn ("+a[i].Tag+").");
                                }tx.Commit();}
                            }
                        }
                    }
                }
                return batch;
            }catch{batch.Dispose();throw;}finally{HostApplicationServices.WorkingDatabase=previous;}
        }
        internal static void Evaluate(Database database,Transaction tx,IEnumerable<ObjectId> entities)
        {
            var objects=new List<DBObject>();
            foreach(var id in entities){var entity=tx.GetObject(id,OpenMode.ForRead);objects.Add(entity);var block=entity as BlockReference;if(block!=null)foreach(ObjectId attribute in block.AttributeCollection)objects.Add(tx.GetObject(attribute,OpenMode.ForRead));}
            for(int pass=0;pass<3;pass++)foreach(var obj in objects.Where(o=>o.HasFields)){
                var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForWrite);field.SetFieldCode(field.GetFieldCode(FieldCodeFlags.AddMarkers));field.Evaluate((int)FieldEvaluationContext.Demand,database);
                if(pass==2&&field.EvaluationStatus.Status!=FieldEvaluationStatus.Success)throw new InvalidOperationException("FIELD chưa cập nhật khi đặt chi tiết: #"+obj.Handle);
            }
            foreach(var obj in objects.Where(o=>o.HasFields)){
                var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForRead);if(field.Value==null)continue;
                string value=Convert.ToString(field.Value,CultureInfo.InvariantCulture);if(obj is AttributeReference zero&&zero.Tag=="COS_CD"&&value.StartsWith("%%p0."))value="%%p0.00";if(!obj.IsWriteEnabled)obj.UpgradeOpen();
                if(obj is DBText text){text.TextString=value;text.AdjustAlignment(database);}else if(obj is MText mt)mt.Contents=value;
                if(!obj.HasFields)throw new InvalidOperationException("Mất FIELD khi cập nhật chữ: #"+obj.Handle);
                ((Entity)obj).RecordGraphicsModified(true);
            }
        }
    }
}
