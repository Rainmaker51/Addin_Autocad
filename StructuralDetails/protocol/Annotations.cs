using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace StructuralDetails.Protocol
{
    internal sealed class AnnotationTemplate
    {
        public AnnotationTemplate(){}
        public string Id {get;set;}=Guid.NewGuid().ToString("N");public string Code {get;set;}public int Revision {get;set;}
        public string Name {get;set;}public string Group {get;set;}public bool Retired {get;set;}
        public string BlockName {get;set;}public string BlockHandle {get;set;}public string DisplayTag {get;set;}="TRINHBAY";
        public double[] LeaderA {get;set;}=new[]{-500.0,0};public double[] LeaderB {get;set;}=new[]{0.0,0};
        public string Asset {get;set;}public string AssetHash {get;set;}public string SpecHash {get;set;}
        public override string ToString()=>Code+" · "+Name+" · r"+Revision+(Retired?" · Ngừng dùng":"");
        internal void Validate(){if(!Guid.TryParseExact(Id,"N",out var id)||string.IsNullOrWhiteSpace(Name)||!new[]{"strip","beam","slab","stair","brick","pad"}.Contains(Group)||string.IsNullOrWhiteSpace(BlockName)||string.IsNullOrWhiteSpace(BlockHandle)||LeaderA==null||LeaderB==null||LeaderA.Length!=2||LeaderB.Length!=2||LeaderA.Concat(LeaderB).Any(v=>double.IsNaN(v)||double.IsInfinity(v)))throw new InvalidOperationException("Mẫu nhãn: kiểm tra tên, nhóm, block ATT và nét chỉ.");}
    }
    internal sealed class AnnotationCatalog
    {
        public AnnotationCatalog(){}
        public int Schema {get;set;}=1;public string LibraryId {get;set;}public int Revision {get;set;}public int NextCode {get;set;}=1;
        public List<AnnotationTemplate> Items {get;set;}=new List<AnnotationTemplate>();
    }
    internal sealed class AnnotationStore
    {
        readonly Store warehouse;internal string Root=>warehouse.Root;string DirectoryPath=>Path.Combine(Root,"annotations");string CatalogFile=>Path.Combine(DirectoryPath,"catalog.json");
        internal AnnotationStore(string root){warehouse=new Store(root);warehouse.Read();}
        internal AnnotationCatalog Read(){var id=warehouse.Read().LibraryId;var c=File.Exists(CatalogFile)?Json.Read<AnnotationCatalog>(File.ReadAllText(CatalogFile)):new AnnotationCatalog{LibraryId=id};if(c.Schema!=1||c.LibraryId!=id||c.Items==null)throw new InvalidOperationException("Danh mục nhãn không thuộc kho kết cấu đang chọn.");return c;}
        internal List<AnnotationTemplate> Latest()=>Read().Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).ToList();
        internal string InRoot(string relative){var path=Path.GetFullPath(Path.Combine(Root,relative??""));if(!path.StartsWith(Path.GetFullPath(DirectoryPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Đường dẫn mẫu nhãn ngoài kho.");return path;}
        internal AnnotationTemplate Resolve(string id,int? revision=null)
        {
            var c=Read();var current=c.Items.Where(t=>t.Id==id).OrderByDescending(t=>t.Revision).FirstOrDefault();if(current==null||current.Retired)throw new InvalidOperationException("Mẫu nhãn đã ngừng dùng hoặc không còn trong kho.");
            var t=revision.HasValue?c.Items.SingleOrDefault(v=>v.Id==id&&v.Revision==revision.Value):current;if(t==null)throw new InvalidOperationException("Phiên bản mẫu nhãn không tồn tại.");
            var asset=InRoot(t.Asset);if(Store.HashFile(asset)!=t.AssetHash||Store.HashFile(Path.Combine(Path.GetDirectoryName(asset),"template.json"))!=t.SpecHash)throw new InvalidOperationException("Mẫu nhãn đã thay đổi ngoài quản lý.");
            var spec=Json.Read<AnnotationTemplate>(File.ReadAllText(Path.Combine(Path.GetDirectoryName(asset),"template.json")));spec.Validate();if(spec.Id!=t.Id||spec.Revision!=t.Revision||spec.AssetHash!=t.AssetHash)throw new InvalidOperationException("Gói nhãn không khớp danh mục.");return Json.Copy(t);
        }
        internal List<AnnotationTemplate> Publish(IEnumerable<Tuple<AnnotationTemplate,string>> input,int expected)
        {
            var entries=input.ToList();if(entries.Count==0)throw new InvalidOperationException("Chưa có mẫu nhãn.");if(entries.Select(p=>p.Item1.Id).Distinct().Count()!=entries.Count)throw new InvalidOperationException("Trùng ID trong đợt xuất nhãn.");
            Directory.CreateDirectory(DirectoryPath);using(var lease=new FileStream(Path.Combine(DirectoryPath,".write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                var c=Read();if(c.Revision!=expected)throw new InvalidOperationException("Kho nhãn vừa đổi. Đọc lại danh sách.");var created=new List<string>();var result=new List<AnnotationTemplate>();
                try{foreach(var pair in entries){var t=Json.Copy(pair.Item1);t.Validate();var old=c.Items.Where(v=>v.Id==t.Id).OrderByDescending(v=>v.Revision).FirstOrDefault();t.Code=old?.Code??"NHAN-"+(c.NextCode++).ToString("0000");t.Revision=(old?.Revision??0)+1;t.Retired=false;
                    var folder=Path.Combine(DirectoryPath,"templates",t.Id,"r"+t.Revision.ToString("000000"));if(Directory.Exists(folder))throw new InvalidOperationException("Phiên bản nhãn đã tồn tại.");Directory.CreateDirectory(folder);created.Add(folder);
                    var file=Path.Combine(folder,"template.dwg");File.Copy(pair.Item2,file);t.Asset="annotations/templates/"+t.Id+"/r"+t.Revision.ToString("000000")+"/template.dwg";t.AssetHash=Store.HashFile(file);t.SpecHash=null;
                    var spec=Path.Combine(folder,"template.json");File.WriteAllText(spec,Json.Write(t),new System.Text.UTF8Encoding(false));t.SpecHash=Store.HashFile(spec);c.Items.Add(t);result.Add(t);
                }c.Revision++;Store.Atomic(CatalogFile,Json.Write(c));return result;}
                catch{foreach(var folder in created)if(Path.GetFullPath(folder).StartsWith(Path.GetFullPath(DirectoryPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))Directory.Delete(folder,true);throw;}
            }
        }
        internal void Retire(string id,bool retired,int expected)
        {
            Directory.CreateDirectory(DirectoryPath);using(var lease=new FileStream(Path.Combine(DirectoryPath,".write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){var c=Read();if(c.Revision!=expected)throw new InvalidOperationException("Kho nhãn vừa đổi. Đọc lại.");var t=c.Items.Where(v=>v.Id==id).OrderByDescending(v=>v.Revision).FirstOrDefault()??throw new InvalidOperationException("Không tìm thấy mẫu nhãn.");t.Retired=retired;c.Revision++;Store.Atomic(CatalogFile,Json.Write(c));}
        }
    }
}
