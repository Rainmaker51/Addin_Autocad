using System;
using System.IO;
namespace FoundationStrip
{
    internal static class DetailDiagnostics
    {
        internal static string Write(string stage,Exception error,string run=null)
        {
            try{
                var directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FoundationStrip","diagnostics");Directory.CreateDirectory(directory);
                var file=Path.Combine(directory,"detail-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".log");
                File.WriteAllText(file,"Stage="+stage+"\nRun="+run+"\n"+error);
                return error.Message+" · Nhật ký: "+file;
            }catch{return error.Message;}
        }
    }
}
