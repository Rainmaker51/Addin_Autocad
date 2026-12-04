using System;
using System.IO;
using System.Linq;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using App = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(BeamSlab.Tests))]

namespace BeamSlab
{
    public sealed partial class Tests
    {
        static int count;
        static Plan wallFixture;
        internal static void Check(bool answer, string description)
        {
            if (!answer) throw new InvalidOperationException(description);
            count++;
        }
        static Trace LineAt(double x, double y, double a, double b) => new Trace { A = new Point(x, y), B = new Point(a, b) };
        static Plan Rectangle()
        {
            var plan = new Plan { Top = 3400 };
            plan.Borders.Add(PlanGeometry.Ring(new[] { new Point(0, 0), new Point(8000, 0), new Point(8000, 6000), new Point(0, 6000) }));
            return plan;
        }

        [STAThread]
        public static int Main()
        {
            try { Domain(); Layout(); Console.WriteLine("PASS " + count + " checks"); return 0; }
            catch (System.Exception e) { Console.Error.WriteLine(e); return 1; }
        }

        static void Domain()
        {
            Release090Checks.Domain();
            Release0100Checks.Run();
            Release0110Checks.Domain();
            Release0120Checks.Domain();
            Release0130Checks.Domain();
            RevisionChecks();
            var presets=new Plan();
            var originalType=presets.Types.Single().Id;
            for(int i=0;i<20;i++)presets=Plan.Copy(presets);
            Check(presets.Types.Count==1 && presets.Types[0].Id==originalType,"Repeated snapshots preserve single default type");
            var duplicate=new BeamType();
            presets.Types.Add(duplicate);
            presets.Beams.Add(new Member {TypeId=duplicate.Id,Route=LineAt(0,0,5000,0)});
            presets.Types.Add(new BeamType{Name="Dầm riêng",Width=220,Depth=450});
            presets=Plan.Copy(presets);
            Check(presets.Types.Count==2 && presets.Types.Any(t=>t.Id==duplicate.Id) &&
                presets.Beams[0].TypeId==duplicate.Id,"Repair old duplicated defaults while preserving used identity");
            Check(presets.Types.Any(t=>t.Name=="Dầm riêng"),"Keep user named type with same dimensions");
            var serialized=Newtonsoft.Json.Linq.JObject.FromObject(new Plan());
            serialized.Remove("Types");
            Check(Newtonsoft.Json.JsonConvert.DeserializeObject<Plan>(serialized.ToString()).Types.Count==1,"Missing types retains usable default");
            var plan = Rectangle();
            PlanGeometry.Rebuild(plan);
            Check(plan.Zones.Count == 1 && Math.Abs(PlanGeometry.Area(plan, plan.Zones[0]) - 48) < .001, "Initial slab area");
            plan.Zones[0].Top = 3350;
            plan.Zones[0].Depth = 140;
            var beam = new Member { Route = LineAt(4000, 0, 4000, 6000), Top = 3350, Width = 200 };
            plan.Beams.Add(beam);
            PlanGeometry.Rebuild(plan);
            Check(plan.Zones.Count == 2 && plan.Zones.All(z => z.Top == 3350 && z.Depth == 140), "Split and inherit");
            Check(Math.Abs(plan.Zones.Sum(z => PlanGeometry.Area(plan, z)) - 46.8) < .001, "Split area");
            Check(PlanGeometry.Scene(plan).Count(x => x.Role == "hidden") == 2, "Two hidden edges under flush slab");
            var clone = Plan.Copy(plan);
            Check(clone.Beams[0].Route.A.X == 4000 && clone.Zones.Count == 2, "Snapshot round trip");
            plan.Beams.Clear();
            PlanGeometry.Rebuild(plan);
            Check(plan.Zones.Count == 1 && plan.Zones[0].Top == 3350, "Merge equivalent slabs");
            plan.Beams.Add(beam);
            PlanGeometry.Rebuild(plan);
            plan.Zones[0].Top = 3200;
            plan.Beams.Clear();
            PlanGeometry.Rebuild(plan);
            Check(plan.Zones.Count == 1 && !plan.Zones[0].NeedsReview, "Merge unlike slabs to one level and thickness");
            Check(Math.Abs(plan.Zones.Sum(z => PlanGeometry.Area(plan, z)) - 48) < .001, "Merge preview fills former beam footprint");

            Check(new Plan().ColumnFaceX==110 && new Plan().ColumnFaceY==110,"Default column faces 110");
            var axis = new Plan { Top = 3400, ColumnFaceX=0, ColumnFaceY=0 };
            for (int n = 0; n <= 2; n++)
            {
                axis.Axes.Add(LineAt(10000, 20000+n*3000, 18000, 20000+n*3000));
                axis.Axes.Add(LineAt(10000+n*4000, 20000, 10000+n*4000, 26000));
            }
            axis.Automatic(axis.Types[0]);
            Check(axis.Beams.Count == 12 && axis.Zones.Count == 4, "Full grid has four enclosed bays");
            Check(axis.Beams.Any(b=>b.Route.A.X>=10000), "Grid uses source placement");
            Check(axis.Beams.Single(b => b.Route.A == new Point(10000, 23000) && b.Route.B.Y == 23000).Shift == 0, "Internal beam centered");
            Check(axis.Beams.Single(b => b.Route.A == new Point(10000, 20000) && b.Route.B.Y == 20000).Shift == 110, "Perimeter beam aligned toward inside");
            var modified = axis.Beams.First();
            modified.Width = 325; modified.Edited = true;
            axis.Types[0].Width = 300;
            axis.Automatic(axis.Types[0]);
            Check(axis.Beams.Single(b => b.Id == modified.Id).Width == 325 && axis.Beams.Any(b => b.Width == 300), "Automatic update preserves edited span");
            Check(PlanGeometry.Scene(axis).Any(x => x.Role == "visible") && PlanGeometry.Scene(axis).Any(x => x.Role == "hidden"), "Visible perimeter and hidden inside edges");

            var arc = new Trace { A = new Point(1500, 1500), B = new Point(6500, 1500), Bulge = .25 };
            var arcBeam = new Member { Route = arc, Top = 3500, Width = 200 };
            var curved = Rectangle();
            curved.Beams.Add(arcBeam);
            PlanGeometry.Rebuild(curved);
            Check(curved.Zones.Count == 1, "Free-ended curved beam does not split slab");
            Check(PlanGeometry.Scene(curved).Any(e => e.Curve.IsArc), "Scene preserves analytic arcs");
            Check(Math.Abs(arc.Offset(100).Radius - arc.Radius + 100) < .001, "Exact arc offset");

            var opening = new Zone { Kind = ZoneKind.Opening };
            opening.Loops.Add(PlanGeometry.Ring(new[] { new Point(0, 0), new Point(1000, 0), new Point(1000, 1000), new Point(0, 1000) }));
            curved.Openings.Add(opening);
            var total = PlanGeometry.Area(curved, curved.Zones[0]);
            curved.Openings.Add(Plan.Copy(opening));
            Check(Math.Abs(total - PlanGeometry.Area(curved, curved.Zones[0])) < .001, "Coincident openings only subtract once");
            PlanGeometry.Rebuild(curved);
            Check(curved.Zones.All(z => !PlanGeometry.Path(z.Loops).FillContains(new Point(500,500))), "Opening excluded from slab fill");
            Check(curved.BeamCaption(arcBeam.Group).Contains("20x45") && curved.BeamCaption(arcBeam.Group).Contains("L="), "Beam caption includes size and length");
            Check(curved.SlabCaption(curved.Zones[0]).Contains("S=120"), "Slab caption includes thickness");
            Check((PlanPreview.AtDistance(new Point(10,20),new Vector(3,4),1000)-new Point(610,820)).Length < 1e-8, "Exact drawing length");
            var boundaryPlan = Plan.Copy(axis);
            var right = boundaryPlan.Beams.Where(b => b.Route.A.X == 18000 && b.Route.B.X == 18000).ToArray();
            foreach (var b in right) { b.Route.A += new Vector(500,0); b.Route.B += new Vector(500,0); b.Edited = true; }
            PlanGeometry.UpdateEnvelope(boundaryPlan);
            PlanGeometry.Rebuild(boundaryPlan);
            Check(boundaryPlan.AutomaticBorder.Count==0, "No artificial hull after moving perimeter");
            var edgeType = new BeamType { Width=300,Depth=600 };
            var auto = Plan.Copy(axis);
            auto.ColumnFaceX=110; auto.ColumnFaceY=110;
            auto.Automatic(auto.Types[0],edgeType,true);
            Check(auto.Beams.Any(b => b.Depth==600) && auto.Beams.Any(b=>b.Depth==450), "Separate perimeter and interior presets");
            Check(auto.Zones.Count==4,"110 mm perimeter corners leave only four grid bays");
            var horizontal=auto.Beams.Where(b=>b.Route.A.Y==20000 && b.Route.B.Y==20000).OrderBy(b=>b.Route.A.X).First();
            var vertical=auto.Beams.Where(b=>b.Route.A.X==10000 && b.Route.B.X==10000).OrderBy(b=>b.Route.A.Y).First();
            var corner=new Point(9900,19900);
            Check(PlanGeometry.Path(new[]{PlanGeometry.Outline(horizontal)}).FillContains(corner) &&
                PlanGeometry.Path(new[]{PlanGeometry.Outline(vertical)}).FillContains(corner),"Perimeter beams overlap at exterior corner");
            var originalIds=auto.Beams.Select(b=>b.Id).OrderBy(x=>x).ToArray();
            auto.Automatic(auto.Types[0],edgeType,true);
            Check(originalIds.SequenceEqual(auto.Beams.Select(b=>b.Id).OrderBy(x=>x)),"Repeated corner correction retains span identities");
            var sections=Rectangle();
            var main=new Member{Code="D01",Top=3400,Route=LineAt(0,3000,8000,3000)};
            sections.Beams.Add(main);
            sections.Beams.Add(new Member{Code="D02",Top=3400,Route=LineAt(4000,3000,4000,6000)});
            PlanGeometry.Rebuild(sections);
            var upper=sections.Zones.Where(z=>PlanGeometry.LabelPoint(z).Y>3000).OrderBy(z=>PlanGeometry.LabelPoint(z).X).ToArray();
            upper[0].Top=3350;upper[1].Depth=160;
            var cuts=BeamSection.Read(sections,main.Group);
            Check(cuts.Count>=2 && cuts.Any(s=>s.LeftTop==3350) && cuts.Any(s=>s.LeftDepth==160),"All distinct slab sections along selected beam");
        }

