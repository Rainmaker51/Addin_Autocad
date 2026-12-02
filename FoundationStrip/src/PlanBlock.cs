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
        internal static bool Editable(OutputRef o)=>o.Role=="lean"||o.Role=="slope"||o.Role=="annotation"||o.Role=="annotation-repeat"||o.Role=="dimension";
        sealed class PlanOutput
        {
            readonly Database db;readonly Transaction tx;readonly Project draft;readonly List<OutputRef> prior;readonly bool restore;
            readonly BlockTableRecord model,geometry;readonly HashSet<string> kept=new HashSet<string>();
            readonly List<Action> formatting=new List<Action>();
            readonly Vector3d annotationShift;
            readonly bool scaleChanged;
            readonly List<Extents3d> changed=new List<Extents3d>();
            readonly HashSet<string> byBlockRoles=new HashSet<string>();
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
                if(saved.GeometryReference==null&&draft.Footings.Count>0){var nodes=draft.Grid?.Axes.Where(a=>a.Vertical).SelectMany(a=>draft.Grid.Axes.Where(b=>!b.Vertical).Select(b=>draft.Grid.Node(a,b))).ToList();var candidates=nodes!=null&&nodes.Count>0?nodes:draft.Footings.SelectMany(f=>new[]{f.A,f.B}).ToList();draft.GeometryAnchor=candidates.OrderBy(v=>v.Y).ThenBy(v=>v.X).First();}

                if(reference!=null){geometry=(BlockTableRecord)tx.GetObject(reference.BlockTableRecord,OpenMode.ForWrite);reference.UpgradeOpen();reference.Position=new Point3d(draft.Origin.X+draft.GeometryAnchor.X,draft.Origin.Y+draft.GeometryAnchor.Y,0);reference.Rotation=0;reference.ScaleFactors=new Scale3d(1);}
                else{
                    var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);geometry=blocks.Cast<ObjectId>().Select(id=>(BlockTableRecord)tx.GetObject(id,OpenMode.ForRead)).FirstOrDefault(b=>b.Handle.ToString()==saved.GeometryDefinition);geometry?.UpgradeOpen();
                    if(geometry==null){geometry=new BlockTableRecord{Name="FSM_PLAN_"+Guid.NewGuid().ToString("N")};blocks.Add(geometry);tx.AddNewlyCreatedDBObject(geometry,true);}
                    reference=new BlockReference(new Point3d(draft.Origin.X+draft.GeometryAnchor.X,draft.Origin.Y+draft.GeometryAnchor.Y,0),geometry.ObjectId);reference.SetDatabaseDefaults(db);reference.LayerId=db.LayerZero;model.AppendEntity(reference);tx.AddNewlyCreatedDBObject(reference,true);
                }
                if(restore){reference.Visible=true;reference.LayerId=db.LayerZero;}
                draft.GeometryReference=reference.Handle.ToString();draft.GeometryDefinition=geometry.Handle.ToString();
                if(!restore)foreach(var group in prior.Where(o=>GeometryRole(o.Role)).GroupBy(o=>o.Role)){
                    var entities=group.Select(o=>Resolve(db,tx,o.Handle)).Where(e=>e!=null&&e.OwnerId==geometry.ObjectId).ToList();
                    if(entities.Count>0&&entities.All(e=>e.ColorIndex==0))byBlockRoles.Add(group.Key);
                }
            }
            internal void Put(Entity entity,string role,string footing)
            {
                entity.SetDatabaseDefaults(db);ObjectId layer;string fallback=role=="axis"?"centerline":role=="axis-dimension"?"dimension":role=="centerline"||role=="column"?"beam":"annotation";if(!assets.TryGetValue(role,out layer)&&!assets.TryGetValue(fallback,out layer))throw new InvalidOperationException("Thiếu liên kết layer cho vai trò: "+role);entity.LayerId=layer;
                if(GeometryRole(role))entity.TransformBy(Matrix3d.Displacement(new Vector3d(-draft.Origin.X-draft.GeometryAnchor.X,-draft.Origin.Y-draft.GeometryAnchor.Y,0)));
                string key=role+"|"+footing;
                if(entity is Line generated){var ends=new[]{P(generated.StartPoint),P(generated.EndPoint)}.OrderBy(p=>p,StringComparer.Ordinal);key=role+"|"+entity.Layer+"|"+entity.Linetype+"|"+string.Join("|",ends);}
                if(role.StartsWith("axis",StringComparison.Ordinal)){if(entity is AlignedDimension ax)key+="|"+P(ax.XLine1Point)+"|"+P(ax.XLine2Point);else if(entity is DBText axisText)key+="|text|"+P(axisText.Position);else if(entity is Circle axisCircle)key+="|circle|"+P(axisCircle.Center);}
                var old=prior.FirstOrDefault(o=>o.Role==role&&!kept.Contains(o.Handle)&&(GeometryRole(role)||role.StartsWith("axis",StringComparison.Ordinal)?o.GeneratedKey==key:o.FootingId==footing));
                var existing=old==null?null:Resolve(db,tx,old.Handle);
                if(!restore&&GeometryRole(role)&&(byBlockRoles.Contains(role)||existing?.ColorIndex==0))entity.ColorIndex=0;
                if(!restore&&old!=null&&(role=="lean"||role=="slope")&&!TouchesChanged(entity,true)&&(existing==null||existing.OwnerId==geometry.ObjectId)){
                    kept.Add(old.Handle);draft.Outputs.Add(Codec.Clone(old));entity.Dispose();return;
                }
                if(!restore&&existing!=null&&(role=="annotation"||role=="annotation-repeat")&&entity is DBText text&&existing is DBText original){text.Position=original.Position+annotationShift;text.Rotation=original.Rotation;if(!scaleChanged)text.Height=original.Height;text.WidthFactor=original.WidthFactor;var style=original.TextStyleId;formatting.Add(()=>text.TextStyleId=style);text.Color=original.Color;text.LayerId=original.LayerId;}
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
                if(!restore){var known=new HashSet<string>(prior.Concat(draft.Outputs).Select(o=>o.Handle));foreach(ObjectId id in geometry){var entity=(Entity)tx.GetObject(id,OpenMode.ForRead);if(!known.Contains(entity.Handle.ToString())&&TouchesChanged(entity,true)){entity.UpgradeOpen();entity.Erase();}}}
                if(restore){var handles=new HashSet<string>(draft.Outputs.Select(o=>o.Handle));foreach(ObjectId id in geometry){var entity=(Entity)tx.GetObject(id,OpenMode.ForRead);if(!handles.Contains(entity.Handle.ToString())){entity.UpgradeOpen();entity.Erase();}}}
                foreach(ObjectId id in geometry.GetBlockReferenceIds(true,false)){if(!id.IsValid||id.IsErased)continue;var reference=tx.GetObject(id,OpenMode.ForWrite) as BlockReference;reference?.RecordGraphicsModified(true);}
            }
            static string Stamp(Project project,Footing f)=>Codec.Write(new{f.A,f.B,Section=f.Section.Signature(),f.StartExtra,f.EndExtra,f.LeanStart,f.LeanEnd,Pad=f.PadOnly?f.Pad:null,Brick=f.Brick,Top=DetailData.PlanTop(project.DetailSettings,f)});
            bool TouchesChanged(Entity entity,bool local=false){try{var box=entity.GeometricExtents;if(local){var shift=new Vector3d(draft.GeometryAnchor.X,draft.GeometryAnchor.Y,0);box=new Extents3d(box.MinPoint+shift,box.MaxPoint+shift);}return changed.Any(b=>box.MaxPoint.X>=b.MinPoint.X&&box.MinPoint.X<=b.MaxPoint.X&&box.MaxPoint.Y>=b.MinPoint.Y&&box.MinPoint.Y<=b.MaxPoint.Y);}catch{return changed.Count>0;}}
        }
        internal static void VerifyBlock(Database db,Transaction tx,Project saved)
        {
            if(saved.GeometryReference==null)return;var reference=Resolve(db,tx,saved.GeometryReference) as BlockReference;
            if(reference==null||reference.BlockTableRecord.Handle.ToString()!=saved.GeometryDefinition||reference.Position.DistanceTo(new Point3d(saved.Origin.X+saved.GeometryAnchor.X,saved.Origin.Y+saved.GeometryAnchor.Y,0))>.001||Math.Abs(reference.Rotation)>.000001||reference.ScaleFactors!=new Scale3d(1))throw new InvalidOperationException("Block mặt bằng gốc đã di chuyển/sửa/xóa. Dùng Kết nối lại mặt bằng nếu đã MOVE hoặc Khôi phục hình; bản COPY không thay thế block gốc.");
        }
    }
}
