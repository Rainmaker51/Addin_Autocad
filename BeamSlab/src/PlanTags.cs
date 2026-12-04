using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Native;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 internal sealed class PlanTag
 {
  internal string Template,Layer,Owner;internal Point Position;internal double Angle;internal bool HideLevel;
  internal Dictionary<string,string> Values=new Dictionary<string,string>();
 }
 internal static class PlanTags
 {
  static string N(double n)=>n.ToString("0.###",CultureInfo.InvariantCulture);
  internal static string DetailCode(Plan plan,string group)
  {
   var member=plan.Beams.First(b=>b.Group==group);plan.DetailSettings.Overrides.TryGetValue(group,out var settings);
   if(BeamRoles.Role(plan,member)=="Phụ")
   {var section=BeamSection.Read(plan,group).OrderByDescending(s=>s.Coverage).FirstOrDefault();return (settings?.Form??(section==null?7:BeamExportData.Form(section))).ToString(CultureInfo.InvariantCulture);}
   var input=BeamExportData.Main(plan,group,220);return "0"+(input.LeftCantilever>0?"C":"")+string.Concat(input.Spans.Select(s=>s.Through?"B":"A"))+(input.RightCantilever>0?"C":"");
  }
  internal static List<List<Zone>> SlabGroups(Plan plan)
  {
   bool Adjacent(Zone a,Zone b)
   {
    foreach(var x in a.Loops.SelectMany(l=>l))foreach(var y in b.Loops.SelectMany(l=>l))
    {
     if(x.IsArc||y.IsArc)continue;var d=(x.B-x.A)/x.Length;if(Math.Abs(Vector.CrossProduct(d,(y.B-y.A)/y.Length))>.001)continue;
     double gap=Math.Abs(Vector.CrossProduct(y.A-x.A,d));if(gap>plan.Beams.Select(m=>m.Width).DefaultIfEmpty(220).Max()+.1)continue;
     double y1=Vector.Multiply(y.A-x.A,d),y2=Vector.Multiply(y.B-x.A,d),lo=Math.Max(0,Math.Min(y1,y2)),hi=Math.Min(x.Length,Math.Max(y1,y2));if(hi-lo<1)continue;
     var point=x.A+d*((lo+hi)/2);var normal=new Vector(-d.Y,d.X);var center=point+normal*(Vector.CrossProduct(d,y.A-x.A)/2);
     if(gap<.1||plan.Beams.Any(m=>PlanGeometry.InBeam(m,center)))return true;
    }
    return false;
   }
   var left=plan.Zones.Where(z=>z.Kind!=ZoneKind.Opening).ToList();var result=new List<List<Zone>>();
   while(left.Count>0){var group=new List<Zone>{left[0]};left.RemoveAt(0);for(int i=0;i<group.Count;i++)foreach(var z in left.ToArray())if(Math.Abs((z.Top??plan.Top)-(group[i].Top??plan.Top))<.01&&Adjacent(group[i],z)){left.Remove(z);group.Add(z);}result.Add(group);}return result;
  }
  internal static List<PlanTag> Requests(Database db,Transaction tx,Plan plan,IEnumerable<string> selection)
  {
   var selected=new HashSet<string>(selection);var result=new List<PlanTag>();var origin=plan.Placement-new Point();
   foreach(var group in BeamRoles.Ordered(plan))
   {
    if(selected.Count>0&&!group.Any(b=>selected.Contains(b.Id)))continue;var b=group.First();bool main=BeamRoles.Role(plan,b)=="Chính";
    double angle=Math.Atan2(b.Route.B.Y-b.Route.A.Y,b.Route.B.X-b.Route.A.X);while(angle>Math.PI/2+.000001)angle-=Math.PI;while(angle<=-Math.PI/2)angle+=Math.PI;
    var positions=new List<Tuple<string,Point>>{Tuple.Create(group.Key,plan.Labels.TryGetValue(group.Key,out var pos)?BeamClassification.LabelPosition(plan,group.Key,pos):BeamClassification.LabelPoint(plan,group.Key))};positions.AddRange(plan.ExtraLabels.Where(l=>l.Owner==group.Key).Select(l=>Tuple.Create(l.Id,l.Position)));
    foreach(var at in positions)
    {
     var link=plan.Annotations.FirstOrDefault(a=>a.Key==at.Item1&&a.Kind=="label");Point position=at.Item2+origin;
     if(link!=null){var id=Drawing.Resolve(db,link.Handle);if(!id.IsNull&&tx.GetObject(id,OpenMode.ForRead) is DBText text)position=Drawing.XY(text.Position);}
     if(at.Item1==group.Key)position=BeamClassification.LabelPosition(plan,group.Key,position-origin)+origin;
     plan.DetailSettings.Overrides.TryGetValue(group.Key,out var settings);
     result.Add(new PlanTag{Owner=group.Key,Template=main?plan.TagSettings.BeamTemplate:plan.TagSettings.SecondaryTemplate,Layer=main?"main-tag":"secondary-tag",Position=position,Angle=angle,Values=new Dictionary<string,string>{{"TCK",b.Code},{"TD",N(b.Width/10)+"X"+N(b.Depth/10)},{"CD",N(BeamMeasures.DisplayLength(BeamConnections.Length(plan,group)))},{"DK",N(b.Diameter??settings?.Diameter??(main?20:18))},{"CHITIET",DetailCode(plan,group.Key)}}});
    }
   }
   foreach(var connected in SlabGroups(plan))
   {
    if(selected.Count>0&&!connected.Any(z=>selected.Contains(z.Id)))continue;bool first=true;
    foreach(var depth in connected.GroupBy(z=>Math.Round(z.Depth??plan.SlabDepth,3)))
    {
     var zone=depth.OrderByDescending(z=>PlanGeometry.Area(plan,z)).First();string key=string.Join("/",connected.Select(z=>z.Id).OrderBy(s=>s))+"/"+N(depth.Key);
     var position=plan.TagSettings.SlabPositions.TryGetValue(key,out var at)?at:plan.Labels.TryGetValue(zone.Id,out at)?at:PlanGeometry.LabelPoint(zone);
     result.Add(new PlanTag{Owner=key,Template=plan.TagSettings.SlabTemplate,Layer="slab-tag",Position=position+origin,HideLevel=!first,Values=new Dictionary<string,string>{{"CAO_DO",((zone.Top??plan.Top)/1000).ToString("+0.000;-0.000;+0.000",CultureInfo.InvariantCulture)},{"C_DAY_SAN",N(depth.Key)}}});first=false;
    }
   }
   return result;
  }
  internal static int Export(Database target,Plan plan,List<PlanTag> requests,Dictionary<string,ObjectId> testLayers=null)
  {
   if(requests.Count==0)throw new InvalidOperationException("Không có dầm / sàn được chọn để xuất.");
   var store=new AnnotationStore(plan.TagSettings.Root??Store.ConfiguredRoot());var snapshot=store.Read();
   if(plan.TagSettings.LibraryId!=null&&snapshot.LibraryId!=plan.TagSettings.LibraryId)throw new InvalidOperationException("Kho nhãn đã đổi. Chọn lại trong cấu hình block mặt bằng.");
   var sources=new Dictionary<string,Database>();var ids=new Dictionary<string,ObjectId>();var templates=new Dictionary<string,AnnotationTemplate>();var created=new HashSet<ObjectId>();var previous=HostApplicationServices.WorkingDatabase;bool success=false;
   try
   {
    HostApplicationServices.WorkingDatabase=target;
    foreach(var request in requests)
    {
     if(string.IsNullOrEmpty(request.Template))request.Template=store.Latest().Where(t=>!t.Retired&&t.Group==(request.Layer=="slab-tag"?"slab":"beam")).OrderBy(t=>t.Code).Select(t=>t.Id).FirstOrDefault();
     if(request.Template==null)throw new InvalidOperationException("Kho chưa có mẫu ký hiệu sàn / dầm. Đăng ký trong StructuralDetails và chọn mẫu trước khi xuất.");
     if(sources.ContainsKey(request.Template))continue;var spec=store.Resolve(request.Template);if(spec.Group!=(request.Layer=="slab-tag"?"slab":"beam"))throw new InvalidOperationException("Chọn đúng nhóm mẫu dầm / sàn.");templates[spec.Id]=spec;
     var source=new Database(false,true);sources[spec.Id]=source;source.ReadDwgFile(store.InRoot(spec.Asset),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);
     using(var tx=source.TransactionManager.StartOpenCloseTransaction()){ResourceNames.Verify(source,tx,target);ids[spec.Id]=AnnotationCad.Reference(source,tx,spec.BlockHandle);}
    }
    using(var tx=target.TransactionManager.StartTransaction())
    {
     var layers=testLayers==null?CadResources.Import(target,tx,requests.Select(r=>r.Layer).Distinct()):null;
     foreach(var request in requests)
     {
      var source=sources[request.Template];ObjectId id;
      using(var map=new IdMapping()){try{source.WblockCloneObjects(new ObjectIdCollection(new[]{ids[request.Template]}),SymbolUtilityServices.GetBlockModelSpaceId(target),map,DuplicateRecordCloning.Ignore,false);}finally{foreach(IdPair pair in map)if(pair.IsCloned)created.Add(pair.Value);}id=map[ids[request.Template]].Value;}
      var block=(BlockReference)tx.GetObject(id,OpenMode.ForWrite);block.LayerId=(testLayers??layers.Symbols)[request.Layer];
      var attrs=block.AttributeCollection.Cast<ObjectId>().Select(a=>(AttributeReference)tx.GetObject(a,OpenMode.ForWrite)).ToArray();
      foreach(var pair in request.Values){var a=attrs.SingleOrDefault(v=>v.Tag==pair.Key)??throw new InvalidOperationException("Mẫu thiếu ATT "+pair.Key);if(a.HasFields)a.RemoveField();a.TextString=pair.Value;if(a.IsMTextAttribute)a.UpdateMTextAttribute();}
      var display=attrs.Single(a=>a.Tag==templates[request.Template].DisplayTag);double delta=request.Layer=="slab-tag"?0:request.Angle-display.Rotation;var from=display.Position;
      var transform=Matrix3d.Displacement(new Point3d(request.Position.X,request.Position.Y,0)-from)*Matrix3d.Rotation(delta,Vector3d.ZAxis,from);var positions=attrs.ToDictionary(a=>a.ObjectId,a=>a.Position.TransformBy(transform));block.TransformBy(transform);
      foreach(var a in attrs)if(a.Position.DistanceTo(positions[a.ObjectId])>.001)a.TransformBy(transform);
      if(request.HideLevel)attrs.Single(a=>a.Tag=="CAO_DO").Invisible=true;
      CadEngine.Evaluate(target,tx,new[]{block.ObjectId});block.RecordGraphicsModified(true);
     }
     if(store.Read().Revision!=snapshot.Revision)throw new InvalidOperationException("Kho nhãn vừa thay đổi, xuất lại sau khi đọc kho.");foreach(var spec in templates.Values)store.Resolve(spec.Id,spec.Revision);layers?.Snapshot.VerifyUnchanged();tx.Commit();
    }
    success=true;plan.TagSettings.Root=store.Root;plan.TagSettings.LibraryId=snapshot.LibraryId;return requests.Count;
   }
   finally
   {
    foreach(var source in sources.Values)source.Dispose();if(!success&&created.Count>0)using(var tx=target.TransactionManager.StartTransaction()){foreach(var id in created.Reverse())if(id.IsValid&&!id.IsErased)try{tx.GetObject(id,OpenMode.ForWrite).Erase();}catch(Autodesk.AutoCAD.Runtime.Exception){}tx.Commit();}HostApplicationServices.WorkingDatabase=previous;
   }
  }
 }
}
