using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 internal sealed class PlanTagWindow:Window
 {
  internal PlanTagSettings Settings;
  internal PlanTagWindow(Panel panel)
  {
   Settings=Plan.Copy(panel.Plan.TagSettings);Title="Block mặt bằng · Xuất một chiều";Width=660;SizeToContent=SizeToContent.Height;Resources=panel.Resources;Background=panel.Background;Foreground=panel.Foreground;
   var body=new StackPanel{Margin=new Thickness(12)};Content=body;var root=new TextBox{Text=Settings.Root??Store.ConfiguredRoot()};body.Children.Add(new TextBlock{Text="Kho chi tiết kết cấu"});body.Children.Add(root);
   var main=new ComboBox();var secondary=new ComboBox();var slab=new ComboBox();
   foreach(var item in new[]{Tuple.Create("Block dầm chính",main),Tuple.Create("Block dầm phụ",secondary),Tuple.Create("Block ký hiệu sàn",slab)}){body.Children.Add(new TextBlock{Text=item.Item1,Margin=new Thickness(0,10,0,4)});body.Children.Add(item.Item2);item.Item2.DisplayMemberPath="Name";item.Item2.SelectedValuePath="Id";}
   var error=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)};body.Children.Add(error);var actions=new WrapPanel();body.Children.Add(actions);
   void Read(){var store=new AnnotationStore(root.Text);var all=store.Latest().Where(t=>!t.Retired).ToArray();main.ItemsSource=secondary.ItemsSource=all.Where(t=>t.Group=="beam").ToArray();slab.ItemsSource=all.Where(t=>t.Group=="slab").ToArray();main.SelectedValue=Settings.BeamTemplate;secondary.SelectedValue=Settings.SecondaryTemplate;slab.SelectedValue=Settings.SlabTemplate;if(slab.SelectedIndex<0)slab.SelectedIndex=0;}
   void Button(string label,Action run){var b=new Button{Content=label,Margin=new Thickness(3)};actions.Children.Add(b);b.Click+=(s,e)=>{try{run();}catch(Exception ex){error.Text=ex.Message;}};}
   Button("Đọc mẫu",Read);Button("Lưu lựa chọn",()=>{if(main.SelectedItem==null||secondary.SelectedItem==null||slab.SelectedItem==null)throw new InvalidOperationException("Chọn đủ ba mẫu dầm chính, dầm phụ và ký hiệu sàn.");var store=new AnnotationStore(root.Text);Settings.Root=root.Text;Settings.LibraryId=store.Read().LibraryId;Settings.BeamTemplate=(string)main.SelectedValue;Settings.SecondaryTemplate=(string)secondary.SelectedValue;Settings.SlabTemplate=(string)slab.SelectedValue;DialogResult=true;});Button("Đóng",()=>Close());
   body.Children.Add(new TextBlock{Text="Chọn ba layer tương ứng tại Tài nguyên CAD. DK mặc định: dầm chính 20, dầm phụ 18. Block / FIELD giữ theo mẫu; các lần xuất độc lập.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)});try{Read();}catch(Exception ex){error.Text=ex.Message;}
  }
 }
}
