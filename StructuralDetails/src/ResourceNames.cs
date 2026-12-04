using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
namespace StructuralDetails.Native
{
    internal sealed class ResourceConflictException:InvalidOperationException
    {
        internal ResourceConflictException(string message):base(message){}
    }
    internal static class ResourceNames
    {
        // Only initialise a new, independent export database. Replace its default
        // symbol definitions with the source definitions before strict merging.
        internal static void SeedExport(Database source,Database target)
        {
            using(var check=target.TransactionManager.StartOpenCloseTransaction())
                if(((BlockTableRecord)check.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(target),OpenMode.ForRead)).Cast<ObjectId>().Any())
                    throw new InvalidOperationException("Chỉ khởi tạo tài nguyên trong bản xuất riêng đang trống.");
            foreach(var pair in new[]{Tuple.Create(source.LayerTableId,target.LayerTableId),Tuple.Create(source.TextStyleTableId,target.TextStyleTableId),Tuple.Create(source.DimStyleTableId,target.DimStyleTableId),Tuple.Create(source.LinetypeTableId,target.LinetypeTableId)})
            {
                ObjectId[] ids;using(var tx=source.TransactionManager.StartOpenCloseTransaction())ids=((SymbolTable)tx.GetObject(pair.Item1,OpenMode.ForRead)).Cast<ObjectId>().ToArray();
                using(var map=new IdMapping())source.WblockCloneObjects(new ObjectIdCollection(ids),pair.Item2,map,DuplicateRecordCloning.Replace,false);
            }
        }
        internal static void Verify(Database source,Transaction read,Database target)
        {
            using(var tx=target.TransactionManager.StartOpenCloseTransaction()){
                var visited=new HashSet<ObjectId>();var queue=new Queue<ObjectId>(((BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead)).Cast<ObjectId>());
                while(queue.Count>0){var id=queue.Dequeue();if(id.IsNull||id.IsErased||!visited.Add(id))continue;var obj=read.GetObject(id,OpenMode.ForRead);
                    if(obj is Entity e){queue.Enqueue(e.LayerId);queue.Enqueue(e.LinetypeId);if(e is DBText text)queue.Enqueue(text.TextStyleId);if(e is MText mt)queue.Enqueue(mt.TextStyleId);if(e is Dimension dim)queue.Enqueue(dim.DimensionStyle);if(e is BlockReference b){queue.Enqueue(b.BlockTableRecord);if(b.IsDynamicBlock)queue.Enqueue(b.DynamicBlockTableRecord);}}
                    if(obj is SymbolTableRecord record){ObjectId table=record is LayerTableRecord?target.LayerTableId:record is TextStyleTableRecord?target.TextStyleTableId:record is DimStyleTableRecord?target.DimStyleTableId:record is LinetypeTableRecord?target.LinetypeTableId:record is BlockTableRecord?target.BlockTableId:ObjectId.Null;
                        // Anonymous state blocks are managed internally by AutoCAD.
                        if(!table.IsNull&&!record.Name.StartsWith("*",StringComparison.Ordinal)){
                            if(CadLayers.OriginalName(record.Name)!=record.Name)throw new InvalidOperationException("Mẫu cũ chứa tên tài nguyên đã đổi: "+record.Name+". Cập nhật mẫu trong kho trước khi xuất.");
                            var symbols=(SymbolTable)tx.GetObject(table,OpenMode.ForRead);if(symbols.Has(record.Name)){
                                var existing=tx.GetObject(symbols[record.Name],OpenMode.ForRead);
                                string expected=State(record,read,0),actual=State(existing,tx,0);
                                if(expected!=actual){var root=Environment.GetEnvironmentVariable("FSM_TEST_ROOT");if(!string.IsNullOrEmpty(root)&&System.IO.File.Exists(System.IO.Path.Combine(root,"test-run.json"))){System.IO.File.WriteAllText(System.IO.Path.Combine(root,"resource-conflict-source.txt"),expected);System.IO.File.WriteAllText(System.IO.Path.Combine(root,"resource-conflict-target.txt"),actual);}string mismatch=string.Join("; ",expected.Split('|').Except(actual.Split('|')).Take(4));throw new ResourceConflictException("Xung đột "+record.GetType().Name+" '"+record.Name+"': DWG đích khác mẫu. Không đổi tên hoặc ghi đè. Khác: "+mismatch);}
                            }
                        }
                        if(record is BlockTableRecord definition)foreach(ObjectId child in definition)queue.Enqueue(child);
                    }
                }
            }
        }
        static readonly HashSet<string> skip=new HashSet<string>(new[]{"IsModifiedForRecompute","Name","Handle","ObjectId","OwnerId","Database","IsNewObject","IsWriteEnabled","IsReadEnabled","IsNotifyEnabled","IsModified","IsModifiedXData","IsModifiedGraphics","IsUndoing","IsCancelling","IsTransactionResident","IsPersistent","IsReallyClosing","IsErased","IsEffectivelyErased","IsAProxy","IsObjectIdsInFlux","IsNotifying","IsDisposed","AutoDelete","UnmanagedObject","Bounds","GeometricExtents","BlockId","BlockName","HasFields","AnonymousBlockTableRecord","IsUnloaded","IsDependent","IsResolved","IsUsed","IsInUse","LayoutId","PaperOrientation","IncludingDefaultValues","Hyperlinks","Document","ExtensionDictionary","MaterialId","VisualStyleId","PlotStyleNameId"});
        internal static string State(DBObject obj,Transaction tx,int depth)
        {
            if(depth>5)return obj.GetType().Name;var result=new StringBuilder(obj.GetType().Name);
            foreach(var property in obj.GetType().GetProperties(BindingFlags.Public|BindingFlags.Instance).Where(p=>p.CanRead&&p.GetIndexParameters().Length==0&&!skip.Contains(p.Name)).OrderBy(p=>p.Name,StringComparer.Ordinal)){
                // These are destination drawing/viewport states, not the layer's visual definition.
                // Ignore cloning retains them without renaming or overwriting the existing layer.
                if(obj is LayerTableRecord&&new[]{"IsOff","IsFrozen","IsLocked","ViewportVisibilityDefault","IsHidden","IsReconciled"}.Contains(property.Name))continue;
                // Aligned text Position is a regenerated glyph-cache value; the
                // definition is anchored by AlignmentPoint, not that derived value.
                if(property.Name=="Position"&&obj is DBText aligned&&(aligned.HorizontalMode!=TextHorizontalMode.TextLeft||aligned.VerticalMode!=TextVerticalMode.TextBase))continue;
                Type type=property.PropertyType;bool scalar=type.IsPrimitive||type.IsEnum||type==typeof(string)||type==typeof(Point2d)||type==typeof(Point3d)||type==typeof(Vector2d)||type==typeof(Vector3d)||type==typeof(Scale3d)||type==typeof(Matrix3d)||type.FullName=="Autodesk.AutoCAD.Colors.Color"||type==typeof(ObjectId);
                if(!scalar)continue;try{var value=property.GetValue(obj,null);if(value is ObjectId id){if(id.IsNull)value="null";else{var linked=tx.GetObject(id,OpenMode.ForRead);value=linked is SymbolTableRecord named?CadLayers.OriginalName(named.Name):linked.GetType().Name;}}result.Append('|').Append(property.Name).Append('=').Append(Value(value));}catch(TargetInvocationException){}catch(Autodesk.AutoCAD.Runtime.Exception){}
            }
            if(obj is Polyline poly)for(int i=0;i<poly.NumberOfVertices;i++)result.Append('|').Append(Value(poly.GetPoint2dAt(i))).Append(':').Append(Value(poly.GetBulgeAt(i)));
            if(obj is LinetypeTableRecord line)for(int i=0;i<line.NumDashes;i++)result.Append('|').Append(line.DashLengthAt(i).ToString("R",CultureInfo.InvariantCulture));
            if(obj is BlockTableRecord block){result.Append("|dynamic=").Append(block.IsDynamicBlock);foreach(ObjectId id in block)result.Append("\n").Append(State(tx.GetObject(id,OpenMode.ForRead),tx,depth+1));}
            return result.ToString();
        }
        static string Value(object value)
        {
            if(value is double n)return n.ToString("0.######",CultureInfo.InvariantCulture);
            if(value is Point2d p)return Value(p.X)+","+Value(p.Y);if(value is Point3d q)return Value(q.X)+","+Value(q.Y)+","+Value(q.Z);
            if(value is Vector2d v)return Value(v.X)+","+Value(v.Y);if(value is Vector3d w)return Value(w.X)+","+Value(w.Y)+","+Value(w.Z);
            if(value is Scale3d s)return Value(s.X)+","+Value(s.Y)+","+Value(s.Z);if(value is Matrix3d m)return string.Join(",",m.ToArray().Select(x=>Value(x)));
            return Convert.ToString(value,CultureInfo.InvariantCulture);
        }
    }
}
