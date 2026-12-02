using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using FoundationStrip;
public sealed class RecoverySurvey
{
    public sealed class Input {public string Name{get;set;}public string Original{get;set;}public string Copy{get;set;}}
    [CommandMethod("FSMSURVEYRECOVERY")]
    public void ReadOnly()
    {
        string root=Environment.GetEnvironmentVariable("FSM_RECOVERY_ROOT");var reports=new List<object>();
        foreach(var input in Codec.Read<List<Input>>(File.ReadAllText(Path.Combine(root,"inputs.json")))){
            try{using(var db=new Database(false,true)){
                string file=Path.GetFullPath(Path.IsPathRooted(input.Copy)?input.Copy:Path.Combine(root,input.Copy));
                if(!file.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Survey accepts only owned copies inside its recovery directory");
                db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);
                using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                    var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForRead);string json=null;Project p=null;
                    if(nod.Contains("FOUNDATION_STRIP_V1")){using(var data=((Xrecord)tx.GetObject(nod.GetAt("FOUNDATION_STRIP_V1"),OpenMode.ForRead)).Data)json=string.Concat(data.AsArray().Select(v=>(string)v.Value));p=Codec.Read<Project>(json);File.WriteAllText(Path.Combine(root,input.Name+"-project.json"),json);}
                    var plans=PlanStore.Read(db,tx);
                    reports.Add(new{input.Name,input.Original,HasData=p!=null,Revision=p?.Revision,Footings=p?.Footings.Count,Outputs=p?.Outputs.Count,Codes=p?.Footings.Select(f=>f.Code).ToArray(),Origin=p?.Origin,Plans=plans.Select(x=>new{x.Name,Footings=x.Data.Footings.Count}).ToArray()});
                }
            }}catch(System.Exception ex){reports.Add(new{input.Name,input.Original,Error=ex.Message});}
        }
        File.WriteAllText(Path.Combine(root,"survey.json"),Codec.Write(reports));
    }
}
