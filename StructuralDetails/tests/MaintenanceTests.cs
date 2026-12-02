using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using StructuralDetails.Native;
using StructuralDetails.Protocol;
using J=StructuralDetails.Protocol.Json;
using Exception=System.Exception;
[assembly:CommandClass(typeof(MaintenanceTests))]
public sealed class MaintenanceTests
{
    [CommandMethod("SDKVERIFYACTIVE")]
    public void VerifyActive()
    {
        string root=Environment.GetEnvironmentVariable("SDK_TEST_ROOT");var report=new List<string>();try{
            var store=new Store(Environment.GetEnvironmentVariable("SDK_CURATE_ROOT"));var catalog=store.Read();var latest=catalog.Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).ToList();var active=latest.Where(t=>!t.Retired).ToList();if(active.Count!=16||active.Any(t=>t.TemplateRole!="prototype")||active.Count(t=>t.Category=="brick")!=3||active.Count(t=>t.Category=="stair")!=1||latest.Count(t=>t.Retired)!=76)throw new InvalidOperationException("Danh sách mẫu sau bảo trì không khớp");
            foreach(var entry in active){var t=store.Resolve(entry);var values=new Dictionary<string,double>(t.Source);values["H"]=Math.Min(t.MaxH-1,Math.Max(t.MinH,t.Source["H"]+35));if(t.Category=="strip")values["B"]=1370;var job=new Job{Template=J.Copy(t),Asset=store.InRoot(t.Asset),AssetHash=t.AssetHash,Code="KIEM-"+t.Code,Values=values};if(t.Category=="brick"){job.Masonry=J.Copy(t.Recipe.Masonry);job.Masonry.BeamHeight+=35;job.Masonry.Courses.Last().Width+=80;values["B"]=job.Masonry.Courses.Last().Width;values["LEVEL"]=-200;}string output=Path.Combine(root,t.Code+"-stretch.dwg");CadEngine.Generate(job,output);Verify(output,job.Template,values);report.Add("PASS "+t.Code+" r"+t.Revision+": active original, DK/FIELD/tag roles/hatches and changed dimensions after save/reopen");}
            foreach(var entry in latest.Where(t=>t.Retired))if(Store.HashFile(store.InRoot(entry.Asset))!=entry.AssetHash)throw new InvalidOperationException("DWG lịch sử đã mất/đổi");report.Add("PASS all 16 active originals; all 76 retired latest DWGs preserved and hash-verified; warehouse revision "+catalog.Revision);
        }catch(Exception ex){report.Add("FAIL "+ex);}File.WriteAllLines(Path.Combine(root,"native-result.txt"),report);
    }
    [CommandMethod("SDKCURATE")]
    public void Prepare()
    {
        string root=Environment.GetEnvironmentVariable("SDK_TEST_ROOT");var report=new List<string>();
        try{
            var store=new Store(Environment.GetEnvironmentVariable("SDK_CURATE_ROOT"));var catalog=store.Read();var active=catalog.Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).Where(t=>!t.Retired).ToList();
            var keep=new[]{1,10,17,26,33,44,47,58,61,72,75,86,89}.Select(n=>"CTKC-"+n.ToString("0000")).ToArray();
            if(active.Count!=89||keep.Any(code=>active.Count(t=>t.Code==code)!=1))throw new InvalidOperationException("Kho khác bộ 89 mẫu đã rà soát; dừng để tránh loại nhầm.");
            var updates=new List<MaintenanceUpdate>();
            foreach(string code in keep){var entry=active.Single(t=>t.Code==code);var t=store.Resolve(entry);t.TemplateRole="prototype";t.SteelSetName="Thép gốc · "+t.Family+(t.MinH>=700?" · H≥700":" · H<700");t.Recipe.GeometryRevision=3;
                string source=Path.Combine(root,code+"-source.dwg");File.Copy(store.InRoot(t.Asset),source);
                using(var db=new Database(false,true)){db.ReadDwgFile(source,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);CadEngine.Evaluate(db,tx,model.Cast<ObjectId>());t.Source["DK"]=CadEngine.MainSteelDiameter((BlockReference)CadEngine.Resolve(db,tx,t.Recipe.Title),tx);}}
                t.Validate();string corrected=Path.Combine(root,code+"-corrected.dwg");var job=new Job{Template=J.Copy(t),Asset=source,AssetHash=Store.HashFile(source),Code="MAU-"+code,Values=new Dictionary<string,double>(t.Source)};CadEngine.Generate(job,corrected);t=job.Template;
                var values=new Dictionary<string,double>(t.Source);values["H"]=Math.Min(t.MaxH-1,Math.Max(t.MinH,t.Source["H"]+35));if(t.Category=="strip")values["B"]=1370;
                string output=Path.Combine(root,code+"-stretch.dwg");var test=new Job{Template=J.Copy(t),Asset=corrected,AssetHash=Store.HashFile(corrected),Code="THU-"+code,Values=values};CadEngine.Generate(test,output);Verify(output,test.Template,values);ReadPreview(corrected,t);
                updates.Add(new MaintenanceUpdate{Template=t,Asset=corrected,AssetHash=Store.HashFile(corrected)});report.Add("PASS "+code+": prototype, source DK, FIELD/dots, longitudinal tags, zero datum, hatches, save/reopen and changed H/B");
            }
            using(var source=new Database(false,true)){source.ReadDwgFile(Path.Combine(root,"source.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);for(int n=1;n<=3;n++){
                var t=Brick(source,n,root);string asset=Path.Combine(root,"brick"+n+"-source.dwg");var requested=J.Copy(t.Recipe.Masonry);requested.BeamHeight+=40;requested.Courses.Last().Width+=80;requested.Courses.Last().Height+=30;
                var values=new Dictionary<string,double>(t.Source){["B"]=requested.Courses.Max(c=>c.Width),["H"]=requested.BeamHeight+requested.Courses.Sum(c=>c.Height),["LEVEL"]=-200};
                var test=new Job{Template=J.Copy(t),Asset=asset,AssetHash=Store.HashFile(asset),Code="MG-THU",Values=values,Masonry=requested};string output=Path.Combine(root,"brick"+n+"-stretch.dwg");CadEngine.Generate(test,output);Verify(output,test.Template,values);updates.Add(new MaintenanceUpdate{Template=t,Asset=asset,AssetHash=Store.HashFile(asset)});report.Add("PASS brick"+n+": captured original FIELD graph, DK="+t.Source["DK"]+", configurable courses/beam H, hatches and save/reopen");
            }}
            var plan=new MaintenancePlan{LibraryId=catalog.LibraryId,CatalogRevision=catalog.Revision,Updates=updates,RetireIds=active.Where(t=>!keep.Contains(t.Code)).Select(t=>t.Id).ToList()};File.WriteAllText(Path.Combine(root,"maintenance-plan.json"),J.Write(plan));report.Add("PASS maintenance prepared: 13 originals + 3 masonry; retire "+plan.RetireIds.Count+" sized IDs; no production writes");
        }catch(Exception e){report.Add("FAIL "+e);}File.WriteAllLines(Path.Combine(root,"maintenance-result.txt"),report);
    }
    static void ReadPreview(string file,Template t){using(var db=new Database(false,true)){db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);t.Preview=CadEngine.Sketch(db,tx,model.Cast<ObjectId>());}}}
    static void Verify(string file,Template t,Dictionary<string,double> values)
    {
        using(var db=new Database(false,true)){db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartTransaction()){
            var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var ids=model.Cast<ObjectId>().ToList();CadEngine.Evaluate(db,tx,ids);var entities=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Entity>().ToList();
            if(entities.OfType<Hatch>().Any(h=>h.NumberOfLoops<1||h.Area<=0))throw new InvalidOperationException("Hatch trống sau kéo");
            var title=(BlockReference)CadEngine.Resolve(db,tx,t.Recipe.Title);if(CadEngine.MainSteelDiameter(title,tx)!=values["DK"])throw new InvalidOperationException("DK tiêu đề không khớp");
            foreach(var block in entities.OfType<BlockReference>()){var at=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToList();string sh=at.FirstOrDefault(a=>a.Tag=="SH")?.TextString;
                if(sh!=null&&t.Recipe.SteelTags.TryGetValue(sh,out string steelRole)&&(steelRole=="top"||steelRole=="bottom")){var step=at.FirstOrDefault(a=>a.Tag=="THEPDAI");if(step!=null&&!string.IsNullOrWhiteSpace(step.TextString))throw new InvalidOperationException("Tag thép dọc có bước");}
                if(sh=="4"&&t.Recipe.Dots.Count>0){var sl=at.Single(a=>a.Tag=="SL");double count=Convert.ToDouble(((Field)tx.GetObject(sl.GetField(),OpenMode.ForRead)).Value,System.Globalization.CultureInfo.InvariantCulture);if(count!=t.Recipe.Dots.Count)throw new InvalidOperationException("Số chấm không khớp FIELD");}
                foreach(var a in at.Where(a=>a.Tag=="COS_CD"))if(a.TextString.StartsWith("%%p0.")&&a.TextString!="%%p0.00")throw new InvalidOperationException("Cốt 0 sai định dạng");
            }
        }}
    }
    static Template Brick(Database source,int n,string root)
    {
        string[] titles={"B4F9","B835","B68D"},outlines={"B5E0","B82E","B774"},leans={"B4C4",null,"B776"};double[] left={418521.0649403463,428452.477364905,434803.1049428256},bottom={3522.712227074,4117.149249806,3126.0627415233},bh={200,100,250},bd={220,220,330},oh={0,100,50},xmin={416700,424900,433100},xmax={424500,432700,441000};double[][] widths={new[]{220.0,330,450},new[]{220.0,330},new[]{330.0,450,565,680,800}},heights={new[]{140.0,70,140},new[]{140.0,140},new[]{250.0,140,210,210,210}};int i=n-1;
        var t=new Template{Name="Móng gạch "+n+" · mẫu gốc",Category="brick",Family="brick"+n,Form="any",TemplateRole="prototype",SteelSetName="Thép gốc móng gạch "+n,BeamWidth=bd[i],MinH=100,MaxH=5000};t.Source["B"]=widths[i].Last();t.Source["BD"]=bd[i];t.Source["H"]=bh[i]+heights[i].Sum();t.Source["S"]=4;t.Source["OH"]=oh[i];t.Source["OL"]=n==2?oh[i]:0;t.Source["OR"]=oh[i];t.Source["LEVEL"]=0;t.Source["A"]=200;t.Source["STIRRUP"]=6;t.Source["TOPCOUNT"]=t.Source["BOTTOMCOUNT"]=2;
        if(n==2){t.Recipe.SteelTags["2"]="stirrup";t.Source["TOPCOUNT"]=0;}t.Recipe.Kind="masonry";t.Recipe.Title=titles[i];t.Recipe.Outline=outlines[i];t.Recipe.LeanOutline=leans[i];t.Recipe.OriginX=left[i];t.Recipe.OriginY=bottom[i];t.Recipe.Masonry=new MasonryProfile{Template=n,BeamHeight=bh[i],Courses=widths[i].Select((w,j)=>new MasonryCourse{Width=w,Height=heights[i][j]}).ToList()};var selected=new List<ObjectId>();
        using(var tx=source.TransactionManager.StartOpenCloseTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead);foreach(ObjectId id in model){var e=(Entity)tx.GetObject(id,OpenMode.ForRead);try{var b=e.GeometricExtents;if(b.MinPoint.X>=xmin[i]&&b.MaxPoint.X<=xmax[i]&&b.MinPoint.Y>=500&&b.MaxPoint.Y<=9300&&!(e is MText))selected.Add(id);}catch(Autodesk.AutoCAD.Runtime.Exception){}}
            double beamBottom=bottom[i]+heights[i].Sum()*4,mid=beamBottom+bh[i]*2;var bars=selected.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Where(b=>((BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead)).Name=="QA_KH_THEP"&&CadEngine.Center(b).Y>beamBottom).ToList();t.Recipe.TopBars=bars.Where(b=>CadEngine.Center(b).Y>mid).Select(b=>b.Handle.ToString()).ToList();t.Recipe.BottomBars=bars.Where(b=>CadEngine.Center(b).Y<=mid).Select(b=>b.Handle.ToString()).ToList();if((n!=2&&t.Recipe.TopBars.Count!=2)||t.Recipe.BottomBars.Count!=2)throw new InvalidOperationException("Không nhận đủ thép móng gạch "+n);
        }
        t=CadEngine.Capture(source,selected,t,Path.Combine(root,"brick"+n+"-source.dwg"));t.Recipe.GeometryRevision=3;t.Validate();return t;
    }
}
