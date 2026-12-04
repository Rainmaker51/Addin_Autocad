using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.ApplicationServices;
namespace BeamSlab
{
 public sealed partial class Host
 {
  static void ReadColumns(Document doc,bool refresh,bool add=false)
  {
   var handles=panel.Plan.ColumnSources.ToList();
   if(!refresh||handles.Count==0)
   {
    var selected=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nChọn nét cột/block cột hoặc nền chứa layer cột: "});if(selected.Status!=PromptStatus.OK)return;
    handles=selected.Value.GetObjectIds().Select(id=>id.Handle.ToString()).ToList();
   }
   if(panel.Plan.ColumnFootprints.Count==0&&panel.Plan.ColumnSources.Count>0)handles.AddRange(panel.Plan.ColumnSources);
   foreach(var key in panel.Plan.ColumnFootprints.Keys.Where(k=>k.Split('+').Any(handles.Contains)).ToArray())handles.AddRange(key.Split('+'));
   handles=handles.Distinct().ToList();
   var curves=new List<(string Layer,Trace Curve)>();var signatures=new Dictionary<string,string>();
   var sourceCurves=new Dictionary<string,List<(string Layer,Trace Curve)>>();
   using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction())foreach(var handle in handles)
   {
    var id=Drawing.Resolve(doc.Database,handle);if(id.IsNull)throw new InvalidOperationException("Mất nguồn cột #"+handle+"; chọn lại layer cột.");
    var entity=(Entity)tx.GetObject(id,OpenMode.ForRead);var local=new List<(string Layer,Trace Curve)>();Drawing.ReadNested(entity,tx,Matrix3d.Identity,null,local);sourceCurves[handle]=local;curves.AddRange(local);signatures[handle]=Drawing.SourceSignature(entity,tx);
   }
   if(curves.Count==0)throw new InvalidOperationException("Nguồn cột cần có nét bao tiết diện khép kín, nằm trên mặt bằng.");
   void Apply(List<string> layers)
   {
    Prime(curves[0].Curve.A);
    var traces=curves.Where(c=>layers.Contains(c.Layer)).Select(c=>Plan.Copy(c.Curve)).ToList();Localize(traces,panel.Plan.Origin);var footprints=ColumnGeometry.Footprints(traces);
    if(footprints.Count==0)throw new InvalidOperationException("Không nhận được tiết diện cột kín trên layer đã chọn. Kiểm tra nét bao cột.");
    var bySource=sourceCurves.ToDictionary(k=>k.Key,k=>k.Value.Where(c=>layers.Contains(c.Layer)).Select(c=>Plan.Copy(c.Curve)).ToList());foreach(var list in bySource.Values)Localize(list,panel.Plan.Origin);
    var incoming=new Dictionary<string,List<List<Trace>>>();
    foreach(var loop in footprints)
    {
     var contributors=bySource.Where(s=>s.Value.Any(edge=>loop.Any(e=>AxisScope.SameLine(e,edge)&&AxisScope.OnSegment(edge,e.At(.5))||(e.A-edge.A).Length<.1&&(e.B-edge.B).Length<.1))).Select(s=>s.Key).OrderBy(h=>h).ToArray();
     var key=string.Join("+",contributors.Length>0?contributors:handles.OrderBy(h=>h).ToArray());if(!incoming.ContainsKey(key))incoming[key]=new List<List<Trace>>();incoming[key].Add(loop);
    }
    var warnings=new List<string>();
    panel.Edit(p=>{if(!add&&!refresh)foreach(var old in p.ColumnSources.Where(h=>!p.AxisSources.Contains(h)&&!p.BackgroundSources.Contains(h)))p.SourceSignatures.Remove(old);warnings=ColumnSources.Merge(p,incoming,handles,!add&&!refresh);p.ColumnSources=(add||refresh?p.ColumnSources.Concat(handles):handles).Distinct().ToList();p.ColumnLayers=(add?p.ColumnLayers.Concat(layers):layers).Distinct().ToList();foreach(var item in signatures)p.SourceSignatures[item.Key]=item.Value;});
    panel.Status.Text="Đã nhận / đối chiếu "+footprints.Count+" cột; tổng "+panel.Plan.Columns.Count+". Không di chuyển dầm.";
    if(warnings.Count>0)MessageBox.Show(string.Join("\n",warnings),"Cột chồng trùng cần đối chiếu");
   }
   if(refresh){Apply(panel.Plan.ColumnLayers.ToList());return;}
   var list=new ListBox{ItemsSource=curves.Select(c=>c.Layer).Distinct().OrderBy(x=>x).ToArray(),SelectionMode=System.Windows.Controls.SelectionMode.Multiple,Height=260};
   foreach(var layer in panel.Plan.ColumnLayers)list.SelectedItems.Add(layer);
   var form=new StackPanel{Margin=new Thickness(12)};form.Children.Add(new TextBlock{Text="Chọn layer chứa nét bao tiết diện cột. Nét bao kín xác định vị trí và bề rộng gối thực tế; giao trục không tự coi là cột.",TextWrapping=TextWrapping.Wrap});form.Children.Add(list);
   var error=new TextBlock{TextWrapping=TextWrapping.Wrap};form.Children.Add(error);var button=new Button{Content="Nhận tiết diện cột",Margin=new Thickness(0,10,0,0)};form.Children.Add(button);
   var window=new Window{Title=add?"Quét bổ sung cột":"Chọn layer cột",Width=480,SizeToContent=SizeToContent.Height,Content=form,Resources=panel.Resources,Background=panel.Background,Foreground=panel.Foreground};
   button.Click+=(s,e)=>{try{Apply(list.SelectedItems.Cast<string>().ToList());window.Close();}catch(Exception ex){error.Text=ex.Message;}};
   Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(window);
  }
 }
}
