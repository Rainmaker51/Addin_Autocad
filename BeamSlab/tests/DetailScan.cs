using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json;
namespace BeamSlab
{
 internal static class DetailScan
 {
  internal static void Read(Database db,Transaction tx,string root)
  {
   var shapes=new List<object>();var records=new List<object>();var fields=new Dictionary<string,object>();var counts=new Dictionary<string,int>();
   object Point(Point3d p)=>new[]{p.X,p.Y,p.Z};
   void FieldData(DBObject obj)
   {
    if(!obj.HasFields||fields.ContainsKey(obj.Handle.ToString()))return;
    try
    {
     var field=(Field)tx.GetObject(obj.GetField(),OpenMode.ForRead);var code=field.GetFieldCode(FieldCodeFlags.AddMarkers);
     var targets=new List<object>();
     foreach(Match m in Regex.Matches(code,@"(?:_ObjId\s+|Object\()(\d+)"))
     {
      try{var id=new ObjectId(new IntPtr(long.Parse(m.Groups[1].Value)));var target=tx.GetObject(id,OpenMode.ForRead);targets.Add(new{Id=m.Groups[1].Value,Handle=target.Handle.ToString(),Type=target.GetType().Name,Owner=target.OwnerId.IsNull?null:target.OwnerId.Handle.ToString(),Tag=(target as AttributeReference)?.Tag,Text=(target as DBText)?.TextString});}catch{}
     }
     fields[obj.Handle.ToString()]=new{Handle=obj.Handle.ToString(),Type=obj.GetType().Name,Code=code,Value=field.Value,Status=field.EvaluationStatus.Status.ToString(),Targets=targets};
    }catch(System.Exception ex){fields[obj.Handle.ToString()]=new{Error=ex.Message};}
   }
   void Walk(Entity entity,Matrix3d transform,string path,int depth)
   {
    if(depth>12 || !entity.Visible)return;
    string type=entity.GetType().Name;counts[type]=counts.TryGetValue(type,out var n)?n+1:1;
    FieldData(entity);
    var handle=entity.Handle.ToString();
    if(entity is BlockReference block)
    {
     var def=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);
     var attrs=new List<object>();
     foreach(ObjectId id in block.AttributeCollection)
     {
      var att=(AttributeReference)tx.GetObject(id,OpenMode.ForRead);FieldData(att);
      attrs.Add(new{att.Tag,att.TextString,Handle=att.Handle.ToString(),att.HasFields});
      if(att.Visible&&!att.Invisible)shapes.Add(new{Type="Text",Text=att.TextString,Height=att.Height,Position=Point(att.Position.TransformBy(transform)),Layer=att.Layer,Path=path});
     }
     var props=new List<object>();if(block.IsDynamicBlock)foreach(DynamicBlockReferenceProperty prop in block.DynamicBlockReferencePropertyCollection)props.Add(new{prop.PropertyName,prop.Value,prop.ReadOnly});
     records.Add(new{Type=type,Handle=handle,Path=path,Name=def.Name,Position=Point(block.Position.TransformBy(transform)),BaseName=block.IsDynamicBlock?((BlockTableRecord)tx.GetObject(block.DynamicBlockTableRecord,OpenMode.ForRead)).Name:def.Name,Dynamic=block.IsDynamicBlock,Attributes=attrs,Properties=props});
     if(!def.IsFromExternalReference)foreach(ObjectId id in def)if(tx.GetObject(id,OpenMode.ForRead) is Entity child && !(child is AttributeDefinition))Walk(child,transform*block.BlockTransform,path+"/"+def.Name+"#"+handle,depth+1);
     return;
    }
    if(entity is DBText text){shapes.Add(new{Type="Text",Text=text.TextString,text.Height,Position=Point(text.Position.TransformBy(transform)),Rotation=text.Rotation,Layer=text.Layer,Path=path});return;}
    if(entity is MText mt){shapes.Add(new{Type="Text",Text=mt.Text,Height=mt.TextHeight,Position=Point(mt.Location.TransformBy(transform)),Layer=mt.Layer,Path=path});return;}
    if(entity is Dimension dim)
    {
     records.Add(new{Type=type,Handle=handle,Path=path,dim.Measurement,dim.DimensionText});
     if(!dim.DimBlockId.IsNull){var def=(BlockTableRecord)tx.GetObject(dim.DimBlockId,OpenMode.ForRead);foreach(ObjectId id in def)if(tx.GetObject(id,OpenMode.ForRead) is Entity child)Walk(child,transform,path+"/DIM#"+handle,depth+1);}return;
    }
    if(entity is Leader leader)
    {
     shapes.Add(new{Type="Curve",Handle=handle,Layer=entity.Layer,Path=path,Points=Enumerable.Range(0,leader.NumVertices).Select(i=>Point(leader.VertexAt(i).TransformBy(transform))).ToArray()});return;
    }
    if(entity is Curve curve)
    {
     try
     {
      double start=curve.StartParam,end=curve.EndParam;int steps=entity is Line?1:entity is Polyline poly?Math.Max(2,poly.NumberOfVertices*12):entity is Circle?80:40;
      var points=Enumerable.Range(0,steps+1).Select(i=>Point(curve.GetPointAtParameter(start+(end-start)*i/steps).TransformBy(transform))).ToArray();
      shapes.Add(new{Type="Curve",Handle=handle,Layer=entity.Layer,Path=path,Points=points});
     }catch{}return;
    }
    if(entity is Hatch hatch)records.Add(new{Type=type,Handle=handle,Path=path,hatch.PatternName,hatch.NumberOfLoops});
   }
   var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
   foreach(ObjectId id in model)if(tx.GetObject(id,OpenMode.ForRead) is Entity e)Walk(e,Matrix3d.Identity,"MODEL",0);
   var blocks=new List<object>();foreach(ObjectId id in (BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForRead))
   {
    var b=(BlockTableRecord)tx.GetObject(id,OpenMode.ForRead);if(b.IsLayout||b.IsAnonymous)continue;
    blocks.Add(new{b.Name,Count=b.Cast<ObjectId>().Count()});
   }
   File.WriteAllText(Path.Combine(root,"detail-scan.json"),JsonConvert.SerializeObject(new{Shapes=shapes,Records=records,Fields=fields,Counts=counts,Blocks=blocks},Formatting.Indented));
  }
 }
}
