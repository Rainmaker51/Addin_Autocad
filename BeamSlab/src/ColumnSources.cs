using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
namespace BeamSlab
{
 internal static class ColumnSources
 {
  internal static bool Equal(List<Trace> a,List<Trace> b)
   =>Geometry.Combine(PlanGeometry.Path(new[]{a}),PlanGeometry.Path(new[]{b}),GeometryCombineMode.Xor,null,.01,ToleranceType.Absolute).GetArea()<1;
  internal static List<string> Merge(Plan plan,Dictionary<string,List<List<Trace>>> incoming,IEnumerable<string> updated,bool replace)
  {
   var warnings=new List<string>();var touched=new HashSet<string>(updated);
   if(replace){plan.ColumnFootprints.Clear();plan.LegacyColumns.Clear();}
   else
   {
    if(plan.ColumnFootprints.Count==0&&plan.LegacyColumns.Count==0&&!(plan.ColumnSources.Count>0&&plan.ColumnSources.All(touched.Contains)))plan.LegacyColumns=Plan.Copy(plan.Columns);
    foreach(var key in plan.ColumnFootprints.Keys.Where(k=>k.Split('+').Any(touched.Contains)).ToArray())plan.ColumnFootprints.Remove(key);
   }
   foreach(var entry in incoming)
   {
    var accepted=new List<List<Trace>>();
    foreach(var loop in entry.Value)
    {
     var existing=plan.LegacyColumns.Concat(plan.ColumnFootprints.Values.SelectMany(v=>v)).Concat(accepted).ToArray();
     if(existing.Any(old=>Equal(old,loop)))continue;
     if(existing.Any(old=>Geometry.Combine(PlanGeometry.Path(new[]{old}),PlanGeometry.Path(new[]{loop}),GeometryCombineMode.Intersect,null,.01,ToleranceType.Absolute).GetArea()>1))
     {warnings.Add("Cột nguồn #"+entry.Key+" chồng lên cột khác, chưa thêm. Kiểm tra lại CAD.");continue;}
     accepted.Add(loop);
    }
    if(accepted.Count>0)plan.ColumnFootprints[entry.Key]=accepted;
   }
   plan.Columns=plan.LegacyColumns.Concat(plan.ColumnFootprints.Values.SelectMany(v=>v)).Select(Plan.Copy).ToList();return warnings;
  }
 }
}
