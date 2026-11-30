using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FoundationStrip
{
    public sealed class DetailOverride
    {
        public double? YardToZero {get;set;}
        public double? YardToBeam {get;set;}
        public double? Spacing {get;set;}
        public double? TopLevel {get;set;}
    }
    public sealed class DetailSettings
    {
        public string TemplateFile {get;set;}="";
        public int Columns {get;set;}=3;
        public double Gap {get;set;}=1000;
        public double YardToZero {get;set;}=450;
        public double YardToBeam {get;set;}=450;
        public double Spacing {get;set;}=150;
        public Dictionary<string,DetailOverride> Overrides {get;set;}=new Dictionary<string,DetailOverride>();
    }
    public sealed class DetailJob
    {
        public string FootingId {get;set;}
        public string Name {get;set;}
        public string Code {get;set;}
        public string Template {get;set;}
        public double Width {get;set;} public double Height {get;set;}
        public double Edge {get;set;} public double Root {get;set;} public double Length {get;set;}
        public double YardToZero {get;set;} public double YardToBeam {get;set;} public double Spacing {get;set;}
        public double TopLevel {get;set;} public double Lean {get;set;} public double Overhang {get;set;} public int Side {get;set;}
        public int Quantity {get;set;}=1;
    }
    public static class DetailData
    {
        public static string Unsupported(Footing f)
        {
            if(f.Group=="pad")return "Chưa có mẫu chi tiết móng đơn.";
            var s=f.Section;
            if(s==null)return "Thiếu tiết diện.";
            var error=s.Validate();if(error!=null)return error;
            if(f.BeamOnly){
                if((f.Stair&&Math.Abs(s.Beam-220)>.001)||(!f.Stair&&Math.Abs(s.Beam-300)>.001&&Math.Abs(s.Beam-220)>.001))return f.Stair?"Mẫu dầm chân thang rộng 220 mm.":"Mẫu dầm móng B30/B22 rộng 300/220 mm.";
                if(s.Height<150)return "Mẫu dầm cần H ≥ 150 mm để giữ vùng bảo vệ và móc đai.";
                if(!f.Stair&&s.Lean<=0)return "Mẫu dầm có lớp lót, cần dày lót > 0.";
                return string.IsNullOrWhiteSpace(f.Code)||!Finite(f.Length)||f.Length<=0?"Thiếu mã hoặc chiều dài không hợp lệ.":null;
            }
            if(!s.Sloped)return "Hai mẫu hiện tại dùng đế vát.";
            if(Math.Abs(s.Beam-300)>.001||Math.Abs(s.Lean-100)>.001||Math.Abs(s.Overhang-100)>.001)
                return "Mẫu hiện tại: dầm 300, lót 100, nhô lót 100 mm.";
            if(s.Width<300||s.Height<=s.Root||s.Root<=s.Edge)return "Cần B ≥ 300 và H > dày chân > dày mép > 0.";
            if(string.IsNullOrWhiteSpace(f.Code)||!Finite(f.Length)||f.Length<=0)return "Thiếu mã hoặc chiều dài không hợp lệ.";
            return null;
        }
        static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
        public static List<DetailJob> Create(Project source,DetailSettings settings,IEnumerable<string> selectedIds)
        {
            if(settings==null)throw new InvalidOperationException("Thiếu cấu hình chi tiết.");
            var ids=new HashSet<string>(selectedIds);var rows=source.Footings.Where(f=>ids.Contains(f.Id)).ToList();
            if(rows.Count==0||rows.Count!=ids.Count)throw new InvalidOperationException("Chọn ít nhất một móng còn tồn tại trong bảng.");
            var jobs=new List<DetailJob>();
            foreach(var f in rows){
                var error=Unsupported(f);if(error!=null)throw new InvalidOperationException(f.Code+": "+error);
                DetailOverride o=null;settings.Overrides?.TryGetValue(f.Id,out o);
                var zero=o?.YardToZero??settings.YardToZero;var beam=o?.YardToBeam??settings.YardToBeam;var spacing=o?.Spacing??(f.Stair?200:settings.Spacing);
                var level=o?.TopLevel??(f.Stair?0:-(zero+beam));
                if(!f.BeamOnly&&o?.TopLevel!=null)beam=-zero-level;
                if(!Finite(zero)||!Finite(beam)||!Finite(spacing)||!Finite(level)||(!f.BeamOnly&&(zero<=100||beam<=0||f.Width/spacing>2000))||spacing<=0||f.Length/spacing>200000)
                    throw new InvalidOperationException(f.Code+": cần sân → ±0.00 > 100 mm, sân → mặt dầm > 0 và bước thép > 0 (tối đa 2000 chấm). Điều kiện chiều cao dành cho mẫu giằng 100 mm hiện tại.");
                var name=string.Concat(f.Code.Select(c=>System.IO.Path.GetInvalidFileNameChars().Contains(c)?'_':c)).Trim().TrimEnd('.');
                if(string.IsNullOrWhiteSpace(name)||name==".")name="Mong";
                // Prefix prevents Windows reserved names; ordinal keeps duplicate codes distinct.
                name="CT-"+(jobs.Count+1).ToString("000",CultureInfo.InvariantCulture)+"-"+name;
                jobs.Add(new DetailJob{FootingId=f.Id,Name=name,Code=f.Code,Template=f.Stair?"stair":f.BeamOnly?(Math.Abs(f.Section.Beam-300)<.001?"beam30":"beam22"):(f.Section.Side==0?"center":"edge"),Width=f.BeamOnly?f.Section.Beam:f.Width,Height=f.Section.Height,Edge=f.Section.Edge,Root=f.Section.Root,Length=f.Length,YardToZero=zero,YardToBeam=beam,Spacing=spacing,TopLevel=level,Lean=f.Stair?100:f.Section.Lean,Overhang=f.Stair?100:f.Section.Overhang,Side=f.Section.Side});
            }
            return jobs;
        }
    }
}
