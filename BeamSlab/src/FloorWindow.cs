using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace BeamSlab
{
 internal sealed class FloorWindow:Window
 {
  internal readonly List<Plan> Plans;
  internal string SelectedId;
  internal FloorWindow(Panel panel)
  {
   Plans=Plan.Copy(panel.Saved);if(!Plans.Any(p=>p.Id==panel.Plan.Id))Plans.Add(Plan.Copy(panel.Plan));
   Title="Danh sách mặt bằng · Lưu trong DWG hiện tại";Width=810;Height=500;Resources=panel.Resources;Background=panel.Background;Foreground=panel.Foreground;
   var body=new DockPanel{Margin=new Thickness(12)};Content=body;
   var top=new TextBlock{Text="Nhập số tầng, cốt mặt sàn (mm) và chiều dày sàn (mm). Mỗi mặt bằng giữ riêng hình học, nguồn CAD và cấu hình xuất.",TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);
   var actions=new WrapPanel();DockPanel.SetDock(actions,Dock.Bottom);body.Children.Add(actions);var error=new TextBlock{TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(error,Dock.Bottom);body.Children.Add(error);
   var grid=new DataGrid{ItemsSource=Plans,AutoGenerateColumns=false,CanUserAddRows=false};body.Children.Add(grid);
   foreach(var c in new[]{Tuple.Create("Số tầng","FloorNumber",100),Tuple.Create("Tên mặt bằng","Name",230),Tuple.Create("Cốt mặt sàn (mm)","Top",150),Tuple.Create("Chiều dày (mm)","SlabDepth",130)})grid.Columns.Add(new DataGridTextColumn{Header=c.Item1,Binding=new Binding(c.Item2){Mode=BindingMode.TwoWay},Width=c.Item3,IsReadOnly=c.Item2=="Name"});
   void Button(string text,Action run){var b=new Button{Content=text,Margin=new Thickness(3)};b.Click+=(s,e)=>{try{run();}catch(Exception ex){error.Text=ex.Message;}};actions.Children.Add(b);}
   Button("Thêm mặt bằng",()=>{int n=1;while(Plans.Any(p=>p.FloorNumber==n))n++;var p=new Plan{FloorNumber=n,Name="Mặt bằng "+n};Plans.Add(p);grid.Items.Refresh();grid.SelectedItem=p;});
   Button("Lưu danh sách và mở dòng chọn",()=>
   {
    if(!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true))return;
    if(Plans.Any(p=>p.FloorNumber<1||p.SlabDepth<=0||double.IsNaN(p.Top)||double.IsInfinity(p.Top)||double.IsNaN(p.SlabDepth)||double.IsInfinity(p.SlabDepth))||Plans.GroupBy(p=>p.FloorNumber).Any(g=>g.Count()>1))throw new InvalidOperationException("Số tầng phải dương, không trùng; cốt / chiều dày phải hợp lệ.");
    foreach(var p in Plans)
    {
     var old=panel.Saved.FirstOrDefault(x=>x.Id==p.Id);p.Name="Mặt bằng "+p.FloorNumber;
     if(old!=null)foreach(var b in p.Beams.Where(b=>!b.IndependentTop&&Math.Abs(b.Top-old.Top)<.01))b.Top=p.Top;
     BeamClassification.Consolidate(p);PlanAutomation.BottomSlabs(p);
    }
    SelectedId=(grid.SelectedItem as Plan)?.Id??panel.Plan.Id;DialogResult=true;
   });
   Button("Đóng",()=>Close());grid.SelectedItem=Plans.FirstOrDefault(p=>p.Id==panel.Plan.Id);
  }
 }
}
