using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 public sealed class BeamExportSettings
 {
  public string Root {get;set;}public string LibraryId {get;set;}
  public double Gap {get;set;}=1000;
  public DetailFrameSettings Frame {get;set;}=new DetailFrameSettings();
  public Dictionary<string,BeamDetailOverride> Overrides {get;set;}=new Dictionary<string,BeamDetailOverride>();
 }
 public sealed class BeamDetailOverride
 {
  public string TemplateId {get;set;}public int? Revision {get;set;}public int? Form {get;set;}
  public bool Flipped {get;set;}public string Representative {get;set;}
  public double? Diameter {get;set;}public double Dense {get;set;}=150;public double Normal {get;set;}=200;
  public double Support {get;set;}=220;public double WingWidth {get;set;}=200;public string Mode {get;set;}
 }
 internal static class BeamExportData
 {
  internal static int Form(BeamSection s)
  {
   bool l=s.LeftTop.HasValue,r=s.RightTop.HasValue;
   bool lt=l&&Math.Abs(s.LeftTop.Value-s.Top)<.1,rt=r&&Math.Abs(s.RightTop.Value-s.Top)<.1;
   bool lb=l&&Math.Abs(s.LeftTop.Value-s.LeftDepth.Value-(s.Top-s.Height))<.1,rb=r&&Math.Abs(s.RightTop.Value-s.RightDepth.Value-(s.Top-s.Height))<.1;
   if(l&&r){if(lt&&rt)return 1;if(lb&&rb)return 5;if(lt&&rb)return 4;return 6;}if(l||r)return lt||rt?2:lb||rb?3:6;return 7;
  }
  internal static void SetForm(BeamDetailInput input,int form,double top,double h)
  {
   input.SectionForm=form;input.LeftLevel=null;input.RightLevel=null;
   if(new[]{1,2,4}.Contains(form))input.LeftLevel=top;
   if(new[]{3,5}.Contains(form))input.LeftLevel=top-h+input.LeftDepth;
   if(form==1||form==6)input.RightLevel=top;
   if(form==4||form==5)input.RightLevel=top-h+input.RightDepth;
   if(form==6)input.LeftLevel=top-150;
  }
  sealed class SupportNode {internal double Station,Width,Offset;internal string Axis;internal BeamSupportKind Kind;}
  internal static List<BeamSpan> Spans(Plan plan,string group,double fallback)
   =>Main(plan,group,fallback).Spans;
  internal static BeamDetailInput Main(Plan plan,string group,double fallback)
  {
   var members=plan.Beams.Where(b=>b.Group==group).ToArray();
   if(members.Length==0)throw new InvalidOperationException("Không tìm thấy tuyến dầm.");
   void CheckBearings(string current,HashSet<string> path){if(!path.Add(current))throw new InvalidOperationException("Quan hệ dầm đỡ tạo vòng; kiểm tra lại các tuyến đỡ nhau.");foreach(var link in plan.Bearings.Where(b=>b.BeamGroup==current))CheckBearings(link.SupportGroup,new HashSet<string>(path));}
   CheckBearings(group,new HashSet<string>());
   if(members.Any(b=>Math.Abs(b.Width-220)>.01||Math.Abs(b.Depth-members[0].Depth)>.01||Math.Abs(b.Top-members[0].Top)>.01))throw new InvalidOperationException("Dầm chính cần b=220, H/cốt đồng nhất toàn tuyến.");
   if(members.Any(b=>b.Route.IsArc))throw new InvalidOperationException("Chi tiết dọc dầm cong cần mẫu triển khai cong riêng; chọn xuất mặt cắt.");
   var d=members[0].Route.B-members[0].Route.A;d.Normalize();if(Math.Abs(d.X)>Math.Abs(d.Y)?d.X<0:d.Y<0)d=-d;
   var basePoint=members[0].Route.Offset(members[0].Shift).A;double Station(Point p)=>Vector.Multiply(p-basePoint,d);
   if(members.Any(b=>Math.Abs(Vector.CrossProduct(b.Route.B-b.Route.A,d))>.01 || Math.Abs(Vector.CrossProduct(b.Route.Offset(b.Shift).A-basePoint,d))>Math.Max(.1,b.Width)))throw new InvalidOperationException("Tuyến dầm không thẳng/liên tục; tách tuyến hoặc xuất mặt cắt.");
   double min=members.Min(b=>Math.Min(Station(b.Route.Offset(b.Shift).A),Station(b.Route.Offset(b.Shift).B))),max=members.Max(b=>Math.Max(Station(b.Route.Offset(b.Shift).A),Station(b.Route.Offset(b.Shift).B)));
   double covered=min;foreach(var part in members.Select(b=>new[]{Math.Min(Station(b.Route.Offset(b.Shift).A),Station(b.Route.Offset(b.Shift).B)),Math.Max(Station(b.Route.Offset(b.Shift).A),Station(b.Route.Offset(b.Shift).B))}).OrderBy(p=>p[0])){if(part[0]>covered+.1)throw new InvalidOperationException("Tuyến dầm có khoảng hở; tách nhóm trước khi xuất.");covered=Math.Max(covered,part[1]);}
   var nodes=new List<SupportNode>();
   string AxisName(double t)
   {
    for(int i=0;i<plan.Axes.Count;i++){var a=plan.Axes[i];if(a.IsArc)continue;var w=a.B-a.A;double cross=Vector.CrossProduct(d,w);if(Math.Abs(cross)<.01)continue;double hit=Vector.CrossProduct(a.A-basePoint,w)/cross;if(Math.Abs(hit-t)<1&&AxisScope.OnSegment(a,basePoint+d*hit))return plan.AxisDisplayName(i);}return null;
   }
   foreach(var column in plan.Columns)
   {
    var cut=ColumnGeometry.Cut(column,basePoint,d);if(cut==null)continue;double t=(cut.Item1+cut.Item2)/2;
    if(t<min-fallback||t>max+fallback)continue;
    double axis=t;string name=null;bool hasAxis=false;
    for(int i=0;i<plan.Axes.Count;i++)
    {
     var a=plan.Axes[i];if(a.IsArc)continue;var w=a.B-a.A;double cross=Vector.CrossProduct(d,w);if(Math.Abs(cross)<.01)continue;
     double hit=Vector.CrossProduct(a.A-basePoint,w)/cross;
     if(hit<cut.Item1-.1||hit>cut.Item2+.1)continue;
     if(!hasAxis||Math.Abs(hit-t)<Math.Abs(axis-t)){hasAxis=true;axis=hit;name=AxisScope.OnSegment(a,basePoint+d*hit)?plan.AxisDisplayName(i):null;}
    }
    nodes.Add(new SupportNode{Station=axis,Offset=t-axis,Width=cut.Item2-cut.Item1,Kind=BeamSupportKind.Column,Axis=name});
   }
   foreach(var other in plan.Beams.Where(b=>b.Group!=group&&!b.Route.IsArc&&BeamConnections.LevelsMeet(b,members[0])))
   {
    var route=other.Route.Offset(other.Shift);var w=route.B-route.A;double cross=Vector.CrossProduct(d,w);if(Math.Abs(cross)<.01)continue;
    double t=Vector.CrossProduct(route.A-basePoint,w)/cross,u=Vector.CrossProduct(route.A-basePoint,d)/cross;
    if(u<-.00001||u>1.00001||t<min-fallback||t>max+fallback)continue;
    bool explicitBearing=plan.Bearings.Any(b=>b.BeamGroup==group&&b.SupportGroup==other.Group);
    bool stronger=BeamRoles.Role(plan,members[0])=="Phụ"&&BeamRoles.Role(plan,other)=="Chính";
    if(!explicitBearing&&!stronger)continue;
    if(BeamRoles.Role(plan,members[0])=="Chính"&&t>min+other.Width+1&&t<max-other.Width-1)continue;
    if(plan.Bearings.Any(b=>b.BeamGroup==other.Group&&b.SupportGroup==group)){if(explicitBearing)throw new InvalidOperationException("Hai dầm đang nhận đỡ lẫn nhau. Kiểm tra lại quan hệ dầm đỡ.");continue;}
    if(nodes.Any(n=>Math.Abs(n.Station+n.Offset-t)<=n.Width/2+.1))continue;
    nodes.Add(new SupportNode{Station=t,Width=other.Width/Math.Abs(Vector.CrossProduct(d,w/w.Length)),Kind=BeamSupportKind.Beam,Axis=AxisName(t)});
   }
   nodes=nodes.OrderBy(n=>n.Station).GroupBy(n=>Math.Round(n.Station,1)).Select(g=>g.OrderBy(n=>n.Kind).First()).ToList();
   if(nodes.Count<2)throw new InvalidOperationException("Chưa xác định đủ hai gối thực tế. Chọn layer cột hoặc khai báo dầm đỡ; không lấy giao trục làm gối.");   var spans=new List<BeamSpan>();for(int i=0;i<nodes.Count-1;i++)
   {
    double station=(nodes[i].Station+nodes[i+1].Station)/2;var member=members.OrderBy(b=>Math.Abs(Station(b.Route.Offset(b.Shift).At(.5))-station)).First();
    spans.Add(new BeamSpan{Length=nodes[i+1].Station-nodes[i].Station,LeftSupport=nodes[i].Width,RightSupport=nodes[i+1].Width,LeftEccentricity=nodes[i].Offset,RightEccentricity=nodes[i+1].Offset,LeftKind=nodes[i].Kind,RightKind=nodes[i+1].Kind,LeftAxis=nodes[i].Axis,RightAxis=nodes[i+1].Axis,B=member.Width,H=member.Depth,Level=member.Top});
   }
   var result=new BeamDetailInput{Longitudinal=true,Spans=spans};
   if(nodes[0].Station+nodes[0].Offset-min>spans[0].LeftSupport/2+.1)result.LeftCantilever=nodes[0].Station-min;
   if(max-nodes.Last().Station-nodes.Last().Offset>spans.Last().RightSupport/2+.1)result.RightCantilever=max-nodes.Last().Station;
   result.Validate();return result;
  }
 }
}
