using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BeamSlab
{
    internal sealed class PlanPreview : FrameworkElement
    {
        readonly Panel panel;
        double scale = .06;
        Vector shift = new Vector(50, 400);
        Point? anchor, cursor, down;
        Point[] grips = Array.Empty<Point>();
        Member drag;
        int grip;
        int snapChoice;
        Point last;
        bool pan;
        string distanceText = "";
        string endpointId;
        string movingId;
        string snapKind="";
        int endpointGrip;
        internal bool Snap = true, Ortho = true;
        internal string Mode = "select";
        internal readonly List<Point> Points = new List<Point>();
        internal List<PlanGeometry.Edge> Edges = new List<PlanGeometry.Edge>();
        static readonly Brush Background = Brush("#101720"), Axis = Brush("#776051"), Muted = Brush("#8297b0"),
            Main = Brush("#94b9ff"), Hidden = Brush("#e1c080"), Step = Brush("#8acbb0"), Opening = Brush("#c3a9ef"),
            Selection = Brushes.Gold, Fill = Brush("#402b4b6d"), Lowered = Brush("#404c946a"), Cutout = Brush("#405b4580"),
            SelectedFill = Brush("#286998df"), Existing = Brush("#dd984c");
        static Brush Brush(string s)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(s);
            b.Freeze();
            return b;
        }
        internal static Brush BeamTagBrush(bool primary,bool selected)=>selected?Selection:primary?Step:Main;

        internal PlanPreview(Panel panel)
        {
            this.panel = panel;
            Focusable = true;
            ClipToBounds = true;
        }

        Point ToScreen(Point p) => new Point(p.X * scale + shift.X, shift.Y - p.Y * scale);
        Point ToPlan(Point p) => new Point((p.X - shift.X) / scale, (shift.Y - p.Y) / scale);

        internal void Fit(bool selected = false)
        {
            var traces = (selected ? panel.Plan.Beams.Where(b => panel.Selection.Contains(b.Id)) : panel.Plan.Beams)
                .SelectMany(PlanGeometry.Outline).ToList();
            if (!selected || traces.Count == 0)
                traces.AddRange(panel.Plan.Axes.Concat(panel.Plan.Background).Concat(panel.Plan.AllBorders.SelectMany(x => x)));
            if (ActualWidth < 50 || ActualHeight < 50 || traces.Count == 0) return;
            var bounds = PlanGeometry.Path(traces.Select(t => new List<Trace> { t }), false).Bounds;
            double margin = panel.Plan.ShowAxes || panel.Plan.ShowAxisDimensions ? 220 : 40;
            scale = Math.Min((ActualWidth - margin) / Math.Max(1, bounds.Width), (ActualHeight - margin) / Math.Max(1, bounds.Height));
            scale = Math.Max(.00001, Math.Min(10, scale));
            shift = new Vector(ActualWidth / 2 - (bounds.X + bounds.Width / 2) * scale, ActualHeight / 2 + (bounds.Y + bounds.Height / 2) * scale);
            InvalidateVisual();
        }

        internal void ChangeMode(string mode)
        {
            Mode = mode;
            snapChoice=0;
            anchor = null;
            distanceText = "";
            endpointId = null;movingId=null;
            Points.Clear();
            Focus();
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Background, null, new Rect(RenderSize));
            var world = new MatrixTransform(scale, 0, 0, -scale, shift.X, shift.Y);
            dc.PushTransform(world);
            var normal = 1.25 / scale;
            void Stroke(Trace trace, Brush color, DashStyle dash = null)
            {
                var pen = new Pen(color, normal) { DashStyle = dash ?? DashStyles.Solid };
                if (trace.IsArc) dc.DrawGeometry(null, pen, PlanGeometry.Path(new[] { new List<Trace> { trace } }, false));
                else dc.DrawLine(pen, trace.A, trace.B);
            }
            if (panel.Filter != "Dầm")
            {
                var slabColors=SlabPreviewColors.Read(panel.Plan);
                if (panel.Filter != "Ô chờ")
                    foreach (var zone in panel.Plan.Zones)
                        dc.DrawGeometry(slabColors.TryGetValue(SlabPreviewColors.Level(zone.Top??panel.Plan.Top),out var color)?color:Fill, null, PlanGeometry.Path(zone.Loops));
                if (panel.Filter != "Sàn" && panel.Plan.ShowHatches)
                    foreach (var opening in panel.Plan.Openings)
                    {
                        var band=PlanGeometry.Path(PlanGeometry.HatchLoops(opening,panel.Plan));
                        if(band.IsEmpty())continue;
                        dc.DrawGeometry(Cutout,new Pen(Opening,.6/scale),band);
                        dc.PushClip(band);
                        var box=band.Bounds;double step=8/scale;
                        for(double x=box.Left-box.Height;x<box.Right;x+=step)
                            dc.DrawLine(new Pen(Opening,.6/scale),new Point(x,box.Bottom),new Point(x+box.Height,box.Top));
                        dc.Pop();
                    }
            }
            foreach(var beam in panel.Plan.Beams.Where(b=>Math.Abs(b.Top-panel.Plan.Top)>.05))
                dc.DrawGeometry(Brush("#24c88a67"),null,PlanGeometry.Path(new[]{PlanGeometry.Outline(beam)}));
            foreach (var b in panel.Plan.Beams.Where(b => panel.Selection.Contains(b.Id)))
                dc.DrawGeometry(SelectedFill, null, PlanGeometry.Path(new[]{PlanGeometry.Outline(b)}));
            foreach(var zone in panel.Plan.Zones.Concat(panel.Plan.Openings).Where(z=>panel.Selection.Contains(z.Id)))
                dc.DrawGeometry(SelectedFill,null,PlanGeometry.Path(zone.Loops));
            if (panel.Plan.ShowBackground) foreach (var t in panel.Plan.Background) Stroke(t, Existing);
            foreach(var t in panel.Plan.Columns.SelectMany(c=>c))Stroke(t,Step);
            foreach(var t in panel.Plan.WallReviewLines)Stroke(t,Brushes.OrangeRed,DashStyles.Dash);
            if (panel.Plan.ShowAxes) foreach (var t in panel.Plan.Axes) Stroke(t, HighlightAxes.Contains(AxisScope.Key(t))?Selection:panel.Plan.AxisIssueKeys.Contains(AxisScope.Key(t))?Brushes.OrangeRed:Muted, DashStyles.DashDot);
            if (panel.Plan.ShowCenters)
                foreach (var b in panel.Plan.Beams) Stroke(b.Route.Offset(b.Shift), Muted, DashStyles.DashDot);
            foreach (var edge in Edges)
            {
                if (panel.Filter == "Dầm" && edge.Role != "visible" && edge.Role != "hidden") continue;
                if (panel.Filter == "Ô chờ" && edge.Role != "opening") continue;
                var brush = edge.Role == "hidden" ? Hidden : edge.Role == "opening" ? Opening :
                    edge.Role == "step" || edge.Role == "thickness" ? Step : Main;
                Stroke(edge.Curve, brush, edge.Role == "hidden" ? DashStyles.Dash : null);
            }
            foreach (var b in panel.Plan.Beams.Where(b => panel.Selection.Contains(b.Id)))
                foreach (var t in PlanGeometry.Outline(b)) Stroke(t, Selection);
            foreach (var z in panel.Plan.Zones.Concat(panel.Plan.Openings).Where(z => panel.Selection.Contains(z.Id)))
                foreach (var t in z.Loops.SelectMany(x => x)) Stroke(t, Selection);
            if (Points.Count > 1)
                for (int i = 1; i < Points.Count; i++) dc.DrawLine(new Pen(Selection, normal), Points[i - 1], Points[i]);
            if (cursor.HasValue && (anchor.HasValue || Points.Count > 0))
                dc.DrawLine(new Pen(Selection, normal) { DashStyle = DashStyles.Dash }, anchor ?? Points.Last(), cursor.Value);
            dc.Pop();
            DrawAxes(dc);

            void Label(string text, Point p, Brush brush)
            {
                var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"),
                    Math.Max(11,Math.Min(32,2.5 * panel.Plan.Scale * scale)), brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(formatted, ToScreen(p));
            }
            Point Position(string id, Point natural) => panel.Plan.Labels.TryGetValue(id, out var p) ? p : natural;
            if (panel.Plan.ShowBeamLabels && (panel.Filter == "Tất cả" || panel.Filter == "Dầm"))
                foreach (var item in panel.Plan.Beams.Where(panel.Plan.BeamLabelsVisible).GroupBy(b => b.Group))
                {
                    var b = item.First();
                    Label(panel.Plan.BeamCaption(b.Group), Position(b.Group, BeamClassification.LabelPoint(panel.Plan,b.Group)),
                        BeamTagBrush(BeamRoles.Role(panel.Plan,b)=="Chính",item.Any(m=>panel.Selection.Contains(m.Id))));
                }
            if (panel.Plan.ShowSlabLabels && (panel.Filter == "Tất cả" || panel.Filter == "Sàn"))
                foreach (var z in panel.Plan.Zones)
                    Label(panel.Plan.SlabCaption(z),
                        Position(z.Id, PlanGeometry.LabelPoint(z)), z.NeedsReview || panel.Selection.Contains(z.Id) ? Selection : Main);
            if (panel.Plan.ShowOpeningLabels && (panel.Filter == "Tất cả" || panel.Filter == "Ô chờ"))
                foreach (var z in panel.Plan.Openings)
                    Label(z.Code, Position(z.Id, PlanGeometry.LabelPoint(z)), panel.OpeningWarnings.Contains(z.Id) ? Selection : Opening);
            foreach (var extra in panel.Plan.ExtraLabels)
            {
                var beam = panel.Plan.Beams.FirstOrDefault(b => b.Group == extra.Owner);
                var zone = panel.Plan.Zones.Concat(panel.Plan.Openings).FirstOrDefault(z => z.Id == extra.Owner);
                if (beam != null && panel.Plan.BeamLabelsVisible(beam) && (panel.Filter == "Tất cả" || panel.Filter == "Dầm"))
                    Label(panel.Plan.BeamCaption(beam.Group), extra.Position, BeamTagBrush(BeamRoles.Role(panel.Plan,beam)=="Chính",panel.Selection.Contains(beam.Id)));
                if (zone != null && (zone.Kind == ZoneKind.Opening ? panel.Plan.ShowOpeningLabels : panel.Plan.ShowSlabLabels) &&
                    (panel.Filter == "Tất cả" || panel.Filter == (zone.Kind == ZoneKind.Opening ? "Ô chờ" : "Sàn")))
                    Label(zone.Kind==ZoneKind.Opening ? zone.Code : panel.Plan.SlabCaption(zone), extra.Position, zone.Kind == ZoneKind.Opening ? Opening : Main);
            }
            drag = panel.Plan.Beams.FirstOrDefault(x => panel.Selection.Contains(x.Id));
            grips = drag == null ? Array.Empty<Point>() : new[] { drag.Route.A, drag.Route.At(.5), drag.Route.B }.Select(ToScreen).ToArray();
            foreach (var p in grips) dc.DrawRectangle(Selection, null, new Rect(p - new Vector(3, 3), new Size(6, 6)));
            if (cursor.HasValue && Snap)
            {
                var p = ToScreen(cursor.Value);
                if(snapKind.Length>0)Label(snapKind,cursor.Value+new Vector(8/scale,10/scale),Selection);
                dc.DrawRectangle(null, new Pen(Selection, 1), new Rect(p - new Vector(4, 4), new Size(8, 8)));
            }
            if (anchor.HasValue)
                dc.DrawText(new FormattedText((movingId!=null?"Khoảng dịch chuyển: ":"Chiều dài: ") + (distanceText.Length == 0 ? "nhập mm rồi Enter" : distanceText + " mm · Enter"),
                    CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 14, Selection,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip), new Point(15, Math.Max(10, ActualHeight - 35)));
            if (down.HasValue && Mode == "select" && grip == 0)
            {
                var rect = new Rect(down.Value, last);
                if (rect.Width > 4 && rect.Height > 4) dc.DrawRectangle(null, new Pen(Main, 1) { DashStyle = DashStyles.Dash }, rect);
            }
            if (panel.Plan.Beams.Count == 0 && panel.Plan.Axes.Count == 0)
                Label("Quét nhận trục hoặc Vẽ Dầm để bắt đầu", ToPlan(new Point(18, 21)), Main);
        }

        internal List<Tuple<Point,Point>> AxisMeasures()
        {
            var groups = AxisFamilies();
            var result=new List<Tuple<Point,Point>>();
            foreach(var family in groups)
            {
                if(family.Select(AxisScope.Key).Distinct().Count()<2) continue;
                var points=AxisDimensionNodes(family);
                for(int i=1;i<points.Length;i++) result.Add(Tuple.Create(points[i-1],points[i]));
                result.Add(Tuple.Create(points[0],points.Last()));
            }
            return result;
        }

        Trace[][] AxisFamilies()
        {
            var axes=AxisScope.Segments(panel.Plan.Axes).ToArray();
            var vertical=axes.Where(t=>Math.Abs(t.B.Y-t.A.Y)>Math.Abs(t.B.X-t.A.X)).OrderBy(t=>t.At(.5).X).ToArray();
            var horizontal=axes.Except(vertical).OrderBy(t=>t.At(.5).Y).ToArray();
            return new[]{vertical,horizontal};
        }
        static Point[] AxisDimensionNodes(Trace[] family)
        {
            var lines=family.GroupBy(AxisScope.Key).Select(g=>g.First()).ToArray();if(lines.Length==0)return Array.Empty<Point>();
            var d=(lines[0].B-lines[0].A)/lines[0].Length;var origin=lines[0].A;
            return lines.Select(t=>t.A+d*Vector.Multiply(origin-t.A,d)).ToArray();
        }
        internal readonly HashSet<string> HighlightAxes=new HashSet<string>();

        void DrawAxes(DrawingContext dc)
        {
            if(!panel.Plan.ShowAxes && !panel.Plan.ShowAxisDimensions) return;
            var pen=new Pen(Main,.9);
            void Text(string value,Point p,double angle=0)
            {
                var text=new FormattedText(value,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,Main,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.PushTransform(new RotateTransform(angle,p.X,p.Y));
                dc.DrawText(text,new Point(p.X-text.Width/2,p.Y-text.Height/2));
                dc.Pop();
            }
            void Measure(Point a,Point b,Vector offset)
            {
                var start=ToScreen(a);var end=ToScreen(b);
                var x=start+offset;var y=end+offset;
                dc.DrawLine(pen,start,x);dc.DrawLine(pen,end,y);dc.DrawLine(pen,x,y);
                foreach(var p in new[]{x,y}) dc.DrawLine(pen,p-new Vector(3,-3),p+new Vector(3,-3));
                double angle=Math.Atan2(y.Y-x.Y,y.X-x.X)*180/Math.PI;
                if(angle>90)angle-=180;
                if(angle< -90)angle+=180;
                var middle=x+(y-x)/2;
                Text((b-a).Length.ToString("0.##"),middle+new Vector(offset.X==0?0:-9,offset.X==0?-9:0),angle);
            }
            var families=AxisFamilies();
            for(int f=0;f<families.Length;f++)
            {
                var axes=families[f];
                for(int i=0;i<axes.Length;i++)
                {
                    var t=axes[i];var a=ToScreen(t.A);var b=ToScreen(t.B);
                    var direction=b-a;
                    if(direction.Length<1)direction=f==0?new Vector(0,-1):new Vector(1,0);
                    direction.Normalize();
                    // Heads are placed at actual source endpoints; no grid-wide extension.
                    if(panel.Plan.ShowAxes)
                    {
                        var key=AxisScope.Key(t);var selected=HighlightAxes.Contains(key);var issue=panel.Plan.AxisIssueKeys.Contains(key);
                        dc.DrawLine(new Pen(selected?Selection:issue?Brushes.OrangeRed:Muted,selected||issue?2.2:.8){DashStyle=DashStyles.DashDot},a,b);
                        var source=panel.Plan.Axes.FindIndex(a=>!a.IsArc &&
                            Math.Abs(Vector.CrossProduct(t.A-a.A,a.B-a.A))/Math.Max(.001,(a.B-a.A).Length)<.01 &&
                            Math.Abs(Vector.CrossProduct(t.B-t.A,a.B-a.A))/Math.Max(.001,(a.B-a.A).Length*(t.B-t.A).Length)<1e-6);
                        string name=panel.Plan.AxisDisplayName(source);
                        if(string.IsNullOrWhiteSpace(name))name=f==0?(i+1).ToString():AxisName(i);
                        foreach(var p in new[]{a,b}) {dc.DrawEllipse(Background,pen,p,10,10);Text(name,p);}
                    }
                }
                if(!panel.Plan.ShowAxisDimensions || axes.Select(AxisScope.Key).Distinct().Count()<2)continue;
                var nodes=AxisDimensionNodes(axes);
                var directionAlong=ToScreen(nodes.Last())-ToScreen(nodes[0]);
                directionAlong.Normalize();
                var normal=f==0?new Vector(-directionAlong.Y,directionAlong.X):new Vector(directionAlong.Y,-directionAlong.X);
                // Horizontal dimension family goes below; vertical family goes left.
                if(f==0 && normal.Y<0 || f==1 && normal.X>0)normal=-normal;
                for(int i=1;i<nodes.Length;i++)Measure(nodes[i-1],nodes[i],normal*38);
                Measure(nodes[0],nodes.Last(),normal*63);
            }
        }

        static string AxisName(int index)
        {
            string name="";
            do {name=(char)('A'+index%26)+name;index=index/26-1;} while(index>=0);
            return name;
        }

        Point SnapAt(Point p)
        {
            var origin = ToPlan(p);
            var result = origin;
            if (Snap)
            {
                var targets = panel.Plan.Axes.Concat(panel.Plan.Background).Concat(panel.Plan.Beams.SelectMany(PlanGeometry.Outline)).ToArray();
                var points = targets.SelectMany(t =>
                {
                    var v = t.B - t.A;
                    var u = Math.Max(0, Math.Min(1, Vector.Multiply(origin - t.A, v) / v.LengthSquared));
                    if (t.IsArc)
                    {
                        var angle = Math.Atan2((origin - t.Center).Y, (origin - t.Center).X) -
                            Math.Atan2((t.A - t.Center).Y, (t.A - t.Center).X);
                        if (t.Sweep > 0 && angle < 0) angle += Math.PI * 2;
                        if (t.Sweep < 0 && angle > 0) angle -= Math.PI * 2;
                        u = Math.Max(0, Math.Min(1, angle / t.Sweep));
                    }
                    return new[] { t.A, t.B, t.At(.5), t.At(u) };
                }).ToList();
                if(anchor.HasValue)foreach(var target in targets)
                {
                    if(target.IsArc){var v=anchor.Value-target.Center;if(v.Length>1e-9){var q=target.Center+v/v.Length*target.Radius;if(PlanGeometry.Parameter(target,q)>=0 && PlanGeometry.Parameter(target,q)<=1)points.Add(q);}}
                    else {double t=Vector.Multiply(anchor.Value-target.A,target.B-target.A)/(target.B-target.A).LengthSquared;if(t>=0&&t<=1)points.Add(target.At(t));}
                }
                var axes = panel.Plan.Axes.Where(t => !t.IsArc).ToArray();
                for (int i = 0; i < axes.Length; i++)
                    for (int j = i + 1; j < axes.Length; j++)
                    {
                        var a = axes[i]; var b = axes[j];
                        var v = a.B - a.A; var w = b.B - b.A;
                        double cross = v.X * w.Y - v.Y * w.X;
                        if (Math.Abs(cross) < 1e-8) continue;
                        var d = b.A - a.A;
                        double t = (d.X * w.Y - d.Y * w.X) / cross;
                        double s = (d.X * v.Y - d.Y * v.X) / cross;
                        if (t >= 0 && t <= 1 && s >= 0 && s <= 1) points.Add(a.At(t));
                    }
                var closest = points.OrderBy(q => (q - origin).LengthSquared).Take(1).ToArray();
                if (closest.Length == 1 && (ToScreen(closest[0]) - p).Length <= 10)
                {
                    result=closest[0];snapKind=targets.Any(t=>(t.At(.5)-result).Length<.05)?"Trung điểm":
                        anchor.HasValue && targets.Any(t=>Math.Abs(Vector.Multiply(result-anchor.Value,t.At(.501)-t.At(.499)))<.01)?"Vuông góc":"Bắt điểm";
                }else snapKind="";
            }
            if (anchor.HasValue && Ortho)
            {
                var d = result - anchor.Value;
                result = Math.Abs(d.X) > Math.Abs(d.Y) ? new Point(result.X, anchor.Value.Y) : new Point(anchor.Value.X, result.Y);
            }
            if(Snap && Mode=="beam")result=BeamConnections.Snap(panel.Plan,result,anchor,12/scale,panel.Type.Depth,snapChoice);
            return result;
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            Focus();
            last = e.GetPosition(this);
            if (e.ChangedButton == MouseButton.Middle) { pan = true; CaptureMouse(); e.Handled = true; return; }
            if (e.ChangedButton == MouseButton.Right && Points.Count >= 3) { CommitPolygon(); e.Handled = true; return; }
            if (e.ChangedButton != MouseButton.Left) return;
            var p = SnapAt(last);
            if(movingId!=null){panel.MoveGrip(movingId,2,p);movingId=null;anchor=null;distanceText="";InvalidateVisual();return;}
            if (endpointId != null)
            {
                panel.MoveGrip(endpointId, endpointGrip, p);
                endpointId = null; anchor = null; distanceText = "";
                InvalidateVisual();
                return;
            }
            if (Mode == "beam")
            {
                if (anchor.HasValue)
                {
                    var a = anchor.Value;
                    anchor = null;
                    distanceText = "";
                    panel.AddBeam(new[] { new Trace { A = a, B = p } });
                }
                else anchor = p;
                snapChoice=0;
            }
            else if (Mode == "border" || Mode == "opening")
            {
                if (Points.Count >= 3 && (ToScreen(Points[0]) - last).Length < 10) CommitPolygon();
                else Points.Add(p);
            }
            else if (Mode == "split") panel.SplitAt(p);
            else if (Mode == "label" || Mode == "repeat-label") panel.PlaceLabel(p);
            else if (Mode == "delete-label") panel.RemoveExtraLabel(p, 14 / scale);
            else
            {
                down = last;
                grip = Array.FindIndex(grips, x => (x - last).Length <= 7) + 1;
                CaptureMouse();
            }
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            if (pan) shift += p - last;
            last = p;
            cursor = SnapAt(p);
            InvalidateVisual();
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Middle) pan = false;
            if (e.ChangedButton == MouseButton.Left && down.HasValue)
            {
                var end = e.GetPosition(this);
                var start = down.Value;
                down = null;
                if (grip > 0 && drag != null && (end - start).Length >= 4)
                    panel.MoveGrip(drag.Id, grip, SnapAt(end));
                else if(drag!=null && grip==2)
                {
                    movingId=drag.Id;anchor=drag.Route.At(.5);cursor=anchor;distanceText="";
                }
                else if (drag != null && (grip == 1 || grip == 3))
                {
                    endpointId = drag.Id;
                    endpointGrip = grip;
                    anchor = grip == 1 ? drag.Route.A : drag.Route.B;
                    cursor = anchor;
                    distanceText = "";
                }
                else panel.Pick(ToPlan(start), ToPlan(end), end.X < start.X, Keyboard.Modifiers.HasFlag(ModifierKeys.Control), 9 / scale);
                grip = 0;
            }
            ReleaseMouseCapture();
            InvalidateVisual();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            var screen = e.GetPosition(this);
            var p = ToPlan(screen);
            scale = Math.Max(.00001, Math.Min(20, scale * (e.Delta > 0 ? 1.2 : 1 / 1.2)));
            shift = new Vector(screen.X - p.X * scale, screen.Y + p.Y * scale);
            e.Handled = true;
            InvalidateVisual();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if(e.Key==Key.Delete && Mode=="select"){panel.DeleteSelection();e.Handled=true;return;}
            if(e.Key==Key.Tab && Mode=="beam"){snapChoice++;cursor=SnapAt(last);InvalidateVisual();e.Handled=true;return;}
            if (e.Key == Key.Escape) { ChangeMode("select"); e.Handled = true; }
            if (e.Key == Key.Enter && anchor.HasValue) { CommitDistance(distanceText); e.Handled = true; }
            else if (e.Key == Key.Enter && Points.Count >= 3) { CommitPolygon(); e.Handled = true; }
            else if (e.Key == Key.Back && anchor.HasValue)
            {
                if (distanceText.Length > 0) distanceText = distanceText.Substring(0, distanceText.Length - 1);
                e.Handled = true; InvalidateVisual();
            }
        }

        internal static Point AtDistance(Point origin, Vector direction, double length)
        {
            if (double.IsNaN(length) || double.IsInfinity(length) || length <= 0 || direction.Length < .001)
                throw new InvalidOperationException("Chọn hướng và nhập chiều dài mm > 0.");
            direction.Normalize();
            return origin + direction * length;
        }

        internal void CommitDistance(string text)
        {
            panel.Run(() =>
            {
                if (!anchor.HasValue || !cursor.HasValue) throw new InvalidOperationException("Chọn điểm đầu và hướng trước.");
                if (!double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var length))
                    throw new InvalidOperationException("Nhập số mm hợp lệ.");
                var target = AtDistance(anchor.Value, cursor.Value - anchor.Value, length);
                if(movingId!=null)panel.MoveGrip(movingId,2,target);
                else if (endpointId != null) panel.MoveGrip(endpointId, endpointGrip, target);
                else panel.AddBeam(new[] { new Trace { A = anchor.Value, B = target } }, true);
                endpointId = null;movingId=null;
                anchor = null; distanceText = ""; InvalidateVisual();
            });
        }

        protected override void OnTextInput(TextCompositionEventArgs e)
        {
            if (anchor.HasValue && e.Text.All(c => char.IsDigit(c) || c == '.' || c == ','))
            { distanceText += e.Text; e.Handled = true; InvalidateVisual(); }
            base.OnTextInput(e);
        }

        void CommitPolygon()
        {
            var polygon = PlanGeometry.Ring(Points);
            bool opening = Mode == "opening";
            Points.Clear();
            panel.AddBorder(polygon, opening);
        }
    }
}
