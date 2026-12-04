using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Windows;
using Newtonsoft.Json;
using FoundationStrip;

namespace BeamSlab
{
    public enum ZoneKind { Slab, Lowered, AtBeamBottom, Opening }

    public sealed class Trace
    {
        public Point A { get; set; }
        public Point B { get; set; }
        public double Bulge { get; set; }
        [JsonIgnore] public double Sweep => 4 * Math.Atan(Bulge);
        [JsonIgnore] public double Length => IsArc ? Radius * Math.Abs(Sweep) : (B - A).Length;
        [JsonIgnore] public bool IsArc => Math.Abs(Bulge) > 1e-9;
        [JsonIgnore] public Point Center => A + (B - A) * .5 + Normal(B - A) * ((B - A).Length * (1 - Bulge * Bulge) / (4 * Bulge));
        [JsonIgnore] public double Radius => (A - Center).Length;
        internal static Vector Normal(Vector v) => new Vector(-v.Y, v.X) / v.Length;
        internal Point At(double t)
        {
            if (!IsArc) return A + (B - A) * t;
            var r = A - Center;
            var angle = Sweep * t;
            return Center + new Vector(r.X * Math.Cos(angle) - r.Y * Math.Sin(angle), r.X * Math.Sin(angle) + r.Y * Math.Cos(angle));
        }
        internal Trace Offset(double shift)
        {
            if (!IsArc)
            {
                var n = Normal(B - A) * shift;
                return new Trace { A = A + n, B = B + n };
            }
            var radius = Radius - Math.Sign(Bulge) * shift;
            if (radius <= PlanGeometry.Tolerance) throw new InvalidOperationException("Bề rộng dầm vượt phạm vi cung cong.");
            return new Trace { A = Center + (A - Center) * (radius / Radius), B = Center + (B - Center) * (radius / Radius), Bulge = Bulge };
        }
        internal Trace Part(double a, double b) => new Trace { A = At(a), B = At(b), Bulge = Math.Tan(Sweep * (b - a) / 4) };
        internal int Steps()
        {
            if (!IsArc) return 1;
            var step = Math.Min(Math.PI / 18, 2 * Math.Acos(Math.Max(-1, 1 - PlanGeometry.Tolerance / Radius)));
            if (step <= 0 || Math.Abs(Sweep) / step > 8192) throw new InvalidOperationException("Cung vượt phạm vi sai số xử lý mặt bằng.");
            return Math.Max(2, (int)Math.Ceiling(Math.Abs(Sweep) / step));
        }
    }

    public sealed class BeamBearing
    {
        public string BeamGroup {get;set;}
        public string SupportGroup {get;set;}
    }
    public sealed class Member
    {
        public override string ToString() => Code;
        public string Id { get; set; } = Plan.NewId();
        public string Group { get; set; } = Plan.NewId();
        public string Code { get; set; }
        public string TypeId { get; set; }
        public string AxisKey { get; set; }
        public string WallKey {get;set;}
        public string AxisLabel { get; set; }
        public bool Edited { get; set; }
        public bool ExactLength { get; set; }
        public bool SeparateType {get;set;}
        public double? Diameter {get;set;}
        public bool IndependentTop {get;set;}
        public string RoleOverride { get; set; }
        public Trace Route { get; set; }
        public double Shift { get; set; }
        public double Width { get; set; } = 220;
        public double Depth { get; set; } = 450;
        public double Top { get; set; }
        [JsonIgnore] public double Length => Route.Offset(Shift).Length;
    }

    public sealed class BeamType
    {
        public string Id { get; set; } = Plan.NewId();
        public string Name { get; set; } = "Dầm 220×450";
        public double Width { get; set; } = 220;
        public double Depth { get; set; } = 450;
        public string Group { get; set; } = "beam";
        public string Steel { get; set; } = "";
        public string TallSteel { get; set; } = "";
        public string Template { get; set; } = "auto";
        public string TemplateData { get; set; }
        public override string ToString() => Name;
    }

