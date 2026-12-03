using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
namespace StructuralDetails.Protocol
{
 internal sealed class BeamNativePart
 {
  public string Role {get;set;}
  public List<string> Handles {get;set;}=new List<string>();
  public Dictionary<string,string> Objects {get;set;}=new Dictionary<string,string>();
  public double X1 {get;set;}public double X2 {get;set;}public double Top {get;set;}public double Bottom {get;set;}
  public double FixedTopDepth {get;set;}
 }
 internal sealed class BeamAssemblyRecipe
 {
  public List<BeamNativePart> Parts {get;set;}=new List<BeamNativePart>();
  public double FirstAxis {get;set;}public double LastAxis {get;set;}
  public double Top {get;set;}public double Height {get;set;}
  public void Validate()
  {
   foreach(string role in new[]{"body","main","support","span-dim","total-dim","tie","reinforcement-straight","reinforcement-hook","section-plain","section-reinforced","cut"})
    if(!Parts.Any(p=>p.Role==role&&p.Handles.Count>0))throw new InvalidOperationException("Bộ mẫu dầm thiếu cụm: "+role);
   if(Height<=50||LastAxis<=FirstAxis||Parts.Any(p=>p.Handles.Count==0||p.X2<p.X1))throw new InvalidOperationException("Mốc cụm mẫu dầm không hợp lệ.");
  }
 }
 internal sealed class BeamBarRun
 {
  public double Start {get;set;}public double End {get;set;}
  public bool LeftHook {get;set;}public bool RightHook {get;set;}
  public int Mark {get;set;}
 }
 internal sealed class BeamTieZone
 {
  public double Start {get;set;}public double End {get;set;}public double Spacing {get;set;}
 }
 internal sealed class BeamSectionCase
 {
  public int Number {get;set;}public int Mark {get;set;}public double Spacing {get;set;}
  public List<double> Stations {get;set;}=new List<double>();
 }
 internal sealed class BeamAssemblyLayout
 {
  public List<double> Axes {get;set;}=new List<double>();
  public List<double> Supports {get;set;}=new List<double>();
  public List<double> SupportOffsets {get;set;}=new List<double>();
  public List<BeamSupportKind> SupportKinds {get;set;}=new List<BeamSupportKind>();
  public List<BeamBarRun> Bars {get;set;}=new List<BeamBarRun>();
  public List<BeamTieZone> Zones {get;set;}=new List<BeamTieZone>();
  public List<BeamSectionCase> Sections {get;set;}=new List<BeamSectionCase>();
  public double Start {get;set;}public double End {get;set;}
  public static BeamAssemblyLayout Create(BeamDetailInput input,double diameter)
  {
   input.Validate();if(!input.Longitudinal||diameter<=0)throw new InvalidOperationException("Thiếu thông số dầm chính.");
   var result=new BeamAssemblyLayout();double cursor=0;result.Axes.Add(0);result.Supports.Add(input.Spans[0].LeftSupport);result.SupportKinds.Add(input.Spans[0].LeftKind);
   result.SupportOffsets.Add(input.Spans[0].LeftEccentricity);
   foreach(var span in input.Spans){cursor+=span.Length;result.Axes.Add(cursor);result.Supports.Add(span.RightSupport);result.SupportKinds.Add(span.RightKind);result.SupportOffsets.Add(span.RightEccentricity);}
   result.Start=input.LeftCantilever>0?-input.LeftCantilever:result.SupportOffsets[0]-result.Supports[0]/2;
   result.End=cursor+(input.RightCantilever>0?input.RightCantilever:result.SupportOffsets.Last()+result.Supports.Last()/2);
   var intervals=new List<BeamBarRun>();
   void Run(double a,double b)=>intervals.Add(new BeamBarRun{Start=a,End=b});
   void Zone(double a,double b,double spacing){if(b-a>.001)result.Zones.Add(new BeamTieZone{Start=a,End=b,Spacing=spacing});}
   if(input.LeftCantilever>0){Run(result.Start,result.SupportOffsets[0]+result.Supports[0]/2);Zone(result.Start,result.SupportOffsets[0]-result.Supports[0]/2,150);}
   cursor=0;
   foreach(var span in input.Spans)
   {
    double end=cursor+span.Length,left=cursor+span.LeftEccentricity+span.LeftSupport/2,right=end+span.RightEccentricity-span.RightSupport/2,q=span.Reinforcement;
    bool columnLeft=span.LeftKind==BeamSupportKind.Column,columnRight=span.RightKind==BeamSupportKind.Column;
    if(span.Through||2*q>=span.ClearLength&&(columnLeft||columnRight))
    {if(columnLeft||columnRight)Run(cursor+span.LeftEccentricity-span.LeftSupport/2,end+span.RightEccentricity+span.RightSupport/2);Zone(left,right,150);}
    else
    {
     double denseEnd=columnLeft?left+q:left,denseStart=columnRight?right-q:right;
     if(columnLeft){Run(cursor+span.LeftEccentricity-span.LeftSupport/2,denseEnd);Zone(left,denseEnd,150);}
     Zone(denseEnd,denseStart,200);
     if(columnRight){Run(denseStart,end+span.RightEccentricity+span.RightSupport/2);Zone(denseStart,right,150);}
    }
    cursor=end;
   }
   if(input.RightCantilever>0){Run(cursor+result.SupportOffsets.Last()-result.Supports.Last()/2,result.End);Zone(cursor+result.SupportOffsets.Last()+result.Supports.Last()/2,result.End,150);}
   foreach(var run in intervals.OrderBy(r=>r.Start))
   {
    var last=result.Bars.LastOrDefault();
    if(last!=null&&run.Start<=last.End+.001)last.End=Math.Max(last.End,run.End);
    else result.Bars.Add(new BeamBarRun{Start=run.Start,End=run.End});
   }
   var marks=new Dictionary<string,int>();int next=3;
   foreach(var bar in result.Bars)
   {
    bar.LeftHook=bar.Start<=result.Start+.001;bar.RightHook=bar.End>=result.End-.001;
    if(bar.LeftHook)bar.Start=result.Start+input.Cover;if(bar.RightHook)bar.End=result.End-input.Cover;
    // Same fabrication shape, including reversed one-hook bars, shares a mark.
    string key=(bar.End-bar.Start).ToString("0.####",CultureInfo.InvariantCulture)+"/"+((bar.LeftHook?1:0)+(bar.RightHook?1:0))+"/"+diameter.ToString("R",CultureInfo.InvariantCulture)+"/"+(input.Spans[0].H-2*input.Cover).ToString("R",CultureInfo.InvariantCulture);
    if(!marks.TryGetValue(key,out int mark)){mark=next++;marks.Add(key,mark);}bar.Mark=mark;
   }
   foreach(var zone in result.Zones.OrderBy(z=>z.Start))
   {
    double station=(zone.Start+zone.End)/2;var bar=result.Bars.FirstOrDefault(b=>b.Start<=station&&b.End>=station);int mark=bar?.Mark??0;
    var section=result.Sections.FirstOrDefault(s=>s.Mark==mark&&s.Spacing==zone.Spacing);
    if(section==null){section=new BeamSectionCase{Number=result.Sections.Count+1,Mark=mark,Spacing=zone.Spacing};result.Sections.Add(section);}section.Stations.Add(station);
   }
   return result;
  }
 }
}
