using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
namespace BeamSlab
{
    internal static class ReviewFixtures
    {
        internal static Plan[] Junctions()
        {
            Plan Make(params Trace[] routes)
            {
                var p=new Plan{Top=3900};int n=0;
                foreach(var route in routes)p.Beams.Add(new Member{Code="D"+(++n),Top=3900,Route=route});
                return p;
            }
            Trace L(double x,double y,double a,double b)=>new Trace{A=new Point(x,y),B=new Point(a,b)};
            return new[]{
                Make(L(0,0,4000,0),L(2000,0,2000,3000)),
                Make(L(0,0,4000,0),L(4000,0,4000,3000)),
                Make(L(0,1500,4000,1500),L(2000,0,2000,3000)),
                Make(L(0,1500,4000,1500),L(1000,0,3000,3000)),
                Make(new Trace{A=new Point(0,0),B=new Point(4000,0),Bulge=.35},L(2000,-700,2000,2300)),
                Make(new Trace{A=new Point(0,3000),B=new Point(1000,0),Bulge=.4},L(1000,0,4000,0))
            };
        }
        internal static void Save(FrameworkElement view,string path,double width,double height)
        {
            view.Measure(new Size(width,height));view.Arrange(new Rect(0,0,width,height));view.UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)width,(int)height,96,96,PixelFormats.Pbgra32);bitmap.Render(view);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var file=File.Create(path))encoder.Save(file);
        }
        internal static void Render(string dir,ResourceDictionary resources)
        {
            var root=new Grid{Background=new SolidColorBrush(Color.FromRgb(16,23,32)),Resources=resources};
            for(int i=0;i<3;i++)root.ColumnDefinitions.Add(new ColumnDefinition());
            for(int i=0;i<2;i++)root.RowDefinitions.Add(new RowDefinition());
            var names=new[]{"Nút T","Nút L","Nút chữ thập","Giao xiên","Cong – thẳng","Góc cong"};
            var fixtures=Junctions();
            for(int i=0;i<fixtures.Length;i++)
            {
                var panel=new DockPanel{Margin=new Thickness(8)};
                var title=new TextBlock{Text=names[i]+" · cốt +3.9",Foreground=Brushes.LightBlue};DockPanel.SetDock(title,Dock.Top);panel.Children.Add(title);
                panel.Children.Add(new JunctionView{Plan=fixtures[i]});Grid.SetColumn(panel,i%3);Grid.SetRow(panel,i/3);root.Children.Add(panel);
            }
            Save(root,Path.Combine(dir,"junctions.png"),1000,540);
            var cards=new Grid{Background=root.Background,Resources=resources};
            for(int i=0;i<3;i++)cards.ColumnDefinitions.Add(new ColumnDefinition());for(int i=0;i<2;i++)cards.RowDefinitions.Add(new RowDefinition());
            var sections=new[]{
                new BeamSection{Width=220,Height=450,Top=3900,LeftTop=3900,LeftDepth=120,RightTop=3900,RightDepth=120},
                new BeamSection{Width=220,Height=450,Top=3900,RightTop=3900,RightDepth=120},
                new BeamSection{Width=220,Height=450,Top=3900,RightTop=3570,RightDepth=120},
                new BeamSection{Width=220,Height=450,Top=3900,LeftTop=3570,LeftDepth=120},
                new BeamSection{Width=220,Height=450,Top=3900,LeftTop=3570,LeftDepth=120,RightTop=3570,RightDepth=120},
                new BeamSection{Width=220,Height=450,Top=3900,LeftTop=3900,LeftDepth=120,RightTop=3750,RightDepth=160}
            };
            for(int i=0;i<sections.Length;i++)
            {
                var card=new SectionSketch{Section=sections[i],Margin=new Thickness(12)};Grid.SetColumn(card,i%3);Grid.SetRow(card,i/3);cards.Children.Add(card);
            }
            Save(cards,Path.Combine(dir,"sections.png"),900,410);
        }
        sealed class JunctionView:FrameworkElement
        {
            internal Plan Plan;
            protected override void OnRender(DrawingContext dc)
            {
                var outlines=Plan.Beams.SelectMany(PlanGeometry.Outline).ToArray();var box=PlanGeometry.Path(new[]{outlines.ToList()}).Bounds;
                // Bounds only; render uses each analytic scene edge.
                double scale=Math.Min((ActualWidth-25)/box.Width,(ActualHeight-25)/box.Height);
                dc.PushTransform(new MatrixTransform(scale,0,0,-scale,12-box.Left*scale,ActualHeight-12+box.Top*scale));
                foreach(var edge in PlanGeometry.Scene(Plan))
                {
                    var pen=new Pen(Brushes.LightBlue,1.25/scale);
                    dc.DrawGeometry(null,pen,PlanGeometry.Path(new[]{new System.Collections.Generic.List<Trace>{edge.Curve}},false));
                }
                dc.Pop();
            }
        }
    }
}
