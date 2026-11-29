using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using FoundationStrip;
class DomainTests
{
    static int count;
    static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);count++;Console.WriteLine("PASS "+label);}
    static Footing F(double a,double b)=>new Footing{A=new V(a,0),B=new V(b,0)};
    static void Near(double a,double b,string name)=>Check(Math.Abs(a-b)<0.001,name);
    [STAThread] static int Main(string[] args)
    {
        try{
            var f=F(0,5000);f.Section.Side=1;var p=f.Outline("base");Near((p[0]-p[3]).Length,1200,"eccentric total width includes beam");Near(p[0].Y,1050,"eccentric inner edge");Near(p[3].Y,-150,"eccentric outer edge aligned to beam");
            p=f.Outline("lean");Near((p[0]-p[3]).Length,1300,"eccentric lean one side only");Near(p[3].Y,-150,"no lean on boundary side");Near(f.Length,5000,"length from beam ends");f.StartExtra=250;f.EndExtra=200;Near(f.Length,5000,"base end extras excluded from length");Near((f.Outline("base")[1]-f.Outline("base")[0]).Length,5450,"base extra both ends");
            f.Section.Side=0;Near((f.Outline("lean")[0]-f.Outline("lean")[3]).Length,1400,"centred lean both sides");
            var project=new Project();project.Footings.Add(F(0,2000));project.Footings.Add(F(2000,6000));project.Normalize();Check(project.Footings.Count==1,"merge continuous collinear same section");Near(project.Footings[0].Length,6000,"merged length");Check(project.Footings[0].Code=="MB01","merge preserves smaller code");
            project.Footings.Add(F(6000,8000));project.Footings.Last().Section.Beam=400;project.Normalize();Check(project.Footings.Count==2,"section change keeps separate codes");
            project=new Project();project.Footings.Add(F(0,2000));project.Footings.Add(F(2001,4000));project.Normalize();Check(project.Footings.Count==2,"gap must not merge");
            project=new Project();project.Footings.Add(F(0,2000));project.Footings.Add(new Footing{A=new V(2000,0),B=new V(2000,2000)});project.Normalize();Check(project.Footings.Count==2,"L has two members");
            project=new Project();project.Footings.Add(F(0,2000));project.Footings.Add(F(2000,4000));project.Footings.Last().Section.Level=-500;project.Normalize();Check(project.Footings.Count==2,"level change splits");
            project=new Project();var a=F(0,2000);a.Section.Side=1;var b=F(4000,2000);b.Section.Side=-1;project.Footings.Add(a);project.Footings.Add(b);project.Normalize();Check(project.Footings.Count==1,"reverse direction with mirrored side merges");Near(project.Footings[0].Length,4000,"reverse merge length");
            var main=F(-3000,3000);main.Section.Beam=400;var branch=new Footing{A=new V(0,-4000),B=new V(0,0)};new Project().JoinEnd(branch,false,main);Near(branch.B.Y,200,"T extends half ACTUAL main width");Near(branch.Length,4200,"T branch length");
            branch=new Footing{A=new V(-3000,-3000),B=new V(0,0)};new Project().JoinEnd(branch,false,main);Near(branch.B.Y,200,"oblique T intersects far edge");Near(branch.B.X,200,"oblique not fixed 150 extension");
            branch=new Footing{A=new V(0,0),B=new V(0,-4000)};new Project().JoinEnd(branch,true,main);Near(branch.A.Y,200,"T start end supports reversed direction");
            project=new Project();project.Footings.Add(main);project.Footings.Add(new Footing{A=new V(0,-4000),B=new V(0,0)});project.Normalize();Near(project.Footings[1].B.Y,200,"automatic T normalisation");project.Normalize();Near(project.Footings[1].B.Y,200,"T normalisation idempotent");
            var vertical=new Footing{A=new V(0,0),B=new V(0,5000)};Near(vertical.Offset(vertical.DimOffset).X,-500,"vertical dimension has perpendicular offset");
            project=new Project();var n1=F(0,2000);n1.Code="MB100";var n2=F(2000,4000);n2.Code="MB99";project.Footings.Add(n1);project.Footings.Add(n2);project.Normalize();Check(project.Footings[0].Code=="MB99","merge code order is numeric");
            project=new Project();project.Footings.Add(F(0,1000));project.Footings.Add(F(500,1500));project.Footings[1].Section.Beam=400;project.Normalize();Check(project.Validate().Any(e=>e.Contains("chồng")),"incompatible axial overlap blocked");
            project=new Project();project.Footings.Add(F(0,1000));project.Normalize();var copy=Codec.Clone(project);Check(copy.Footings[0].Code=="MB01"&&copy.Schema==3,"schema roundtrip");copy.Footings[0].Section.Width=200;Check(copy.Validate().Count>0,"invalid base narrower than beam blocked");
            Near(new Section().Height,600,"new section defaults to 600 mm");Near(Codec.Read<Section>("{\"Name\":\"M-old\",\"Height\":700}").Height,700,"existing 700 mm section retains saved height");
            var geometry=Shapes.Union(new[]{F(0,1000),F(1000,2000)},"base");Check(geometry.Count==1,"union removes joint seam");var bounds=Shapes.Polygon(geometry[0]).Bounds;Near(bounds.Width,2000,"union length");Near(bounds.Height,1200,"union width");
            var frame=new Project();frame.Footings.Add(new Footing{A=new V(0,0),B=new V(8000,0)});frame.Footings.Add(new Footing{A=new V(0,5000),B=new V(8000,5000)});frame.Footings.Add(new Footing{A=new V(0,0),B=new V(0,5000)});frame.Footings.Add(new Footing{A=new V(8000,0),B=new V(8000,5000)});frame.Normalize();var lengths=frame.Footings.Sum(x=>x.Length);
            var contours=Shapes.Union(frame.Footings,"base");Check(contours.Count==2&&contours.All(c=>c.Length==4),"joined ring base has two rectangles without end-cap notches");
            contours=Shapes.Union(frame.Footings,"lean");Check(contours.Count==2&&contours.All(c=>c.Length==4),"joined ring lean has no corner notches");
            Check(Shapes.SlopeNetwork(frame.Footings).Count==8,"ring has one slope joint per inner and outer corner");Near(frame.Footings.Sum(x=>x.Length),lengths,"drawing envelope join never changes schedule lengths");
            frame.Footings[0].Section.Side=1;frame.Footings[1].Section.Side=-1;frame.Footings[2].Section.Side=-1;frame.Footings[3].Section.Side=1;
            contours=Shapes.Union(frame.Footings,"lean");Check(contours.Count==2&&contours.All(c=>c.Length==4),"eccentric perimeter lean trims end tabs at flush exterior corners");
            var leanBounds=Shapes.Polygon(contours.OrderByDescending(c=>Shapes.Polygon(c).Bounds.Width).First()).Bounds;Near(leanBounds.Left,-150,"eccentric perimeter has no exterior lean overhang");
            var sources=new System.Collections.Generic.List<BackgroundLine>();foreach(double x in new[]{0.0,4000,8000})sources.Add(new BackgroundLine{A=new V(x,-1000),B=new V(x,6000)});foreach(double y in new[]{0.0,2500,5000})sources.Add(new BackgroundLine{A=new V(-1000,y),B=new V(9000,y)});
            var grid=AxisPlan.Recognize(sources);Check(grid.Axes.Count==6,"recognize 3 by 3 axes");var generated=grid.Generate(new Section{Name="Biên"},new Section{Name="Giữa"},110,110);Check(generated.Count==6,"auto layout one continuous footing per axis");Check(generated.Count(x=>x.Section.Side!=0)==4&&generated.Count(x=>x.Section.Side==0)==2,"four eccentric perimeter / two centred interior");
            var left=generated.Single(x=>x.Location=="Trục 1");Near(left.A.X,40,"edge beam follows column face 110 with beam width 300");Check(left.Section.Side==-1,"left edge opens inward");
            var rebuilt=new Project{Grid=grid};grid.Rebuild(rebuilt,new Section{Name="Biên"},new Section{Name="Giữa"},110,110,false);var savedCodes=rebuilt.Footings.Select(x=>x.Code).ToArray();grid.Rebuild(rebuilt,new Section{Name="Biên"},new Section{Name="Giữa"},110,110,false);Check(rebuilt.Footings.Count==6&&savedCodes.SequenceEqual(rebuilt.Footings.Select(x=>x.Code)),"repeated auto layout keeps codes and has no duplicates");
            rebuilt.Footings[0].Section.Width=1600;Check(grid.Rebuild(rebuilt,new Section{Name="Biên"},new Section{Name="Giữa"},110,110,false)==1&&rebuilt.Footings[0].Section.Width==1600,"auto layout preserves individually edited member");
            grid.Boundary=new System.Collections.Generic.List<V>{new V(0,0),new V(8000,0),new V(8000,2500),new V(4000,2500),new V(4000,5000),new V(0,5000)};
            var lshape=grid.Generate(new Section{Name="Biên"},new Section{Name="Giữa"},150,150);Check(lshape.Count>=6&&new Project{Footings=lshape}.Validate().Count==0,"L boundary splits interior/perimeter portions without axial overlap");
            var broken=sources.Select(x=>Codec.Clone(x)).ToList();broken[0].B=new V(0,1000);bool rejected=false;try{AxisPlan.Recognize(broken);}catch(ArgumentException){rejected=true;}Check(rejected,"axis recognition rejects gaps instead of extending them");
            var partial=new System.Collections.Generic.List<BackgroundLine>();foreach(double x in new[]{0.0,4500,9220,13990})partial.Add(new BackgroundLine{A=new V(x,-1000),B=new V(x,7280)});foreach(double y in new[]{0.0,6280})partial.Add(new BackgroundLine{A=new V(-1000,y),B=new V(14990,y)});partial.Add(new BackgroundLine{A=new V(8800,5680),B=new V(14500,5680)});
            var localGrid=AxisPlan.Recognize(partial);var localAxis=localGrid.Axes.Single(a=>!a.Vertical&&Math.Abs(a.A.Y-5680)<0.01);localAxis.Label="B′";Check(localGrid.Nodes(localAxis).Count==2,"local axis only has real intersections at 3 and 4");Check(localGrid.Nodes(localAxis).Min(v=>v.X)==9220,"no phantom intersection at axes 1 and 2");
            var localMembers=localGrid.Generate(new Section{Name="Biên"},new Section{Name="Giữa"},110,110);var localFooting=localMembers.Single(f=>f.Location=="Trục B′");Check(localFooting.Section.Side==0,"local interior axis defaults to centred footing");Check(localFooting.A.X>=9070&&localFooting.B.X<=14140&&localFooting.Length<5100,"local footing limited to axes 3-4 including beam joint allowance");Check(localMembers.Count==7,"partial grid produces one footing per continuous axis");
            var roundGrid=Codec.Clone(localGrid);Check(roundGrid.Nodes(roundGrid.Axes.Single(a=>a.Label=="B′")).Count==2,"local axis extents survive serialization");
            var gap=partial.Take(partial.Count-1).Select(Codec.Clone).ToList();gap.Add(new BackgroundLine{A=new V(8800,5680),B=new V(10000,5680)});gap.Add(new BackgroundLine{A=new V(11000,5680),B=new V(14500,5680)});rejected=false;try{AxisPlan.Recognize(gap);}catch(ArgumentException){rejected=true;}Check(rejected,"disconnected local axis rejected rather than bridging gap");
            double angle=0.17;var rotated=partial.Select(l=>new BackgroundLine{A=new V(l.A.X*Math.Cos(angle)-l.A.Y*Math.Sin(angle),l.A.X*Math.Sin(angle)+l.A.Y*Math.Cos(angle)),B=new V(l.B.X*Math.Cos(angle)-l.B.Y*Math.Sin(angle),l.B.X*Math.Sin(angle)+l.B.Y*Math.Cos(angle))}).ToList();var skewGrid=AxisPlan.Recognize(rotated);Check(skewGrid.Axes.Count==7&&skewGrid.Nodes(skewGrid.Axes.Single(a=>!a.Vertical&&skewGrid.Nodes(a).Count==2)).Count==2,"rotated local grid retains real extents");
            var file=args.Length>0?args[0]:Path.Combine(Path.GetTempPath(),"foundation-tests-"+Guid.NewGuid().ToString("N")+".xlsx");Schedule.Export(project,file);
            using(var zip=ZipFile.OpenRead(file)){Check(zip.Entries.Count==5,"xlsx contains package parts");using(var stream=zip.GetEntry("xl/worksheets/sheet1.xml").Open()){var xml=new XmlDocument();xml.Load(stream);Check(xml.InnerText.Contains("MB01")&&xml.InnerText.Contains("TỔNG"),"xlsx data roundtrip");}}
            if(args.Length==0)File.Delete(file);
            var combined=new Project();var host=F(0,5000);combined.Footings.Add(host);var beam=new Footing{A=new V(1000,-2000),B=new V(1000,0),BeamOnly=true,Section=new Section{Width=300,Beam=300,Sloped=false}};combined.Footings.Add(beam);combined.Normalize();Check(beam.Code=="DM01"&&host.Code=="MB01","beam and footing use separate numbering");Check(beam.HostFootingIds.Contains(host.Id),"separate beam links to intersected footing");Check(Shapes.Union(new[]{beam},"base").Count==0&&Shapes.Union(new[]{beam},"lean").Count==0,"separate beam never generates base or lean concrete");
            var workbook=args.Length>0?Path.Combine(Path.GetDirectoryName(args[0]),"beam-schedule.xlsx"):Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".xlsx");Schedule.Export(combined,workbook);using(var zip=ZipFile.OpenRead(workbook)){Check(zip.GetEntry("xl/worksheets/sheet2.xml")!=null,"beam schedule exported on separate worksheet");using(var reader=new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml").Open()))Check(!reader.ReadToEnd().Contains("DM01"),"beam excluded from foundation worksheet");}if(args.Length==0)File.Delete(workbook);
            Console.WriteLine("TOTAL "+count+" PASS");return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
