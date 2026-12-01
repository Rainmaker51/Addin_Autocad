using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;

[assembly: CommandClass(typeof(DetailInspect))]
public static class DetailInspect
{
    static Transaction transaction;
    static readonly List<object> entities = new List<object>();
    static readonly List<double[]> strokes = new List<double[]>();
    static void Stroke(Point3d a, Point3d b, Matrix3d transform)
    {
        a = a.TransformBy(transform);
        b = b.TransformBy(transform);
        strokes.Add(new[] { a.X, a.Y, b.X, b.Y });
    }
    static void Draw(Entity entity, Matrix3d transform, int depth)
    {
        if (depth > 12) return;
        var block = entity as BlockReference;
        if (block != null)
        {
            var definition = (BlockTableRecord)transaction.GetObject(block.BlockTableRecord, OpenMode.ForRead);
            foreach (ObjectId id in definition)
            {
                var child = transaction.GetObject(id, OpenMode.ForRead) as Entity;
                if (child != null) Draw(child, transform * block.BlockTransform, depth + 1);
            }
            return;
        }
        var curve = entity as Curve;
        if (curve != null)
        {
            try
            {
                int count = entity is Line ? 1 : 40;
                for (int i = 0; i < count; i++)
                    Stroke(curve.GetPointAtParameter(curve.StartParam + (curve.EndParam - curve.StartParam) * i / count),
                        curve.GetPointAtParameter(curve.StartParam + (curve.EndParam - curve.StartParam) * (i + 1) / count), transform);
            }
            catch { }
        }
    }
    static object Describe(Entity entity)
    {
        var fields = new List<object>();
        var fieldReferences = new List<string>();
        if (entity.HasFields)
        {
            var field = (Field)transaction.GetObject(entity.GetField(), OpenMode.ForRead);
            fields.Add(field.GetFieldCode(FieldCodeFlags.AddMarkers)); fields.Add("VALUE=" + Convert.ToString(field.Value));
            foreach (Match match in Regex.Matches(field.GetFieldCode(FieldCodeFlags.AddMarkers), @"Object\((\d+)\)"))
                fieldReferences.Add(new ObjectId(new IntPtr(long.Parse(match.Groups[1].Value))).Handle.ToString());
        }
        var block = entity as BlockReference;
        var attributes = new List<object>();
        string blockName = null;
        if (block != null)
        {
            var definition = (BlockTableRecord)transaction.GetObject(block.IsDynamicBlock ? block.DynamicBlockTableRecord : block.BlockTableRecord, OpenMode.ForRead);
            blockName = definition.Name;
            foreach (ObjectId id in block.AttributeCollection)
                attributes.Add(Describe((Entity)transaction.GetObject(id, OpenMode.ForRead)));
        }
        double[] bounds = null;
        try { var e = entity.GeometricExtents; bounds = new[] { e.MinPoint.X, e.MinPoint.Y, e.MaxPoint.X, e.MaxPoint.Y }; } catch { }
        var multiline=entity as MText;
        var attribute = entity as AttributeReference;
        var text = entity as DBText;
        var dim = entity as RotatedDimension;
        var polyline = entity as Polyline;
        var hatch = entity as Hatch;
        string hatchSourceHandle = null;
        if (hatch != null && !hatch.ExtensionDictionary.IsNull)
        {
            var dictionary = (DBDictionary)transaction.GetObject(hatch.ExtensionDictionary, OpenMode.ForRead);
            if (dictionary.Contains("FSM_TEMPLATE_SOURCE"))
            {
                var source = (Xrecord)transaction.GetObject(dictionary.GetAt("FSM_TEMPLATE_SOURCE"), OpenMode.ForRead);
                using (var data = source.Data) hatchSourceHandle = (string)data.AsArray()[0].Value;
            }
        }
        double hatchArea = 0;
        if (hatch != null) { try { hatchArea = hatch.Area; } catch { hatchArea = -1; } }
        var hatchLoops = new List<double[]>();
        if (hatch != null) for (int i = 0; i < hatch.NumberOfLoops; i++)
        {
            var loop = hatch.GetLoopAt(i);
            if (loop.IsPolyline) foreach (BulgeVertex v in loop.Polyline) hatchLoops.Add(new[] { v.Vertex.X, v.Vertex.Y });
            else foreach (Curve2d c in loop.Curves)
            {
                var segment = c as LineSegment2d;
                if (segment != null) hatchLoops.Add(new[] { segment.StartPoint.X, segment.StartPoint.Y });
            }
        }
        var grips = new Point3dCollection();
        if (block != null && block.IsDynamicBlock) block.GetGripPoints(grips, new IntegerCollection(), new IntegerCollection());
        return new
        {
            handle = entity.Handle.ToString(), objectId = entity.ObjectId.OldIdPtr.ToInt64().ToString(),
            type = entity.GetType().Name, layer = entity.Layer, visible=entity.Visible, mtextContents=multiline?.Contents,mtextWidth=multiline?.Width,mtextHeight=multiline?.TextHeight,mtextStyle=multiline==null?null:((TextStyleTableRecord)transaction.GetObject(multiline.TextStyleId,OpenMode.ForRead)).Name, bounds, blockName, attributes, fields, fieldReferences,
            points = polyline == null ? null : Enumerable.Range(0, polyline.NumberOfVertices).Select(i => new[] { polyline.GetPoint3dAt(i).X, polyline.GetPoint3dAt(i).Y, polyline.GetBulgeAt(i) }).ToArray(),
            hatchLoops,
            hatchArea,
            hatchSourceHandle,
            hatchPattern = hatch == null ? null : hatch.PatternName,
            hatchScale = hatch == null ? 0 : hatch.PatternScale,
            hatchAngle = hatch == null ? 0 : hatch.PatternAngle,
            hatchOrigin = hatch == null ? null : new[] { hatch.Origin.X, hatch.Origin.Y },
            hatchDefinitions = hatch == null ? 0 : hatch.NumberOfPatternDefinitions,
            hatchPatternLines = hatch == null ? null : Enumerable.Range(0, hatch.NumberOfPatternDefinitions).Select(i => hatch.GetPatternDefinitionAt(i)).Select(line => line.GetType().GetProperties().ToDictionary(p => p.Name, p => Convert.ToString(p.GetValue(line, null), System.Globalization.CultureInfo.InvariantCulture))).ToArray(),
            position = text == null ? null : new[] { text.Position.X, text.Position.Y },
            alignment = text == null ? null : new[] { text.AlignmentPoint.X, text.AlignmentPoint.Y },
            textHeight = text == null ? 0 : text.Height,
            textWidth = text == null ? 0 : text.WidthFactor,
            horizontal = text == null ? null : text.HorizontalMode.ToString(),
            vertical = text == null ? null : text.VerticalMode.ToString(),
            blockPosition = block == null ? null : new[] { block.Position.X, block.Position.Y },
            isDynamic = block != null && block.IsDynamicBlock,
            gripPoints = grips.Cast<Point3d>().Select(p => new[] { p.X, p.Y }).ToArray(),
            blockScale = block == null ? null : new[] { block.ScaleFactors.X, block.ScaleFactors.Y },
            dynamicProperties = block == null || !block.IsDynamicBlock ? null : block.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().Select(p => new { name = p.PropertyName, value = Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture) }).ToArray(),
            tag = attribute == null ? null : attribute.Tag,
            text = text == null ? null : text.TextString,
            measurement = dim == null ? 0 : dim.Measurement,
            dimscale = dim == null ? 0 : dim.Dimlfac,
            dimpoints = dim == null ? null : new[] { dim.XLine1Point.X, dim.XLine1Point.Y, dim.XLine2Point.X, dim.XLine2Point.Y, dim.DimLinePoint.X, dim.DimLinePoint.Y, dim.Rotation }
        };
    }
    [CommandMethod("FSMDETAILINSPECT")]
    public static void Run()
    {
        var database = Application.DocumentManager.MdiActiveDocument.Database;
        entities.Clear(); strokes.Clear();
        using (transaction = database.TransactionManager.StartOpenCloseTransaction())
        {
            var model = (BlockTableRecord)transaction.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(database), OpenMode.ForRead);
            for (int pass = 0; pass < 3; pass++)
                foreach (ObjectId id in model)
                {
                    var entity = (Entity)transaction.GetObject(id, OpenMode.ForRead);
                    var objects = new List<DBObject> { entity };
                    var block = entity as BlockReference;
                    if (block != null) foreach (ObjectId aid in block.AttributeCollection) objects.Add(transaction.GetObject(aid, OpenMode.ForRead));
                    foreach (var obj in objects) if (obj.HasFields)
                    {
                        var field = (Field)transaction.GetObject(obj.GetField(), OpenMode.ForWrite);
                        field.SetFieldCode(field.GetFieldCode(FieldCodeFlags.AddMarkers));
                        field.Evaluate((int)FieldEvaluationContext.Demand, database);
                    }
                }
            foreach (ObjectId id in model)
            {
                var entity = transaction.GetObject(id, OpenMode.ForRead) as Entity;
                if (entity == null) continue;
                try { entities.Add(Describe(entity)); }
                catch (System.Exception error) { entities.Add(new { handle = entity.Handle.ToString(), inspectionError = error.Message }); }
                Draw(entity, Matrix3d.Identity, 0);
            }
        }
        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(database.Filename), "inspect.json"), serializer.Serialize(new { entities, strokes }), Encoding.UTF8);
    }
}
