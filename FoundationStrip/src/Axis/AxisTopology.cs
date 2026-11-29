// Recognition algorithm adapted from Rainmaker.Axis; kept local to avoid a DLL dependency on Axis.
using System;
using System.Collections.Generic;
using System.Linq;

namespace FoundationStrip {
internal sealed class AxisTrace
{
 public double X1,Y1,X2,Y2;
 public AxisTrace(){}
 internal AxisTrace(double x1,double y1,double x2,double y2){X1=x1;Y1=y1;X2=x2;Y2=y2;}
 internal AxisSegment Segment=>new(X1,Y1,X2,Y2);
}
internal sealed class AxisTopology
{
 public AxisTrace[] Vertical=Array.Empty<AxisTrace>(),Horizontal=Array.Empty<AxisTrace>();
 internal (double x,double y) Node(int i,int j)=>Intersect(Vertical[i].Segment,Horizontal[j].Segment);
 internal static (double x,double y) Intersect(AxisSegment a,AxisSegment b){
  double ax=a.X2-a.X1,ay=a.Y2-a.Y1,bx=b.X2-b.X1,by=b.Y2-b.Y1,den=ax*by-ay*bx;
  if(Math.Abs(den)<1e-9*Math.Sqrt((ax*ax+ay*ay)*(bx*bx+by*by)))throw new ArgumentException("Hai phương trục song song hoặc gần song song, không có giao điểm ổn định.");
  double t=((b.X1-a.X1)*by-(b.Y1-a.Y1)*bx)/den;return(a.X1+t*ax,a.Y1+t*ay);
 }
 internal AxisTopology Relative(double x,double y)=>new(){Vertical=Vertical.Select(t=>new AxisTrace(t.X1-x,t.Y1-y,t.X2-x,t.Y2-y)).ToArray(),Horizontal=Horizontal.Select(t=>new AxisTrace(t.X1-x,t.Y1-y,t.X2-x,t.Y2-y)).ToArray()};
 internal static RecognizedAxes Recognize(AxisSegment[] raw){
  const double tol=AxisGridRecognition.Tolerance;
  var groups=new List<(AxisSegment line,List<(double from,double to)> ranges,bool vertical)>();
  foreach(var s in raw){
   double dx=s.X2-s.X1,dy=s.Y2-s.Y1,length=Math.Sqrt(dx*dx+dy*dy);if(length<=tol)continue;
   if(new[]{s.X1,s.X2,s.Y1,s.Y2}.Any(v=>double.IsNaN(v)||double.IsInfinity(v)))throw new ArgumentException("Tọa độ trục không hợp lệ.");
   bool vertical=Math.Abs(dy)>Math.Abs(dx);if(vertical?dy<0:dx<0){dx=-dx;dy=-dy;}
   double ux=dx/length,uy=dy/length;
   var line=new AxisSegment(s.X1,s.Y1,s.X1+ux,s.Y1+uy);
   int index=groups.FindIndex(g=>g.vertical==vertical&&Math.Abs((g.line.X2-g.line.X1)*uy-(g.line.Y2-g.line.Y1)*ux)<1e-8&&Math.Abs((s.X1-g.line.X1)*uy-(s.Y1-g.line.Y1)*ux)<=tol);
   if(index<0){index=groups.Count;groups.Add((line,new(),vertical));}
   var first=groups[index].line;double a=(s.X1-first.X1)*ux+(s.Y1-first.Y1)*uy,b=(s.X2-first.X1)*ux+(s.Y2-first.Y1)*uy;
   groups[index].ranges.Add((Math.Min(a,b),Math.Max(a,b)));
  }
  var vs=groups.Where(g=>g.vertical).ToList();var hs=groups.Where(g=>!g.vertical).ToList();
  if(vs.Count<2||hs.Count<2||vs.Count>50||hs.Count>50)throw new ArgumentException("Lưới cần 2–50 trục mỗi phương; trục chéo được phân theo hướng gần đứng/ngang.");
  hs=hs.OrderBy(g=>Intersect(vs[0].line,g.line).y).ToList();vs=vs.OrderBy(g=>Intersect(g.line,hs[0].line).x).ToList();
  bool Covers(List<(double from,double to)> ranges,double lo,double hi){double reached=lo;foreach(var r in ranges.OrderBy(r=>r.from)){if(r.to<lo-tol)continue;if(r.from>reached+tol)return false;reached=Math.Max(reached,r.to);if(reached>=hi-tol)return true;}return false;}
  foreach(var g in groups){var cross=g.vertical?hs:vs;var points=cross.Select(other=>Intersect(g.line,other.line)).ToArray();double ux=g.line.X2-g.line.X1,uy=g.line.Y2-g.line.Y1;var positions=points.Select(p=>(p.x-g.line.X1)*ux+(p.y-g.line.Y1)*uy).ToArray();
   if(positions.Zip(positions.Skip(1),(a,b)=>b-a).Any(d=>d<=tol))throw new ArgumentException("Các trục cùng phương cắt chéo nhau trong lưới hoặc giao điểm trùng. Chọn một vùng lưới không bị đảo thứ tự.");
   if(!Covers(g.ranges,g.ranges.Min(r=>r.from),g.ranges.Max(r=>r.to)))throw new ArgumentException("Trục có đoạn bị hở. Không tự nối qua khoảng trống; chọn một đoạn liên tục.");
  }
  bool Within((AxisSegment line,List<(double from,double to)> ranges,bool vertical) g,(double x,double y) p){double t=(p.x-g.line.X1)*(g.line.X2-g.line.X1)+(p.y-g.line.Y1)*(g.line.Y2-g.line.Y1);return g.ranges.Any(r=>t>=r.from-tol&&t<=r.to+tol);}
  foreach(var g in groups)if((g.vertical?hs:vs).Count(other=>{var p=Intersect(g.line,other.line);return Within(g,p)&&Within(other,p);})<2)throw new ArgumentException("Mỗi đoạn trục cần ít nhất hai giao điểm thực với phương còn lại; không kéo dài trục để tạo giao ảo.");
  AxisTrace Trace((AxisSegment line,List<(double from,double to)> ranges,bool vertical) g){double u=g.ranges.Min(r=>r.from),v=g.ranges.Max(r=>r.to),dx=g.line.X2-g.line.X1,dy=g.line.Y2-g.line.Y1;return new(g.line.X1+u*dx,g.line.Y1+u*dy,g.line.X1+v*dx,g.line.Y1+v*dy);}
  var topology=new AxisTopology{Vertical=vs.Select(Trace).ToArray(),Horizontal=hs.Select(Trace).ToArray()};
  var nodes=vs.SelectMany((v,i)=>hs.Select((h,j)=>topology.Node(i,j))).ToArray();double ox=nodes.Min(p=>p.x),oy=nodes.Min(p=>p.y);
  var xp=Enumerable.Range(0,vs.Count).Select(i=>topology.Node(i,0)).ToArray();var yp=Enumerable.Range(0,hs.Count).Select(j=>topology.Node(0,j)).ToArray();
  double[] Distances((double x,double y)[] points,double start){var result=new double[points.Length];result[0]=start;for(int i=1;i<points.Length;i++)result[i]=result[i-1]+Math.Sqrt(Math.Pow(points[i].x-points[i-1].x,2)+Math.Pow(points[i].y-points[i-1].y,2));return result;}
  return new(){X=Distances(xp,ox),Y=Distances(yp,oy),Topology=topology.Relative(ox,oy)};
 }
}

}
