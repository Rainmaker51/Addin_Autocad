using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BeamSlab
{
    internal sealed class TypePicker : Window
    {
        internal readonly TextBox Search=new TextBox();
        internal readonly ListBox Choices=new ListBox{Height=95,DisplayMemberPath=nameof(BeamType.Name)};
        readonly SectionSketch section=new SectionSketch{Height=135};
        readonly TextBlock summary=new TextBlock{TextWrapping=TextWrapping.Wrap};
        readonly ComboBox side=new ComboBox{ItemsSource=new[]{"Tim dầm","Mép trái","Mép phải"},SelectedIndex=0};
        readonly RouteSketch route=new RouteSketch{Height=90};
        readonly List<BeamType> types;
        internal BeamType Selected => Choices.SelectedItem as BeamType;
        internal double RouteSide => side.SelectedIndex==1?-1:side.SelectedIndex==2?1:0;
        internal string Action;
        internal TypePicker(IEnumerable<BeamType> items,BeamType selected,double routeSide,ResourceDictionary resources,bool importing,Func<BeamType> create)
        {
            types=items.ToList();Resources=resources;Title="Chọn loại để vẽ · Dầm";
            Width=540;MaxHeight=SystemParameters.WorkArea.Height-40;SizeToContent=SizeToContent.Height;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");FontSize=13;
            SetResourceReference(BackgroundProperty,"ToolBackground");SetResourceReference(ForegroundProperty,"ToolText");
            Choices.SetResourceReference(Control.BackgroundProperty,"ToolInput");
            Choices.SetResourceReference(Control.ForegroundProperty,"ToolText");
            Choices.SetResourceReference(Control.BorderBrushProperty,"ToolBorder");
            var form=new StackPanel{Margin=new Thickness(14)};
            form.Children.Add(new TextBlock{Text="Tìm loại theo tên / kích thước"});
            form.Children.Add(Search);form.Children.Add(Choices);form.Children.Add(section);form.Children.Add(summary);
            form.Children.Add(new TextBlock{Text="Đường nhập theo · trái/phải theo điểm đầu → cuối"});
            form.Children.Add(side);form.Children.Add(route);
            var actions=new WrapPanel{Margin=new Thickness(0,8,0,0)};
            void Button(string text,System.Action run,bool primary=false)
            {
                var b=new Button{Content=text,Margin=new Thickness(0,0,5,0),Padding=new Thickness(8,4,8,4)};
                if(primary)b.SetResourceReference(StyleProperty,"ToolPrimaryButton");
                b.Click+=(s,e)=>run();actions.Children.Add(b);
            }
            void Start(string value){if(Selected==null)return;Action=value;DialogResult=true;}
            Button(importing?"Chọn tuyến trong CAD":"Vẽ trên preview",()=>Start(importing?"route":"preview"),true);
            if(!importing)Button("Chọn điểm CAD",()=>Start("cad"));
            Button("Tạo loại mới",()=>
            {
                var type=create();
                if(type==null)return;
                types.Add(type);Search.Text="";Filter();Choices.SelectedItem=type;
            });
            Button("Hủy",()=>Close());form.Children.Add(actions);
            var viewport=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            viewport.SetResourceReference(BackgroundProperty,"ToolBackground");
            Content=viewport;
            side.SelectedIndex=routeSide<0?1:routeSide>0?2:0;
            side.SelectionChanged+=(s,e)=>{route.Side=RouteSide;route.InvalidateVisual();};
            Choices.SelectionChanged+=(s,e)=>UpdateSection();
            Search.TextChanged+=(s,e)=>Filter();
            Filter();Choices.SelectedItem=selected;
            PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){Close();e.Handled=true;}};
        }
        internal void Filter()
        {
            string Normalize(string s)=>s.ToLowerInvariant().Replace("×"," ").Replace("x"," ").Replace(" ","");
            var old=Selected;
            var query=Normalize(Search.Text);
            Choices.ItemsSource=types.Where(t=>Normalize(t.Name+" "+t.Width+" "+t.Depth).Contains(query)).ToArray();
            Choices.SelectedItem=old;
            if(Choices.SelectedItem==null && Choices.Items.Count>0)Choices.SelectedIndex=0;
            UpdateSection();
        }
        void UpdateSection()
        {
            var t=Selected;
            section.Section=t==null?null:new BeamSection{Width=t.Width,Height=t.Depth};
            section.InvalidateVisual();
            summary.Text=t==null?"Không có loại phù hợp.":"Dầm · "+t.Name+"\nB="+t.Width+" · H="+t.Depth+" mm";
            route.Side=RouteSide;route.InvalidateVisual();
        }
    }
    internal sealed class RouteSketch : FrameworkElement
    {
        internal double Side;
        protected override void OnRender(DrawingContext dc)
        {
            var ink=(Brush)TryFindResource("ToolAccent")??Brushes.LightBlue;
            var pen=new Pen(ink,1);
            double x=18,end=Math.Max(x+20,ActualWidth-18),middle=ActualHeight/2,y=middle+Side*12;
            dc.DrawRectangle(null,pen,new Rect(x,middle-12,end-x,24));
            dc.DrawLine(new Pen(ink,1){DashStyle=DashStyles.DashDot},new Point(x-8,y),new Point(end+8,y));
            dc.DrawEllipse(ink,null,new Point(x,y),3,3);
            dc.DrawLine(pen,new Point(end-7,y-5),new Point(end,y));
            dc.DrawLine(pen,new Point(end-7,y+5),new Point(end,y));
        }
    }
}
