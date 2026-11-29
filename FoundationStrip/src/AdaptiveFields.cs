using System;
using System.Windows;
using System.Windows.Controls;

namespace FoundationStrip
{
    internal sealed class AdaptiveFields : System.Windows.Controls.Panel
    {
        internal int Columns {get;private set;}=2;
        internal void Add(string label,UIElement control){var cell=new StackPanel();cell.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,6,0,2)});cell.Children.Add(control);Add(cell);}
        internal void Add(StackPanel cell){cell.Margin=new Thickness(3,0,5,5);foreach(var child in cell.Children)if(child is TextBlock label){label.TextWrapping=TextWrapping.Wrap;label.FontSize=11;label.MinHeight=28;}Children.Add(cell);}
        protected override Size MeasureOverride(Size size)
        {
            Columns=double.IsInfinity(size.Width)||size.Width>=380?2:1;double w=double.IsInfinity(size.Width)?400:size.Width;double height=0;
            for(int i=0;i<Children.Count;i+=Columns){double row=0;for(int j=i;j<Math.Min(i+Columns,Children.Count);j++){Children[j].Measure(new Size(w/Columns,double.PositiveInfinity));row=Math.Max(row,Children[j].DesiredSize.Height);}height+=row;}
            return new Size(w,height);
        }
        protected override Size ArrangeOverride(Size size){double y=0;for(int i=0;i<Children.Count;i+=Columns){double h=0;for(int j=i;j<Math.Min(i+Columns,Children.Count);j++)h=Math.Max(h,Children[j].DesiredSize.Height);for(int j=i;j<Math.Min(i+Columns,Children.Count);j++)Children[j].Arrange(new Rect((j-i)*size.Width/Columns,y,size.Width/Columns,h));y+=h;}return size;}
    }
}
