using System;
using System.IO;
using System.Linq;
using System.Windows;
using Newtonsoft.Json;
namespace BeamSlab
{
 internal static class Release0130Checks
 {
  static Trace L(double x,double y,double a,double b)=>new Trace{A=new Point(x,y),B=new Point(a,b)};
  static System.Collections.Generic.List<Trace> Box(double x,double y,double w,double h)=>PlanGeometry.Ring(new[]{new Point(x,y),new Point(x+w,y),new Point(x+w,y+h),new Point(x,y+h)});
  static void Wall(Plan p,double x,double y,double a,double b,double thickness=110)
  {
   var t=L(x,y,a,b);var n=Trace.Normal(t.B-t.A)*thickness/2;
   p.WallLines.Add(new Trace{A=t.A+n,B=t.B+n});p.WallLines.Add(new Trace{A=t.A-n,B=t.B-n});
  }
  static Plan Grid()
  {
   var p=new Plan();p.Axes.AddRange(new[]{L(0,-1000,0,7000),L(4000,-1000,4000,7000),L(-2000,0,8000,0),L(-2000,6000,8000,6000)});return p;
  }
  internal static void Domain()
  {
   void Check(bool x,string s)=>Tests.Check(x,"0.13: "+s);
   Check(new Plan().BorderTolerance==1&&JsonConvert.DeserializeObject<Plan>("{}").BorderTolerance==1,"new and legacy plans default to 1 mm");
   var legacy=new Plan{BorderTolerance=.25};Check(Plan.Copy(legacy).BorderTolerance==.25,"custom tolerance survives snapshot");
   var p=new Plan();p.Borders.Add(PlanGeometry.Ring(new[]{new Point(-109.7,-110),new Point(4110,-110),new Point(4110,6110),new Point(-110,6110)}));
   var probe=new Member{Route=L(0,0,0,6000)};Check(AxisScope.Clip(p,probe).Sum(t=>t.Length)>5999,"sub-millimetre tilted border keeps perimeter beam");
   p.BorderTolerance=0;Check(AxisScope.Clip(p,probe).Sum(t=>t.Length)<100,"zero tolerance retains strict boundary behaviour");
   p.BorderTolerance=1;p.Borders.Clear();p.Borders.Add(Box(-108,-110,4218,6220));Check(AxisScope.Clip(p,probe).Count==0,"2 mm true outside offset is not accepted by 1 mm tolerance");
   var grid=Grid();var original=JsonConvert.SerializeObject(grid.Axes);grid.Automatic(grid.Types[0]);Check(grid.Beams.All(b=>Math.Min(b.Route.A.X,b.Route.B.X)>=-110.1&&Math.Max(b.Route.A.X,b.Route.B.X)<=4110.1&&Math.Min(b.Route.A.Y,b.Route.B.Y)>=-110.1&&Math.Max(b.Route.A.Y,b.Route.B.Y)<=6110.1),"no-border layout excludes CAD axis presentation tails");Check(JsonConvert.SerializeObject(grid.Axes)==original,"source axes never shortened or extended");
   var remote=Grid();remote.Axes.Add(L(2000,-3000,2000,-2000));remote.Axes.Add(L(1500,-2500,2500,-2500));var finite=AxisScope.StructuralSpan(remote,remote.Axes[0]);Check(Math.Abs(finite.A.Y)<.01&&Math.Abs(finite.B.Y-6000)<.01,"remote lower axes cannot extend another axis beyond its own support crossings");
   grid.Borders.Add(Box(-110,-110,4220,6220.06));grid.Automatic(grid.Types[0]);Check(grid.Zones.Count==1,"0.06 mm floor strip creates no extra slab or label");
   var shortWall=new Plan();shortWall.WallLayers.Add("WALL");shortWall.Beams.Add(new Member{Route=L(0,0,0,3000)});shortWall.Beams.Add(new Member{Route=L(4780,0,4780,3000)});Wall(shortWall,2000,1405,2390,1405);PlanAutomation.WallBeams(shortWall,shortWall.Types[0]);Check(!shortWall.Beams.Any(b=>b.WallKey!=null)&&shortWall.WallWarnings.Any(w=>w.Contains("đoạn hồi")),"390 mm shaft return cannot become 4780 mm beam");
   var overlap=new Plan();overlap.WallLayers.Add("WALL");overlap.Beams.Add(new Member{Code="MAIN",Route=L(0,0,5000,0)});overlap.Beams.Add(new Member{Route=L(0,0,0,3000)});overlap.Beams.Add(new Member{Route=L(5000,0,5000,3000)});Wall(overlap,110,155,4890,155);PlanAutomation.WallBeams(overlap,overlap.Types[0]);Check(!overlap.Beams.Any(b=>b.WallKey!=null)&&overlap.WallWarnings.Any(w=>w.Contains("sát/chồng")),"155 mm parallel offset cannot create overlapping 220 mm beams");
   overlap.WallLines.Clear();Wall(overlap,110,55,4890,55);PlanAutomation.WallBeams(overlap,overlap.Types[0]);Check(!overlap.Beams.Any(b=>b.WallKey!=null)&&overlap.WallWarnings.Count==0,"wall already fully carried by beam does not create extra beam or warning");
   var differentLevel=new Plan();var raised=new Member{AxisKey="AUTO",Top=3900,Route=L(0,0,100,0)};differentLevel.Beams.Add(raised);differentLevel.Beams.Add(new Member{Edited=true,Top=3800,Width=500,Depth=700,Route=L(-100,0,1000,0)});AxisScope.RemoveCoveredAutomatic(differentLevel);Check(differentLevel.Beams.Contains(raised),"plan overlap at different top levels does not erase automatic beam");
   var orphan=new Plan();orphan.Beams.Add(new Member{Route=L(0,-1000,0,1000)});orphan.Beams.Add(new Member{WallKey="A",Route=L(0,0,3000,0)});orphan.Beams.Add(new Member{WallKey="B",Route=L(1500,0,1500,2000)});PlanAutomation.CheckWallSupports(orphan);Check(orphan.Beams.Count==1&&orphan.WallWarnings.Count==2,"post-clip missing supports propagate through dependent wall beams");
  }
  internal static void Native(string dir)
  {
   var file=Path.Combine(dir,"layout-live-input.json");if(!File.Exists(file))return;
   var json=File.ReadAllText(file);var p=JsonConvert.DeserializeObject<Plan>(json);var original=JsonConvert.SerializeObject(new{p.Axes,p.Columns,p.Borders,p.Background,p.WallLines});
   p.Automatic(p.Types.First(),p.Types.First());
   File.WriteAllText(Path.Combine(dir,"layout-first.json"),JsonConvert.SerializeObject(p,Formatting.Indented));
   Tests.Check(p.BorderTolerance==1,"Live fixture defaults to 1 mm");
   Tests.Check(p.Beams.Where(b=>b.AxisKey!=null&&Math.Abs(b.Route.A.X-3240)<.1&&Math.Abs(b.Route.B.X-3240)<.1).Sum(b=>b.Route.Length)>8400,"Live finite endpoint floating error cannot drop lower axis-2 span");
   var left=p.Beams.Where(b=>b.AxisKey!=null&&Math.Abs(b.Route.A.X)<.1&&Math.Abs(b.Route.B.X)<.1).Sum(b=>b.Route.Length);Tests.Check(left>8699,"Live left primary beam restored across A-C including both support faces");
   Tests.Check(p.Beams.Where(b=>b.AxisKey!=null&&!b.Edited).All(b=>b.Route.Length>1),"Live automatic beams have no sub-mm remnants");
   Tests.Check(p.Zones.All(z=>{var bounds=PlanGeometry.Path(z.Loops).Bounds;return Math.Min(bounds.Width,bounds.Height)>1;}),"Live 4 thin strip slabs removed");
   Tests.Check(!p.Beams.Any(b=>b.WallKey!=null&&Math.Abs(b.Route.At(.5).Y-1405)<1),"Live shaft return produces no D1-19 parallel overlap");
   Tests.Check(original==JsonConvert.SerializeObject(new{p.Axes,p.Columns,p.Borders,p.Background,p.WallLines}),"Live replay leaves all CAD source geometry unchanged");
   var first=JsonConvert.SerializeObject(p.Beams.Select(b=>new{b.Group,b.Code,b.Route,b.Width,b.Depth}).OrderBy(b=>b.Code).ThenBy(b=>b.Route.A.X).ThenBy(b=>b.Route.A.Y));
   p.Automatic(p.Types.First(),p.Types.First());
   var second=JsonConvert.SerializeObject(p.Beams.Select(b=>new{b.Group,b.Code,b.Route,b.Width,b.Depth}).OrderBy(b=>b.Code).ThenBy(b=>b.Route.A.X).ThenBy(b=>b.Route.A.Y));File.WriteAllText(Path.Combine(dir,"layout-second.json"),JsonConvert.SerializeObject(p,Formatting.Indented));Tests.Check(first==second,"Live rerun retains beam geometry, groups and codes without duplicates");
   File.WriteAllText(Path.Combine(dir,"layout-live-result.json"),JsonConvert.SerializeObject(p,Formatting.Indented));
   var unbounded=Plan.Copy(p);unbounded.Borders.Clear();unbounded.Automatic(unbounded.Types.First());Tests.Check(unbounded.Beams.Where(b=>b.AxisKey!=null&&Math.Abs(b.Route.A.X)<.1&&Math.Abs(b.Route.B.X)<.1).All(b=>Math.Min(b.Route.A.Y,b.Route.B.Y)>1100&&Math.Max(b.Route.A.Y,b.Route.B.Y)<9900),"Live no-border left axis has no tail to CAD axis heads");
   var panel=new Panel(_=>{});panel.Load(p,new System.Collections.Generic.List<Plan>());ReviewFixtures.Save(panel,Path.Combine(dir,"layout-fixed.png"),1350,900);panel.Preview.Fit();ReviewFixtures.Save(panel,Path.Combine(dir,"layout-fixed.png"),1350,900);
  }
 }
}
