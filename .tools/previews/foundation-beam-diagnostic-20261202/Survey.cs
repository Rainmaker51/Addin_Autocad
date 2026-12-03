using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using FoundationStrip;
class Survey
{
    [STAThread] static void Main()
    {
        var draw=typeof(Project).Assembly.GetType("FoundationStrip.Shapes").GetMethod("DrawingLines",BindingFlags.Static|BindingFlags.NonPublic);
        foreach(double shift in new[]{0.0,10000,100000,222000,320000,1000000}){
            var o=new V(shift+.123456,shift+.597246);
            var members=new[]{new Footing{A=o,B=o+new V(6277.24,0),BeamOnly=true,Section=Project.NewBeamPreset("D")},new Footing{A=o+new V(3250.87,-3100.23),B=o+new V(3250.87,3200.75),BeamOnly=true,Section=Project.NewBeamPreset("D")}};
            foreach(string role in new[]{"beam","lean"}){
                var lines=(List<Tuple<V,V>>)draw.Invoke(null,new object[]{members,role,new DetailSettings()});
                Console.WriteLine("shift="+shift+" role="+role+" lines="+lines.Count+" length="+lines.Sum(l=>(l.Item2-l.Item1).Length).ToString("0.######"));
            }
            foreach(var f in members){f.A-=o;f.B-=o;}
            var local=(List<Tuple<V,V>>)draw.Invoke(null,new object[]{members,"beam",new DetailSettings()});
            Console.WriteLine("shift="+shift+" trial-local-origin beam-lines="+local.Count+" length="+local.Sum(l=>(l.Item2-l.Item1).Length).ToString("0.######"));
        }
    }
}
