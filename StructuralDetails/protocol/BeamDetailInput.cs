using System;
using System.Collections.Generic;
using System.Linq;
namespace StructuralDetails.Protocol
{
 internal static class BeamMeasures
 {
  internal static double DisplayLength(double value)=>Math.Round(value/10,0,MidpointRounding.AwayFromZero)*10;
 }
 internal enum BeamSupportKind { Column, Beam }
 internal sealed class BeamSpan
 {
  public double Length {get;set;}
  public double LeftSupport {get;set;}=220;
  public double RightSupport {get;set;}=220;
  public double LeftEccentricity {get;set;}
  public double RightEccentricity {get;set;}
  public BeamSupportKind LeftKind {get;set;}=BeamSupportKind.Column;
  public BeamSupportKind RightKind {get;set;}=BeamSupportKind.Column;
  public string LeftAxis {get;set;}
  public string RightAxis {get;set;}
  public double B {get;set;}public double H {get;set;}public double Level {get;set;}
  public double ClearLength=>Length+RightEccentricity-LeftEccentricity-(LeftSupport+RightSupport)/2;
  public double Reinforcement=>Through?ClearLength:Math.Ceiling((ClearLength/4-.000001)/100)*100;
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
  // Cantilevers are measured from the end support axis to the concrete tip.
  public double LeftCantilever {get;set;}
  public double RightCantilever {get;set;}
  public string ComponentId {get;set;}public string PlanId {get;set;}
  public List<BeamSpan> Spans {get;set;}=new List<BeamSpan>();
  public void Validate()
  {
   if(SectionForm<1||SectionForm>7||WingWidth<=0||LeftDepth<=0||RightDepth<=0||Cover<=0||DenseSpacing<=0||NormalSpacing<=0||
     new[]{WingWidth,LeftDepth,RightDepth,Cover,DenseSpacing,NormalSpacing}.Any(v=>double.IsNaN(v)||double.IsInfinity(v))||
     new[]{LeftLevel,RightLevel}.Any(v=>v.HasValue&&(double.IsNaN(v.Value)||double.IsInfinity(v.Value))))throw new InvalidOperationException("Thông số mặt cắt/tai sàn/đai không hợp lệ.");
   if(new[]{LeftCantilever,RightCantilever}.Any(v=>double.IsNaN(v)||double.IsInfinity(v)||v<0))throw new InvalidOperationException("Chiều dài công xôn không hợp lệ.");
   if(Longitudinal && (Spans==null||Spans.Count==0||Spans.Count>100))throw new InvalidOperationException("Khai báo từ 1 đến 100 nhịp dầm.");
   foreach(var s in Spans??new List<BeamSpan>())if(new[]{s.Length,s.LeftSupport,s.RightSupport,s.LeftEccentricity,s.RightEccentricity,s.B,s.H,s.Level}.Any(v=>double.IsNaN(v)||double.IsInfinity(v))||s.Length<=0||s.LeftSupport<=0||s.RightSupport<=0||s.B<=0||s.H<=Cover*2||s.ClearLength<=0)throw new InvalidOperationException("Nhịp, tiết diện hoặc bề rộng gối không hợp lệ.");
   if(Longitudinal)
   {
    var first=Spans[0];
    if(Spans.Any(s=>Math.Abs(s.B-220)>.01||Math.Abs(s.H-first.H)>.01||Math.Abs(s.Level-first.Level)>.01))throw new InvalidOperationException("Dầm chính đợt này chỉ hỗ trợ b=220, H và cốt đồng nhất toàn tuyến.");
    for(int i=1;i<Spans.Count;i++)if(Math.Abs(Spans[i-1].RightSupport-Spans[i].LeftSupport)>.01||Math.Abs(Spans[i-1].RightEccentricity-Spans[i].LeftEccentricity)>.01||Spans[i-1].RightKind!=Spans[i].LeftKind)throw new InvalidOperationException("Hai nhịp liền kề phải dùng cùng bề rộng, độ lệch và loại gối chung.");
    if(Spans.Any(s=>!Enum.IsDefined(typeof(BeamSupportKind),s.LeftKind)||!Enum.IsDefined(typeof(BeamSupportKind),s.RightKind)))throw new InvalidOperationException("Loại gối không hợp lệ.");
    if(LeftCantilever>0&&LeftCantilever<=first.LeftSupport/2-first.LeftEccentricity||RightCantilever>0&&RightCantilever<=Spans.Last().RightSupport/2+Spans.Last().RightEccentricity)throw new InvalidOperationException("Công xôn phải vươn ra ngoài mép gối.");
    if(DenseSpacing!=150||NormalSpacing!=200||Cover!=25)throw new InvalidOperationException("Dầm chính dùng lớp bảo vệ 25, đai gối/công xôn a150 và đai giữa a200 theo mẫu.");
   }
  }
 }
}
