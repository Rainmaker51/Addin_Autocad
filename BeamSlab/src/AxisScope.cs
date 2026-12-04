using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
namespace BeamSlab
{
 internal static class AxisScope
 {
  internal static string Key(Trace t)
  {
   var u=t.B-t.A;u.Normalize();if(u.X<-.000001||Math.Abs(u.X)<.000001&&u.Y<0)u=-u;
   return string.Join("/",new[]{u.X,u.Y,Vector.CrossProduct(u,t.A-new Point())}.Select(x=>Math.Round(x,3).ToString("0.###",CultureInfo.InvariantCulture)));
  }
  internal static bool SameLine(Trace a,Trace b)=>!a.IsArc&&!b.IsArc&&a.Length>.01&&b.Length>.01&&Math.Abs(Vector.CrossProduct(a.B-a.A,b.B-b.A))<.00001*a.Length*b.Length&&Math.Abs(Vector.CrossProduct(b.A-a.A,a.B-a.A))/a.Length<.1;
  internal static FoundationStrip.AxisSegment[] ForTopology(IEnumerable<Trace> source)
  {
   var lines=source.Where(t=>!t.IsArc&&t.Length>.1).GroupBy(Key).Select(g=>g.First()).ToArray();
   return lines.Select(t=>
   {
    var d=(t.B-t.A)/t.Length;
    var stations=lines.Where(o=>Math.Abs(Vector.CrossProduct(o.B-o.A,d))>.0001*o.Length).Select(o=>FoundationStrip.AxisTopology.Intersect(new FoundationStrip.AxisSegment(t.A.X,t.A.Y,t.B.X,t.B.Y),new FoundationStrip.AxisSegment(o.A.X,o.A.Y,o.B.X,o.B.Y))).Select(p=>Vector.Multiply(new Point(p.x,p.y)-t.A,d)).Concat(new[]{0d,t.Length}).ToArray();
    var a=t.A+d*(stations.Min()-1);var b=t.A+d*(stations.Max()+1);
    return new FoundationStrip.AxisSegment(a.X,a.Y,b.X,b.Y);
   }).ToArray();
  }
  internal static List<Trace> Segments(IEnumerable<Trace> source)
  {
   var result=new List<Trace>();
   foreach(var family in source.Where(t=>!t.IsArc&&t.Length>.1).GroupBy(Key))
   {
    var first=family.First();var d=(first.B-first.A)/first.Length;var ranges=family.Select(t=>new[]{Vector.Multiply(t.A-first.A,d),Vector.Multiply(t.B-first.A,d)}).Select(a=>new[]{a.Min(),a.Max()}).OrderBy(a=>a[0]).ToArray();
    double lo=ranges[0][0],hi=ranges[0][1];
    foreach(var r in ranges.Skip(1)){if(r[0]<=hi+.05)hi=Math.Max(hi,r[1]);else{result.Add(new Trace{A=first.A+d*lo,B=first.A+d*hi});lo=r[0];hi=r[1];}}
    result.Add(new Trace{A=first.A+d*lo,B=first.A+d*hi});
   }
   return result;
  }
  internal static bool OnSegment(Trace t,Point p)=>Math.Abs(Vector.CrossProduct(p-t.A,t.B-t.A))/t.Length<.1&&Vector.Multiply(p-t.A,t.B-t.A)>=-.1*t.Length&&Vector.Multiply(p-t.B,t.A-t.B)>=-.1*t.Length;
  // A geometric distance, in drawing millimetres; never compare it to an area.
  internal static double Tolerance(Plan p)=>Math.Max(0,p.BorderTolerance);
  internal static Geometry Buffered(Geometry area,double distance)
  {
   if(distance<=0||area.IsEmpty())return area;
   var band=area.GetWidenedPathGeometry(new Pen(Brushes.Black,2*distance),.01,ToleranceType.Absolute);
   return Geometry.Combine(area,band,GeometryCombineMode.Union,null,.01,ToleranceType.Absolute);
  }
  internal static Trace StructuralSpan(Plan plan,Trace source)
  {
   var nodes=plan.Axes.SelectMany(a=>plan.Axes.Where(b=>!SameLine(a,b)).SelectMany(b=>BeamConnections.Intersections(a,b))
    .Where(t=>t>=-1e-7&&t<=1+1e-7).Select(t=>a.At(Math.Max(0,Math.Min(1,t))))).Concat(plan.Columns.Select(c=>PlanGeometry.Path(new[]{c}).Bounds).Select(b=>new Point(b.X+b.Width/2,b.Y+b.Height/2))).ToArray();
   if(nodes.Length<2)return null;
   var d=(source.B-source.A)/source.Length;
   var local=plan.Axes.Where(a=>!SameLine(source,a)).SelectMany(a=>BeamConnections.Intersections(source,a))
    .Where(t=>t>=-1e-7&&t<=1+1e-7).Select(t=>Math.Max(0,Math.Min(1,t))*source.Length)
    .Concat(plan.Columns.Select(c=>ColumnGeometry.Cut(c,source.A,d)).Where(c=>c!=null).Select(c=>(c.Item1+c.Item2)/2).Where(t=>t>=0&&t<=source.Length)).OrderBy(t=>t).ToArray();
   // Use supports on this finite source, not remote nodes on another axis.
   // A short internal/dead-end segment with one crossing retains its CAD end
   // inside the structural envelope rather than being stretched to a second axis.
   var stations=local.Length>=2&&local.Last()-local.First()>.1?local:nodes.Select(n=>Vector.Multiply(n-source.A,d)).ToArray();
   double lo=Math.Max(0,stations.Min()),hi=Math.Min(source.Length,stations.Max());
   return hi-lo>.1?new Trace{A=source.A+d*lo,B=source.A+d*hi}:null;
  }
  internal static List<Trace> Clip(Plan plan,Member beam)
  {
   if(plan.Borders.Count==0)return new List<Trace>{beam.Route};
   var area=plan.Borders.Select(b=>(Geometry)PlanGeometry.Path(new[]{b})).Aggregate(Geometry.Empty,(a,b)=>Geometry.Combine(a,b,GeometryCombineMode.Union,null,.01,ToleranceType.Absolute));
   var permitted=Buffered(area,Tolerance(plan));
   var route=beam.Route;var bounds=plan.Borders.SelectMany(b=>b).ToArray();
   var cuts=new[]{0d,1d}.Concat(new[]{beam.Shift,beam.Shift-beam.Width/2,beam.Shift+beam.Width/2}.SelectMany(offset=>PlanGeometry.Breaks(route.Offset(offset),bounds)))
    .Concat(bounds.SelectMany(e=>new[]{e.A,e.B}).Select(p=>PlanGeometry.Parameter(route,p))).Where(t=>t>=0&&t<=1).Distinct().OrderBy(t=>t).ToArray();
   var intervals=new List<Tuple<double,double>>();
   for(int i=0;i<cuts.Length-1;i++)
   {
    if((cuts[i+1]-cuts[i])*route.Length<.1)continue;
    var part=Plan.Copy(beam);part.Route=route.Part(cuts[i],cuts[i+1]);
    var footprint=PlanGeometry.Path(new[]{PlanGeometry.Outline(part)});
    if(Geometry.Combine(footprint,permitted,GeometryCombineMode.Exclude,null,.01,ToleranceType.Absolute).GetArea()>.2)continue;
    if(intervals.Count>0&&Math.Abs(intervals.Last().Item2-cuts[i])<1e-8){var old=intervals.Last();intervals[intervals.Count-1]=Tuple.Create(old.Item1,cuts[i+1]);}else intervals.Add(Tuple.Create(cuts[i],cuts[i+1]));
   }
   return intervals.Select(r=>route.Part(r.Item1,r.Item2)).Where(r=>r.Length>Math.Max(.1,Tolerance(plan))).ToList();
  }
  internal static void RemoveCoveredAutomatic(Plan plan)
  {
   foreach(var group in plan.Beams.Where(b=>b.AxisKey!=null&&!b.Edited).GroupBy(b=>b.Group).ToArray())
   {
    var others=plan.Beams.Where(b=>(b.WallKey==null||b.Edited)&&b.Group!=group.Key&&group.All(g=>Math.Abs(g.Top-b.Top)<=PlanGeometry.Tolerance&&b.Depth>=g.Depth-PlanGeometry.Tolerance)).ToArray();
    if(others.Length==0)continue;
    var cover=others.Select(b=>(Geometry)PlanGeometry.Path(new[]{PlanGeometry.Outline(b)})).Aggregate(Geometry.Empty,(a,b)=>Geometry.Combine(a,b,GeometryCombineMode.Union,null,.01,ToleranceType.Absolute));
    cover=Buffered(cover,Tolerance(plan));
    if(group.All(b=>Geometry.Combine(PlanGeometry.Path(new[]{PlanGeometry.Outline(b)}),cover,GeometryCombineMode.Exclude,null,.01,ToleranceType.Absolute).GetArea()<.2))
     plan.Beams.RemoveAll(b=>group.Any(g=>g.Id==b.Id));
   }
  }
  internal static bool Outside(Plan p,Member b)=>p.Borders.Count>0&&Math.Abs(Clip(p,b).Sum(t=>t.Length)-b.Route.Length)>.1;
  internal static void SeparateDisconnectedAutomatic(Plan plan)
  {
   foreach(var group in plan.Beams.GroupBy(b=>b.Group).Where(g=>g.All(b=>b.AxisKey!=null&&!b.Edited)).ToArray())
   {
    var remaining=group.ToList();bool first=true;
    while(remaining.Count>0)
    {
     var connected=new List<Member>{remaining[0]};remaining.RemoveAt(0);
     for(int i=0;i<connected.Count;i++)foreach(var b in remaining.ToArray())
     {var a=connected[i].Route.Offset(connected[i].Shift);var r=b.Route.Offset(b.Shift);if(new[]{a.A,a.B}.Any(p=>new[]{r.A,r.B}.Any(q=>(p-q).Length<.1))){connected.Add(b);remaining.Remove(b);}}
     if(first){first=false;continue;}
     var id=Plan.NewId();foreach(var b in connected)b.Group=id;
     if(plan.DetailSettings.Overrides.TryGetValue(group.Key,out var saved))plan.DetailSettings.Overrides[id]=Plan.Copy(saved);
    }
   }
  }
 }
}
