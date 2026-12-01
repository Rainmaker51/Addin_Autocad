using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;

[assembly: CommandClass(typeof(DetailPrototype))]
public static partial class DetailPrototype
{
    public sealed class Input
    {
        public SteelInput Steel {get;set;}public double MainDiameter {get;set;}public BrickInput Brick {get;set;}public bool ShowPileNote {get;set;}public string PileNote {get;set;}
        public string Name { get; set; }
        public string Code { get; set; }
        public string TitleHandle { get; set; }
        public string OutlineHandle { get; set; }
        public string[] Handles { get; set; }
        public double Center { get; set; }
        public bool Eccentric { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double Edge { get; set; }
        public double Root { get; set; }
        public double Length { get; set; }
        public double Top { get; set; }
        public double Quantity { get; set; }
        public double UpperDrop { get; set; }
        public double LowerDrop { get; set; }
        public double Spacing { get; set; }
        public string Kind {get;set;}
        public double SourceTop {get;set;} public double SourceHeight {get;set;}
        public double BeamLeft {get;set;} public double SourceLeftOverhang {get;set;} public double SourceRightOverhang {get;set;}
        public double Lean {get;set;} public double Overhang {get;set;} public int Side {get;set;} public double TopLevel {get;set;}
        public string HeightDimension {get;set;} public string WidthDimension {get;set;}
    }

