using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
namespace BeamSlab
{
 internal static class SlabPreviewColors
 {
  internal static double Level(double mm)=>Math.Round(mm,3,MidpointRounding.AwayFromZero);
  internal static Dictionary<double,Brush> Read(Plan plan)
  {
   var levels=plan.Zones.Select(z=>Level(z.Top??plan.Top)).Where(n=>Math.Abs(n-Level(plan.Top))>.0001).Distinct().OrderBy(n=>n).ToArray();var colors=new Dictionary<double,Brush>();
   for(int i=0;i<levels.Length;i++)
   {
    double hue=(i*.618033988749895+.32)%1*6,c=.72,x=c*(1-Math.Abs(hue%2-1)),m=.18;double r=0,g=0,b=0;
    if(hue<1){r=c;g=x;}else if(hue<2){r=x;g=c;}else if(hue<3){g=c;b=x;}else if(hue<4){g=x;b=c;}else if(hue<5){r=x;b=c;}else{r=c;b=x;}
    var brush=new SolidColorBrush(Color.FromArgb(75,(byte)((r+m)*255),(byte)((g+m)*255),(byte)((b+m)*255)));brush.Freeze();colors[levels[i]]=brush;
   }
   return colors;
  }
 }
}
