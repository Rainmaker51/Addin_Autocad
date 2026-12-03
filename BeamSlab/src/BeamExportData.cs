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
  internal static List<BeamSpan> Spans(Plan plan,string group,double fallback)
  {
   var members=plan.Beams.Where(b=>b.Group==group).ToArray();
   if(members.Any(b=>b.Route.IsArc))throw new InvalidOperationException("Chi tiết dọc dầm cong cần mẫu triển khai cong riêng; chọn xuất mặt cắt.");
   var d=members[0].Route.B-members[0].Route.A;d.Normalize();if(Math.Abs(d.X)>Math.Abs(d.Y)?d.X<0:d.Y<0)d=-d;
   var basePoint=members[0].Route.A;double Station(Point p)=>Vector.Multiply(p-basePoint,d);
   if(members.Any(b=>Math.Abs(Vector.CrossProduct(b.Route.B-b.Route.A,d))>.01 || Math.Abs(Vector.CrossProduct(b.Route.A-basePoint,d))>Math.Max(.1,b.Width)))throw new InvalidOperationException("Tuyến dầm không thẳng/liên tục; tách tuyến hoặc xuất mặt cắt.");
   double min=members.Min(b=>Math.Min(Station(b.Route.A),Station(b.Route.B))),max=members.Max(b=>Math.Max(Station(b.Route.A),Station(b.Route.B)));
   var nodes=new List<Tuple<double,string>>();
   for(int i=0;i<plan.Axes.Count;i++)
   {
    var a=plan.Axes[i];if(a.IsArc)continue;var w=a.B-a.A;double cross=Vector.CrossProduct(d,w);if(Math.Abs(cross)<.01)continue;
    double t=Vector.CrossProduct(a.A-basePoint,w)/cross,u=Vector.CrossProduct(a.A-basePoint,d)/cross;
    if(t>=min-.1&&t<=max+.1&&u>=-.01&&u<=1.01)nodes.Add(Tuple.Create(t,i<plan.AxisNames.Count?plan.AxisNames[i]:null));
   }
   nodes=nodes.OrderBy(n=>n.Item1).GroupBy(n=>Math.Round(n.Item1,1)).Select(g=>g.First()).ToList();
   if(nodes.Count<2)nodes=new List<Tuple<double,string>>{Tuple.Create(min,(string)null),Tuple.Create(max,(string)null)};
   double Support(double t)
   {
    var point=basePoint+d*t;var widths=plan.Beams.Where(b=>b.Group!=group && PlanGeometry.InBeam(b,point) && BeamConnections.LevelsMeet(b,members[0])).Select(b=>b.Width).ToArray();return widths.Length>0?widths.Max():fallback;
   }
   var spans=new List<BeamSpan>();for(int i=0;i<nodes.Count-1;i++)
   {
    double station=(nodes[i].Item1+nodes[i+1].Item1)/2;var member=members.OrderBy(b=>Math.Abs(Station(b.Route.At(.5))-station)).First();
    spans.Add(new BeamSpan{Length=nodes[i+1].Item1-nodes[i].Item1,LeftSupport=Support(nodes[i].Item1),RightSupport=Support(nodes[i+1].Item1),LeftAxis=nodes[i].Item2,RightAxis=nodes[i+1].Item2,B=member.Width,H=member.Depth,Level=member.Top});
   }
   return spans;
  }
 }
}