    // This calibration belongs to the two selected source details, not arbitrary DWGs.
    const double SourceWidth = 900, SourceBeam = 300, SourceHeight = 600;
    const double SourceTop = 37729.590582007;
    const double SourceRoot = 36929.590582006;
    const double SourceDatum = 41329.590582007;
    const double SourceMiddle = 39529.590582007;
    const double DrawingFactor = 4;
    static Input input;
    static readonly Dictionary<string, List<KeyValuePair<HatchLoopTypes, BulgeVertexCollection>>> hatchBoundaries = new Dictionary<string, List<KeyValuePair<HatchLoopTypes, BulgeVertexCollection>>>();
    static readonly Dictionary<string, ObjectId> hatchOutlines = new Dictionary<string, ObjectId>();
    static readonly Dictionary<ObjectId, ObjectId> hatchReplacements = new Dictionary<ObjectId, ObjectId>();
    static Point3d Map(Point3d point)
    {
        return MapGeometry(point);
    }
    static Point3d MapGeometry(Point3d point)
    {
        if(!string.IsNullOrEmpty(input.Kind))return MapBeam(point);
        double x = point.X;
        double halfBeam = DrawingFactor * SourceBeam / 2;
        double deltaWidth = DrawingFactor * (input.Width - SourceWidth);
        if (input.Eccentric)
        {
            if (x > input.Center + halfBeam + 1) x += deltaWidth;
        }
        else
        {
            if (x < input.Center - halfBeam - 1) x -= deltaWidth / 2;
            if (x > input.Center + halfBeam + 1) x += deltaWidth / 2;
        }
        double sourceBase = SourceTop - DrawingFactor * SourceHeight;
        double targetMiddle = SourceDatum - DrawingFactor * input.UpperDrop;
        double targetTop = targetMiddle - DrawingFactor * input.LowerDrop;
        double targetBase = targetTop - DrawingFactor * input.Height;
        double[] source = { sourceBase, sourceBase + 800, SourceRoot, SourceTop, SourceMiddle, SourceDatum - 400, SourceDatum };
        double[] target = { targetBase, targetBase + DrawingFactor * input.Edge, targetBase + DrawingFactor * input.Root, targetTop, targetMiddle, SourceDatum - 400, SourceDatum };
        double y = point.Y;
        if (y <= source[0]) y += target[0] - source[0];
        else if (y < SourceDatum)
        {
            for (int i = 1; i < source.Length; i++)
                if (y <= source[i])
                {
                    double fraction = (y - source[i - 1]) / (source[i] - source[i - 1]);
                    y = target[i - 1] + fraction * (target[i] - target[i - 1]);
                    break;
                }
        }
        return new Point3d(x, y, point.Z);
    }
    static ObjectId Resolve(Database database, string handle)
    {
        return database.GetObjectId(false, new Handle(long.Parse(handle, NumberStyles.HexNumber)), 0);
    }
    static IEnumerable<DBObject> WithAttributes(Entity entity, Transaction tx)
    {
        yield return entity;
        var block = entity as BlockReference;
        if (block == null) yield break;
        foreach (ObjectId id in block.AttributeCollection) yield return tx.GetObject(id, OpenMode.ForRead);
    }
    static IEnumerable<ObjectId> References(DBObject obj, Transaction tx)
    {
        if (!obj.HasFields) yield break;
        var field = (Field)tx.GetObject(obj.GetField(), OpenMode.ForRead);
        foreach (Match match in Regex.Matches(field.GetFieldCode(FieldCodeFlags.AddMarkers), @"Object\((\d+)\)"))
            yield return new ObjectId(new IntPtr(long.Parse(match.Groups[1].Value)));
    }
    static List<KeyValuePair<HatchLoopTypes, BulgeVertexCollection>> CaptureLoops(Hatch hatch)
    {
        var result = new List<KeyValuePair<HatchLoopTypes, BulgeVertexCollection>>();
        for (int i = 0; i < hatch.NumberOfLoops; i++)
        {
            var loop = hatch.GetLoopAt(i);
            var vertices = new BulgeVertexCollection();
            if (loop.IsPolyline)
                foreach (BulgeVertex vertex in loop.Polyline) vertices.Add(new BulgeVertex(vertex.Vertex, vertex.Bulge));
            else foreach (Curve2d curve in loop.Curves)
            {
                var segment = curve as LineSegment2d;
                if (segment == null) throw new InvalidOperationException("Nonlinear hatch loop #" + hatch.Handle);
                vertices.Add(new BulgeVertex(segment.StartPoint, 0));
            }
            result.Add(new KeyValuePair<HatchLoopTypes, BulgeVertexCollection>(loop.LoopType, vertices));
        }
        return result;
    }
    static void Move(Entity entity)
    {
        var line = entity as Line;
        if (line != null) { line.StartPoint = Map(line.StartPoint); line.EndPoint = Map(line.EndPoint); return; }
        var circle = entity as Circle;
        if (circle != null) { circle.Center = Map(circle.Center); return; }
        var polyline = entity as Polyline;
        if (polyline != null)
        {
            // Small closed bulged polylines represent round bars. Keep their diameter
            // when their vertices straddle a footing stretch boundary.
            if (polyline.Closed && polyline.NumberOfVertices > 0 &&
                Enumerable.Range(0, polyline.NumberOfVertices).Any(i => Math.Abs(polyline.GetBulgeAt(i)) > 0.001))
            {
                var extents = polyline.GeometricExtents;
                if (extents.MaxPoint.DistanceTo(extents.MinPoint) < 200)
                {
                    var center = extents.MinPoint + (extents.MaxPoint - extents.MinPoint) * 0.5;
                    polyline.TransformBy(Matrix3d.Displacement(Map(center) - center));
                    return;
                }
            }
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                var point = Map(polyline.GetPoint3dAt(i));
                polyline.SetPointAt(i, new Point2d(point.X, point.Y));
            }
            return;
        }
        var dimension = entity as RotatedDimension;
        if (dimension != null)
        {
            bool leanLabel=!string.IsNullOrEmpty(input.Kind)&&input.Kind!="stair"&&Math.Abs(Math.Sin(dimension.Rotation))<.00001&&
                (Math.Min(dimension.XLine1Point.X,dimension.XLine2Point.X)<input.BeamLeft-.01||Math.Max(dimension.XLine1Point.X,dimension.XLine2Point.X)>input.BeamLeft+input.Width*4+.01);
            var text = Map(dimension.TextPosition);
            bool automatic = dimension.UsingDefaultTextPosition;
            dimension.XLine1Point = Map(dimension.XLine1Point);
            dimension.XLine2Point = Map(dimension.XLine2Point);
            dimension.DimLinePoint = Map(dimension.DimLinePoint);
            if (!automatic) dimension.TextPosition = text;
            if(leanLabel)dimension.TextPosition=new Point3d((dimension.XLine1Point.X+dimension.XLine2Point.X)/2,dimension.DimLinePoint.Y-300,dimension.DimLinePoint.Z);
            dimension.RecomputeDimensionBlock(true);
            return;
        }
        var leader = entity as Leader;
        if (leader != null)
        {
            for (int i = 0; i < leader.NumVertices; i++) leader.SetVertexAt(i, Map(leader.VertexAt(i)));
            return;
        }
        var textEntity = entity as DBText;
        if (textEntity != null)
        {
            textEntity.TransformBy(Matrix3d.Displacement(Map(textEntity.Position) - textEntity.Position));
            return;
        }
        var multiline=entity as MText;
        if(multiline!=null){multiline.TransformBy(Matrix3d.Displacement(Map(multiline.Location)-multiline.Location));return;}
        var block = entity as BlockReference;
        if (block != null)
        {
            Point3d anchor = block.Position;
            if (block.IsDynamicBlock)
            {
                var tx = block.Database.TransactionManager.TopTransaction;
                var definition = (BlockTableRecord)tx.GetObject(block.DynamicBlockTableRecord, OpenMode.ForRead);
                if (definition.Name == "DH_TAGTHEP" || definition.Name == "DH_TAGTHEP2")
                {
                    var properties = block.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().ToArray();
                    int angle = Array.FindIndex(properties, p => p.PropertyName == "Angle1");
                    if (angle >= 0 && angle + 1 < properties.Length && properties[angle + 1].Value is Point3d)
                        anchor = ((Point3d)properties[angle + 1].Value).TransformBy(block.BlockTransform);
                }
            }
            // Translate the native dynamic tag once, using its primary arrow tip as
            // the attachment point. Its definition, parameters and ATT stay together.
            block.TransformBy(Matrix3d.Displacement(Map(anchor) - anchor));
            return;
        }
        var hatch = entity as Hatch;
        if (hatch != null)
        {
            List<KeyValuePair<HatchLoopTypes, BulgeVertexCollection>> originalLoops;
            if (!hatchBoundaries.TryGetValue(hatch.Handle.ToString(), out originalLoops)) originalLoops = CaptureLoops(hatch);
            bool changed = originalLoops.Any(loop => loop.Value.Cast<BulgeVertex>().Any(v =>
                Map(new Point3d(v.Vertex.X, v.Vertex.Y, 0)).DistanceTo(new Point3d(v.Vertex.X, v.Vertex.Y, 0)) > 0.001));
            if (!changed) return;
            if (hatch.PatternName == "ANSI31")
            {
                var db = hatch.Database;
                var tx = db.TransactionManager.TopTransaction;
                var pattern = hatch.GetPatternDefinitionAt(0);
                double pitch = Math.Sqrt(pattern.OffsetX * pattern.OffsetX + pattern.OffsetY * pattern.OffsetY);
                var replacement = new Hatch();
                replacement.SetDatabaseDefaults(db);
                replacement.SetPropertiesFrom(hatch);
                var model = (BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                model.AppendEntity(replacement);
                tx.AddNewlyCreatedDBObject(replacement, true);
                replacement.SetHatchPattern(hatch.PatternType, hatch.PatternName);
                var unit = replacement.GetPatternDefinitionAt(0);
                double unitPitch = Math.Sqrt(unit.OffsetX * unit.OffsetX + unit.OffsetY * unit.OffsetY);
                replacement.PatternScale = pitch / unitPitch;
                replacement.PatternAngle = hatch.PatternAngle;
                replacement.Origin = hatch.Origin;
                replacement.Associative = true;
                replacement.AppendLoop(HatchLoopTypes.External, new ObjectIdCollection { hatchOutlines[hatch.Handle.ToString()] });
                replacement.EvaluateHatch(true);
                replacement.CreateExtensionDictionary();
                var dictionary = (DBDictionary)tx.GetObject(replacement.ExtensionDictionary, OpenMode.ForWrite);
                var source = new Xrecord { Data = new ResultBuffer(new TypedValue(1, hatch.Handle.ToString())) };
                dictionary.SetAt("FSM_TEMPLATE_SOURCE", source);
                tx.AddNewlyCreatedDBObject(source, true);
                hatchReplacements.Add(hatch.ObjectId, replacement.ObjectId);
                hatch.Erase();
                return;
            }
            var loops = new List<KeyValuePair<HatchLoopTypes, BulgeVertexCollection>>();
            foreach (var loop in originalLoops)
            {
                var vertices = new BulgeVertexCollection();
                foreach (BulgeVertex vertex in loop.Value)
                {
                    var mapped = Map(new Point3d(vertex.Vertex.X, vertex.Vertex.Y, 0));
                    vertices.Add(new BulgeVertex(new Point2d(mapped.X, mapped.Y), vertex.Bulge));
                }
                loops.Add(new KeyValuePair<HatchLoopTypes, BulgeVertexCollection>(loop.Key, vertices));
            }
            hatch.Associative = false;
            while (hatch.NumberOfLoops > 0) hatch.RemoveLoopAt(0);
            foreach (var loop in loops)
            {
                var vertices = new Point2dCollection();
                var bulges = new DoubleCollection();
                int count = loop.Value.Count;
                if (count > 1 && loop.Value[0].Vertex.GetDistanceTo(loop.Value[count - 1].Vertex) < 0.001) count--;
                for (int i = 0; i < count; i++) { vertices.Add(loop.Value[i].Vertex); bulges.Add(loop.Value[i].Bulge); }
                hatch.AppendLoop(loop.Key & HatchLoopTypes.External, vertices, bulges);
            }
            hatch.EvaluateHatch(true);
            return;
        }
        throw new InvalidOperationException("Unsupported template entity " + entity.GetType().Name + " #" + entity.Handle);
    }
    [CommandMethod("FSMDETAILCENTER")]
    public static void Center() { Run(0); }
    [CommandMethod("FSMDETAILEDGE")]
    public static void Edge() { Run(1); }
    static void Run(int index)
    {
        try { Generate(index); }
        catch (System.Exception error)
        {
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.DocumentManager.MdiActiveDocument.Database.Filename), "generation-error.txt"), error.ToString());
        }
    }
    [CommandMethod("FSMDETAILREFRESH")]
    public static void Refresh()
    {
        try { RefreshCore(); }
        catch (System.Exception error)
        {
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.DocumentManager.MdiActiveDocument.Database.Filename), "refresh-error.txt"), error.ToString());
        }
    }
    static void RefreshCore()
    {
        var database = Application.DocumentManager.MdiActiveDocument.Database;
        var values = new List<string>();
        using (var tx = database.TransactionManager.StartTransaction())
        {
            var model = (BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(database), OpenMode.ForRead);
            foreach (ObjectId id in model)
                foreach (var obj in WithAttributes((Entity)tx.GetObject(id, OpenMode.ForRead), tx))
                    if (obj.HasFields)
                    {
                        var field = (Field)tx.GetObject(obj.GetField(), OpenMode.ForWrite);
                        field.SetFieldCode(field.GetFieldCode(FieldCodeFlags.AddMarkers));
                        field.Evaluate((int)FieldEvaluationContext.Demand, database);
                        if (field.EvaluationStatus.Status != FieldEvaluationStatus.Success)
                            throw new InvalidOperationException("FIELD failed after reopening #" + obj.Handle);
                        values.Add(obj.Handle + " value=" + field.Value + " status=" + field.EvaluationStatus.Status);
                    }
            tx.Commit();
        }
        string output = Path.ChangeExtension(database.Filename, ".refreshed.dwg");
        FitView(database);
        database.SaveAs(output, DwgVersion.AC1032);
        File.WriteAllLines(Path.ChangeExtension(output, ".validation.txt"), values, Encoding.UTF8);
    }
    static void FitView(Database database)
    {
        var bounds = new Extents3d();
        using (var tx = database.TransactionManager.StartOpenCloseTransaction())
        {
            var model = (BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(database), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                var entity = (Entity)tx.GetObject(id, OpenMode.ForRead);
                try { bounds.AddExtents(entity.GeometricExtents); } catch { }
            }
        }
        var editor = Application.DocumentManager.MdiActiveDocument.Editor;
        using (var view = editor.GetCurrentView())
        {
            view.CenterPoint = new Point2d((bounds.MinPoint.X + bounds.MaxPoint.X) / 2, (bounds.MinPoint.Y + bounds.MaxPoint.Y) / 2);
            view.Target = Point3d.Origin;
            view.Width = (bounds.MaxPoint.X - bounds.MinPoint.X) * 1.15;
            view.Height = (bounds.MaxPoint.Y - bounds.MinPoint.Y) * 1.15;
            editor.SetCurrentView(view);
        }
    }
    static List<Polyline> DotSources(HashSet<ObjectId> retained, Transaction tx)
    {
        double sourceBase = SourceTop - DrawingFactor * SourceHeight;
        return retained.Select(id => tx.GetObject(id, OpenMode.ForRead) as Polyline)
            .Where(p => p != null && p.Closed && Enumerable.Range(0, p.NumberOfVertices).Any(i => Math.Abs(p.GetBulgeAt(i)) > 0.001))
            .Where(p => p.GeometricExtents.MaxPoint.DistanceTo(p.GeometricExtents.MinPoint) < 200 &&
                p.GeometricExtents.MinPoint.Y > sourceBase && p.GeometricExtents.MaxPoint.Y < sourceBase + 400).ToList();
    }
    static int PlaceDots(Database db, Transaction tx, HashSet<ObjectId> retained, Polyline prototype)
    {
        var outline = (Polyline)tx.GetObject(Resolve(db, input.OutlineHandle), OpenMode.ForRead);
        var bounds = outline.GeometricExtents;
        var original = prototype.GeometricExtents;
        var center = original.MinPoint + (original.MaxPoint - original.MinPoint) * 0.5;
        double y = MapGeometry(center).Y;
        var widthTag = (BlockReference)tx.GetObject(Resolve(db, input.Eccentric ? "7B25" : "7840"), OpenMode.ForRead);
        var quantity = widthTag.AttributeCollection.Cast<ObjectId>().Select(id => (AttributeReference)tx.GetObject(id, OpenMode.ForRead)).Single(a => a.Tag == "SL");
        var quantityField = (Field)tx.GetObject(quantity.GetField(), OpenMode.ForWrite);
        quantityField.SetFieldCode(quantityField.GetFieldCode(FieldCodeFlags.AddMarkers).Replace("/150", "/" + input.Spacing.ToString("0.########", CultureInfo.InvariantCulture)));
        quantityField.Evaluate((int)FieldEvaluationContext.Demand, db);
        int count = Convert.ToInt32(Convert.ToDouble(quantityField.Value, CultureInfo.InvariantCulture));
        if (count < 1 || count > 2000) throw new InvalidOperationException("Invalid dot count from the original steel-tag FIELD.");
        var model = (BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
        double step = (bounds.MaxPoint.X - bounds.MinPoint.X) / count;
        for (int i = 0; i < count; i++)
        {
            var dot = (Polyline)prototype.Clone();
            dot.TransformBy(Matrix3d.Displacement(new Point3d(bounds.MinPoint.X + step * (i + 0.5), y, center.Z) - center));
            model.AppendEntity(dot);
            tx.AddNewlyCreatedDBObject(dot, true);
            retained.Add(dot.ObjectId);
        }
        return count;
    }
    static void Generate(int index)
    {
        var database = Application.DocumentManager.MdiActiveDocument.Database;
        string run = Path.GetDirectoryName(database.Filename);
        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        input = serializer.Deserialize<Input[]>(File.ReadAllText(Path.Combine(run, "inputs.json")))[index];
        if(!string.IsNullOrEmpty(input.Kind)){GenerateBeam(database,run);return;}
        if (input.Width < SourceBeam || input.Height <= input.Root || input.Edge <= 0 || input.Root <= input.Edge || input.Quantity <= 0 || input.Length <= 0 || input.UpperDrop <= 100 || input.LowerDrop <= 0 || input.Spacing <= 0 || input.Width / input.Spacing > 2000)
            throw new InvalidOperationException("Dimensions outside prototype range.");
        var report = new List<string>();
        using (var tx = database.TransactionManager.StartTransaction())
        {
            var retained = new HashSet<ObjectId>(input.Handles.Select(h => Resolve(database, h)));
            var queue = new Queue<ObjectId>(retained);
            while (queue.Count > 0)
            {
                var entity = (Entity)tx.GetObject(queue.Dequeue(), OpenMode.ForRead);
                foreach (var obj in WithAttributes(entity, tx))
                    foreach (ObjectId fieldReference in References(obj, tx))
                    {
                        ObjectId reference = fieldReference;
                        var target = tx.GetObject(reference, OpenMode.ForRead);
                        if (target is AttributeReference) reference = target.OwnerId;
                        if (retained.Add(reference)) queue.Enqueue(reference);
                    }
            }
            var model = (BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(database), OpenMode.ForRead);
            hatchBoundaries.Clear();
            hatchOutlines.Clear();
            hatchReplacements.Clear();
            foreach (ObjectId id in retained)
            {
                var hatch = tx.GetObject(id, OpenMode.ForRead) as Hatch;
                if (hatch != null)
                {
                    hatchBoundaries.Add(hatch.Handle.ToString(), CaptureLoops(hatch));
                    var bounds = hatch.GeometricExtents;
                    var outline = retained.Select(candidate => tx.GetObject(candidate, OpenMode.ForRead) as Polyline)
                        .First(p => p != null && p.GeometricExtents.MinPoint.DistanceTo(bounds.MinPoint) < 0.01 && p.GeometricExtents.MaxPoint.DistanceTo(bounds.MaxPoint) < 0.01);
                    hatchOutlines.Add(hatch.Handle.ToString(), outline.ObjectId);
                }
            }
            var oldDots = DotSources(retained, tx);
            if (oldDots.Count == 0) throw new InvalidOperationException("No calibrated transverse bar dots in template.");
            using (var dotPrototype = (Polyline)oldDots[0].Clone())
            {
            foreach (var dot in oldDots) retained.Remove(dot.ObjectId);
            foreach (ObjectId id in model)
            {
                var entity = (Entity)tx.GetObject(id, OpenMode.ForWrite);
                if (!retained.Contains(id)) { entity.Erase(); continue; }
                if (!(entity is Hatch)) Move(entity);
            }
            int dotCount = PlaceDots(database, tx, retained, dotPrototype);ApplySteelAndNote(database,tx,retained);
            report.Add("Transverse dots=" + dotCount + "; spacing limit=" + input.Spacing);
            var title = (BlockReference)tx.GetObject(Resolve(database, input.TitleHandle), OpenMode.ForRead);
            title.UpgradeOpen();
            foreach (ObjectId id in title.AttributeCollection)
            {
                var attribute = (AttributeReference)tx.GetObject(id, OpenMode.ForWrite);
                if (attribute.Tag == "TCK") attribute.TextString = input.Code;
                if (attribute.Tag == "CD") attribute.TextString = input.Length.ToString("0.###", CultureInfo.InvariantCulture);
                if (attribute.Tag == "SL") attribute.TextString = input.Quantity.ToString("0", CultureInfo.InvariantCulture);
            }
            foreach (ObjectId id in retained)
            {
                var entity = (Entity)tx.GetObject(id, OpenMode.ForRead);
                var block = entity as BlockReference;
                if (block != null)
                    foreach (ObjectId aid in block.AttributeCollection)
                    {
                        var attribute = (AttributeReference)tx.GetObject(aid, OpenMode.ForWrite);
                        if (attribute.Tag == "COS_CD")
                        {
                            string datum = (input.Top / 1000).ToString("0.00", CultureInfo.InvariantCulture);
                            if (!attribute.HasFields) attribute.TextString = "%%p" + datum;
                            else
                            {
                                var datumField = (Field)tx.GetObject(attribute.GetField(), OpenMode.ForWrite);
                                var code = datumField.GetFieldCode(FieldCodeFlags.AddMarkers);
                                if (code.StartsWith("%<\\AcExpr (0-", StringComparison.Ordinal))
                                    datumField.SetFieldCode(code.Replace("%<\\AcExpr (0-", "%<\\AcExpr (" + datum + "-"));
                            }
                        }
                        if (attribute.Tag == "THEPDAI" && attribute.TextString == "A150") attribute.TextString = "A" + input.Spacing.ToString("0.###", CultureInfo.InvariantCulture);
                    }
                var hatch = entity as Hatch;
                if (hatch != null)
                {
                    hatch.UpgradeOpen();
                    Move(hatch);
                }
                foreach (var obj in WithAttributes(entity, tx))
                    if (obj.HasFields)
                    {
                        var field = (Field)tx.GetObject(obj.GetField(), OpenMode.ForWrite);
                        field.SetFieldCode(field.GetFieldCode(FieldCodeFlags.AddMarkers).Replace("/150", "/" + input.Spacing.ToString("0.########", CultureInfo.InvariantCulture)));
                        field.Evaluate();
                    }
            }
            foreach (var replacement in hatchReplacements) { retained.Remove(replacement.Key); retained.Add(replacement.Value); }
            // Nested object-property fields cache values independently. Evaluate the complete
            // retained graph after all inputs have changed, then refresh dependent field values.
            for (int pass = 0; pass < 3; pass++)
                foreach (ObjectId id in retained)
                    foreach (var obj in WithAttributes((Entity)tx.GetObject(id, OpenMode.ForRead), tx))
                        if (obj.HasFields)
                        {
                            var field = (Field)tx.GetObject(obj.GetField(), OpenMode.ForWrite);
                            field.SetFieldCode(field.GetFieldCode(FieldCodeFlags.AddMarkers));
                            field.Evaluate((int)FieldEvaluationContext.Demand, database);
                            if (field.EvaluationStatus.Status != FieldEvaluationStatus.Success)
                                throw new InvalidOperationException("FIELD evaluation failed #" + obj.Handle);
                            ((Entity)obj).RecordGraphicsModified(true);
                            if (pass == 2) report.Add(obj.Handle + " value=" + field.Value + " status=" + field.EvaluationStatus.Status);
                        }
            var outline = (Polyline)tx.GetObject(Resolve(database, input.OutlineHandle), OpenMode.ForRead);
            var points = Enumerable.Range(0, outline.NumberOfVertices).Select(outline.GetPoint3dAt).ToArray();
            double width = (points.Max(p => p.X) - points.Min(p => p.X)) / DrawingFactor;
            double height = (points.Max(p => p.Y) - points.Min(p => p.Y)) / DrawingFactor;
            report.Insert(0, "Measured width=" + width + "; height=" + height + "; retained=" + retained.Count);
            if (Math.Abs(width - input.Width) > 0.01 || Math.Abs(height - input.Height) > 0.01)
                throw new InvalidOperationException("Generated outline does not match input dimensions.");
            tx.Commit();
            }
        }
        string output = Path.Combine(run, input.Name + ".dwg");
        database.SaveAs(output, DwgVersion.AC1032);
        File.WriteAllLines(Path.Combine(run, input.Name + "-fields.txt"), report, Encoding.UTF8);
    }
}
