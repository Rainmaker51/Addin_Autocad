using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
namespace BeamSlab
{
    internal static class BeamConnections
    {
        internal static bool LevelsMeet(Member a,Member b) => Math.Min(a.Top,b.Top)-Math.Max(a.Top-a.Depth,b.Top-b.Depth)>PlanGeometry.Tolerance;
        internal static IEnumerable<double> Intersections(Trace ray,Trace curve)
        {
            var v=ray.B-ray.A;
            for(int i=0;i<curve.Steps();i++)
            {
                var a=curve.At((double)i/curve.Steps());var b=curve.At((double)(i+1)/curve.Steps());var w=b-a;
                double cross=Vector.CrossProduct(v,w);if(Math.Abs(cross)<1e-9)continue;
                double t=Vector.CrossProduct(a-ray.A,w)/cross,u=Vector.CrossProduct(a-ray.A,v)/cross;
                if(u>=-1e-7 && u<=1+1e-7)yield return t;
            }
        }
        internal static double Extension(Plan plan,Member beam,bool start)
        {
            if(beam.ExactLength)return 0;
            var route=beam.Route.Offset(beam.Shift);var point=start?route.A:route.B;
            if(plan.Beams.Any(x=>x.Id!=beam.Id && x.Group==beam.Group &&
                ((x.Route.Offset(x.Shift).A-point).Length<.1 || (x.Route.Offset(x.Shift).B-point).Length<.1)))return 0;
            if(route.IsArc)
            {
                var span=Math.Min(.2,Math.Max(.01,plan.Beams.Max(b=>b.Width)*4/route.Length));
                var tail=start?route.Part(-span,0):route.Part(1,1+span);
                double extra=0;
                foreach(var other in plan.Beams.Where(x=>x.Group!=beam.Group && LevelsMeet(beam,x)))
                {
                    var outline=PlanGeometry.Outline(other);if(!PlanGeometry.Path(new[]{outline}).FillContains(point))continue;
                    var hits=PlanGeometry.Breaks(tail,outline).Where(t=>t>=0&&t<=1).ToArray();
                    if(hits.Length>0)extra=Math.Max(extra,(start?1-hits.Min():hits.Max())*tail.Length);
                }
                return extra;
            }
            var direction=route.B-route.A;direction.Normalize();if(start)direction=-direction;
            var ray=new Trace{A=point,B=point+direction};
            double extension=0;
            foreach(var other in plan.Beams.Where(x=>x.Group!=beam.Group && LevelsMeet(beam,x)))
            {
                var otherRoute=other.Route.Offset(other.Shift);
                if(!otherRoute.IsArc&&Math.Abs(Vector.CrossProduct(direction,(otherRoute.B-otherRoute.A)/otherRoute.Length))<.01)continue;
                var outline=PlanGeometry.Outline(other);
                if(!PlanGeometry.Path(new[]{outline}).FillContains(point, .1, System.Windows.Media.ToleranceType.Absolute))continue;
                var cuts=outline.SelectMany(e=>Intersections(ray,e)).Where(x=>x>=-.1).OrderBy(x=>x).ToArray();
                var positive=cuts.Where(t=>t>.1).ToArray();if(positive.Length>0)extension=Math.Max(extension,positive.First());
            }
            return extension;
        }
        internal static bool AtFarSupport(Plan plan,Member beam,bool start)
        {
            var route=beam.Route.Offset(beam.Shift);var point=start?route.A:route.B;
            var probe=Plan.Copy(beam);probe.ExactLength=false;
            return plan.Beams.Any(b=>b.Group!=beam.Group && LevelsMeet(beam,b) && PlanGeometry.InBeam(b,point)) && Extension(plan,probe,start)<.1;
        }
        internal static double Length(Plan plan,IEnumerable<Member> members)=>members.Sum(b=>b.Length+Extension(plan,b,true)+Extension(plan,b,false));
        internal static Point Snap(Plan plan,Point point,Point? anchor,double tolerance,double depth,int choice=0)
        {
            var candidates=new List<Point>();
            var probe=new Member{Top=plan.Top,Depth=depth};
            foreach(var beam in plan.Beams.Where(b=>LevelsMeet(probe,b)))
            {
                var route=beam.Route.Offset(beam.Shift);
                if(anchor.HasValue && (point-anchor.Value).Length>1)
                {
                    var ray=new Trace{A=anchor.Value,B=point};
                    candidates.AddRange(Intersections(ray,route).Where(t=>t>0).Select(ray.At));
                }
                else
                {
                    for(int i=0;i<route.Steps();i++)
                    {
                        var a=route.At((double)i/route.Steps());var b=route.At((double)(i+1)/route.Steps());var v=b-a;
                        var t=Math.Max(0,Math.Min(1,Vector.Multiply(point-a,v)/v.LengthSquared));
                        candidates.Add(a+v*t);
                    }
                }
            }
            var near=candidates.Where(p=>(p-point).Length<=tolerance).Distinct().OrderBy(p=>(p-point).LengthSquared).ToArray();
            return near.Length==0?point:near[Math.Abs(choice)%near.Length];
        }
    }
}
