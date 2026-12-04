using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
namespace BeamSlab
{
 internal static class PlanAutomation
 {
  internal static Point GridOrigin(IEnumerable<Trace> source)
  {
   var axes=source.Where(t=>!t.IsArc).ToArray();if(axes.Length<2)throw new InvalidOperationException("Cần ít nhất hai trục giao nhau để xác định gốc.");
   var grid=Plan.WorldGrid(axes);var node=grid.Node(0,0);return new Point(node.x,node.y);
  }
  internal static void BottomSlabs(Plan plan)
  {
   foreach(var zone in plan.Zones.Where(z=>z.Kind==ZoneKind.AtBeamBottom))
   {
    var adjacent=plan.Beams.Where(b=>zone.Loops.SelectMany(l=>l).Any(e=>Touches(e,b))).ToArray();
    zone.BottomLevelMissing=adjacent.Length==0;
    if(adjacent.Length>0)zone.Top=adjacent.Max(b=>b.Top-b.Depth)+(zone.Depth??plan.SlabDepth);
   }
  }
  static bool Touches(Trace edge,Member b)
  {
   var route=b.Route.Offset(b.Shift);var outline=PlanGeometry.Outline(b);
   var cuts=PlanGeometry.Breaks(edge,outline).Concat(new[]{0.0,1.0}).OrderBy(x=>x).ToArray();
   for(int i=0;i<cuts.Length-1;i++)
   {
    if((cuts[i+1]-cuts[i])*edge.Length<1)continue;double t=(cuts[i]+cuts[i+1])/2;var point=edge.At(t);
    if(!PlanGeometry.InBeam(b,point))continue;
    var tangent=edge.At(Math.Min(1,t+.0001))-edge.At(Math.Max(0,t-.0001));double u=Math.Max(0,Math.Min(1,PlanGeometry.Parameter(route,point)));
    var beamTangent=route.At(Math.Min(1,u+.0001))-route.At(Math.Max(0,u-.0001));
    if(Math.Abs(Vector.CrossProduct(tangent,beamTangent))<.05*tangent.Length*beamTangent.Length)return true;
   }
   return false;
  }
  sealed class WallRoute
  {
   internal Trace Ray;internal double Min,Max,Start,End,Width;internal WallRoute Left,Right;internal bool LeftMain,RightMain,Valid;
   internal int PrimaryEnds=>(LeftMain?1:0)+(RightMain?1:0);
   internal Point At(double station)=>Ray.At(station);
  }
  internal static void WallBeams(Plan plan,BeamType type)
  {
   plan.WallWarnings.Clear();plan.WallReviewLines.Clear();if(plan.WallLayers.Count==0)return;
   var lines=plan.WallLines.Where(t=>!t.IsArc&&t.Length>100).ToArray();var centers=new List<Tuple<Trace,double>>();
   // Pair overlapping portions rather than consuming an entire face at the first doorway/T junction.
   for(int i=0;i<lines.Length;i++)for(int j=i+1;j<lines.Length;j++)
   {
    var a=lines[i];var b=lines[j];var u=(a.B-a.A)/a.Length;if(Math.Abs(Vector.CrossProduct(u,(b.B-b.A)/b.Length))>.005)continue;
    double separation=Vector.CrossProduct(u,b.A-a.A);if(Math.Abs(separation)<60||Math.Abs(separation)>400)continue;
    double lo=Math.Max(0,Math.Min(Vector.Multiply(b.A-a.A,u),Vector.Multiply(b.B-a.A,u))),hi=Math.Min(a.Length,Math.Max(Vector.Multiply(b.A-a.A,u),Vector.Multiply(b.B-a.A,u)));if(hi-lo<100)continue;
    var mid=a.A+u*((lo+hi)/2);
    if(lines.Any((Trace c)=>c!=a&&c!=b&&Math.Abs(Vector.CrossProduct(u,(c.B-c.A)/c.Length))<.005&&Math.Abs(Vector.CrossProduct(u,c.A-a.A))>1&&Math.Abs(Vector.CrossProduct(u,c.A-a.A))<Math.Abs(separation)-1&&Vector.Multiply(c.A-mid,u)*Vector.Multiply(c.B-mid,u)<0))continue;
    var n=Trace.Normal(u)*(separation/2);centers.Add(Tuple.Create(new Trace{A=a.A+u*lo+n,B=a.A+u*hi+n},Math.Abs(separation)));
   }
   var routes=new List<WallRoute>();
   foreach(var center in centers)
   {
    var line=center.Item1;
    var u=(line.B-line.A)/line.Length;if(u.X<-.001||Math.Abs(u.X)<.001&&u.Y<0)u=-u;
    var route=routes.FirstOrDefault(r=>Math.Abs(Vector.CrossProduct(u,r.Ray.B-r.Ray.A))<.005&&Math.Abs(Vector.CrossProduct(u,line.A-r.Ray.A))<10);
    if(route==null){route=new WallRoute{Ray=new Trace{A=line.A,B=line.A+u},Min=double.MaxValue,Max=double.MinValue,Width=center.Item2};routes.Add(route);}
    route.Width=Math.Min(route.Width,center.Item2);
    var v=route.Ray.B-route.Ray.A;route.Min=Math.Min(route.Min,Math.Min(Vector.Multiply(line.A-route.Ray.A,v),Vector.Multiply(line.B-route.Ray.A,v)));route.Max=Math.Max(route.Max,Math.Max(Vector.Multiply(line.A-route.Ray.A,v),Vector.Multiply(line.B-route.Ray.A,v)));
   }
   var old=plan.Beams.Where(b=>b.WallKey!=null).GroupBy(b=>b.WallKey).ToDictionary(g=>g.Key,g=>g.First());plan.Beams.RemoveAll(b=>b.WallKey!=null&&!b.Edited);
   var probe=new Member{Top=plan.Top,Depth=type.Depth};var primary=plan.Beams.Where(b=>b.WallKey==null&&BeamConnections.LevelsMeet(probe,b)).ToArray();
   double tolerance=AxisScope.Tolerance(plan),reach=Math.Max(400,type.Width*2);
   void Warn(WallRoute r,string reason)
   {
    var point=r.At(r.Min);plan.WallWarnings.Add(reason+" tại ("+point.X.ToString("0.#")+"; "+point.Y.ToString("0.#")+") mm");
    plan.WallReviewLines.Add(new Trace{A=r.At(r.Min),B=r.At(r.Max)});
   }
   // A return around a shaft/door is not a complete wall route. In particular a
   // 390 mm face must not grow into a 4.78 m beam between distant main beams.
   foreach(var r in routes.ToArray())if(r.Max-r.Min<Math.Max(400,type.Width*2))
   {Warn(r,"Đoạn tường ngắn/đoạn hồi: chưa tự tạo dầm, cần kiểm tra");routes.Remove(r);}
   foreach(var r in routes.ToArray())
   {
    var parallel=primary.Where(b=>!b.Route.IsArc&&Math.Abs(Vector.CrossProduct(r.Ray.B-r.Ray.A,(b.Route.B-b.Route.A)/b.Route.Length))<.005).Select(b=>new
    {
     Beam=b,Distance=Math.Abs(Vector.CrossProduct(r.Ray.B-r.Ray.A,b.Route.Offset(b.Shift).A-r.Ray.A)),
     Lo=Math.Min(Vector.Multiply(b.Route.Offset(b.Shift).A-r.Ray.A,r.Ray.B-r.Ray.A),Vector.Multiply(b.Route.Offset(b.Shift).B-r.Ray.A,r.Ray.B-r.Ray.A)),
     Hi=Math.Max(Vector.Multiply(b.Route.Offset(b.Shift).A-r.Ray.A,r.Ray.B-r.Ray.A),Vector.Multiply(b.Route.Offset(b.Shift).B-r.Ray.A,r.Ray.B-r.Ray.A))
    }).Where(x=>Math.Min(x.Hi,r.Max)-Math.Max(x.Lo,r.Min)>tolerance).ToArray();
    var covering=parallel.Where(x=>Math.Abs(x.Beam.Top-plan.Top)<=PlanGeometry.Tolerance&&x.Distance+r.Width/2<=x.Beam.Width/2+tolerance).OrderBy(x=>x.Lo).ToArray();
    double covered=r.Min;foreach(var x in covering)if(x.Lo<=covered+tolerance)covered=Math.Max(covered,x.Hi);
    if(covered>=r.Max-tolerance){routes.Remove(r);continue;}
    var conflict=parallel.FirstOrDefault(x=>x.Distance<(x.Beam.Width+type.Width)/2+tolerance);
    if(conflict!=null){Warn(r,"Tuyến tường sát/chồng dầm "+conflict.Beam.Code+": chưa tạo thêm dầm, cần kiểm tra");routes.Remove(r);}
   }
   Trace SupportTrace(Member b)
   {
    var t=b.Route.Offset(b.Shift);return t.Part(-tolerance/t.Length,1+tolerance/t.Length);
   }
   double? Cross(WallRoute a,WallRoute b)=>BeamConnections.Intersections(a.Ray,new Trace{A=b.At(b.Min),B=b.At(b.Max)}).Select(x=>(double?)x).FirstOrDefault();
   void End(WallRoute r,bool left)
   {
    double raw=left?r.Min:r.Max;
    var primaryHits=primary.SelectMany(b=>BeamConnections.Intersections(r.Ray,SupportTrace(b))).Where(x=>left?x<=raw+reach:x>=raw-reach).OrderBy(x=>Math.Abs(x-raw)).ToArray();
    double? hit=primaryHits.Length>0?(double?)primaryHits[0]:null;WallRoute support=null;
    foreach(var other in routes.Where(o=>o!=r))
    {
     var x=Cross(r,other);if(!x.HasValue||Math.Abs(x.Value-raw)>reach)continue;var p=r.At(x.Value);double t=Vector.Multiply(p-other.Ray.A,other.Ray.B-other.Ray.A);
     if(t<=other.Min+200||t>=other.Max-200)continue;
     if(!hit.HasValue||Math.Abs(x.Value-raw)<Math.Abs(hit.Value-raw)){support=other;hit=x;}
    }
    if(left){r.Start=hit??double.NaN;r.Left=support;r.LeftMain=hit.HasValue&&support==null;}else{r.End=hit??double.NaN;r.Right=support;r.RightMain=hit.HasValue&&support==null;}
   }
   foreach(var r in routes){End(r,true);End(r,false);}
   // A primary-to-primary wall beam can carry a perpendicular wall ending at its original corner.
   // This extends D09 to A, keeps the lower horizontal beam to D07, and terminates D08 on that beam.
   foreach(var r in routes.Where(r=>r.PrimaryEnds<2))foreach(bool left in new[]{true,false})
   {
    double raw=left?r.Min:r.Max;foreach(var other in routes.Where(o=>o!=r&&o.PrimaryEnds==2))
    {
     var hits=BeamConnections.Intersections(r.Ray,new Trace{A=other.At(other.Start),B=other.At(other.End)}).ToArray();if(hits.Length==0||Math.Abs(hits[0]-raw)>reach)continue;
     double current=left?r.Start:r.End;if(!double.IsNaN(current)&&Math.Abs(current-raw)<Math.Abs(hits[0]-raw))continue;
     var p=r.At(hits[0]);double t=Vector.Multiply(p-other.Ray.A,other.Ray.B-other.Ray.A);if(t<=other.Start+200||t>=other.End-200)continue;
     if(left){r.Start=hits[0];r.Left=other;r.LeftMain=false;}else{r.End=hits[0];r.Right=other;r.RightMain=false;}break;
    }
   }
   bool Valid(WallRoute r,HashSet<WallRoute> seen)
   {
    if(!seen.Add(r)||double.IsNaN(r.Start)||double.IsNaN(r.End)||r.End-r.Start<200)return false;
    foreach(var support in new[]{r.Left,r.Right}.Where(o=>o!=null))if(!Valid(support,new HashSet<WallRoute>(seen)))return false;
    foreach(var pair in new[]{Tuple.Create(r.Left,r.Start),Tuple.Create(r.Right,r.End)}.Where(p=>p.Item1!=null))
    {double t=Vector.Multiply(r.At(pair.Item2)-pair.Item1.Ray.A,pair.Item1.Ray.B-pair.Item1.Ray.A);if(t<pair.Item1.Start-.1||t>pair.Item1.End+.1)return false;}
    return true;
   }
   foreach(var r in routes)r.Valid=Valid(r,new HashSet<WallRoute>());
   foreach(var r in routes)
   {
    if(!r.Valid){Warn(r,"Tuyến tường chưa xác định được gối đỡ ở đầu/cuối hoặc phụ thuộc tuyến chưa có gối");continue;}
    var start=r.At(r.Start);var end=r.At(r.End);
    string key=Math.Round(start.X,1)+","+Math.Round(start.Y,1)+"|"+Math.Round(end.X,1)+","+Math.Round(end.Y,1);old.TryGetValue(key,out var prior);
    if(plan.Beams.Any(b=>b.WallKey==key))continue;
    var beam=prior==null?new Member():Plan.Copy(prior);beam.WallKey=key;beam.RoleOverride="Phụ";beam.Route=new Trace{A=start,B=end};beam.Width=type.Width;beam.Depth=type.Depth;beam.Top=plan.Top;beam.TypeId=type.Id;beam.Code=prior?.Code??Plan.NextCode("D",plan.Beams.Select(b=>b.Code));
    var clips=AxisScope.Clip(plan,beam);
    if(clips.Count!=1||Math.Abs(clips[0].Length-beam.Route.Length)>Math.Max(.1,tolerance))
    {Warn(r,"Dầm đỡ tường bị cắt bởi bao sàn: chưa tạo dầm vì mất liên kết gối");continue;}
    if(plan.Beams.Any(b=>BeamConnections.LevelsMeet(b,beam)&&ParallelOverlap(b,beam,tolerance)))
    {Warn(r,"Tuyến tường tạo dầm song song chồng dầm đã có: chưa tạo thêm, cần kiểm tra");continue;}
    plan.Beams.Add(beam);
   }
   if(centers.Count==0&&lines.Length>0){plan.WallWarnings.Add("Chưa nhận được hai mép tường phù hợp.");plan.WallReviewLines.AddRange(lines.Select(Plan.Copy));}
  }
  static bool ParallelOverlap(Member a,Member b,double tolerance)
  {
   if(a.Route.IsArc||b.Route.IsArc)return false;
   var ra=a.Route.Offset(a.Shift);var rb=b.Route.Offset(b.Shift);var u=(ra.B-ra.A)/ra.Length;
   if(Math.Abs(Vector.CrossProduct(u,(rb.B-rb.A)/rb.Length))>.005)return false;
   double distance=Math.Abs(Vector.CrossProduct(u,rb.A-ra.A));
   double x=Vector.Multiply(rb.A-ra.A,u),y=Vector.Multiply(rb.B-ra.A,u);
   return distance<(a.Width+b.Width)/2+tolerance&&Math.Min(ra.Length,Math.Max(x,y))-Math.Max(0,Math.Min(x,y))>tolerance;
  }
  internal static void CheckWallSupports(Plan plan)
  {
   // Validate the geometry that will actually be kept, not the pre-clip graph.
   bool changed;
   do
   {
    changed=false;
    foreach(var b in plan.Beams.Where(b=>b.WallKey!=null&&!b.Edited).ToArray())
    {
     var route=b.Route.Offset(b.Shift);
     var supports=plan.Beams.Where(o=>o.Group!=b.Group&&BeamConnections.LevelsMeet(b,o)).Select(o=>AxisScope.Buffered(PlanGeometry.Path(new[]{PlanGeometry.Outline(o)}),AxisScope.Tolerance(plan))).ToArray();
     bool start=supports.Any(s=>s.FillContains(route.A)),end=supports.Any(s=>s.FillContains(route.B));
     if(start&&end)continue;
     plan.Beams.Remove(b);changed=true;
     plan.WallWarnings.Add(b.Code+": thiếu gối "+(!start&&!end?"đầu và cuối":!start?"đầu":"cuối")+" sau khi giới hạn bao sàn; chưa giữ dầm tự động");
     plan.WallReviewLines.Add(Plan.Copy(b.Route));
    }
   }while(changed);
  }
 }
}
