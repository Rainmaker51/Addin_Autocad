using System;
using System.Collections.Generic;
using System.Linq;
namespace FoundationStrip
{
    public sealed class RepeatLabel
    {
        public string Id {get;set;}=Guid.NewGuid().ToString("N");public string FootingId {get;set;}public V Offset {get;set;}public V DefaultOffset {get;set;}
    }
    public sealed class AnnotationPin
    {
        public string Id {get;set;}public int? Revision {get;set;}
    }
    public sealed class PlanAnnotationSettings
    {
        public string Root {get;set;}public string LibraryId {get;set;}
        public Dictionary<string,AnnotationPin> Templates {get;set;}=new Dictionary<string,AnnotationPin>();
    }
    public sealed partial class Project
    {
        public List<RepeatLabel> RepeatLabels {get;set;}=new List<RepeatLabel>();
        public PlanAnnotationSettings AnnotationSettings {get;set;}=new PlanAnnotationSettings();
        public RepeatLabel AddRepeatLabel(IEnumerable<string> selected,V point)
        {
            var ids=ExpandComponents(selected);var members=Footings.Where(f=>ids.Contains(f.Id)).ToList();if(LogicalMembers(members).Count!=1)throw new InvalidOperationException("Chọn một cấu kiện hoặc một nhóm gộp để thêm nhãn lặp.");
            var f=members.OrderBy(v=>V.Distance(point,v.A,v.B)).First();var delta=point-(f.A+f.B)*.5;var offset=new V(delta.Dot(f.Direction),delta.Dot(f.N));var label=new RepeatLabel{FootingId=f.Id,Offset=offset,DefaultOffset=offset};RepeatLabels.Add(label);return label;
        }
    }
}
