using System;
using System.IO;
using System.Linq;
using StructuralDetails.Protocol;
class CatalogTool
{
    static int Main(string[] args){try{
        if(args.Length!=2)throw new InvalidOperationException("Usage: CatalogTool <validated seed warehouse> <new warehouse root>, or --verify <root>");
        if(args[0]=="--verify"){var check=new Store(args[1]);var catalog=check.Read();foreach(var entry in catalog.Items)check.Resolve(entry);Console.WriteLine("PASS verified "+catalog.Items.Count+" template assets/specs/previews; LibraryId="+catalog.LibraryId+"; catalog SHA256="+Store.HashFile(Path.Combine(check.Root,"catalog.json")));return 0;}
        var source=new Store(args[0]);string proof=Path.Combine(Path.GetDirectoryName(source.Root),"native-result.txt");if(!File.Exists(proof)||!File.ReadAllText(proof).Contains("PASS native library workflows")||File.ReadAllText(proof).Contains("FAIL"))throw new InvalidOperationException("Seed validation missing");
        var target=new Store(args[1]);target.Create();foreach(var t in source.Read().Items){var verified=source.Resolve(t);if(target.Read().Items.Any(x=>x.Id==t.Id))throw new InvalidOperationException("Seed already imported; do not create another revision implicitly.");target.Publish(verified,source.InRoot(t.Asset),target.Read().Revision,true);}
        Store.Configure(target.Root);Console.WriteLine("PASS imported and selected "+target.Read().Items.Count+" structural templates: "+target.Root);return 0;
    }catch(Exception e){Console.WriteLine(e);return 1;}}
}
