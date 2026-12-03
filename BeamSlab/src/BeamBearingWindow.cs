using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace BeamSlab
{
 internal static class BearingChoices
 {
  internal static void Show(Panel panel,string group)
  {
   var choices=panel.Plan.Beams.Where(b=>b.Group!=group).GroupBy(b=>b.Group).Select(g=>g.First()).OrderBy(b=>b.Code).ToArray();
   var list=new ListBox{ItemsSource=choices,DisplayMemberPath="Code",SelectionMode=SelectionMode.Multiple,Height=240};
   foreach(var item in choices.Where(b=>panel.Plan.Bearings.Any(link=>link.BeamGroup==group&&link.SupportGroup==b.Group)))list.SelectedItems.Add(item);
   var form=new StackPanel{Margin=new Thickness(12)};form.Children.Add(new TextBlock{Text="Chọn các tuyến thực sự đỡ dầm đang chọn. Giao với dầm khác không tự tạo gối; gối cột được đọc riêng từ layer cột.",TextWrapping=TextWrapping.Wrap});form.Children.Add(list);
   var message=new TextBlock{TextWrapping=TextWrapping.Wrap};form.Children.Add(message);var ok=new Button{Content="Lưu quan hệ dầm đỡ"};form.Children.Add(ok);
   var window=new Window{Title="Dầm đỡ",Width=440,SizeToContent=SizeToContent.Height,Content=form,Resources=panel.Resources,Background=panel.Background,Foreground=panel.Foreground};
   ok.Click+=(s,e)=>{var chosen=list.SelectedItems.Cast<Member>().Select(b=>b.Group).ToArray();if(panel.Plan.Bearings.Any(b=>b.SupportGroup==group&&chosen.Contains(b.BeamGroup))){message.Text="Không thể khai báo hai dầm đỡ lẫn nhau.";return;}panel.Edit(p=>{p.Bearings.RemoveAll(b=>b.BeamGroup==group);foreach(var target in chosen)p.Bearings.Add(new BeamBearing{BeamGroup=group,SupportGroup=target});});window.Close();};
   Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(window);
  }
 }
}
