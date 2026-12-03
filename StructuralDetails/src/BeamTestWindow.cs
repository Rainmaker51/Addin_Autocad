using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using StructuralDetails.Protocol;
namespace StructuralDetails
{
 public sealed partial class Host
 {
  static void ConfigureBeamTest()
  {
   panel.Read();if(panel.Draft.Recipe.Kind!="beam-section"&&panel.Draft.Recipe.Kind!="beam-line")throw new InvalidOperationException("Chọn mẫu mặt cắt hoặc chi tiết dọc dầm sàn.");
   var source=panel.Draft.Recipe.BeamExample??new BeamDetailInput{LeftLevel=3900,RightLevel=3750,SectionForm=6};var data=Protocol.Json.Copy(source);
   if(data.Spans.Count==0)data.Spans.Add(new BeamSpan{Length=4500,B=panel.Draft.Source["B"],H=panel.Draft.Source["H"],Level=3900});
   var form=new StackPanel{Margin=new Thickness(12)};form.Children.Add(new TextBlock{Text="Hình 1: T · 2: tai trái trên · 3: trái dưới · 4: lệch trên/dưới · 5: hai tai dưới · 6: lệch cốt · 7: không tai",TextWrapping=TextWrapping.Wrap});
   var mode=new ComboBox{ItemsSource=new[]{1,2,3,4,5,6,7},SelectedItem=data.SectionForm};form.Children.Add(mode);
   var fields=new Dictionary<string,TextBox>();
   void Field(string key,string label,double value){form.Children.Add(new TextBlock{Text=label});var t=new TextBox{Text=value.ToString(System.Globalization.CultureInfo.InvariantCulture)};fields[key]=t;form.Children.Add(t);}
   Field("left","Cốt sàn trái (mm)",data.LeftLevel??3900);Field("right","Cốt sàn phải (mm)",data.RightLevel??3900);
   Field("ld","Dày sàn trái (tham số, không ghi dim)",data.LeftDepth);Field("rd","Dày sàn phải (tham số, không ghi dim)",data.RightDepth);Field("wing","Bề rộng tai trên hình",data.WingWidth);Field("dense","Bước đai tăng cường",data.DenseSpacing);Field("normal","Bước đai giữa",data.NormalSpacing);
   if(panel.Draft.Recipe.Kind=="beam-line"){Field("lc","Công xôn trái: tim gối tới đầu ngoài (mm, 0 = không có)",data.LeftCantilever);Field("rc","Công xôn phải: tim gối tới đầu ngoài (mm, 0 = không có)",data.RightCantilever);form.Children.Add(new TextBlock{Text="Dầm chính b220, H/cốt đồng nhất; tai theo mẫu. L thông thủy/4 làm tròn lên 100, từ mép gối. Nhịp <3000 và công xôn a150; giữa nhịp A a200.",TextWrapping=TextWrapping.Wrap});}
   var grid=new DataGrid{ItemsSource=data.Spans,AutoGenerateColumns=false,CanUserAddRows=true,Height=140};foreach(var c in new[]{("Nhịp tim–tim","Length"),("Gối trái","LeftSupport"),("Gối phải","RightSupport")})grid.Columns.Add(new DataGridTextColumn{Header=c.Item1,Binding=new Binding(c.Item2){Mode=BindingMode.TwoWay},Width=140});form.Children.Add(grid);
   var error=new TextBlock{TextWrapping=TextWrapping.Wrap};form.Children.Add(error);var ok=new Button{Content="Lưu thông số thử"};form.Children.Add(ok);
   var window=new Window{Title="Thử tai sàn / nhiều nhịp",Width=530,MaxHeight=850,SizeToContent=SizeToContent.Height,Content=new ScrollViewer{Content=form},Resources=panel.Resources,Background=panel.Background,Foreground=panel.Foreground};
   ok.Click+=(s,e)=>{try
   {
    if(!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true))return;
    double N(string key)=>double.Parse(fields[key].Text.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture);
    data.SectionForm=(int)mode.SelectedItem;data.LeftDepth=N("ld");data.RightDepth=N("rd");data.WingWidth=N("wing");data.DenseSpacing=N("dense");data.NormalSpacing=N("normal");
    data.LeftLevel=new[]{1,2,3,4,5,6}.Contains(data.SectionForm)?(double?)N("left"):null;data.RightLevel=new[]{1,4,5,6}.Contains(data.SectionForm)?(double?)N("right"):null;
    foreach(var span in data.Spans){span.B=panel.Draft.Source["B"];span.H=panel.Draft.Source["H"];span.Level=3900;}
    data.Longitudinal=panel.Draft.Recipe.Kind=="beam-line";if(data.Longitudinal){data.LeftCantilever=N("lc");data.RightCantilever=N("rc");data.DenseSpacing=150;data.NormalSpacing=200;}data.Validate();panel.Draft.Recipe.BeamExample=data;panel.TestedStamp=null;window.Close();
   }catch(Exception ex){error.Text=ex.Message;}};
   Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(window);
  }
 }
}
