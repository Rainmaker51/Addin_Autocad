using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 internal static class Release090Checks
 {
  internal static void Domain()
  {
   void Check(bool ok,string text)=>Tests.Check(ok,"0.9.0: "+text);
   Trace Line(double x,double y,double a,double b)=>new Trace{A=new Point(x,y),B=new Point(a,b)};
   List<Trace> Column(double x,double y)=>PlanGeometry.Ring(new[]{new Point(x-50,y-150),new Point(x+250,y-150),new Point(x+250,y+150),new Point(x-50,y+150)});
   var p=new Plan{Top=3900};var main=new Member{Code="old",RoleOverride="Chính",AxisKey="axis",Top=3900,Route=Line(-50,0,10200,0),ExactLength=true};p.Beams.Add(main);
   foreach(double x in new[]{0d,4500,9000}){p.Columns.Add(Column(x,0));p.Axes.Add(Line(x,-1000,x,1000));p.AxisNames.Add("T"+x);}
   p.Beams.Add(new Member{RoleOverride="Phụ",Top=3900,Route=Line(10200,-1000,10200,1000)});
   var input=BeamExportData.Main(p,main.Group,220);
   Check(input.Spans.Count==2&&input.RightCantilever==1200,"secondary beam at cantilever tip creates no extra support");
   Check(input.Spans[0].Length==4500&&input.Spans[0].LeftEccentricity==100&&input.Spans[0].LeftAxis=="T0","axis stays on grid; actual eccentric column stored");
   Check(input.Spans[0].ClearLength==4200,"clear span uses actual column faces");
   var layout=BeamAssemblyLayout.Create(input,20);Check(layout.Start==-50&&layout.End==10200&&layout.Zones[0].Start==250,"body and ties follow real eccentric faces");
   var shortCantilever=Plan.Copy(input);shortCantilever.LeftCantilever=120;shortCantilever.Validate();Check(BeamAssemblyLayout.Create(shortCantilever,20).Start==-120,"cantilever is outside actual eccentric support face even when shorter than centered half-width");
   var mirror=Plan.Copy(input);mirror.Spans[0].RightEccentricity=double.NaN;bool invalid=false;try{mirror.Validate();}catch(InvalidOperationException){invalid=true;}Check(invalid,"reject nonfinite support offset");
   var second=new Member{RoleOverride="Chính",Top=3900,Route=Line(-50,2000,10200,2000),ExactLength=true};p.Beams.Add(second);
   foreach(double x in new[]{0d,4500,9000})p.Columns.Add(Column(x,2000));
   p.Beams.Add(new Member{RoleOverride="Phụ",Top=3900,Route=Line(1400,1500,1400,2500)});
   BeamClassification.Consolidate(p);Check(main.Code==second.Code&&main.Code=="D1-1","identical beams with different secondary crossings share code");
   second.SeparateType=true;BeamClassification.Consolidate(p);Check(main.Code!=second.Code,"explicit separate type");second.SeparateType=false;BeamClassification.Consolidate(p);Check(main.Code==second.Code,"return to matching type without renumbering other types");
   var split=new Plan();var a=new Member{Route=Line(0,0,9000,0),ExactLength=true};var b=new Member{Route=Line(1000,-1000,1000,1000),ExactLength=true};split.Beams.AddRange(new[]{a,b});BeamClassification.SplitCrossing(split,a,b,2);
   Check(split.Beams.Count==4&&split.Beams.Select(m=>m.Group).Distinct().Count()==4,"split both at actual crossing as independent routes");
   Check(BeamClassification.Midpoint(split,a.Group)==new Point(500,0),"each split route has its own midpoint");
   var slabs=new Plan();slabs.Beams.Add(new Member{Route=Line(5000,0,5000,6000)});slabs.Borders.Add(PlanGeometry.Ring(new[]{new Point(0,0),new Point(10000,0),new Point(10000,6000),new Point(0,6000)}));PlanGeometry.Rebuild(slabs);
   Check(PlanTags.SlabGroups(slabs).Count==1,"same-level adjacent slabs across beam share one elevation");slabs.Zones[1].Top=100;Check(PlanTags.SlabGroups(slabs).Count==2,"different level remains separate");
   var saved=Plan.Copy(p);Check(saved.FloorNumber==1&&saved.BeamCodes.Count>0&&saved.Beams[0].Code==main.Code,"DWG snapshot preserves floor and type assignments");
  }
 }
}
