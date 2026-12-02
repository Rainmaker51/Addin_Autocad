using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using StructuralDetails.Protocol;
namespace FoundationStrip
{
    internal sealed partial class Panel
    {
        readonly TextBox annotationRoot=new TextBox{IsReadOnly=true};readonly Dictionary<string,ComboBox> annotationChoices=new Dictionary<string,ComboBox>();bool annotationLoading;
        static readonly string[] AnnotationGroups={"strip","beam","stair","brick","pad"};
        static readonly string[] AnnotationNames={"Móng băng","Dầm móng","Dầm chân thang","Móng gạch","Móng đơn"};
        internal static string AnnotationRoot(Project p)=>!string.IsNullOrWhiteSpace(p.AnnotationSettings?.Root)?p.AnnotationSettings.Root:!string.IsNullOrWhiteSpace(p.DetailSettings?.DetailLibraryRoot)?p.DetailSettings.DetailLibraryRoot:Store.ConfiguredRoot();
        void BuildAnnotationLibrary(StackPanel parent)
        {
            var body=new StackPanel();body.Children.Add(new TextBlock{Text="Kho nhãn mặt bằng (độc lập với QA)"});body.Children.Add(annotationRoot);var row=new WrapPanel();body.Children.Add(row);
            Button(row,"Chọn kho nhãn",()=>{using(var d=new System.Windows.Forms.FolderBrowserDialog{SelectedPath=annotationRoot.Text})if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK){var store=new AnnotationStore(d.SelectedPath);var c=store.Read();Change(()=>Draft.AnnotationSettings=new PlanAnnotationSettings{Root=d.SelectedPath,LibraryId=c.LibraryId});LoadAnnotationControls();}});
            Button(row,"Đọc lại mẫu nhãn",LoadAnnotationControls);
            for(int i=0;i<AnnotationGroups.Length;i++){var group=AnnotationGroups[i];body.Children.Add(new TextBlock{Text=AnnotationNames[i],Margin=new Thickness(0,6,0,2)});var box=new ComboBox{MinWidth=240};annotationChoices[group]=box;body.Children.Add(box);box.SelectionChanged+=(s,e)=>{if(annotationLoading||!(box.SelectedItem is AnnotationTemplate selected))return;Change(()=>{Draft.AnnotationSettings.Root=annotationRoot.Text;Draft.AnnotationSettings.LibraryId=new AnnotationStore(annotationRoot.Text).Read().LibraryId;Draft.AnnotationSettings.Templates[group]=new AnnotationPin{Id=selected.Id};});};}
            body.Children.Add(new TextBlock{Text="Xuất thêm một chiều tại vị trí các text CAD hiện có. Giữ text, tên block, layer/định dạng chữ trong mẫu. Đăng ký hoặc sửa mẫu tại addin Kho chi tiết kết cấu → Nhãn mặt bằng.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,4)});
            parent.Children.Add(new Expander{Header="Block ATT trình bày",Content=body});LoadAnnotationControls();
        }
        internal void LoadAnnotationControls()
        {
            if(annotationChoices.Count==0)return;annotationLoading=true;try{
                annotationRoot.Text=AnnotationRoot(Draft);var store=new AnnotationStore(annotationRoot.Text);var list=store.Latest().Where(t=>!t.Retired).ToList();
                foreach(var pair in annotationChoices){var items=list.Where(t=>t.Group==pair.Key).OrderBy(t=>t.Code).ToList();pair.Value.ItemsSource=items;Draft.AnnotationSettings.Templates.TryGetValue(pair.Key,out var pin);pair.Value.SelectedItem=items.FirstOrDefault(t=>t.Id==pin?.Id)??(pin==null?items.FirstOrDefault():null);}
            }catch(Exception ex){foreach(var box in annotationChoices.Values)box.ItemsSource=null;annotationRoot.ToolTip=ex.Message;}finally{annotationLoading=false;}
        }
        internal HashSet<string> ChooseAnnotationScope()
        {
            var body=new StackPanel{Margin=new Thickness(16)};body.Children.Add(new TextBlock{Text="Xuất thêm block ATT trình bày",FontSize=19});var scope=new ComboBox{ItemsSource=new[]{"Toàn bộ mặt bằng","Các cấu kiện đang chọn"},SelectedIndex=Preview.Selected.Count>0?1:0,Margin=new Thickness(0,10,0,10)};body.Children.Add(scope);body.Children.Add(new TextBlock{Text="Mỗi text hiện có (kể cả nhãn lặp) được xuất thêm một block tại cùng vị trí. Text được giữ nguyên. Block đã xuất không liên kết cập nhật; xuất lần nữa sẽ thêm một bộ mới.",TextWrapping=TextWrapping.Wrap,MaxWidth=480});HashSet<string> result=null;
            var window=new Window{Title="Xuất block ATT trình bày",Content=body,Width=550,SizeToContent=SizeToContent.Height,Resources=Resources,Background=Background,Foreground=Foreground,WindowStartupLocation=WindowStartupLocation.CenterScreen};var buttons=new WrapPanel{Margin=new Thickness(0,12,0,0)};body.Children.Add(buttons);Button(buttons,"Xuất thêm block ATT",()=>{result=scope.SelectedIndex==1?Draft.ExpandComponents(Preview.Selected):new HashSet<string>(Draft.Footings.Select(f=>f.Id));if(result.Count==0)throw new InvalidOperationException("Chưa chọn cấu kiện.");window.Close();},true);Button(buttons,"Hủy",()=>window.Close());window.ShowDialog();return result;
        }
    }
}
