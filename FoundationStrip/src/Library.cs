using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using AICad.Contracts;
using Autodesk.AutoCAD.DatabaseServices;
using Newtonsoft.Json.Linq;
using Rainmaker.Library.Reader;

namespace FoundationStrip
{
    internal sealed class RoleSpec {internal string Role,Kind,Label;internal RoleSpec(string role,string kind,string label){Role=role;Kind=kind;Label=label;}}
    internal static class Library
    {
        internal static readonly RoleSpec[] AnnotationSpecs={new RoleSpec("note-block","layers","Layer xuất block ATT"),new RoleSpec("note-leader","layers","Layer nét chỉ Polyline (rộng 30 mm)")};
        internal static IEnumerable<RoleSpec> AllSpecs=>Specs.Concat(AnnotationSpecs);
        internal static readonly RoleSpec[] Specs={new RoleSpec("centerline","layers","Layer tim dầm"),new RoleSpec("beam","layers","Layer dầm móng"),new RoleSpec("base","layers","Layer đế móng"),new RoleSpec("lean","layers","Layer bê tông lót"),new RoleSpec("slope","layers","Layer đường vát"),new RoleSpec("annotation","layers","Layer mã / bảng"),new RoleSpec("dimension","layers","Layer dim"),new RoleSpec("text","texts","Text style"),new RoleSpec("dimstyle","dims","Dim style")};
        internal static string AppRoot()
        {
            var path=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(AICad.Bridge.Plugin).Assembly.Location),"..","install.json"));
            if(!File.Exists(path))throw new InvalidOperationException("Mở Móng băng qua Manager đã cấu hình kho.");
            var root=JObject.Parse(File.ReadAllText(path)).ToObject<InstallConfig>().ContentRoot;
            if(string.IsNullOrWhiteSpace(root))throw new InvalidOperationException("Manager chưa cấu hình kho.");return root;
        }
        internal static List<Binding> Options()=>LibraryReader.Open(AppRoot()).Read().ListResources().Select(r=>new Binding{SourceId=r.Key.SourceId,Kind=r.Key.Kind,Id=r.Key.Id,Name=r.Name,Code=r.Code,Details=r.Key.SourceId+" · "+r.Version+"\n"+r.SourceFile+"\nSHA-256: "+r.SourceHash}).ToList();
        static string SettingsPath()
        {
            var root=WarehousePaths.Resolve(AppRoot());var catalog=JObject.Parse(File.ReadAllText(Path.Combine(root,"Tools","catalog.json")));
            var matches=((JArray)catalog["Items"]).OfType<JObject>().Where(i=>i["DeletedUtc"]?.Type!=JTokenType.Date&&!string.IsNullOrEmpty((string)i["RelativePath"])&&string.Equals(Path.GetFileName(((string)i["RelativePath"]).Replace('/',Path.DirectorySeparatorChar)),"FoundationStrip.dll",StringComparison.OrdinalIgnoreCase)&&string.IsNullOrEmpty((string)i["DeletedUtc"])).ToList();
            if(matches.Count!=1)throw new InvalidOperationException("Cần đúng một mục FoundationStrip trong Manager trước khi lưu cấu hình kho.");
            var id=(string)matches[0]["Id"];if(string.IsNullOrWhiteSpace(id)||id.IndexOfAny(Path.GetInvalidFileNameChars())>=0||id.Contains(".."))throw new InvalidOperationException("Manager ID không hợp lệ.");
            return Path.Combine(root,"Catalog","addin-settings",id+".json");
        }
        internal static JObject ReadSettings()
        {
            var file=SettingsPath();var p=File.Exists(file)?JObject.Parse(File.ReadAllText(file)):new JObject{["SchemaVersion"]=1,["Revision"]=0,["SourceId"]="ISO_QUANGANH",["Bindings"]=new JObject()};
            if((int?)p["SchemaVersion"]!=1||(int?)p["Revision"]==null||(int)p["Revision"]<0||!(p["Bindings"] is JObject))throw new InvalidOperationException("Schema cấu hình kho không được hỗ trợ.");return p;
        }
        internal static Dictionary<string,Binding> Current(JObject settings)=>((JObject)settings["Bindings"]).Properties().Where(p=>AllSpecs.Any(s=>s.Role==p.Name)).ToDictionary(p=>p.Name,p=>p.Value.ToObject<Binding>());
        internal static void SaveSettings(Dictionary<string,Binding> bindings,int revision)
        {
            ValidateBindings(bindings);var snapshot=LibraryReader.Open(AppRoot()).Read();snapshot.ResolveResources(bindings.Values.Select(Key));var file=SettingsPath();Directory.CreateDirectory(Path.GetDirectoryName(file));
            using(var lease=new FileStream(file+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
                var current=ReadSettings();if((int)current["Revision"]!=revision)throw new InvalidOperationException("Lựa chọn kho đã đổi; đọc lại thư viện rồi lưu.");
                var b=(JObject)current["Bindings"];foreach(var item in bindings)b[item.Key]=new JObject{["SourceId"]=item.Value.SourceId,["Kind"]=item.Value.Kind,["Id"]=item.Value.Id,["Name"]=item.Value.Name,["Code"]=item.Value.Code};current["Revision"]=revision+1;snapshot.VerifyUnchanged();AICad.Contracts.Json.Atomic(file,current);
            }
        }
        static ResourceKeyV1 Key(Binding b)=>new ResourceKeyV1(b.SourceId,b.Kind,b.Id);
        static void ValidateBindings(Dictionary<string,Binding> bindings){foreach(var s in Specs){Binding b;if(!bindings.TryGetValue(s.Role,out b)||b==null||b.Kind!=s.Kind||string.IsNullOrWhiteSpace(b.Id))throw new InvalidOperationException("Chưa chọn / sai loại: "+s.Label);}}
        internal sealed class Resolved : IDisposable
        {
            internal readonly Dictionary<string,ObjectId> Ids=new Dictionary<string,ObjectId>();internal LibrarySnapshotV1 Snapshot;
            public void Dispose(){}
            internal void Verify()=>Snapshot.VerifyUnchanged();
        }
        internal static Resolved Import(Database db,Transaction tx,Dictionary<string,Binding> bindings,string applicationRoot=null)=>ImportRoles(db,tx,bindings,Specs,applicationRoot);
        internal static Resolved ImportAnnotations(Database db,Transaction tx,Dictionary<string,Binding> bindings,string applicationRoot=null)=>ImportRoles(db,tx,bindings,AnnotationSpecs,applicationRoot);
        static Resolved ImportRoles(Database db,Transaction tx,Dictionary<string,Binding> bindings,RoleSpec[] roles,string applicationRoot)
        {
            foreach(var role in roles)if(!bindings.TryGetValue(role.Role,out var chosen)||chosen==null||chosen.Kind!=role.Kind)throw new InvalidOperationException("Chọn "+role.Label+" trong Tài nguyên CAD.");var snapshot=LibraryReader.Open(applicationRoot??AppRoot()).Read();var resolved=snapshot.ResolveResources(roles.Select(s=>Key(bindings[s.Role])));var result=new Resolved{Snapshot=snapshot};
            foreach(var spec in roles){var binding=bindings[spec.Role];var asset=resolved.First(r=>r.Key.SourceId==binding.SourceId&&r.Key.Kind==binding.Kind&&r.Key.Id==binding.Id);
                using(var source=new Database(false,true)){
                    source.ReadDwgFile(asset.SourceFile,FileOpenMode.OpenForReadAndAllShare,false,null);
                    using(var read=source.TransactionManager.StartOpenCloseTransaction()){
                        var owner=Owner(source,binding.Kind);var target=Owner(db,binding.Kind);var src=(SymbolTable)read.GetObject(owner,OpenMode.ForRead);var dest=(SymbolTable)tx.GetObject(target,OpenMode.ForRead);
                        if(!src.Has(asset.Name))throw new InvalidOperationException("Thiếu định nghĩa nguồn "+asset.Code);
                        var sourceId=src[asset.Name];string expected=SymbolSignature(read,(SymbolTableRecord)read.GetObject(sourceId,OpenMode.ForRead));
                        if(dest.Has(asset.Name)&&SymbolSignature(tx,(SymbolTableRecord)tx.GetObject(dest[asset.Name],OpenMode.ForRead))!=expected)throw new InvalidOperationException("Định nghĩa trùng tên khác nội dung: "+asset.Name+". Đổi tên định nghĩa hiện có hoặc chọn tài nguyên khác; addin không ghi đè.");
                        if(!dest.Has(asset.Name))using(var map=new IdMapping())source.WblockCloneObjects(new ObjectIdCollection{sourceId},target,map,DuplicateRecordCloning.Ignore,false);
                        var id=dest[asset.Name];var record=(SymbolTableRecord)tx.GetObject(id,OpenMode.ForRead);
                        if(SymbolSignature(tx,record)!=expected)throw new InvalidOperationException("Dependency trùng tên làm khác tài nguyên: "+asset.Name);
                        if(record is LayerTableRecord l&&(l.IsLocked||l.IsFrozen||l.IsOff))throw new InvalidOperationException("Layer bị khóa/ẩn: "+asset.Name);
                        result.Ids[spec.Role]=id;
                    }
                }
            }
            result.Verify();return result;
        }
        static ObjectId Owner(Database db,string kind)=>kind=="layers"?db.LayerTableId:kind=="texts"?db.TextStyleTableId:db.DimStyleTableId;
        internal static string SymbolSignature(Transaction tx,SymbolTableRecord r)
        {
            if(r is LayerTableRecord l){var lt=(LinetypeTableRecord)tx.GetObject(l.LinetypeObjectId,OpenMode.ForRead);return string.Join("|",l.Color.ColorMethod,l.Color.ColorIndex,l.Color.Red,l.Color.Green,l.Color.Blue,l.LineWeight,l.IsPlottable,l.Transparency.IsByAlpha?l.Transparency.Alpha.ToString():l.Transparency.ToString(),lt.Name,lt.PatternLength,string.Join(",",Enumerable.Range(0,lt.NumDashes).Select(lt.DashLengthAt)));}
            var props=r.GetType().GetProperties(BindingFlags.Instance|BindingFlags.Public).Where(p=>p.CanRead&&p.GetIndexParameters().Length==0&&(r is DimStyleTableRecord?p.Name.StartsWith("Dim",StringComparison.Ordinal):new[]{"FileName","BigFontFileName","TextSize","XScale","ObliquingAngle","IsVertical","IsShapeFile","FlagBits","Font","Annotative"}.Contains(p.Name))).OrderBy(p=>p.Name);
            var values=new List<string>();foreach(var p in props){var value=p.GetValue(r,null);if(value is ObjectId id){if(id.IsNull)values.Add(p.Name+"=null");else{var linked=tx.GetObject(id,OpenMode.ForRead) as SymbolTableRecord;values.Add(p.Name+"="+(linked is TextStyleTableRecord?SymbolSignature(tx,linked):linked?.Name));}}else values.Add(p.Name+"="+Convert.ToString(value,CultureInfo.InvariantCulture));}return string.Join("|",values);
        }
    }
}