    public sealed class ExtraLabel
    {
        public string Id { get; set; } = Plan.NewId();
        public string Owner { get; set; }
        public Point Position { get; set; }
    }

    public sealed class OutputLink
    {
        public string Handle { get; set; }
        public string Key { get; set; }
        public string Kind { get; set; }
    }

    public sealed class Zone
    {
        public string Id { get; set; } = Plan.NewId();
        public string Code { get; set; }
        public ZoneKind Kind { get; set; }
        public double? Top { get; set; }
        public double? Depth { get; set; }
        public List<List<Trace>> Loops { get; set; } = new List<List<Trace>>();
        public bool NeedsReview { get; set; }
        public bool BottomLevelMissing {get;set;}
        public string TypeId { get; set; }
        public int HatchEdge { get; set; }
        public double HatchWidth { get; set; } = 150;
        public double OpeningInsetX {get;set;}=325.461929827;
        public double OpeningInsetY {get;set;}=313.137599656;
        internal bool Match(Zone other) => Kind == other.Kind && Top == other.Top && Depth == other.Depth;
    }

    public sealed class Plan
    {
        public string Id { get; set; } = NewId();
        public string Name { get; set; } = "Mặt bằng 1";
        public int FloorNumber {get;set;}=1;
        public Dictionary<string,string> BeamCodes {get;set;}=new Dictionary<string,string>();
        public PlanTagSettings TagSettings {get;set;}=new PlanTagSettings();
        public BeamExportSettings DetailSettings { get; set; } = new BeamExportSettings();
        internal string AxisDisplayName(int index)
        {
            if(index<0||index>=Axes.Count)return null;
            if(index<AxisNames.Count&&!string.IsNullOrWhiteSpace(AxisNames[index]))return AxisNames[index];
            var basis=BeamClassification.Basis(this);
            bool Vertical(Trace t)=>Math.Abs(Vector.CrossProduct(t.B-t.A,basis.Y))<Math.Abs(Vector.CrossProduct(t.B-t.A,basis.X));
            bool vertical=Vertical(Axes[index]);
            double Position(Trace t)=>Vector.Multiply(t.A-new Point(),vertical?basis.X:basis.Y);
            var values=Axes.Where(t=>!t.IsArc&&Vertical(t)==vertical).Select(t=>Math.Round(Position(t),2)).Distinct().OrderBy(x=>x).ToArray();
            int n=Array.IndexOf(values,Math.Round(Position(Axes[index]),2));
            if(vertical)return (n+1).ToString(CultureInfo.InvariantCulture);
            string label="";for(n++;n>0;n=(n-1)/26)label=(char)('A'+(n-1)%26)+label;return label;
        }
        public override string ToString() => Name;
        public int Revision { get; set; }
        public Point Origin { get; set; }
        public Point Placement { get; set; }
        public double Top { get; set; }
        public double SlabDepth { get; set; } = 120;
        public bool ShowBeamLabels { get; set; } = true;
        public bool ShowMainBeamLabels {get;set;}=true;
        public bool ShowSecondaryBeamLabels {get;set;}=true;
        internal bool BeamLabelsVisible(Member beam)=>ShowBeamLabels&&(BeamRoles.Role(this,beam)=="Chính"?ShowMainBeamLabels:ShowSecondaryBeamLabels);
        public bool ShowSlabLabels { get; set; } = true;
        public bool ShowOpeningLabels { get; set; } = true;
        public bool ShowHatches { get; set; } = true;
        public bool ShowCenters { get; set; } = true;
        public bool ShowBackground { get; set; } = true;
        public bool ShowAxes { get; set; } = true;
        public bool ShowAxisDimensions { get; set; } = true;
        public bool ShowTable { get; set; }
        public double Scale { get; set; } = 50;
        public double ColumnFaceX { get; set; } = 110;
        public double ColumnFaceY { get; set; } = 110;
        public double BorderTolerance { get; set; } = 1;
        public string Output { get; set; }
        public string OutputSignature { get; set; }
        public string GeometrySignature { get; set; }
        public string CriticalSignature {get;set;}
        public List<string> CoreEntityHandles {get;set;}=new List<string>();
        public List<OutputLink> PresentationLinks {get;set;}=new List<OutputLink>();
        public Point Anchor { get; set; }
        public List<OutputLink> Annotations { get; set; } = new List<OutputLink>();
        public List<string> AxisLayers { get; set; } = new List<string>();
        public List<string> AxisNames { get; set; } = new List<string>();
        public Dictionary<string,string> AxisNameOverrides {get;set;}=new Dictionary<string,string>();
        public List<string> AxisWarnings {get;set;}=new List<string>();
        public List<string> AxisIssueKeys {get;set;}=new List<string>();
        public string AxisAttTag {get;set;}
        public List<string> LayoutWarnings {get;set;}=new List<string>();
        public Dictionary<string,List<List<Trace>>> ColumnFootprints {get;set;}=new Dictionary<string,List<List<Trace>>>();
        public List<List<Trace>> LegacyColumns {get;set;}=new List<List<Trace>>();
        public string ManagedGridId { get; set; }
        public string ManagedGridSignature { get; set; }
        public Dictionary<string,string> SourceSignatures { get; set; } = new Dictionary<string,string>();
        public List<string> SuppressedSpans { get; set; } = new List<string>();
        public List<string> AxisSources { get; set; } = new List<string>();
        public List<string> BackgroundSources { get; set; } = new List<string>();
        public List<string> ColumnSources {get;set;}=new List<string>();
        public List<string> ColumnLayers {get;set;}=new List<string>();
        public List<List<Trace>> Columns {get;set;}=new List<List<Trace>>();
        public List<BeamBearing> Bearings {get;set;}=new List<BeamBearing>();
        public List<Trace> Axes { get; set; } = new List<Trace>();
        public List<Trace> Background { get; set; } = new List<Trace>();
        public List<string> WallLayers {get;set;}=new List<string>();
        public string WallBeamTypeId {get;set;}
        public List<Trace> WallLines {get;set;}=new List<Trace>();
        public List<string> WallWarnings {get;set;}=new List<string>();
        public List<Trace> WallReviewLines {get;set;}=new List<Trace>();
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public List<BeamType> Types { get; set; } = new List<BeamType> { new BeamType() };
        public List<Member> Beams { get; set; } = new List<Member>();
        public List<List<Trace>> Borders { get; set; } = new List<List<Trace>>();
        public List<Trace> AutomaticBorder { get; set; } = new List<Trace>();
        public List<Zone> Zones { get; set; } = new List<Zone>();
        public List<Zone> Openings { get; set; } = new List<Zone>();
        public Dictionary<string, Point> Labels { get; set; } = new Dictionary<string, Point>();
        public List<ExtraLabel> ExtraLabels { get; set; } = new List<ExtraLabel>();
        internal IEnumerable<List<Trace>> AllBorders => Borders.Concat(AutomaticBorder.Count == 0 ?
            Enumerable.Empty<List<Trace>>() : new[] { AutomaticBorder });
        internal static string NewId() => Guid.NewGuid().ToString("N");
        internal static T Copy<T>(T value) => JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(value));

