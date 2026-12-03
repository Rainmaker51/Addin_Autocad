using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
namespace BeamSlab
{
 internal static class ColumnGeometry
 {
  internal static List<List<Trace>> Footprints(IEnumerable<Trace> source)
  {
   string P(Point p)=>Math.Round(p.X,1)+","+Math.Round(p.Y,1);
   string Key(Trace t){var a=P(t.A);var b=P(t.B);return string.CompareOrdinal(a,b)<0?a+"/"+b+"/"+Math.Round(t.Bulge,6):b+"/"+a+"/"+Math.Round(-t.Bulge,6);}
   var edges=source.Where(t=>t.Length>.1).GroupBy(Key).Select(g=>Plan.Copy(g.First())).ToList();var result=new List<List<Trace>>();
   while(edges.Count>0)
   {
    var first=edges[0];edges.RemoveAt(0);var loop=new List<Trace>{first};var end=first.B;
    while((end-first.A).Length>.2&&loop.Count<256)
    {
     var next=edges.Where(t=>(t.A-end).Length<.2||(t.B-end).Length<.2).ToArray();if(next.Length!=1)break;
     var t=next[0];edges.Remove(t);if((t.B-end).Length<.2)t=new Trace{A=t.B,B=t.A,Bulge=-t.Bulge};loop.Add(t);end=t.B;
    }
    if((end-first.A).Length>.2||loop.Count<2)continue;
    var shape=PlanGeometry.Path(new[]{loop});var box=shape.Bounds;
    if(box.Width>=60&&box.Height>=60&&box.Width<=5000&&box.Height<=5000&&shape.GetArea()>=3600)result.Add(loop);
   }
   return result;
  }
  // Intersect the actual section with the beam line: rotated/rectangular columns retain their real width.
  internal static Tuple<double,double> Cut(List<Trace> footprint,Point origin,Vector direction)
  {
   var ray=new Trace{A=origin,B=origin+direction};var hits=footprint.SelectMany(e=>BeamConnections.Intersections(ray,e)).OrderBy(t=>t).ToArray();
   return hits.Length<2||hits.Last()-hits.First()<1?null:Tuple.Create(hits.First(),hits.Last());
  }
 }
}
