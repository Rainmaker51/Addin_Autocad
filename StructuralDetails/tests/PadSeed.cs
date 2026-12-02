using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.ApplicationServices.Core;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
[assembly:CommandClass(typeof(PadSeed))]
public static class PadSeed
{
    [CommandMethod("SDKPADSEED")]
    public static void Run()
    {
        string root=Environment.GetEnvironmentVariable("FSM_PAD_ROOT");try{
            var source=Application.DocumentManager.MdiActiveDocument.Database;var updates=new List<MaintenanceUpdate>();var jobs=new List<Job>();
            using(var tx=source.TransactionManager.StartOpenCloseTransaction()){
                var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead);var entities=model.Cast<ObjectId>().Select(id=>(Entity)tx.GetObject(id,OpenMode.ForRead)).ToList();
                string[] frames={"79","76","DEC"},plans={"601","BAC","FE9"},forms={"center","edge","corner"};
                for(int n=0;n<3;n++){
                    var frame=CadEngine.Resolve(source,tx,frames[n]).GeometricExtents;var plan=CadEngine.Resolve(source,tx,plans[n]).GeometricExtents;
                    var selected=entities.Where(e=>e.Handle.ToString()!=frames[n]&&!(e is DBText text&&text.TextString.Equals("oke",StringComparison.OrdinalIgnoreCase))).Where(e=>{try{var p=e.GeometricExtents;double x=(p.MinPoint.X+p.MaxPoint.X)/2;return x>frame.MinPoint.X&&x<frame.MaxPoint.X;}catch{return false;}}).ToList();
                    Func<BlockReference,string,string> att=(b,k)=>b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).FirstOrDefault(a=>a.Tag==k)?.TextString;
                    var title=selected.OfType<BlockReference>().Single(b=>((BlockTableRecord)tx.GetObject(b.BlockTableRecord,OpenMode.ForRead)).Name=="GC_CKDAM");
                    var mesh=selected.OfType<BlockReference>().Single(b=>att(b,"SH")=="3"&&att(b,"L1")!=null);
                    var dims=selected.OfType<RotatedDimension>().Where(d=>Math.Abs(d.Measurement-1200)<.01).ToList();
                    var bd=dims.First(d=>Math.Abs(d.XLine1Point.Y-d.XLine2Point.Y)<.01);var ld=dims.First(d=>Math.Abs(d.XLine1Point.X-d.XLine2Point.X)<.01);
                    var cross=selected.OfType<Polyline>().First(p=>p.Closed&&Math.Abs(p.GeometricExtents.MaxPoint.X-p.GeometricExtents.MinPoint.X-880)<.01&&Math.Abs(p.GeometricExtents.MaxPoint.Y-p.GeometricExtents.MinPoint.Y-880)<.01&&p.GeometricExtents.MinPoint.Y>78000);
                    foreach(bool sloped in new[]{true,false}){
                        var t=new Template{Name="Móng đơn "+(sloped?"vát":"không vát")+" · "+forms[n],Category="pad",Family=sloped?"pad-sloped":"pad-flat",Form=forms[n],TemplateRole="prototype",SteelSetName="MC · thép gốc mẫu",BeamWidth=0,MaxH=3000,MinH=150,MinB=500,MaxB=5000};
                        t.Source["B"]=t.Source["L"]=1200;t.Source["H"]=600;t.Source["T"]=200;t.Source["R"]=400;t.Source["S"]=4;t.Source["DK"]=18;t.Source["BD"]=300;t.Source["CX"]=t.Source["CY"]=220;t.Source["BASE"]=12;t.Source["STIRRUP"]=6;t.Source["TOPCOUNT"]=t.Source["BOTTOMCOUNT"]=4;t.Source["PY"]=(plan.MinPoint.Y-73008.46108241333)/4;t.Source["CROSSX"]=((cross.GeometricExtents.MinPoint.X+cross.GeometricExtents.MaxPoint.X)/2-plan.MinPoint.X)/4;t.Source["CROSSY"]=((cross.GeometricExtents.MinPoint.Y+cross.GeometricExtents.MaxPoint.Y)/2-73008.46108241333)/4;t.Source["SLOPED"]=sloped?1:0;
                        if(!sloped)t.Source["T"]=t.Source["R"]=t.Source["H"];t.Recipe.Kind="pad";t.Recipe.OriginX=plan.MinPoint.X;t.Recipe.OriginY=73008.46108241333;t.Recipe.Title=title.Handle.ToString();t.Recipe.Note=selected.OfType<MText>().FirstOrDefault()?.Handle.ToString();t.Recipe.Outline=plans[n];t.Recipe.SteelTags=new Dictionary<string,string>{{"1","bottom"},{"2","stirrup"},{"3","base"}};t.Recipe.PadObjects=new Dictionary<string,string>{{"mesh",mesh.Handle.ToString()},{"B",bd.Handle.ToString()},{"L",ld.Handle.ToString()}};
                        string file=Path.Combine(root,"prototype-"+forms[n]+"-"+sloped+".dwg");t=CadEngine.Capture(source,selected.Select(e=>e.ObjectId),t,file);t.Recipe.GeometryRevision=4;t.Validate();
                        if(!sloped){string normalized=Path.Combine(root,"flat-original-"+forms[n]+".dwg");var raw=StructuralDetails.Protocol.Json.Copy(t);raw.Source["SLOPED"]=1;CadEngine.Generate(new Job{Name="flat",Code="MC-01",Template=raw,Asset=file,AssetHash=Store.HashFile(file),Values=new Dictionary<string,double>(t.Source)},normalized);File.Copy(normalized,file,true);using(var flat=new Database(false,true)){flat.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var read=flat.TransactionManager.StartOpenCloseTransaction()){var ms=(BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(flat),OpenMode.ForRead);t.Preview=CadEngine.Sketch(flat,read,ms.Cast<ObjectId>());}}}
                        var values=new Dictionary<string,double>(t.Source){["B"]=1500,["L"]=1800,["H"]=750,["R"]=450,["T"]=250,["CX"]=250,["CY"]=300,["YARD0"]=550,["YARDB"]=350};if(!sloped)values["T"]=values["R"]=values["H"];var job=new Job{Name="MC-"+(jobs.Count+1).ToString("00"),Code="MC-"+(jobs.Count+1).ToString("00"),Template=t,Asset=file,AssetHash=Store.HashFile(file),Values=values};CadEngine.Generate(job,Path.Combine(root,job.Name+".dwg"));jobs.Add(job);updates.Add(new MaintenanceUpdate{Template=t,Asset=file,AssetHash=job.AssetHash});
                    }
                }
            }
            foreach(var job in jobs)using(var db=new Database(false,true)){
                db.ReadDwgFile(Path.Combine(root,job.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartTransaction()){
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var ids=model.Cast<ObjectId>().ToList();CadEngine.Evaluate(db,tx,ids);var dims=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Dimension>().ToList();if(!dims.Any(d=>Math.Abs(d.Measurement-1500)<.01)||!dims.Any(d=>Math.Abs(d.Measurement-1800)<.01)||ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Hatch>().Count()!=2)throw new InvalidOperationException("MC dimensions or hatch count incorrect");if(!dims.Any(d=>Math.Abs(d.Measurement-(job.Template.Form=="center"?1700:1600))<.01))throw new InvalidOperationException("MC lean width/overhang differs from the source allowances");var crossDims=dims.OfType<RotatedDimension>().Where(d=>(d.XLine1Point.X-job.Template.Recipe.OriginX)/4>1300&&(d.XLine1Point.Y-job.Template.Recipe.OriginY)/4>1200).ToList();if(!crossDims.Any(d=>Math.Abs(d.Measurement-250)<.01)||!crossDims.Any(d=>Math.Abs(d.Measurement-300)<.01))throw new InvalidOperationException("MC cross-section dimensions differ from CX/CY: "+job.Name+" "+string.Join(";",dims.OfType<RotatedDimension>().Where(d=>(d.XLine1Point.X-job.Template.Recipe.OriginX)/4>1300).Select(d=>d.Measurement+"@"+(d.XLine1Point.Y-job.Template.Recipe.OriginY)/4)));var mesh=(BlockReference)CadEngine.Resolve(db,tx,job.Template.Recipe.PadObjects["mesh"]);var qty=mesh.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Single(a=>a.Tag=="SL");if(qty.TextString!="24"||!qty.HasFields)throw new InvalidOperationException("MC mesh FIELD quantity must be 24 for B1500/L1800/A150, got "+qty.TextString);tx.Commit();}
            }
            foreach(var size in new[]{new[]{1400d,1700},new[]{1275d,1575}}){var job=StructuralDetails.Protocol.Json.Copy(jobs[0]);job.Values["B"]=size[0];job.Values["L"]=size[1];string file=Path.Combine(root,"MC-spacing-"+size[0]+".dwg");CadEngine.Generate(job,file);using(var db=new Database(false,true)){db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var block=(BlockReference)CadEngine.Resolve(db,tx,job.Template.Recipe.PadObjects["mesh"]);var quantity=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Single(a=>a.Tag=="SL");string expected=(Math.Round(size[0]/150,MidpointRounding.AwayFromZero)+Math.Round(size[1]/150,MidpointRounding.AwayFromZero)+2).ToString();if(quantity.TextString!=expected)throw new InvalidOperationException("MC rounded mesh count differs from generated bars: "+quantity.TextString+" vs "+expected);}}}
            File.WriteAllText(Path.Combine(root,"pad-jobs.json"),StructuralDetails.Protocol.Json.Write(jobs));File.WriteAllText(Path.Combine(root,"pad-plan.json"),StructuralDetails.Protocol.Json.Write(new MaintenancePlan{Updates=updates}));File.WriteAllText(Path.Combine(root,"pad-result.txt"),"PASS 6 calibrated MC prototypes generated/reopened with B1500 L1800 H750, column250x300, FIELD mesh quantity24 and 2 hatches each; non-multiple spacing and midpoint rounding verified; source left unchanged");
        }catch(System.Exception ex){File.WriteAllText(Path.Combine(root,"pad-result.txt"),"FAIL "+ex);}
    }
    [CommandMethod("SDKPADPUBLISH")]
    public static void Publish()
    {
        string root=Environment.GetEnvironmentVariable("FSM_PAD_ROOT");try{
            if(!File.ReadAllText(Path.Combine(root,"pad-result.txt")).StartsWith("PASS"))throw new InvalidOperationException("Seed validation missing");var plan=StructuralDetails.Protocol.Json.Read<MaintenancePlan>(File.ReadAllText(Path.Combine(root,"pad-plan.json")));if(plan.Updates.Count!=6)throw new InvalidOperationException("Expected six originals");var store=new Store(Environment.GetEnvironmentVariable("FSM_PAD_WAREHOUSE"));var catalog=store.Read();if(catalog.Items.Any(t=>!t.Retired&&t.Category=="pad"&&t.Recipe.Kind=="pad"))throw new InvalidOperationException("MC originals already registered; do not duplicate");foreach(var u in plan.Updates)if(Store.HashFile(u.Asset)!=u.AssetHash)throw new InvalidOperationException("Seed changed");string backup=Path.Combine(store.Root,"maintenance","pad-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(backup);File.Copy(Path.Combine(store.Root,"catalog.json"),Path.Combine(backup,"catalog-before.json"));File.Copy(Path.Combine(root,"pad-result.txt"),Path.Combine(backup,"validation.txt"));var result=store.PublishMaintenance(plan.Updates.Select(u=>Tuple.Create(u.Template,u.Asset)).ToList(),new List<string>(),catalog.Revision,true);File.WriteAllText(Path.Combine(root,"pad-publish.txt"),"PASS registered 6 MC prototypes: "+string.Join(", ",result.Select(t=>t.Code+"/"+t.Id)));
        }catch(System.Exception ex){File.WriteAllText(Path.Combine(root,"pad-publish.txt"),"FAIL "+ex);}
    }
}
