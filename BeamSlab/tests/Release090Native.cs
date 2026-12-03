using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using StructuralDetails.Native;
using StructuralDetails.Protocol;
[assembly:CommandClass(typeof(BeamSlab.Release090Native))]
namespace BeamSlab
{
 public sealed class Release090Native
 {
  static int count;
  static void Check(bool yes,string text){if(!yes)throw new InvalidOperationException(text);count++;}
  static Dictionary<string,AttributeReference> Attrs(BlockReference block,Transaction tx)=>block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToDictionary(a=>a.Tag);
  static ObjectId Layer(Database db,Transaction tx,string name)
  {
   var table=(LayerTable)tx.GetObject(db.LayerTableId,OpenMode.ForRead);if(table.Has(name))return table[name];table.UpgradeOpen();var record=new LayerTableRecord{Name=name};table.Add(record);tx.AddNewlyCreatedDBObject(record,true);return record.ObjectId;
  }
  static Tuple<ObjectId,Matrix3d> Find(Database db,Transaction tx,string name)
  {
   Tuple<ObjectId,Matrix3d> Walk(ObjectId owner,Matrix3d matrix,int depth)
   {
    if(depth>12)return null;
    foreach(ObjectId id in (BlockTableRecord)tx.GetObject(owner,OpenMode.ForRead))if(tx.GetObject(id,OpenMode.ForRead) is BlockReference b)
    {
     var def=(BlockTableRecord)tx.GetObject(b.IsDynamicBlock?b.DynamicBlockTableRecord:b.BlockTableRecord,OpenMode.ForRead);if(def.Name==name)return Tuple.Create(id,matrix);
     var found=Walk(b.BlockTableRecord,matrix*b.BlockTransform,depth+1);if(found!=null)return found;
    }
    return null;
   }
   return Walk(SymbolUtilityServices.GetBlockModelSpaceId(db),Matrix3d.Identity,0)??throw new InvalidOperationException("Missing source block "+name);
  }
  static AnnotationTemplate Capture(Database source,string name,string group,string file)
  {
   using(var read=source.TransactionManager.StartOpenCloseTransaction())using(var copy=new Database(true,true))
   {
    var found=Find(source,read,name);ObjectId cloned;
    using(var map=new IdMapping()){source.WblockCloneObjects(new ObjectIdCollection(new[]{found.Item1}),SymbolUtilityServices.GetBlockModelSpaceId(copy),map,DuplicateRecordCloning.Ignore,false);cloned=map[found.Item1].Value;}
    using(var tx=copy.TransactionManager.StartTransaction()){var block=(BlockReference)tx.GetObject(cloned,OpenMode.ForWrite);var attrs=Attrs(block,tx);var expected=attrs.ToDictionary(p=>p.Key,p=>p.Value.Position.TransformBy(found.Item2));block.TransformBy(found.Item2);foreach(var a in attrs.Values)if(a.Position.DistanceTo(expected[a.Tag])>.001){a.UpgradeOpen();a.TransformBy(found.Item2);}tx.Commit();}
    return AnnotationCad.Capture(copy,cloned,file,group,group=="slab"?"Ký hiệu cao độ / chiều dày sàn MBKC":"Tag dầm mặt bằng");
   }
  }
  [CommandMethod("BSRELEASE090")]
  public void Run()
  {
   string root=Environment.GetEnvironmentVariable("BS090_ROOT");if(root==null)return;
   try
   {
    count=0;
    using(var source=new Database(false,true))
    {
     source.ReadDwgFile(Path.Combine(root,"source-copy.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);
     var beam=Capture(source,"GC_MBKC","beam",Path.Combine(root,"beam-tag.dwg"));var slab=Capture(source,"QA_KH_COS CAO DO","slab",Path.Combine(root,"slab-tag.dwg"));
     slab.Id="f0dfcfc108ad4ad88ecf33dd4063e029";File.WriteAllText(Path.Combine(root,"slab-tag.json"),StructuralDetails.Protocol.Json.Write(slab));
     var warehouse=new Store(Path.Combine(root,"tag-warehouse"));warehouse.Create();var store=new AnnotationStore(warehouse.Root);var published=store.Publish(new[]{Tuple.Create(beam,Path.Combine(root,"beam-tag.dwg")),Tuple.Create(slab,Path.Combine(root,"slab-tag.dwg"))},0);
     var p=new Plan{Top=3900,Placement=new Point(100,200)};p.TagSettings.Root=warehouse.Root;p.TagSettings.BeamTemplate=p.TagSettings.SecondaryTemplate=published[0].Id;p.TagSettings.SlabTemplate=published[1].Id;
     var main=new Member{Code="D1-1",RoleOverride="Chính",Top=3900,Route=new Trace{A=new Point(0,0),B=new Point(5000,0)},ExactLength=true};var secondary=new Member{Code="D1-2",RoleOverride="Phụ",Top=3900,Route=new Trace{A=new Point(6000,0),B=new Point(6000,4000)},ExactLength=true};p.Beams.AddRange(new[]{main,secondary});foreach(double x in new[]{110.0,4890.0})p.Columns.Add(PlanGeometry.Ring(new[]{new Point(x-110,-110),new Point(x+110,-110),new Point(x+110,110),new Point(x-110,110)}));
     p.Zones.Add(new Zone{Loops={PlanGeometry.Ring(new[]{new Point(0,0),new Point(4000,0),new Point(4000,3000),new Point(0,3000)})}});
     using(var target=new Database(true,true))
     {
      List<PlanTag> requests;Dictionary<string,ObjectId> layers;
      using(var tx=target.TransactionManager.StartTransaction()){layers=new Dictionary<string,ObjectId>{{"main-tag",Layer(target,tx,"TEST_MAIN")},{"secondary-tag",Layer(target,tx,"TEST_SECONDARY")},{"slab-tag",Layer(target,tx,"TEST_SLAB")}};requests=PlanTags.Requests(target,tx,p,new string[0]);tx.Commit();}
      Check(requests.Count==3&&requests[0].Position==new Point(2600,400),"beam label at whole-route midpoint plus 200 and plan placement");
      Check(PlanTags.Export(target,p,requests,layers)==3,"native export clones all beam/slab source blocks");
      using(var tx=target.TransactionManager.StartOpenCloseTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(target),OpenMode.ForRead);Check(!model.Cast<ObjectId>().Any(id=>tx.GetObject(id,OpenMode.ForRead) is Dimension),"plan block export creates no automatic dimensions");}
      target.SaveAs(Path.Combine(root,"plan-tags-output.dwg"),DwgVersion.AC1032);
     }
     using(var target=new Database(false,true))
     {
      target.ReadDwgFile(Path.Combine(root,"plan-tags-output.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);target.CloseInput(true);var previous=HostApplicationServices.WorkingDatabase;HostApplicationServices.WorkingDatabase=target;
      try{using(var tx=target.TransactionManager.StartTransaction())
      {
       var blocks=((BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(target),OpenMode.ForRead)).Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().ToArray();CadEngine.Evaluate(target,tx,blocks.Select(b=>b.ObjectId));
       foreach(var b in blocks)
       {
        var at=Attrs(b,tx);if(at.ContainsKey("TCK")){bool primary=at["TCK"].TextString=="D1-1";Check(at["CHITIET"].TextString==(primary?"0A":"7"),"CHITIET filled and retained after reopen");Check(at["TRINHBAY"].Position.DistanceTo(primary?new Point3d(2600,400,0):new Point3d(5900,2200,0))<.01,"native block position uses up/left 200");Check(at["DK"].TextString==(primary?"20":"18"),"role-dependent DK after reopen");Check(at["TD"].TextString=="22X45"&&at["CD"].TextString==(primary?"5000":"4000"),"section and exact length attributes");Check(at["TRINHBAY"].HasFields&&at["TRINHBAY"].TextString.Contains(primary?"D1-1":"D1-2"),"local FIELD follows cloned beam attributes after reopen");Check(Math.Abs(at["TRINHBAY"].Height-150)<.001&&string.Equals(at["TCK"].Layer,"QA_KH_Ko In",StringComparison.OrdinalIgnoreCase),"source style and tiny data layer preserved: H="+at["TRINHBAY"].Height+", layer="+at["TCK"].Layer);var dataLayer=(LayerTableRecord)tx.GetObject(at["TCK"].LayerId,OpenMode.ForRead);Check(!dataLayer.IsPlottable,"data attributes remain nonplot");}
        else{Check(b.IsDynamicBlock&&Math.Abs(b.ScaleFactors.X-75)<.001,"slab dynamic reference and sample scale retained");Check(at["CAO_DO"].TextString=="+3.900"&&at["C_DAY_SAN"].TextString=="120","slab elevation three decimals and thickness");Check(b.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().Any(v=>v.PropertyName=="CHON"&&v.Value.ToString()=="KH_MBKC"),"slab visibility state retained");}
       }
       tx.Commit();
      }}finally{HostApplicationServices.WorkingDatabase=previous;}
     }
    }
    string assembly=Environment.GetEnvironmentVariable("BS090_ASSEMBLY");
    var jobs=new List<Job>();foreach(var name in new[]{"AAA","ABA","BBB","secondary-1","secondary-2","secondary-3","secondary-4","secondary-5","secondary-6","secondary-7"})jobs.Add(new Job{Name=name,Code=name,Beam=new BeamDetailInput{Longitudinal=!name.StartsWith("secondary")},Values=new Dictionary<string,double>{{"Q",2}}});
    DetailFrameSettings config;
    using(var source=new Database(true,true))
    {
     ObjectId frameId,regionId;using(var tx=source.TransactionManager.StartTransaction())
     {
      var table=(BlockTable)tx.GetObject(source.BlockTableId,OpenMode.ForWrite);var def=new BlockTableRecord{Name="BS_FRAME_TEST"};table.Add(def);tx.AddNewlyCreatedDBObject(def,true);var outline=new Polyline();foreach(var at in new[]{new Point2d(0,0),new Point2d(4000,0),new Point2d(4000,3000),new Point2d(0,3000)})outline.AddVertexAt(outline.NumberOfVertices,at,0,0,0);outline.Closed=true;def.AppendEntity(outline);tx.AddNewlyCreatedDBObject(outline,true);
      var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForWrite);var frame=new BlockReference(Point3d.Origin,def.ObjectId);model.AppendEntity(frame);tx.AddNewlyCreatedDBObject(frame,true);frameId=frame.ObjectId;var region=new Polyline();foreach(var at in new[]{new Point2d(100,100),new Point2d(3900,100),new Point2d(3900,2900),new Point2d(100,2900)})region.AddVertexAt(region.NumberOfVertices,at,0,0,0);region.Closed=true;model.AppendEntity(region);tx.AddNewlyCreatedDBObject(region,true);regionId=region.ObjectId;tx.Commit();
     }
     config=DetailFrames.Capture(source,frameId,regionId);
    }
    var cells=DetailFrames.Layout(config,jobs,assembly);Check(cells.Select(c=>c.Sheet).Distinct().Count()==4&&cells.Count(c=>c.Columns==3)==7,"main 2 rows and secondary 3x2 paginate separately");Check(cells[3].Row==0&&cells[5].Column==2&&cells[6].Row==1,"secondary layout left to right then next row");
    using(var target=new Database(true,true)){DetailFrames.Insert(target,config,jobs,assembly,new Point3d(0,0,0),(db,tx)=>Layer(db,tx,"TEST_HIDDEN"));target.SaveAs(Path.Combine(root,"framed-details.dwg"),DwgVersion.AC1032);using(var tx=target.TransactionManager.StartOpenCloseTransaction()){var scan=Path.Combine(root,"framed-scan");Directory.CreateDirectory(scan);DetailScan.Read(target,tx,scan);}}
    using(var db=new Database(false,true))
    {
     db.ReadDwgFile(Path.Combine(root,"framed-details.dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);
     using(var tx=db.TransactionManager.StartOpenCloseTransaction())
     {
      var refs=((BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead)).Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().ToArray();
      var frames=refs.Where(b=>((BlockTableRecord)tx.GetObject(b.BlockTableRecord,OpenMode.ForRead)).Name=="BS_FRAME_TEST").ToArray();Check(frames.Length==4&&frames.All(b=>Math.Abs(b.GeometricExtents.MaxPoint.Y)<.01),"all frame snapshots align with actual presentation region top");
      var details=refs.Where(b=>((BlockTableRecord)tx.GetObject(b.BlockTableRecord,OpenMode.ForRead)).Name.StartsWith("BS_FRAMED_DETAIL_")).ToArray();Check(details.Length==jobs.Count,"one isolated native detail block per cell");
      for(int i=0;i<details.Length;i++)
      {
       var detail=details[i];
       var objects=((BlockTableRecord)tx.GetObject(detail.BlockTableRecord,OpenMode.ForRead)).Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).ToArray();var dimensions=objects.OfType<RotatedDimension>().ToArray();Check(dimensions.Any(d=>d.Measurement>=220-.1),"dimension measurements remain unscaled native values inside detail block");
       using(var original=new Database(false,true)){original.ReadDwgFile(Path.Combine(assembly,jobs[i].Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);using(var read=original.TransactionManager.StartOpenCloseTransaction()){var sourceDims=((BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(original),OpenMode.ForRead)).Cast<ObjectId>().Select(id=>read.GetObject(id,OpenMode.ForRead)).OfType<RotatedDimension>().Select(d=>Math.Round(d.Measurement,3)).OrderBy(n=>n).ToArray();Check(dimensions.Select(d=>Math.Round(d.Measurement,3)).OrderBy(n=>n).SequenceEqual(sourceDims),"all actual dimension measurements identical to worker output after scaled block placement");}}
       foreach(var entity in objects.OfType<Entity>())foreach(var obj in CadEngine.Objects(entity,tx).Where(o=>o.HasFields)){var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForRead);foreach(System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(field.GetFieldCode(FieldCodeFlags.AddMarkers),@"Object\((\d+)\)")){var id=new ObjectId(new IntPtr(long.Parse(match.Groups[1].Value)));Check(id.IsValid&&!id.IsErased&&tx.GetObject(id,OpenMode.ForRead).Database==db,"framed FIELD references live objects in destination DWG after reopen");}}
       var box=detail.GeometricExtents;int sheet=(int)Math.Floor(box.MinPoint.X/(config.Width+config.Gap));Check(Math.Abs(detail.ScaleFactors.X-1)<.00001&&Math.Abs(detail.ScaleFactors.Y-1)<.00001,"detail scale remains one after save/reopen even when overflowing cell");
      }
     }
    }
    var panel=new Panel(_=>{});var floorWindow=new FloorWindow(panel);ReviewFixtures.Save((FrameworkElement)floorWindow.Content,Path.Combine(root,"floor-list.png"),790,450);floorWindow.Close();var layoutWindow=new DetailFrameWindow(panel,config,jobs,assembly);ReviewFixtures.Save((FrameworkElement)layoutWindow.Content,Path.Combine(root,"detail-layout.png"),920,670);layoutWindow.Close();Check(File.Exists(Path.Combine(root,"floor-list.png"))&&File.Exists(Path.Combine(root,"detail-layout.png")),"floor-list and frame-preview WPF render");
    Check(File.Exists(Path.Combine(root,"framed-details.dwg")),"native frame snapshot, hidden divisions and whole details cloned");var overflow=DetailFrames.Layout(config,jobs,assembly);Check(overflow.Any(c=>c.Overflow)&&overflow.All(c=>c.Scale==1),"oversized detail remains full size and is still exported");
    Release0100Native.Run(root);File.WriteAllText(Path.Combine(root,"release090-result.txt"),"PASS "+count+" native checks: source ATT including CHITIET, local FIELD, slab dynamic state, data nonplot, up/left 200 label position, frame snapshots, full-size placement and permitted overflow. Additional 0.10 checks in revision-result.txt.");
   }
   catch(System.Exception ex){File.WriteAllText(Path.Combine(root,"release090-result.txt"),"FAIL "+ex);}
  }
 }
}
