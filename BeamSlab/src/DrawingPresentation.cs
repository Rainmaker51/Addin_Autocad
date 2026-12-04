using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
namespace BeamSlab
{
 internal static partial class Drawing
 {
  static string GeometryKey(Entity e)
  {
   string P(Point3d p)=>string.Join(",",new[]{p.X,p.Y,p.Z}.Select(n=>Math.Round(n,4).ToString("0.####",CultureInfo.InvariantCulture)));
   if(e is Line l){var a=P(l.StartPoint);var b=P(l.EndPoint);return "L/"+(string.CompareOrdinal(a,b)<0?a+"/"+b:b+"/"+a);}
   if(e is Arc arc)return "A/"+P(arc.Center)+"/"+Math.Round(arc.Radius,4)+"/"+Math.Round(arc.StartAngle,7)+"/"+Math.Round(arc.EndAngle,7);
   return e.GetType().Name+"/"+e.Handle;
  }
  static string Critical(BlockReference block,Transaction tx,Plan plan)
  {
   var data=new List<object>{block.Position,block.Rotation,block.ScaleFactors,block.BlockTableRecord.Handle.ToString()};
   foreach(var handle in plan.CoreEntityHandles){var id=Resolve(block.BlockTableRecord.Database,handle);if(id.IsNull){data.Add("missing/"+handle);continue;}var e=tx.GetObject(id,OpenMode.ForRead) as Entity;data.Add(e?.OwnerId==block.BlockTableRecord?GeometryKey(e):"wrong-owner/"+handle);}
   return Hash(data);
  }
  static void InferCore(Database db,Transaction tx,BlockReference block,Plan saved)
  {
   var definition=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);
   var actual=definition.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Curve>().GroupBy(e=>GeometryKey(e)).ToDictionary(g=>g.Key,g=>new Queue<Curve>(g));
   var traces=PlanGeometry.Scene(saved).Select(e=>e.Curve).Concat(saved.ShowCenters?saved.Beams.Select(b=>b.Route.Offset(b.Shift)):Enumerable.Empty<Trace>());
   var handles=new List<string>();
   foreach(var trace in traces)using(var expected=Curve(trace))
   {expected.TransformBy(Matrix3d.Displacement(new Vector3d(-saved.Anchor.X,-saved.Anchor.Y,0)));var key=GeometryKey(expected);if(!actual.TryGetValue(key,out var matches)||matches.Count==0)throw new InvalidOperationException("Hình học cốt lõi đã thay đổi; dùng Khôi phục hình từ preview.");handles.Add(matches.Dequeue().Handle.ToString());}
   saved.CoreEntityHandles=handles;saved.CriticalSignature=Critical(block,tx,saved);
  }
  static string HatchKey(Zone zone,Plan plan,CadResources assets)=>zone.Id+"/"+Hash(new{zone.Loops,zone.Kind,zone.OpeningInsetX,zone.OpeningInsetY,zone.HatchEdge,zone.HatchWidth,Openings=zone.Kind==ZoneKind.Opening?null:plan.Openings.Select(o=>o.Loops).ToArray(),Basis=zone.Kind==ZoneKind.Opening?plan.Axes:null,Style=assets.HatchParameters.TryGetValue(HatchRole(zone.Kind),out var style)?style:null,Profile="validated-v4"});
 }
}
