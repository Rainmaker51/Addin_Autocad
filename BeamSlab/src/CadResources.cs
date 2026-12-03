using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AICad.Contracts;
using Autodesk.AutoCAD.DatabaseServices;
using Newtonsoft.Json.Linq;
using Rainmaker.Library.Reader;

namespace BeamSlab
{
    internal sealed class AssetChoice
    {
        public string SourceId { get; set; }
        public string Kind { get; set; }
        public string Id { get; set; }
        public string Name { get; set; }
        public string Code { get; set; }
        public override string ToString() => Code + " · " + Name;
        internal ResourceKeyV1 Key => new ResourceKeyV1(SourceId, Kind, Id);
    }

    internal sealed class CadResources
    {
        internal static readonly (string Role, string Kind, string Label)[] Roles =
        {
            ("visible","layers","Layer nét thấy"), ("hidden","layers","Layer nét khuất"),
            ("step","layers","Layer ranh chênh cốt"), ("thickness","layers","Layer ranh chiều dày"),
            ("opening","layers","Layer biên ô chờ"), ("label","layers","Layer mã / cao độ"),
            ("centerline","layers","Layer tim dầm"),
            ("main-tag","layers","Layer block dầm chính"), ("secondary-tag","layers","Layer block dầm phụ"), ("slab-tag","layers","Layer ký hiệu sàn"),
            ("text","texts","Kiểu chữ"), ("lowered","hatches","Hatch sàn hạ cốt"),
            ("at-bottom","hatches","Hatch sàn đáy dầm"), ("opening-hatch","hatches","Hatch ô chờ")
        };

        internal readonly Dictionary<string, ObjectId> Symbols = new Dictionary<string, ObjectId>();
        internal readonly Dictionary<string, JObject> HatchParameters = new Dictionary<string, JObject>();
        internal LibrarySnapshotV1 Snapshot;

