using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace FoundationStrip
{
    internal static class Shapes
    {
        internal static PathGeometry Polygon(IEnumerable<V> points)
        {
            var p=points.ToList();var f=new PathFigure{StartPoint=new Point(p[0].X,p[0].Y),IsClosed=true,IsFilled=true};
            f.Segments.Add(new PolyLineSegment(p.Skip(1).Select(v=>new Point(v.X,v.Y)),true));return new PathGeometry(new[]{f});
        }
        internal static List<V[]> Union(IEnumerable<Footing> footings,string role)
        {
            var all=footings.Where(f=>role=="beam"?!f.PadOnly:role=="base"?!f.BeamOnly:f.Section.Lean>0).ToList();var output=new List<V[]>();
            foreach(var level in all.GroupBy(f=>f.Section.Level)){
                var group=level.ToList();Geometry result=Geometry.Empty;
                foreach(var f in group)result=Geometry.Combine(result,Polygon(JoinedOutline(f,group,role)),GeometryCombineMode.Union,null,0.01,ToleranceType.Absolute);
                output.AddRange(result.GetFlattenedPathGeometry(0.01,ToleranceType.Absolute).Figures.Select(Points).Select(Simplify).Where(p=>p.Length>2));
            }
            return output;
        }
        // Drawing envelopes join at their own edges. Beam lengths and end extras are not edited.
        internal static V[] JoinedOutline(Footing f,IEnumerable<Footing> all,string role)
        {
            var polygon=f.Outline(role);
            // Independent beam bedding stays under its own footprint. Joining it to the
            // footing's base/lean envelope creates protrusions on the far side.
            if(f.BeamOnly&&role=="lean")return polygon;
            if(f.PadOnly)return polygon;
            foreach(bool start in new[]{true,false}){
                var endpoint=start?f.A:f.B;var outward=f.Direction*(start?-1:1);
                var main=all.Where(x=>x!=f&&!x.PadOnly&&x.Length>=1&&x.Section.Level==f.Section.Level&&Math.Abs(x.Direction.Cross(f.Direction))>0.05&&V.Distance(endpoint,x.A,x.B)<=x.Section.Beam/2+0.02).OrderBy(x=>V.Distance(endpoint,x.A,x.B)).FirstOrDefault();
                if(main==null)continue;
                double den=outward.Dot(main.N);var boundary=main.Outline(role).Select(p=>(p-main.A).Dot(main.N)).ToArray();
                double far=den>0?boundary.Max():boundary.Min();
                // A connected end is not a free end: trim its cap (including the default
                // 100 mm lean end allowance) to the actual joined envelope as well as extending it.
                foreach(int i in start?new[]{0,3}:new[]{1,2}){double t=(far-(polygon[i]-main.A).Dot(main.N))/den;polygon[i]+=outward*t;}
            }
            return polygon;
        }
        static V[] Simplify(V[] points)
        {
            var p=points.ToList();bool changed=true;while(changed&&p.Count>3){changed=false;for(int i=0;i<p.Count;i++){var a=p[i]-p[(i+p.Count-1)%p.Count];var b=p[(i+1)%p.Count]-p[i];if(a.Length<0.001||b.Length<0.001||Math.Abs(a.Cross(b))<0.001*(a.Length+b.Length)){p.RemoveAt(i);changed=true;break;}}}return p.ToArray();
        }
        internal static List<Tuple<V,V>> SlopeNetwork(IEnumerable<Footing> footings,DetailSettings settings=null)
        {
            var output=new List<Tuple<V,V>>();
            foreach(var group in footings.Where(f=>!f.BeamOnly&&!f.PadOnly).GroupBy(f=>f.Section.Level)){
                var all=group.ToList();if(!all.Any(f=>f.Section.Sloped))continue;
                var outer=Union(all,"base").SelectMany(p=>p).ToList();var inner=Union(all,"beam").SelectMany(p=>p).ToList();
                foreach(var a in outer){var nearest=inner.OrderBy(p=>(p-a).Length).FirstOrDefault();var d=nearest-a;if(d.Length<0.01)continue;
                    var owners=all.Where(f=>f.Section.Sloped&&Polygon(JoinedOutline(f,all,"base")).FillContains(new Point((a+d*0.1).X,(a+d*0.1).Y))).ToList();if(owners.Count==0)continue;
                    if(new[]{0.1,0.5,0.9}.Any(t=>!all.Any(f=>Polygon(JoinedOutline(f,all,"base")).FillContains(new Point((a+d*t).X,(a+d*t).Y)))||all.Any(f=>Polygon(JoinedOutline(f,all,"beam")).FillContains(new Point((a+d*t).X,(a+d*t).Y)))))continue;
                    if(!output.Any(l=>(l.Item1-a).Length<0.01&&(l.Item2-nearest).Length<0.01))output.AddRange(Outside(a,nearest,footings.Where(f=>f.BeamOnly&&Top(f,settings)>=Top(owners[0],settings)-.01).Select(f=>f.Outline("beam")).ToList()));
                }
            }
            return output;
        }
        internal static List<Tuple<V,V>> DrawingLines(IEnumerable<Footing> source,string role,DetailSettings settings=null)
        {
            var all=source.ToList();var foundations=all.Where(f=>!f.BeamOnly).ToList();var result=new List<Tuple<V,V>>();
            Action<V[]> edges=p=>{for(int i=0;i<p.Length;i++)result.Add(Tuple.Create(p[i],p[(i+1)%p.Length]));};
            foreach(var level in foundations.GroupBy(f=>Top(f,settings)))foreach(var p in Union(level,role))for(int i=0;i<p.Length;i++)result.AddRange(Outside(p[i],p[(i+1)%p.Length],all.Where(b=>b.BeamOnly&&Top(b,settings)>=level.Key-0.01).Select(b=>b.Outline("beam")).ToList()));
            if(role=="base"){foreach(var f in foundations.Where(f=>f.Brick!=null))foreach(var c in f.Brick.Courses.Take(f.Brick.Courses.Count-1)){var a=f.A;var b=f.B;double left=f.Section.Side==0?c.Width/2:f.Section.Side==1?c.Width-f.Section.Beam/2:f.Section.Beam/2;double right=c.Width-left;result.Add(Tuple.Create(a+f.N*left,b+f.N*left));result.Add(Tuple.Create(a-f.N*right,b-f.N*right));}return result;}
            // Keep actual member footprints; separate union rings include courtyard holes and
            // treating each ring as filled would incorrectly hide beams in the open interior.
            foreach(var beam in all.Where(f=>f.BeamOnly&&(role!="lean"||f.Section.Lean>0))){
                var masks=foundations.Where(f=>Top(f,settings)>=Top(beam,settings)-(role=="lean"?beam.Section.Height:0)-0.01).Select(f=>JoinedOutline(f,foundations,role=="beam"&&Top(beam,settings)>=Top(f,settings)-0.01?"beam":"base")).ToList();
                masks.AddRange(all.Where(b=>b!=beam&&b.BeamOnly&&Top(b,settings)>=Top(beam,settings)-0.01).Select(b=>b.Outline(role)));
                var p=JoinedOutline(beam,all,role);
                if(role=="lean")foreach(var main in foundations.Where(f=>!f.PadOnly&&f.Section.Side!=0&&Math.Abs(f.Direction.Cross(beam.Direction))>.05&&new[]{beam.A,beam.B}.Any(v=>V.Distance(v,f.A,f.B)<=f.Section.Width+beam.LeanStart+beam.LeanEnd))){
                    // Flush outer edge of an eccentric footing is also the boundary for adjoining lean.
                    int sign=main.Section.Side;double boundary=-sign*main.Section.Beam/2;
                    p=ClipHalfPlane(p,main.A,main.N,boundary,sign);
                    if(p.Length<3)break;
                }
                for(int i=0;i<p.Length;i++)result.AddRange(Outside(p[i],p[(i+1)%p.Length],masks));
            }
            return result;
        }
        static double Top(Footing f,DetailSettings settings)=>settings==null?f.Section.Level:DetailData.PlanTop(settings,f);
        internal static V[] ClipHalfPlane(V[] polygon,V origin,V normal,double boundary,int sign)
        {
            var output=new List<V>();for(int i=0;i<polygon.Length;i++){var a=polygon[i];var b=polygon[(i+1)%polygon.Length];double da=((a-origin).Dot(normal)-boundary)*sign,db=((b-origin).Dot(normal)-boundary)*sign;if(da>=-0.001)output.Add(a);if((da>=0)!=(db>=0))output.Add(a+(b-a)*(da/(da-db)));}return output.ToArray();
        }
        // Clip original strokes only; polygon subtraction would introduce false end caps at crossings.
        internal static IEnumerable<Tuple<V,V>> Outside(V a,V b,List<V[]> masks)
        {
            var d=b-a;var cuts=new List<double>{0,1};foreach(var p in masks)for(int i=0;i<p.Length;i++){var edge=p[(i+1)%p.Length]-p[i];double den=d.Cross(edge);if(Math.Abs(den)<1e-9)continue;double t=(p[i]-a).Cross(edge)/den,u=(p[i]-a).Cross(d)/den;if(t>0&&t<1&&u>=0&&u<=1)cuts.Add(t);}
            cuts=cuts.Distinct().OrderBy(t=>t).ToList();for(int i=1;i<cuts.Count;i++){var mid=a+d*((cuts[i-1]+cuts[i])/2);if(!masks.Any(p=>Polygon(p).FillContains(new Point(mid.X,mid.Y)))&&(d*(cuts[i]-cuts[i-1])).Length>0.01)yield return Tuple.Create(a+d*cuts[i-1],a+d*cuts[i]);}
        }
        static V[] Points(PathFigure f)
        {
            var p=new List<V>{new V(f.StartPoint.X,f.StartPoint.Y)};
            foreach(var s in f.Segments){if(s is PolyLineSegment poly)p.AddRange(poly.Points.Select(x=>new V(x.X,x.Y)));else if(s is LineSegment line)p.Add(new V(line.Point.X,line.Point.Y));}
            if(p.Count>1&&(p[0]-p[p.Count-1]).Length<0.001)p.RemoveAt(p.Count-1);return p.ToArray();
        }
        internal static IEnumerable<Tuple<V,V>> Slopes(Footing f)
        {
            if(!f.Section.Sloped||f.Section.Width<=f.Section.Beam)return Enumerable.Empty<Tuple<V,V>>();
            var outer=f.Outline("base");var inner=f.Outline("beam");
            var length=Math.Min(f.Length/2,f.Section.Width/2);
            inner[0]+=f.Direction*length;inner[3]+=f.Direction*length;inner[1]-=f.Direction*length;inner[2]-=f.Direction*length;
            var r=new List<Tuple<V,V>>();
            if(f.Section.Side!=-1){r.Add(Tuple.Create(inner[0],inner[1]));r.Add(Tuple.Create(outer[0],inner[0]));r.Add(Tuple.Create(outer[1],inner[1]));}
            if(f.Section.Side!=1){r.Add(Tuple.Create(inner[3],inner[2]));r.Add(Tuple.Create(outer[3],inner[3]));r.Add(Tuple.Create(outer[2],inner[2]));}
            return r;
        }
        internal static IEnumerable<Tuple<V,V>> Slopes(Footing f,IEnumerable<Footing> all)
        {
            foreach(var line in Slopes(f)){
                var d=line.Item2-line.Item1;var cuts=new List<double>{0,1};var others=all.Where(x=>x!=f&&x.Section.Level==f.Section.Level).ToList();
                foreach(var other in others){var poly=other.Outline("base");for(int i=0;i<4;i++){var edge=poly[(i+1)%4]-poly[i];double den=d.Cross(edge);if(Math.Abs(den)<1e-9)continue;double t=(poly[i]-line.Item1).Cross(edge)/den,s=(poly[i]-line.Item1).Cross(d)/den;if(t>0&&t<1&&s>=0&&s<=1)cuts.Add(t);}}
                cuts=cuts.Distinct().OrderBy(x=>x).ToList();for(int i=1;i<cuts.Count;i++){var mid=line.Item1+d*((cuts[i-1]+cuts[i])/2);if(!others.Any(x=>Polygon(x.Outline("base")).FillContains(new Point(mid.X,mid.Y))))yield return Tuple.Create(line.Item1+d*cuts[i-1],line.Item1+d*cuts[i]);}
            }
        }
    }
}
