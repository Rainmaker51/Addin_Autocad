using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BeamSlab
{
    internal static partial class Drawing
    {
        const string Key = "BEAM_SLAB_PLANS_V1";
        internal static Point XY(Point3d p) => new Point(p.X, p.Y);
        static Point3d At(Point p) => new Point3d(p.X, p.Y, 0);

        internal static List<Plan> Load(Database db, Transaction tx)
        {
            var dictionary = (DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (!dictionary.Contains(Key)) return new List<Plan>();
            var node = (Xrecord)tx.GetObject(dictionary.GetAt(Key), OpenMode.ForRead);
            using (var data = node.Data)
            {var plans=JsonConvert.DeserializeObject<List<Plan>>(string.Concat(data.AsArray().Select(x => (string)x.Value))) ?? new List<Plan>();foreach(var plan in plans)BeamClassification.Consolidate(plan);return plans;}
        }

        internal static void Save(Database db, Transaction tx, Plan plan)
        {
            BeamClassification.Consolidate(plan);
            var plans = Load(db, tx);
            var old = plans.FirstOrDefault(x => x.Id == plan.Id);
            if (old != null && old.Revision != plan.Revision)
                throw new InvalidOperationException("Mặt bằng đã thay đổi trong DWG. Đọc lại trước khi cập nhật.");
            var next = Plan.Copy(plan);
            next.Revision++;
            plans.RemoveAll(p => p.Id == plan.Id);
            plans.Add(next);
            Write(db, tx, plans);
            plan.Revision = next.Revision;
        }

        static void Write(Database db, Transaction tx, List<Plan> plans)
        {
            var dictionary = (DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            Xrecord record;
            if (!dictionary.Contains(Key))
            {
                dictionary.UpgradeOpen();
                record = new Xrecord();
                dictionary.SetAt(Key, record);
                tx.AddNewlyCreatedDBObject(record, true);
            }
            else record = (Xrecord)tx.GetObject(dictionary.GetAt(Key), OpenMode.ForWrite);
            var json = JsonConvert.SerializeObject(plans);
            using (var buffer = new ResultBuffer())
            {
                for (int i = 0; i < json.Length; i += 120)
                    buffer.Add(new TypedValue((int)DxfCode.Text, json.Substring(i, Math.Min(120, json.Length - i))));
                record.Data = buffer;
            }
        }

        internal static ObjectId Resolve(Database db, string handle)
        {
            return long.TryParse(handle, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value) &&
                db.TryGetObjectId(new Handle(value), out var id) && id.IsValid && !id.IsErased ? id : ObjectId.Null;
        }

        static string Hash(object value)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(value))));
        }

        static string Signature(BlockReference insert, Transaction tx,bool ignoreColor=false,bool legacy=false)
        {
            var definition = (BlockTableRecord)tx.GetObject(insert.BlockTableRecord, OpenMode.ForRead);
            var data = new List<object> { insert.Position, insert.Rotation, insert.ScaleFactors, definition.Name };
            foreach (ObjectId id in definition)
            {
                var entity = (Entity)tx.GetObject(id, OpenMode.ForRead);
                data.Add(new { id = id.Handle.ToString(), entity.Layer, color = ignoreColor?"":entity.Color.ToString(), entity.Linetype });
                if (entity is Line line) data.Add(new { line.StartPoint, line.EndPoint });
                if (entity is Arc arc) data.Add(new { arc.Center, arc.Radius, arc.StartAngle, arc.EndAngle });
                if (entity is DBText text) data.Add(new { text.TextString, text.Position, text.Height, text.Rotation });
                if (entity is Hatch hatch && legacy) data.Add(new {hatch.PatternName,hatch.PatternScale,hatch.PatternAngle,hatch.NumberOfLoops});
                else if(entity is Hatch detailed) data.Add(new { detailed.PatternName, detailed.PatternScale, detailed.PatternAngle, detailed.NumberOfLoops,
                    loops=Enumerable.Range(0,detailed.NumberOfLoops).Select(i=>
                    {
                        var loop=detailed.GetLoopAt(i);
                        return loop.IsPolyline?string.Join(";",loop.Polyline.Cast<BulgeVertex>().Select(v=>
                            v.Vertex.X.ToString("R",CultureInfo.InvariantCulture)+","+v.Vertex.Y.ToString("R",CultureInfo.InvariantCulture)+"|"+
                            v.Bulge.ToString("R",CultureInfo.InvariantCulture))):
                            loop.LoopType.ToString();
                    }).ToArray()});
                if(entity is Table table) data.Add(new {table.Position,table.Width,table.Height,
                    cells=Enumerable.Range(0,table.Rows.Count).Select(r=>Enumerable.Range(0,table.Columns.Count).Select(c=>table.Cells[r,c].TextString).ToArray()).ToArray()});
            }
            return Hash(data);
        }

        internal static List<Trace> Curves(Entity entity, Matrix3d transform, bool demandFlat = true)
        {
            Point Flat(Point3d p)
            {
                var v = p.TransformBy(transform);
                if (demandFlat && Math.Abs(v.Z) > .001) throw new InvalidOperationException("Hình phải nằm trên mặt phẳng WCS XY của Model.");
                return XY(v);
            }
            if (entity is Line line)
                return new List<Trace> { new Trace { A = Flat(line.StartPoint), B = Flat(line.EndPoint) } };

            var x = Vector3d.XAxis.TransformBy(transform);
            var y = Vector3d.YAxis.TransformBy(transform);
            var uniform = Math.Abs(x.Length - y.Length) < 1e-8 && Math.Abs(x.DotProduct(y)) < 1e-8;
            var mirror = Math.Sign(x.CrossProduct(y).Z);
            if(entity is Circle circle)
            {
                if(!uniform||Math.Abs(circle.Normal.Z)<.999999)throw new InvalidOperationException("Tiết diện cột tròn cần nằm phẳng và có tỷ lệ đều.");
                return Enumerable.Range(0,4).Select(i=>new Trace{A=Flat(circle.GetPointAtParameter(i*Math.PI/2)),B=Flat(circle.GetPointAtParameter((i+1)*Math.PI/2)),Bulge=mirror*Math.Sign(circle.Normal.Z)*Math.Tan(Math.PI/8)}).ToList();
            }
            if (entity is Arc arc)
            {
                if (!uniform || Math.Abs(arc.Normal.Z) < .999999)
                    throw new InvalidOperationException("Cung tuyến cần nằm phẳng và có tỷ lệ đều.");
                return new List<Trace> { new Trace { A = Flat(arc.StartPoint), B = Flat(arc.EndPoint),
                    Bulge = mirror * Math.Sign(arc.Normal.Z) * Math.Tan(arc.TotalAngle / 4) } };
            }
            if (entity is Polyline poly)
            {
                var result = new List<Trace>();
                for (int i = 0; i < poly.NumberOfVertices - (poly.Closed ? 0 : 1); i++)
                {
                    var bulge = poly.GetBulgeAt(i);
                    if (Math.Abs(bulge) > 1e-9 && (!uniform || Math.Abs(poly.Normal.Z) < .999999))
                        throw new InvalidOperationException("Đoạn cung cần nằm phẳng và có tỷ lệ đều.");
                    result.Add(new Trace { A = Flat(poly.GetPoint3dAt(i)), B = Flat(poly.GetPoint3dAt((i + 1) % poly.NumberOfVertices)),
                        Bulge = bulge * mirror * Math.Sign(poly.Normal.Z) });
                }
                return result;
            }
            return new List<Trace>();
        }

        internal static void ReadNested(Entity entity, Transaction tx, Matrix3d transform, string layer,
            List<(string Layer, Trace Curve)> result, int depth = 0)
        {
            if (depth > 16 || result.Count > 20000) throw new InvalidOperationException("Vùng chọn CAD quá lớn hoặc block lồng quá sâu.");
            layer = entity.Layer == "0" && layer != null ? layer : entity.Layer;
            if (entity is BlockReference reference)
            {
                var definition = (BlockTableRecord)tx.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                if (definition.IsFromExternalReference) throw new InvalidOperationException("Chọn block nội bộ, chưa hỗ trợ Xref.");
                foreach (ObjectId id in definition)
                    if (tx.GetObject(id, OpenMode.ForRead) is Entity child)
                        ReadNested(child, tx, transform * reference.BlockTransform, layer, result, depth + 1);
                return;
            }
            if(entity is Polyline2d old)
            {
                var vertices=old.Cast<ObjectId>().Select(id=>(Vertex2d)tx.GetObject(id,OpenMode.ForRead)).ToArray();
                using(var converted=new Polyline())
                {
                    for(int i=0;i<vertices.Length;i++)converted.AddVertexAt(i,new Point2d(vertices[i].Position.X,vertices[i].Position.Y),vertices[i].Bulge,0,0);
                    converted.Closed=old.Closed;converted.Elevation=old.Elevation;
                    result.AddRange(Curves(converted,transform).Select(t=>(layer,t)));
                }
                return;
            }
            try
            {
                result.AddRange(Curves(entity, transform).Where(t => t.Length > PlanGeometry.Tolerance).Select(t => (layer, t)));
            }
            catch (InvalidOperationException) { /* Scan can include unrelated non-planar CAD geometry. */ }
        }

        internal static Entity Curve(Trace trace)
        {
            if (!trace.IsArc) return new Line(At(trace.A), At(trace.B));
            var a = (trace.Bulge > 0 ? trace.A : trace.B) - trace.Center;
            var angle = Math.Atan2(a.Y, a.X);
            return new Arc(At(trace.Center), trace.Radius, angle, angle + Math.Abs(trace.Sweep));
        }

        static string HatchRole(ZoneKind kind) => kind == ZoneKind.Lowered ? "lowered" :
            kind == ZoneKind.AtBeamBottom ? "at-bottom" : kind == ZoneKind.Opening ? "opening-hatch" : null;

        internal static void Validate(Plan plan)
        {
            bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
            if (!Finite(plan.Top) || !Finite(plan.SlabDepth) || plan.SlabDepth <= 0 || !Finite(plan.Scale) || plan.Scale<1)
                throw new InvalidOperationException("Kiểm tra cốt mặt trên và chiều dày mặc định.");
            if (plan.Zones.Any(x => x.Depth.HasValue && (!Finite(x.Depth.Value) || x.Depth <= 0) || x.Top.HasValue && !Finite(x.Top.Value)))
                throw new InvalidOperationException("Có ô sàn có cốt hoặc chiều dày không hợp lệ.");
            if (plan.Zones.Any(x => x.NeedsReview))
                throw new InvalidOperationException("Có vùng sàn khác thông số vừa nhập. Xác nhận các vùng trên preview trước khi áp dụng.");
            PlanGeometry.Scene(plan);
        }

        internal static void Apply(Database db, Transaction tx, Plan plan, bool restore = false, CadResources testResources = null)
        {
            var previous=HostApplicationServices.WorkingDatabase;
            try {HostApplicationServices.WorkingDatabase=db;ApplyCore(db,tx,plan,restore,testResources);}
            finally {HostApplicationServices.WorkingDatabase=previous;}
        }

        internal static string[] RequiredResources(Plan plan, IEnumerable<PlanGeometry.Edge> edges)
        {
            var hatches = plan.Zones.Concat(plan.Openings).Where(z => plan.ShowHatches && HatchRole(z.Kind) != null).ToArray();
            return edges.Select(x => x.Role).Concat(new[] { "label", "text" }).Concat(hatches.Select(z => HatchRole(z.Kind)))
                // Beam clipping may remove every opening edge from Scene, but its hatch symbol still emits opening curves.
                .Concat(hatches.Any(z => z.Kind == ZoneKind.Opening) ? new[] { "opening" } : Array.Empty<string>())
                .Concat(plan.ShowCenters && plan.Beams.Count > 0 ? new[] { "centerline" } : Array.Empty<string>()).Distinct().ToArray();
        }
        internal static double HatchBoundaryArea(Hatch hatch)
        {
            var loops=new List<List<Trace>>();
            for(int i=0;i<hatch.NumberOfLoops;i++)
            {
                var loop=hatch.GetLoopAt(i);
                if(!loop.IsPolyline)throw new InvalidOperationException("Biên hatch xuất ra không phải polyline.");
                var vertices=loop.Polyline.Cast<BulgeVertex>().ToArray();var traces=new List<Trace>();
                for(int j=0;j<vertices.Length;j++){var a=vertices[j];var b=vertices[(j+1)%vertices.Length];traces.Add(new Trace{A=new Point(a.Vertex.X,a.Vertex.Y),B=new Point(b.Vertex.X,b.Vertex.Y),Bulge=a.Bulge});}
                loops.Add(traces);
            }
            return PlanGeometry.Path(loops).GetArea();
        }

        static void ApplyCore(Database db, Transaction tx, Plan plan, bool restore, CadResources testResources)
        {
            Validate(plan);
            var saved = Load(db, tx).FirstOrDefault(p => p.Id == plan.Id);
            if (saved != null && saved.Revision != plan.Revision) throw new InvalidOperationException("Mặt bằng đã thay đổi. Đọc lại DWG.");
            CheckOld(db, tx, saved, restore);
            VerifySources(db,tx,plan);
            var edges = PlanGeometry.Scene(plan);
            BeamClassification.Consolidate(plan);
            var hatches = plan.Zones.Concat(plan.Openings).Where(z => plan.ShowHatches && HatchRole(z.Kind) != null).ToArray();
            var required = RequiredResources(plan, edges);
            var assets = testResources ?? CadResources.Import(db, tx, required);
            foreach (var role in required)
            {
                var spec = CadResources.Roles.Single(r => r.Role == role);
                if (spec.Kind == "hatches" ? !assets.HatchParameters.ContainsKey(role) : !assets.Symbols.ContainsKey(role))
                    throw new InvalidOperationException("Thiếu " + spec.Label + ". Chọn và lưu lại trong Tài nguyên CAD trước khi áp dụng.");
            }
            var table = (BlockTable)tx.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var model = (BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            var oldId=saved==null?ObjectId.Null:Resolve(db,saved.Output);
            var block=oldId.IsNull?null:tx.GetObject(oldId,OpenMode.ForWrite) as BlockReference;
            var prior=saved==null?new List<OutputLink>():saved.Annotations.ToList();
            var retainedHatches=new Dictionary<string,Entity>();var suppressedHatches=new HashSet<string>();
            var ownedPresentationHandles=new HashSet<string>((saved?.PresentationLinks??new List<OutputLink>()).Select(l=>l.Handle));
            var presentation=new List<OutputLink>();var currentHatchKeys=new HashSet<string>(hatches.Select(z=>HatchKey(z,plan,assets)));
            plan.CoreEntityHandles=new List<string>();
            BlockTableRecord definition;
            var byBlockLayers=new HashSet<ObjectId>();
            if(block!=null)
            {
                definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForWrite);
                if(!definition.Name.StartsWith("BEAM_SLAB_"+plan.Id+"_"))throw new InvalidOperationException("Block không thuộc mặt bằng này.");
                var children=definition.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Entity>().ToArray();
                if(!restore&&saved!=null)
                {
                    var oldHatches=saved.PresentationLinks??new List<OutputLink>();
                    if(oldHatches.Count==0){var sourceHatches=children.OfType<Hatch>().ToArray();var zones=saved.Zones.Concat(saved.Openings).Where(z=>saved.ShowHatches&&HatchRole(z.Kind)!=null).ToArray();if(sourceHatches.Length==zones.Length)oldHatches=zones.Select((z,i)=>new OutputLink{Handle=sourceHatches[i].Handle.ToString(),Key=HatchKey(z,saved,assets),Kind="hatch"}).ToList();}
                    foreach(var link in oldHatches)ownedPresentationHandles.Add(link.Handle);
                    foreach(var link in oldHatches.Where(l=>currentHatchKeys.Contains(l.Key))){var hid=Resolve(db,link.Handle);if(hid.IsNull)suppressedHatches.Add(link.Key);else retainedHatches[link.Key]=(Entity)tx.GetObject(hid,OpenMode.ForWrite);}
                    foreach(var key in suppressedHatches)presentation.Add(new OutputLink{Key=key,Kind="hatch-deleted"});
                }
                if(prior.Count==0 && !restore && children.Any(e=>e is DBText || e is Table))
                {
                    var keys=new List<string>();
                    void LabelKeys(string owner)
                    {
                        keys.Add(owner);keys.AddRange(saved.ExtraLabels.Where(x=>x.Owner==owner).Select(x=>x.Id));
                    }
                    foreach(var group in saved.Beams.Where(saved.BeamLabelsVisible).GroupBy(b=>b.Group))LabelKeys(group.Key);
                    foreach(var zone in saved.Zones.Where(z=>saved.ShowSlabLabels))LabelKeys(zone.Id);
                    foreach(var zone in saved.Openings.Where(z=>saved.ShowOpeningLabels))LabelKeys(zone.Id);
                    var texts=children.OfType<DBText>().ToArray();
                    if(texts.Length!=keys.Count)throw new InvalidOperationException("Nhãn của bản cũ đã đổi số lượng. Dùng Khôi phục hình để chuyển dữ liệu.");
                    for(int i=0;i<texts.Length;i++)
                    {
                        var clone=(Entity)texts[i].GetTransformedCopy(block.BlockTransform);
                        model.AppendEntity(clone);tx.AddNewlyCreatedDBObject(clone,true);
                        prior.Add(new OutputLink{Handle=clone.Handle.ToString(),Key=keys[i],Kind="label"});
                    }
                    var tables=children.OfType<Table>().ToArray();
                    if(tables.Length>1)throw new InvalidOperationException("Bản cũ có nhiều bảng không xác định được liên kết.");
                    foreach(var original in tables)
                    {
                        var clone=(Entity)original.GetTransformedCopy(block.BlockTransform);
                        model.AppendEntity(clone);tx.AddNewlyCreatedDBObject(clone,true);
                        prior.Add(new OutputLink{Handle=clone.Handle.ToString(),Key="schedule",Kind="table"});
                    }
                }
                foreach(var group in children.GroupBy(e=>e.LayerId))
                    if(group.All(e=>e.ColorIndex==0))byBlockLayers.Add(group.Key);
                var kept=new HashSet<ObjectId>(retainedHatches.Values.Select(e=>e.ObjectId));
                var knownCore=new HashSet<string>(saved.CoreEntityHandles);var knownPresentation=new HashSet<string>((saved.PresentationLinks??new List<OutputLink>()).Select(l=>l.Handle));
                foreach(var e in children)
                {
                    bool extra=!restore&&saved.CriticalSignature!=null&&!knownCore.Contains(e.Handle.ToString())&&!ownedPresentationHandles.Contains(e.Handle.ToString())&&(saved.Annotations.Count>0||!(e is DBText||e is Table));
                    if(kept.Contains(e.ObjectId)||extra){e.UpgradeOpen();e.TransformBy(Matrix3d.Displacement(new Vector3d(saved.Anchor.X-plan.Anchor.X,saved.Anchor.Y-plan.Anchor.Y,0)));continue;}
                    e.UpgradeOpen();e.Erase();
                }
                block.Position=At(plan.Placement+ (plan.Anchor-new Point()));
            }
            else
            {
                definition = new BlockTableRecord { Name = "BEAM_SLAB_" + plan.Id + "_" + Plan.NewId().Substring(0, 8) };
                table.Add(definition);tx.AddNewlyCreatedDBObject(definition,true);
                block=new BlockReference(At(plan.Placement+(plan.Anchor-new Point())),definition.ObjectId);
                model.AppendEntity(block);tx.AddNewlyCreatedDBObject(block,true);
            }
            if(restore){block.Visible=true;block.LayerId=db.LayerZero;block.Rotation=0;block.ScaleFactors=new Scale3d(1);}
            var next=new List<OutputLink>();
            void Put(Entity e, string layer,string key=null)
            {
                e.SetDatabaseDefaults(db);
                e.LayerId = assets.Symbols[layer];
                bool annotation=e is DBText || e is Table;
                if(annotation)
                {
                    var id=Resolve(db,prior.FirstOrDefault(o=>o.Key==key)?.Handle);
                    if(!id.IsNull && !restore)
                    {
                        var old=tx.GetObject(id,OpenMode.ForRead) as Entity;
                        if(old==null || old.GetType()!=e.GetType())throw new InvalidOperationException("Đối tượng liên kết đã đổi loại: "+key);
                        if(e is DBText text && old is DBText original)
                        {
                            text.Rotation=original.Rotation;text.WidthFactor=original.WidthFactor;
                            text.LayerId=original.LayerId;text.TextStyleId=original.TextStyleId;text.Color=original.Color;
                        }
                    }
                    model.AppendEntity(e);
                    next.Add(new OutputLink{Handle=e.Handle.ToString(),Key=key,Kind=e is Table?"table":"label"});
                }
                else
                {
                    if(!restore && byBlockLayers.Contains(e.LayerId))e.ColorIndex=0;
                    if(!(e is Hatch))e.TransformBy(Matrix3d.Displacement(new Vector3d(-plan.Anchor.X,-plan.Anchor.Y,0)));
                    definition.AppendEntity(e);
                    if(e is Curve)plan.CoreEntityHandles.Add(e.Handle.ToString());
                }
                tx.AddNewlyCreatedDBObject(e, true);
            }
            foreach (var e in edges) Put(Curve(e.Curve), e.Role);
            if(plan.ShowCenters) foreach(var b in plan.Beams) Put(Curve(b.Route.Offset(b.Shift)),"centerline");

            foreach (var zone in hatches)
            {
                var hatchKey=HatchKey(zone,plan,assets);
                var boundaries=PlanGeometry.HatchBoundaries(zone,plan);
                var hatchLoops=boundaries.Select(b=>b.Loop).ToList();
                if(hatchLoops.Count==0)continue;
                if(zone.Kind==ZoneKind.Opening)foreach(var trace in hatchLoops.SelectMany(l=>l))
                {var outline=Curve(trace);Put(outline,"opening");plan.CoreEntityHandles.Remove(outline.Handle.ToString());presentation.Add(new OutputLink{Handle=outline.Handle.ToString(),Key=zone.Id+"/symbol",Kind="opening-symbol"});}
                if(!restore&&retainedHatches.TryGetValue(hatchKey,out var retained)){presentation.Add(new OutputLink{Handle=retained.Handle.ToString(),Key=hatchKey,Kind="hatch"});continue;}
                if(!restore&&suppressedHatches.Contains(hatchKey))continue;
                var values = assets.HatchParameters[HatchRole(zone.Kind)];
                var layerName = (string)values["layer"];
                var layers = (LayerTable)tx.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (!string.IsNullOrEmpty(layerName) && !layers.Has(layerName))
                    throw new InvalidOperationException("Thiếu layer được khai báo trong mẫu hatch: " + layerName);
                var hatch = new Hatch();
                Put(hatch, "label");
                if (!string.IsNullOrEmpty(layerName)) hatch.LayerId = layers[layerName];
                var type = (HatchPatternType)Enum.Parse(typeof(HatchPatternType), (string)values["type"] ?? "PreDefined", true);
                hatch.SetHatchPattern(type, (string)values["pattern"]);
                hatch.PatternScale = (double?)values["scale"]??1;
                if(hatch.PatternScale<=0)throw new InvalidOperationException("Tỷ lệ hatch phải lớn hơn 0: "+zone.Code);
                hatch.HatchStyle=HatchStyle.Normal;
                hatch.PatternAngle = (double?)values["angle"] ?? 0;
                if (type == HatchPatternType.UserDefined)
                {
                    hatch.PatternSpace = (double?)values["spacing"] ?? 1;
                    hatch.PatternDouble = (bool?)values["doublePattern"] ?? false;
                }
                if (values["rgb"] is JArray rgb && rgb.Count == 3) hatch.Color = Color.FromRgb((byte)rgb[0], (byte)rgb[1], (byte)rgb[2]);
                else if (values["color"] != null) hatch.Color = Color.FromColorIndex(ColorMethod.ByAci, (short)values["color"]);
                for (int i = 0; i < hatchLoops.Count; i++)
                {
                    var points = new Point2dCollection();
                    var bulges = new DoubleCollection();
                    foreach (var trace in hatchLoops[i])
                    {
                        points.Add(new Point2d(trace.A.X, trace.A.Y));
                        bulges.Add(trace.Bulge);
                    }
                    hatch.AppendLoop(boundaries[i].Outer ? HatchLoopTypes.Outermost : HatchLoopTypes.Default, points, bulges);
                }
                hatch.EvaluateHatch(true);
                double expected=PlanGeometry.Path(hatchLoops).GetArea();
                double actual=HatchBoundaryArea(hatch);
                if(expected<=PlanGeometry.Tolerance || Math.Abs(actual-expected)>Math.Max(1,expected*.0001))
                    throw new InvalidOperationException("Hatch không khớp phạm vi ô "+zone.Code+". Kiểm tra biên kín và lỗ mở.");
                hatch.TransformBy(Matrix3d.Displacement(new Vector3d(-plan.Anchor.X,-plan.Anchor.Y,0)));
                presentation.Add(new OutputLink{Handle=hatch.Handle.ToString(),Key=hatchKey,Kind="hatch"});
            }

            void Text(string key, string caption, Point natural)
            {
                void PutLabel(string labelKey,Point at)
                {
                    var label = new DBText();
                    Put(label, "label",labelKey);
                    var previous=prior.FirstOrDefault(o=>o.Key==labelKey);
                    var previousId=Resolve(db,previous?.Handle);
                    var original=previousId.IsNull?null:tx.GetObject(previousId,OpenMode.ForRead) as DBText;
                    if(original!=null&&saved!=null&&plan.Beams.Any(b=>b.Group==labelKey))
                    {var position=XY(original.Position)-(saved.Placement-new Point());if(BeamClassification.LabelPosition(plan,labelKey,position)!=position)at=BeamClassification.LabelPoint(plan,labelKey);}
                    label.TextStyleId = assets.Symbols["text"];
                    bool relabeled=plan.Labels.TryGetValue(labelKey,out var desired) &&
                        (saved==null || !saved.Labels.TryGetValue(labelKey,out var before) || desired!=before);
                    var currentRepeat=plan.ExtraLabels.FirstOrDefault(x=>x.Id==labelKey);
                    var savedRepeat=saved?.ExtraLabels.FirstOrDefault(x=>x.Id==labelKey);
                    relabeled |= currentRepeat!=null && savedRepeat!=null && currentRepeat.Position!=savedRepeat.Position;
                    if(original!=null&&saved!=null&&plan.Beams.Any(b=>b.Group==labelKey)){var pos=XY(original.Position)-(saved.Placement-new Point());relabeled|=BeamClassification.LabelPosition(plan,labelKey,pos)!=pos;}
                    if(original!=null && !restore && !relabeled)
                    {
                        label.Position=original.Position+new Vector3d(plan.Placement.X-saved.Placement.X,plan.Placement.Y-saved.Placement.Y,0);
                        label.Height=Math.Abs(plan.Scale-saved.Scale)<1e-8?original.Height:2.5*plan.Scale;
                        label.TextStyleId=original.TextStyleId;
                    }
                    else {label.Position=At(at+(plan.Placement-new Point()));label.Height=2.5*plan.Scale;}
                    label.TextString = caption;
                }
                PutLabel(key,plan.Labels.TryGetValue(key, out var p) ? p : natural);
                foreach (var repeat in plan.ExtraLabels.Where(x => x.Owner == key)) PutLabel(repeat.Id,repeat.Position);
            }
            foreach (var b in plan.Beams.Where(plan.BeamLabelsVisible).GroupBy(x => x.Group))
            {
                var first = b.First();
                Text(first.Group, plan.BeamCaption(first.Group), BeamClassification.LabelPoint(plan,first.Group));
            }
            foreach (var z in plan.Zones.Where(x=>plan.ShowSlabLabels))
                Text(z.Id, plan.SlabCaption(z), PlanGeometry.LabelPoint(z));
            foreach (var z in plan.Openings.Where(x=>plan.ShowOpeningLabels)) Text(z.Id, z.Code ?? "Ô CHỜ THANG", PlanGeometry.LabelPoint(z));
            if(plan.ShowTable)
            {
                var rows=plan.Beams.GroupBy(b=>b.Group).Select(g=>new[]{g.First().Code,"Dầm",plan.BeamCaption(g.Key)})
                    .Concat(plan.Zones.Select(z=>new[]{z.Code,"Sàn",plan.SlabCaption(z)})).ToArray();
                var schedule=new Table();
                Put(schedule,"label","schedule");
                schedule.SetSize(rows.Length+2,3);
                schedule.SetRowHeight(8*plan.Scale);
                schedule.SetColumnWidth(75*plan.Scale);
                var bounds=PlanGeometry.Path(plan.AllBorders).Bounds;
                var oldTableId=Resolve(db,prior.FirstOrDefault(o=>o.Key=="schedule")?.Handle);
                var oldTable=oldTableId.IsNull?null:tx.GetObject(oldTableId,OpenMode.ForRead) as Table;
                schedule.Position=oldTable!=null && !restore?oldTable.Position+
                    new Vector3d(plan.Placement.X-saved.Placement.X,plan.Placement.Y-saved.Placement.Y,0):
                    new Point3d((bounds.IsEmpty?1000:bounds.Right+1000)+plan.Placement.X,(bounds.IsEmpty?0:bounds.Bottom)+plan.Placement.Y,0);
                schedule.Cells[0,0].TextString="THỐNG KÊ DẦM SÀN · "+plan.Name;
                for(int c=0;c<3;c++)schedule.Cells[1,c].TextString=new[]{"Mã","Nhóm","Thông số"}[c];
                for(int r=0;r<rows.Length;r++)
                    for(int c=0;c<3;c++)schedule.Cells[r+2,c].TextString=rows[r][c];
                for(int r=0;r<schedule.Rows.Count;r++)
                    for(int c=0;c<3;c++){schedule.Cells[r,c].TextHeight=2.5*plan.Scale;schedule.Cells[r,c].TextStyleId=assets.Symbols["text"];}
                schedule.GenerateLayout();
            }
            foreach(var link in prior)
            {
                var id=Resolve(db,link.Handle);
                if(id.IsNull)continue;
                var e=tx.GetObject(id,OpenMode.ForWrite) as Entity;
                if(e?.OwnerId!=model.ObjectId)throw new InvalidOperationException("Đối tượng liên kết đổi không gian.");
                e.Erase();
            }
            plan.Annotations=next;
            plan.Output = block.Handle.ToString();
            plan.OutputSignature = Signature(block, tx);
            plan.GeometrySignature=Signature(block,tx,true);
            plan.PresentationLinks=presentation;plan.CriticalSignature=Critical(block,tx,plan);
            foreach(ObjectId reference in definition.GetBlockReferenceIds(true,false))
                if(!reference.IsErased)((BlockReference)tx.GetObject(reference,OpenMode.ForWrite)).RecordGraphicsModified(true);
            assets.Snapshot?.VerifyUnchanged();
            Save(db, tx, plan);
        }

        static void CheckOld(Database db, Transaction tx, Plan plan, bool restore)
        {
            if (plan?.Output == null || restore) return;
            var id = Resolve(db, plan.Output);
            if (id.IsNull || !(tx.GetObject(id, OpenMode.ForRead) is BlockReference block))
                throw new InvalidOperationException("Hình mặt bằng đã đổi trong CAD. Dùng Khôi phục hoặc đọc lại trước khi áp dụng.");
            if(plan.CriticalSignature==null)
            {
                if(XY(block.Position)!=plan.Placement+(plan.Anchor-new System.Windows.Point())||Math.Abs(block.Rotation)>.000001||Math.Abs(block.ScaleFactors.X-1)>.000001||Math.Abs(block.ScaleFactors.Y-1)>.000001)throw new InvalidOperationException("Block mặt bằng đã di chuyển/đổi tỷ lệ; kết nối lại trước khi áp dụng.");
                InferCore(db,tx,block,plan);
            }
            if(Critical(block,tx,plan)!=plan.CriticalSignature)throw new InvalidOperationException("Hình học cốt lõi đã đổi; dùng Khôi phục hình từ preview.");
        }

        static bool MatchesSignature(BlockReference block,Transaction tx,Plan plan) =>
            plan.CriticalSignature!=null&&Critical(block,tx,plan)==plan.CriticalSignature ||
            Signature(block,tx)==plan.OutputSignature ||
            plan.GeometrySignature!=null && Signature(block,tx,true)==plan.GeometrySignature ||
            plan.Annotations.Count==0 && (Signature(block,tx,false,true)==plan.OutputSignature ||
                plan.GeometrySignature!=null && Signature(block,tx,true,true)==plan.GeometrySignature);

        static void EraseOld(Database db, Transaction tx, Plan plan)
        {
            foreach(var annotation in plan.Annotations)
            {
                var aid=Resolve(db,annotation.Handle);
                if(!aid.IsNull)
                {
                    var e=tx.GetObject(aid,OpenMode.ForWrite) as Entity;
                    if(e?.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(db))throw new InvalidOperationException("Nhãn/bảng đã đổi không gian.");
                    e.Erase();
                }
            }
            var id = Resolve(db, plan.Output);
            if (id.IsNull || !(tx.GetObject(id, OpenMode.ForWrite) is BlockReference b)) return;
            var definition = (BlockTableRecord)tx.GetObject(b.BlockTableRecord, OpenMode.ForWrite);
            if (!definition.Name.StartsWith("BEAM_SLAB_" + plan.Id + "_", StringComparison.Ordinal))
                throw new InvalidOperationException("Block không thuộc mặt bằng đang mở.");
            b.Erase();
            if (definition.GetBlockReferenceIds(true, true).Count == 0) definition.Erase();
        }

        internal static void Delete(Database db, Transaction tx, Plan plan)
        {
            var plans = Load(db, tx);
            var current = plans.FirstOrDefault(p => p.Id == plan.Id);
            if (current != null && current.Revision != plan.Revision) throw new InvalidOperationException("Mặt bằng đã thay đổi. Đọc lại DWG.");
            if (current != null) EraseOld(db, tx, current);
            Write(db, tx, plans.Where(x => x.Id != plan.Id).ToList());
        }
    }
}
