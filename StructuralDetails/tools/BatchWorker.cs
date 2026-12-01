using System;
using System.IO;
using System.Collections.Generic;
using Autodesk.AutoCAD.Runtime;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
[assembly:CommandClass(typeof(StructuralDetails.BatchWorker))]
namespace StructuralDetails
{
    public sealed class BatchWorker
    {
        [CommandMethod("SDKGENERATE")]
        public void Generate()
        {
            string run=Environment.GetEnvironmentVariable("SDK_BATCH_ROOT"),output=Environment.GetEnvironmentVariable("SDK_BATCH_OUTPUT");
            try{
                var jobs=Protocol.Json.Read<List<Job>>(File.ReadAllText(Path.Combine(run,"table-snapshot.json")));
                if(jobs==null||jobs.Count==0||jobs.Count>5000)throw new InvalidOperationException("Invalid batch.");
                Directory.CreateDirectory(output);
                foreach(var j in jobs){if(File.Exists(Path.Combine(run,"cancel.flag")))throw new OperationCanceledException();
                    if(string.IsNullOrWhiteSpace(j.Name)||j.Name!=Path.GetFileName(j.Name)||j.Name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new InvalidOperationException("Invalid drawing name.");
                    CadEngine.Generate(j,Path.Combine(output,j.Name+".dwg"));Console.WriteLine("DRAWING "+j.Name);
                }
                File.WriteAllText(Path.Combine(output,"complete.txt"),"PASS "+jobs.Count+" details");
            }catch(System.Exception e){File.WriteAllText(Path.Combine(run,"library-error.txt"),e.ToString());}
        }
    }
}
