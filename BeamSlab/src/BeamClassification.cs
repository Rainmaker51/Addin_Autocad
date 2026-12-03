using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
namespace BeamSlab
{
 internal static class BeamClassification
 {
  internal static void NormalizeFloor(Plan plan)
  {
   var match=System.Text.RegularExpressions.Regex.Match(plan.Name??"",@"^\s*(?:Mặt bằng|Tầng)\s+(\d+)\s*$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
   if(match.Success&&int.TryParse(match.Groups[1].Value,out int floor)&&floor>0)plan.FloorNumber=floor;
   if(plan.FloorNumber<1)plan.FloorNumber=1;
  }
  internal static (Vector X,Vector Y) Basis(Plan plan)
  {
   try{var grid=Plan.WorldGrid(plan.Axes);var h=grid.Horizontal[0];var v=grid.Vertical[0];var x=new Vector(h.X2-h.X1,h.Y2-h.Y1);var y=new Vector(v.X2-v.X1,v.Y2-v.Y1);x.Normalize();y.Normalize();return(x,y);}catch(ArgumentException){return(new Vector(1,0),new Vector(0,1));}
  }
  internal static bool Vertical(Plan plan,Member member)
  {var basis=Basis(plan);var d=member.Route.B-member.Route.A;return Math.Abs(Vector.CrossProduct(d,basis.Y))<Math.Abs(Vector.CrossProduct(d,basis.X));}
  internal static Point LabelPoint(Plan plan,string group)
  {var member=plan.Beams.First(b=>b.Group==group);var basis=Basis(plan);return Midpoint(plan,group)+(Vertical(plan,member)?-basis.X:basis.Y)*200;}
  internal static Point LabelPosition(Plan plan,string group,Point current)
  {return (current-(Midpoint(plan,group)+new Vector(0,150))).Length<.1?LabelPoint(plan,group):current;}
  internal static Point Midpoint(Plan plan,string group)
  {
   var parts=plan.Beams.Where(b=>b.Group==group).Select(b=>b.Route.Offset(b.Shift)).ToList();
   if(parts.Count==0)return new Point();
   var ends=parts.SelectMany(t=>new[]{t.A,t.B}).Where(p=>parts.Count(t=>(t.A-p).Length<.1||(t.B-p).Length<.1)==1).OrderBy(p=>p.X).ThenBy(p=>p.Y).ToArray();
   var cursor=ends.FirstOrDefault();if(ends.Length==0)cursor=parts[0].A;
   double remaining=parts.Sum(p=>p.Length)/2;
   while(parts.Count>0)
   {
    var next=parts.FirstOrDefault(t=>(t.A-cursor).Length<.1||(t.B-cursor).Length<.1)??parts[0];bool reverse=(next.B-cursor).Length<.1;
    if(remaining<=next.Length)return next.At(reverse?1-remaining/next.Length:remaining/next.Length);
    remaining-=next.Length;cursor=reverse?next.A:next.B;parts.Remove(next);
   }
   return cursor;
  }
  static string N(double n)=>Math.Round(n,1).ToString("0.0",CultureInfo.InvariantCulture);
  internal static string Signature(Plan p,string group)
  {
   var members=p.Beams.Where(b=>b.Group==group).ToArray();var b=members[0];
   var parameters=string.Join(";",members.Select(m=>N(m.Width)+","+N(m.Depth)+","+N(m.Top)).Distinct().OrderBy(s=>s));
   string support="";
   if(BeamRoles.Role(p,b)=="Chính")
   {
    try
    {
     var input=BeamExportData.Main(p,group,220);
     string Span(StructuralDetails.Protocol.BeamSpan s,bool reverse)=>N(s.Length)+":"+(reverse?s.RightKind:s.LeftKind)+":"+N(reverse?s.RightSupport:s.LeftSupport)+":"+N(reverse?-s.RightEccentricity:s.LeftEccentricity)+":"+(reverse?s.LeftKind:s.RightKind)+":"+N(reverse?s.LeftSupport:s.RightSupport)+":"+N(reverse?-s.LeftEccentricity:s.RightEccentricity);
     var forward=N(input.LeftCantilever)+"/"+string.Join("/",input.Spans.Select(s=>Span(s,false)))+"/"+N(input.RightCantilever);
     var reverse=N(input.RightCantilever)+"/"+string.Join("/",input.Spans.AsEnumerable().Reverse().Select(s=>Span(s,true)))+"/"+N(input.LeftCantilever);
     support=string.CompareOrdinal(forward,reverse)<0?forward:reverse;
    }
    catch(InvalidOperationException){support="chưa xác định gối:"+group;}
   }
   var type=p.Types.FirstOrDefault(t=>t.Id==b.TypeId);
   p.DetailSettings.Overrides.TryGetValue(group,out var settings);
   bool main=BeamRoles.Role(p,b)=="Chính";var section=main?null:BeamSection.Read(p,group).OrderByDescending(s=>s.Coverage).FirstOrDefault();
   int form=main?1:settings?.Form??(section==null?7:BeamExportData.Form(section));
   return BeamRoles.Role(p,b)+"|"+parameters+"|"+N(BeamConnections.Length(p,members))+"|"+support+"|"+N(b.Diameter??settings?.Diameter??(main?20:18))+"|"+type?.Steel+"|"+type?.TallSteel+"|"+form+"|"+(settings?.Flipped??false)+"|"+N(settings?.Dense??150)+"|"+N(settings?.Normal??200)+(main?"":"|"+(settings?.Representative??section?.Signature))+(members.Any(m=>m.SeparateType)?"|riêng:"+group:"");
  }
  internal static void Consolidate(Plan p,bool renumber=false)
  {
   NormalizeFloor(p);string prefix="D"+p.FloorNumber+"-";
   string Correct(string code)=>code==null?null:System.Text.RegularExpressions.Regex.Replace(code,@"^D\d+-(\d+)$",prefix+"$1");
   var routes=BeamRoles.Ordered(p).ToArray();var keys=routes.ToDictionary(g=>g.Key,g=>Signature(p,g.Key));
   var live=new HashSet<string>(keys.Values);var remembered=renumber?new Dictionary<string,string>():p.BeamCodes.Where(k=>live.Contains(k.Key)).ToDictionary(k=>k.Key,k=>Correct(k.Value));
   var assigned=new Dictionary<string,string>();var used=new HashSet<string>();int next=1;
   foreach(var route in routes)
   {
    string key=keys[route.Key];
    if(!assigned.TryGetValue(key,out string code))
    {
     remembered.TryGetValue(key,out code);
     if(string.IsNullOrWhiteSpace(code)||used.Contains(code))code=null;
     if(code==null&&!renumber){var old=Correct(route.First().Code);if(!string.IsNullOrWhiteSpace(old)&&old.StartsWith(prefix,StringComparison.Ordinal)&&!used.Contains(old)&&!remembered.Any(k=>k.Key!=key&&k.Value==old))code=old;}
     if(code==null){while(used.Contains(prefix+next)||remembered.Any(k=>k.Key!=key&&k.Value==prefix+next))next++;code=prefix+next++;}
     used.Add(code);assigned[key]=code;
    }
    foreach(var member in route)member.Code=code;
    if(p.Labels.TryGetValue(route.Key,out var position))p.Labels[route.Key]=LabelPosition(p,route.Key,position);
   }
   p.BeamCodes=assigned;
  }
  internal static void SplitCrossing(Plan plan,Member first,Member second,int which)
  {
   var a=first.Route.Offset(first.Shift);var b=second.Route.Offset(second.Shift);
   var hits=BeamConnections.Intersections(a,b).Where(t=>t>=0&&t<=1).Select(a.At).Where(p=>BeamConnections.Intersections(b,new Trace{A=p-(a.B-a.A),B=p+(a.B-a.A)}).Any(t=>t>=0&&t<=1)).ToArray();
   if(hits.Length!=1)throw new InvalidOperationException("Hai dầm cần có đúng một giao điểm trên tuyến thực.");
   void Split(Member m)
   {
    var route=m.Route.Offset(m.Shift);double t;
    if(!route.IsArc)t=Vector.Multiply(hits[0]-route.A,route.B-route.A)/(route.B-route.A).LengthSquared;
    else {var v=hits[0]-route.Center;var w=route.A-route.Center;double angle=Math.Atan2(Vector.CrossProduct(w,v),Vector.Multiply(w,v));if(route.Sweep>0&&angle<0)angle+=2*Math.PI;if(route.Sweep<0&&angle>0)angle-=2*Math.PI;t=angle/route.Sweep;}
    if(t<=.00001||t>=.99999)
    {
     string previous=m.Group;var cut=route.At(t<=.00001?0:1);var peers=plan.Beams.Where(b=>b.Group==previous&&b.Id!=m.Id).ToArray();
     var other=peers.FirstOrDefault(b=>new[]{b.Route.Offset(b.Shift).A,b.Route.Offset(b.Shift).B}.Any(p=>(p-cut).Length<.1));if(other==null)return;
     var seed=t<=.00001?m:other;var moved=new List<Member>{seed};var available=plan.Beams.Where(b=>b.Group==previous&&b.Id!=seed.Id).ToList();
     for(int i=0;i<moved.Count;i++)foreach(var candidate in available.ToArray()){var c=candidate.Route.Offset(candidate.Shift);var s=moved[i].Route.Offset(moved[i].Shift);if(new[]{c.A,c.B}.Any(p=>(p-cut).Length>.1&&new[]{s.A,s.B}.Any(q=>(p-q).Length<.1))){moved.Add(candidate);available.Remove(candidate);}}
     if(available.Count==0)return;string group=Plan.NewId(),kind=BeamRoles.Role(plan,m);
     foreach(var part in moved){if(part.AxisKey!=null)plan.SuppressedSpans.Add(part.AxisKey);part.Group=group;part.RoleOverride=kind;part.AxisKey=null;part.AxisLabel=null;part.Edited=true;}
     foreach(var part in available)part.RoleOverride=kind;plan.Labels.Remove(previous);
     if(plan.DetailSettings.Overrides.TryGetValue(previous,out var saved))plan.DetailSettings.Overrides[group]=Plan.Copy(saved);
     foreach(var label in plan.ExtraLabels.Where(l=>l.Owner==previous))if((label.Position-Midpoint(plan,group)).Length<(label.Position-Midpoint(plan,previous)).Length)label.Owner=group;
     return;
    }
    string original=m.Group,role=BeamRoles.Role(plan,m);var copy=Plan.Copy(m);copy.Id=Plan.NewId();copy.Group=Plan.NewId();copy.Route=m.Route.Part(t,1);copy.Edited=true;copy.RoleOverride=role;copy.AxisKey=null;copy.AxisLabel=null;
    if(m.AxisKey!=null)plan.SuppressedSpans.Add(m.AxisKey);m.AxisKey=null;m.AxisLabel=null;m.RoleOverride=role;m.Route=m.Route.Part(0,t);m.Edited=true;
    var connected=new List<Member>{copy};var remaining=plan.Beams.Where(b=>b.Group==original&&b.Id!=m.Id).ToList();
    for(int i=0;i<connected.Count;i++)foreach(var part in remaining.ToArray()){var r=part.Route.Offset(part.Shift);var c=connected[i].Route.Offset(connected[i].Shift);if(new[]{r.A,r.B}.Any(p=>new[]{c.A,c.B}.Any(q=>(p-q).Length<.1))){part.Group=copy.Group;part.RoleOverride=role;connected.Add(part);remaining.Remove(part);}}
    plan.Beams.Add(copy);plan.Labels.Remove(original);
    if(plan.DetailSettings.Overrides.TryGetValue(original,out var settings))plan.DetailSettings.Overrides[copy.Group]=Plan.Copy(settings);
    foreach(var label in plan.ExtraLabels.Where(l=>l.Owner==original))if((label.Position-Midpoint(plan,copy.Group)).Length<(label.Position-Midpoint(plan,original)).Length)label.Owner=copy.Group;
   }
   if(which==0||which==2)Split(first);if(which==1||which==2)Split(second);
  }
 }
 public sealed class PlanTagSettings
 {
  public string BeamTemplate {get;set;}="2935eabe9487443287f31e8e69c95495";
  public string SecondaryTemplate {get;set;}="2935eabe9487443287f31e8e69c95495";
  public string LibraryId {get;set;}
  public string SlabTemplate {get;set;}
  public string Root {get;set;}
  public Dictionary<string,Point> SlabPositions {get;set;}=new Dictionary<string,Point>();
 }
}
