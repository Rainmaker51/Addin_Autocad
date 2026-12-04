using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace StructuralDetails.Native
{
 internal static partial class CadEngine
 {
  sealed class BeamPartCopy
  {
   internal List<Entity> Entities=new List<Entity>();
   internal Dictionary<ObjectId,ObjectId> Map=new Dictionary<ObjectId,ObjectId>();
   internal Dictionary<string,Entity> Objects=new Dictionary<string,Entity>();
  }
  internal static Extents3d BeamVisibleBounds(Entity entity,Transaction tx)
  {
   if(!(entity is BlockReference block))return entity.GeometricExtents;
   var boxes=new List<Extents3d>();
   foreach(var att in Attributes(block,tx).Values.Where(a=>a.Visible&&!a.Invisible))boxes.Add(att.GeometricExtents);
   var definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);
   foreach(ObjectId id in definition)if(tx.GetObject(id,OpenMode.ForRead) is Entity child&&child.Visible&&!(child is AttributeDefinition))
   {var box=child.GeometricExtents;box.TransformBy(block.BlockTransform);boxes.Add(box);}
   if(boxes.Count==0)return block.GeometricExtents;var bounds=boxes[0];foreach(var box in boxes.Skip(1))bounds.AddExtents(box);return bounds;
  }
  static BeamPartCopy CopyBeamPart(Database db,Transaction tx,BlockTableRecord model,BeamNativePart part,Func<Point3d,Point3d> point)
  {
   var result=new BeamPartCopy();var originals=part.Handles.Select(h=>Resolve(db,tx,h)??throw new InvalidOperationException("Mất đối tượng mẫu #"+h)).ToArray();
   if(part.Role=="cut")
   {
    foreach(var source in originals.Cast<BlockReference>())
    {
     // Fresh dynamic instances keep their own evaluation graph. Deep-cloning then erasing
     // the source instance can leave orphaned grip/evaluation links in AutoCAD 2021.
     var block=new BlockReference(source.Position,source.IsDynamicBlock?source.DynamicBlockTableRecord:source.BlockTableRecord){ScaleFactors=source.ScaleFactors,Rotation=source.Rotation,Normal=source.Normal};block.SetPropertiesFrom(source);model.AppendEntity(block);tx.AddNewlyCreatedDBObject(block,true);
     if(source.IsDynamicBlock)foreach(DynamicBlockReferenceProperty p in block.DynamicBlockReferencePropertyCollection){var old=source.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>().FirstOrDefault(v=>v.PropertyName==p.PropertyName);if(!p.ReadOnly&&p.PropertyName!="Origin"&&old!=null)p.Value=old.Value;}
     foreach(ObjectId aid in source.AttributeCollection){var a=(AttributeReference)tx.GetObject(aid,OpenMode.ForRead);var clone=(AttributeReference)a.Clone();block.AttributeCollection.AppendAttribute(clone);tx.AddNewlyCreatedDBObject(clone,true);result.Map[aid]=clone.ObjectId;}
     result.Map[source.ObjectId]=block.ObjectId;Move(block,tx,point,true);result.Entities.Add(block);
    }
    return result;
   }
   using(var mapping=new IdMapping())
   {
    db.DeepCloneObjects(new ObjectIdCollection(originals.Select(e=>e.ObjectId).ToArray()),model.ObjectId,mapping,false);
    foreach(IdPair pair in mapping)if(pair.IsCloned)result.Map[pair.Key]=pair.Value;
   }
   foreach(var original in originals)
   {
    var clone=(Entity)tx.GetObject(result.Map[original.ObjectId],OpenMode.ForWrite);
    if(part.Objects.Any(p=>p.Key.StartsWith("break-")&&p.Value==original.Handle.ToString())){var c=Center(original);var end=Math.Abs(c.X-part.X1)<Math.Abs(c.X-part.X2)?part.X1:part.X2;var anchor=new Point3d(end,c.Y,c.Z);Translate(clone,tx,point(anchor)-anchor);}else Move(clone,tx,point,false);result.Entities.Add(clone);
   }
   foreach(var named in part.Objects){var original=Resolve(db,tx,named.Value);if(original!=null&&result.Map.TryGetValue(original.ObjectId,out var id))result.Objects[named.Key]=(Entity)tx.GetObject(id,OpenMode.ForRead);}
   return result;
  }
  static void RemapBeamFields(Transaction tx,BeamPartCopy copy,Dictionary<ObjectId,ObjectId> shared)
  {
   foreach(var obj in copy.Entities.SelectMany(e=>Objects(e,tx)).Where(o=>o.HasFields))
   {
    var f=(Field)tx.GetObject(obj.GetField(),OpenMode.ForWrite);
    f.SetFieldCode(Regex.Replace(f.GetFieldCode(FieldCodeFlags.AddMarkers),@"Object\((\d+)\)",m=>
    {
     var old=new ObjectId(new IntPtr(long.Parse(m.Groups[1].Value)));ObjectId next;
     if(!copy.Map.TryGetValue(old,out next)&&!shared.TryGetValue(old,out next))return m.Value;
     return "Object("+next.OldIdPtr.ToInt64()+")";
    }));
   }
  }
  static void BeamRecord(DBObject owner,Database db,Transaction tx,string name,object data)
  {
   if(!owner.IsWriteEnabled)owner.UpgradeOpen();if(owner.ExtensionDictionary.IsNull)owner.CreateExtensionDictionary();
   var dictionary=(DBDictionary)tx.GetObject(owner.ExtensionDictionary,OpenMode.ForWrite);
   var record=new Xrecord();dictionary.SetAt(name,record);tx.AddNewlyCreatedDBObject(record,true);
   using(var buffer=new ResultBuffer()){var json=Protocol.Json.Write(data);for(int i=0;i<json.Length;i+=120)buffer.Add(new TypedValue(1,json.Substring(i,Math.Min(120,json.Length-i))));record.Data=buffer;}
  }
  static void GenerateBeamAssembly(Job job,string output)
  {
   job.Template.Validate();job.Beam.Validate();if(Store.HashFile(job.Asset)!=job.AssetHash)throw new InvalidOperationException("DWG mẫu không đúng hash kho.");
   var v=new Dictionary<string,double>(job.Template.Source);foreach(var item in job.Values)v[item.Key]=item.Value;
   if(v.Values.Any(n=>double.IsNaN(n)||double.IsInfinity(n))||Math.Abs(v["B"]-220)>.01||v["H"]<job.Template.MinH||v["H"]>=job.Template.MaxH||v["DK"]<=0||v["S"]!=1)throw new InvalidOperationException("Thông số vượt phạm vi mẫu dầm chính b220.");
   if(job.Beam.Spans.Any(s=>Math.Abs(s.H-v["H"])>.01||Math.Abs(s.Level-v["LEVEL"])>.01))throw new InvalidOperationException("H/cốt nhịp phải khớp thông số toàn dầm.");
   var layout=BeamAssemblyLayout.Create(job.Beam,v["DK"]);var recipe=job.Template.Recipe.BeamAssembly;
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(job.Asset,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);var previous=HostApplicationServices.WorkingDatabase;
    string stage="mở mẫu";
    try
    {
     HostApplicationServices.WorkingDatabase=db;
     using(var tx=db.TransactionManager.StartTransaction())
     {
      var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var originals=model.Cast<ObjectId>().ToArray();
      var title=(BlockReference)Resolve(db,tx,job.Template.Recipe.Title);var master=Attributes(title,tx);
      foreach(var item in new Dictionary<string,string>{{"TCK",job.Code},{"DK",v["DK"].ToString("0.###",CultureInfo.InvariantCulture)},{"SL",v["Q"].ToString("0",CultureInfo.InvariantCulture)},{"COS",(v["LEVEL"]/1000).ToString("+0.000;-0.000;0.000",CultureInfo.InvariantCulture)},{"CD",BeamMeasures.DisplayLength(layout.End-layout.Start).ToString("0",CultureInfo.InvariantCulture)}})if(master.TryGetValue(item.Key,out var a))Value(a,item.Value);
      var copies=new List<BeamPartCopy>();var shared=new Dictionary<ObjectId,ObjectId>();
      BeamNativePart Part(string role)=>recipe.Parts.First(p=>p.Role==role);
      double Y(double y,double top,double oldHeight,double scale=1,double fixedTopDepth=0)
      {
       double c=25*scale,upper=Math.Max(c,fixedTopDepth),depth=top-y,old=oldHeight*scale,next=v["H"]*scale;
       if(next<=upper+c)throw new InvalidOperationException("H quá nhỏ để giữ nguyên tai sàn/lớp bảo vệ của mẫu.");
       if(depth<=upper)return y;if(depth>=old-c)return y-(next-old);
       return top-upper-(depth-upper)*(next-upper-c)/(old-upper-c);
      }
      double X(double x,double a,double b,double nextA,double nextB)=>Math.Abs(b-a)<.001?x-a+nextA:nextA+(x-a)*(nextB-nextA)/(b-a);
      BeamPartCopy Copy(BeamNativePart p,Func<Point3d,Point3d> map){var c=CopyBeamPart(db,tx,model,p,map);copies.Add(c);return c;}
      stage="thân dầm";var bodyPart=Part("body");var body=Copy(bodyPart,p=>new Point3d(X(p.X,bodyPart.X1,bodyPart.X2,recipe.FirstAxis+layout.Start,recipe.FirstAxis+layout.End),Y(p.Y,recipe.Top,recipe.Height),p.Z));
      foreach(var original in bodyPart.Handles.Select(h=>Resolve(db,tx,h)).OfType<RotatedDimension>().Where(d=>Math.Abs(Math.Sin(d.Rotation))>.9&&d.DimLinePoint.X>bodyPart.X2))
      {var dim=(RotatedDimension)tx.GetObject(body.Map[original.ObjectId],OpenMode.ForWrite);dim.DimLinePoint=new Point3d(recipe.FirstAxis+layout.End+(original.DimLinePoint.X-bodyPart.X2)+100,dim.DimLinePoint.Y,dim.DimLinePoint.Z);dim.UsingDefaultTextPosition=true;dim.RecomputeDimensionBlock(true);}
      stage="thép chủ";var mainPart=Part("main");var main=Copy(mainPart,p=>new Point3d(X(p.X,mainPart.X1,mainPart.X2,recipe.FirstAxis+layout.Start+25,recipe.FirstAxis+layout.End-25),Y(p.Y,recipe.Top,recipe.Height),p.Z));
      foreach(var pair in main.Map)shared[pair.Key]=pair.Value;
      var topTag=(BlockReference)main.Objects["top-tag"];var bottomTag=(BlockReference)main.Objects["bottom-tag"];
      Value(Attributes(topTag,tx)["SH"],"2");Value(Attributes(bottomTag,tx)["SH"],"1");
      Bind(Attributes(bottomTag,tx)["L1"],Ref(main.Objects["bottom-line"],"Length"));

      var barTags=new Dictionary<int,BlockReference>();var reinforcementTags=new List<BlockReference>();
      stage="gia cường";foreach(var run in layout.Bars)
      {
       var p=Part(run.LeftHook||run.RightHook?"reinforcement-hook":"reinforcement-straight");
       // End-break orientation belongs to the physical bar end, independent of which hook prototype is reused.
       var clean=Protocol.Json.Copy(p);var breaks=clean.Objects.Where(o=>o.Key.StartsWith("break-")).ToArray();
       foreach(var item in breaks){clean.Handles.Remove(item.Value);clean.Objects.Remove(item.Key);}
       var copy=Copy(clean,point=>new Point3d(X(point.X,p.X1,p.X2,recipe.FirstAxis+run.Start,recipe.FirstAxis+run.End),Y(point.Y,recipe.Top,recipe.Height),point.Z));
       foreach(bool left in new[]{true,false})
       {
        if(left?run.LeftHook:run.RightHook)continue;
        var candidatesBreak=recipe.Parts.Where(r=>r.Role.StartsWith("reinforcement-")).SelectMany(r=>r.Objects.Where(o=>o.Key.StartsWith("break-")).Select(o=>new{Part=r,Entity=Resolve(db,tx,o.Value)})).Where(o=>o.Entity!=null).ToArray();
        var sampleBreak=candidatesBreak.FirstOrDefault(o=>(Math.Abs(Center(o.Entity).X-o.Part.X1)<Math.Abs(Center(o.Entity).X-o.Part.X2))==left)??throw new InvalidOperationException("Mẫu thiếu nét ngắt ở đầu "+(left?"trái":"phải")+" thanh gia cường.");
        double sourceEnd=left?sampleBreak.Part.X1:sampleBreak.Part.X2,targetEnd=recipe.FirstAxis+(left?run.Start:run.End);
        var small=new BeamNativePart{Handles=new List<string>{sampleBreak.Entity.Handle.ToString()}};
        Copy(small,point=>new Point3d(point.X+targetEnd-sourceEnd,point.Y,point.Z));
       }
       var tag=(BlockReference)copy.Objects["tag"];var at=Attributes(tag,tx);Value(at["SH"],run.Mark.ToString());Value(at["HD"],run.LeftHook&&run.RightHook?"1":run.LeftHook||run.RightHook?"3":"2");
       if(!barTags.ContainsKey(run.Mark))barTags[run.Mark]=tag;reinforcementTags.Add(tag);
       // All FIELD targets of this copied group are repaired together below.
       if(run.LeftHook||run.RightHook)
       {
        foreach(bool left in new[]{true,false})
        {
         if(left?!run.LeftHook:!run.RightHook)continue;
         string handle=mainPart.Objects[left?"left-hook":"right-hook"];var hook=Resolve(db,tx,handle);double sourceX=hook is Line l?l.StartPoint.X:Center(hook).X;
         var hookPart=new BeamNativePart{Handles=new List<string>{handle}};
         var h=Copy(hookPart,point=>new Point3d(recipe.FirstAxis+(left?run.Start:run.End)+(point.X-sourceX),Y(point.Y,recipe.Top,recipe.Height),point.Z));
         if(p.Objects.TryGetValue("hook",out string sourceHook))copy.Map[Resolve(db,tx,sourceHook).ObjectId]=h.Entities[0].ObjectId;
         Bind(at[run.LeftHook&&run.RightHook?(left?"L2":"L3"):"L2"],Ref(h.Entities[0],"Length"));
        }
       }
       if(!run.LeftHook&&!run.RightHook&&at.TryGetValue("L2",out var l2))Value(l2,"");if(!(run.LeftHook&&run.RightHook)&&at.TryGetValue("L3",out var l3))Value(l3,"");
       Bind(at["L1"],Ref(copy.Objects["line"],"Length"));
      }
      // The main bar is continuous: slide the complete source callout along it into a free caption slot.
      // Its vertical leader geometry stays unchanged and its tip remains on the same straight main bar.
      double caption=Attributes(topTag,tx)["SH"].Position.X,arrow=Arrow(topTag).X;
      var candidates=layout.Zones.Where(z=>z.Spacing==200).Select(z=>(z.Start+z.End)/2).Concat(new[]{.15,.25,.5,.75,.85}.Select(f=>layout.Start+(layout.End-layout.Start)*f)).Select(x=>recipe.FirstAxis+x).Where(x=>arrow+x-caption>=recipe.FirstAxis+layout.Start+25&&arrow+x-caption<=recipe.FirstAxis+layout.End-25).ToArray();
      if(candidates.Length>0){double slot=candidates.OrderByDescending(x=>reinforcementTags.Select(b=>Math.Abs(Attributes(b,tx)["SH"].Position.X-x)).DefaultIfEmpty(0).Min()).First();Translate(topTag,tx,new Vector3d(slot-caption,0,0));}
      stage="gối/trục";var support=Part("support");double sourceAxis=(support.X1+support.X2)/2;
      for(int i=0;i<layout.Axes.Count;i++)
      {
       double axis=recipe.FirstAxis+layout.Axes[i],half=layout.Supports[i]/2,center=axis+layout.SupportOffsets[i];
       var selected=support;
       if(layout.SupportKinds[i]==BeamSupportKind.Beam){selected=Protocol.Json.Copy(support);selected.Handles=selected.Handles.Where(h=>h==support.Objects["axis"]||Resolve(db,tx,h) is Dimension).ToList();}
       var copy=Copy(selected,p=>new Point3d(Math.Abs(p.X-sourceAxis)<.01?axis:p.X<sourceAxis?center-half+(p.X-support.X1):center+half+(p.X-support.X2),Y(p.Y,recipe.Top,recipe.Height),p.Z));
       var tag=(BlockReference)copy.Objects["axis"];string label=i==0?job.Beam.Spans[0].LeftAxis:job.Beam.Spans[i-1].RightAxis;
       if(string.IsNullOrWhiteSpace(label)){tag.UpgradeOpen();tag.Erase();copy.Entities.Remove(tag);copy.Objects.Remove("axis");}else Value(Attributes(tag,tx)["TRUC"],label);
      }
      void Dimension(string role,double a,double b)
      {
       var p=Part(role);Copy(p,point=>new Point3d(X(point.X,p.X1,p.X2,recipe.FirstAxis+a,recipe.FirstAxis+b),Y(point.Y,recipe.Top,recipe.Height),point.Z));
      }
      for(int i=0;i<layout.Axes.Count-1;i++)Dimension("span-dim",layout.Axes[i],layout.Axes[i+1]);
      Dimension("end-dim",layout.Start,0);Dimension("end-dim",layout.Axes.Last(),layout.End);
      Dimension("total-dim",layout.Start,layout.End);
      stage="đai";foreach(var zone in layout.Zones)
      {
       var p=Part("tie");var copy=Copy(p,point=>new Point3d(X(point.X,p.X1,p.X2,recipe.FirstAxis+zone.Start,recipe.FirstAxis+zone.End),point.Y,point.Z));
       var attrs=Attributes((BlockReference)copy.Objects["tag"],tx);Value(attrs["KCTHEPDAI"],zone.Spacing.ToString("0"));
       Bind(attrs["SL"],"%<\\AcExpr ("+Ref(copy.Objects["dim"],"Measurement")+"/"+Ref(attrs["KCTHEPDAI"],"TextString")+") \\f \"%lu2%pr0\">%");
       // Center all visible annotation geometry, not the insertion point of the source block.
       // Alignment is applied after FIELD evaluation, when the displayed quantity has its final width.
      }
      double sectionX=recipe.FirstAxis+1000;
      double sectionPitch=recipe.Parts.Where(p=>p.Role.StartsWith("section-")).Select(p=>p.Handles.Select(h=>Resolve(db,tx,h)).Where(e=>e!=null).Select(e=>BeamVisibleBounds(e,tx)).ToArray()).Max(es=>es.Max(e=>e.MaxPoint.X)-es.Min(e=>e.MinPoint.X))+350;
      stage="mặt cắt";foreach(var section in layout.Sections)
      {
       stage="mặt cắt "+section.Number+" / gia cường "+section.Mark;var p=Part(section.Mark==0?"section-plain":"section-reinforced");double oldHeight=(p.Top-p.Bottom)/recipe.Height;
       var copy=Copy(p,point=>new Point3d(point.X-(p.X1+p.X2)/2+sectionX,Y(point.Y,p.Top,recipe.Height,oldHeight,p.FixedTopDepth),point.Z));
       var label=(DBText)copy.Objects["label"];label.UpgradeOpen();label.TextString=section.Number+"-"+section.Number;
       var sourceTags=p.Handles.Select(h=>Resolve(db,tx,h)).OfType<BlockReference>().Where(b=>BeamBlockName(b,tx)=="DH_TAGTHEP2");
       foreach(var sourceTag in sourceTags)
       {
        var sourceAttrs=Attributes(sourceTag,tx);var tag=(BlockReference)tx.GetObject(copy.Map[sourceTag.ObjectId],OpenMode.ForRead);var at=Attributes(tag,tx);
        string mark=sourceAttrs["SH"].TextString;stage="mặt cắt "+section.Number+" / gia cường "+section.Mark+" / tag nguồn "+mark;
        if(mark=="D"){if(at.TryGetValue("THEP",out var text))Value(text,"%%C"+v["STIRRUP"].ToString("0")+"A"+section.Spacing.ToString("0"));continue;}
        var actual=mark=="1"?bottomTag:mark=="2"?topTag:barTags[section.Mark];var actualAttrs=Attributes(actual,tx);
        Bind(at["SH"],Ref(actualAttrs["SH"],"TextString"));
        if(at.TryGetValue("THEP",out var steel))Bind(steel,Ref(actualAttrs["SL"],"TextString")+"%%C"+Ref(actualAttrs["DK"],"TextString"));
       }
       foreach(var dot in copy.Entities.OfType<BlockReference>().Where(b=>BeamBlockName(b,tx)=="QA_KH_THEP"))
       {dot.UpgradeOpen();dot.TransformBy(Matrix3d.Scaling(v["DK"]/job.Template.Source["DK"],dot.Position));}
       foreach(double station in section.Stations)
       {
        var cutPart=Part("cut");var cut=Copy(cutPart,point=>new Point3d(point.X-cutPart.X1+recipe.FirstAxis+station,Y(point.Y,recipe.Top,recipe.Height),point.Z));
        foreach(var tag in cut.Entities.OfType<BlockReference>())foreach(var a in Attributes(tag,tx).Values)Value(a,section.Number.ToString());
       }
       sectionX+=sectionPitch;
      }
      stage="liên kết FIELD";foreach(var copy in copies)RemapBeamFields(tx,copy,shared);
      // Rebind common inputs explicitly; no cloned group may keep a reference to an erased sample.
      foreach(var copy in copies)foreach(var block in copy.Entities.OfType<BlockReference>())
      {
       var at=Attributes(block,tx);
       if(at.TryGetValue("CK",out var ck))Bind(ck,Ref(master["TCK"],"TextString"));
       if(at.TryGetValue("SLCK",out var quantity))Bind(quantity,Ref(master["SL"],"TextString"));
       if(at.TryGetValue("DK",out var dk)&&at.TryGetValue("SH",out var mark)&&mark.TextString!="D")Bind(dk,Ref(master["DK"],"TextString"));
       if(at.TryGetValue("COS_CD",out var level))Bind(level,Ref(master["COS"],"TextString"));
      }
      foreach(var id in originals.Where(id=>id!=title.ObjectId))tx.GetObject(id,OpenMode.ForWrite).Erase();
      var ids=model.Cast<ObjectId>().Where(id=>!id.IsErased).ToArray();Evaluate(db,tx,ids);
      foreach(var copy in copies.Where(c=>c.Objects.ContainsKey("dim")&&c.Objects.ContainsKey("tag")))
      {var tag=copy.Objects["tag"] as BlockReference;var dim=copy.Objects["dim"] as RotatedDimension;if(tag==null||dim==null)continue;var box=BeamVisibleBounds(tag,tx);Translate(tag,tx,new Vector3d((dim.XLine1Point.X+dim.XLine2Point.X-box.MinPoint.X-box.MaxPoint.X)/2,0,0));}
      BeamRecord(title,db,tx,"BEAM_DETAIL_INPUT",job.Beam);BeamRecord(title,db,tx,"BEAM_ASSEMBLY_LAYOUT",layout);tx.Commit();
     }
     db.SaveAs(output,DwgVersion.AC1032);
    }
    catch(Exception ex){throw new InvalidOperationException("Lỗi cụm mẫu dầm tại "+stage+": "+ex.Message,ex);}
    finally{HostApplicationServices.WorkingDatabase=previous;}
   }
  }
 }
}
