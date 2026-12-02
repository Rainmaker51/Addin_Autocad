using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
namespace FoundationStrip
{
    public static class ComponentNaming
    {
        public static double Diameter(Project p,Footing f)
        {
            DetailOverride row=null;p.DetailSettings.Overrides?.TryGetValue(f.Id,out row);
            var value=row?.MainDiameter??(f.PadOnly?18:f.Brick!=null?12:DetailData.SelectSteel(p.DetailSettings,f,row).MainDiameter);
            if(double.IsNaN(value)||double.IsInfinity(value)||value<=0)throw new InvalidOperationException("Đường kính thép chủ / DK phải > 0.");return value;
        }
        public static string Key(Project p,Footing f)=>f.MergeId==null?RawKey(p,f,false):ConstructionKey(p,f)+"|merged="+f.MergeId;
        public static string ConstructionKey(Project p,Footing f)
        {
            DetailOverride row=null;p.DetailSettings.Overrides?.TryGetValue(f.Id,out row);
            return RawKey(p,f,true)+"|type="+f.Type+"|template="+f.TypeTemplate+"|pin="+row?.LibraryTemplateId+"/"+row?.LibraryRevision;
        }
        static string RawKey(Project p,Footing f,bool ignoreRoute)
        {
            if(ignoreRoute){f=Codec.Clone(f);f.A=new V();f.B=new V(1000,0);f.MergeId=null;f.MergedLength=null;f.StartExtra=f.EndExtra=f.LeanStart=f.LeanEnd=0;}
            DetailOverride row=null;p.DetailSettings.Overrides?.TryGetValue(f.Id,out row);var s=f.Section;
            var steel=f.Brick==null&&!f.PadOnly?DetailData.SelectSteel(p.DetailSettings,f,row):null;
            var spacing=row?.Spacing??(steel!=null?steel.Spacing:f.Stair?200:150);
            var values=new[]{s.Width,s.Beam,s.Height,s.Edge,s.Root,s.Lean,s.Overhang,Math.Abs(s.Side),s.Sloped?1:0,DetailData.PlanTop(p.DetailSettings,f),DetailData.RoundedLength(f.Length),Diameter(p,f),steel?.TopCount??0,steel?.BottomCount??0,steel?.StirrupDiameter??0,steel?.BaseDiameter??0,spacing,Math.Min(f.StartExtra,f.EndExtra),Math.Max(f.StartExtra,f.EndExtra),Math.Min(f.LeanStart,f.LeanEnd),Math.Max(f.LeanStart,f.LeanEnd),row?.YardToZero??p.DetailSettings.YardToZero};
            var ends=new[]{new[]{f.StartExtra,f.LeanStart},new[]{f.EndExtra,f.LeanEnd}}.OrderBy(v=>v[0]).ThenBy(v=>v[1]).Select(v=>string.Join(",",v.Select(n=>n.ToString("0.######",CultureInfo.InvariantCulture))));
            return f.Group+"|"+string.Join("|",values.Select(v=>v.ToString("0.######",CultureInfo.InvariantCulture)))+(f.PadOnly?"|pad="+f.Pad.Position+"/"+f.Pad.X+"/"+f.Pad.Y:"")+"|ends="+string.Join(";",ends)+"|"+f.Note+"|"+(f.Brick==null?"":DesignType.BrickSignature(f.Brick));
        }
        public static List<Footing> Ordered(Project p)
        {
            var axis=p.Grid?.Axes.FirstOrDefault(a=>!a.Vertical);var x=axis==null?new V(1,0):(axis.B-axis.A).Unit();if(x.X<0)x=x*-1;var y=x.Normal();
            Func<Footing,V> mid=f=>(f.A+f.B)*.5;
            Func<Footing,bool> horizontal=f=>{var a=p.Grid?.Axes.FirstOrDefault(v=>f.AxisKey!=null&&f.AxisKey.StartsWith(v.Key+":",StringComparison.Ordinal));return a!=null?!a.Vertical:Math.Abs(f.Direction.Dot(x))>=Math.Abs(f.Direction.Dot(y));};
            return p.Footings.OrderBy(f=>horizontal(f)?0:1).ThenBy(f=>horizontal(f)?-mid(f).Dot(y):mid(f).Dot(x)).ThenBy(f=>horizontal(f)?mid(f).Dot(x):-mid(f).Dot(y)).ThenBy(f=>f.Id,StringComparer.Ordinal).ToList();
        }
        public static void Assign(Project p)
        {
            var next=new Dictionary<string,int>();var codes=new Dictionary<string,string>();p.Footings=Ordered(p);
            foreach(var f in p.Footings){
                var key=Key(p,f);string code;if(!codes.TryGetValue(key,out code)){string prefix=f.Brick!=null?"MG":f.Stair?"DM-CT":f.BeamOnly?"DM":f.PadOnly?"MC":"MB";int n;next.TryGetValue(prefix,out n);next[prefix]=++n;code=prefix=="DM-CT"&&n==1?prefix:prefix+"-"+n.ToString("00");codes.Add(key,code);}f.Code=code;
            }
            p.NextNumber=(next.ContainsKey("MB")?next["MB"]:0)+1;p.NextBeamNumber=(next.ContainsKey("DM")?next["DM"]:0)+1;p.NextStairNumber=(next.ContainsKey("DM-CT")?next["DM-CT"]:0)+1;
            p.NextBrickNumber=(next.ContainsKey("MG")?next["MG"]:0)+1;p.NextPadNumber=(next.ContainsKey("MC")?next["MC"]:0)+1;
        }
    }
}
