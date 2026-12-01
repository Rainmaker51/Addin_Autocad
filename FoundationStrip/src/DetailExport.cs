using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace FoundationStrip
{
    internal static class DetailExport
    {
        internal static string NewRun()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FoundationStrip","detail-runs",Guid.NewGuid().ToString("N"));
        // Windows CommandLineToArgvW quoting, including a trailing directory separator.
        internal static string Quote(string value)
        {
            var b=new StringBuilder("\"");int slashes=0;
            foreach(char c in value){if(c=='\\'){slashes++;continue;}if(c=='\"'){b.Append('\\',slashes*2+1).Append(c);slashes=0;continue;}b.Append('\\',slashes).Append(c);slashes=0;}
            return b.Append('\\',slashes*2).Append('"').ToString();
        }
        internal static async Task<string> Run(DetailSettings settings,List<DetailJob> jobs,string run,Action<string> progress)
        {
            if(!settings.UseDetailLibrary||jobs.All(j=>!string.IsNullOrEmpty(j.LibraryJobJson)))return await RunSingle(settings,jobs,run,progress,run);
            Directory.CreateDirectory(run);File.WriteAllText(Path.Combine(run,"owner.json"),Codec.Write(new{component="FoundationStrip",purpose="combined warehouse and DWG batch"}));
            string staging=Path.Combine(run,"combined.incomplete"),final=Path.Combine(run,"combined");Directory.CreateDirectory(staging);
            foreach(bool library in new[]{true,false}){
                var subset=jobs.Where(j=>!string.IsNullOrEmpty(j.LibraryJobJson)==library).ToList();if(subset.Count==0)continue;
                if(File.Exists(Path.Combine(run,"cancel.flag")))throw new OperationCanceledException("Đã dừng xuất.");
                var config=Codec.Clone(settings);config.UseDetailLibrary=library;
                string directory=await RunSingle(config,subset,Path.Combine(run,library?"library":"dwg"),progress,run);
                foreach(var job in subset)File.Copy(Path.Combine(directory,job.Name+".dwg"),Path.Combine(staging,job.Name+".dwg"));
            }
            File.WriteAllText(Path.Combine(staging,"complete.txt"),"PASS combined "+jobs.Count+" details");Directory.Move(staging,final);return final;
        }
        static async Task<string> RunSingle(DetailSettings settings,List<DetailJob> jobs,string run,Action<string> progress,string cancelRoot)
        {
            Directory.CreateDirectory(run);
            File.WriteAllText(Path.Combine(run,"owner.json"),Codec.Write(new{component="FoundationStrip",createdUtc=DateTime.UtcNow.ToString("o")}));
            foreach(var pair in new[]{new[]{"FoundationStrip.DetailWorker.dll","FoundationStrip.DetailWorker.dll"},new[]{settings.UseDetailLibrary?"FoundationStrip.LibraryRun.ps1":"FoundationStrip.DetailRun.ps1","Run.ps1"}})
                using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(pair[0]))using(var output=File.Create(Path.Combine(run,pair[1]))){if(input==null)throw new InvalidOperationException("Gói cài thiếu bộ xuất chi tiết.");input.CopyTo(output);}
            var data=Path.Combine(run,"table-snapshot.json");File.WriteAllText(data,Codec.Write(settings.UseDetailLibrary?(object)jobs.Select(j=>StructuralDetails.Protocol.Json.Read<StructuralDetails.Protocol.Job>(j.LibraryJobJson)).ToList():new{Footings=jobs}),new UTF8Encoding(true));
            var root=Path.Combine(run,"drawings");Directory.CreateDirectory(root);
            var batch="ChiTietMong-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
            var stage=Path.Combine(root,batch+".incomplete");var final=Path.Combine(root,batch);
            var start=new ProcessStartInfo{FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe"),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=run};
            start.Arguments="-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "+Quote(Path.Combine(run,"Run.ps1"))+" -TemplateFile "+Quote(settings.TemplateFile)+" -OutputDirectory "+Quote(stage)+" -DataFile "+Quote(data)+" -RunDirectory "+Quote(run)+" -WorkerDirectory "+Quote(run);
            var log=new StringBuilder();
            using(var process=new Process{StartInfo=start}){
                process.OutputDataReceived+=(s,e)=>{if(e.Data==null)return;lock(log)log.AppendLine(e.Data);if(e.Data.StartsWith("DRAWING "))progress(e.Data);};
                process.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)lock(log)log.AppendLine(e.Data);};
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
                var completed=Task.Run(()=>process.WaitForExit());
                while(!completed.IsCompleted){if(cancelRoot!=run&&File.Exists(Path.Combine(cancelRoot,"cancel.flag")))File.WriteAllText(Path.Combine(run,"cancel.flag"),"cancel");await Task.WhenAny(completed,Task.Delay(250));}
                await completed;
                File.WriteAllText(Path.Combine(run,"export.log"),log.ToString(),Encoding.UTF8);
                if(process.ExitCode!=0||!File.Exists(Path.Combine(stage,"complete.txt"))){
                    if(File.Exists(Path.Combine(run,"cancel.flag")))throw new OperationCanceledException("Đã dừng tạo chi tiết. DWG đang mở chưa được chèn thêm hình.");
                    throw new InvalidOperationException("Xuất chưa hoàn tất. Nhật ký: "+Path.Combine(run,"export.log"));
                }
            }
            Directory.Move(stage,final);return final;
        }
        internal static void CleanSuccessfulRun(string run)
        {
            var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FoundationStrip","detail-runs")+Path.DirectorySeparatorChar;
            var path=Path.GetFullPath(run);
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!File.Exists(Path.Combine(path,"owner.json")))return;
            if((new DirectoryInfo(path).Attributes&FileAttributes.ReparsePoint)!=0)return;
            try{Directory.Delete(path,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
