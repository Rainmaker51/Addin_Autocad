using System;
using System.Linq;
using FoundationStrip;
internal static class Release17Domain
{
    internal static void Run(Action<bool,string> check)
    {
        double? length=null;foreach(double shift in new[]{0.0,100000,320000,1000000}){
            var o=new V(shift+.123456,shift+.597246);var parts=new[]{new Footing{A=o,B=o+new V(6277.24,0),BeamOnly=true,Section=Project.NewBeamPreset("D")},new Footing{A=o+new V(3250.87,-3100.23),B=o+new V(3250.87,3200.75),BeamOnly=true,Section=Project.NewBeamPreset("D")}};
            foreach(string role in new[]{"beam","lean"}){var lines=Shapes.DrawingLines(parts,role,new DetailSettings());check(lines.Count==12,"large-coordinate "+role+" keeps all 12 boundary segments at "+shift);if(role=="beam"){double total=lines.Sum(l=>(l.Item2-l.Item1).Length);if(length.HasValue)check(Math.Abs(length.Value-total)<.001,"translation does not change rendered beam boundary length at "+shift);else length=total;}}
        }
        var p=new Project{SharedNaming=true};var brick=BrickProfile.Defaults()[0];var a=new Footing{A=new V(0,0),B=new V(3500,0),Brick=Codec.Clone(brick),KeepEndpoints=true};var b=new Footing{A=new V(3500,0),B=new V(3500,4500),Brick=Codec.Clone(brick),KeepEndpoints=true};p.Footings.AddRange(new[]{a,b});p.Normalize();p.MergeComponents(new[]{a.Id,b.Id});check(p.Validate().Count==0&&Project.LogicalMembers(p.Footings).Count==1,"masonry L group validates before unmerge");p.Unmerge(new[]{a.Id});p.Normalize();check(p.Validate().Count==0&&a.Code!=b.Code&&p.Footings.Count==2,"unmerge masonry assigns different MG codes for different L");
        p.MergeComponents(new[]{a.Id,b.Id});var previous=Codec.Write(p);bool rejected=false;try{p.SplitMember(a.Id,0);}catch(InvalidOperationException){rejected=true;}check(rejected&&previous==Codec.Write(p),"invalid cut leaves merged masonry unchanged");p.SplitMember(b.Id,1700);check(p.Validate().Count==0&&p.Footings.Count==3&&p.Footings.All(f=>f.MergeId==null)&&Math.Abs(p.Footings.Sum(f=>f.Length)-8000)<.01,"cut a masonry L branch unmerges and preserves all route lengths");
        var host=new Footing{A=new V(0,0),B=new V(8000,0)};var high=Codec.Clone(a);high.A=new V(4000,-2000);high.B=new V(4000,2000);high.Brick.Level=0;var drawing=new Project();drawing.Footings.AddRange(new[]{host,high});drawing.Normalize();foreach(string role in new[]{"beam","base","lean"}){double y=role=="beam"?150:role=="base"?600:700;var lines=Shapes.DrawingLines(drawing.Footings,role,drawing.DetailSettings);check(!lines.Any(l=>V.Distance(new V(4000,y),l.Item1,l.Item2)<.01),"higher masonry clips lower strip "+role+" only inside overlap");check(lines.Any(l=>V.Distance(new V(2000,y),l.Item1,l.Item2)<.01),"lower strip "+role+" remains outside masonry overlap");}
        var labelProject=new Project{SharedNaming=true};var member=new Footing{A=new V(0,0),B=new V(5000,0)};labelProject.Footings.Add(member);labelProject.Normalize();var before=Schedule.Rows(labelProject).Length;labelProject.AddRepeatLabel(new[]{member.Id},new V(2000,1200));check(Schedule.Rows(labelProject).Length==before&&Project.LogicalMembers(labelProject.Footings).Count==1&&labelProject.RepeatLabels.Count==1,"repeat label never increases member quantity or schedule length");check(Codec.Clone(labelProject).RepeatLabels.Single().FootingId==member.Id,"repeat label roundtrips with stable member ID");
    }
}
