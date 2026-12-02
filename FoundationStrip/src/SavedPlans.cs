using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Autodesk.AutoCAD.DatabaseServices;

namespace FoundationStrip
{
    public sealed class SavedPlan {public string Id {get;set;}=Guid.NewGuid().ToString("N");public string Name {get;set;}public Project Data {get;set;}public override string ToString()=>Name;}
    internal static class PlanStore
    {
        const string Key="FOUNDATION_STRIP_PLANS";
        internal static List<SavedPlan> Read(Database db,Transaction tx){var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForRead);if(!nod.Contains(Key))return new List<SavedPlan>();using(var data=((Xrecord)tx.GetObject(nod.GetAt(Key),OpenMode.ForRead)).Data)return Codec.Read<List<SavedPlan>>(string.Concat(data.AsArray().Select(v=>(string)v.Value)));}
        internal static void Write(Database db,Transaction tx,List<SavedPlan> plans){var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForWrite);Xrecord rec;if(nod.Contains(Key))rec=(Xrecord)tx.GetObject(nod.GetAt(Key),OpenMode.ForWrite);else{rec=new Xrecord();nod.SetAt(Key,rec);tx.AddNewlyCreatedDBObject(rec,true);}var json=Codec.Write(plans);using(var data=new ResultBuffer()){for(int i=0;i<json.Length;i+=120)data.Add(new TypedValue(1,json.Substring(i,Math.Min(120,json.Length-i))));rec.Data=data;}}
        internal static Project Execute(Database db,Transaction tx,Project draft,int expected,string action,string id,string name)
        {
            var current=Cad.Load(db,tx);if(current.Revision!=expected)throw new InvalidOperationException("DWG đã đổi; Đọc lại DWG trước khi quản lý mặt bằng.");var plans=Read(db,tx);draft=Codec.Clone(draft);TypeLibrary.Migrate(draft);var result=Codec.Clone(draft);
            result.NeedsApply=draft.NeedsApply||draft.SharedNaming!=current.SharedNaming||Codec.Write(draft.DetailSettings)!=Codec.Write(current.DetailSettings)||Codec.Write(draft.Footings)!=Codec.Write(current.Footings)||Codec.Write(draft.Origin)!=Codec.Write(current.Origin)||draft.Scale!=current.Scale||draft.ShowDim!=current.ShowDim||draft.ShowLabel!=current.ShowLabel||draft.ShowLean!=current.ShowLean||draft.ShowSlope!=current.ShowSlope||draft.ShowTable!=current.ShowTable;
            if(action=="save"||action=="copy"){
                name=(name??"").Trim();if(name.Length==0)throw new InvalidOperationException("Nhập tên mặt bằng.");var target=action=="save"?plans.FirstOrDefault(p=>p.Id==draft.PlanId):null;
                if(plans.Any(p=>p!=target&&string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Tên mặt bằng đã tồn tại.");
                if(target==null){if(draft.PlanId!=null){var old=plans.Single(p=>p.Id==draft.PlanId);old.Data=Codec.Clone(draft);old.Data.NeedsApply=result.NeedsApply;result.Outputs.Clear();result.GeometryReference=result.GeometryDefinition=null;result.NeedsApply=true;}target=new SavedPlan();plans.Add(target);}target.Name=name;result.PlanId=target.Id;result.PlanName=name;target.Data=Codec.Clone(result);
            }else{
                var target=plans.SingleOrDefault(p=>p.Id==id);if(target==null)throw new InvalidOperationException("Chọn mặt bằng đã lưu.");
                if(action=="open"){var old=plans.FirstOrDefault(p=>p.Id==draft.PlanId);if(old!=null){old.Data=Codec.Clone(draft);old.Data.NeedsApply=result.NeedsApply;}else if(draft.Footings.Count>0){var backup=new SavedPlan{Name="Mặt bằng chưa đặt tên "+DateTime.Now.ToString("yyyyMMdd-HHmmss"),Data=Codec.Clone(draft)};backup.Data.NeedsApply=result.NeedsApply;backup.Data.PlanId=backup.Id;backup.Data.PlanName=backup.Name;plans.Add(backup);}result=Codec.Clone(target.Data);result.PlanId=target.Id;result.PlanName=target.Name;}
                else if(action=="rename"){name=(name??"").Trim();if(name.Length==0||plans.Any(p=>p.Id!=id&&string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Tên trống hoặc đã tồn tại.");target.Name=name;target.Data.PlanName=name;if(result.PlanId==id)result.PlanName=name;}
                else if(action=="delete"){Cad.EraseOwned(db,tx,target.Id==draft.PlanId?current:target.Data);plans.Remove(target);if(result.PlanId==id){result.Footings.Clear();result.Outputs.Clear();result.GeometryReference=result.GeometryDefinition=null;result.PlanId=null;result.PlanName=null;result.NeedsApply=false;result.NextNumber=result.NextBeamNumber=result.NextPadNumber=result.NextStairNumber=result.NextBrickNumber=1;}}
                else throw new InvalidOperationException("Thao tác mặt bằng không hợp lệ.");
            }
            result.RebuildMergedComponents();result.Schema=9;result.Revision=current.Revision+1;Cad.Save(db,tx,result);Write(db,tx,plans);return result;
        }
        internal static void Sync(Database db,Transaction tx,Project data){if(data.PlanId==null)return;var plans=Read(db,tx);var p=plans.FirstOrDefault(x=>x.Id==data.PlanId);if(p!=null){p.Data=Codec.Clone(data);p.Name=data.PlanName;Write(db,tx,plans);}}
    }
    internal sealed partial class Panel
    {
        internal readonly ComboBox savedPlans=new ComboBox{DisplayMemberPath="Name"};internal readonly TextBox planName=new TextBox();
        readonly ComboBox groupFilter=new ComboBox{ItemsSource=new[]{"Tất cả","Móng băng","Dầm riêng","Móng đơn","Dầm chân thang","Móng gạch"},SelectedIndex=0};
        internal string SelectedPlanId=>(savedPlans.SelectedItem as SavedPlan)?.Id;
        void BuildPlans(StackPanel form){var body=new StackPanel();body.Children.Add(new TextBlock{Text="Mặt bằng đang mở / đã lưu"});body.Children.Add(savedPlans);body.Children.Add(new TextBlock{Text="Tên mặt bằng"});body.Children.Add(planName);var actions=new WrapPanel();foreach(var pair in new[]{new[]{"save","Lưu / cập nhật"},new[]{"copy","Lưu bản mới"},new[]{"open","Mở"},new[]{"rename","Đổi tên"},new[]{"delete","Xóa"}})Button(actions,pair[1],()=>Request("plan-"+pair[0]));body.Children.Add(actions);savedPlans.SelectionChanged+=(s,e)=>{if(savedPlans.SelectedItem is SavedPlan p)planName.Text=p.Name;};form.Children.Add(new Expander{Header="Mặt bằng đã lưu",Content=body,IsExpanded=true});}
        internal void SetPlans(List<SavedPlan> plans){savedPlans.ItemsSource=plans;savedPlans.SelectedItem=plans.FirstOrDefault(p=>p.Id==Draft.PlanId);if(Draft.PlanName!=null)planName.Text=Draft.PlanName;}
        internal bool Visible(Footing f)=>groupFilter.SelectedIndex==0||f.Group==new[]{"","strip","beam","pad","stair","brick"}[groupFilter.SelectedIndex];
    }
}
