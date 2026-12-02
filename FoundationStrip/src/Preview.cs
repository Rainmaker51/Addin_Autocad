using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace FoundationStrip
{
    internal sealed class Preview : FrameworkElement
    {
        internal Project Model=new Project();
        internal HashSet<string> Selected=new HashSet<string>();
        internal Action SelectionChanged=()=>{};
        internal Action<Action> Edit;
        internal Func<Action,bool> ApplyEdit;
        internal Action<V,V> Draw;
        internal Action<V> Place;internal Action<V> PlaceLabel;internal Action<string,double> Split;internal string SelectedRepeatLabel;
        internal Action<string> Message=delegate{};
        string mode="select";internal string Mode {get=>mode;set{if(mode!=value){first=null;endpointOrigin=null;endpointId=null;distanceText="";}mode=value;}}
        internal bool Snap=true,Ortho=true,ShowBackground=true;
        internal bool ShowLean=true,ShowBase=true,ShowBeam=true;
        double zoom=0.08;V centre;
        Point down,last;V? first,cursor;string dragId,dragKind;bool pan,drag,box;
        string distanceText="",endpointId,endpointKind;V? endpointOrigin;
        internal bool ExactInput {get;private set;}
        Dictionary<string,List<V[]>> outlines=new Dictionary<string,List<V[]>>();
        List<Tuple<V,V>> slopes=new List<Tuple<V,V>>();
        List<V> snaps=new List<V>();
        readonly Dictionary<string,List<Tuple<V,V>>> drawingLines=new Dictionary<string,List<Tuple<V,V>>>();
        List<Tuple<V,V>> snapLines=new List<Tuple<V,V>>();
        internal Preview(){Focusable=true;ClipToBounds=true;MinHeight=100;SizeChanged+=(s,e)=>InvalidateVisual();}
        internal void Refresh(Project model)
        {
            Model=model;Model.ShowDim=false;Selected.RemoveWhere(id=>!model.Footings.Any(f=>f.Id==id));
            outlines.Clear();if(model.Footings.All(f=>f.Length>=1))foreach(var role in new[]{"lean","base","beam"})outlines[role]=Shapes.Union(model.Footings,role);
            slopes=Shapes.SlopeNetwork(model.Footings,model.DetailSettings);
            drawingLines.Clear();foreach(var role in new[]{"lean","base","beam"})drawingLines[role]=Shapes.DrawingLines(model.Footings,role,model.DetailSettings);
            snaps=model.Footings.SelectMany(f=>new[]{f.A,f.B}.Concat(f.Outline("beam")).Concat(f.Outline("base"))).Concat(model.Background.SelectMany(b=>new[]{b.A,b.B})).ToList();
            var lines=model.Background.Select(b=>Tuple.Create(b.A,b.B)).Concat(model.Footings.Select(f=>Tuple.Create(f.A,f.B))).ToList();
            foreach(var f in model.Footings){
                var rings=new List<V[]>{f.Outline("beam"),f.Outline("base")};
                if(f.PadOnly){rings.Add(f.ColumnOutline());rings.Add(f.NeckOutline());snaps.Add(f.ColumnOutline().Aggregate(new V(),(a,b)=>a+b)/4);}
                foreach(var ring in rings)for(int i=0;i<ring.Length;i++){var a=ring[i];var b=ring[(i+1)%ring.Length];snaps.Add(a);snaps.Add((a+b)*.5);lines.Add(Tuple.Create(a,b));}
            }
            if(model.Grid!=null){lines.AddRange(model.Grid.Axes.Select(a=>Tuple.Create(a.A,a.B)));snaps.AddRange(model.Grid.Axes.SelectMany(a=>new[]{a.A,a.B}));}
            snapLines=lines;
            // Cache intersections once per draft change, not in mouse-move handlers.
            if(lines.Count<=500)for(int i=0;i<lines.Count;i++)for(int j=i+1;j<lines.Count;j++){
                var a=lines[i];var b=lines[j];var u=a.Item2-a.Item1;var v=b.Item2-b.Item1;double den=u.Cross(v);if(Math.Abs(den)<1e-9)continue;double t=(b.Item1-a.Item1).Cross(v)/den,s=(b.Item1-a.Item1).Cross(u)/den;if(t>=0&&t<=1&&s>=0&&s<=1)snaps.Add(a.Item1+u*t);
            }
            InvalidateVisual();
        }
        internal void Fit(IEnumerable<Footing> parts=null)
        {
            var p=(parts??Model.Footings).SelectMany(f=>f.Outline("lean")).ToList();
            if(parts==null)p.AddRange(Model.Background.SelectMany(b=>new[]{b.A,b.B}));
            if(parts==null&&Model.Grid!=null)p.AddRange(Model.Grid.Axes.SelectMany(a=>new[]{a.A,a.B}));
            if(p.Count==0){centre=new V();zoom=0.08;}else{double minX=p.Min(v=>v.X),maxX=p.Max(v=>v.X),minY=p.Min(v=>v.Y),maxY=p.Max(v=>v.Y);centre=new V((minX+maxX)/2,(minY+maxY)/2);double margin=Model.Grid!=null&&(Model.ShowAxes||Model.ShowAxisDimensions)?300:100;zoom=Math.Min(Math.Max(100,ActualWidth-margin)/Math.Max(1500,maxX-minX),Math.Max(100,ActualHeight-margin)/Math.Max(1500,maxY-minY));}InvalidateVisual();
        }
        Point Screen(V p)=>new Point((p.X-centre.X)*zoom+ActualWidth/2,ActualHeight/2-(p.Y-centre.Y)*zoom);
        V World(Point p)=>new V((p.X-ActualWidth/2)/zoom+centre.X,(ActualHeight/2-p.Y)/zoom+centre.Y);
        V Snapped(Point p,bool constrain)
        {
            V? anchor=endpointOrigin??first;var f=Model.Footings.FirstOrDefault(x=>x.Id==dragId);if(!endpointOrigin.HasValue&&f!=null&&dragKind=="a")anchor=f.B;if(!endpointOrigin.HasValue&&f!=null&&dragKind=="b")anchor=f.A;return SnapWorld(World(p),constrain&&Ortho?anchor:null,10/zoom);
        }
        internal static V ProjectToSegment(V point,V a,V b){var d=b-a;double t=d.Dot(d)<1e-9?0:Math.Max(0,Math.Min(1,(point-a).Dot(d)/d.Dot(d)));return a+d*t;}
        internal static V Orthogonal(V point,V anchor){var d=point-anchor;return Math.Abs(d.X)>Math.Abs(d.Y)?new V(point.X,anchor.Y):new V(anchor.X,point.Y);}
        internal V SnapWorld(V point,V? anchor,double threshold)
        {
            var p=anchor.HasValue?Orthogonal(point,anchor.Value):point;if(!Snap)return p;
            Func<V,bool> allowed=v=>{if(!anchor.HasValue)return true;return Math.Abs(p.X-anchor.Value.X)<0.001?Math.Abs(v.X-p.X)<0.01:Math.Abs(v.Y-p.Y)<0.01;};
            var candidates=snaps.Where(allowed).OrderBy(v=>(v-p).Length).ToList();if(candidates.Count>0&&(candidates[0]-p).Length<threshold)return candidates[0];
            var projected=snapLines.Select(l=>ProjectToSegment(p,l.Item1,l.Item2)).Where(allowed).OrderBy(v=>(v-p).Length).ToList();return projected.Count>0&&(projected[0]-p).Length<threshold?projected[0]:p;
        }
        Pen Pen(string name,double thickness=1)=>new Pen((Brush)TryFindResource(name)??Brushes.LightSteelBlue,thickness);
        void Line(DrawingContext dc,V a,V b,Pen pen)=>dc.DrawLine(pen,Screen(a),Screen(b));
        void Poly(DrawingContext dc,V[] pts,Pen pen,Brush fill=null){var g=new StreamGeometry();using(var c=g.Open()){c.BeginFigure(Screen(pts[0]),fill!=null,true);c.PolyLineTo(pts.Skip(1).Select(Screen).ToArray(),true,false);}dc.DrawGeometry(fill,pen,g);}
        void Text(DrawingContext dc,string text,Point p,Brush brush,double size=12){dc.DrawText(new FormattedText(text??"",CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip),p);}
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle((Brush)TryFindResource("ToolBackground")??Brushes.Black,null,new Rect(RenderSize));
            var muted=Pen("ToolMuted");var accent=Pen("ToolAccent",1.4);var chosen=new Pen(Brushes.Gold,2);
            if(ShowBackground)foreach(var b in Model.Background)Line(dc,b.A,b.B,new Pen(Brushes.DarkOrange,0.7));
            DrawAxes(dc);
            foreach(var role in new[]{"lean","base","beam"}){
                if(role=="lean"&&!ShowLean||role=="base"&&!ShowBase||role=="beam"&&!ShowBeam)continue;
                List<Tuple<V,V>> strokes;if(drawingLines.TryGetValue(role,out strokes))foreach(var line in strokes)Line(dc,line.Item1,line.Item2,role=="beam"?accent:muted);
            }
            if(Model.ShowSlope)foreach(var l in slopes)Line(dc,l.Item1,l.Item2,new Pen((Brush)TryFindResource("ToolBorder")??Brushes.Gray,0.7));
            foreach(var f in Model.Footings){
                var middle=(f.A+f.B)*0.5;
                if(Model.ShowBeamCenter&&(f.BeamOnly||f.Brick!=null)){var centrePen=Pen("ToolMuted",0.8);centrePen.DashStyle=DashStyles.DashDot;Line(dc,f.A,f.B,centrePen);}
                if(Selected.Contains(f.Id)){Poly(dc,f.Outline(f.PadOnly?"base":"beam"),chosen,new SolidColorBrush(Color.FromArgb(40,148,185,255)));foreach(var end in new[]{f.A,f.B})dc.DrawRectangle(Brushes.Gold,null,new Rect(Screen(end)-new Vector(4,4),new Size(8,8)));}
                var grip=Screen(middle);if(Selected.Contains(f.Id))dc.DrawEllipse(Brushes.Gold,(Pen)null,grip,4,4);
                if(Model.ShowLabel&&Model.IsRepresentative(f)){var p=Screen(middle+f.Offset(f.LabelOffset));Text(dc,f.DisplayLabel,p,Selected.Contains(f.Id)?Brushes.Gold:accent.Brush);}
                if(f.PadOnly){var column=f.ColumnOutline();Poly(dc,column,accent);if(f.Section.Sloped){var neck=f.NeckOutline();Poly(dc,neck,accent);if(Model.ShowSlope)for(int i=0;i<4;i++)Line(dc,f.Outline("base")[i],neck[i],muted);}}
            }
            if(Model.ShowLabel)foreach(var label in Model.RepeatLabels){var f=Model.Footings.FirstOrDefault(v=>v.Id==label.FootingId);if(f!=null)Text(dc,f.DisplayLabel,Screen((f.A+f.B)*.5+f.Offset(label.Offset)),label.Id==SelectedRepeatLabel?Brushes.Gold:accent.Brush);}
            if(first.HasValue&&cursor.HasValue){Line(dc,first.Value,cursor.Value,chosen);Text(dc,(cursor.Value-first.Value).Length.ToString("0.##")+" mm",Screen(cursor.Value)+new Vector(12,12),Brushes.Gold);}
            if(endpointOrigin.HasValue&&cursor.HasValue)Line(dc,endpointOrigin.Value,cursor.Value,chosen);
            if(first.HasValue||endpointOrigin.HasValue)Text(dc,(endpointOrigin.HasValue?"Kéo thêm/bớt: ":"Chiều dài: ")+(distanceText.Length==0?"nhập mm rồi Enter":distanceText+" mm · Enter"),new Point(15,ActualHeight-35),Brushes.Gold,14);
            if(cursor.HasValue&&Snap){var p=Screen(cursor.Value);dc.DrawRectangle(null,accent,new Rect(p-new Vector(4,4),new Size(8,8)));}
            if(box){var r=new Rect(down,last);var pen=new Pen(last.X<down.X?Brushes.LimeGreen:Brushes.DodgerBlue,1){DashStyle=last.X<down.X?DashStyles.Dash:DashStyles.Solid};dc.DrawRectangle(null,pen,r);}
            Text(dc,Mode=="place-pad"?"Móng đơn: chọn tâm · Esc thoát":Mode.StartsWith("draw")?(Mode=="draw-beam"?"Dầm riêng: chọn 2 điểm · Esc hủy":Mode=="draw-stair"?"Dầm chân thang: chọn 2 điểm · Esc hủy":"Vẽ tuyến: chọn 2 điểm · Esc hủy"):"Chọn / Ctrl chọn nhiều · Kéo nút đầu cuối · Chuột giữa pan · Lăn chuột zoom",new Point(12,12),muted.Brush,11);
            if(Model.Footings.Count==0)Text(dc,"Chọn nền từ CAD hoặc Vẽ tuyến để bắt đầu",new Point(20,55),accent.Brush,16);
            if(drag&&cursor.HasValue)Text(dc,"Điểm: "+cursor.Value.X.ToString("0.##")+", "+cursor.Value.Y.ToString("0.##"),new Point(12,ActualHeight-28),Brushes.Gold);
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e){var p=e.GetPosition(this);var before=World(p);zoom=Math.Max(0.00001,Math.Min(20,zoom*Math.Pow(1.15,e.Delta/120.0)));centre+=before-World(p);InvalidateVisual();e.Handled=true;}
        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            Focus();down=last=e.GetPosition(this);if(e.ChangedButton==MouseButton.Middle){pan=true;CaptureMouse();return;}
            if(e.ChangedButton!=MouseButton.Left)return;
            var p=Snapped(down,Mode.StartsWith("draw")||endpointOrigin.HasValue);
            if(endpointOrigin.HasValue){try{CommitEndpoint(p,false);}catch(Exception ex){Message(ex.Message);}return;}
            if(Mode=="place-pad"){Place?.Invoke(p);InvalidateVisual();return;}
            if(Mode=="place-label"){PlaceLabel?.Invoke(p);InvalidateVisual();return;}
            if(Mode.StartsWith("draw")){if(!first.HasValue)first=p;else if((p-first.Value).Length>=1){var start=first.Value;first=null;Draw?.Invoke(start,p);}InvalidateVisual();return;}
            if(Mode=="split"){var member=Hit(p);if(member!=null)Split?.Invoke(member.Id,(ProjectToSegment(p,member.A,member.B)-member.A).Length);return;}
            if(Mode=="select"&&BeginLabelDrag(down))return;
            if(Mode=="select"&&(Keyboard.Modifiers&ModifierKeys.Control)==0&&BeginCenterDrag(down))return;
            var selected=Model.Footings.Where(f=>Selected.Contains(f.Id)).ToList();
            if(Mode=="select")foreach(var f in selected){if((Screen(f.A)-down).Length<9){dragId=f.Id;dragKind="a";break;}if((Screen(f.B)-down).Length<9){dragId=f.Id;dragKind="b";break;}}
            if(dragId!=null){drag=true;CaptureMouse();return;}
            var hit=Hit(p);if(hit?.MergeId!=null&&Mode=="label")hit=Model.Footings.First(f=>f.MergeId==hit.MergeId);
            if(hit!=null){if((Keyboard.Modifiers&ModifierKeys.Control)!=0){var unit=Model.ExpandComponents(new[]{hit.Id});if(unit.All(Selected.Contains))Selected.ExceptWith(unit);else Selected.UnionWith(unit);}else if(!Selected.Contains(hit.Id)){Selected=Model.ExpandComponents(new[]{hit.Id});}SelectionChanged();if(Mode=="move"||Mode=="label"){drag=true;dragId=hit.Id;dragKind=Mode;CaptureMouse();}}
            else{if((Keyboard.Modifiers&ModifierKeys.Control)==0)Selected.Clear();box=true;CaptureMouse();SelectionChanged();}InvalidateVisual();
        }
        Footing Hit(V p)=>Model.Footings.OrderBy(f=>V.Distance(p,f.A,f.B)).FirstOrDefault(f=>Shapes.Polygon(f.Outline("base")).FillContains(new Point(p.X,p.Y))||V.Distance(p,f.A,f.B)*zoom<8);
        internal bool BeginLabelDrag(Point point)
        {
            if(!Model.ShowLabel)return false;
            foreach(var label in Model.RepeatLabels.AsEnumerable().Reverse()){
                var f=Model.Footings.FirstOrDefault(v=>v.Id==label.FootingId);if(f==null)continue;var origin=Screen((f.A+f.B)*.5+f.Offset(label.Offset));var size=new FormattedText(f.DisplayLabel,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);
                if(!new Rect(origin-new Vector(3,3),new Size(size.Width+6,size.Height+6)).Contains(point))continue;SelectedRepeatLabel=label.Id;Selected=Model.ExpandComponents(new[]{f.Id});SelectionChanged();down=point;dragId=label.Id;dragKind="repeat-label";drag=true;CaptureMouse();return true;
            }SelectedRepeatLabel=null;
            var hit=Model.Footings.Where(f=>Model.IsRepresentative(f)).Reverse().FirstOrDefault(f=>{var origin=Screen((f.A+f.B)*.5+f.Offset(f.LabelOffset));var text=new FormattedText(f.DisplayLabel,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);return new Rect(origin-new Vector(3,3),new Size(text.Width+6,text.Height+6)).Contains(point);});
            if(hit==null)return false;Selected=Model.ExpandComponents(new[]{hit.Id});SelectionChanged();down=point;dragId=hit.Id;dragKind="label";drag=true;CaptureMouse();InvalidateVisual();return true;
        }
        internal bool BeginCenterDrag(Point point)
        {
            var hit=Model.Footings.Where(f=>Selected.Contains(f.Id)).OrderBy(f=>(Screen((f.A+f.B)*.5)-point).Length).FirstOrDefault(f=>(Screen((f.A+f.B)*.5)-point).Length<9);if(hit==null)return false;down=point;if(!Selected.Contains(hit.Id)){Selected=Model.ExpandComponents(new[]{hit.Id});SelectionChanged();}dragId=hit.Id;dragKind="move";drag=true;CaptureMouse();InvalidateVisual();return true;
        }
        internal void FinishDrag(V end)
        {
            if(drag&&dragKind=="repeat-label"){var labelId=dragId;var repeatDelta=end-World(down);Edit?.Invoke(()=>{var label=Model.RepeatLabels.Single(v=>v.Id==labelId);var f=Model.Footings.Single(v=>v.Id==label.FootingId);label.Offset+=new V(repeatDelta.Dot(f.Direction),repeatDelta.Dot(f.N));});drag=false;dragId=null;ReleaseMouseCapture();return;}
            if(!drag||dragId==null)return;var id=dragId;var kind=dragKind;var delta=end-World(down);Edit?.Invoke(()=>{foreach(var f in Model.Footings.Where(f=>kind=="move"?Selected.Contains(f.Id):f.Id==id)){
                if(kind=="a")Model.MoveEndpoint(f.Id,true,end);else if(kind=="b")Model.MoveEndpoint(f.Id,false,end);else if(kind=="move"){f.A+=delta;f.B+=delta;}else if(kind=="label")f.LabelOffset+=new V(delta.Dot(f.Direction),delta.Dot(f.N));
            }});drag=false;dragId=null;ReleaseMouseCapture();
        }
        protected override void OnMouseMove(MouseEventArgs e){var p=e.GetPosition(this);if(pan){var a=World(last);var b=World(p);centre+=a-b;}last=p;cursor=Snapped(p,Mode.StartsWith("draw")||endpointOrigin.HasValue||dragKind=="a"||dragKind=="b");InvalidateVisual();}
        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            var end=Snapped(e.GetPosition(this),dragKind=="a"||dragKind=="b");
            if(drag&&dragId!=null&&(dragKind=="a"||dragKind=="b")&&(e.GetPosition(this)-down).Length<4){var f=Model.Footings.Single(x=>x.Id==dragId);endpointId=dragId;endpointKind=dragKind;endpointOrigin=dragKind=="a"?f.A:f.B;cursor=endpointOrigin;distanceText="";drag=false;dragId=null;ReleaseMouseCapture();InvalidateVisual();return;}
            if(drag&&dragId!=null)FinishDrag(end);
            if(box){var rect=new Rect(down,e.GetPosition(this));bool crossing=e.GetPosition(this).X<down.X;foreach(var f in Model.Footings){var poly=f.Outline("base").Select(Screen).ToArray();bool include=poly.All(rect.Contains);if(crossing){var g=Shapes.Polygon(poly.Select(p=>new V(p.X,p.Y)));include=g.FillContainsWithDetail(new RectangleGeometry(rect))!=IntersectionDetail.Empty;}if(include)Selected.Add(f.Id);}SelectionChanged();}
            pan=drag=box=false;dragId=null;ReleaseMouseCapture();InvalidateVisual();
        }
        internal static V AtDistance(V origin,V direction,double length){if(double.IsNaN(length)||double.IsInfinity(length)||length<=0||direction.Length<.001)throw new InvalidOperationException("Chọn hướng và nhập chiều dài mm > 0.");return origin+direction.Unit()*length;}
        void CommitEndpoint(V point,bool exact){var id=endpointId;var kind=endpointKind;ExactInput=exact;try{Action update=()=>{var f=Model.Footings.Single(x=>x.Id==id);if((point-(kind=="a"?f.B:f.A)).Length<1)throw new InvalidOperationException("Chiều dài còn lại phải ≥ 1 mm.");Model.MoveEndpoint(f.Id,kind=="a",point);if(exact)f.KeepEndpoints=true;};if(ApplyEdit!=null){if(!ApplyEdit(update))throw new InvalidOperationException("Không thể cập nhật đầu tuyến; xem thông báo kiểm tra.");}else Edit?.Invoke(update);endpointOrigin=null;endpointId=null;distanceText="";}finally{ExactInput=false;}InvalidateVisual();}
        internal bool CommitDistance(string text)
        {
            try{double length;if(!double.TryParse(text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out length))throw new InvalidOperationException("Nhập số mm hợp lệ.");var origin=endpointOrigin??first;if(!origin.HasValue||!cursor.HasValue)throw new InvalidOperationException("Chọn điểm đầu và hướng trước.");var target=AtDistance(origin.Value,cursor.Value-origin.Value,length);
                if(endpointOrigin.HasValue)CommitEndpoint(target,true);else{ExactInput=true;try{Draw?.Invoke(first.Value,target);first=null;distanceText="";}finally{ExactInput=false;}}InvalidateVisual();return true;
            }catch(Exception ex){Message(ex.Message);return false;}
        }
        protected override void OnTextInput(TextCompositionEventArgs e){if(first.HasValue||endpointOrigin.HasValue){if(e.Text.All(c=>char.IsDigit(c)||c=='.'||c==',')){distanceText+=e.Text;e.Handled=true;InvalidateVisual();}}base.OnTextInput(e);}
        protected override void OnKeyDown(KeyEventArgs e){if(e.Key==Key.Escape){first=null;endpointOrigin=null;endpointId=null;distanceText="";Mode="select";pan=drag=box=false;dragId=null;ReleaseMouseCapture();InvalidateVisual();e.Handled=true;}else if((first.HasValue||endpointOrigin.HasValue)&&e.Key==Key.Enter){CommitDistance(distanceText);e.Handled=true;}else if((first.HasValue||endpointOrigin.HasValue)&&e.Key==Key.Back){if(distanceText.Length>0)distanceText=distanceText.Substring(0,distanceText.Length-1);e.Handled=true;InvalidateVisual();}base.OnKeyDown(e);}
        internal List<Tuple<V,V>> AxisMeasures()
        {
            var measures=new List<Tuple<V,V>>();if(Model.Grid==null)return measures;var grid=Model.Grid;
            foreach(bool vertical in new[]{true,false}){var axes=grid.Axes.Where(a=>a.Vertical==vertical).ToList();var cross=grid.Axes.FirstOrDefault(a=>a.Vertical!=vertical);if(cross==null||axes.Count<2)continue;var nodes=axes.Select(a=>grid.Node(a,cross)).ToList();for(int i=1;i<nodes.Count;i++)measures.Add(Tuple.Create(nodes[i-1],nodes[i]));measures.Add(Tuple.Create(nodes.First(),nodes.Last()));}return measures;
        }
        void DrawAxes(DrawingContext dc)
        {
            var grid=Model.Grid;if(grid==null||!Model.ShowAxes&&!Model.ShowAxisDimensions)return;
            if(grid.Axes.Count(a=>a.Vertical)<2||grid.Axes.Count(a=>!a.Vertical)<2)return;
            var pen=Pen("ToolAccent",0.9);var axisPen=Pen("ToolMuted",0.8);axisPen.DashStyle=DashStyles.DashDot;
            double width=Model.Footings.Count==0?0:Model.Footings.Max(f=>f.Section.Width)/2;
            var centreGrid=grid.DefaultBoundary().Aggregate(new V(),(sum,p)=>sum+p)*0.25;
            foreach(bool vertical in new[]{true,false}){
                var axes=grid.Axes.Where(a=>a.Vertical==vertical).ToList();var others=grid.Axes.Where(a=>a.Vertical!=vertical).ToList();if(axes.Count<2||others.Count<2)continue;
                if(Model.ShowAxes)foreach(var axis in axes){var nodes=grid.Nodes(axis);if(nodes.Count<2)continue;var a=nodes.First();var b=nodes.Last();var direction=(b-a).Unit();if(!AxisPlan.OnSegment(axis,grid.Node(axis,others.First()))||!AxisPlan.OnSegment(axis,grid.Node(axis,others.Last()))){a=axis.A;b=axis.B;}else{a-=direction*(width+90/zoom);b+=direction*(width+90/zoom);}Line(dc,a,b,axisPen);foreach(var endpoint in new[]{a,b}){var screen=Screen(endpoint);dc.DrawEllipse((Brush)TryFindResource("ToolBackground"),pen,screen,10,10);Text(dc,axis.Label,screen+new Vector(-4,-7),pen.Brush,11);}}
                if(Model.ShowAxisDimensions){var nodes=axes.Select(a=>grid.Node(a,others.First())).ToList();var normal=(nodes.Last()-nodes.First()).Unit().Normal();if((centreGrid-(nodes.First()+nodes.Last())*0.5).Dot(normal)>0)normal=normal*-1;
                    for(int i=1;i<nodes.Count;i++)DrawMeasure(dc,nodes[i-1],nodes[i],normal*(width+40/zoom),pen);
                    DrawMeasure(dc,nodes.First(),nodes.Last(),normal*(width+65/zoom),pen);
                }
            }
        }
        void DrawMeasure(DrawingContext dc,V a,V b,V offset,Pen pen)
        {
            Line(dc,a,a+offset,pen);Line(dc,b,b+offset,pen);Line(dc,a+offset,b+offset,pen);var sa=Screen(a+offset);var sb=Screen(b+offset);
            foreach(var p in new[]{sa,sb})dc.DrawLine(pen,p+new Vector(-3,3),p+new Vector(3,-3));
            var middle=new Point((sa.X+sb.X)/2,(sa.Y+sb.Y)/2);double angle=Math.Atan2(sb.Y-sa.Y,sb.X-sa.X)*180/Math.PI;if(angle>90)angle-=180;if(angle< -90)angle+=180;
            var text=new FormattedText((b-a).Length.ToString("0.##",CultureInfo.CurrentCulture),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,pen.Brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);dc.PushTransform(new RotateTransform(angle,middle.X,middle.Y));dc.DrawText(text,new Point(middle.X-text.Width/2,middle.Y-text.Height-3));dc.Pop();
        }
    }
    internal sealed class SectionPreview : FrameworkElement
    {
        internal Section Section=new Section();
        internal BrickProfile Brick;
        internal bool BeamOnly;
        internal bool PadOnly;
        internal PadColumn Pad=new PadColumn();
        internal SectionPreview(){Width=200;Height=140;ClipToBounds=true;}
        protected override void OnRender(DrawingContext dc)
        {
            var s=Section;if(s.Validate()!=null)return;
            if(PadOnly){var column=Pad??new PadColumn();double left=column.Position!="center"&&column.SideX<0?0:s.Overhang,right=column.Position!="center"&&column.SideX>0?0:s.Overhang;double k=Math.Min(160/(s.Width+left+right),95/(s.Height+s.Lean));double x=20+left*k,y=125-s.Lean*k;double neck=Math.Min(s.Width,column.X+80),nx=column.Position=="center"?(s.Width-neck)/2:column.SideX<0?0:s.Width-neck;Func<double,double,Point> padPoint=(a,b)=>new Point(x+a*k,y-b*k);var pen=new Pen((Brush)TryFindResource("ToolAccent")??Brushes.LightBlue,1.4);var geometry=new StreamGeometry();using(var c=geometry.Open()){c.BeginFigure(padPoint(0,0),false,true);c.PolyLineTo(new[]{padPoint(s.Width,0),padPoint(s.Width,s.Edge),padPoint(nx+neck,s.Sloped?s.Root:s.Height),padPoint(nx+neck,s.Height),padPoint(nx,s.Height),padPoint(nx,s.Sloped?s.Root:s.Height),padPoint(0,s.Edge)},true,false);}dc.DrawGeometry(null,pen,geometry);if(s.Lean>0)dc.DrawRectangle(null,new Pen((Brush)TryFindResource("ToolMuted")??Brushes.Gray,1),new Rect(padPoint(-left,0),padPoint(s.Width+right,-s.Lean)));dc.DrawText(new FormattedText("Móng đơn B"+s.Width+" · H"+s.Height+" · "+column.Label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,pen.Brush,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(4,5));return;}
            if(Brick!=null){var b=Brick;double k=Math.Min(160.0/(b.Width+2*b.Overhang),95.0/(b.Height+b.Lean));double x=20+(b.Template==2?(b.Width-b.Beam)/2+b.Overhang:0)*k,y=125-b.Lean*k;var pen=new Pen((Brush)TryFindResource("ToolAccent"),1);double top=y-b.Height*k;dc.DrawRectangle(null,pen,new Rect(x,top,b.Beam*k,b.BeamHeight*k));top+=b.BeamHeight*k;foreach(var c in b.Courses){double left=b.Template==2?x+(b.Beam-c.Width)*k/2:x;dc.DrawRectangle(null,pen,new Rect(left,top,c.Width*k,c.Height*k));top+=c.Height*k;}double baseLeft=b.Template==2?x+(b.Beam-b.Width)*k/2-b.Overhang*k:x;dc.DrawRectangle(null,new Pen((Brush)TryFindResource("ToolMuted"),1),new Rect(baseLeft,y,(b.Width+(b.Template==2?2:1)*b.Overhang)*k,b.Lean*k));dc.DrawText(new FormattedText("Móng gạch · "+b.Width+" × "+b.Height,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,pen.Brush,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(8,5));return;}
            if(BeamOnly||PadOnly){var brushBeam=(Brush)TryFindResource("ToolAccent")??Brushes.LightBlue;double left=s.Side==-1?0:s.Overhang,right=s.Side==1?0:s.Overhang;double k=Math.Min(160.0/(s.Beam+left+right),95.0/(s.Height+s.Lean));double x=20+left*k,y=125-s.Lean*k;dc.DrawRectangle(null,new Pen(brushBeam,1.5),new Rect(x,y-s.Height*k,s.Beam*k,s.Height*k));if(s.Lean>0)dc.DrawRectangle(null,new Pen((Brush)TryFindResource("ToolMuted"),1),new Rect(20,y,(s.Beam+left+right)*k,s.Lean*k));dc.DrawText(new FormattedText((PadOnly?"Móng B ":"Dầm ")+s.Beam+" × "+s.Height+" · lót "+s.Lean,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,brushBeam,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(8,5));return;}
            double scale=Math.Min(Math.Max(50,ActualWidth-45)/(s.Width+2*s.Overhang),100.0/(s.Height+s.Lean));
            double bx=25+(s.Side==-1?0:s.Side==1?s.Width-s.Beam:(s.Width-s.Beam)/2)*scale;
            Func<double,double,Point> p=(x,y)=>new Point(25+x*scale,125-y*scale);
            var g=new StreamGeometry();using(var c=g.Open()){
                c.BeginFigure(p(0,0),false,true);var left=(bx-25)/scale;var pts=new[]{p(s.Width,0),p(s.Width,s.Edge),p(left+s.Beam,s.Sloped?s.Root:s.Edge),p(left+s.Beam,s.Height),p(left,s.Height),p(left,s.Sloped?s.Root:s.Edge),p(0,s.Edge)};c.PolyLineTo(pts,true,false);
            }
            var brush=(Brush)TryFindResource("ToolAccent")??Brushes.LightBlue;dc.DrawGeometry(null,new Pen(brush,1.5),g);
            double l=s.Side==-1?0:s.Overhang,r=s.Side==1?0:s.Overhang;dc.DrawRectangle(null,new Pen((Brush)TryFindResource("ToolMuted")??Brushes.Gray,1),new Rect(p(-l,0),p(s.Width+r,-s.Lean)));
            var label="B "+s.Width+" · dầm "+s.Beam+" · H "+s.Height;
            dc.DrawText(new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(8,5));
        }
    }
}
