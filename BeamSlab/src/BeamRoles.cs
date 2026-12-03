using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
namespace BeamSlab
{
 internal static class BeamRoles
 {
  internal static bool OnAxis(Plan plan,Member b)=>!b.Route.IsArc && plan.Axes.Any(a=>!a.IsArc &&
   Math.Abs(Vector.CrossProduct(a.B-a.A,b.Route.B-b.Route.A))<.001*(a.B-a.A).Length*b.Route.Length &&
   Math.Min(Math.Abs(Vector.CrossProduct(b.Route.A-a.A,a.B-a.A)),Math.Abs(Vector.CrossProduct(b.Route.Offset(b.Shift).A-a.A,a.B-a.A)))/(a.B-a.A).Length<=Math.Max(.1,b.Width/2));
  internal static string Role(Plan plan,Member b)=>b.RoleOverride??(OnAxis(plan,b)?"Chính":"Phụ");
  internal static IEnumerable<IGrouping<string,Member>> Ordered(Plan plan)
  {
   return plan.Beams.GroupBy(b=>b.Group).OrderBy(g=>Role(plan,g.First())=="Chính"?0:1)
    .ThenBy(g=>Role(plan,g.First())=="Chính"?(Math.Abs((g.First().Route.B-g.First().Route.A).X)>=Math.Abs((g.First().Route.B-g.First().Route.A).Y)?0:1):2)
    .ThenByDescending(g=>Role(plan,g.First())=="Phụ"?g.Max(b=>b.Width):0)
    .ThenByDescending(g=>Role(plan,g.First())=="Phụ"?g.Max(b=>b.Depth):0)
    .ThenBy(g=>Role(plan,g.First())=="Chính" && Math.Abs((g.First().Route.B-g.First().Route.A).Y)>Math.Abs((g.First().Route.B-g.First().Route.A).X)?g.Min(b=>b.Route.A.X):-g.Max(b=>b.Route.At(.5).Y))
    .ThenBy(g=>g.Min(b=>b.Route.At(.5).X));
  }
 }
}
