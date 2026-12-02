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
        public string SteelProfileId {get;set;}
        public double? MainDiameter {get;set;}
        public string LibraryTemplateId {get;set;} public int? LibraryRevision {get;set;}
    }
    public sealed class DetailSettings
    {
        public string TemplateFile {get;set;}="";
        public bool UseDetailLibrary {get;set;}=true; public string DetailLibraryRoot {get;set;}=""; public string DetailLibraryId {get;set;}
        public bool AllowDwgFallback {get;set;}
        public int Columns {get;set;}=3;
        public double Gap {get;set;}=1000;
        public double YardToZero {get;set;}=450;
        public double YardToBeam {get;set;}=450;
        public double Spacing {get;set;}=150;
        public Dictionary<string,DetailOverride> Overrides {get;set;}=new Dictionary<string,DetailOverride>();
        public List<SteelProfile> SteelProfiles {get;set;}=SteelProfile.Defaults();
        public bool ShowPileNote {get;set;}=true;
        public string PileNote {get;set;}="Đóng cọc tre D60–D80, chiều dài 2 m\nMật độ 25 cọc/m²\nPhủ cát đầu cọc tre dày 100 mm";
    }
    public sealed class DetailJob
    {
        public string FootingId {get;set;}
        public List<string> FootingIds {get;set;}=new List<string>();
        public string Name {get;set;}
        public string Code {get;set;}
        public string Template {get;set;}
        public string Group {get;set;}
        public string LibraryJobJson {get;set;}
        public double Width {get;set;} public double Height {get;set;}
        public double Edge {get;set;} public double Root {get;set;} public double Length {get;set;}
        public double YardToZero {get;set;} public double YardToBeam {get;set;} public double Spacing {get;set;}
        public double TopLevel {get;set;} public double Lean {get;set;} public double Overhang {get;set;} public int Side {get;set;}
        public int Quantity {get;set;}=1;
        public PadColumn Pad {get;set;}public bool Sloped {get;set;}=true;
        public SteelProfile Steel {get;set;}public double MainDiameter {get;set;}
        public BrickProfile Brick {get;set;}public bool ShowPileNote {get;set;}public string PileNote {get;set;}
    }
    public static class DetailData
    {
        public static double PlanTop(DetailSettings settings,Footing f){DetailOverride row=null;settings.Overrides?.TryGetValue(f.Id,out row);return row?.TopLevel??(f.Brick!=null?f.Brick.Level:f.Stair||Math.Abs(f.Section.Level)>.001?f.Section.Level:-((row?.YardToZero??settings.YardToZero)+(row?.YardToBeam??settings.YardToBeam)));}
        public static double RoundedLength(double length)=>Math.Max(10,Math.Round(length/10,MidpointRounding.AwayFromZero)*10);
        public static SteelProfile SelectSteel(DetailSettings settings,Footing f,DetailOverride row)
        {
            string group=f.Stair?"stair":f.BeamOnly?(Math.Abs(f.Section.Beam-300)<.001?"beam30":"beam22"):"strip";var profiles=settings.SteelProfiles??SteelProfile.Defaults();
            string assigned=row?.SteelProfileId; if(string.IsNullOrEmpty(assigned))assigned=f.Section.Height>=700&&!string.IsNullOrEmpty(f.TypeTallSteelId)?f.TypeTallSteelId:f.TypeSteelId;
            var match=string.IsNullOrEmpty(assigned)?profiles.Where(p=>p.Group==group&&f.Section.Height>=p.MinHeight&&f.Section.Height<p.MaxHeight).OrderByDescending(p=>p.MinHeight).FirstOrDefault():profiles.FirstOrDefault(p=>p.Id==assigned&&p.Group==group&&f.Section.Height>=p.MinHeight&&f.Section.Height<p.MaxHeight);
            if(match==null)throw new InvalidOperationException(f.Code+": chưa có bộ thép phù hợp H="+f.Section.Height+"; lưu/chọn lại bộ thép.");match.Validate();return Codec.Clone(match);
        }
        public static string Unsupported(Footing f)
        {
            if(f.Group=="pad")return "Chi tiết MC dùng kho mẫu đã hiệu chuẩn; không dùng DWG dự phòng của móng băng.";
            var s=f.Section;
            if(s==null)return "Thiếu tiết diện.";
            var error=s.Validate();if(error!=null)return error;
            if(f.Brick!=null){try{f.Brick.Validate();return null;}catch(Exception ex){return ex.Message;}}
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
            var ids=source.ExpandComponents(selectedIds);var rows=source.Footings.Where(f=>ids.Contains(f.Id)).ToList();
            if(rows.Count==0||rows.Count!=ids.Count)throw new InvalidOperationException("Chọn ít nhất một móng còn tồn tại trong bảng.");
            var jobs=new List<DetailJob>();
            foreach(var f in rows){
                var error=settings.UseDetailLibrary?f.Section.Validate():Unsupported(f);if(error!=null)throw new InvalidOperationException(f.Code+": "+error);
                DetailOverride o=null;settings.Overrides?.TryGetValue(f.Id,out o);
                var zero=o?.YardToZero??settings.YardToZero;var beam=o?.YardToBeam??settings.YardToBeam;var spacing=o?.Spacing??(f.Stair?200:150);
                var level=PlanTop(settings,f);
                if(!f.BeamOnly&&f.Brick==null&&(o?.TopLevel!=null||Math.Abs(f.Section.Level)>.001))beam=-zero-level;
                if(!Finite(zero)||!Finite(beam)||!Finite(spacing)||!Finite(level)||(!f.BeamOnly&&f.Brick==null&&(zero<=100||beam<=0||f.Width/spacing>2000))||spacing<=0||f.Length/spacing>200000)
                    throw new InvalidOperationException(f.Code+": cần sân → ±0.00 > 100 mm, sân → mặt dầm > 0 và bước thép > 0 (tối đa 2000 chấm). Điều kiện chiều cao dành cho mẫu giằng 100 mm hiện tại.");
                var name=string.Concat(f.Code.Select(c=>System.IO.Path.GetInvalidFileNameChars().Contains(c)?'_':c)).Trim().TrimEnd('.');
                if(string.IsNullOrWhiteSpace(name)||name==".")name="Mong";
                // Prefix prevents Windows reserved names; ordinal keeps duplicate codes distinct.
                name="CT-"+(jobs.Count+1).ToString("000",CultureInfo.InvariantCulture)+"-"+name;
                var steel=f.Brick==null&&!f.PadOnly?SelectSteel(settings,f,o):null;var diameter=o?.MainDiameter??steel?.MainDiameter??12;if(diameter<=0||!Finite(diameter))throw new InvalidOperationException("Đường kính thép chủ phải > 0.");
                if(o?.Spacing==null&&steel!=null)spacing=steel.Spacing;
                var template=f.PadOnly?"pad-"+f.Pad.Position:f.Brick!=null?"brick"+f.Brick.Template:f.Stair?"stair":f.BeamOnly?(Math.Abs(f.Section.Beam-300)<.001?"beam30":"beam22"):(f.Section.Side==0?"center":"edge");
                if(!settings.UseDetailLibrary&&!string.IsNullOrEmpty(f.TypeTemplate)&&f.TypeTemplate!="auto"&&f.TypeTemplate!=template)throw new InvalidOperationException(f.Code+": mẫu của loại không khớp tiết diện / phía lệch; chọn mẫu tự động hoặc đổi loại.");
                jobs.Add(new DetailJob{Group=f.Group,FootingId=f.Id,Name=name,Code=f.Code,Pad=f.PadOnly?Codec.Clone(f.Pad):null,Sloped=f.Section.Sloped,Template=f.PadOnly?"pad-"+f.Pad.Position:f.Brick!=null?"brick"+f.Brick.Template:f.Stair?"stair":f.BeamOnly?(Math.Abs(f.Section.Beam-300)<.001?"beam30":"beam22"):(f.Section.Side==0?"center":"edge"),Width=f.BeamOnly?f.Section.Beam:f.Width,Height=f.Section.Height,Edge=f.Section.Edge,Root=f.Section.Root,Length=RoundedLength(f.ReportedLength),YardToZero=zero,YardToBeam=beam,Spacing=spacing,TopLevel=level,Lean=f.Stair?100:f.Section.Lean,Overhang=f.Stair?100:f.Section.Overhang,Side=f.Section.Side,Steel=steel,MainDiameter=diameter,Brick=f.Brick==null?null:Codec.Clone(f.Brick),ShowPileNote=settings.ShowPileNote,PileNote=settings.PileNote});
            }
            var result=new List<DetailJob>();var evaluation=new Project{Footings=source.Footings,DetailSettings=settings};
            foreach(var group in jobs.GroupBy(j=>j.Code)){
                var members=group.ToList();if(members.Count>1&&members.Select(j=>ComponentNaming.Key(evaluation,source.Footings.Single(f=>f.Id==j.FootingId))).Distinct().Count()!=1)throw new InvalidOperationException(group.Key+": các tuyến chung mã có thông số xuất khác nhau. Cập nhật DK/bộ thép và Đánh số lại trên mặt bằng trước.");
                var job=members[0];job.Quantity=members.Select(j=>Project.ComponentId(source.Footings.Single(f=>f.Id==j.FootingId))).Distinct().Count();job.FootingIds=members.Select(j=>j.FootingId).ToList();result.Add(job);
            }
            return result;
        }
    }
}
