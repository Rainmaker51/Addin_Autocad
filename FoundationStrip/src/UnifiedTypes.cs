using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace FoundationStrip
{
    public sealed class DesignType
    {
        public string Id {get;set;}=Guid.NewGuid().ToString("N");
        public string Name {get;set;}="Loại mới";
        public string Group {get;set;}="strip";
        public Section Section {get;set;}=new Section();
        public BrickProfile Brick {get;set;}
        public string Template {get;set;}="auto";
        public string SteelId {get;set;}="";
        public string TallSteelId {get;set;}="";
        public double? PadLength {get;set;}public PadColumn Pad {get;set;}
        public double? LeanStart {get;set;}public double? LeanEnd {get;set;}
        internal void ValidateExtras(){foreach(var n in new[]{LeanStart,LeanEnd,PadLength})if(n.HasValue&&(double.IsNaN(n.Value)||double.IsInfinity(n.Value)||n.Value<0))throw new InvalidOperationException("Nhô lót / kích thước loại phải hữu hạn và không âm.");if(Group=="pad"&&PadLength.HasValue&&PadLength.Value<1)throw new InvalidOperationException("Chiều dài móng đơn phải ≥ 1 mm.");}
        public void Validate(){ValidateExtras();if(string.IsNullOrWhiteSpace(Id)||string.IsNullOrWhiteSpace(Name)||!new[]{"strip","beam","pad","stair","brick"}.Contains(Group))throw new InvalidOperationException("Nhập tên và nhóm loại hợp lệ.");var error=Section?.Validate()??(Section==null?"Thiếu tiết diện.":null);if(error!=null)throw new InvalidOperationException(error);if(Group=="brick"){if(Brick==null)throw new InvalidOperationException("Loại móng gạch cần các bậc gạch.");Brick.Validate();}if(!AllowedTemplates(Group).Contains(Template))throw new InvalidOperationException("Mẫu chi tiết không phù hợp nhóm loại.");}
        public static string[] AllowedTemplates(string group)=>group=="strip"?new[]{"auto","center","edge"}:group=="beam"?new[]{"auto","beam22","beam30"}:group=="stair"?new[]{"auto","stair"}:group=="brick"?new[]{"auto","brick1","brick2","brick3"}:new[]{"auto"};
        public void Apply(Footing f){if(f.Group!=Group)throw new InvalidOperationException("Loại khác nhóm cấu kiện.");int side=f.Section.Side;double level=f.Section.Level;f.Section=Section.Copy();f.Section.Name=Name;f.Section.Side=side;f.Section.Level=level;if(f.PadOnly&&Pad!=null)f.Pad=Codec.Clone(Pad);f.Brick=Brick==null?null:Codec.Clone(Brick);if(f.Brick!=null)f.Brick.Level=level;Attach(f);}
        public void Attach(Footing f){f.DesignTypeId=Id;f.TypeTemplate=Template;f.TypeSteelId=SteelId;f.TypeTallSteelId=TallSteelId;f.TypeSectionSignature=Signature(Section);f.TypeBrickSignature=BrickSignature(Brick);f.TypePadLength=PadLength;}
        internal static string BrickSignature(BrickProfile brick){if(brick==null)return null;var copy=Codec.Clone(brick);copy.Level=0;return Codec.Write(copy);}
        internal static string Signature(Section s){var copy=s.Copy();copy.Side=0;copy.Level=0;return copy.Signature();}
        public static DesignType From(Footing f)=>new DesignType{Name=f.Section.Name,Group=f.Group,Section=f.Section.Copy(),Brick=f.Brick==null?null:Codec.Clone(f.Brick),Template=f.TypeTemplate??"auto",SteelId=f.TypeSteelId??"",TallSteelId=f.TypeTallSteelId??"",Pad=f.PadOnly?Codec.Clone(f.Pad):null,PadLength=f.PadOnly?(double?)f.Length:null,LeanStart=f.LeanStart,LeanEnd=f.LeanEnd};
    }
    // One portable file contains definitions, referenced steel and one deduplicated template asset.
    public sealed class TypeLibrary
    {
        public int Version {get;set;}=1;
        public List<DesignType> Types {get;set;}=new List<DesignType>();
        public List<SteelProfile> Steel {get;set;}=new List<SteelProfile>();
        public string TemplateHash {get;set;}
        public string TemplateData {get;set;}
        public static TypeLibrary Export(Project p,IEnumerable<string> ids){var selected=new HashSet<string>(ids);var library=new TypeLibrary{Types=Codec.Clone(p.DesignTypes.Where(t=>selected.Contains(t.Id)).ToList()),Steel=Codec.Clone(p.DetailSettings.SteelProfiles)};if(library.Types.Count==0)throw new InvalidOperationException("Chọn loại để xuất.");if(File.Exists(p.DetailSettings.TemplateFile)){byte[] bytes;using(var file=new FileStream(p.DetailSettings.TemplateFile,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){using(var memory=new MemoryStream()){file.CopyTo(memory);bytes=memory.ToArray();}}if(bytes.Length>20*1024*1024)throw new InvalidOperationException("Mẫu DWG vượt 20 MB.");library.TemplateData=Convert.ToBase64String(bytes);library.TemplateHash=Hash(bytes);}return library;}
        public void Import(Project p,string conflict,string assetDirectory){if(Version!=1||Types==null||Steel==null||Types.Count>1000)throw new InvalidOperationException("File loại không đúng phiên bản hoặc quá lớn.");if(!new[]{"keep","replace","copy"}.Contains(conflict))throw new InvalidOperationException("Chọn cách xử lý trùng loại.");foreach(var t in Types)t.Validate();foreach(var s in Steel)s.Validate();if(Types.Select(t=>t.Id).Distinct().Count()!=Types.Count||Steel.Select(s=>s.Id).Distinct().Count()!=Steel.Count)throw new InvalidOperationException("File có mã loại/bộ thép trùng.");byte[] asset=null;if(!string.IsNullOrEmpty(TemplateData)){if(TemplateData.Length>28000000)throw new InvalidOperationException("Mẫu vượt giới hạn.");asset=Convert.FromBase64String(TemplateData);if(Hash(asset)!=TemplateHash)throw new InvalidOperationException("Mẫu DWG sai mã kiểm tra.");}
            var steelMap=new Dictionary<string,string>();foreach(var incoming in Steel){var s=Codec.Clone(incoming);var old=p.DetailSettings.SteelProfiles.FirstOrDefault(x=>x.Id==s.Id);if(old!=null&&Codec.Write(old)!=Codec.Write(s)){s.Id=Guid.NewGuid().ToString("N");}steelMap[incoming.Id]=s.Id;if(!p.DetailSettings.SteelProfiles.Any(x=>x.Id==s.Id))p.DetailSettings.SteelProfiles.Add(s);}
            foreach(var incoming in Types){var t=Codec.Clone(incoming);if(steelMap.ContainsKey(t.SteelId??""))t.SteelId=steelMap[t.SteelId];if(steelMap.ContainsKey(t.TallSteelId??""))t.TallSteelId=steelMap[t.TallSteelId];var old=p.DesignTypes.FirstOrDefault(x=>x.Id==t.Id||x.Group==t.Group&&x.Name==t.Name);if(old!=null){if(conflict=="keep")continue;if(conflict=="replace"){t.Id=old.Id;p.DesignTypes.Remove(old);}else{t.Id=Guid.NewGuid().ToString("N");string name=t.Name;int n=2;while(p.DesignTypes.Any(x=>x.Group==t.Group&&x.Name==t.Name))t.Name=name+" ("+(n++)+")";}}p.DesignTypes.Add(t);}
            if(asset!=null){var directory=Path.Combine(assetDirectory,TemplateHash);Directory.CreateDirectory(directory);var path=Path.Combine(directory,"template.dwg");if(File.Exists(path)&&Hash(File.ReadAllBytes(path))!=TemplateHash)throw new InvalidOperationException("Mẫu đã lưu bị thay đổi.");if(!File.Exists(path))File.WriteAllBytes(path,asset);p.DetailSettings.TemplateFile=path;}
        }
        static string Hash(byte[] data){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();}
        static string LegacyId(string group,string name)=>"legacy-"+Hash(System.Text.Encoding.UTF8.GetBytes(group+"\n"+name)).Substring(0,24);
        public static void Migrate(Project p){if(p.DesignTypes==null)p.DesignTypes=new List<DesignType>();if(p.DesignTypes.Count==0)foreach(var section in p.Types)if(!p.DesignTypes.Any(t=>t.Group=="strip"&&t.Name==section.Name))p.DesignTypes.Add(new DesignType{Id=LegacyId("strip",section.Name),Name=section.Name,Section=section.Copy()});foreach(var f in p.Footings.Where(f=>string.IsNullOrEmpty(f.DesignTypeId))){var type=p.DesignTypes.FirstOrDefault(t=>t.Group==f.Group&&t.Name==f.Section.Name);if(type==null){type=DesignType.From(f);type.Id=LegacyId(f.Group,f.Section.Name);string name=type.Name;int n=2;while(p.DesignTypes.Any(t=>t.Group==type.Group&&t.Name==type.Name))type.Name=name+" ("+(n++)+")";p.DesignTypes.Add(type);}type.Attach(f);}}
    }
}
