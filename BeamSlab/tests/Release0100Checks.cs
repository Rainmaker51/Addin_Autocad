using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
namespace BeamSlab
{
 internal static class Release0100Checks
 {
  internal static void Run()
  {
   void Check(bool ok,string why)=>Tests.Check(ok,"0.10.0: "+why);
   Trace Line(double x,double y,double a,double b)=>new Trace{A=new Point(x,y),B=new Point(a,b)};
   List<Trace> Column(double x,double y)=>PlanGeometry.Ring(new[]{new Point(x-110,y-110),new Point(x+110,y-110),new Point(x+110,y+110),new Point(x-110,y+110)});
   var floor=new Plan{Name="Mặt bằng 1",FloorNumber=2};var beam=new Member{Code="D2-4",RoleOverride="Phụ",ExactLength=true,Route=Line(0,0,5000,0)};floor.Beams.Add(beam);BeamClassification.Consolidate(floor);floor.BeamCodes=floor.BeamCodes.ToDictionary(p=>p.Key,p=>"D2-4");BeamClassification.Consolidate(floor);
   Check(floor.FloorNumber==1&&beam.Code=="D1-4","repair stale floor number and cached code from selected floor name");
   floor.Name="Mặt bằng 3";BeamClassification.Consolidate(floor);Check(beam.Code=="D3-4","changing floor changes prefix without changing type suffix");
   var copied=Plan.Copy(floor);Check(copied.FloorNumber==3&&copied.Beams[0].Code=="D3-4","DWG JSON round trip retains floor codes");
   var split=new Plan();var first=new Member{Code="D1-2",RoleOverride="Phụ",Top=3900,Diameter=18,Route=Line(0,0,5000,0)};var tail=Plan.Copy(first);tail.Id=Plan.NewId();tail.Route=Line(5000,0,8000,0);var crossing=new Member{RoleOverride="Phụ",Route=Line(2000,-1000,2000,1000)};split.Beams.AddRange(new[]{first,tail,crossing});BeamClassification.SplitCrossing(split,first,crossing,0);BeamClassification.Consolidate(split);
   var pieces=split.Beams.Where(b=>b.Top==3900).GroupBy(b=>b.Group).ToArray();Check(pieces.Length==2&&pieces.Select(g=>g.First().Code).Distinct().Count()==2,"split creates separately classified routes");Check(pieces.Any(g=>g.Count()==2)&&pieces.All(g=>g.All(b=>b.RoleOverride=="Phụ"&&b.Diameter==18&&b.Top==3900)),"trailing connected segments move together, retaining role/steel/level");
   var legacy=new Plan();var left=new Member{RoleOverride="Phụ",Route=Line(0,0,2000,0)};var right=Plan.Copy(left);right.Id=Plan.NewId();right.Route=Line(2000,0,6000,0);var atCut=new Member{Route=Line(2000,-1000,2000,1000)};legacy.Beams.AddRange(new[]{left,right,atCut});BeamClassification.SplitCrossing(legacy,left,atCut,0);Check(legacy.Beams.Count==3&&left.Group!=right.Group,"rerun split repairs 0.9 segments at existing shared endpoint without adding geometry");
   var p=new Plan{Top=3900};var mains=new List<Member>();
   foreach(double x in new[]{0d,5000,10000})
   {
    var m=new Member{Code=x==10000?"D1-4":"D1-3",RoleOverride="Chính",Top=3900,Route=Line(x,-110,x,6390),ExactLength=true};p.Beams.Add(m);mains.Add(m);p.Columns.Add(Column(x,0));p.Columns.Add(Column(x,6280));p.Axes.Add(Line(x,-1000,x,7000));p.AxisNames.Add("X"+x);
   }
   p.Axes.Add(Line(-1000,0,11000,0));p.AxisNames.Add("A");p.Axes.Add(Line(-1000,3000,11000,3000));p.AxisNames.Add("B");p.Axes.Add(Line(-1000,6280,11000,6280));p.AxisNames.Add("C");
   var auxiliary=new Member{RoleOverride="Phụ",Top=3900,Route=Line(9000,3000,11000,3000)};p.Beams.Add(auxiliary);p.Bearings.Add(new BeamBearing{BeamGroup=mains[2].Group,SupportGroup=auxiliary.Group});BeamClassification.Consolidate(p);
   Check(mains.All(m=>m.Code=="D1-3")&&mains.Select(m=>m.Group).Distinct().Count()==3,"D1-4 merges into D1-3 quantity three; crossing axis/beam with no column creates no type");Check(BeamExportData.Main(p,mains[2].Group,220).Spans.Count==1,"interior beam crossing is not a column support");
   Check(BeamClassification.LabelPoint(p,mains[0].Group)==new Point(-200,3140),"Y beam label moves left 200 at full route midpoint");
   var horizontal=new Plan();var h=new Member{Route=Line(0,0,6000,0)};horizontal.Beams.Add(h);Check(BeamClassification.LabelPoint(horizontal,h.Group)==new Point(3000,200),"X beam label moves up 200");
   Point Rotate(Point q)=>new Point(q.X*Math.Cos(.3)-q.Y*Math.Sin(.3),q.X*Math.Sin(.3)+q.Y*Math.Cos(.3));var expected=Rotate(BeamClassification.LabelPoint(p,mains[0].Group));var rotated=Plan.Copy(p);foreach(var a in rotated.Axes){a.A=Rotate(a.A);a.B=Rotate(a.B);}foreach(var m in rotated.Beams){m.Route.A=Rotate(m.Route.A);m.Route.B=Rotate(m.Route.B);}Check((BeamClassification.LabelPoint(rotated,mains[0].Group)-expected).Length<.01,"label offset rotates with grid basis");
   Check(PlanTags.DetailCode(p,mains[0].Group)=="0A","main CHITIET begins with zero and uses actual spans");p.DetailSettings.Overrides[auxiliary.Group]=new BeamDetailOverride{Form=3};Check(PlanTags.DetailCode(p,auxiliary.Group)=="3","secondary CHITIET uses selected form");
   var pattern=new Plan();var patterned=new Member{RoleOverride="Chính",Route=Line(-110,0,16110,0),ExactLength=true};pattern.Beams.Add(patterned);foreach(double x in new[]{0d,4500,9000,11500,16000})pattern.Columns.Add(Column(x,0));Check(PlanTags.DetailCode(pattern,patterned.Group)=="0AABA","exact main span pattern AABA");patterned.Route=Line(-1310,0,17210,0);Check(PlanTags.DetailCode(pattern,patterned.Group)=="0CAABAC","cantilevers represented at both actual ends");
   var colors=new Plan{Top=3900};colors.Zones.AddRange(new[]{new Zone{Top=3900},new Zone{Top=3620},new Zone{Top=3620},new Zone{Top=3400}});var palette=SlabPreviewColors.Read(colors);Check(palette.Count==2&&!palette.ContainsKey(3900)&&palette[3620]!=palette[3400],"equal levels share brush, distinct levels differ, floor level has no extra color");
   var opening=new Zone{Kind=ZoneKind.Opening,Loops={PlanGeometry.Ring(new[]{new Point(0,0),new Point(4280,0),new Point(4280,6060),new Point(0,6060)})}};var hatch=PlanGeometry.Path(PlanGeometry.HatchLoops(opening));Check(hatch.FillContains(new Point(20,3000))&&hatch.FillContains(new Point(2000,20))&&!hatch.FillContains(new Point(2000,3000)),"opening has two tapered sides and empty center");Check(Math.Abs(hatch.GetArea()-(4280*opening.OpeningInsetY+6060*opening.OpeningInsetX)/2)<1,"opening geometry matches measured source profile");
  }
 }
}
