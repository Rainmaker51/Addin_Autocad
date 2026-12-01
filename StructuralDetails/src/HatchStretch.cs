using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
namespace StructuralDetails.Native
{
    // Capture before touching any associative boundary. Mapping live loops after
    // editing their polylines can apply the same stretch twice.
    internal sealed class HatchStretch
    {
        internal ObjectId Id;readonly List<Tuple<HatchLoopTypes,Point2d[],double[]>> loops=new List<Tuple<HatchLoopTypes,Point2d[],double[]>>();
        readonly ObjectId boundary;
        readonly bool solid;readonly string name;readonly HatchPatternType type;readonly double angle,scale,pitch;readonly Point2d origin;
        internal HatchStretch(Hatch h)
        {
            Id=h.ObjectId;solid=h.IsSolidFill;name=h.PatternName;type=h.PatternType;angle=h.PatternAngle;scale=h.PatternScale;origin=h.Origin;
            if(!solid&&h.NumberOfPatternDefinitions>0){var line=h.GetPatternDefinitionAt(0);pitch=Math.Sqrt(line.OffsetX*line.OffsetX+line.OffsetY*line.OffsetY);}
            for(int n=0;n<h.NumberOfLoops;n++){
                var loop=h.GetLoopAt(n);var points=new List<Point2d>();var bulges=new List<double>();
                if(loop.IsPolyline)foreach(BulgeVertex v in loop.Polyline){points.Add(v.Vertex);bulges.Add(v.Bulge);}
                else foreach(Curve2d c in loop.Curves){if(!(c is LineSegment2d line))throw new InvalidOperationException("Hatch cong cần khai báo giữ hình #"+h.Handle);points.Add(line.StartPoint);bulges.Add(0);}
                loops.Add(Tuple.Create(loop.LoopType,points.ToArray(),bulges.ToArray()));
            }
            if(!solid&&name=="ANSI31"){
                var tx=h.Database.TransactionManager.TopTransaction;var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(h.Database),OpenMode.ForRead);var bounds=h.GeometricExtents;
                var outline=model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Polyline>().FirstOrDefault(p=>p.Closed&&p.GeometricExtents.MinPoint.DistanceTo(bounds.MinPoint)<.01&&p.GeometricExtents.MaxPoint.DistanceTo(bounds.MaxPoint)<.01);if(outline!=null)boundary=outline.ObjectId;
            }
            h.Associative=false;
        }
        internal void Apply(Hatch h,Func<Point3d,Point3d> map)
        {
            if(!solid&&name=="ANSI31"&&!boundary.IsNull){
                var db=h.Database;var tx=db.TransactionManager.TopTransaction;var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
                var replacement=new Hatch();replacement.SetDatabaseDefaults(db);replacement.SetPropertiesFrom(h);replacement.Normal=h.Normal;replacement.Elevation=h.Elevation;replacement.HatchStyle=h.HatchStyle;model.AppendEntity(replacement);tx.AddNewlyCreatedDBObject(replacement,true);
                Pattern(replacement);replacement.Associative=true;replacement.AppendLoop(HatchLoopTypes.External,new ObjectIdCollection{boundary});replacement.EvaluateHatch(true);
                // Preserve the published handle and any fields referring to it.
                replacement.SwapIdWith(h.ObjectId,true,true);h.Erase();return;
            }
            while(h.NumberOfLoops>0)h.RemoveLoopAt(0);
            bool round=solid&&loops.Count==1&&loops[0].Item3.Any(b=>Math.Abs(b)>.001)&&loops[0].Item2.Max(p=>p.X)-loops[0].Item2.Min(p=>p.X)<200;
            Vector3d delta=new Vector3d();if(round){var ps=loops[0].Item2;var c=new Point3d(ps.Average(p=>p.X),ps.Average(p=>p.Y),0);delta=map(c)-c;}
            foreach(var l in loops){var points=new Point2dCollection();foreach(var p in l.Item2){var v=new Point3d(p.X,p.Y,0);v=round?v+delta:map(v);points.Add(new Point2d(v.X,v.Y));}h.AppendLoop(l.Item1,points,new DoubleCollection(l.Item3));}
            Pattern(h);h.EvaluateHatch(true);
        }
        void Pattern(Hatch h)
        {
            h.SetHatchPattern(type,name);h.PatternScale=1;h.PatternAngle=0;
            if(!solid&&pitch>1e-9&&h.NumberOfPatternDefinitions>0){var unit=h.GetPatternDefinitionAt(0);double current=Math.Sqrt(unit.OffsetX*unit.OffsetX+unit.OffsetY*unit.OffsetY);h.PatternScale=current>1e-9?pitch/current:scale;}else h.PatternScale=scale;
            h.PatternAngle=angle;h.Origin=origin;
        }
    }
}
