using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace BeamSlab
{
    internal static class PlanGeometry
    {
        internal const double Tolerance = .05;
        internal sealed class Edge
        {
            internal string Role;
            internal Trace Curve;
        }

        sealed class BeamShape
        {
            internal Member Member;
            internal List<Trace> Outlines;
            internal Geometry Area;
            internal bool Bridge;
        }

        internal static List<Trace> Ring(IEnumerable<Point> points)
        {
            var vertices = points.ToList();
            return vertices.Select((p, i) => new Trace { A = p, B = vertices[(i + 1) % vertices.Count] })
                .Where(t => t.Length > Tolerance).ToList();
        }

        internal static PathGeometry Path(IEnumerable<List<Trace>> loops, bool closed = true)
        {
            var geometry = new PathGeometry { FillRule = FillRule.EvenOdd };
            foreach (var loop in loops.Where(x => x.Count != 0))
            {
                var figure = new PathFigure { StartPoint = loop[0].A, IsClosed = closed, IsFilled = closed };
                foreach (var trace in loop)
                {
                    if (trace.IsArc)
                    {
                        var radius = trace.Radius;
                        figure.Segments.Add(new ArcSegment(trace.B, new Size(radius, radius), 0, Math.Abs(trace.Sweep) > Math.PI,
                            trace.Bulge > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true));
                    }
                    else figure.Segments.Add(new LineSegment(trace.B, true));
                }
                geometry.Figures.Add(figure);
            }
            return geometry;
        }

        static Geometry Combine(Geometry a, Geometry b, GeometryCombineMode operation) =>
            Geometry.Combine(a, b, operation, null, Tolerance, ToleranceType.Absolute);

        static Geometry Union(IEnumerable<Geometry> shapes) =>
            shapes.Aggregate(Geometry.Empty, (a, b) => a.IsEmpty() ? b : Combine(a, b, GeometryCombineMode.Union));

        static bool Contains(Geometry a, Point p) =>
            a.Bounds.Contains(p) && a.FillContains(p, Tolerance, ToleranceType.Absolute);

        static double Area(Geometry a) => a.GetArea(Tolerance, ToleranceType.Absolute);

        internal static double Area(Plan plan, Zone zone)
        {
            var boundary = Path(zone.Loops);
            var openings = Union(plan.Openings.Select(x => (Geometry)Path(x.Loops)));
            return Area(Combine(boundary, openings, GeometryCombineMode.Exclude)) / 1000000;
        }

        internal static HashSet<string> OpeningWarnings(Plan plan)
        {
            var beams = Union(Beams(plan).Select(x => x.Area));
            var envelope = Union(plan.AllBorders.Select(x => (Geometry)Path(new[] { x })));
            return new HashSet<string>(plan.Openings.Where(z =>
            {
                var footprint = Path(z.Loops);
                return (!beams.IsEmpty() && Area(Combine(footprint, beams, GeometryCombineMode.Intersect)) > 1)
                    || (!envelope.IsEmpty() && Area(Combine(footprint, envelope, GeometryCombineMode.Exclude)) > 1);
            }).Select(z => z.Id));
        }

        internal static List<Trace> Outline(Member member)
        {
            if (member.Route.Length <= Tolerance || member.Width < 1 || member.Depth < 1)
                throw new InvalidOperationException("Kiểm tra chiều dài, bề rộng và chiều cao dầm.");
            var left = member.Route.Offset(member.Shift + member.Width / 2);
            var right = member.Route.Offset(member.Shift - member.Width / 2);
            return new List<Trace>
            {
                left, new Trace { A = left.B, B = right.B },
                new Trace { A = right.B, B = right.A, Bulge = -right.Bulge },
                new Trace { A = right.A, B = left.A }
            };
        }

        static List<BeamShape> Beams(Plan plan)
        {
            var result = new List<BeamShape>();
            void Add(Member member, List<Trace> outline,bool bridge=false) =>
                result.Add(new BeamShape { Member = member, Outlines = outline, Area = Path(new[] { outline }), Bridge=bridge });
            foreach (var beam in plan.Beams) Add(beam, Outline(beam));
            // Join offset sides at real intersections, including the exterior miter.
            // Joining only the two end caps leaves a step or a triangular notch.
            var ends=plan.Beams.SelectMany(member=>new[]{false,true}.Select(reverse=>new
            {
                Member=member,
                Route=reverse?member.Route.Offset(member.Shift).Part(1,0):member.Route.Offset(member.Shift)
            })).ToArray();
            for(int i=0;i<ends.Length;i++)for(int j=i+1;j<ends.Length;j++)
            {
                var a=ends[i];var b=ends[j];
                if(a.Member.Id==b.Member.Id || (a.Route.A-b.Route.A).Length>Tolerance || Math.Abs(a.Member.Top-b.Member.Top)>Tolerance)continue;
                var va=a.Route.At(.001)-a.Route.A;var vb=b.Route.At(.001)-b.Route.A;
                if(Math.Abs(Cross(va,vb))<1e-7*va.Length*vb.Length)continue;
                var node=a.Route.A;
                foreach(int side in new[]{1,-1})
                {
                    var edgeA=a.Route.Offset(side*a.Member.Width/2);var edgeB=b.Route.Offset(-side*b.Member.Width/2);
                    double limit=Math.Max(a.Member.Width,b.Member.Width)*10;
                    Trace Extend(Trace e)
                    {
                        double t=limit/e.Length;if(e.IsArc)t=Math.Min(t,Math.PI*.4/Math.Abs(e.Sweep));
                        return e.Part(-t,t);
                    }
                    var ea=Extend(edgeA);var eb=Extend(edgeB);
                    var hits=Breaks(ea,new[]{eb}).Select(ea.At).Where(p=>(p-node).Length<=limit).OrderBy(p=>(p-node).LengthSquared).ToArray();
                    if(hits.Length==0)continue;
                    var join=hits[0];
                    double NearStart(Trace e,Point p)=>!e.IsArc?Parameter(e,p):
                        Math.Atan2(Cross(e.A-e.Center,p-e.Center),Vector.Multiply(e.A-e.Center,p-e.Center))/e.Sweep;
                    var patch=new List<Trace>{edgeA.Part(0,NearStart(edgeA,join)),edgeB.Part(NearStart(edgeB,join),0),
                        new Trace{A=edgeB.A,B=node},new Trace{A=node,B=edgeA.A}}.Where(e=>e.Length>Tolerance).ToList();
                    if(patch.Count>=3 && Area(Path(new[]{patch}))>Tolerance)Add(a.Member,patch,true);
                }
            }
            return result;
        }

        static List<List<Trace>> Rings(Geometry shape) =>
            shape.GetFlattenedPathGeometry(Tolerance, ToleranceType.Absolute).Figures
                .Select(f => Ring(new[] { f.StartPoint }.Concat(f.Segments.SelectMany(s =>
                    s is PolyLineSegment p ? p.Points.AsEnumerable() : s is LineSegment l ? new[] { l.Point } : Enumerable.Empty<Point>()))))
                .Where(l => l.Count >= 3).ToList();

        static Point Inside(List<Trace> ring)
        {
            var shape = Path(new[] { ring });
            foreach (var e in ring)
            {
                var normal = Trace.Normal(e.B - e.A) * (Tolerance * 4);
                var p = e.At(.5);
                if (Contains(shape, p + normal)) return p + normal;
                if (Contains(shape, p - normal)) return p - normal;
            }
            return new Point(shape.Bounds.Left + shape.Bounds.Width / 2, shape.Bounds.Top + shape.Bounds.Height / 2);
        }

        static List<List<List<Trace>>> Islands(Geometry area)
        {
            var rings = Rings(area).Select(r => new { Loop = r, Inside = Inside(r), Shape = Path(new[] { r }) })
                .OrderByDescending(x => Area(x.Shape)).ToList();
            var groups = new Dictionary<int, List<List<Trace>>>();
            var depth = new int[rings.Count];
            for (int i = 0; i < rings.Count; i++)
            {
                int parent = -1;
                for (int j = i - 1; j >= 0; j--)
                    if (Contains(rings[j].Shape, rings[i].Inside)) { parent = j; break; }
                depth[i] = parent < 0 ? 0 : depth[parent] + 1;
                if (depth[i] % 2 == 0) groups[i] = new List<List<Trace>> { rings[i].Loop };
                else groups[parent].Add(rings[i].Loop);
            }
            return groups.Values.ToList();
        }

        internal static void Rebuild(Plan plan)
        {
            var beamArea = Union(Beams(plan).Select(x => x.Area));
            var envelope = Union(plan.AllBorders.Select(x => (Geometry)Path(new[] { x })));
            var raw = envelope.IsEmpty()
                ? Union(Rings(beamArea).Where(r => !Contains(beamArea, Inside(r))).Select(r => (Geometry)Path(new[] { r })))
                : Combine(envelope, beamArea, GeometryCombineMode.Exclude);
            raw = Combine(raw, Union(plan.Openings.Select(z => (Geometry)Path(z.Loops))), GeometryCombineMode.Exclude);
            var old = plan.Zones.Select(z => new { Zone = z, Shape = Path(z.Loops) }).ToArray();
            var next = new List<Zone>();
            var ids = new HashSet<string>();
            var codes = old.Select(x => x.Zone.Code).ToList();

            void Add(List<List<Trace>> loops, Zone source, bool needsReview)
            {
                var zone = source == null ? new Zone() : Plan.Copy(source);
                if (source == null || !ids.Add(zone.Id))
                {
                    zone.Id = Plan.NewId();
                    zone.Code = Plan.NextCode("S", codes);
                    codes.Add(zone.Code);
                }
                zone.Loops = loops;
                zone.NeedsReview = needsReview;
                next.Add(zone);
            }

            foreach (var island in Islands(raw))
            {
                var shape = Path(island);
                // Keep the original outline of real bays; discard only islands whose
                // entire width is within the configured boundary distance.
                if(plan.BorderTolerance>0)
                {
                    var band=shape.GetWidenedPathGeometry(new Pen(Brushes.Black,plan.BorderTolerance),.01,ToleranceType.Absolute);
                    if(Area(Combine(shape,band,GeometryCombineMode.Exclude))<.2)continue;
                }
                var overlap = old.Where(x => x.Shape.Bounds.IntersectsWith(shape.Bounds))
                    .Select(x => new { x.Zone, Shape = Combine(shape, x.Shape, GeometryCombineMode.Intersect) })
                    .Where(x => Area(x.Shape) > 1).OrderByDescending(x => Area(x.Shape)).ToList();
                var best = overlap.FirstOrDefault()?.Zone;
                // A closed bay is one slab. The largest surviving overlap supplies its properties.
                Add(island, best, false);
            }
            plan.Zones = next;
            PlanAutomation.BottomSlabs(plan);
        }

        internal static void UpdateEnvelope(Plan plan)
        {
            // Never invent a convex hull: slab bays come from actual closed beam footprints.
            plan.AutomaticBorder.Clear();
        }

        static double Cross(Vector a, Vector b) => a.X * b.Y - a.Y * b.X;

        internal static double Parameter(Trace t,Point p)
        {
            if(!t.IsArc)return Vector.Multiply(p-t.A,t.B-t.A)/(t.B-t.A).LengthSquared;
            double angle=Math.Atan2((p-t.Center).Y,(p-t.Center).X)-Math.Atan2((t.A-t.Center).Y,(t.A-t.Center).X);
            if(t.Sweep>0 && angle< -1e-9)angle+=Math.PI*2;
            if(t.Sweep<0 && angle>1e-9)angle-=Math.PI*2;
            return angle/t.Sweep;
        }
        internal static bool InBeam(Member beam,Point p)
        {
            var route=beam.Route.Offset(beam.Shift);double t=Parameter(route,p);
            if(t< -1e-8 || t>1+1e-8)return false;
            double distance=route.IsArc?Math.Abs((p-route.Center).Length-route.Radius):
                Math.Abs(Vector.CrossProduct(p-route.A,route.B-route.A))/route.Length;
            return distance<beam.Width/2+1e-7;
        }
        static bool InShape(BeamShape shape,Point p)=>shape.Bridge?Contains(shape.Area,p):InBeam(shape.Member,p);
        internal static IEnumerable<double> Breaks(Trace edge,IEnumerable<Trace> linework)
        {
            foreach(var other in linework)
            {
                var points=new List<Point>();
                if(!edge.IsArc && !other.IsArc)
                {
                    var v=edge.B-edge.A;var w=other.B-other.A;double d=Cross(v,w);
                    if(Math.Abs(d)>1e-9)
                    {
                        double t=Cross(other.A-edge.A,w)/d,u=Cross(other.A-edge.A,v)/d;
                        if(u>=-1e-9 && u<=1+1e-9)points.Add(edge.At(t));
                    }
                    else if(Math.Abs(Cross(other.A-edge.A,v))<Tolerance*v.Length){points.Add(other.A);points.Add(other.B);}
                }
                else if(edge.IsArc && other.IsArc)
                {
                    var delta=other.Center-edge.Center;double d=delta.Length,r=edge.Radius,R=other.Radius;
                    if(d<1e-8){if(Math.Abs(r-R)<Tolerance){points.Add(other.A);points.Add(other.B);}}
                    else if(d<=r+R+1e-7 && d>=Math.Abs(r-R)-1e-7)
                    {
                        double x=(r*r-R*R+d*d)/(2*d),h=Math.Sqrt(Math.Max(0,r*r-x*x));
                        var unit=delta/d;var mid=edge.Center+unit*x;var normal=Trace.Normal(unit)*h;
                        points.Add(mid+normal);points.Add(mid-normal);
                    }
                }
                else
                {
                    var arc=edge.IsArc?edge:other;var line=edge.IsArc?other:edge;
                    var v=line.B-line.A;var q=line.A-arc.Center;double A=v.LengthSquared,B=2*Vector.Multiply(q,v),C=q.LengthSquared-arc.Radius*arc.Radius;
                    double discriminant=B*B-4*A*C;
                    if(discriminant>=-1e-7)
                    {
                        var root=Math.Sqrt(Math.Max(0,discriminant));points.Add(line.At((-B-root)/(2*A)));points.Add(line.At((-B+root)/(2*A)));
                    }
                }
                foreach(var point in points)
                {
                    double t=Parameter(edge,point),u=Parameter(other,point);
                    if(t>=-1e-9 && t<=1+1e-9 && u>=-1e-9 && u<=1+1e-9)yield return Math.Max(0,Math.Min(1,t));
                }
            }
        }

        internal static List<Edge> Scene(Plan plan)
        {
            PlanAutomation.BottomSlabs(plan);
            var members = Beams(plan);
            var zones = plan.Zones.Select(z => new { Zone = z, Shape = Path(z.Loops) }).ToList();
            var holes = Union(plan.Openings.Select(x => (Geometry)Path(x.Loops)));
            var envelope = Union(plan.AllBorders.Select(x => (Geometry)Path(new[] { x })));
            var linework = members.SelectMany(x => new[]{x.Outlines}).Concat(zones.SelectMany(x => Rings(x.Shape)))
                .Concat(Rings(holes)).Concat(Rings(envelope)).SelectMany(r => r).ToList();
            var output = new List<Edge>();
            var keys = new HashSet<string>();
            void Add(Trace t, string role)
            {
                if (t.Length < Tolerance) return;
                string Key(Point p) => $"{Math.Round(p.X / Tolerance)},{Math.Round(p.Y / Tolerance)}";
                var ab = Key(t.A) + "|" + Key(t.B);
                var ba = Key(t.B) + "|" + Key(t.A);
                if (keys.Add((string.CompareOrdinal(ab, ba) <= 0 ? ab : ba) + "|" + Key(t.At(.5))))
                    output.Add(new Edge { Curve = t, Role = role });
            }

            foreach (var shape in members)
            {
                foreach (var edge in shape.Outlines)
                {
                    var cuts = Breaks(edge, linework).Concat(new[] { 0d, 1d }).Distinct().OrderBy(t => t).ToArray();
                    string pendingRole = null;
                    double start = 0;
                    for (int i = 0; i < cuts.Length - 1; i++)
                    {
                        var a = cuts[i];
                        var b = cuts[i + 1];
                        if ((b - a) * edge.Length < Tolerance) continue;
                        var p = edge.At((a + b) / 2);
                        var n = Trace.Normal(edge.At(b) - edge.At(a)) * (Tolerance * 5);
                        var outside = InShape(shape,p + n) ? p - n : p + n;
                        // Classify the boundary of the material union at this top level.
                        // An edge with concrete on both sides is internal, never hidden linework.
                        bool Material(Point point)=>members.Any(other=>Math.Abs(other.Member.Top-shape.Member.Top)<Tolerance && InShape(other,point));
                        var shared = Material(p+n) && Material(p-n);
                        var covered = members.Any(other => other != shape && other.Member.Top > shape.Member.Top + Tolerance &&
                            InShape(other,p));
                        var slab = zones.FirstOrDefault(z => Contains(z.Shape, outside));
                        var slabTop = slab?.Zone.Top ?? plan.Top;
                        var slabDepth = slab?.Zone.Depth ?? plan.SlabDepth;
                        var underSlab = slab != null && !Contains(holes, outside) && slabTop >= shape.Member.Top - Tolerance;
                        var flush = underSlab && Math.Abs(slabTop - shape.Member.Top) < Tolerance;
                        var role = shared || (flush && shape.Member.Top - shape.Member.Depth >= slabTop - slabDepth - Tolerance) ?
                            null : covered || underSlab ? "hidden" : "visible";
                        if (role == pendingRole) continue;
                        if (pendingRole != null) Add(edge.Part(start, a), pendingRole);
                        start = a;
                        pendingRole = role;
                    }
                    if (pendingRole != null) Add(edge.Part(start, 1), pendingRole);
                }
            }

            void AddOutsideBeams(Trace curve, string role)
            {
                var cuts = Breaks(curve, linework).Concat(new[] { 0d, 1d }).Distinct().OrderBy(t => t).ToArray();
                for (int i = 0; i < cuts.Length - 1; i++)
                {
                    var a = cuts[i];
                    var b = cuts[i + 1];
                    if ((b - a) * curve.Length < Tolerance || members.Any(x => Contains(x.Area, curve.At((a + b) / 2)))) continue;
                    Add(curve.Part(a, b), role);
                }
            }
            foreach (var border in plan.AllBorders)
                foreach (var curve in border) AddOutsideBeams(curve, "visible");
            foreach (var opening in plan.Openings)
                foreach (var curve in opening.Loops.SelectMany(x => x)) AddOutsideBeams(curve, "opening");
            foreach (var z in zones)
            {
                foreach (var curve in z.Zone.Loops.SelectMany(x => x))
                {
                    var mid = curve.At(.5);
                    var n = Trace.Normal(curve.B - curve.A) * (Tolerance * 5);
                    var other = zones.FirstOrDefault(x => x != z && (Contains(x.Shape, mid + n) || Contains(x.Shape, mid - n)));
                    if (other == null) continue;
                    if (Math.Abs((z.Zone.Top ?? plan.Top) - (other.Zone.Top ?? plan.Top)) > Tolerance) Add(curve, "step");
                    else if (Math.Abs((z.Zone.Depth ?? plan.SlabDepth) - (other.Zone.Depth ?? plan.SlabDepth)) > Tolerance) Add(curve, "thickness");
                }
            }
            return output;
        }

        internal static List<List<Trace>> HatchLoops(Zone zone,Plan plan=null)
        {
            if(zone.Kind!=ZoneKind.Opening)return zone.Loops;
            var edges=zone.Loops.FirstOrDefault();
            if(edges==null || edges.Count==0)return new List<List<Trace>>();
            var basis=plan==null?(X:new Vector(1,0),Y:new Vector(0,1)):BeamClassification.Basis(plan);
            var points=edges.SelectMany(e=>new[]{e.A,e.B}).ToArray();
            double X(Point p)=>Vector.Multiply(p-new Point(),basis.X);
            double Y(Point p)=>Vector.Multiply(p-new Point(),basis.Y);
            double x=points.Min(X),y=points.Min(Y),w=points.Max(X)-x,h=points.Max(Y)-y;
            Point At(double u,double v)=>new Point()+basis.X*u+basis.Y*v;
            double ix=Math.Min(Math.Max(1,zone.OpeningInsetX),w*.25),iy=Math.Min(Math.Max(1,zone.OpeningInsetY),h*.25);
            var symbol=Path(new[]{Ring(new[]{At(x,y),At(x+w,y),At(x+ix,y+iy),At(x,y+h)})});
            return Rings(Combine(Path(zone.Loops),symbol,GeometryCombineMode.Intersect));
        }

        internal sealed class HatchBoundary
        {
            internal List<Trace> Loop;
            internal bool Outer;
        }
        internal static List<HatchBoundary> HatchBoundaries(Zone zone,Plan plan)
        {
            foreach(var loop in zone.Loops)
            {
                if(loop.Count<3 || loop.Where((t,i)=>(t.B-loop[(i+1)%loop.Count].A).Length>Tolerance).Any())
                    throw new InvalidOperationException("Biên hatch chưa kín: "+zone.Code);
                for(int i=0;i<loop.Count;i++)for(int j=i+1;j<loop.Count;j++)
                {
                    if(j==i+1 || i==0&&j==loop.Count-1)continue;
                    if(Breaks(loop[i],new[]{loop[j]}).Any(t=>t>1e-8&&t<1-1e-8))
                        throw new InvalidOperationException("Biên hatch tự giao: "+zone.Code);
                }
            }
            var shape=(Geometry)Path(HatchLoops(zone,plan));
            if(zone.Kind!=ZoneKind.Opening)
                shape=Combine(shape,Union(plan.Openings.Select(o=>(Geometry)Path(o.Loops))),GeometryCombineMode.Exclude);
            return Islands(shape).SelectMany(region=>region.Select((loop,i)=>new HatchBoundary{Loop=loop,Outer=i==0})).ToList();
        }

        internal static Point LabelPoint(Zone zone)
        {
            var area = Path(zone.Loops);
            var bounds = area.Bounds;
            var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            if (Contains(area, center)) return center;
            var positions = Enumerable.Range(1, 8).SelectMany(x => Enumerable.Range(1, 8)
                .Select(y => new Point(bounds.X + bounds.Width * x / 9, bounds.Y + bounds.Height * y / 9)));
            foreach (var p in positions.OrderBy(p => (p - center).LengthSquared))
                if (Contains(area, p)) return p;
            return Inside(zone.Loops[0]);
        }
    }
}
