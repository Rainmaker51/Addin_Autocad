using System;
using System.IO;
using System.Linq;
using StructuralDetails.Protocol;
class CatalogTool
{
    static int Main(string[] args){try{
        if(args.Length==3&&args[0]=="--curate"){
            var store=new Store(args[2]);var plan=Json.Read<MaintenancePlan>(File.ReadAllText(args[1]));string curationProof=Path.Combine(Path.GetDirectoryName(args[1]),"maintenance-result.txt");
            if(!File.Exists(curationProof)||File.ReadAllText(curationProof).Contains("FAIL")||!File.ReadAllText(curationProof).Contains("PASS maintenance prepared")||plan.Updates.Count!=16||plan.RetireIds.Count!=76)throw new InvalidOperationException("Thiếu kiểm thử đủ 16 mẫu / danh sách 76 ID đã duyệt.");
            var catalog=store.Read();if(catalog.LibraryId!=plan.LibraryId||catalog.Revision!=plan.CatalogRevision)throw new InvalidOperationException("Kho đã thay đổi; kiểm tra lại.");foreach(var u in plan.Updates)if(Store.HashFile(u.Asset)!=u.AssetHash)throw new InvalidOperationException("DWG đã thay đổi sau kiểm thử.");
            string backup=Path.Combine(store.Root,"maintenance",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-r"+catalog.Revision);Directory.CreateDirectory(backup);File.Copy(Path.Combine(store.Root,"catalog.json"),Path.Combine(backup,"catalog-before.json"));File.Copy(args[1],Path.Combine(backup,"maintenance-plan.json"));File.Copy(curationProof,Path.Combine(backup,"validation.txt"));
            var result=store.PublishMaintenance(plan.Updates.Select(u=>Tuple.Create(u.Template,u.Asset)).ToList(),plan.RetireIds,plan.CatalogRevision,true);foreach(var t in result)store.Resolve(t);
            Console.WriteLine("PASS atomic maintenance: 16 active prototypes, 76 sized IDs retired; immutable DWGs/history retained; backup="+backup);return 0;
        }
        if(args.Length!=2)throw new InvalidOperationException("Usage: CatalogTool <validated seed warehouse> <new warehouse root>, or --verify <root>");
        if(args[0]=="--verify"){var check=new Store(args[1]);var catalog=check.Read();foreach(var entry in catalog.Items)check.Resolve(entry);Console.WriteLine("PASS verified "+catalog.Items.Count+" template assets/specs/previews; LibraryId="+catalog.LibraryId+"; catalog SHA256="+Store.HashFile(Path.Combine(check.Root,"catalog.json")));return 0;}
        var source=new Store(args[0]);string proof=Path.Combine(Path.GetDirectoryName(source.Root),"native-result.txt");if(!File.Exists(proof)||!File.ReadAllText(proof).Contains("PASS native library workflows")||File.ReadAllText(proof).Contains("FAIL"))throw new InvalidOperationException("Seed validation missing");
        var target=new Store(args[1]);target.Create();foreach(var t in source.Read().Items){var verified=source.Resolve(t);if(target.Read().Items.Any(x=>x.Id==t.Id))throw new InvalidOperationException("Seed already imported; do not create another revision implicitly.");target.Publish(verified,source.InRoot(t.Asset),target.Read().Revision,true);}
        Store.Configure(target.Root);Console.WriteLine("PASS imported and selected "+target.Read().Items.Count+" structural templates: "+target.Root);return 0;
    }catch(Exception e){Console.WriteLine(e);return 1;}}
}