        [OnDeserialized]
        internal void RepairDefaultTypes(StreamingContext context)
        {
            if(!ShowBeamLabels){ShowMainBeamLabels=false;ShowSecondaryBeamLabels=false;ShowBeamLabels=true;}
            if (Types == null) Types = new List<BeamType>();
            if (Types.Count == 0) Types.Add(new BeamType());
            // Older snapshots appended a fresh constructor default on every read.
            // Only the exact built-in preset is repaired; user definitions keep their IDs.
            var defaults = Types.Where(t => t.Name == "Dầm 220×450" && t.Width == 220 && t.Depth == 450).ToArray();
            if (defaults.Length < 2) return;
            var used = new HashSet<string>((Beams ?? new List<Member>()).Select(b => b.TypeId));
            var keep = defaults.FirstOrDefault(t => used.Contains(t.Id)) ?? defaults[0];
            var removed = new HashSet<string>(defaults.Where(t => t.Id != keep.Id).Select(t => t.Id));
            foreach (var beam in Beams ?? new List<Member>())
                if (removed.Contains(beam.TypeId)) beam.TypeId = keep.Id;
            Types.RemoveAll(t => removed.Contains(t.Id));
        }

        internal static AxisTopology WorldGrid(IEnumerable<Trace> axes)
        {
            var segments = AxisScope.ForTopology(axes);
            var grid = AxisTopology.Recognize(segments).Topology;
            AxisSegment FirstAxis(bool vertical)
            {
                return segments.Where(s => (Math.Abs(s.Y2 - s.Y1) > Math.Abs(s.X2 - s.X1)) == vertical)
                    .OrderBy(s =>
                    {
                        var reference = vertical ? grid.Horizontal[0].Segment : grid.Vertical[0].Segment;
                        var crossing = AxisTopology.Intersect(s, reference);
                        return vertical ? crossing.x : crossing.y;
                    }).First();
            }
            var node = AxisTopology.Intersect(FirstAxis(true), FirstAxis(false));
            var relative = grid.Node(0, 0);
            return grid.Relative(relative.x - node.x, relative.y - node.y);
        }

