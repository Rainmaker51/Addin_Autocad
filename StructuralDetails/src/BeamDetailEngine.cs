using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;


namespace StructuralDetails.Native
{
 internal static partial class CadEngine
 {
  static partial void TryGenerateBeam(Job job,string output,ref bool handled)
  {
   if(job.Template?.Recipe?.Kind!="beam-section"&&job.Template?.Recipe?.Kind!="beam-line")return;
   if(job.Template.Recipe.Kind=="beam-line")
   {
    if(job.Template.Recipe.GeometryRevision<5||job.Template.Recipe.BeamAssembly==null)throw new InvalidOperationException("Mẫu dầm chính cũ chưa có cụm CAD đầy đủ. Nạp mẫu dầm chính/công xôn bằng StructuralDetails mới.");
    GenerateBeamAssembly(job,output);handled=true;return;
   }
   GenerateBeamDetail(job,output);handled=true;
  }
  static string Ref(DBObject o,string property)=>"%<\\AcObjProp Object("+o.ObjectId.OldIdPtr.ToInt64()+")."+property+" \\f \"%lu2%pr0\">%";
  static void Value(AttributeReference a,string text){if(!a.IsWriteEnabled)a.UpgradeOpen();if(a.HasFields)a.RemoveField();a.TextString=text;}
  static void Bind(AttributeReference a,string code){if(!a.IsWriteEnabled)a.UpgradeOpen();if(a.HasFields)a.RemoveField();using(var f=new Field(code))a.SetField(f);}
  static Dictionary<string,AttributeReference> Attributes(BlockReference b,Transaction tx)=>b.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).ToDictionary(a=>a.Tag,StringComparer.OrdinalIgnoreCase);
  static void GenerateBeamDetail(Job job,string output)
  {
   job.Template.Validate();job.Beam?.Validate();if(job.Beam==null)throw new InvalidOperationException("Thiếu dữ liệu dầm sàn.");
   if(Store.HashFile(job.Asset)!=job.AssetHash)throw new InvalidOperationException("DWG mẫu không đúng hash kho.");
   var t=job.Template;var v=new Dictionary<string,double>(t.Source);foreach(var p in job.Values)v[p.Key]=p.Value;
   v["A"]=job.Beam.DenseSpacing;
   if(v.Values.Any(n=>double.IsNaN(n)||double.IsInfinity(n))||v["S"]!=t.Source["S"]||v["DK"]<=0||v["B"]<=0||v["H"]<=job.Beam.Cover*2||v["L"]<=0)throw new InvalidOperationException("Kiểm tra thông số dầm.");
   if(v["B"]<t.MinB||v["B"]>t.MaxB||v["H"]<t.MinH||v["H"]>=t.MaxH||t.ExactB&&Math.Abs(v["B"]-t.Source["B"])>.01)throw new InvalidOperationException("Tiết diện vượt phạm vi mẫu kho.");
   foreach(var side in new[]{Tuple.Create(job.Beam.LeftLevel,job.Beam.LeftDepth),Tuple.Create(job.Beam.RightLevel,job.Beam.RightDepth)})
    if(side.Item1.HasValue&&(side.Item1.Value-side.Item2>v["LEVEL"]+.05 || side.Item1.Value<v["LEVEL"]-v["H"]-.05))throw new InvalidOperationException("Cốt tai sàn đang tách khỏi thân dầm. Kiểm tra cốt dầm và sàn trước khi xuất.");
   using(var db=new Database(false,true))
   {
    db.ReadDwgFile(job.Asset,FileOpenMode.OpenForReadAndAllShare,false,null);db.CloseInput(true);var previous=HostApplicationServices.WorkingDatabase;
    try{HostApplicationServices.WorkingDatabase=db;using(var tx=db.TransactionManager.StartTransaction())
    {
     var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var ids=model.Cast<ObjectId>().ToList();
     var title=Resolve(db,tx,t.Recipe.Title) as BlockReference??throw new InvalidOperationException("Mẫu thiếu block tên.");
     if(!t.Recipe.PadObjects.TryGetValue("beam-core",out var coreHandle))throw new InvalidOperationException("Mẫu chưa hiệu chuẩn thân dầm.");
     var core=Resolve(db,tx,coreHandle) as BlockReference??throw new InvalidOperationException("Thiếu block động thân dầm.");
     double S=t.Source["S"],cx=t.Recipe.OriginX,top=t.Recipe.OriginY;
     double X(double x)
     {
      double sign=x<cx?-1:1,dist=Math.Abs(x-cx),old=t.Source["B"]*S/2,next=v["B"]*S/2;
      return cx+sign*(dist>=old-job.Beam.Cover*S?next-(old-dist):dist/Math.Max(1,old-job.Beam.Cover*S)*(next-job.Beam.Cover*S));
     }
     double Y(double y)
     {
      double old=t.Source["H"]*S,next=v["H"]*S,dist=top-y,c=job.Beam.Cover*S;
      if(dist<=c)return y;if(dist>=old-c)return y-(next-old);
      return top-c-(dist-c)*(next-2*c)/(old-2*c);
     }
     Func<Point3d,Point3d> map=p=>new Point3d(X(p.X),Y(p.Y),p.Z);
     foreach(var id in ids)
     {
      var e=(Entity)tx.GetObject(id,OpenMode.ForWrite);if(e.ObjectId==core.ObjectId)continue;
      Move(e,tx,map,false);
     }
     foreach(DynamicBlockReferenceProperty property in core.DynamicBlockReferencePropertyCollection)
     {
      if(property.ReadOnly)continue;
      if(property.PropertyName=="CAO DAM")property.Value=v["H"]*S;
      if(property.PropertyName=="KI HIEU")property.Value="KH-"+job.Beam.SectionForm;
     }
     // Keep the original native dynamic block visible; only drive its H and visibility state.
     // Slab wings retain the native visibility-state geometry, including the source break marks.
     core.UpgradeOpen();core.Visible=true;
     bool flip=job.Beam.LeftLevel==null&&job.Beam.RightLevel!=null||job.Beam.SectionForm==4&&job.Beam.LeftLevel<job.Beam.RightLevel||job.Beam.SectionForm==6&&job.Beam.LeftLevel>job.Beam.RightLevel;
     if(flip)core.TransformBy(Matrix3d.Mirroring(new Plane(new Point3d(cx,top,0),Vector3d.XAxis)));
     var master=Attributes(title,tx);
     foreach(var p in new Dictionary<string,string>{{"TCK",job.Code},{"CD",BeamMeasures.DisplayLength(v["L"]).ToString("0",CultureInfo.InvariantCulture)},{"SL",v["Q"].ToString("0")},{"DK",v["DK"].ToString("0.###",CultureInfo.InvariantCulture)},{"COS",(v["LEVEL"]/1000).ToString("+0.000;-0.000;0.000",CultureInfo.InvariantCulture)}})
      if(master.TryGetValue(p.Key,out var a))Value(a,p.Value);
     foreach(var a in ids.SelectMany(id=>Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx)).OfType<AttributeReference>().Where(a=>a.Tag=="COS_CD"))Bind(a,Ref(master["COS"],"TextString"));
     foreach(var id in ids)foreach(var obj in Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx))
      if(obj is AttributeReference a && !a.HasFields && (a.Tag=="THEPDAI"||a.Tag=="KCTHEPDAI"))Value(a,a.Tag=="THEPDAI"?"A"+job.Beam.DenseSpacing:job.Beam.DenseSpacing.ToString("0.###",CultureInfo.InvariantCulture));
     foreach(var id in ids)foreach(var obj in Objects((Entity)tx.GetObject(id,OpenMode.ForRead),tx).Where(o=>o.HasFields))
     {
      var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForWrite);
      field.SetFieldCode(System.Text.RegularExpressions.Regex.Replace(field.GetFieldCode(FieldCodeFlags.AddMarkers),@"/\s*"+System.Text.RegularExpressions.Regex.Escape(t.Source["A"].ToString("0.########",CultureInfo.InvariantCulture))+@"(?![\d.])","/"+job.Beam.DenseSpacing.ToString("0.########",CultureInfo.InvariantCulture)));
     }
     var steelTemplate=Protocol.Json.Copy(t);Rebars(db,tx,model,steelTemplate,v,ids);
     Evaluate(db,tx,model.Cast<ObjectId>());
     if(title.ExtensionDictionary.IsNull)title.CreateExtensionDictionary();var dict=(DBDictionary)tx.GetObject(title.ExtensionDictionary,OpenMode.ForWrite);var record=new Xrecord();dict.SetAt("BEAM_DETAIL_INPUT",record);tx.AddNewlyCreatedDBObject(record,true);
     using(var buffer=new ResultBuffer()){var json=Protocol.Json.Write(job.Beam);for(int i=0;i<json.Length;i+=120)buffer.Add(new TypedValue(1,json.Substring(i,Math.Min(120,json.Length-i))));record.Data=buffer;}
     tx.Commit();
    }db.SaveAs(output,DwgVersion.AC1032);}finally{HostApplicationServices.WorkingDatabase=previous;}
   }
  }
 }
}
