using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using FoundationStrip;
using StructuralDetails.Native;
using StructuralDetails.Protocol;
using Exception=System.Exception;
public sealed class Release17Tests
{
    static string BlockName(BlockReference b,Transaction tx)=>((BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead)).Name;
    internal static List<Tuple<AnnotationTemplate,string>> CaptureAll(string root)
    {
        var file=Path.Combine(root,"annotation-source.dwg");if(!File.Exists(file))throw new Exception("Missing owned annotation source fixture");
        var result=new List<Tuple<AnnotationTemplate,string>>();using(var db=new Database(false,true)){
            db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);var chosen=new Dictionary<string,ObjectId>();
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
                foreach(var block in model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Where(b=>BlockName(b,tx)=="GC_MBKC")){
                    var attrs=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToList();string code=attrs.FirstOrDefault(a=>a.Tag=="TCK")?.TextString;
                    if(code!=null&&code.StartsWith("MB-"))if(!chosen.ContainsKey("strip"))chosen["strip"]=block.ObjectId;
                    if(code=="DM-CT")chosen["stair"]=block.ObjectId;if(code!=null&&code.StartsWith("DM-")&&!code.StartsWith("DM-CT"))if(!chosen.ContainsKey("beam"))chosen["beam"]=block.ObjectId;

                }
            }chosen["brick"]=chosen["pad"]=chosen["strip"];
            foreach(string group in new[]{"strip","beam","stair","brick","pad"}){var output=Path.Combine(root,"note-capture-"+group+".dwg");var spec=AnnotationCad.Capture(db,chosen[group],output,group,"Nhãn "+group+" · GC_MBKC");result.Add(Tuple.Create(spec,output));}
        }return result;
    }
    internal static void Run(string root,string app,Dictionary<string,FoundationStrip.Binding> bindings,List<string> passes)
    {
        foreach(double angle in new[]{0.0,Math.PI/2,.37})foreach(int side in new[]{-1,0,1}){
            var d=new V(Math.Cos(angle),Math.Sin(angle));var n=d.Normal();var a=new V(1000000.123,1200000.456);var f=new Footing{A=a,B=a+d*6000,Section=new FoundationStrip.Section{Side=side}};var point=a+d*3000+n*2200;var stroke=AnnotationExport.Leader(f,point,angle+Math.PI/2,150,0,520);if(Math.Abs((stroke.Item2-stroke.Item1).Unit().Cross(n))>1e-8||!Shapes.Polygon(f.Outline("base")).FillContains(new System.Windows.Point(stroke.Item1.X,stroke.Item1.Y)))throw new Exception("Leader direction/footprint failed for rotated eccentric member");var shift=new V(360000,470000);var moved=AnnotationExport.Leader(f,point+shift,angle+Math.PI/2,150,0,520,shift);if((moved.Item1-stroke.Item1-shift).Length>.001||(moved.Item2-stroke.Item2-shift).Length>.001)throw new Exception("Leader lost moved-plan origin");
        }
        var fixture=new Store(Path.Combine(root,"annotation-unit-"+Guid.NewGuid().ToString("N").Substring(0,6)));fixture.Create();var store=new AnnotationStore(fixture.Root);File.WriteAllText(Path.Combine(root,"annotation-warehouse.json"),StructuralDetails.Protocol.Json.Write(new{Root=store.Root}));var catalogFile=Path.Combine(store.Root,"catalog.json");string originalHash=Store.HashFile(catalogFile);var captured=CaptureAll(root);var published=store.Publish(captured,store.Read().Revision);if(published.Count!=5||published.Any(t=>t.BlockName!="GC_MBKC"))throw new Exception("Annotation capture changed block names/groups");
        var first=published[0];var rename=store.Resolve(first.Id);rename.Name="Móng băng · tên đã sửa";var changed=store.Publish(new[]{Tuple.Create(rename,store.InRoot(rename.Asset))},store.Read().Revision).Single();if(changed.Id!=first.Id||changed.Revision!=2||changed.AssetHash!=first.AssetHash||!File.Exists(store.InRoot(first.Asset)))throw new Exception("Rename changed asset/stable identity or overwrote revision");
        store.Retire(first.Id,true,store.Read().Revision);bool rejected=false;try{store.Resolve(first.Id);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Retired label still resolves");store.Retire(first.Id,false,store.Read().Revision);
        if(Store.HashFile(catalogFile)!=originalHash)throw new Exception("Annotation publication changed detail/QA catalog");
        passes.Add("PASS note warehouse independent immutable revisions, metadata-only rename keeps ID/asset, retirement/restore and integrity checks; detail catalog unchanged");
        var p=new Project{Bindings=bindings,SharedNaming=true};p.AnnotationSettings.Root=store.Root;p.AnnotationSettings.LibraryId=store.Read().LibraryId;
        var strip=new Footing{A=new V(320000.123456,440000.597246),B=new V(326277.363456,440000.597246),KeepEndpoints=true};p.Footings.Add(strip);
        p.Footings.Add(new Footing{A=new V(320000,450000),B=new V(324760,450000),BeamOnly=true,Section=Project.NewBeamPreset("D1"),KeepEndpoints=true});
        p.Footings.Add(new Footing{A=new V(320000,460000),B=new V(321630,460000),BeamOnly=true,Stair=true,Section=Project.NewBeamPreset("DT1"),KeepEndpoints=true});
        p.Footings.Add(new Footing{A=new V(320000,470000),B=new V(320000,474500),Brick=BrickProfile.Defaults()[0],KeepEndpoints=true});
        p.Footings.Add(new Footing{A=new V(320000,480000),B=new V(320866.0254,480500),PadOnly=true,Section=p.PadPreset.Copy()});p.Normalize();p.AddRepeatLabel(new[]{strip.Id},new V(323000,441500));
        string file=Path.Combine(root,"annotation-export.dwg");using(var db=new Database(true,true)){
            ObjectId blockLayer,leaderLayer;using(var tx=db.TransactionManager.StartTransaction()){var layers=(LayerTable)tx.GetObject(db.LayerTableId,OpenMode.ForWrite);var a=new LayerTableRecord{Name="NOTE_BLOCK_OUTPUT"};blockLayer=layers.Add(a);tx.AddNewlyCreatedDBObject(a,true);var b=new LayerTableRecord{Name="NOTE_LEADER_OUTPUT"};leaderLayer=layers.Add(b);tx.AddNewlyCreatedDBObject(b,true);tx.Commit();}
            using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,0,assets);tx.Commit();}
            List<AnnotationRequest> requests;var texts=new Dictionary<string,string>();using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                Cad.VerifyExisting(db,tx,p);if(p.Outputs.Any(o=>o.Role=="dimension"||o.Role.StartsWith("axis")))throw new Exception("Apply generated unwanted dimensions/axes");requests=AnnotationExport.ReadPositions(db,tx,p,p.Footings.Select(f=>f.Id));foreach(var o in p.Outputs.Where(o=>o.Role=="annotation"||o.Role=="annotation-repeat"))texts[o.Handle]=Cad.State(Cad.Resolve(db,tx,o.Handle),tx);
                if(!p.Outputs.Any(o=>o.Role=="centerline"&&p.Footings.Single(f=>f.Id==o.FootingId).Brick!=null))throw new Exception("Masonry centerline missing");
            }
            if(requests.Count!=6)throw new Exception("Primary/repeat label locations not all included");var exports=AnnotationExport.Export(db,p,requests,blockLayer,leaderLayer);
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                foreach(var pair in texts)if(Cad.State(Cad.Resolve(db,tx,pair.Key),tx)!=pair.Value)throw new Exception("One-way export changed original CAD text");
                var blocks=exports.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().ToList();var leaders=exports.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Polyline>().ToList();if(blocks.Count!=6||leaders.Count!=5||leaders.Any(l=>l.LayerId!=leaderLayer||Math.Abs(l.ConstantWidth-30)>.001))throw new Exception("Wrong separate leader count/layer/width");
                for(int i=0;i<blocks.Count;i++){var b=blocks[i];if(BlockName(b,tx)!="GC_MBKC"||b.LayerId!=blockLayer)throw new Exception("Block name/layer changed");var attrs=b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToDictionary(a=>a.Tag);var r=requests[i];if(attrs["TCK"].TextString!=r.Footing.Code||attrs["TD"].TextString!=AnnotationExport.SectionText(r.Footing)||attrs["CD"].TextString!=DetailData.RoundedLength(r.Footing.ReportedLength).ToString("0",CultureInfo.InvariantCulture))throw new Exception("TCK/TD/CD values do not match member data");
                    var display=attrs["TRINHBAY"];if(!display.HasFields||display.Position.DistanceTo(r.Position)>.001||!display.TextString.StartsWith(r.Footing.Code))throw new Exception("Own ATT FIELD linkage/display/position lost");if(r.Footing.Group=="beam"&&!display.TextString.Contains("22X30"))throw new Exception("Beam presentation lost section");if(r.Footing.Stair&&display.TextString!=r.Footing.Code)throw new Exception("Stair presentation unexpectedly appended section");
                    if(r.Footing.Group!="beam"){
                        int leaderIndex=requests.Take(i).Count(v=>v.Footing.Group!="beam");var leader=leaders[leaderIndex];var a=leader.GetPoint2dAt(0);var z=leader.GetPoint2dAt(1);var vector=new V(z.X-a.X,z.Y-a.Y);var textDirection=new V(Math.Cos(display.Rotation),Math.Sin(display.Rotation));if(Math.Abs(vector.Unit().Cross(textDirection))>1e-8)throw new Exception("Leader is not parallel to text");var outline=r.Footing.Outline("base");double normal=(new V(a.X,a.Y)-new V(display.Position.X,display.Position.Y)).Dot(textDirection.Normal());if(Math.Abs(normal+display.Height*.6)>.001)throw new Exception("Leader is not beside the text");if(vector.Length-Shapes.Outside(new V(a.X,a.Y),new V(z.X,z.Y),new List<V[]>{outline}).Sum(segment=>(segment.Item2-segment.Item1).Length)<1)throw new Exception("Leader does not cross its member footprint: "+r.Footing.Group);
                    }
                    var template=store.Latest().Single(t=>t.Group==r.Footing.Group);using(var source=new Database(false,true)){source.ReadDwgFile(store.InRoot(template.Asset),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);using(var st=source.TransactionManager.StartOpenCloseTransaction()){var original=(BlockReference)st.GetObject(AnnotationCad.Reference(source,st,template.BlockHandle),OpenMode.ForRead);foreach(ObjectId aid in original.AttributeCollection){var a=(AttributeReference)st.GetObject(aid,OpenMode.ForRead);var output=attrs[a.Tag];if(a.Layer!=output.Layer||a.Invisible!=output.Invisible||Math.Abs(a.Height-output.Height)>.001||((TextStyleTableRecord)st.GetObject(a.TextStyleId,OpenMode.ForRead)).Name!=((TextStyleTableRecord)tx.GetObject(output.TextStyleId,OpenMode.ForRead)).Name)throw new Exception("Internal ATT layer/style/visibility/height changed: "+a.Tag);if(a.Tag=="DK"||a.Tag=="CHITIET")if(a.TextString!=output.TextString)throw new Exception("Untargeted ATT changed: "+a.Tag);}}}
                }
            }
            // Compact visual specimen: real exported blocks/leaders plus the member outline.
            int pictureRequest=requests.FindIndex(r=>r.Footing.Id==strip.Id);int pictureLeader=requests.Count+requests.Take(pictureRequest).Count(r=>r.Footing.Group!="beam");var pictureIds=new[]{exports[pictureRequest],exports[pictureLeader]};using(var picture=db.Wblock(new ObjectIdCollection(pictureIds),Point3d.Origin)){
                using(var pt=picture.TransactionManager.StartTransaction()){var model=(BlockTableRecord)pt.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(picture),OpenMode.ForWrite);foreach(var role in new[]{"base","beam"}){var points=strip.Outline(role);for(int k=0;k<points.Length;k++){var a=points[k]+p.Origin;var z=points[(k+1)%points.Length]+p.Origin;var line=new Line(new Point3d(a.X,a.Y,0),new Point3d(z.X,z.Y,0));model.AppendEntity(line);pt.AddNewlyCreatedDBObject(line,true);}}pt.Commit();}picture.UpdateExt(true);picture.SaveAs(Path.Combine(root,"annotation-leader-preview.dwg"),DwgVersion.Current);
            }
            // Missing templates must fail before adding any visible objects.
            var invalid=Codec.Clone(p);invalid.AnnotationSettings.Templates["strip"]=new AnnotationPin{Id=Guid.NewGuid().ToString("N")};rejected=false;try{AnnotationExport.Export(db,invalid,requests,blockLayer,leaderLayer);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Unknown annotation template accepted");
            strip.Section.Width+=100;using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,p.Revision,assets);tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){if(exports.Any(id=>id.IsErased))throw new Exception("Apply removed independent exported annotations");var block=(BlockReference)tx.GetObject(exports[requests.FindIndex(r=>r.Footing.Id==strip.Id)],OpenMode.ForRead);var td=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Single(a=>a.Tag=="TD");if(td.TextString!="1200")throw new Exception("One-way annotations were unexpectedly updated");}
            using(var tx=db.TransactionManager.StartTransaction()){
                foreach(var output in p.Outputs.Where(o=>Cad.GeometryRole(o.Role))){var e=Cad.Resolve(db,tx,output.Handle);e.UpgradeOpen();e.ColorIndex=0;}tx.Commit();
            }
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                Cad.VerifyExisting(db,tx,p);var legacy=Codec.Clone(p);foreach(var o in legacy.Outputs)o.GeometrySignature=null;Cad.VerifyExisting(db,tx,legacy);
            }
            using(var tx=db.TransactionManager.StartTransaction()){
                var line=(Line)Cad.Resolve(db,tx,p.Outputs.First(o=>o.Role=="beam").Handle);line.UpgradeOpen();var originalEnd=line.EndPoint;line.EndPoint+=new Vector3d(1,0,0);bool blocked=false;try{Cad.VerifyExisting(db,tx,p);}catch(InvalidOperationException){blocked=true;}line.EndPoint=originalEnd;tx.Commit();if(!blocked)throw new Exception("ByBlock exception accepted a geometric edit");
            }
            using(var tx=db.TransactionManager.StartTransaction()){
                var line=new Line(Point3d.Origin,new Point3d(100,0,0));var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);model.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);line.ColorIndex=256;var background=Codec.Clone(p);background.Background.Add(new BackgroundLine{Handle=line.Handle.ToString(),Signature=Cad.Signature(line,tx)});line.ColorIndex=0;bool blocked=false;try{Cad.VerifyExisting(db,tx,background);}catch(InvalidOperationException){blocked=true;}if(!blocked)throw new Exception("ByBlock exception leaked to CAD background checking");
            }
            strip.Section.Width+=100;using(var tx=db.TransactionManager.StartTransaction())using(var assets=Library.Import(db,tx,bindings,app)){Cad.Apply(db,tx,p,p.Revision,assets);tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){Cad.VerifyExisting(db,tx,p);if(p.Outputs.Where(o=>Cad.GeometryRole(o.Role)).Any(o=>Cad.Resolve(db,tx,o.Handle).ColorIndex!=0))throw new Exception("Apply lost ByBlock colors on regenerated geometry");}
            db.SaveAs(file,DwgVersion.Current);
        }
        using(var db=new Database(false,true)){db.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartTransaction()){
            Cad.VerifyExisting(db,tx,Cad.Load(db,tx));var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var blocks=model.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Where(b=>BlockName(b,tx)=="GC_MBKC").ToList();if(blocks.Count!=6)throw new Exception("Annotation instances missing after reopen");foreach(var b in blocks){DetailCad.Evaluate(db,tx,new[]{b.ObjectId});var attrs=b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToDictionary(a=>a.Tag);if(!attrs["TRINHBAY"].TextString.StartsWith(attrs["TCK"].TextString))throw new Exception("FIELD references another annotation after reopen");}tx.Commit();}
        }
        File.WriteAllText(Path.Combine(root,"annotation-result.txt"),"PASS parallel adjacent leaders reach actual member footprint for horizontal/vertical/rotated members, 9 large-coordinate center/eccentric cases; 5 warehouse groups, 6 one-way blocks/repeat labels, own FIELD references, original text/layers/names retained, 5 separate width30 polylines, no member dimensions, masonry centerline, immutable revisions and CAD save/reopen");
        passes.Add("PASS one-way ATT annotations: 5 groups / 6 GC_MBKC blocks, same text positions, TCK/TD/CD and own FIELD links, distinct block/width30-polyline layers, original text retained, independent after Apply and save/reopen; no member dimensions and masonry centerline");
        passes.Add("PASS ByBlock formatting on managed block geometry: existing/new snapshot validation, regenerate changed section keeps ByBlock, save/reopen stays connected; geometric edit and background color edit still rejected");
    }
    [CommandMethod("FSMPUBLISHNOTES")]
    public void Publish()
    {
        string root=Environment.GetEnvironmentVariable("FSM_TEST_ROOT"),destination=Environment.GetEnvironmentVariable("FSM_NOTE_PUBLISH_ROOT");
        try{if(string.IsNullOrEmpty(root)||string.IsNullOrEmpty(destination)||Environment.GetEnvironmentVariable("FSM_NOTE_PUBLISH_ALLOWED")!="1"||!File.ReadAllText(Path.Combine(root,"annotation-result.txt")).StartsWith("PASS"))throw new Exception("Verified annotation test and explicit publish configuration required");
            var store=new AnnotationStore(destination);var entries=CaptureAll(root);var current=store.Latest();foreach(var pair in entries){var existing=current.FirstOrDefault(t=>t.Group==pair.Item1.Group&&t.BlockName==pair.Item1.BlockName);if(existing!=null)throw new Exception("Existing group template found; keep original warehouse entries and register/update through UI");}
            var published=store.Publish(entries,store.Read().Revision);File.WriteAllText(Path.Combine(root,"annotation-published.json"),StructuralDetails.Protocol.Json.Write(published));File.WriteAllText(Path.Combine(root,"annotation-publish-result.txt"),"PASS published five GC_MBKC annotation groups into independent annotations catalog; detail catalog unchanged");
        }catch(Exception ex){File.WriteAllText(Path.Combine(root,"annotation-publish-result.txt"),"FAIL "+ex);}
    }
    [CommandMethod("FSMNOTEQUICKTEST")]
    public void Quick()
    {
        string root=Environment.GetEnvironmentVariable("FSM_TEST_ROOT"),app=Environment.GetEnvironmentVariable("FSM_APP_ROOT");var passes=new List<string>();
        try{var options=Rainmaker.Library.Reader.LibraryReader.Open(app).Read().ListResources();var bindings=new Dictionary<string,FoundationStrip.Binding>();foreach(var role in Library.Specs){var r=options.First(v=>v.Key.Kind==role.Kind&&(role.Kind=="layers"?v.Name=="QA_KT_Dim":role.Kind=="dims"?v.Name=="DIM":v.Name=="QA_Arial"));bindings[role.Role]=new FoundationStrip.Binding{Id=r.Key.Id,SourceId=r.Key.SourceId,Kind=r.Key.Kind,Name=r.Name,Code=r.Code};}Release16Tests.Run(app,bindings,passes);Run(root,app,bindings,passes);File.WriteAllText(Path.Combine(root,"annotation-quick-result.txt"),string.Join("\n",passes));}
        catch(Exception ex){File.WriteAllText(Path.Combine(root,"annotation-quick-result.txt"),"FAIL "+ex);}
    }
}
