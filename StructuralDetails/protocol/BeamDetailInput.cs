using System;
using System.Collections.Generic;
using System.Linq;
namespace StructuralDetails.Protocol
{
 internal sealed class BeamSpan
 {
  public double Length {get;set;}
  public double LeftSupport {get;set;}=220;
  public double RightSupport {get;set;}=220;
  public string LeftAxis {get;set;}
  public string RightAxis {get;set;}
  public double B {get;set;}public double H {get;set;}public double Level {get;set;}
  public double Reinforcement=>Through?Length:Math.Ceiling((Length/4-.000001)/100)*100;
  public bool Through=>Math.Round(Length,3)<3000;
 }
 internal sealed class BeamDetailInput
 {
  public bool Longitudinal {get;set;}
  public int SectionForm {get;set;}=1;
  public double? LeftLevel {get;set;}public double? RightLevel {get;set;}
  public double LeftDepth {get;set;}=120;public double RightDepth {get;set;}=120;
  public double WingWidth {get;set;}=200;
  public double DenseSpacing {get;set;}=150;public double NormalSpacing {get;set;}=200;
  public double Cover {get;set;}=25;
  public string ComponentId {get;set;}public string PlanId {get;set;}
  public List<BeamSpan> Spans {get;set;}=new List<BeamSpan>();
  public void Validate()
  {
   if(SectionForm<1||SectionForm>7||WingWidth<=0||LeftDepth<=0||RightDepth<=0||Cover<=0||DenseSpacing<=0||NormalSpacing<=0||
     new[]{WingWidth,LeftDepth,RightDepth,Cover,DenseSpacing,NormalSpacing}.Any(v=>double.IsNaN(v)||double.IsInfinity(v))||
     new[]{LeftLevel,RightLevel}.Any(v=>v.HasValue&&(double.IsNaN(v.Value)||double.IsInfinity(v.Value))))throw new InvalidOperationException("Thông số mặt cắt/tai sàn/đai không hợp lệ.");
   if(Longitudinal && (Spans==null||Spans.Count==0||Spans.Count>100))throw new InvalidOperationException("Khai báo các nhịp dầm.");
   foreach(var s in Spans??new List<BeamSpan>())if(new[]{s.Length,s.LeftSupport,s.RightSupport,s.B,s.H,s.Level}.Any(v=>double.IsNaN(v)||double.IsInfinity(v))||s.Length<=0||s.LeftSupport<=0||s.RightSupport<=0||s.B<=0||s.H<=Cover*2||s.Length<=(s.LeftSupport+s.RightSupport)/2)throw new InvalidOperationException("Nhịp, tiết diện hoặc bề rộng gối không hợp lệ.");
  }
 }
}
