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
        internal static List<V[]> Union(IEnumerable<Footing> footings,string role,DetailSettings settings=null)
        {
            V origin;var local=Local(footings,out origin);return UnionCore(local,role,settings).Select(p=>p.Select(v=>v+origin).ToArray()).ToList();
        }
        static List<Footing> Local(IEnumerable<Footing> source,out V origin)
        {
            var list=source.ToList();if(list.Count==0){origin=new V();return list;}
            var ends=list.SelectMany(f=>new[]{f.A,f.B}).ToList();origin=new V((ends.Min(v=>v.X)+ends.Max(v=>v.X))/2,(ends.Min(v=>v.Y)+ends.Max(v=>v.Y))/2);
            var result=list.Select(Codec.Clone).ToList();var shift=origin;foreach(var f in result){f.A-=shift;f.B-=shift;}return result;
        }
        static List<V[]> UnionCore(IEnumerable<Footing> footings,string role,DetailSettings settings)
        {
            var all=footings.Where(f=>role=="beam"?!f.PadOnly:role=="base"?!f.BeamOnly:f.Section.Lean>0).ToList();var output=new List<V[]>();
            foreach(var level in all.GroupBy(f=>DrawingLevel(f,role,settings))){
                var group=level.ToList();Geometry result=Geometry.Empty;
                foreach(var f in group)if(Envelope(f,group,role,settings).Length>=3)result=Geometry.Combine(result,Polygon(Envelope(f,group,role,settings)),GeometryCombineMode.Union,null,0.01,ToleranceType.Absolute);
                output.AddRange(result.GetFlattenedPathGeometry(0.01,ToleranceType.Absolute).Figures.Select(Points).Select(Simplify).Where(p=>p.Length>2));
            }
            return output;
        }
        // Drawing envelopes join at their own edges. Beam lengths and end extras are not edited.
        internal static V[] JoinedOutline(Footing f,IEnumerable<Footing> all,string role,DetailSettings settings=null)
        {
            var polygon=f.Outline(role);
            // Independent beam bedding stays under its own footprint. Joining it to the
            // footing's base/lean envelope creates protrusions on the far side.
            if(f.Stair||f.BeamOnly&&role=="lean")return polygon;
            if(f.PadOnly)return polygon;
            foreach(bool start in new[]{true,false}){
                var endpoint=start?f.A:f.B;var outward=f.Direction*(start?-1:1);
                var main=all.Where(x=>x!=f&&!x.PadOnly&&x.Length>=1&&Math.Abs(DrawingLevel(x,role,settings)-DrawingLevel(f,role,settings))<.01&&Math.Abs(x.Direction.Cross(f.Direction))>0.05&&V.Distance(endpoint,x.A,x.B)<=x.Section.Beam/2+0.02).OrderBy(x=>V.Distance(endpoint,x.A,x.B)).FirstOrDefault();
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
            V origin;var local=Local(footings,out origin);return SlopeNetworkCore(local,settings).Select(l=>Tuple.Create(l.Item1+origin,l.Item2+origin)).ToList();
        }
        static List<Tuple<V,V>> SlopeNetworkCore(IEnumerable<Footing> footings,DetailSettings settings)
        {
            var output=new List<Tuple<V,V>>();
            foreach(var group in footings.Where(f=>!f.BeamOnly&&!f.PadOnly).GroupBy(f=>Top(f,settings))){
                var all=group.ToList();if(!all.Any(f=>f.Section.Sloped))continue;
                var outer=Union(all,"base",settings);var inner=Union(all,"beam",settings);
                var baseMasks=all.Select(f=>JoinedOutline(f,all,"base",settings)).ToList();var beamMasks=all.Select(f=>JoinedOutline(f,all,"beam",settings)).ToList();var flatMasks=all.Where(f=>!f.Section.Sloped).Select(f=>JoinedOutline(f,all,"base",settings)).ToList();var bases=all.Select((f,i)=>Tuple.Create(f,Polygon(baseMasks[i]))).ToList();
                // Pair corresponding corners by the directions of both adjoining edges.
                // Nearest-point matching folds both corners onto one beam corner in a
                // narrow/asymmetric cell, leaving the other slope connections missing.
                foreach(var ring in outer)for(int i=0;i<ring.Length;i++){
                    var a=ring[i];var before=(ring[(i+ring.Length-1)%ring.Length]-a).Unit();var after=(ring[(i+1)%ring.Length]-a).Unit();var candidates=new List<V>();
                    foreach(var target in inner)for(int j=0;j<target.Length;j++){var b=target[j];var u=(target[(j+target.Length-1)%target.Length]-b).Unit();var v=(target[(j+1)%target.Length]-b).Unit();if(before.Dot(u)>.999&&after.Dot(v)>.999||before.Dot(v)>.999&&after.Dot(u)>.999)candidates.Add(b);}
                    foreach(var b in candidates.OrderBy(b=>(b-a).Length)){var d=b-a;if(d.Length<.01)continue;var owners=bases.Where(p=>p.Item1.Section.Sloped&&p.Item2.FillContains(new Point((a+d*.1).X,(a+d*.1).Y))).Select(p=>p.Item1).ToList();if(owners.Count==0)continue;
                        if(Outside(a,b,baseMasks).Any())continue;
                        var masks=beamMasks.Concat(flatMasks).Concat(footings.Where(f=>f.BeamOnly&&Top(f,settings)>=Top(owners[0],settings)-.01).Select(f=>f.Outline("beam"))).Concat(BrickMasks(footings,Top(owners[0],settings)-owners[0].Section.Height+owners[0].Section.Root,settings)).ToList();
                        var visible=Outside(a,b,masks).ToList();if(visible.Count==0)continue;
                        if(!output.Any(l=>(l.Item1-a).Length<.01&&(l.Item2-b).Length<.01))output.AddRange(visible);break;
                    }
                }
            }
            return output;
        }
        internal static List<Tuple<V,V>> DrawingLines(IEnumerable<Footing> source,string role,DetailSettings settings=null)
        {
            V origin;var local=Local(source,out origin);return DrawingLinesCore(local,role,settings).Select(l=>Tuple.Create(l.Item1+origin,l.Item2+origin)).ToList();
        }
        static List<V[]> BrickMasks(IEnumerable<Footing> source,double level,DetailSettings settings)
        {
            var masks=new List<V[]>();foreach(var f in source.Where(f=>f.Brick!=null)){
                if(Top(f,settings)>level+.01)masks.Add(f.Outline("beam"));double depth=f.Brick.BeamHeight;
                foreach(var course in f.Brick.Courses){if(Top(f,settings)-depth>level+.01){var copy=Codec.Clone(f);copy.Section.Width=course.Width;masks.Add(copy.Outline("base"));}depth+=course.Height;}
            }return masks;
        }
        static List<Tuple<V,V>> DrawingLinesCore(IEnumerable<Footing> source,string role,DetailSettings settings)
        {
            var all=source.ToList();var foundations=all.Where(f=>!f.BeamOnly).ToList();var result=new List<Tuple<V,V>>();
            // Equal-level members share one exterior. Mutual polygon masks remove both
            // copies of a coincident exterior cap, opening a gap in the footing rail.
            var beamBoundaries=role=="beam"||role=="lean"?all.GroupBy(f=>DrawingLevel(f,role,settings)).ToDictionary(g=>g.Key,g=>Union(g,role,settings)):null;
            Action<V,V,double,List<V[]>> stroke=(a,b,level,masks)=>{
                var segments=role=="beam"||role=="lean"?OnBoundary(a,b,beamBoundaries[level]):new[]{Tuple.Create(a,b)};
                foreach(var segment in segments)result.AddRange(Outside(segment.Item1,segment.Item2,masks));
            };
            Action<V[]> edges=p=>{for(int i=0;i<p.Length;i++)result.Add(Tuple.Create(p[i],p[(i+1)%p.Length]));};
            foreach(var level in foundations.GroupBy(f=>DrawingLevel(f,role,settings))){
                var masks=all.Where(b=>b.BeamOnly&&(role=="beam"||role=="lean"?DrawingLevel(b,role,settings)>level.Key+.01:Top(b,settings)>=level.Key-.01)).Select(b=>b.Outline(role=="lean"?"lean":"beam")).ToList();
                var ids=new HashSet<string>(level.Select(f=>f.Id));masks.AddRange(BrickMasks(all.Where(f=>!ids.Contains(f.Id)),level.Key,settings));
                foreach(var p in Union(level,role,settings))for(int i=0;i<p.Length;i++)stroke(p[i],p[(i+1)%p.Length],level.Key,masks);
            }
            if(role=="base"){
                var courses=new List<Tuple<double,Footing>>();
                foreach(var f in foundations.Where(f=>f.Brick!=null)){double depth=f.Brick.BeamHeight;foreach(var c in f.Brick.Courses.Take(f.Brick.Courses.Count-1)){
                    var layer=Codec.Clone(f);layer.Brick=null;layer.Section.Width=c.Width;layer.Section.Level=Top(f,settings)-depth;courses.Add(Tuple.Create(layer.Section.Level,layer));depth+=c.Height;
                }}
                foreach(var group in courses.GroupBy(c=>Math.Round(c.Item1,5)))foreach(var p in Union(group.Select(c=>c.Item2),"base"))edges(p);
                return result;
            }
            // Keep actual member footprints; separate union rings include courtyard holes and
            // treating each ring as filled would incorrectly hide beams in the open interior.
            foreach(var beam in all.Where(f=>f.BeamOnly&&(role!="lean"||f.Section.Lean>0))){
                var masks=foundations.Where(f=>Top(f,settings)>=Top(beam,settings)-(role=="lean"?beam.Section.Height:0)-0.01).Select(f=>JoinedOutline(f,foundations,role=="beam"&&Top(beam,settings)>=Top(f,settings)-0.01?"beam":"base",settings)).ToList();
                if(role=="beam")masks=foundations.Where(f=>f.Brick==null&&Top(f,settings)>Top(beam,settings)+.01).Select(f=>JoinedOutline(f,foundations,"base",settings)).ToList();
                masks.AddRange(BrickMasks(foundations,DrawingLevel(beam,role,settings),settings));
                masks.AddRange(all.Where(b=>b!=beam&&b.BeamOnly&&DrawingLevel(b,role,settings)>DrawingLevel(beam,role,settings)+.01).Select(b=>b.Outline(role)));
                var p=Envelope(beam,all,role,settings);
                for(int i=0;i<p.Length;i++)stroke(p[i],p[(i+1)%p.Length],DrawingLevel(beam,role,settings),masks);
            }
            return role=="beam"||role=="lean"?Coalesce(result):result;
        }
        // Intersect source strokes with the shared exterior, keeping holes as boundaries.
        static IEnumerable<Tuple<V,V>> OnBoundary(V a,V b,List<V[]> rings)
        {
            var d=b-a;double length=d.Length;if(length<.01)yield break;var unit=d/length;
            foreach(var p in rings)for(int i=0;i<p.Length;i++){
                var c=p[i];var e=p[(i+1)%p.Length];
                if(Math.Abs((c-a).Cross(unit))>.01||Math.Abs((e-a).Cross(unit))>.01)continue;
                double lo=Math.Max(0,Math.Min((c-a).Dot(unit),(e-a).Dot(unit))),hi=Math.Min(length,Math.Max((c-a).Dot(unit),(e-a).Dot(unit)));
                if(hi-lo>.01)yield return Tuple.Create(a+unit*lo,a+unit*hi);
            }
        }
        static List<Tuple<V,V>> Coalesce(List<Tuple<V,V>> lines)
        {
            var result=new List<Tuple<V,V>>();foreach(var line in lines){
                var a=line.Item1;var b=line.Item2;var unit=(b-a).Unit();
                for(int i=result.Count-1;i>=0;i--){var other=result[i];if(Math.Abs((other.Item1-a).Cross(unit))>.01||Math.Abs((other.Item2-a).Cross(unit))>.01)continue;
                    double lo=Math.Min((other.Item1-a).Dot(unit),(other.Item2-a).Dot(unit)),hi=Math.Max((other.Item1-a).Dot(unit),(other.Item2-a).Dot(unit));
                    if(lo>(b-a).Length+.01||hi<-.01)continue;
                    b=a+unit*Math.Max((b-a).Length,hi);a+=unit*Math.Min(0,lo);result.RemoveAt(i);i=result.Count;
                }result.Add(Tuple.Create(a,b));
            }return result;
        }
        static V[] Envelope(Footing f,IEnumerable<Footing> source,string role,DetailSettings settings)
        {
            var all=source.ToList();var p=JoinedOutline(f,all,role,settings);
            if(role=="lean"&&f.BeamOnly)foreach(var main in all.Where(m=>!m.BeamOnly&&!m.PadOnly&&m.Section.Side!=0&&Math.Abs(m.Direction.Cross(f.Direction))>.05)){
                // Trim only a beam terminating at the flush edge from inside. An exterior
                // beam has its own bedding; an infinite half-plane must not erase it.
                bool insideA=(f.A-main.A).Dot(main.N)*main.Section.Side>main.Section.Beam/2+.02;
                bool insideB=(f.B-main.A).Dot(main.N)*main.Section.Side>main.Section.Beam/2+.02;
                if(insideA&&V.Distance(f.B,main.A,main.B)<=main.Section.Beam/2+.02||insideB&&V.Distance(f.A,main.A,main.B)<=main.Section.Beam/2+.02)p=ClipHalfPlane(p,main.A,main.N,-main.Section.Side*main.Section.Beam/2,main.Section.Side);
            }
            return p;
        }
        static double Top(Footing f,DetailSettings settings)=>settings==null?f.Section.Level:DetailData.PlanTop(settings,f);
        static double DrawingLevel(Footing f,string role,DetailSettings settings)=>Top(f,settings)-(role=="lean"?f.Section.Height:role=="base"?f.Section.Height-f.Section.Root:0);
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
