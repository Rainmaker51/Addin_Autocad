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
                return JsonConvert.DeserializeObject<List<Plan>>(string.Concat(data.AsArray().Select(x => (string)x.Value))) ?? new List<Plan>();
        }

        internal static void Save(Database db, Transaction tx, Plan plan)
        {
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

        static void ApplyCore(Database db, Transaction tx, Plan plan, bool restore, CadResources testResources)
        {
            Validate(plan);
            var saved = Load(db, tx).FirstOrDefault(p => p.Id == plan.Id);
            if (saved != null && saved.Revision != plan.Revision) throw new InvalidOperationException("Mặt bằng đã thay đổi. Đọc lại DWG.");
            CheckOld(db, tx, saved, restore);
            VerifySources(db,tx,plan);
            var edges = PlanGeometry.Scene(plan);
            var hatches = plan.Zones.Concat(plan.Openings).Where(z => plan.ShowHatches && HatchRole(z.Kind) != null).ToArray();
            var required = edges.Select(x => x.Role).Concat(new[] { "label", "text" }).Concat(hatches.Select(z => HatchRole(z.Kind)))
                .Concat(plan.ShowCenters && plan.Beams.Count>0 ? new[]{"centerline"} : Array.Empty<string>());
            var assets = testResources ?? CadResources.Import(db, tx, required);
            var table = (BlockTable)tx.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var model = (BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            var oldId=saved==null?ObjectId.Null:Resolve(db,saved.Output);
            var block=oldId.IsNull?null:tx.GetObject(oldId,OpenMode.ForWrite) as BlockReference;
            var prior=saved==null?new List<OutputLink>():saved.Annotations.ToList();
            BlockTableRecord definition;
            var byBlockLayers=new HashSet<ObjectId>();
            if(block!=null)
            {
                definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForWrite);
                if(!definition.Name.StartsWith("BEAM_SLAB_"+plan.Id+"_"))throw new InvalidOperationException("Block không thuộc mặt bằng này.");
                var children=definition.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Entity>().ToArray();
                if(prior.Count==0 && !restore && children.Any(e=>e is DBText || e is Table))
                {
                    var keys=new List<string>();
                    void LabelKeys(string owner)
                    {
                        keys.Add(owner);keys.AddRange(saved.ExtraLabels.Where(x=>x.Owner==owner).Select(x=>x.Id));
                    }
                    foreach(var group in saved.Beams.Where(b=>saved.ShowBeamLabels).GroupBy(b=>b.Group))LabelKeys(group.Key);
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
                foreach(var e in children){e.UpgradeOpen();e.Erase();}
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
                }
                tx.AddNewlyCreatedDBObject(e, true);
            }
            foreach (var e in edges) Put(Curve(e.Curve), e.Role);
            if(plan.ShowCenters) foreach(var b in plan.Beams) Put(Curve(b.Route.Offset(b.Shift)),"centerline");

            foreach (var zone in hatches)
            {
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
                hatch.PatternScale = (double?)values["scale"] ?? 1;
                hatch.PatternAngle = (double?)values["angle"] ?? 0;
                if (type == HatchPatternType.UserDefined)
                {
                    hatch.PatternSpace = (double?)values["spacing"] ?? 1;
                    hatch.PatternDouble = (bool?)values["doublePattern"] ?? false;
                }
                if (values["rgb"] is JArray rgb && rgb.Count == 3) hatch.Color = Color.FromRgb((byte)rgb[0], (byte)rgb[1], (byte)rgb[2]);
                else if (values["color"] != null) hatch.Color = Color.FromColorIndex(ColorMethod.ByAci, (short)values["color"]);
                for (int i = 0; i < PlanGeometry.HatchLoops(zone).Count; i++)
                {
                    var points = new Point2dCollection();
                    var bulges = new DoubleCollection();
                    foreach (var trace in PlanGeometry.HatchLoops(zone)[i])
                    {
                        points.Add(new Point2d(trace.A.X, trace.A.Y));
                        bulges.Add(trace.Bulge);
                    }
                    hatch.AppendLoop(i == 0 ? HatchLoopTypes.Outermost : HatchLoopTypes.Default, points, bulges);
                }
                hatch.EvaluateHatch(true);
                hatch.TransformBy(Matrix3d.Displacement(new Vector3d(-plan.Anchor.X,-plan.Anchor.Y,0)));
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
                    label.TextStyleId = assets.Symbols["text"];
                    bool relabeled=plan.Labels.TryGetValue(labelKey,out var desired) &&
                        (saved==null || !saved.Labels.TryGetValue(labelKey,out var before) || desired!=before);
                    var currentRepeat=plan.ExtraLabels.FirstOrDefault(x=>x.Id==labelKey);
                    var savedRepeat=saved?.ExtraLabels.FirstOrDefault(x=>x.Id==labelKey);
                    relabeled |= currentRepeat!=null && savedRepeat!=null && currentRepeat.Position!=savedRepeat.Position;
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
            foreach (var b in plan.Beams.Where(x=>plan.ShowBeamLabels).GroupBy(x => x.Group))
            {
                var first = b.First();
                Text(first.Group, plan.BeamCaption(first.Group), first.Route.At(.5) + new Vector(0, 150));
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
            foreach(ObjectId reference in definition.GetBlockReferenceIds(true,false))
                if(!reference.IsErased)((BlockReference)tx.GetObject(reference,OpenMode.ForWrite)).RecordGraphicsModified(true);
            assets.Snapshot?.VerifyUnchanged();
            Save(db, tx, plan);
        }

        static void CheckOld(Database db, Transaction tx, Plan plan, bool restore)
        {
            if (plan?.Output == null || restore) return;
            var id = Resolve(db, plan.Output);
            if (id.IsNull || !(tx.GetObject(id, OpenMode.ForRead) is BlockReference block) ||
                !MatchesSignature(block,tx,plan))
                throw new InvalidOperationException("Hình mặt bằng đã đổi trong CAD. Dùng Khôi phục hoặc đọc lại trước khi áp dụng.");
        }

        static bool MatchesSignature(BlockReference block,Transaction tx,Plan plan) =>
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