        static void RevisionChecks()
        {
            AutomationChecks();
            var plan=new Plan{Top=3900};
            var a=new Member{Code="D01",Route=LineAt(0,-1000,0,1000),Top=3900};
            var b=new Member{Code="D02",Route=LineAt(5000,-1000,5000,1000),Top=3900};
            var middle=new Member{Code="D03",Route=LineAt(0,0,5000,0),Top=3900};
            plan.Beams.AddRange(new[]{a,b,middle});
            Check(Math.Abs(BeamConnections.Length(plan,new[]{middle})-5220)<.01,"Beam length spans far support faces: 5220");
            middle.Route=LineAt(-110,0,5110,0);
            Check(Math.Abs(BeamConnections.Length(plan,new[]{middle})-5220)<.01,"Far-face input does not double extend");
            Check(plan.BeamCaption(middle.Group)=="D03(22x45).L=5220","Compact beam caption mm length cm section");
            Check(plan.SlabCaption(new Zone{Code="S01",Top=3900})=="S01 +3.9 S=120","Compact slab caption");
            var point=BeamConnections.Snap(plan,new Point(4990,300),new Point(0,300),30,450);
            Check((point-new Point(5000,300)).Length<.01,"Snap to support along locked direction");
            b.Top=5000;
            Check(!BeamConnections.LevelsMeet(middle,b),"Do not join beams separated vertically");b.Top=3900;
            var typedPanel=new Panel(_=>{});var typedPlan=new Plan{Top=3900};
            typedPlan.Beams.AddRange(new[]{Plan.Copy(a),Plan.Copy(b)});typedPanel.Load(typedPlan,new System.Collections.Generic.List<Plan>());
            typedPanel.AddBeam(new[]{LineAt(0,0,5220,0)},true);
            var typed=typedPanel.Plan.Beams.Last();
            Check(Math.Abs(typed.Route.A.X+110)<.01 && Math.Abs(typed.Route.B.X-5110)<.01 && typed.Length==5220,"Typed 5220 starts and ends at far support faces");
            Check(BeamConnections.AtFarSupport(typedPanel.Plan,typed,false),"Typed length recognizes far face connection");
            var selected=middle;
            // Independent material test: no emitted internal segment may have concrete on both sides.
            void NoInternal(Plan fixture,string name)
            {
                var geometries=fixture.Beams.Select(x=>PlanGeometry.Path(new[]{PlanGeometry.Outline(x)})).ToArray();
                bool Material(Point p)=>geometries.Any(g=>g.FillContains(p,.005,System.Windows.Media.ToleranceType.Absolute));
                var edges=PlanGeometry.Scene(fixture);
                var bad=edges.Where(e=>{var p=e.Curve.At(.5);var n=Trace.Normal(e.Curve.B-e.Curve.A)*.3;return Material(p+n)&&Material(p-n);}).ToArray();
                Check(bad.Length==0,name+" "+string.Join(";",bad.Select(e=>e.Curve.A+"->"+e.Curve.B+" mid="+e.Curve.At(.5))));
            }
            NoInternal(plan,"T intersections have no internal end caps or hidden seams");
            plan.Beams.Add(new Member{Top=3900,Route=LineAt(2500,-1000,2500,1000)});
            NoInternal(plan,"Cross intersections have no internal seams");
            int fixtureIndex=0;foreach(var fixture in ReviewFixtures.Junctions())NoInternal(fixture,"Junction "+fixtureIndex++);
            var arcFixture=ReviewFixtures.Junctions()[4];
            var arcEdges=PlanGeometry.Scene(arcFixture).Where(e=>e.Curve.IsArc).ToArray();
            Check(arcEdges.Sum(e=>e.Curve.Length)>arcFixture.Beams[0].Route.Length*1.8,"Both curved exterior edges retained: "+string.Join(";",arcEdges.Select(e=>e.Curve.A+"->"+e.Curve.B)));
            var corner=new Plan{Top=3900};
            corner.Beams.Add(new Member{Top=3900,Route=LineAt(0,0,4000,0)});
            corner.Beams.Add(new Member{Top=3900,Width=300,Route=LineAt(4000,0,4000,3000)});
            NoInternal(corner,"L junction preserves only exterior outline");
            var equalCorner=ReviewFixtures.Junctions()[1];
            var cornerEdges=PlanGeometry.Scene(equalCorner);
            Check(cornerEdges.Any(e=>(e.Curve.A-new Point(4110,-110)).Length<.01 || (e.Curve.B-new Point(4110,-110)).Length<.01),"L exterior sides meet at miter without step");
            Check(!cornerEdges.Any(e=>Math.Abs(e.Curve.A.X-4000)<.01 && Math.Abs(e.Curve.B.X-4000)<.01 && e.Curve.Length<120),"No residual capped end at L corner");
            var opening=new Zone{Kind=ZoneKind.Opening,Code="Ô THÔNG TẦNG",HatchWidth=150,Loops={PlanGeometry.Ring(new[]{new Point(0,0),new Point(4000,0),new Point(4000,3000),new Point(0,3000)})}};
            var hatch=PlanGeometry.Path(PlanGeometry.HatchLoops(opening));
            Check(hatch.GetArea()<2000000 && !hatch.FillContains(new Point(2000,1500))&&hatch.FillContains(new Point(2000,20))&&hatch.FillContains(new Point(20,1500)),"Opening hatch follows two tapered sample sides");
            Check(Plan.Copy(opening).Code=="Ô THÔNG TẦNG","Custom opening label persists");
            var panel=new Panel(_=>{});var slab=Rectangle();PlanGeometry.Rebuild(slab);panel.Load(slab,new System.Collections.Generic.List<Plan>());
            panel.Selection.Add(slab.Zones[0].Id);panel.DeleteSelection();
            Check(panel.Plan.Zones.Count==0,"Delete selection removes slab immediately");
            panel.Edit(p=>p.Name="Renamed");Check(panel.Plan.Zones.Count==0,"Non geometry changes do not recreate deleted slab");
            panel.AddBeam(new[]{LineAt(4000,0,4000,6000)});
            Check(panel.Plan.Zones.Count==2,"New closing beam recreates slab bays");
            var library=new BeamTypeLibrary{Types={new BeamType{Name="Dầm lo?i A",Width=300,Depth=600,Steel="4Ø20",Template="MC1"}}};
            var target=new Plan();library.Import(target,0);var type=target.Types.Last();var id=type.Id;
            target.Beams.Add(new Member{TypeId=id,Width=300,Depth=600,Top=3600,Shift=50,Route=LineAt(0,0,1000,0)});
            library.Types[0].Depth=700;library.Import(target,1);
            Check(target.Types.Last().Depth==700 && target.Beams[0].Depth==600,"Replace definition leaves drawn beam dimensions");
            library.Import(target,2);Check(target.Types.Count==3 && target.Types.Select(x=>x.Name).Distinct().Count()==3,"Import copy has unique type name and ID");
            Check(target.Types.Last().Steel=="4Ø20" && target.Types.Last().Template=="MC1","Type library preserves steel and template");
        }

