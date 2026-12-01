using System;
using System.Collections.Generic;
using System.Linq;
namespace FoundationStrip
{
    public sealed class SteelProfile
    {
        public string Id {get;set;}=Guid.NewGuid().ToString("N");public string Name {get;set;}="Bộ thép mới";public string Group {get;set;}="strip";public double MinHeight {get;set;}public double MaxHeight {get;set;}=700;
        public int TopCount {get;set;}=3;public int BottomCount {get;set;}=3;public double MainDiameter {get;set;}=20;public double StirrupDiameter {get;set;}=8;public double BaseDiameter {get;set;}=12;public double Spacing {get;set;}=150;
        public override string ToString()=>Name;
        public void Validate(){if(string.IsNullOrWhiteSpace(Name)||MinHeight<0||MaxHeight<MinHeight||MainDiameter<=0||StirrupDiameter<=0||BaseDiameter<=0||Spacing<=0||TopCount<2||TopCount>20||BottomCount<2||BottomCount>20||new[]{MinHeight,MainDiameter,StirrupDiameter,BaseDiameter,Spacing,MaxHeight}.Any(n=>double.IsNaN(n)||double.IsInfinity(n)||n<0))throw new InvalidOperationException("Bộ thép: nhập tên, khoảng H hợp lệ, 2–20 thanh/lớp và đường kính/bước > 0.");}
        public static List<SteelProfile> Defaults()=>new List<SteelProfile>{new SteelProfile{Id="strip-600",Name="MB H<700 · mẫu 600"},new SteelProfile{Id="strip-700",Name="MB H≥700 · mẫu 700",MinHeight=700,MaxHeight=3000},new SteelProfile{Id="beam-300",Name="DM B30 · mẫu",Group="beam30",MaxHeight=3000},new SteelProfile{Id="beam-220",Name="DM B22 · mẫu",Group="beam22",StirrupDiameter=6,MainDiameter=18,TopCount=2,BottomCount=2,MaxHeight=3000},new SteelProfile{Id="stair-220",Name="Chân thang · mẫu",Group="stair",StirrupDiameter=6,MainDiameter=18,TopCount=2,BottomCount=2,MaxHeight=3000,Spacing=200}};
    }
    public sealed class BrickCourse {public double Width {get;set;}public double Height {get;set;}}
    public sealed class BrickProfile
    {
        public string Id {get;set;}=Guid.NewGuid().ToString("N");public string Name {get;set;}="Móng gạch mới";public int Template {get;set;}=1;public double Beam {get;set;}=220;public double BeamHeight {get;set;}=200;public double Lean {get;set;}=100;public double Overhang {get;set;}=100;public double Level {get;set;}
        public List<BrickCourse> Courses {get;set;}=new List<BrickCourse>(); // top -> bottom, beam excluded
        public double Width=>Courses.Count==0?Beam:Courses.Max(c=>c.Width);public double Height=>BeamHeight+Courses.Sum(c=>c.Height);
        public void Validate(){if(string.IsNullOrWhiteSpace(Name)||Template<1||Template>3||Beam<100||BeamHeight<100||Lean<=0||Overhang<0||Courses.Count<1||Courses.Count>12||Courses.Any(c=>c.Width<Beam||c.Height<=0)||new[]{Beam,BeamHeight,Lean,Overhang,Level}.Concat(Courses.SelectMany(c=>new[]{c.Width,c.Height})).Any(n=>double.IsNaN(n)||double.IsInfinity(n)))throw new InvalidOperationException("Móng gạch: kiểm tra tên, mẫu 1–3, kích thước và 1–12 bậc.");for(int i=1;i<Courses.Count;i++)if(Courses[i].Width<Courses[i-1].Width)throw new InvalidOperationException("Bậc dưới không được hẹp hơn bậc trên.");}
        public static List<BrickProfile> Defaults()=>new List<BrickProfile>{Make(1,"MG1 · lệch 450",220,200,new[]{220.0,330,450},new[]{140.0,70,140}),Make(2,"MG2 · cân 330",220,100,new[]{220.0,330},new[]{140.0,140}),Make(3,"MG3 · lệch 800",330,250,new[]{330.0,450,565,680,800},new[]{250.0,140,210,210,210})};
        static BrickProfile Make(int t,string name,double beam,double h,double[] widths,double[] heights)=>new BrickProfile{Id="brick-"+t,Name=name,Template=t,Beam=beam,BeamHeight=h,Overhang=t==1?0:t==3?50:100,Courses=widths.Select((w,i)=>new BrickCourse{Width=w,Height=heights[i]}).ToList()};
    }
}
