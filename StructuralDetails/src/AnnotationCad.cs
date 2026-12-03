using System;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace StructuralDetails.Native
{
    internal static class AnnotationCad
    {
        internal static AnnotationTemplate Capture(Database db,ObjectId selected,string output,string group,string name,ObjectId? leader=null)
        {
            Point3d origin;double[] a=null,b=null;double originalAngle;
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                var block=tx.GetObject(selected,OpenMode.ForRead) as BlockReference;if(block==null||block.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(db))throw new InvalidOperationException("Chọn block ATT trực tiếp trong Model.");
                var attributes=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToList();foreach(var tag in (group=="slab"?new[]{"CAO_DO","C_DAY_SAN"}:new[]{"TCK","TD","CD"}))if(attributes.Count(v=>v.Tag==tag)!=1)throw new InvalidOperationException("Block phải có đúng một ATT "+tag+".");
                var display=attributes.FirstOrDefault(v=>v.Tag=="TRINHBAY")??attributes.First(v=>v.Tag==(group=="slab"?"CAO_DO":"TCK"));origin=block.Position;originalAngle=display.Rotation;
                var definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);var line=definition.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Line>().OrderByDescending(l=>l.Length).FirstOrDefault();
                if(line!=null){var p=line.StartPoint.TransformBy(block.BlockTransform)-display.Position;var q=line.EndPoint.TransformBy(block.BlockTransform)-display.Position;a=new[]{p.X,p.Y};b=new[]{q.X,q.Y};}
                if(leader.HasValue){var curve=tx.GetObject(leader.Value,OpenMode.ForRead) as Curve;if(curve==null)throw new InvalidOperationException("Nét chỉ nguồn phải là Line/Polyline.");var p=curve.StartPoint-display.Position;var q=curve.EndPoint-display.Position;a=new[]{p.X,p.Y};b=new[]{q.X,q.Y};}
            }
            using(var copy=db.Wblock(new ObjectIdCollection(new[]{selected}),origin)){
                AnnotationTemplate spec;using(var tx=copy.TransactionManager.StartOpenCloseTransaction()){
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(copy),OpenMode.ForRead);var block=model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Single();var def=(BlockTableRecord)tx.GetObject(block.IsDynamicBlock?block.DynamicBlockTableRecord:block.BlockTableRecord,OpenMode.ForRead);
                    var attrs=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToList();var display=attrs.FirstOrDefault(v=>v.Tag=="TRINHBAY")??attrs.First(v=>v.Tag==(group=="slab"?"CAO_DO":"TCK"));
                    spec=new AnnotationTemplate{Name=name,Group=group,BlockName=def.Name,BlockHandle=block.Handle.ToString(),DisplayTag=display.Tag};if(a!=null){spec.LeaderA=a;spec.LeaderB=b;}
                }copy.SaveAs(output,DwgVersion.Current);return spec;
            }
        }
        internal static ObjectId Reference(Database db,Transaction tx,string handle){return db.GetObjectId(false,new Handle(Convert.ToInt64(handle,16)),0);}
    }
}