        static void AutomationChecks()
        {
            SupportAndWallChecks();
            var p=new Plan{Top=3900};
            p.Beams.Add(new Member{Top=3900,Depth=300,Route=LineAt(0,0,4000,0)});
            p.Beams.Add(new Member{Top=3900,Depth=500,Route=LineAt(0,3000,4000,3000)});
            var slab=new Zone{Kind=ZoneKind.AtBeamBottom,Depth=120,Loops={PlanGeometry.Ring(new[]{new Point(0,110),new Point(4000,110),new Point(4000,2890),new Point(0,2890)})}};p.Zones.Add(slab);
            PlanAutomation.BottomSlabs(p);Check(slab.Top==3720&&!slab.BottomLevelMissing,"Slab bottom follows shallow H300 boundary beam, not H500");
            p.Beams[0].Depth=400;slab.Depth=150;PlanAutomation.BottomSlabs(p);Check(slab.Top==3650,"Bottom slab recomputes for beam and slab depth changes");
            p.Beams.Clear();PlanAutomation.BottomSlabs(p);Check(slab.Top==3650&&slab.BottomLevelMissing,"Missing boundary support retains elevation and requests review");
            var walls=new Plan{Top=3900};walls.WallLayers.Add("WALL");
            walls.Beams.Add(new Member{Top=3900,Route=LineAt(0,-1000,0,1000)});walls.Beams.Add(new Member{Top=3900,Route=LineAt(5000,-1000,5000,1000)});
            foreach(var y in new[]{-100.0,100.0}){walls.WallLines.Add(LineAt(100,y,2000,y));walls.WallLines.Add(LineAt(3000,y,4900,y));}
            PlanAutomation.WallBeams(walls,walls.Types[0]);Check(walls.Beams.Count(b=>b.WallKey!=null)==1&&Math.Abs(walls.Beams.Last().Length-5000)<.01,"Wall beam runs through doorway to blocking beams");
            var id=walls.Beams.Last().Id;PlanAutomation.WallBeams(walls,walls.Types[0]);Check(walls.Beams.Count==3&&walls.Beams.Last().Id==id,"Rerun wall layout preserves identity without duplicates");
            walls.Beams.RemoveAll(b=>b.WallKey==null);PlanAutomation.WallBeams(walls,walls.Types[0]);Check(walls.Beams.Count==0&&walls.WallWarnings.Count>0,"Unresolved wall does not bridge arbitrary missing supports");
            var parallel=new Plan();var shortBeam=new Member{Top=3900,Route=LineAt(0,0,1074,0)};parallel.Beams.Add(shortBeam);parallel.Beams.Add(new Member{Top=3900,Width=220,Route=LineAt(-5000,50,6000,50)});
            Check(Math.Abs(BeamConnections.Length(parallel,new[]{shortBeam})-1074)<.01,"Parallel adjacent beam cannot extend short beam by metres");
            var origin=PlanAutomation.GridOrigin(new[]{LineAt(8000,2000,0,2000),LineAt(3000,8000,3000,-1000),LineAt(8000,6000,0,6000),LineAt(7000,8000,7000,-1000)});
            Check((origin-new Point(3000,2000)).Length<.01,"Insertion origin is lower left grid intersection, independent of endpoints");
        }

