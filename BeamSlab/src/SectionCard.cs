using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BeamSlab
{
    internal sealed class BeamSection
    {
        internal double Width, Height, Top, Coverage;
        internal double? LeftTop, LeftDepth, RightTop, RightDepth;
        internal readonly List<string> Ranges=new List<string>();
        internal string Signature => string.Join("|",Width,Height,Top,LeftTop,LeftDepth,RightTop,RightDepth);

        internal static List<BeamSection> Read(Plan plan,string group)
        {
            var result=new List<BeamSection>();
            var bounds=plan.Zones.SelectMany(z=>z.Loops).SelectMany(l=>l).SelectMany(t=>
                Enumerable.Range(0,t.Steps()).Select(i=>new Trace{A=t.At((double)i/t.Steps()),B=t.At((double)(i+1)/t.Steps())})).ToArray();
            double station=0;
            foreach(var beam in plan.Beams.Where(b=>b.Group==group))
            {
                var route=beam.Route.Offset(beam.Shift);
                var cuts=new[]{0d,1d}.Concat(PlanGeometry.Breaks(route.Offset(beam.Width/2+.3),bounds))
                    .Concat(PlanGeometry.Breaks(route.Offset(-beam.Width/2-.3),bounds)).Distinct().OrderBy(x=>x).ToArray();
                for(int i=0;i<cuts.Length-1;i++)
                {
                    double a=cuts[i],b=cuts[i+1];
                    if((b-a)*route.Length<1)continue;
                    if(plan.Beams.Any(other=>other.Group!=beam.Group &&
                        PlanGeometry.Path(new[]{PlanGeometry.Outline(other)}).FillContains(route.At((a+b)/2))))continue;
                    Zone Side(double side)
                    {
                        var point=route.Offset(side*(beam.Width/2+.3)).At((a+b)/2);
                        if(plan.Openings.Any(z=>PlanGeometry.Path(z.Loops).FillContains(point)))return null;
                        return plan.Zones.FirstOrDefault(z=>PlanGeometry.Path(z.Loops).FillContains(point));
                    }
                    var left=Side(1);var right=Side(-1);
                    var section=new BeamSection{Width=beam.Width,Height=beam.Depth,Top=beam.Top,
                        LeftTop=left==null?(double?)null:left.Top??plan.Top,LeftDepth=left==null?(double?)null:left.Depth??plan.SlabDepth,
                        RightTop=right==null?(double?)null:right.Top??plan.Top,RightDepth=right==null?(double?)null:right.Depth??plan.SlabDepth};
                    string range=((station+a*route.Length)/1000).ToString("0.###",CultureInfo.InvariantCulture)+"–"+
                        ((station+b*route.Length)/1000).ToString("0.###",CultureInfo.InvariantCulture)+" m";
                    var existing=result.FirstOrDefault(s=>s.Signature==section.Signature);
                    if(existing==null){existing=section;result.Add(existing);}
                    existing.Ranges.Add(range);existing.Coverage+=(b-a)*route.Length;
                }
                station+=route.Length;
            }
            return result;
        }
    }

    internal sealed class SectionCard : Border
    {
        readonly StackPanel body=new StackPanel();
        readonly ComboBox members=new ComboBox{MinHeight=28};
        readonly ScrollViewer viewer;
        Plan plan;
        bool updating;
        internal SectionCard()
        {
            Width=240;MaxHeight=245;Padding=new Thickness(5);BorderThickness=new Thickness(1);
            SetResourceReference(BackgroundProperty,"ToolSurface");
            SetResourceReference(BorderBrushProperty,"ToolBorder");
            var layout=new DockPanel();
            var header=new DockPanel();
            var collapse=new Button{Content="−",Width=25,MinWidth=0,Height=25,MinHeight=24,Padding=new Thickness(0),FontSize=14};
            DockPanel.SetDock(collapse,Dock.Right);header.Children.Add(collapse);
            header.Children.Add(new TextBlock{Text="Tiết diện đang chọn",VerticalAlignment=VerticalAlignment.Center});
            DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
            DockPanel.SetDock(members,Dock.Top);layout.Children.Add(members);
            viewer=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            layout.Children.Add(viewer);Child=layout;Visibility=Visibility.Collapsed;
            collapse.Click+=(s,e)=>{viewer.Visibility=viewer.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
                collapse.Content=viewer.Visibility==Visibility.Visible?"−":"+";};
            members.SelectionChanged+=(s,e)=>{if(!updating)Render();};
        }
        internal void Set(Plan current,IEnumerable<string> selected)
        {
            plan=current;var ids=new HashSet<string>(selected);
            var groups=plan.Beams.Where(b=>ids.Contains(b.Id)).GroupBy(b=>b.Group).Select(g=>g.First()).ToArray();
            Visibility=groups.Length==0?Visibility.Collapsed:Visibility.Visible;
            if(groups.Length==0)return;
            var prior=(members.SelectedItem as Member)?.Group;
            updating=true;
            members.ItemsSource=groups;members.DisplayMemberPath=nameof(Member.Code);
            members.SelectedItem=groups.FirstOrDefault(b=>b.Group==prior)??groups[0];
            updating=false;Render();
        }
        void Render()
        {
            body.Children.Clear();
            if(!(members.SelectedItem is Member member))return;
            foreach(var section in BeamSection.Read(plan,member.Group))
            {
                body.Children.Add(new TextBlock{Text=string.Join(", ",section.Ranges),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(2,6,2,0)});
                body.Children.Add(new SectionSketch{Section=section,Height=135});
            }
        }
    }

    internal sealed class SectionSketch : FrameworkElement
    {
        internal BeamSection Section;
        protected override void OnRender(DrawingContext dc)
        {
            var s=Section;if(s==null)return;
            var ink=(Brush)TryFindResource("ToolAccent")??Brushes.LightBlue;
            var pen=new Pen(ink,1);
            var tops=new[]{s.Top,s.LeftTop??s.Top,s.RightTop??s.Top};
            double max=tops.Max(),min=new[]{s.Top-s.Height,(s.LeftTop??s.Top)-(s.LeftDepth??0),(s.RightTop??s.Top)-(s.RightDepth??0)}.Min();
            double scale=Math.Min((ActualHeight-65)/Math.Max(1,max-min),(ActualWidth-95)/Math.Max(1,s.Width+350));
            double center=ActualWidth/2,left=center-s.Width*scale/2,right=center+s.Width*scale/2;
            Func<double,double> y=z=>28+(max-z)*scale;
            void Text(string value,double x,double yy)
            {
                dc.DrawText(new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,ink,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(x,yy));
            }
            Geometry concrete=new RectangleGeometry(new Rect(new Point(left,y(s.Top)),new Point(right,y(s.Top-s.Height))));
            foreach(bool isLeft in new[]{true,false})
            {
                var top=isLeft?s.LeftTop:s.RightTop;var depth=isLeft?s.LeftDepth:s.RightDepth;
                if(!top.HasValue)continue;
                double edge=isLeft?left:right,outer=edge+(isLeft?-1:1)*45;
                var slab=new RectangleGeometry(new Rect(new Point(Math.Min(edge,outer),y(top.Value)),
                    new Point(Math.Max(edge,outer),y(top.Value-depth.Value))));
                concrete=Geometry.Combine(concrete,slab,GeometryCombineMode.Union,null);
            }
            dc.DrawGeometry(null,pen,concrete);
            void Slab(bool isLeft,double? top,double? depth)
            {
                if(!top.HasValue)return;
                double edge=isLeft?left:right,outer=edge+(isLeft?-1:1)*45;
                dc.DrawLine(pen,new Point(outer,y(top.Value)-4),new Point(outer+4,y(top.Value)+3));
                dc.DrawLine(pen,new Point(outer+4,y(top.Value)+3),new Point(outer-4,y(top.Value)+7));
                Text("S="+depth.Value, isLeft?4:right+7, y(top.Value)+12);
                Text((top.Value/1000).ToString("+0.###;-0.###;0"),isLeft?4:right+7,Math.Max(1,y(top.Value)-17));
            }
            Slab(true,s.LeftTop,s.LeftDepth);Slab(false,s.RightTop,s.RightDepth);
            if((s.LeftTop.HasValue && (s.LeftTop.Value-s.LeftDepth.Value>s.Top || s.LeftTop.Value<s.Top-s.Height)) ||
               (s.RightTop.HasValue && (s.RightTop.Value-s.RightDepth.Value>s.Top || s.RightTop.Value<s.Top-s.Height)))
                Text("Kiểm tra cốt: sàn tách khỏi dầm",3,ActualHeight-43);
            Text("B="+s.Width+" · H="+s.Height,Math.Max(3,center-62),ActualHeight-29);
            Text("Trái ← đầu → cuối → Phải",15,ActualHeight-15);
        }
    }
}
