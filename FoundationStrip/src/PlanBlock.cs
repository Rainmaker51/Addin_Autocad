using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
namespace FoundationStrip
{
    internal static partial class Cad
    {
        internal static bool GeometryRole(string role)=>new[]{"lean","base","beam","slope","centerline","column"}.Contains(role);
        internal static bool Editable(OutputRef o)=>o.Role=="lean"||o.Role=="slope"||o.Role=="annotation"||o.Role=="dimension";
        sealed class PlanOutput
        {
            readonly Database db;readonly Transaction tx;readonly Project draft;readonly List<OutputRef> prior;readonly bool restore;
            readonly BlockTableRecord model,geometry;readonly HashSet<string> kept=new HashSet<string>();
            readonly List<Action> formatting=new List<Action>();
            readonly Vector3d annotationShift;
            readonly bool scaleChanged;
            readonly List<Extents3d> changed=new List<Extents3d>();
            internal PlanOutput(Database database,Transaction transaction,Project current,Project saved,bool reset)
            {
                db=database;tx=transaction;draft=current;prior=saved.Outputs.ToList();restore=reset;
                annotationShift=new Vector3d(draft.Origin.X-saved.Origin.X,draft.Origin.Y-saved.Origin.Y,0);
                scaleChanged=Math.Abs(draft.Scale-saved.Scale)>.000001;
                foreach(var id in saved.Footings.Select(f=>f.Id).Concat(draft.Footings.Select(f=>f.Id)).Distinct()){
                    var before=saved.Footings.FirstOrDefault(f=>f.Id==id);var after=draft.Footings.FirstOrDefault(f=>f.Id==id);
                    if(before!=null&&after!=null&&Stamp(saved,before)==Stamp(draft,after))continue;
                    foreach(var f in new[]{before,after}.Where(f=>f!=null)){var points=f.Outline("lean");changed.Add(new Extents3d(new Point3d(points.Min(p=>p.X)-1,points.Min(p=>p.Y)-1,0),new Point3d(points.Max(p=>p.X)+1,points.Max(p=>p.Y)+1,0)));}
                }
                model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
                var reference=Resolve(db,tx,saved.GeometryReference) as BlockReference;
                if(reference!=null){geometry=(BlockTableRecord)tx.GetObject(reference.BlockTableRecord,OpenMode.ForWrite);reference.UpgradeOpen();reference.Position=new Point3d(draft.Origin.X,draft.Origin.Y,0);reference.Rotation=0;reference.ScaleFactors=new Scale3d(1);}
                else{
                    var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);geometry=blocks.Cast<ObjectId>().Select(id=>(BlockTableRecord)tx.GetObject(id,OpenMode.ForRead)).FirstOrDefault(b=>b.Handle.ToString()==saved.GeometryDefinition);geometry?.UpgradeOpen();
                    if(geometry==null){geometry=new BlockTableRecord{Name="FSM_PLAN_"+Guid.NewGuid().ToString("N")};blocks.Add(geometry);tx.AddNewlyCreatedDBObject(geometry,true);}
                    reference=new BlockReference(new Point3d(draft.Origin.X,draft.Origin.Y,0),geometry.ObjectId);reference.SetDatabaseDefaults(db);reference.LayerId=db.LayerZero;model.AppendEntity(reference);tx.AddNewlyCreatedDBObject(reference,true);
                }
                if(restore){reference.Visible=true;reference.LayerId=db.LayerZero;}
                draft.GeometryReference=reference.Handle.ToString();draft.GeometryDefinition=geometry.Handle.ToString();
            }
            internal void Put(Entity entity,string role,string footing)
            {
                entity.SetDatabaseDefaults(db);entity.LayerId=assets[role];
                if(GeometryRole(role))entity.TransformBy(Matrix3d.Displacement(new Vector3d(-draft.Origin.X,-draft.Origin.Y,0)));
                string key=role+"|"+footing;
                if(entity is Line generated){var ends=new[]{P(generated.StartPoint),P(generated.EndPoint)}.OrderBy(p=>p,StringComparer.Ordinal);key=role+"|"+entity.Layer+"|"+entity.Linetype+"|"+string.Join("|",ends);}
                var old=prior.FirstOrDefault(o=>o.Role==role&&!kept.Contains(o.Handle)&&(GeometryRole(role)?o.GeneratedKey==key:o.FootingId==footing));
                var existing=old==null?null:Resolve(db,tx,old.Handle);
                if(!restore&&old!=null&&(role=="lean"||role=="slope")&&!TouchesChanged(entity)&&(existing==null||existing.OwnerId==geometry.ObjectId)){
                    kept.Add(old.Handle);draft.Outputs.Add(Codec.Clone(old));entity.Dispose();return;
                }
                if(!restore&&existing!=null&&role=="annotation"&&entity is DBText text&&existing is DBText original){text.Position=original.Position+annotationShift;text.Rotation=original.Rotation;if(!scaleChanged)text.Height=original.Height;text.WidthFactor=original.WidthFactor;var style=original.TextStyleId;formatting.Add(()=>text.TextStyleId=style);text.Color=original.Color;text.LayerId=original.LayerId;}
                if(!restore&&existing!=null&&entity is AlignedDimension dimension&&existing is AlignedDimension originalDim){formatting.Add(()=>{double measurementScale=dimension.Dimlfac;using(var style=originalDim.GetDimstyleData()){style.Dimlfac=measurementScale;if(scaleChanged)style.Dimscale=draft.Scale;dimension.SetDimstyleData(style);}dimension.DimLinePoint=originalDim.DimLinePoint+annotationShift;if(!originalDim.UsingDefaultTextPosition)dimension.TextPosition=originalDim.TextPosition+annotationShift;dimension.RecomputeDimensionBlock(true);});}
                else if(entity is AlignedDimension freshDim)formatting.Add(()=>{freshDim.Dimscale=draft.Scale;freshDim.RecomputeDimensionBlock(true);});
                var owner=GeometryRole(role)?geometry:model;owner.AppendEntity(entity);tx.AddNewlyCreatedDBObject(entity,true);draft.Outputs.Add(new OutputRef{Handle=entity.Handle.ToString(),FootingId=footing,Role=role,GeneratedKey=key});
            }
            Dictionary<string,ObjectId> assets;
            internal void SetAssets(Dictionary<string,ObjectId> ids){assets=ids;}
            internal void Finish()
            {
                foreach(var action in formatting)action();
                foreach(var old in prior.Where(o=>!kept.Contains(o.Handle))){var entity=Resolve(db,tx,old.Handle);if(entity==null)continue;if(entity.OwnerId!=model.ObjectId&&entity.OwnerId!=geometry.ObjectId)throw new InvalidOperationException("Đối tượng quản lý đã đổi không gian #"+old.Handle);entity.UpgradeOpen();entity.Erase();}
                if(!restore){var known=new HashSet<string>(prior.Concat(draft.Outputs).Select(o=>o.Handle));foreach(ObjectId id in geometry){var entity=(Entity)tx.GetObject(id,OpenMode.ForRead);if(!known.Contains(entity.Handle.ToString())&&TouchesChanged(entity)){entity.UpgradeOpen();entity.Erase();}}}
                if(restore){var handles=new HashSet<string>(draft.Outputs.Select(o=>o.Handle));foreach(ObjectId id in geometry){var entity=(Entity)tx.GetObject(id,OpenMode.ForRead);if(!handles.Contains(entity.Handle.ToString())){entity.UpgradeOpen();entity.Erase();}}}
                foreach(ObjectId id in geometry.GetBlockReferenceIds(true,false)){if(!id.IsValid||id.IsErased)continue;var reference=tx.GetObject(id,OpenMode.ForWrite) as BlockReference;reference?.RecordGraphicsModified(true);}
            }
            static string Stamp(Project project,Footing f)=>Codec.Write(new{f.A,f.B,Section=f.Section.Signature(),f.StartExtra,f.EndExtra,f.LeanStart,f.LeanEnd,Pad=f.PadOnly?f.Pad:null,Brick=f.Brick,Top=DetailData.PlanTop(project.DetailSettings,f)});
            bool TouchesChanged(Entity entity){try{var box=entity.GeometricExtents;return changed.Any(b=>box.MaxPoint.X>=b.MinPoint.X&&box.MinPoint.X<=b.MaxPoint.X&&box.MaxPoint.Y>=b.MinPoint.Y&&box.MinPoint.Y<=b.MaxPoint.Y);}catch{return changed.Count>0;}}
        }
        internal static void VerifyBlock(Database db,Transaction tx,Project saved)
        {
            if(saved.GeometryReference==null)return;var reference=Resolve(db,tx,saved.GeometryReference) as BlockReference;
            if(reference==null||reference.BlockTableRecord.Handle.ToString()!=saved.GeometryDefinition||reference.Position.DistanceTo(new Point3d(saved.Origin.X,saved.Origin.Y,0))>.001||Math.Abs(reference.Rotation)>.000001||reference.ScaleFactors!=new Scale3d(1))throw new InvalidOperationException("Block mặt bằng gốc đã sửa/xóa. Dùng Đặt vị trí CAD hoặc Khôi phục hình; các bản COPY không thay thế block gốc.");
        }
    }
}
