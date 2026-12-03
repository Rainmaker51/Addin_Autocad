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
   Vector horizontal=new Vector(1,0),vertical=new Vector(0,1);
   try{var grid=Plan.WorldGrid(plan.Axes);var h=grid.Horizontal[0];var v=grid.Vertical[0];horizontal=new Vector(h.X2-h.X1,h.Y2-h.Y1);horizontal.Normalize();vertical=new Vector(v.X2-v.X1,v.Y2-v.Y1);vertical.Normalize();}catch(ArgumentException){}
   bool IsVertical(Member b)=>Math.Abs(Vector.CrossProduct(b.Route.B-b.Route.A,vertical))<Math.Abs(Vector.CrossProduct(b.Route.B-b.Route.A,horizontal));
   double X(Point p)=>Vector.Multiply(p-new Point(),horizontal);
   double Y(Point p)=>Vector.Multiply(p-new Point(),vertical);
   return plan.Beams.GroupBy(b=>b.Group).OrderBy(g=>Role(plan,g.First())=="Chính"?0:1)
    .ThenBy(g=>Role(plan,g.First())=="Chính"?(IsVertical(g.First())?1:0):2)
    .ThenByDescending(g=>Role(plan,g.First())=="Phụ"?g.Max(b=>b.Width):0)
    .ThenByDescending(g=>Role(plan,g.First())=="Phụ"?g.Max(b=>b.Depth):0)
    .ThenBy(g=>Role(plan,g.First())=="Chính"&&IsVertical(g.First())?g.Min(b=>X(b.Route.At(.5))):-g.Max(b=>Y(b.Route.At(.5))))
    .ThenBy(g=>g.Min(b=>X(b.Route.At(.5))));
  }
 }
}
