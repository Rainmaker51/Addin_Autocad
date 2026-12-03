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
  internal static string SaveDrawings(IList<Job> jobs,string directory,string parent)
  {
   var target=Path.Combine(Path.GetFullPath(parent),"Chi-tiet-dam-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));Directory.CreateDirectory(target);
   foreach(var job in jobs){string code=new string((job.Code??"Dam").Where(c=>!Path.GetInvalidFileNameChars().Contains(c)).ToArray());File.Copy(Path.Combine(directory,job.Name+".dwg"),Path.Combine(target,job.Name+"-"+code+".dwg"),false);}
   return target;
  }
 }
}