        static void SupportAndWallChecks()
        {
            var p=new Plan{Top=3900};var main=new Member{Code="D06",RoleOverride="Chính",Top=3900,Route=LineAt(0,-110,0,8110)};p.Beams.Add(main);
            foreach(var y in new[]{0.0,1989,3000,8000})p.Axes.Add(LineAt(-2000,y,2000,y));
            foreach(var y in new[]{0.0,3000,8000})p.Columns.Add(PlanGeometry.Ring(new[]{new Point(-150,y-150),new Point(150,y-150),new Point(150,y+150),new Point(-150,y+150)}));
            p.Beams.Add(new Member{Top=3900,RoleOverride="Phụ",Route=LineAt(-1000,1989,1000,1989)});
            var detail=BeamExportData.Main(p,main.Group,220);
            Check(detail.Spans.Count==2&&detail.Spans[0].Length==3000&&detail.Spans[1].Length==5000,"D06 uses only three actual columns, not axis/secondary crossing at 1989");
            Check(detail.Spans.All(s=>s.LeftSupport==300&&s.RightSupport==300),"Column footprint supplies actual support width instead of 220 default");
            p.Columns.Clear();var blocked=false;try{BeamExportData.Main(p,main.Group,220);}catch(InvalidOperationException){blocked=true;}Check(blocked,"Axis intersections alone cannot fabricate support columns");
            var outlines=PlanGeometry.Ring(new[]{new Point(-150,-250),new Point(150,-250),new Point(150,250),new Point(-150,250)});
            var columns=ColumnGeometry.Footprints(outlines.Concat(outlines));Check(columns.Count==1,"Duplicate outline segments produce one column footprint");
            var cut=ColumnGeometry.Cut(columns[0],new Point(0,0),new Vector(0,1));Check(Math.Abs(cut.Item2-cut.Item1-500)<.01,"Column cut measures section along beam direction");
            // Match the user's red layout: D09 crosses B and the stair area; D08 stops on the lower wall beam.
            var walls=new Plan{Top=3900};walls.WallLayers.Add("WALL");
            foreach(var y in new[]{0.0,4680,6280})walls.Beams.Add(new Member{Top=3900,RoleOverride="Chính",Route=LineAt(0,y,13990,y)});
            foreach(var x in new[]{0.0,4500,9220,13990})walls.Beams.Add(new Member{Top=3900,RoleOverride="Chính",Route=LineAt(x,0,x,6280)});
            void Wall(double x,double y,double a,double b){var line=LineAt(x,y,a,b);var n=Trace.Normal(line.B-line.A)*100;walls.WallLines.Add(new Trace{A=line.A+n,B=line.B+n});walls.WallLines.Add(new Trace{A=line.A-n,B=line.B-n});}
            Wall(7000,2800,7000,6170);Wall(10800,1600,10800,6170);Wall(7000,2800,10800,2800);Wall(9330,1600,12600,1600);Wall(12200,110,12200,1600);
            PlanAutomation.WallBeams(walls,walls.Types[0]);var generated=walls.Beams.Where(b=>b.WallKey!=null).ToArray();
            Check(generated.Length==5,"Five wall routes are resolved together, including wall-on-wall support: "+generated.Length+" / "+string.Join("; ",walls.WallWarnings)+" / "+string.Join("; ",generated.Select(b=>b.Route.A+" -> "+b.Route.B)));
            Check(generated.Any(b=>Math.Abs(b.Route.A.X-7000)<1&&Math.Abs(b.Route.A.Y)<1&&Math.Abs(b.Route.B.Y-6280)<1),"D09 extends continuously C to A across intermediate B");
            Check(generated.Any(b=>Math.Abs(b.Route.A.X-10800)<1&&Math.Abs(b.Route.A.Y-1600)<1&&Math.Abs(b.Route.B.Y-6280)<1),"D08 ends at lower horizontal wall beam, not A/B");
            Check(generated.Any(b=>Math.Abs(b.Route.A.X-7000)<1&&Math.Abs(b.Route.B.X-10800)<1&&Math.Abs(b.Route.A.Y-2800)<1),"Middle wall beam connects the two vertical wall beams across D06");
            Check(generated.Any(b=>Math.Abs(b.Route.A.X-9220)<1&&Math.Abs(b.Route.B.X-13990)<1&&Math.Abs(b.Route.A.Y-1600)<1),"Lower wall beam reaches both main supports through doorway gap");
            foreach(var y in new[]{0.0,4680,6280})walls.Axes.Add(LineAt(-1500,y,15000,y));foreach(var x in new[]{0.0,4500,9220,13990})walls.Axes.Add(LineAt(x,-1000,x,7300));
            foreach(var y in new[]{0.0,4680,6280})foreach(var x in new[]{0.0,4500,9220,13990})walls.Columns.Add(PlanGeometry.Ring(new[]{new Point(x-150,y-250),new Point(x+150,y-250),new Point(x+150,y+250),new Point(x-150,y+250)}));
            PlanGeometry.Rebuild(walls);wallFixture=Plan.Copy(walls);
        }

