using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.ApplicationServices;
namespace BeamSlab
{
 public sealed partial class Host
 {
  static void ChooseWallLayers(Document doc)
  {
   var curves=new List<(string Layer,Trace Curve)>();
   using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction())foreach(var handle in panel.Plan.BackgroundSources)
   {var id=Drawing.Resolve(doc.Database,handle);if(!id.IsNull)Drawing.ReadNested((Entity)tx.GetObject(id,OpenMode.ForRead),tx,Matrix3d.Identity,null,curves);}
   if(curves.Count==0)throw new InvalidOperationException("Gán nền CAD vào hệ trục trước khi chọn layer tường.");
   var list=new ListBox{ItemsSource=curves.Select(c=>c.Layer).Distinct().OrderBy(x=>x).ToArray(),SelectionMode=SelectionMode.Multiple,Height=260};
   foreach(var layer in panel.Plan.WallLayers)list.SelectedItems.Add(layer);
   var form=new StackPanel{Margin=new Thickness(12)};form.Children.Add(new TextBlock{Text="Chọn các layer chứa hai mép tường. Dầm theo tim tường chạy qua cửa tới dầm chặn, không tạo trùng dầm trục.",TextWrapping=TextWrapping.Wrap});form.Children.Add(list);
   var window=new Window{Title="Layer tường từ nền CAD",Width=480,SizeToContent=SizeToContent.Height,Content=form,Resources=panel.Resources,Background=panel.Background,Foreground=panel.Foreground};
   var button=new Button{Content="Dùng các layer đã chọn",Margin=new Thickness(0,10,0,0)};form.Children.Add(button);
   button.Click+=(s,e)=>{var layers=list.SelectedItems.Cast<string>().ToList();var lines=curves.Where(c=>layers.Contains(c.Layer)).Select(c=>Plan.Copy(c.Curve)).ToList();Localize(lines,panel.Plan.Origin);panel.Edit(p=>{p.WallLayers=layers;p.WallLines=lines;p.WallWarnings.Clear();});window.Close();};
   Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(window);
  }
 }
}
