using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using StructuralDetails.Protocol;
namespace StructuralDetails
{
    internal sealed partial class Panel
    {
        internal Window AnnotationWindow;internal readonly ListBox AnnotationList=new ListBox{MinHeight=180};
        internal readonly TextBox AnnotationName=new TextBox{Text="Nhãn mới"};internal readonly ComboBox AnnotationGroup=new ComboBox();internal AnnotationCatalog AnnotationSnapshot;
        bool annotationEventsHooked;internal AnnotationTemplate SelectedAnnotation=>AnnotationList.SelectedItem as AnnotationTemplate;
        internal AnnotationStore AnnotationStore=>new AnnotationStore(Root.Text);
        internal void OpenAnnotationManager()=>OpenAnnotationManager(false);
        internal void OpenAnnotationManager(bool quiet)
        {
            if(AnnotationWindow!=null){AnnotationWindow.Activate();return;}Choices(AnnotationGroup,new[]{"strip|Móng băng","beam|Dầm", "slab|Ký hiệu sàn","stair|Dầm chân thang","brick|Móng gạch","pad|Móng đơn"});
            var body=new StackPanel{Margin=new Thickness(14)};body.SetResourceReference(BackgroundProperty,"ToolBackground");InputStyle(AnnotationList);body.Children.Add(new TextBlock{Text="Nhãn mặt bằng cấu kiện",FontSize=21});body.Children.Add(new TextBlock{Text="Kho riêng: "+Root.Text,TextWrapping=TextWrapping.Wrap});Field(body,"Nhóm cấu kiện",AnnotationGroup);Field(body,"Tên mẫu",AnnotationName);body.Children.Add(AnnotationList);
            if(!annotationEventsHooked){annotationEventsHooked=true;AnnotationGroup.SelectionChanged+=(s,e)=>FilterAnnotations();AnnotationList.SelectionChanged+=(s,e)=>{if(SelectedAnnotation!=null)AnnotationName.Text=SelectedAnnotation.Name;};}
            var actions=new WrapPanel();body.Children.Add(actions);Button(actions,"Đọc lại",ReloadAnnotations);Button(actions,"Đăng ký từ CAD",()=>Request("note-register"),true);Button(actions,"Cập nhật hình từ CAD",()=>Request("note-update"));Button(actions,"Mở bản sao mẫu",()=>Request("note-open"));
            Button(actions,"Lưu tên",()=>{var t=SelectedAnnotation??throw new InvalidOperationException("Chọn mẫu nhãn.");var spec=AnnotationStore.Resolve(t.Id);spec.Name=AnnotationName.Text.Trim();AnnotationStore.Publish(new[]{Tuple.Create(spec,AnnotationStore.InRoot(t.Asset))},AnnotationSnapshot.Revision);ReloadAnnotations();Status.Text="Đã lưu tên mẫu thành phiên bản mới, giữ ID và hình mẫu.";});
            Button(actions,"Ngừng dùng / khôi phục",()=>{var t=SelectedAnnotation??throw new InvalidOperationException("Chọn mẫu nhãn.");AnnotationStore.Retire(t.Id,!t.Retired,AnnotationSnapshot.Revision);ReloadAnnotations();});
            body.Children.Add(new TextBlock{Text="Dầm/móng: ATT TCK, TD, CD. Ký hiệu sàn: ATT CAO_DO, C_DAY_SAN. Hình mẫu/FIELD và tên block được giữ. Nét chỉ Polyline xuất riêng rộng 30 mm; nhãn đã xuất trong công trình không cập nhật khi sửa kho.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)});
            AnnotationWindow=new Window{Title="Kho kết cấu · Nhãn mặt bằng",Content=body,Width=840,Height=600,MinWidth=650,MinHeight=480,Resources=Resources,Background=Background,Foreground=Foreground,WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowActivated=!quiet,ShowInTaskbar=!quiet,Opacity=quiet?0:1};AnnotationWindow.Closed+=(s,e)=>{body.Children.Clear();AnnotationWindow=null;};ReloadAnnotations();AnnotationWindow.Show();
        }
        internal void ReloadAnnotations(){AnnotationSnapshot=AnnotationStore.Read();FilterAnnotations();}
        void FilterAnnotations(){if(AnnotationSnapshot==null)return;AnnotationList.ItemsSource=AnnotationSnapshot.Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).Where(t=>t.Group==(string)AnnotationGroup.SelectedValue).OrderBy(t=>t.Code).ToList();}
    }
}