        static void Layout(string render = null)
        {
            var panel = new Panel(_ => { });
            var sample = Rectangle();
            sample.Name = "Tầng 2";
            sample.Beams.Add(new Member { Code = "D01", Top = 3400, Route = LineAt(0, 3000, 8000, 3000) });
            sample.Beams.Add(new Member { Code = "D02", Top = 3400, Route = LineAt(4000, 3000, 4000, 6000) });
            for(int i=0;i<3;i++)sample.Axes.Add(LineAt(i*4000,0,i*4000,6000));
            sample.Axes.Add(LineAt(0,0,8000,0));sample.Axes.Add(LineAt(0,6000,8000,6000));
            PlanGeometry.Rebuild(sample);
            panel.Load(sample, new System.Collections.Generic.List<Plan>());
            panel.Selection.Add(sample.Beams[0].Id);panel.Refresh(false);
            panel.Measure(new Size(1260, 820));
            panel.Arrange(new Rect(0, 0, 1260, 820));
            Check(panel.Preview.ActualWidth > 600 && panel.Preview.ActualHeight > 300, "Main palette layout");
            Check(panel.Preview.AxisMeasures().Count==5,"Axis bay and total dimensions");
            var roundtrip=Plan.Copy(sample);
            roundtrip.ShowSlabLabels=false;roundtrip.ShowTable=true;roundtrip.Scale=75;
            var displayCopy=Plan.Copy(roundtrip);
            Check(!displayCopy.ShowSlabLabels && displayCopy.ShowTable && displayCopy.Scale==75,"Display settings roundtrip");
            var picker=panel.CreateTypePicker(true);
            picker.Search.Text="220x350";
            Check(picker.Choices.Items.Count==0,"Type picker filters dimensions");
            picker.Search.Text="220x450";
            Check(picker.Choices.Items.Count>=1,"Type picker finds section dimensions");
            if(render!=null)
            {
                var visual=(FrameworkElement)picker.Content;
                visual.Measure(new Size(510,700));
                visual.Arrange(new Rect(0,0,510,Math.Min(700,visual.DesiredSize.Height)));
                visual.UpdateLayout();
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(510,(int)Math.Ceiling(visual.ActualHeight),96,96,
                    System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using(var output=File.Create(Path.Combine(Path.GetDirectoryName(render),"type-picker.png")))encoder.Save(output);
            }
            picker.Close();
            if (render != null)
            {
                ReviewFixtures.Render(Path.GetDirectoryName(render),panel.Resources);
                panel.Preview.Fit();
                panel.UpdateLayout();
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(1260, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(panel);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using (var output = File.Create(render)) encoder.Save(output);
                System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject item)
                {
                    yield return item;
                    for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(item);i++)
                        foreach(var child in Descendants(System.Windows.Media.VisualTreeHelper.GetChild(item,i)))yield return child;
                }
                var displayButton=Descendants(panel).OfType<System.Windows.Controls.Button>().First(b=>Equals(b.Content,"Thể hiện ▾"));
                displayButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                var popup=panel.DisplayPopup;
                Check(popup!=null && popup.IsOpen,"Display popup opens from toolbar");
                var content=(FrameworkElement)popup.Child;
                content.Measure(new Size(310,700));
                content.Arrange(new Rect(new Point(),content.DesiredSize));
                content.UpdateLayout();
                var choices=Descendants(content).OfType<System.Windows.Controls.CheckBox>().ToArray();
                Check(choices.Length==10,"Display popup contains separate main/secondary beam switches");
                choices.First(c=>Equals(c.Content,"Mã và tiết diện dầm chính")).IsChecked=false;
                Check(!panel.Plan.ShowMainBeamLabels&&panel.Plan.ShowSecondaryBeamLabels,"Display toggles main labels independently");
                var popupImage=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),(int)Math.Ceiling(content.ActualHeight),96,96,
                    System.Windows.Media.PixelFormats.Pbgra32);
                popupImage.Render(content);
                var popupEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                popupEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(popupImage));
                using(var output=File.Create(Path.Combine(Path.GetDirectoryName(render),"display.png")))popupEncoder.Save(output);
                popup.IsOpen=false;
            }
            if(render!=null)
            {
                if(wallFixture!=null){var wallPanel=new Panel(_=>{});wallPanel.Load(wallFixture,new System.Collections.Generic.List<Plan>());var file=Path.Combine(Path.GetDirectoryName(render),"wall-layout.png");ReviewFixtures.Save(wallPanel,file,1500,940);wallPanel.Preview.Fit();ReviewFixtures.Save(wallPanel,file,1500,940);}
                ReviewFixtures.Render(Path.GetDirectoryName(render),panel.Resources);
                var tabs=FindTab(panel);tabs.SelectedIndex=1;
                ReviewFixtures.Save(panel,Path.Combine(Path.GetDirectoryName(render),"type-manager.png"),1260,1020);
                tabs.SelectedIndex=0;
            }
            panel.Measure(new Size(850, 620));
            panel.Arrange(new Rect(0, 0, 850, 620));
            Check(panel.Preview.ActualWidth > 400 && panel.Preview.ActualHeight > 150, "Compact palette layout");
        }

        static System.Windows.Controls.TabControl FindTab(DependencyObject parent)
        {
            if(parent is System.Windows.Controls.TabControl tab)return tab;
            for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++)
            {var found=FindTab(System.Windows.Media.VisualTreeHelper.GetChild(parent,i));if(found!=null)return found;}
            return null;
        }

        [CommandMethod("BSTESTNATIVE")]
        public void Native()
        {
            var dir = Environment.GetEnvironmentVariable("BEAMSLAB_TEST_ROOT");
            if (string.IsNullOrWhiteSpace(dir) || !File.Exists(Path.Combine(dir, "test-run.json"))) return;
            var report = Path.Combine(dir, "native-result.txt");
            try
            {
                Domain();
                Layout(Path.Combine(dir, "palette.png"));
                OpeningApplyRegression(dir);
                Release0110Checks.Native(dir);
                Release0120Checks.Native(dir);
                Release0130Checks.Native(dir);
                ExportNamesChecks.Native(dir);
                TestLegacy();
                BeamNativeChecks.Run(dir);
                var db = App.DocumentManager.MdiActiveDocument.Database;
                var plan = Rectangle();
                plan.Beams.Add(new Member { Code = "D01", Top = 3500,
                    Route = new Trace { A = new Point(1000, 2000), B = new Point(7000, 2000), Bulge = .22 } });
                plan.Openings.Add(new Zone { Kind = ZoneKind.Opening, Code = "Ô CHỜ", Loops = { PlanGeometry.Ring(new[]
                    { new Point(1000, 3500), new Point(2500, 3500), new Point(2500, 4500), new Point(1000, 4500) }) } });
                PlanGeometry.Rebuild(plan);
                using (var tx = db.TransactionManager.StartTransaction())
                {
                    TestSources(db,tx);
                    Drawing.Apply(db, tx, plan, false, FixtureAssets(db, tx));
                    tx.Commit();
                }
                using (var tx = db.TransactionManager.StartTransaction())
                {
                    var reloaded = Drawing.Load(db, tx).Single();
                    Check(reloaded.Zones.Count == 1 && reloaded.Openings.Count == 1, "Stored plan data");
                    var id = Drawing.Resolve(db, reloaded.Output);
                    var insert = (BlockReference)tx.GetObject(id, OpenMode.ForRead);
                    var btr = (BlockTableRecord)tx.GetObject(insert.BlockTableRecord, OpenMode.ForRead);
                    Check(btr.Cast<ObjectId>().Any(e => tx.GetObject(e, OpenMode.ForRead) is Arc), "Native arc output");
                    Check(btr.Cast<ObjectId>().Any(e => tx.GetObject(e, OpenMode.ForRead) is Hatch), "Native opening hatch");
                    Check(reloaded.Annotations.Count>=2 && reloaded.Annotations.All(o=>
                        ((Entity)tx.GetObject(Drawing.Resolve(db,o.Handle),OpenMode.ForRead)).OwnerId==SymbolUtilityServices.GetBlockModelSpaceId(db)),
                        "Annotations separate from geometry in Model");
                    var firstLabel=(DBText)tx.GetObject(Drawing.Resolve(db,reloaded.Annotations.First(o=>o.Kind=="label").Handle),OpenMode.ForWrite);
                    var dragged=firstLabel.Position+new Vector3d(740,-520,0);
                    firstLabel.Position=dragged;firstLabel.Rotation=.4;firstLabel.Height=210;
                    var labelKey=reloaded.Annotations.First(o=>o.Kind=="label").Key;
                    Drawing.Apply(db,tx,reloaded,false,FixtureAssets(db,tx));
                    var replacement=(DBText)tx.GetObject(Drawing.Resolve(db,reloaded.Annotations.Single(o=>o.Key==labelKey).Handle),OpenMode.ForRead);
                    Check(replacement.Position.DistanceTo(dragged)<.001 && Math.Abs(replacement.Rotation-.4)<1e-8 &&
                        replacement.Height==210,"Reapply preserves dragged label and formatting");
                    var hatchId=btr.Cast<ObjectId>().First(e=>tx.GetObject(e,OpenMode.ForRead) is Hatch);
                    var manualHatch=(Hatch)tx.GetObject(hatchId,OpenMode.ForWrite);manualHatch.PatternScale=57;manualHatch.PatternAngle=.3;manualHatch.EvaluateHatch(true);
                    var extra=new Line(new Point3d(200,200,0),new Point3d(300,300,0));btr.UpgradeOpen();btr.AppendEntity(extra);tx.AddNewlyCreatedDBObject(extra,true);var extraId=extra.ObjectId;
                    Drawing.Apply(db,tx,reloaded,false,FixtureAssets(db,tx));
                    Check(!hatchId.IsErased&&((Hatch)tx.GetObject(hatchId,OpenMode.ForRead)).PatternScale==57&&!extraId.IsErased,"Manual hatch and added presentation do not break Apply");
                    Drawing.Apply(db,tx,reloaded,true,FixtureAssets(db,tx));
                    Check(hatchId.IsErased&&extraId.IsErased,"Restore discards hatch edits and additions inside generated block");
                    reloaded.ShowBeamLabels=false;reloaded.ShowSlabLabels=false;reloaded.ShowOpeningLabels=false;
                    reloaded.ShowHatches=false;reloaded.ShowCenters=false;reloaded.ShowTable=true;
                    Drawing.Apply(db, tx, reloaded, false, FixtureAssets(db, tx));
                    var refreshed=(BlockReference)tx.GetObject(Drawing.Resolve(db,reloaded.Output),OpenMode.ForRead);
                    var contents=((BlockTableRecord)tx.GetObject(refreshed.BlockTableRecord,OpenMode.ForRead)).Cast<ObjectId>()
                        .Select(e=>tx.GetObject(e,OpenMode.ForRead)).ToArray();
                    Check(reloaded.Annotations.Count(o=>o.Kind=="table")==1 && !contents.OfType<Hatch>().Any() && !contents.OfType<DBText>().Any(),
                        "CAD display switches and schedule");
                    Check(!id.IsErased && refreshed.ObjectId==id, "Reapply keeps original geometry block");
                    var scheduleId=Drawing.Resolve(db,reloaded.Annotations.Single(o=>o.Key=="schedule").Handle);
                    tx.GetObject(scheduleId,OpenMode.ForWrite).Erase();
                    Drawing.ResetAnnotations(db,tx,reloaded,false,true,FixtureAssets(db,tx));
                    Check(!Drawing.Resolve(db,reloaded.Annotations.Single(o=>o.Key=="schedule").Handle).IsNull,
                        "Recover missing schedule independently");
                    var blockPosition=refreshed.Position;
                    var anchorLine=((BlockTableRecord)tx.GetObject(refreshed.BlockTableRecord,OpenMode.ForRead)).Cast<ObjectId>()
                        .Select(e=>tx.GetObject(e,OpenMode.ForRead)).OfType<Line>().First();
                    var pointBeforeAnchor=anchorLine.StartPoint.TransformBy(refreshed.BlockTransform);
                    Drawing.SetAnchor(db,tx,reloaded,new Point(370,640));
                    Check(refreshed.Position.DistanceTo(new Point3d(370,640,0))<.001,"Change insertion anchor");
                    Check(anchorLine.StartPoint.TransformBy(refreshed.BlockTransform).DistanceTo(pointBeforeAnchor)<.001,
                        "Changing anchor keeps visible geometry stationary");
                    var aLine=(Line)((BlockTableRecord)tx.GetObject(refreshed.BlockTableRecord,OpenMode.ForRead)).Cast<ObjectId>()
                        .Select(e=>tx.GetObject(e,OpenMode.ForRead)).OfType<Line>().First();
                    var beforeMove=aLine.StartPoint.TransformBy(refreshed.BlockTransform);
                    Drawing.Move(db,tx,reloaded,new Vector(1200,800),Array.Empty<ObjectId>());
                    var afterMove=aLine.StartPoint.TransformBy(refreshed.BlockTransform);
                    Check((afterMove-beforeMove-new Vector3d(1200,800,0)).Length<.001 && reloaded.Placement==new Point(1200,800),
                        "Move geometry and annotations together with reconnection");
                    reloaded.ShowBeamLabels=true;reloaded.ShowSlabLabels=true;
                    Drawing.Apply(db,tx,reloaded,false,FixtureAssets(db,tx));
                    var missingLabel=reloaded.Annotations.First(o=>o.Kind=="label");
                    tx.GetObject(Drawing.Resolve(db,missingLabel.Handle),OpenMode.ForWrite).Erase();
                    Drawing.ResetAnnotations(db,tx,reloaded,true,false,FixtureAssets(db,tx));
                    Check(!Drawing.Resolve(db,reloaded.Annotations.Single(o=>o.Key==missingLabel.Key).Handle).IsNull,
                        "Recover missing label independently");
                    var other = Rectangle();
                    other.Name = "Tầng 2"; other.Placement = new Point(15000, 0);
                    PlanGeometry.Rebuild(other);
                    Drawing.Apply(db, tx, other, false, FixtureAssets(db, tx));
                    Check(Drawing.Load(db, tx).Count == 2 && !Drawing.Resolve(db, reloaded.Output).IsNull, "Isolated floor output");
                    tx.Commit();
                }
                string stableHandle;
                int stableRevision;
                using(var tx=db.TransactionManager.StartOpenCloseTransaction())
                {
                    var first=Drawing.Load(db,tx).First(p=>p.Name!="Tầng 2");
                    stableHandle=first.Output;stableRevision=first.Revision;
                }
                using(var tx=db.TransactionManager.StartTransaction())
                {
                    var candidate=Drawing.Load(db,tx).First(p=>p.Output==stableHandle);
                    var broken=FixtureAssets(db,tx);broken.Symbols.Remove("visible");
                    bool failed=false;
                    try{Drawing.Apply(db,tx,candidate,false,broken);}catch(InvalidOperationException ex){failed=ex.Message.Contains("Layer nét thấy");}
                    Check(failed,"Missing resource rejected with actionable message before rewriting geometry");
                    tx.Abort();
                }
                using(var tx=db.TransactionManager.StartTransaction())
                {
                    var candidate=Drawing.Load(db,tx).First(p=>p.Output==stableHandle);
                    Check(candidate.Revision==stableRevision && !Drawing.Resolve(db,stableHandle).IsNull,"Transaction rollback preserves output and data");
                    var original=(BlockReference)tx.GetObject(Drawing.Resolve(db,stableHandle),OpenMode.ForRead);
                    var copy=new BlockReference(original.Position,original.BlockTableRecord);
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
                    model.AppendEntity(copy);tx.AddNewlyCreatedDBObject(copy,true);
                    bool rejected=false;
                    try{Drawing.Reconnect(db,tx,candidate,copy.ObjectId);}catch(InvalidOperationException){rejected=true;}
                    Check(rejected,"Reject COPY as replacement for original block");
                    tx.Abort();
                }
                var output = Path.Combine(dir, "output.dwg");
                db.SaveAs(output, DwgVersion.Current);
                using (var copy = new Database(false, true))
                {
                    copy.ReadDwgFile(output, FileOpenMode.OpenForReadAndAllShare, false, null);
                    using (var tx = copy.TransactionManager.StartOpenCloseTransaction())
                        Check(Drawing.Load(copy, tx).All(x => !Drawing.Resolve(copy, x.Output).IsNull), "Save/reopen DWG");
                }
                File.WriteAllText(report, "PASS " + count + " checks");
            }
            catch (System.Exception ex) { File.WriteAllText(report, "FAIL " + ex); }
        }

        internal static CadResources FixtureAssets(Database db, Transaction tx)
        {
            var assets = new CadResources();
            foreach (var role in CadResources.Roles.Where(r => r.Kind == "layers")) assets.Symbols[role.Role] = db.LayerZero;
            assets.Symbols["text"] = db.Textstyle;
            assets.HatchParameters["opening-hatch"] = new JObject { ["pattern"] = "ANSI31", ["scale"] = 20, ["angle"] = 0 };
            return assets;
        }

        static void TestSources(Database db,Transaction tx)
        {
            var blocks=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);
            var definition=new BlockTableRecord{Name="BS_TEST_AXES_"+Guid.NewGuid().ToString("N")};
            blocks.Add(definition);tx.AddNewlyCreatedDBObject(definition,true);
            var line=new Line(new Point3d(0,0,0),new Point3d(8000,0,0));
            definition.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);
            var att=new AttributeDefinition{Position=new Point3d(0,0,0),Tag="AXIS",TextString="K1",Height=100};
            definition.AppendEntity(att);tx.AddNewlyCreatedDBObject(att,true);
            var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
            var insert=new BlockReference(new Point3d(1200,3400,0),definition.ObjectId){Rotation=.2};
            model.AppendEntity(insert);tx.AddNewlyCreatedDBObject(insert,true);
            var label=new AttributeReference();
            label.SetAttributeFromBlock(att,insert.BlockTransform);label.TextString="K1";
            insert.AttributeCollection.AppendAttribute(label);tx.AddNewlyCreatedDBObject(label,true);
            var heads=new System.Collections.Generic.List<Tuple<Point,string>>();
            Drawing.ReadHeads(insert,tx,Matrix3d.Identity,heads);
            Check(heads.Count==1 && heads[0].Item2=="K1","Read custom axis ATT from source block");
            var source=new Plan();
            source.BackgroundSources.Add(insert.Handle.ToString());
            source.SourceSignatures[insert.Handle.ToString()]="obsolete-background";
            Drawing.VerifySources(db,tx,source);
            Check(true,"Background edits never block CAD apply verification");
            source.AxisSources.Add(insert.Handle.ToString());
            source.SourceSignatures[insert.Handle.ToString()]=Drawing.SourceSignature(insert,tx);
            label.TextString="K2";
            bool blocked=false;
            try{Drawing.VerifySources(db,tx,source);}catch(InvalidOperationException){blocked=true;}
            Check(blocked,"Detect edited source attribute");
            source.SourceSignatures[insert.Handle.ToString()]=Drawing.SourceSignature(insert,tx);
            Drawing.VerifySources(db,tx,source);
            line.EndPoint=new Point3d(9000,0,0);
            blocked=false;
            try{Drawing.VerifySources(db,tx,source);}catch(InvalidOperationException){blocked=true;}
            Check(blocked,"Detect geometry edited inside block");

            var columnDef=new BlockTableRecord{Name="BS_TEST_COLUMN_"+Guid.NewGuid().ToString("N")};blocks.Add(columnDef);tx.AddNewlyCreatedDBObject(columnDef,true);
            var columnOutline=new Polyline();columnOutline.AddVertexAt(0,new Point2d(-150,-250),0,0,0);columnOutline.AddVertexAt(1,new Point2d(150,-250),0,0,0);columnOutline.AddVertexAt(2,new Point2d(150,250),0,0,0);columnOutline.AddVertexAt(3,new Point2d(-150,250),0,0,0);columnOutline.Closed=true;columnDef.AppendEntity(columnOutline);tx.AddNewlyCreatedDBObject(columnOutline,true);
            var columnRef=new BlockReference(new Point3d(1100,2200,0),columnDef.ObjectId){Rotation=.35};model.AppendEntity(columnRef);tx.AddNewlyCreatedDBObject(columnRef,true);
            var columnCurves=new System.Collections.Generic.List<(string Layer,Trace Curve)>();Drawing.ReadNested(columnRef,tx,Matrix3d.Identity,null,columnCurves);
            var footprint=ColumnGeometry.Footprints(columnCurves.Select(c=>c.Curve));Check(footprint.Count==1&&Math.Abs(PlanGeometry.Path(footprint).GetArea()-150000)<1,"Read true column outline from rotated CAD block: count="+footprint.Count+" area="+PlanGeometry.Path(footprint).GetArea()+" curves="+columnCurves.Count);
            var columnPlan=new Plan();columnPlan.ColumnSources.Add(columnRef.Handle.ToString());columnPlan.SourceSignatures[columnRef.Handle.ToString()]=Drawing.SourceSignature(columnRef,tx);columnOutline.SetPointAt(0,new Point2d(-160,-250));
            blocked=false;try{Drawing.VerifySources(db,tx,columnPlan);}catch(InvalidOperationException){blocked=true;}Check(blocked,"Changed column source requires refresh before exporting dependent geometry");
            using(var circle=new Circle(new Point3d(0,0,0),Vector3d.ZAxis,250)){var rings=ColumnGeometry.Footprints(Drawing.Curves(circle,Matrix3d.Identity));Check(rings.Count==1&&Math.Abs(PlanGeometry.Path(rings).GetArea()-Math.PI*250*250)<100,"Read circular column section");}

            var members=new JObject();
            void Axis(double x1,double y1,double x2,double y2)
            {
                var axis=new Line(new Point3d(x1,y1,0),new Point3d(x2,y2,0));
                model.AppendEntity(axis);tx.AddNewlyCreatedDBObject(axis,true);members[axis.Handle.ToString()]=new JObject();
            }
            Axis(0,0,0,4500);Axis(5000,0,5000,4500);Axis(8000,0,8000,4500);
            Axis(0,0,8000,0);Axis(0,4500,8000,4500);
            var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForWrite);
            var grids=new DBDictionary();nod.SetAt("QA_AXIS_GRIDS",grids);tx.AddNewlyCreatedDBObject(grids,true);
            var record=new Xrecord();grids.SetAt("test",record);tx.AddNewlyCreatedDBObject(record,true);
            var json=new JObject{["SchemaVersion"]=1,["Revision"]=1,["X"]=0,["Y"]=0,["Members"]=members,
                ["Parameters"]=new JObject{["XBays"]=new JArray(5000,3000),["YBays"]=new JArray(4500),
                    ["XLabels"]=new JArray("1","2","3"),["YLabels"]=new JArray("A","B")}};
            void Write()
            {
                var raw=json.ToString(Newtonsoft.Json.Formatting.None);
                using(var buffer=new ResultBuffer())
                {
                    for(int i=0;i<raw.Length;i+=120)buffer.Add(new TypedValue(1,raw.Substring(i,Math.Min(120,raw.Length-i))));
                    record.Data=buffer;
                }
            }
            Write();
            source=new Plan();
            Drawing.ReadManaged(db,tx,source,"test");
            Check(source.Axes.Count==5 && source.AxisNames.SequenceEqual(new[]{"1","2","3","A","B"}),"Read managed Axis grid and labels");
            json["Revision"]=2;Write();blocked=false;
            try{Drawing.VerifySources(db,tx,source);}catch(InvalidOperationException){blocked=true;}
            Check(blocked,"Detect changed managed grid revision");
            Drawing.ReadManaged(db,tx,source,"test");Drawing.VerifySources(db,tx,source);
        }

        static void TestLegacy()
        {
            using(var db=new Database(true,true))
            using(var tx=db.TransactionManager.StartTransaction())
            {
                var plan=Rectangle();
                plan.Beams.Add(new Member{Code="D01",Top=3500,Route=LineAt(0,3000,8000,3000)});
                plan.Openings.Add(new Zone{Code="Ô CHỜ",Kind=ZoneKind.Opening,
                    Loops={PlanGeometry.Ring(new[]{new Point(1000,1000),new Point(2000,1000),new Point(2000,2000),new Point(1000,2000)})}});
                PlanGeometry.Rebuild(plan);
                Drawing.Apply(db,tx,plan,false,FixtureAssets(db,tx));
                var original=Drawing.Resolve(db,plan.Output);
                var block=(BlockReference)tx.GetObject(original,OpenMode.ForRead);
                var definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForWrite);
                foreach(var link in plan.Annotations)
                {
                    var text=(Entity)tx.GetObject(Drawing.Resolve(db,link.Handle),OpenMode.ForWrite);
                    var local=(Entity)text.GetTransformedCopy(block.BlockTransform.Inverse());
                    definition.AppendEntity(local);tx.AddNewlyCreatedDBObject(local,true);text.Erase();
                }
                plan.Annotations.Clear();
                var signature=typeof(Drawing).GetMethod("Signature",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                plan.OutputSignature=(string)signature.Invoke(null,new object[]{block,tx,false,true});
                plan.GeometrySignature=(string)signature.Invoke(null,new object[]{block,tx,true,true});
                Drawing.Save(db,tx,plan);
                Drawing.Apply(db,tx,plan,false,FixtureAssets(db,tx));
                Check(Drawing.Resolve(db,plan.Output)==original && plan.Annotations.Count>0 &&
                    plan.Annotations.All(o=>((Entity)tx.GetObject(Drawing.Resolve(db,o.Handle),OpenMode.ForRead)).OwnerId==
                        SymbolUtilityServices.GetBlockModelSpaceId(db)),"Upgrade legacy inline labels without replacing geometry block");
                tx.Commit();
            }
        }
    }
}
