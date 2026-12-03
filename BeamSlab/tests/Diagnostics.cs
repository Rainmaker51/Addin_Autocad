using System;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Newtonsoft.Json;
[assembly:CommandClass(typeof(BeamSlab.Diagnostics))]
namespace BeamSlab
{
 public sealed class Diagnostics
 {
  [CommandMethod("BSDIAGREAD")]
  public void Read()
  {
   var root=Environment.GetEnvironmentVariable("BEAMSLAB_DIAG_ROOT");
   var source=Environment.GetEnvironmentVariable("BEAMSLAB_DIAG_SOURCE");
   if(string.IsNullOrEmpty(root)||!File.Exists(Path.Combine(root,"diagnostic-run.json")))return;
   try
   {
    using(var db=new Database(false,true))
    {
     db.ReadDwgFile(source,FileOpenMode.OpenForReadAndAllShare,true,null);
     using(var tx=db.TransactionManager.StartOpenCloseTransaction())
     {
      if(Environment.GetEnvironmentVariable("BEAMSLAB_DIAG_MODE")=="beam-assembly")
      {
       var model=StructuralDetails.Native.CadEngine.RegisterBeamAssembly(source,Path.Combine(root,"registered"));
       File.WriteAllText(Path.Combine(root,"registered.json"),StructuralDetails.Protocol.Json.Write(new[]{new StructuralDetails.Protocol.MaintenanceUpdate{Template=model.Item1,Asset=model.Item2,AssetHash=StructuralDetails.Protocol.Store.HashFile(model.Item2)}}));
      }
      if(Environment.GetEnvironmentVariable("BEAMSLAB_DIAG_MODE")=="beam-register")
      {
       var models=StructuralDetails.Native.CadEngine.RegisterBeamModels(source,Path.Combine(root,"registered"));
       File.WriteAllText(Path.Combine(root,"registered.json"),StructuralDetails.Protocol.Json.Write(models.Select(m=>new StructuralDetails.Protocol.MaintenanceUpdate{Template=m.Item1,Asset=m.Item2,AssetHash=StructuralDetails.Protocol.Store.HashFile(m.Item2)}).ToList()));
      }
      if(Environment.GetEnvironmentVariable("BEAMSLAB_DIAG_MODE")=="detail")DetailScan.Read(db,tx,root);
      var plans=Drawing.Load(db,tx);
      File.WriteAllText(Path.Combine(root,"plans.json"),JsonConvert.SerializeObject(plans,Formatting.Indented));
      File.WriteAllText(Path.Combine(root,"result.txt"),"READ ONLY: "+plans.Count+" plans");
     }
    }
   }catch(System.Exception e){File.WriteAllText(Path.Combine(root,"result.txt"),e.ToString());}
  }
 }
}
