using System;
using System.Collections.Generic;
using System.Linq;
namespace FoundationStrip
{
    public sealed partial class Project
    {
        public static string ComponentId(Footing f)=>string.IsNullOrEmpty(f.MergeId)?f.Id:f.MergeId;
        public static List<Footing> LogicalMembers(IEnumerable<Footing> parts)=>parts.GroupBy(ComponentId).Select(g=>g.First()).ToList();
        public HashSet<string> ExpandComponents(IEnumerable<string> ids){var chosen=new HashSet<string>(ids);var keys=new HashSet<string>(Footings.Where(f=>chosen.Contains(f.Id)).Select(ComponentId));return new HashSet<string>(Footings.Where(f=>keys.Contains(ComponentId(f))).Select(f=>f.Id));}
        public bool IsRepresentative(Footing f)=>Footings.First(x=>ComponentId(x)==ComponentId(f)).Id==f.Id;
        static bool Touch(Footing a,Footing b)
        {
            if(new[]{a.A,a.B}.Any(v=>V.Distance(v,b.A,b.B)<.01)||new[]{b.A,b.B}.Any(v=>V.Distance(v,a.A,a.B)<.01))return true;
            var u=a.B-a.A;var v2=b.B-b.A;double den=u.Cross(v2);if(Math.Abs(den)<1e-9)return false;double t=(b.A-a.A).Cross(v2)/den,s=(b.A-a.A).Cross(u)/den;return t>=0&&t<=1&&s>=0&&s<=1;
        }
        static bool Connected(List<Footing> parts){var seen=new HashSet<string>{parts[0].Id};bool changed=true;while(changed){changed=false;foreach(var f in parts.Where(f=>!seen.Contains(f.Id)))if(parts.Any(g=>seen.Contains(g.Id)&&Touch(f,g))){seen.Add(f.Id);changed=true;}}return seen.Count==parts.Count;}
        public string MergeComponents(IEnumerable<string> selected)
        {
            var requested=selected.Distinct().ToList();if(requested.Any(id=>!Footings.Any(f=>f.Id==id)))throw new InvalidOperationException("Cấu kiện đã bị xóa; chọn lại.");var ids=ExpandComponents(requested);var parts=Footings.Where(f=>ids.Contains(f.Id)).ToList();
            if(parts.Select(ComponentId).Distinct().Count()<2)throw new InvalidOperationException("Chọn ít nhất hai cấu kiện để gộp.");
            if(parts.Any(f=>f.PadOnly||f.Group!=parts[0].Group))throw new InvalidOperationException("Chỉ gộp các móng hoặc dầm cùng nhóm.");
            if(parts.Select(f=>ComponentNaming.ConstructionKey(this,f)).Distinct().Count()!=1||parts.Select(f=>f.Type).Distinct().Count()!=1)throw new InvalidOperationException("Khác loại, tiết diện, cao độ, cấu tạo thép, mẫu hoặc ghi chú; không thể gộp.");
            if(!Connected(parts))throw new InvalidOperationException("Các đoạn phải nối hoặc giao nhau; không gộp các tuyến rời.");
            for(int i=0;i<parts.Count;i++)for(int j=i+1;j<parts.Count;j++){var a=parts[i];var b=parts[j];if(Math.Abs(a.Direction.Cross(b.Direction))<1e-8&&V.Distance(b.A,a.A,a.B)<.01){double lo=Math.Min((b.A-a.A).Dot(a.Direction),(b.B-a.A).Dot(a.Direction)),hi=Math.Max((b.A-a.A).Dot(a.Direction),(b.B-a.A).Dot(a.Direction));if(Math.Min(a.Length,hi)-Math.Max(0,lo)>.01)throw new InvalidOperationException("Các đoạn chồng chiều dài; sửa trước để tránh cộng trùng.");}}
            string merge=Guid.NewGuid().ToString("N");foreach(var f in parts){f.MergeId=merge;f.KeepEndpoints=true;f.AxisKey=null;f.AutoStamp=null;f.Code=parts[0].Code;}SharedNaming=true;RebuildMergedComponents();ComponentNaming.Assign(this);return parts[0].Id;
        }
        public void RebuildMergedComponents()
        {
            foreach(var f in Footings.Where(f=>string.IsNullOrEmpty(f.MergeId)))f.MergedLength=null;
            foreach(var group in Footings.Where(f=>!string.IsNullOrEmpty(f.MergeId)).GroupBy(f=>f.MergeId).ToList()){var parts=group.ToList();if(parts.Count==1){parts[0].MergeId=null;parts[0].MergedLength=null;continue;}double length=parts.Sum(f=>f.Length);foreach(var f in parts){f.MergedLength=length;f.KeepEndpoints=true;}}
            if(Footings.Any(f=>!string.IsNullOrEmpty(f.MergeId)))Schema=9;
        }
        internal void ValidateMergedComponents(List<string> errors)
        {
            foreach(var group in Footings.Where(f=>!string.IsNullOrEmpty(f.MergeId)).GroupBy(f=>f.MergeId)){var parts=group.ToList();try{if(parts.Count<2||parts.Any(f=>f.PadOnly)||parts.Select(f=>f.Group).Distinct().Count()!=1||parts.Select(f=>f.Code).Distinct().Count()!=1||parts.Select(f=>ComponentNaming.ConstructionKey(this,f)).Distinct().Count()!=1||!Connected(parts)||parts.Any(f=>!f.MergedLength.HasValue||Math.Abs(f.MergedLength.Value-parts.Sum(x=>x.Length))>.01))errors.Add(parts[0].Code+": nhóm gộp thiếu đoạn, rời tuyến hoặc khác thông số; kiểm tra lại.");}catch(Exception ex){errors.Add(ex.Message);}}
        }
        public void MoveEndpoint(string id,bool start,V point)
        {
            var f=Footings.Single(x=>x.Id==id);var original=start?f.A:f.B;foreach(var part in Footings.Where(x=>x.Id==id||f.MergeId!=null&&x.MergeId==f.MergeId)){if(part.Id==id){if(start)part.A=point;else part.B=point;}else{if((part.A-original).Length<.01)part.A=point;if((part.B-original).Length<.01)part.B=point;}}
        }
    }
}