        internal void Automatic(BeamType type, BeamType edgeType = null, bool overwrite = false)
        {
            if(double.IsNaN(BorderTolerance)||double.IsInfinity(BorderTolerance)||BorderTolerance<0)
                throw new InvalidOperationException("Dung sai biên sàn phải là số hữu hạn ≥ 0 mm.");
            edgeType = edgeType ?? type;
            if (Axes.Count == 0) throw new InvalidOperationException("Quét nhận trục trước khi bố trí.");
            var grid=WorldGrid(Axes);
            var first = RawNode(grid, 0, 0);
            var last = RawNode(grid, grid.Vertical.Length - 1, grid.Horizontal.Length - 1);
            var center = first + (last - first) / 2;
            var previous = Beams.Where(x => x.AxisKey != null).GroupBy(x=>x.AxisKey).ToDictionary(g=>g.Key,g=>g.First());
            var result = Beams.Where(x => x.AxisKey == null).ToList();
            var groups = result.Select(x => x.Code).Concat(previous.Values.Select(x => x.Code)).ToList();
            string AxisLabel(bool vertical,int index)
            {
                var line=(vertical?grid.Vertical:grid.Horizontal)[index];
                var a=new Point(line.X1,line.Y1);var v=new Vector(line.X2-line.X1,line.Y2-line.Y1);
                int source=Axes.FindIndex(t=>Math.Abs(Vector.CrossProduct(t.A-a,v))/v.Length<.01 &&
                    Math.Abs(Vector.CrossProduct(t.B-a,v))/v.Length<.01);
                if(source>=0 && source<AxisNames.Count && !string.IsNullOrWhiteSpace(AxisNames[source]))return AxisNames[source];
                if(vertical)return (index+1).ToString();
                string label="";
                do{label=(char)('A'+index%26)+label;index=index/26-1;}while(index>=0);
                return label;
            }

            void AddSpan(string key, string label, Point a, Point b, double shift, string group, string code, BeamType section)
            {
                if (SuppressedSpans.Contains(key)) return;
                if (previous.TryGetValue(key, out var old) && old.Edited && !overwrite) { result.Add(old); return; }
                result.Add(new Member
                {
                    Id = old?.Id ?? NewId(), Group = old?.Group ?? group, Code = old?.Code ?? code,
                    AxisKey = key, AxisLabel = label, Route = new Trace { A = a, B = b }, Shift = shift,
                    Width = section.Width, Depth = section.Depth, TypeId = section.Id, Top = Top, RoleOverride=old?.RoleOverride, ExactLength=true
                });
            }

            void Create(bool vertical, int count, int otherCount)
            {
                for(int i=0;i<count;i++)
                {
                    var line=(vertical?grid.Vertical:grid.Horizontal)[i];var reference=new Trace{A=new Point(line.X1,line.Y1),B=new Point(line.X2,line.Y2)};
                    var sources=AxisScope.Segments(Axes.Where(t=>AxisScope.SameLine(t,reference)));
                    foreach(var original in sources)
                    {
                        var source=AxisScope.StructuralSpan(this,original);if(source==null)continue;
                        double matchMargin=(Math.Max(type.Width,edgeType.Width)/2+BorderTolerance)/source.Length;
                        var oldRoute=previous.Values.Where(b=>AxisScope.SameLine(b.Route,source)&&
                            Math.Max(Math.Min(PlanGeometry.Parameter(source,b.Route.A),PlanGeometry.Parameter(source,b.Route.B)),-matchMargin)<
                            Math.Min(Math.Max(PlanGeometry.Parameter(source,b.Route.A),PlanGeometry.Parameter(source,b.Route.B)),1+matchMargin)).GroupBy(b=>b.Group)
                            .OrderByDescending(g=>g.Sum(b=>b.Route.Length)).FirstOrDefault();
                        var group=oldRoute?.Key??NewId();string code=oldRoute?.First().Code??NextCode("D",groups);groups.Add(code);
                        var d=(source.B-source.A)/source.Length;
                        var crossings=Axes.Where(t=>!AxisScope.SameLine(t,source)).SelectMany(t=>BeamConnections.Intersections(source,t)).Where(t=>t>=-1e-8&&t<=1+1e-8).Select(t=>Math.Max(0,Math.Min(1,t))).Distinct().OrderBy(t=>t).ToArray();
                        double endpointTolerance=Math.Max(.1,BorderTolerance);
                        var cuts=new[]{0d,1d}.Concat(crossings.Where(t=>t*source.Length>endpointTolerance&&(1-t)*source.Length>endpointTolerance)).Distinct().OrderBy(t=>t).ToArray();
                        for(int j=0;j<cuts.Length-1;j++)
                        {
                            var a=source.At(cuts[j]);var b=source.At(cuts[j+1]);if((b-a).Length<.1)continue;
                            bool edge=i==0||i==count-1;var section=edge?edgeType:type;
                            double face=vertical?ColumnFaceX:ColumnFaceY;
                            double shift=edge?Math.Sign(Vector.Multiply(center-a,Trace.Normal(b-a)))*(section.Width/2-face):0;
                            string P(Point p)=>p.X.ToString("0.00",CultureInfo.InvariantCulture)+","+p.Y.ToString("0.00",CultureInfo.InvariantCulture);
                            string key=P(a)+"|"+P(b),label=AxisLabel(vertical,i);
                            string CrossName(Point p){int n=Axes.FindIndex(t=>!AxisScope.SameLine(t,source)&&AxisScope.OnSegment(t,p));return n<0?"đầu đoạn":AxisDisplayName(n);}
                            label+=" · "+CrossName(a)+"–"+CrossName(b);
                            double Extension(Point node,bool start)
                            {
                                var cross=Axes.Where(t=>!AxisScope.SameLine(t,source)&&AxisScope.OnSegment(t,node)).ToArray();
                                var columns=Columns.Select(c=>ColumnGeometry.Cut(c,node,d)).Where(c=>c!=null&&c.Item1<=.1&&c.Item2>=-.1).ToArray();
                                if(columns.Length>0)return columns.Max(c=>start?-c.Item1:c.Item2);
                                if(cross.Length==0)return 0;
                                return cross.Max(t=>(vertical?ColumnFaceY:ColumnFaceX)/Math.Max(.01,Math.Abs(Vector.Multiply(d,Trace.Normal((t.B-t.A)/t.Length)))));
                            }
                            if(j==0)a-=d*Extension(a,true);if(j==cuts.Length-2)b+=d*Extension(b,false);
                            var probe=new Member{Route=new Trace{A=a,B=b},Shift=shift,Width=section.Width,Depth=section.Depth};
                            var parts=AxisScope.Clip(this,probe);
                            foreach(var part in parts)
                            {
                                var partKey=parts.Count==1&&Math.Abs(part.Length-probe.Route.Length)<.1?key:key+"/"+P(part.A)+"|"+P(part.B);
                                AddSpan(partKey,label,part.A,part.B,shift,group,code,section);
                            }
                        }
                    }
                }
            }
            Create(false, grid.Horizontal.Length, grid.Vertical.Length);
            Create(true, grid.Vertical.Length, grid.Horizontal.Length);
            result.AddRange(previous.Values.Where(x => x.Edited && !result.Any(y => y.Id == x.Id)));
            Beams = result;
            AxisScope.RemoveCoveredAutomatic(this);
            PlanAutomation.WallBeams(this,Types.FirstOrDefault(t=>t.Id==WallBeamTypeId)??type);
            LayoutWarnings.Clear();
            var bounded=new List<Member>();
            foreach(var member in Beams)
            {
                if(member.AxisKey==null&&member.WallKey==null||member.Edited){bounded.Add(member);if(member.Edited&&AxisScope.Outside(this,member))LayoutWarnings.Add(member.Code+": dầm đã chỉnh riêng ngoài bao sàn, được giữ");continue;}
                var clips=AxisScope.Clip(this,member);
                foreach(var clip in clips){var copy=Copy(member);if(clips.Count>1)copy.Id=NewId();copy.Route=clip;copy.ExactLength=true;bounded.Add(copy);}
            }
            Beams=bounded;
            PlanAutomation.CheckWallSupports(this);
            AxisScope.SeparateDisconnectedAutomatic(this);
            AutomaticBorder = PlanGeometry.Ring(new[]
            {
                first, RawNode(grid, grid.Vertical.Length - 1, 0), last, RawNode(grid, 0, grid.Horizontal.Length - 1)
            });
            PlanGeometry.UpdateEnvelope(this);
            PlanGeometry.Rebuild(this);
            PlanAutomation.BottomSlabs(this);
        }

        static Point RawNode(AxisTopology grid, int i, int j)
        {
            var node = grid.Node(i, j);
            return new Point(node.x, node.y);
        }

        internal static string NextCode(string prefix, IEnumerable<string> existing)
        {
            var used = new HashSet<string>(existing);
            for (int i = 1; ; i++) if (!used.Contains(prefix + i.ToString("00"))) return prefix + i.ToString("00");
        }

        internal string BeamCaption(string group)
        {
            var members = Beams.Where(b => b.Group == group).ToArray();
            var sizes = string.Join("/", members.Select(b => (b.Width/10).ToString("0.##",CultureInfo.InvariantCulture)+"x"+(b.Depth/10).ToString("0.##",CultureInfo.InvariantCulture)).Distinct());
            return members.First().Code + "(" + sizes + ").L=" +
                StructuralDetails.Protocol.BeamMeasures.DisplayLength(BeamConnections.Length(this,members)).ToString("0", CultureInfo.InvariantCulture);
        }

        internal string SlabCaption(Zone zone) => zone.Code + " " +
            ((zone.Top ?? Top) / 1000).ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture) +
            " S=" + (zone.Depth ?? SlabDepth).ToString("0.##", CultureInfo.InvariantCulture);
    }
}