        static string Root()
        {
            string file = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(AICad.Bridge.Plugin).Assembly.Location), "..", "install.json"));
            var root = File.Exists(file) ? JObject.Parse(File.ReadAllText(file)).ToObject<InstallConfig>()?.ContentRoot : null;
            if (string.IsNullOrWhiteSpace(root)) throw new InvalidOperationException("Mở Dầm sàn qua Manager đã cấu hình kho.");
            return root;
        }

        static string SettingsPath()
        {
            var root = WarehousePaths.Resolve(Root());
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(root, "Tools", "catalog.json")));
            var matches = ((JArray)catalog["Items"]).OfType<JObject>().Where(x =>
                string.IsNullOrEmpty((string)x["DeletedUtc"]) &&
                string.Equals(Path.GetFileName(((string)x["RelativePath"] ?? "").Replace('/', Path.DirectorySeparatorChar)), "BeamSlab.dll",
                    StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count != 1) throw new InvalidOperationException("Cần đúng một mục Dầm sàn trong Manager để lưu tài nguyên.");
            var id = (string)matches[0]["Id"];
            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains(".."))
                throw new InvalidOperationException("Manager ID không hợp lệ.");
            return Path.Combine(root, "Catalog", "addin-settings", id + ".json");
        }

        static JObject Read(string path)
        {
            var result = File.Exists(path) ? JObject.Parse(File.ReadAllText(path)) :
                new JObject { ["SchemaVersion"] = 1, ["Revision"] = 0, ["Bindings"] = new JObject() };
            if ((int?)result["SchemaVersion"] != 1 || (int?)result["Revision"] == null || !(result["Bindings"] is JObject))
                throw new InvalidOperationException("Cấu hình tài nguyên không hợp lệ.");
            return result;
        }

        internal static (int Revision, Dictionary<string, AssetChoice> Bindings) Settings()
        {
            var result = Read(SettingsPath());
            return ((int)result["Revision"], ((JObject)result["Bindings"]).ToObject<Dictionary<string, AssetChoice>>());
        }

        internal static List<AssetChoice> Choices() => LibraryReader.Open(Root()).Read().ListResources()
            .Select(x => new AssetChoice { SourceId = x.Key.SourceId, Kind = x.Key.Kind, Id = x.Key.Id, Name = x.Name, Code = x.Code }).ToList();

        internal static void Save(Dictionary<string, AssetChoice> chosen, int revision)
        {
            var snapshot = LibraryReader.Open(Root()).Read();
            if (chosen.Count > 0) snapshot.ResolveResources(chosen.Values.Select(x => x.Key));
            var path = SettingsPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                var current = Read(path);
                if ((int)current["Revision"] != revision) throw new InvalidOperationException("Tài nguyên đã đổi, đọc lại trước khi lưu.");
                var bindings = (JObject)current["Bindings"];
                foreach (var role in Roles)
                {
                    if (chosen.TryGetValue(role.Role, out var entry)) bindings[role.Role] = JObject.FromObject(entry);
                    else bindings.Remove(role.Role);
                }
                if (chosen.Count > 0) current["SourceId"] = chosen.Values.First().SourceId;
                current["Revision"] = revision + 1;
                snapshot.VerifyUnchanged();
                AICad.Contracts.Json.Atomic(path, current);
            }
        }

        static string Signature(SymbolTableRecord record, Transaction tx)
        {
            if (record is LayerTableRecord layer)
            {
                var type = (LinetypeTableRecord)tx.GetObject(layer.LinetypeObjectId, OpenMode.ForRead);
                return string.Join("|", layer.Color, layer.LineWeight, layer.IsPlottable, layer.Transparency, type.Name, type.PatternLength,
                    string.Join(",", Enumerable.Range(0, type.NumDashes).Select(type.DashLengthAt)));
            }
            var text = (TextStyleTableRecord)record;
            return string.Join("|", text.FileName, text.BigFontFileName, text.TextSize, text.XScale, text.ObliquingAngle, text.IsVertical, text.Font);
        }

        internal static CadResources Import(Database target, Transaction tx, IEnumerable<string> required)
        {
            var settings = Settings();
            var keys = new Dictionary<string, AssetChoice>();
            foreach (var name in required.Distinct())
            {
                var spec = Roles.Single(r => r.Role == name);
                if (!settings.Bindings.TryGetValue(name, out var resource) || resource.Kind != spec.Kind)
                    throw new InvalidOperationException("Chọn " + spec.Label + " trong Tài nguyên CAD.");
                keys[name] = resource;
            }
            var snapshot = LibraryReader.Open(Root()).Read();
            var resolved = snapshot.ResolveResources(keys.Values.Select(x => x.Key));
            var result = new CadResources { Snapshot = snapshot };
            foreach (var kv in keys)
            {
                var choice = kv.Value;
                var asset = resolved.First(x => x.Key.SourceId == choice.SourceId && x.Key.Kind == choice.Kind && x.Key.Id == choice.Id);
                if (choice.Kind == "hatches")
                {
                    result.HatchParameters[kv.Key] = JObject.Parse(asset.ParametersJsonV1);
                    continue;
                }
                using (var source = new Database(false, true))
                {
                    source.ReadDwgFile(asset.SourceFile, FileOpenMode.OpenForReadAndAllShare, false, null);
                    using (var read = source.TransactionManager.StartOpenCloseTransaction())
                    {
                        var owner = choice.Kind == "layers" ? target.LayerTableId : target.TextStyleTableId;
                        var from = choice.Kind == "layers" ? source.LayerTableId : source.TextStyleTableId;
                        var src = (SymbolTable)read.GetObject(from, OpenMode.ForRead);
                        var dest = (SymbolTable)tx.GetObject(owner, OpenMode.ForRead);
                        if (!src.Has(asset.Name)) throw new InvalidOperationException("Thiếu tài nguyên nguồn " + asset.Name);
                        var signature = Signature((SymbolTableRecord)read.GetObject(src[asset.Name], OpenMode.ForRead), read);
                        if (!dest.Has(asset.Name))
                            using (var map = new IdMapping())
                                source.WblockCloneObjects(new ObjectIdCollection { src[asset.Name] }, owner, map, DuplicateRecordCloning.Ignore, false);
                        var id = dest[asset.Name];
                        if (Signature((SymbolTableRecord)tx.GetObject(id, OpenMode.ForRead), tx) != signature)
                            throw new InvalidOperationException("Tài nguyên trùng tên khác định nghĩa: " + asset.Name);
                        result.Symbols[kv.Key] = id;
                    }
                }
            }
            return result;
        }
    }
}
