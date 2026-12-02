using System.Windows;
using System.Windows.Media;
namespace FoundationStrip
{
    internal sealed class ReferenceGuide:FrameworkElement
    {
        internal int Reference;internal bool Pad;
        internal ReferenceGuide(){Height=90;MinWidth=200;}
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth;var stroke=(Brush)TryFindResource("ToolAccent")??Brushes.LightBlue;var muted=(Brush)TryFindResource("ToolMuted")??Brushes.Gray;var pen=new Pen(stroke,1.3);
            if(Pad){double x=w/2;dc.DrawRectangle(null,pen,new Rect(x-65,10,130,65));dc.DrawRectangle(null,pen,new Rect(x-15,30,30,25));var p=Reference==0?new Point(x,42.5):Reference==1?new Point(x-15,42.5):new Point(x-15,30);dc.DrawEllipse(stroke,null,p,4,4);}
            else{double y=Reference==1?32:Reference==2?60:46;dc.DrawRectangle(null,pen,new Rect(20,32,w-40,28));var line=new Pen(muted,1){DashStyle=DashStyles.DashDot};dc.DrawLine(line,new Point(10,y),new Point(w-10,y));dc.DrawEllipse(stroke,null,new Point(20,y),4,4);dc.DrawLine(pen,new Point(w-20,y),new Point(w-28,y-5));dc.DrawLine(pen,new Point(w-20,y),new Point(w-28,y+5));}
        }
    }
}
