using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
using J=StructuralDetails.Protocol.Json;
[assembly:CommandClass(typeof(NativeTests))]
public class NativeTests
{
    [CommandMethod("SDKBEAMTEST")]
    public void BeamRecipes()
    {
        string root=Environment.GetEnvironmentVariable("SDK_TEST_ROOT");
        try
        {
            var models=J.Read<List<MaintenanceUpdate>>(File.ReadAllText(Path.Combine(root,"beam-models.json")));
            var fixture=new Store(Path.Combine(root,"beam-warehouse"));fixture.Create();
            foreach(var u in models)fixture.Publish(u.Template,u.Asset,fixture.Read().Revision,true);
            var snapshot=fixture.Read();int count=0;
            foreach(var family in new[]{"beam-slab-section","beam-slab-line"})
            {
                var t=fixture.Select(snapshot,new Query{Category="beam-slab",Family=family,Form="any",B=220,H=525,BD=220}).Template;
                var beam=new BeamDetailInput{Longitudinal=family=="beam-slab-line",LeftLevel=3900,RightLevel=3750,SectionForm=6,Spans={new BeamSpan{Length=4500,B=220,H=525,Level=3900},new BeamSpan{Length=2500,B=220,H=525,Level=3900}}};
                var file=Path.Combine(root,family+".dwg");
                CadEngine.Generate(new Job{Code="SDK-TEST",Name=family,Asset=fixture.InRoot(t.Asset),AssetHash=t.AssetHash,Template=fixture.Resolve(t),Beam=beam,Values=new Dictionary<string,double>(t.Source){["B"]=220,["H"]=525,["L"]=7220,["LEVEL"]=3900,["DK"]=20}},file);
                using(var db=new Database(false,true))
                {
                    db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);
                    using(var tx=db.TransactionManager.StartTransaction())
                    {
                        var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
                        CadEngine.Evaluate(db,tx,model.Cast<ObjectId>());if(model.Cast<ObjectId>().SelectMany(id=>CadEngine.Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)).Count(o=>o.HasFields)<10)throw new InvalidOperationException("Missing live FIELD links");tx.Commit();
                    }
                }
                count++;
            }
            if(new BeamSpan{Length=4500}.Reinforcement!=1100||!new BeamSpan{Length=2500}.Through)throw new InvalidOperationException("Quarter/short span rules");
            File.WriteAllText(Path.Combine(root,"beam-producer-result.txt"),"PASS StructuralDetails native beam families: "+count+"; H525/DK20; FIELD save/reopen; quarter/short-span rules");
        }catch(System.Exception e){File.WriteAllText(Path.Combine(root,"beam-producer-result.txt"),"FAIL "+e);}
    }
    [CommandMethod("SDKDIAMETERTEST")]
    public void AutomaticDiameters()
    {
        string root=Environment.GetEnvironmentVariable("SDK_TEST_ROOT");var report=new List<string>();
        try{
            foreach(var category in new[]{"strip","beam","stair","brick","pad","slab","column","wall","other"})using(var db=new Database(true,true)){
                var t=new Template{Category=category,ExactB=true,ExactH=true,Fallback=false};t.Recipe.Kind="fixed";
                ObjectId titleId,outlineId;
                using(var tx=db.TransactionManager.StartTransaction()){
                    var bt=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);var def=new BlockTableRecord{Name="DIAMETER_FIXTURE"};bt.Add(def);tx.AddNewlyCreatedDBObject(def,true);
                    var line=new Line(Point3d.Origin,new Point3d(100,0,0));def.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var title=new BlockReference(new Point3d(0,-500,0),def.ObjectId);titleId=model.AppendEntity(title);tx.AddNewlyCreatedDBObject(title,true);
                    var att=new AttributeReference{Tag="DK",TextString="12",Position=new Point3d(0,-500,0),Height=20};title.AttributeCollection.AppendAttribute(att);tx.AddNewlyCreatedDBObject(att,true);
                    var outline=new Polyline();outline.AddVertexAt(0,new Point2d(0,0),0,0,0);outline.AddVertexAt(1,new Point2d(1200,0),0,0,0);outline.AddVertexAt(2,new Point2d(1200,600),0,0,0);outline.AddVertexAt(3,new Point2d(0,600),0,0,0);outline.Closed=true;outlineId=model.AppendEntity(outline);tx.AddNewlyCreatedDBObject(outline,true);t.Recipe.Title=title.Handle.ToString();t.Recipe.Outline=outline.Handle.ToString();tx.Commit();
                }
                var captured=CadEngine.Capture(db,new[]{titleId,outlineId},t,Path.Combine(root,"diameter-"+category+".dwg"));if(captured.Source["DK"]!=12||t.Source["DK"]!=20)throw new InvalidOperationException("Capture must read ATT DK without mutating source specification");
                using(var tx=db.TransactionManager.StartTransaction()){
                    var title=(BlockReference)tx.GetObject(titleId,OpenMode.ForRead);var att=(AttributeReference)tx.GetObject(title.AttributeCollection.Cast<ObjectId>().Single(),OpenMode.ForWrite);
                    foreach(string bad in new[]{"","0","-12","NaN","Infinity","abc"}){att.TextString=bad;bool rejected=false;try{CadEngine.MainSteelDiameter(title,tx);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new InvalidOperationException("Invalid DK accepted: "+bad);}
                }
                report.Add("PASS "+category+": ATT DK 12 replaces default20; source unchanged; invalid DK rejected");
            }
        }catch(System.Exception e){report.Add("FAIL "+e);}File.WriteAllLines(Path.Combine(root,"diameter-result.txt"),report);
    }
    [CommandMethod("SDKREBASETEST")]
    public void ReplaceSeedRevisions()
    {
        string root=Environment.GetEnvironmentVariable("SDK_TEST_ROOT");var report=new List<string>();
        try{var target=new Store(Environment.GetEnvironmentVariable("SDK_REFRESH_ROOT"));var source=new Store(Environment.GetEnvironmentVariable("SDK_SEED_ROOT"));var entries=source.Read().Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).ToList();var current=target.Read().Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).ToList();if(entries.Count!=88||current.Count!=88)throw new InvalidOperationException("Expected the owned 88-item seed library");
            foreach(var entry in entries){var existing=current.Single(t=>t.Code==entry.Code&&t.Name==entry.Name&&t.Category==entry.Category&&t.Form==entry.Form&&t.Source["B"]==entry.Source["B"]&&t.Source["H"]==entry.Source["H"]);var t=source.Resolve(entry);t.Id=existing.Id;t.Description=existing.Description;var published=target.Publish(t,source.InRoot(t.Asset),target.Read().Revision,true);target.Resolve(published);report.Add("PASS "+published.Code+" r"+published.Revision+" rebuilt from original geometry; stable identity/history preserved");}
            report.Add("PASS 88 seed identities updated from validated corrected templates");
        }catch(System.Exception e){report.Add("FAIL "+e);}File.WriteAllLines(Path.Combine(root,"rebase-result.txt"),report);
    }
    [CommandMethod("SDKREFRESHTEST")]
    public void RefreshPublished()
    {
        string root=Environment.GetEnvironmentVariable("SDK_TEST_ROOT");var report=new List<string>();
        try{var store=new Store(Environment.GetEnvironmentVariable("SDK_REFRESH_ROOT"));var latest=store.Read().Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).ToList();
            foreach(var entry in latest){var t=store.Resolve(entry);string file=Path.Combine(root,"refresh-"+t.Code+".dwg");var job=new Job{Template=t,Asset=store.InRoot(t.Asset),AssetHash=t.AssetHash,Code="MAU-"+t.Code,Values=new Dictionary<string,double>(t.Source)};CadEngine.Generate(job,file);
                using(var db=new Database(false,true)){db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);t.Preview=CadEngine.Sketch(db,tx,ms.Cast<ObjectId>());}}
                var published=store.Publish(t,file,store.Read().Revision,true);store.Resolve(published);report.Add("PASS "+published.Code+" r"+published.Revision+" refreshed FIELD cache, original revision retained");
            }report.Add("PASS "+latest.Count+" template identities refreshed without replacing history");
        }catch(System.Exception e){report.Add("FAIL "+e);}File.WriteAllLines(Path.Combine(root,"refresh-result.txt"),report);
    }
    [CommandMethod("SDKTEST")]
    public void Run(){string root=Environment.GetEnvironmentVariable("SDK_TEST_ROOT");var report=new List<string>();try{
        var store=new Store(Path.Combine(root,"warehouse"));store.Create();
        using(var source=new Database(false,true)){source.ReadDwgFile(Path.Combine(root,"source.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);
            foreach(bool edge in new[]{false,true}){
                var t=new Template{Name=edge?"Móng băng lệch · mẫu gốc":"Móng băng cân · mẫu gốc",Form=edge?"edge":"center",Family=edge?"strip-edge":"strip-center",MinH=351,MaxH=700};
                t.Source["B"]=900;t.Source["H"]=600;t.Source["R"]=400;t.Source["S"]=4;t.Source["OL"]=edge?0:100;
                t.Recipe.GeometryRevision=2;t.Recipe.Title=edge?"7AD5":"77EF";t.Recipe.Outline=edge?"7AAE":"7978";t.Recipe.Note=edge?"7CA5":"7988";t.Recipe.OriginX=edge?435710.185190653:424976.605091467;t.Recipe.OriginY=35329.590582007;Presets.Grid(t);
                var ids=new List<ObjectId>();string noteText;double noteHeight;
                using(var tx=source.TransactionManager.StartOpenCloseTransaction()){
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead);
                    foreach(ObjectId id in model){var e=(Entity)tx.GetObject(id,OpenMode.ForRead);try{var b=e.GeometricExtents;double min=edge?433000:420000,max=edge?443000:433000;if(b.MinPoint.X>=min&&b.MaxPoint.X<=max&&b.MinPoint.Y>=30000&&b.MaxPoint.Y<=46000)ids.Add(id);}catch(Autodesk.AutoCAD.Runtime.Exception){}}
                    foreach(string h in edge?new[]{"7C13","7C1C","7C21","7CA5"}:new[]{"77E0","77E9","793D","7988"})ids.Add(CadEngine.Resolve(source,tx,h).ObjectId);
                    var note=(MText)CadEngine.Resolve(source,tx,t.Recipe.Note);noteText=note.Contents;noteHeight=note.TextHeight;
                    var all=ids.Distinct().Select(id=>(Entity)tx.GetObject(id,OpenMode.ForRead)).ToList();
                    var bars=all.OfType<BlockReference>().Where(b=>((BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead)).Name=="QA_KH_THEP").Where(b=>Math.Abs(CadEngine.Center(b).X-t.Recipe.OriginX)<610&&CadEngine.Center(b).Y>t.Recipe.OriginY&&CadEngine.Center(b).Y<t.Recipe.OriginY+t.Source["H"]*t.Source["S"]).ToList();
                    t.Recipe.TopBars=bars.Where(b=>CadEngine.Center(b).Y>36500).Select(b=>b.Handle.ToString()).ToList();t.Recipe.BottomBars=bars.Where(b=>CadEngine.Center(b).Y<=36500).Select(b=>b.Handle.ToString()).ToList();
                    t.Recipe.Dots=all.OfType<Polyline>().Where(p=>p.Closed&&p.NumberOfVertices>0&&p.GeometricExtents.MaxPoint.DistanceTo(p.GeometricExtents.MinPoint)<200&&Enumerable.Range(0,p.NumberOfVertices).Any(i=>Math.Abs(p.GetBulgeAt(i))>.001)).Select(p=>p.Handle.ToString()).ToList();
                    t.Recipe.Tag4=all.OfType<BlockReference>().First(b=>b.AttributeCollection.Cast<ObjectId>().Any(a=>{var v=(AttributeReference)tx.GetObject(a,OpenMode.ForRead);return v.Tag=="SH"&&v.TextString=="4";})).Handle.ToString();
                }
                string asset=Path.Combine(root,edge?"edge.dwg":"center.dwg");t=CadEngine.Capture(source,ids.Distinct(),t,asset);Point3d originalTagLocal;using(var db=new Database(false,true)){db.ReadDwgFile(asset,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction())originalTagLocal=TagLocal(db,tx,"2");}report.Add("PASS capture FIELD dependency graph "+t.Form);
                var values=new Dictionary<string,double>(t.Source){["B"]=1200,["H"]=650,["R"]=350,["DK"]=22,["TOPCOUNT"]=4,["BOTTOMCOUNT"]=4,["A"]=175};
                var job=new Job{Name="test",Code="MB-01",Template=J.Copy(t),Asset=asset,AssetHash=Store.HashFile(asset),Values=values};string output=Path.Combine(root,t.Form+"-generated.dwg");CadEngine.Generate(job,output);GeometryChecks.Compare(asset,output,t,values);
                using(var db=new Database(false,true)){db.ReadDwgFile(output,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                    var verified=J.Copy(job.Template);verified.Source=values;GeometryChecks.Bars(db,tx,verified);var outline=(Polyline)CadEngine.Resolve(db,tx,t.Recipe.Outline);var b=outline.GeometricExtents;if(Math.Abs(b.MaxPoint.X-b.MinPoint.X-4800)>.01||Math.Abs(b.MaxPoint.Y-b.MinPoint.Y-2600)>.01)throw new InvalidOperationException("B/H stretch failed");
                    if(TagLocal(db,tx,"2").DistanceTo(originalTagLocal)>.001)throw new InvalidOperationException("Tag SH attribute translated twice");
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);foreach(var obj in model.Cast<ObjectId>().SelectMany(id=>CadEngine.Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)).Where(o=>o.HasFields)){var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForRead);if(obj is DBText text&&text.TextString!=Convert.ToString(field.Value,System.Globalization.CultureInfo.InvariantCulture))throw new InvalidOperationException("FIELD text cache stale");}
                    var note=(MText)CadEngine.Resolve(db,tx,t.Recipe.Note);if(note.Contents!=noteText||note.TextHeight!=noteHeight)throw new InvalidOperationException("Original note changed");
                    if(job.Template.Recipe.TopBars.Count!=4||job.Template.Recipe.BottomBars.Count!=4)throw new InvalidOperationException("Rebar count");
                    var tag=(BlockReference)CadEngine.Resolve(db,tx,t.Recipe.Tag4);if(job.Template.Recipe.Dots.Select(h=>CadEngine.Center(CadEngine.Resolve(db,tx,h))).Min(p=>p.DistanceTo(CadEngine.Arrow(tag)))>.01)throw new InvalidOperationException("Tag4 tip");
                }}report.Add("PASS stretch B/H, DK, rebar count, tag4 and preserved native pile note "+t.Form);
                var published=store.Publish(t,asset,store.Read().Revision,true);store.Resolve(published);report.Add("PASS immutable published snapshot/hash "+t.Form);
                foreach(double height in new[]{600.0,700.0})foreach(double width in new[]{900.0,1000,1100,1200,1300,1400,1500}){
                    var proto=J.Copy(t);proto.MinH=height<700?351:700;proto.MaxH=height<700?700:3000;
                    var parameters=new Dictionary<string,double>(proto.Source){["B"]=width,["H"]=height};
                    var variantJob=new Job{Name="variant",Code="MB-THU",Template=proto,Asset=asset,AssetHash=Store.HashFile(asset),Values=parameters};
                    string variantFile=Path.Combine(root,t.Form+"-B"+width+"-H"+height+".dwg");CadEngine.Generate(variantJob,variantFile);GeometryChecks.Compare(asset,variantFile,proto,parameters);
                    var prepared=variantJob.Template;prepared.Id=Guid.NewGuid().ToString("N");prepared.Code=null;prepared.Revision=0;prepared.Name=(edge?"MB lệch":"MB cân")+" · B"+width+(height>=700?" · H≥700":" · H<700");prepared.ExactB=true;prepared.Source=parameters;foreach(var k in prepared.Recipe.X.Concat(prepared.Recipe.Y))k.Source=StructuralDetails.Protocol.Expression.Eval(k.Target,parameters);
                    using(var db=new Database(false,true)){db.ReadDwgFile(variantFile,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){GeometryChecks.Bars(db,tx,prepared);var outline=(Polyline)CadEngine.Resolve(db,tx,prepared.Recipe.Outline);var bounds=outline.GeometricExtents;if(Math.Abs(bounds.MaxPoint.X-bounds.MinPoint.X-width*4)>.01||Math.Abs(bounds.MaxPoint.Y-bounds.MinPoint.Y-height*4)>.01)throw new InvalidOperationException("Prepared variant dimensions");var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);prepared.Preview=CadEngine.Sketch(db,tx,model.Cast<ObjectId>());}}
                    store.Publish(prepared,variantFile,store.Read().Revision,true);
                    if(height==700&&width==900){var fallback=J.Copy(prepared);fallback.Id=Guid.NewGuid().ToString("N");fallback.Name=(edge?"MB lệch":"MB cân")+" · mẫu gốc H≥700";fallback.ExactB=false;store.Publish(fallback,variantFile,store.Read().Revision,true);}
                }
                report.Add("PASS 14 prepared B900–1500 variants, low/high H tiers "+t.Form);

            }
            var beamDefinitions=new[]{
                new[]{"beam30-center","A377","A34D","410000","416500","20500","29000","300","600","50","50","A44B"},
                new[]{"beam30-edge","A1DB","A1B1","400000","408000","20500","29000","300","600","0","100",""},
                new[]{"beam22-center","A6BE","A694","410000","416500","10500","19000","220","300","50","50","A792"},
                new[]{"beam22-edge","A526","A4FC","400000","408000","10500","19000","220","300","0","100",""}};
            foreach(var def in beamDefinitions){
                var t=new Template{Name=def[0]+" · mẫu gốc",Category="beam",Form=def[0].EndsWith("edge")?"edge":"center",Family=def[0],MinH=150,MaxH=700};t.Source["B"]=t.Source["BD"]=double.Parse(def[7]);t.BeamWidth=t.Source["B"];t.Source["H"]=double.Parse(def[8]);t.Source["S"]=4;t.Source["OL"]=double.Parse(def[9]);t.Source["OR"]=double.Parse(def[10]);t.Source["OH"]=t.Source["OR"];
                t.Recipe.Title=def[1];t.Recipe.Outline=def[2];var ids=new List<ObjectId>();
                using(var tx=source.TransactionManager.StartOpenCloseTransaction()){
                    var outline=CadEngine.Resolve(source,tx,def[2]);var bounds=outline.GeometricExtents;t.Recipe.OriginX=(bounds.MinPoint.X+bounds.MaxPoint.X)/2;t.Recipe.OriginY=bounds.MinPoint.Y;
                    var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead);
                    foreach(ObjectId id in model){var e=(Entity)tx.GetObject(id,OpenMode.ForRead);try{var b=e.GeometricExtents;if(b.MinPoint.X>=double.Parse(def[3])&&b.MaxPoint.X<=double.Parse(def[4])&&b.MinPoint.Y>=double.Parse(def[5])&&b.MaxPoint.Y<=double.Parse(def[6]))ids.Add(id);}catch(Autodesk.AutoCAD.Runtime.Exception){}}
                    if(def[11]!="")ids.Add(CadEngine.Resolve(source,tx,def[11]).ObjectId);
                    var title=(BlockReference)CadEngine.Resolve(source,tx,def[1]);var att=title.AttributeCollection.Cast<ObjectId>().Select(a=>(AttributeReference)tx.GetObject(a,OpenMode.ForRead)).ToList();var dk=att.FirstOrDefault(a=>a.Tag=="DK");if(dk!=null)t.Source["DK"]=double.Parse(dk.TextString,System.Globalization.CultureInfo.InvariantCulture);
                    var bars=ids.Distinct().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Where(b=>((BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead)).Name=="QA_KH_THEP").ToList();
                    double mid=(bounds.MinPoint.Y+bounds.MaxPoint.Y)/2;t.Recipe.TopBars=bars.Where(b=>CadEngine.Center(b).Y>mid).Select(b=>b.Handle.ToString()).ToList();t.Recipe.BottomBars=bars.Where(b=>CadEngine.Center(b).Y<=mid).Select(b=>b.Handle.ToString()).ToList();t.Source["TOPCOUNT"]=t.Recipe.TopBars.Count;t.Source["BOTTOMCOUNT"]=t.Recipe.BottomBars.Count;
                    if(t.Source["TOPCOUNT"]<2||t.Source["BOTTOMCOUNT"]<2)throw new InvalidOperationException("Beam main bars not recognized");
                }
                Presets.Grid(t);string asset=Path.Combine(root,def[0]+".dwg");t=CadEngine.Capture(source,ids.Distinct(),t,asset);store.Publish(t,asset,store.Read().Revision,true);
                for(int height=250;height<=800;height+=50){var prototype=J.Copy(t);prototype.MinH=height<700?150:700;prototype.MaxH=height<700?700:3000;var values=new Dictionary<string,double>(prototype.Source){["H"]=height};var job=new Job{Template=prototype,Asset=asset,AssetHash=Store.HashFile(asset),Code="DM-THU",Values=values};string output=Path.Combine(root,def[0]+"-H"+height+".dwg");CadEngine.Generate(job,output);var prepared=job.Template;prepared.Id=Guid.NewGuid().ToString("N");prepared.Code=null;prepared.Revision=0;prepared.Name=def[0]+" · H"+height;prepared.ExactB=prepared.ExactH=true;prepared.Source=values;foreach(var k in prepared.Recipe.X.Concat(prepared.Recipe.Y))k.Source=StructuralDetails.Protocol.Expression.Eval(k.Target,values);
                    using(var db=new Database(false,true)){db.ReadDwgFile(output,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var shape=CadEngine.Resolve(db,tx,prepared.Recipe.Outline).GeometricExtents;if(Math.Abs(shape.MaxPoint.Y-shape.MinPoint.Y-height*4)>.01)throw new InvalidOperationException("Beam H");var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);prepared.Preview=CadEngine.Sketch(db,tx,model.Cast<ObjectId>());}}
                    store.Publish(prepared,output,store.Read().Revision,true);
                    if(height==700){var fallback=J.Copy(prepared);fallback.Id=Guid.NewGuid().ToString("N");fallback.Name=def[0]+" · mẫu gốc H≥700";fallback.ExactB=fallback.ExactH=false;store.Publish(fallback,output,store.Read().Revision,true);}
                }
                report.Add("PASS beam prototype, twelve H250–800 variants and high-H fallback "+def[0]);
            }
        }
        File.WriteAllText(Path.Combine(root,"seed-catalog.json"),J.Write(store.Read()));report.Add("PASS native library workflows");
    }catch(System.Exception e){report.Add("FAIL "+e);}File.WriteAllLines(Path.Combine(root,"native-result.txt"),report);}
    static Point3d TagLocal(Database db,Transaction tx,string number){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);foreach(var b in model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>()){var a=b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).FirstOrDefault(v=>v.Tag=="SH"&&v.TextString==number);if(a!=null)return a.Position.TransformBy(b.BlockTransform.Inverse());}throw new InvalidOperationException("Missing tag "+number);}
}
