using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using System.ComponentModel;
namespace StructuralDetails.Protocol
{
    internal sealed class Store
    {
        public string Root {get;private set;}
        public Store(string root){if(string.IsNullOrWhiteSpace(root)||!Path.IsPathRooted(root))throw new InvalidOperationException("Chọn thư mục kho chi tiết kết cấu riêng.");Root=Path.GetFullPath(root);}
        public static string SettingsFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StructuralDetails","settings.json");
        public static string ConfiguredRoot(){if(!File.Exists(SettingsFile))throw new InvalidOperationException("Chưa chọn kho chi tiết kết cấu. Chọn thư mục kho riêng trong addin.");return Json.Read<Dictionary<string,string>>(File.ReadAllText(SettingsFile))["Root"];}
        public static void Configure(string root){new Store(root).Read();Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));Atomic(SettingsFile,Json.Write(new Dictionary<string,string>{{"Root",Path.GetFullPath(root)}}));}
        string CatalogFile=>Path.Combine(Root,"catalog.json");
        public Catalog Create(){Directory.CreateDirectory(Root);using(var lease=Lease()){if(File.Exists(CatalogFile))return Read();if(Directory.EnumerateFileSystemEntries(Root).Any(f=>Path.GetFileName(f)!=".write.lock"))throw new InvalidOperationException("Thư mục đã có dữ liệu khác; chọn thư mục kho riêng trống.");var c=new Catalog();Atomic(CatalogFile,Json.Write(c));return c;}}
        public Catalog Read(){if(!File.Exists(CatalogFile))throw new InvalidOperationException("Thư mục chưa phải kho chi tiết kết cấu. Tạo kho hoặc chọn lại.");var c=Json.Read<Catalog>(File.ReadAllText(CatalogFile));if(c.Schema!=1||!Guid.TryParseExact(c.LibraryId,"N",out var id)||c.Items==null||c.Items.Count>50000)throw new InvalidOperationException("Kho chi tiết không đúng giao thức V1.");return c;}
        FileStream Lease()=>new FileStream(Path.Combine(Root,".write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        public string InRoot(string relative){if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative))throw new InvalidOperationException("Đường dẫn mẫu không hợp lệ.");string p=Path.GetFullPath(Path.Combine(Root,relative.Replace('/',Path.DirectorySeparatorChar)));if(!p.StartsWith(Root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Đường dẫn mẫu vượt kho.");var dir=new DirectoryInfo(Path.GetDirectoryName(p));while(dir!=null&&dir.FullName.Length>=Root.Length){if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Kho không nhận liên kết thư mục ra ngoài.");dir=dir.Parent;}return p;}
        public Template Publish(Template draft,string asset,int expectedRevision,bool tested)
        {
            if(!tested)throw new InvalidOperationException("Xuất thử đạt trước khi xuất mẫu vào kho.");draft.Validate();if(!File.Exists(asset))throw new InvalidOperationException("Thiếu bản chụp DWG của mẫu.");
            using(var lease=Lease()){
                var c=Read();if(c.Revision!=expectedRevision)throw new InvalidOperationException("Kho vừa thay đổi. Đọc lại trước khi xuất.");var t=Json.Copy(draft);var old=c.Items.Where(x=>x.Id==t.Id).OrderByDescending(x=>x.Revision).FirstOrDefault();t.Code=old?.Code??"CTKC-"+(c.NextCode++).ToString("0000");t.Revision=(old?.Revision??0)+1;t.Retired=false;
                string relative="templates/"+t.Id+"/r"+t.Revision.ToString("000000");string dir=InRoot(relative+"/template.dwg");dir=Path.GetDirectoryName(dir);if(Directory.Exists(dir))throw new InvalidOperationException("Phiên bản mẫu đã tồn tại; đọc lại kho, không ghi đè.");Directory.CreateDirectory(dir);
                try{t.Asset=relative+"/template.dwg";File.Copy(asset,InRoot(t.Asset));t.AssetHash=HashFile(InRoot(t.Asset));var preview=Json.Write(t.Preview);File.WriteAllText(Path.Combine(dir,"preview.json"),preview,new UTF8Encoding(false));t.PreviewHash=HashFile(Path.Combine(dir,"preview.json"));t.SpecHash=null;File.WriteAllText(Path.Combine(dir,"template.json"),Json.Write(t),new UTF8Encoding(false));t.SpecHash=HashFile(Path.Combine(dir,"template.json"));
                var entry=Json.Copy(t);entry.Preview.Clear();c.Items.Add(entry);c.Revision++;Atomic(CatalogFile,Json.Write(c));return t;}catch{if(Directory.Exists(dir))Directory.Delete(dir,true);throw;}
            }
        }
        public void Retire(string id,bool retired,int expected){using(var lease=Lease()){var c=Read();if(c.Revision!=expected)throw new InvalidOperationException("Kho vừa đổi; đọc lại.");var t=c.Items.Where(x=>x.Id==id).OrderByDescending(x=>x.Revision).FirstOrDefault()??throw new InvalidOperationException("Mẫu không tồn tại.");t.Retired=retired;c.Revision++;Atomic(CatalogFile,Json.Write(c));}}
        public List<Template> PublishMaintenance(List<Tuple<Template,string>> updates,List<string> retireIds,int expected,bool tested)
        {
            if(!tested)throw new InvalidOperationException("Kiểm thử toàn bộ mẫu gốc trước khi cập nhật kho.");
            if(updates.Select(x=>x.Item1.Id).Distinct().Count()!=updates.Count||updates.Any(x=>retireIds.Contains(x.Item1.Id)))throw new InvalidOperationException("Trùng ID cập nhật/xóa mẫu.");
            foreach(var u in updates){u.Item1.Validate();if(!File.Exists(u.Item2))throw new InvalidOperationException("Thiếu DWG đã kiểm thử.");}
            using(var lease=Lease()){
                var c=Read();if(c.Revision!=expected)throw new InvalidOperationException("Kho vừa đổi. Chạy lại kiểm tra trước khi bảo trì.");
                var created=new List<string>();var published=new List<Template>();
                try{
                    foreach(var u in updates){var t=Json.Copy(u.Item1);var old=c.Items.Where(x=>x.Id==t.Id).OrderByDescending(x=>x.Revision).FirstOrDefault();t.Code=old?.Code??"CTKC-"+(c.NextCode++).ToString("0000");t.Revision=(old?.Revision??0)+1;t.Retired=false;
                        var relative="templates/"+t.Id+"/r"+t.Revision.ToString("000000");var directory=Path.GetDirectoryName(InRoot(relative+"/template.dwg"));if(Directory.Exists(directory))throw new InvalidOperationException("Revision đã tồn tại.");Directory.CreateDirectory(directory);created.Add(directory);
                        t.Asset=relative+"/template.dwg";File.Copy(u.Item2,InRoot(t.Asset));t.AssetHash=HashFile(InRoot(t.Asset));File.WriteAllText(Path.Combine(directory,"preview.json"),Json.Write(t.Preview),new UTF8Encoding(false));t.PreviewHash=HashFile(Path.Combine(directory,"preview.json"));t.SpecHash=null;File.WriteAllText(Path.Combine(directory,"template.json"),Json.Write(t),new UTF8Encoding(false));t.SpecHash=HashFile(Path.Combine(directory,"template.json"));var entry=Json.Copy(t);entry.Preview.Clear();c.Items.Add(entry);published.Add(t);
                    }
                    foreach(var id in retireIds){var t=c.Items.Where(x=>x.Id==id).OrderByDescending(x=>x.Revision).FirstOrDefault()??throw new InvalidOperationException("Mẫu cần bỏ không tồn tại.");t.Retired=true;}
                    c.Revision++;Atomic(CatalogFile,Json.Write(c));return published;
                }catch{foreach(var directory in created)if(Directory.Exists(directory)&&Path.GetFullPath(directory).StartsWith(Root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))Directory.Delete(directory,true);throw;}
            }
        }
        public Template Resolve(Template entry){var c=Read();var current=c.Items.Where(t=>t.Id==entry.Id).OrderByDescending(t=>t.Revision).FirstOrDefault();if(current==null||current.Retired)throw new InvalidOperationException("Mẫu đã ngừng dùng hoặc không còn trong kho.");var actual=c.Items.SingleOrDefault(t=>t.Id==entry.Id&&t.Revision==entry.Revision)??throw new InvalidOperationException("Không tìm thấy phiên bản mẫu.");var path=InRoot(actual.Asset);var directory=Path.GetDirectoryName(path);if(HashFile(path)!=actual.AssetHash||HashFile(Path.Combine(directory,"template.json"))!=actual.SpecHash||HashFile(Path.Combine(directory,"preview.json"))!=actual.PreviewHash)throw new InvalidOperationException("Mẫu đã bị sửa ngoài quản lý. Xuất lại thành phiên bản mới.");var spec=Json.Read<Template>(File.ReadAllText(Path.Combine(directory,"template.json")));if(spec.Id!=actual.Id||spec.Revision!=actual.Revision||spec.AssetHash!=actual.AssetHash)throw new InvalidOperationException("Danh mục và gói mẫu không khớp.");spec.Validate();spec.SpecHash=actual.SpecHash;return spec;}
        public Match Select(Catalog snapshot,Query q)
        {
            var latest=Read();if(latest.LibraryId!=snapshot.LibraryId||latest.Revision!=snapshot.Revision)throw new InvalidOperationException("Kho vừa thay đổi; đọc lại mẫu.");var active=snapshot.Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).Where(t=>!t.Retired);
            if(!string.IsNullOrEmpty(q.TemplateId)){var current=active.SingleOrDefault(t=>t.Id==q.TemplateId)??throw new InvalidOperationException("Mẫu được chọn đã ngừng dùng / không có.");active=q.Revision.HasValue?snapshot.Items.Where(t=>t.Id==current.Id&&t.Revision==q.Revision.Value):new[]{current};}
            var matches=active.Where(t=>t.Category==q.Category&&(string.IsNullOrEmpty(q.Family)||t.Family==q.Family)&&(t.Form=="any"||t.Form==q.Form)&&Math.Abs(t.BeamWidth-q.BD)<.001&&q.H>=t.MinH&&q.H<t.MaxH&&q.B>=t.MinB&&q.B<=t.MaxB).Select(t=>new{t,exact=(t.Category!="pad"||q.L<=0||Math.Abs(q.L-t.Source["L"])<.001&&Math.Abs(q.CX-t.Source["CX"])<.001&&Math.Abs(q.CY-t.Source["CY"])<.001&&(t.Recipe.Kind!="fixed"||q.Parameters==null||q.Parameters.All(p=>t.Source.ContainsKey(p.Key)&&Math.Abs(t.Source[p.Key]-p.Value)<.001)))&&Math.Abs(q.B-t.Source["B"])<.001&&(t.Category=="strip"&&!t.ExactH||Math.Abs(q.H-t.Source["H"])<.001)}).Where(v=>(!v.t.ExactB||Math.Abs(q.B-v.t.Source["B"])<.001)&&(!v.t.ExactH||Math.Abs(q.H-v.t.Source["H"])<.001)&&(v.exact||v.t.Fallback)).OrderByDescending(v=>v.exact).ThenBy(v=>v.t.EffectiveRole=="sized"?0:1).ThenBy(v=>Math.Abs(v.t.Source["B"]-q.B)+Math.Abs(v.t.Source["H"]-q.H)).ThenBy(v=>v.t.Code,StringComparer.Ordinal).ToList();
            if(matches.Count==0)throw new NoCompatibleTemplateException();var hit=matches[0];return new Match{Template=Resolve(hit.t),Exact=hit.exact,Status=hit.exact?"Có mẫu sẵn":"Chưa có mẫu sẵn — tự điều chỉnh"};
        }
        internal static string HashFile(string path){using(var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool MoveFileEx(string existing,string destination,int flags);
        internal static void Atomic(string path,string value){var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,value,new UTF8Encoding(false));if(!MoveFileEx(temp,path,9))throw new Win32Exception(Marshal.GetLastWin32Error(),"Không thể thay danh mục nguyên tử; kho giữ bản hiện tại.");}finally{if(File.Exists(temp))File.Delete(temp);}}
    }
}
