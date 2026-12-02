using System;
using System.Linq;
namespace FoundationStrip
{
    public sealed partial class Project
    {
        public Footing SplitMember(string id,double distance)
        {
            var f=Footings.Single(x=>x.Id==id);if(f.PadOnly)throw new InvalidOperationException("Móng đơn chỉnh kích thước B/L, không tách tuyến.");
            if(double.IsNaN(distance)||double.IsInfinity(distance)||distance<1||distance>f.Length-1)throw new InvalidOperationException("Điểm tách phải nằm trong cấu kiện, mỗi đoạn dài ít nhất 1 mm.");
            if(f.MergeId!=null)Unmerge(new[]{id});
            var end=f.B;var cut=f.A+f.Direction*distance;var second=Codec.Clone(f);second.Id=Guid.NewGuid().ToString("N");second.Code=null;second.A=cut;second.B=end;second.StartExtra=second.LeanStart=0;second.KeepEndpoints=true;second.AutoStamp=null;second.AxisKey=null;
            if(DetailSettings.Overrides.TryGetValue(f.Id,out var row))DetailSettings.Overrides[second.Id]=Codec.Clone(row);
            f.B=cut;f.EndExtra=f.LeanEnd=0;f.KeepEndpoints=true;f.AutoStamp=null;f.AxisKey=null;Footings.Add(second);Number(second);Normalize();return second;
        }
        public void Unmerge(System.Collections.Generic.IEnumerable<string> ids)
        {
            var selected=ExpandComponents(ids);foreach(var f in Footings.Where(f=>selected.Contains(f.Id))){f.MergeId=null;f.MergedLength=null;}RebuildMergedComponents();if(SharedNaming)ComponentNaming.Assign(this);
        }
        public void FlipBrick(System.Collections.Generic.IEnumerable<string> ids)
        {
            var members=Footings.Where(f=>ExpandComponents(ids).Contains(f.Id)).ToList();if(members.Count==0||members.Any(f=>f.Brick==null))throw new InvalidOperationException("Chọn móng gạch cần đảo phía lệch.");
            foreach(var f in members){if(f.Section.Side!=0){f.BrickFlipped=!f.BrickFlipped;f.Section.Side=-f.Section.Side;}}Normalize();
        }
    }
}
