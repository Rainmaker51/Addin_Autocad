using System;
using System.Collections.Generic;
using System.Linq;
namespace FoundationStrip
{
    public sealed class DetailBox
    {
        public string Group {get;set;}public string Code {get;set;}
        public double Width {get;set;}public double Height {get;set;}
    }
    public static class DetailLayout
    {
        public static List<V> Arrange(IList<DetailBox> boxes,double gap)
        {
            if(double.IsNaN(gap)||double.IsInfinity(gap)||gap<0||boxes.Any(b=>double.IsNaN(b.Width)||double.IsNaN(b.Height)||double.IsInfinity(b.Width)||double.IsInfinity(b.Height)||b.Width<0||b.Height<0))throw new InvalidOperationException("Khung chi tiết/khoảng cách không hợp lệ.");
            var result=boxes.Select(b=>new V()).ToList();double y=0;
            var order=new[]{"strip","beam","stair","pad","brick"};
            foreach(var group in Enumerable.Range(0,boxes.Count).GroupBy(i=>boxes[i].Group).OrderBy(g=>{int n=Array.IndexOf(order,g.Key);return n<0?order.Length:n;})){
                double x=0,height=0;
                foreach(var i in group.OrderBy(i=>boxes[i].Code,StringComparer.OrdinalIgnoreCase)){result[i]=new V(x,-y);x+=boxes[i].Width+gap;height=Math.Max(height,boxes[i].Height);}
                y+=height+gap;
            }return result;
        }
    }
}
