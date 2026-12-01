using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
internal static class GeometryChecks
{
    internal static void Bars(Database db,Transaction tx,Template t)
    {
        double left=t.Recipe.OriginX-t.Source["BD"]*t.Source["S"]/2,right=left+t.Source["BD"]*t.Source["S"],bottom=t.Recipe.OriginY,top=bottom+t.Source["H"]*t.Source["S"];
        foreach(var group in new[]{t.Recipe.TopBars,t.Recipe.BottomBars}){var points=group.Select(h=>CadEngine.Center(CadEngine.Resolve(db,tx,h))).ToList();if(points.Count<2||points.Max(p=>p.Y)-points.Min(p=>p.Y)>.01||points.Any(p=>p.X<=left||p.X>=right||p.Y<=bottom||p.Y>=top))throw new InvalidOperationException("Main bar outside beam or mixed upper tie/main-bar roles");}
    }
    internal static void Compare(string asset,string output,Template t,Dictionary<string,double> values)
    {
        var x=new AxisMap(t.Recipe.X,values);var y=new AxisMap(t.Recipe.Y,values);
        using(var a=new Database(false,true))using(var b=new Database(false,true)){
            a.ReadDwgFile(asset,FileOpenMode.OpenForReadAndAllShare,false,null);b.ReadDwgFile(output,FileOpenMode.OpenForReadAndAllShare,false,null);
            using(var at=a.TransactionManager.StartOpenCloseTransaction())using(var bt=b.TransactionManager.StartOpenCloseTransaction()){
                foreach(var tableId in new[]{b.LayerTableId,b.BlockTableId,b.TextStyleTableId,b.DimStyleTableId,b.LinetypeTableId})foreach(ObjectId id in (SymbolTable)bt.GetObject(tableId,OpenMode.ForRead)){var record=(SymbolTableRecord)bt.GetObject(id,OpenMode.ForRead);if(CadLayers.OriginalName(record.Name)!=record.Name)throw new InvalidOperationException("Original resource name changed: "+record.Name);}
                var model=(BlockTableRecord)at.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(a),OpenMode.ForRead);
                foreach(var old in model.Cast<ObjectId>().Select(id=>at.GetObject(id,OpenMode.ForRead)).OfType<Hatch>().Where(h=>!h.IsSolidFill)){
                    var actual=(Hatch)CadEngine.Resolve(b,bt,old.Handle.ToString());if(actual==null||actual.NumberOfLoops!=old.NumberOfLoops||actual.PatternName!=old.PatternName||Math.Abs(actual.PatternAngle-old.PatternAngle)>.0001)throw new InvalidOperationException("Hatch type/loops/angle changed");
                    if(old.NumberOfPatternDefinitions>0){var p=old.GetPatternDefinitionAt(0);var q=actual.GetPatternDefinitionAt(0);double pitch=Math.Sqrt(p.OffsetX*p.OffsetX+p.OffsetY*p.OffsetY),after=Math.Sqrt(q.OffsetX*q.OffsetX+q.OffsetY*q.OffsetY);if(Math.Abs(pitch-after)>.001)throw new InvalidOperationException("Hatch pitch changed");}
                    for(int n=0;n<old.NumberOfLoops;n++){
                        var source=Vertices(old.GetLoopAt(n));var target=Vertices(actual.GetLoopAt(n));
                        if(old.PatternName=="ANSI31"){
                            var bounds=old.GeometricExtents;var outline=model.Cast<ObjectId>().Select(id=>at.GetObject(id,OpenMode.ForRead)).OfType<Polyline>().FirstOrDefault(p=>p.Closed&&p.GeometricExtents.MinPoint.DistanceTo(bounds.MinPoint)<.01&&p.GeometricExtents.MaxPoint.DistanceTo(bounds.MaxPoint)<.01);if(outline!=null)source=Enumerable.Range(0,outline.NumberOfVertices).Select(i=>outline.GetPoint2dAt(i)).ToList();
                        }
                        var expected=source.Select(p=>new Point2d(t.Recipe.OriginX+x.Map(p.X-t.Recipe.OriginX),t.Recipe.OriginY+y.Map(p.Y-t.Recipe.OriginY))).ToList();
                        if(expected.Any(p=>target.Min(q=>q.GetDistanceTo(p))>.01)||target.Any(p=>expected.Min(q=>q.GetDistanceTo(p))>.01))throw new InvalidOperationException("Hatch boundary stretched twice or not following mapped outline");
                        double area=0;for(int i=0;i<expected.Count;i++){var p=expected[i];var q=expected[(i+1)%expected.Count];area+=p.X*q.Y-q.X*p.Y;}if(old.NumberOfLoops==1&&Math.Abs(actual.Area-Math.Abs(area)/2)>.1)throw new InvalidOperationException("Hatch area does not fill the mapped outline");
                    }
                }
            }
        }
    }
    static List<Point2d> Vertices(HatchLoop loop){if(loop.IsPolyline)return loop.Polyline.Cast<BulgeVertex>().Select(v=>v.Vertex).ToList();return loop.Curves.Cast<Curve2d>().OfType<LineSegment2d>().Select(v=>v.StartPoint).ToList();}
}
