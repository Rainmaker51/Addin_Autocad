using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 internal static class DetailRunner
 {
  internal static string NewRun()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BeamSlab","detail-runs",Guid.NewGuid().ToString("N"));
  static string Quote(string s)=>"\""+s.Replace("\"","\\\"")+"\"";
  internal static async Task<string> Run(List<Job> jobs,string run)
  {
   Directory.CreateDirectory(run);File.WriteAllText(Path.Combine(run,"owner.json"),"{\"component\":\"BeamSlab\"}");
   foreach(var pair in new[]{new[]{"BeamSlab.DetailWorker.dll","FoundationStrip.DetailWorker.dll"},new[]{"BeamSlab.DetailRun.ps1","Run.ps1"}})
    using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(pair[0]))using(var file=File.Create(Path.Combine(run,pair[1]))){if(input==null)throw new InvalidOperationException("Gói thiếu worker xuất chi tiết.");input.CopyTo(file);}
   var data=Path.Combine(run,"table-snapshot.json");File.WriteAllText(data,StructuralDetails.Protocol.Json.Write(jobs));string output=Path.Combine(run,"drawings");
   var start=new ProcessStartInfo{FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe"),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=run};
   start.Arguments="-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "+Quote(Path.Combine(run,"Run.ps1"))+" -OutputDirectory "+Quote(output)+" -DataFile "+Quote(data)+" -RunDirectory "+Quote(run)+" -WorkerDirectory "+Quote(run);
   using(var process=new Process{StartInfo=start})
   {
    process.Start();File.WriteAllText(Path.Combine(run,"worker.pid"),process.Id.ToString());var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();await Task.Run(()=>process.WaitForExit()).ConfigureAwait(false);
    File.WriteAllText(Path.Combine(run,"export.log"),(await stdout.ConfigureAwait(false))+"\n"+(await stderr.ConfigureAwait(false)));
    if(File.Exists(Path.Combine(run,"cancel.flag")))throw new OperationCanceledException("Đã dừng tạo chi tiết; chưa chèn thêm vào DWG.");
    if(process.ExitCode!=0 || !File.Exists(Path.Combine(output,"complete.txt")))throw new InvalidOperationException("Xuất chưa hoàn tất. Xem nhật ký: "+run);
   }
   return output;
  }
  internal static void Clean(string run)
  {
   var root=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BeamSlab","detail-runs"))+Path.DirectorySeparatorChar;
   var target=Path.GetFullPath(run);if(!target.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(target,"owner.json")))return;
   try{Directory.Delete(target,true);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  internal static string SaveSingle(IList<Job> jobs,string directory,string filename,BeamExportSettings settings,Func<Autodesk.AutoCAD.DatabaseServices.Database,Autodesk.AutoCAD.DatabaseServices.Transaction,Autodesk.AutoCAD.DatabaseServices.ObjectId> testHiddenLayer=null)
  {
   if(jobs.Count==0)throw new InvalidOperationException("Chưa có chi tiết để xuất.");
   var target=Path.GetFullPath(filename);if(Path.GetExtension(target).ToLowerInvariant()!=".dwg")throw new InvalidOperationException("Chọn file DWG.");
   if(jobs.Any(j=>string.Equals(Path.GetFullPath(Path.Combine(directory,j.Name+".dwg")),target,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Không ghi đè file chi tiết nguồn.");
   var temporary=Path.Combine(Path.GetDirectoryName(target),".bs-export-"+Guid.NewGuid().ToString("N")+".dwg");
   var previous=Autodesk.AutoCAD.DatabaseServices.HostApplicationServices.WorkingDatabase;
   try
   {
    using(var db=new Autodesk.AutoCAD.DatabaseServices.Database(true,true))
    {
     Autodesk.AutoCAD.DatabaseServices.HostApplicationServices.WorkingDatabase=db;
     try
     {
     db.Insunits=Autodesk.AutoCAD.DatabaseServices.UnitsValue.Millimeters;
     using(var seed=new Autodesk.AutoCAD.DatabaseServices.Database(false,true))
     {
      seed.ReadDwgFile(Path.Combine(directory,jobs[0].Name+".dwg"),Autodesk.AutoCAD.DatabaseServices.FileOpenMode.OpenForReadAndAllShare,false,null);seed.CloseInput(true);
      StructuralDetails.Native.ResourceNames.SeedExport(seed,db);
     }
     if(settings.Frame.Enabled)DetailFrames.Insert(db,settings.Frame,jobs,directory,Autodesk.AutoCAD.Geometry.Point3d.Origin,testHiddenLayer,true);
     else StructuralDetails.Native.BeamDetailPlacement.Insert(db,jobs,directory,Autodesk.AutoCAD.Geometry.Point3d.Origin,settings.Gap,false);
     db.SaveAs(temporary,Autodesk.AutoCAD.DatabaseServices.DwgVersion.AC1032);
     }
     finally{Autodesk.AutoCAD.DatabaseServices.HostApplicationServices.WorkingDatabase=previous;}
    }
    using(var verify=new Autodesk.AutoCAD.DatabaseServices.Database(false,true))
    {verify.ReadDwgFile(temporary,Autodesk.AutoCAD.DatabaseServices.FileOpenMode.OpenForReadAndAllShare,false,null);verify.CloseInput(true);}
    if(File.Exists(target))File.Replace(temporary,target,null);else File.Move(temporary,target);
    return target;
   }
   finally{Autodesk.AutoCAD.DatabaseServices.HostApplicationServices.WorkingDatabase=previous;if(File.Exists(temporary))File.Delete(temporary);}
  }
 }
}
