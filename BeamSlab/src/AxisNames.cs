using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.ApplicationServices;
namespace BeamSlab
{
 internal sealed class AxisNameRow
 {
  public int Index {get;set;}public string Name {get;set;}public string CadName {get;set;}public string Scope {get;set;}public string State {get;set;}public bool UseCad {get;set;}
 }
 internal static class AxisNames
 {
  internal static List<string> Resolve(Panel panel,List<Trace> axes,List<string> incoming,Dictionary<string,string> edits,List<string> warnings)
  {
   var result=axes.Select((a,i)=>i<incoming.Count?incoming[i]:null).ToList();var conflicts=new List<AxisNameRow>();
   for(int i=0;i<axes.Count;i++)
   {
    string key=AxisScope.Key(axes[i]);
    if(string.IsNullOrWhiteSpace(result[i])&&!panel.Plan.Axes.Any(a=>AxisScope.SameLine(a,axes[i])))warnings.Add("Trục mới chưa có tên ATT: "+(i+1)+". Kiểm tra trong bảng tên trục.");
    if(!edits.TryGetValue(key,out var manual))continue;
    if(!string.IsNullOrWhiteSpace(result[i])&&manual!=result[i])conflicts.Add(new AxisNameRow{Index=i,Name=manual,CadName=result[i],Scope="Tên sửa tay khác CAD"});
    result[i]=manual;
   }
   conflicts=conflicts.GroupBy(r=>AxisScope.Key(axes[r.Index])).Select(g=>g.First()).ToList();
   if(conflicts.Count>0)
   {
    var grid=Grid(conflicts,false);grid.Columns.Add(new DataGridTextColumn{Header="Tên CAD",Binding=new Binding("CadName"),IsReadOnly=true,Width=140});grid.Columns.Add(new DataGridCheckBoxColumn{Header="Lấy tên CAD",Binding=new Binding("UseCad"),Width=120});
    var body=new StackPanel{Margin=new Thickness(12)};body.Children.Add(new TextBlock{Text="Mặc định giữ tên đã sửa. Đánh dấu các dòng muốn lấy lại tên từ CAD.",TextWrapping=TextWrapping.Wrap});body.Children.Add(grid);
    var ok=new Button{Content="Áp dụng lựa chọn",Margin=new Thickness(0,10,0,0)};body.Children.Add(ok);var win=Window(panel,"Đối chiếu tên trục",body);ok.Click+=(s,e)=>{grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit();win.DialogResult=true;};
    if(Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(win)!=true)throw new OperationCanceledException("Chưa xác nhận cập nhật tên trục.");
    foreach(var row in conflicts){if(row.UseCad){edits.Remove(AxisScope.Key(axes[row.Index]));for(int i=0;i<axes.Count;i++)if(AxisScope.SameLine(axes[i],axes[row.Index]))result[i]=row.CadName;}else warnings.Add("Giữ tên "+row.Name+" thay cho "+row.CadName);}
   }
   return result;
  }
  static DataGrid Grid(IEnumerable<AxisNameRow> rows,bool editable)
  {
   var grid=new DataGrid{ItemsSource=rows,AutoGenerateColumns=false,CanUserAddRows=false,MinHeight=180,MaxHeight=390,SelectionMode=DataGridSelectionMode.Single};
   grid.Columns.Add(new DataGridTextColumn{Header="Tên trong add-in",Binding=new Binding("Name"){Mode=BindingMode.TwoWay},Width=150,IsReadOnly=!editable});
   grid.Columns.Add(new DataGridTextColumn{Header="Phạm vi / trạng thái",Binding=new Binding("Scope"),Width=280,IsReadOnly=true});return grid;
  }
  static Window Window(Panel panel,string title,object body)=>new Window{Title=title,Width=650,SizeToContent=SizeToContent.Height,Resources=panel.Resources,Background=panel.Background,Foreground=panel.Foreground,Content=body,WindowStartupLocation=WindowStartupLocation.CenterScreen};
  internal static void UpdateBeamLabels(Plan p)
  {
   foreach(var b in p.Beams)
   {
    int i=p.Axes.FindIndex(a=>AxisScope.SameLine(a,b.Route));if(i<0)continue;
    var crossings=p.Axes.Select((a,n)=>new{a,n}).Where(x=>!AxisScope.SameLine(x.a,b.Route)&&BeamConnections.Intersections(b.Route,x.a).Any(t=>t>=-.01&&t<=1.01)).OrderBy(x=>PlanGeometry.Parameter(b.Route,x.a.A));
    b.AxisLabel=p.AxisDisplayName(i)+" · "+string.Join("–",crossings.Select(x=>p.AxisDisplayName(x.n)).Distinct());
   }
  }
  internal static void Show(Panel panel)
  {
   if(panel.Plan.Axes.Count==0)throw new InvalidOperationException("Quét nhận trục trước.");
   var rows=panel.Plan.Axes.Select((a,i)=>new AxisNameRow{Index=i,Name=panel.Plan.AxisDisplayName(i),Scope=(panel.Plan.AxisIssueKeys.Contains(AxisScope.Key(a))?"Cần đối chiếu · ":"")+$"({a.A.X:0.##}; {a.A.Y:0.##}) → ({a.B.X:0.##}; {a.B.Y:0.##})"}).ToList();
   var grid=Grid(rows,true);var body=new StackPanel{Margin=new Thickness(12)};body.Children.Add(new TextBlock{Text="Chọn dòng để tô sáng đoạn trục trên preview. Sửa tên trong bảng; các đoạn cùng tuyến dùng cùng tên.",TextWrapping=TextWrapping.Wrap});body.Children.Add(grid);var error=new TextBlock{TextWrapping=TextWrapping.Wrap};body.Children.Add(error);var ok=new Button{Content="Lưu tên trục",Margin=new Thickness(0,10,0,0)};body.Children.Add(ok);var win=Window(panel,"Quản lý tên và phạm vi trục",body);
   grid.SelectionChanged+=(s,e)=>{panel.Preview.HighlightAxes.Clear();if(grid.SelectedItem is AxisNameRow row)panel.Preview.HighlightAxes.Add(AxisScope.Key(panel.Plan.Axes[row.Index]));panel.Preview.InvalidateVisual();};
   ok.Click+=(s,e)=>
   {
    try
    {
     grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit();
     if(rows.Any(r=>string.IsNullOrWhiteSpace(r.Name)))throw new InvalidOperationException("Tên trục không được để trống.");
     foreach(var changed in rows.Where(r=>r.Name.Trim()!=panel.Plan.AxisDisplayName(r.Index)).GroupBy(r=>AxisScope.Key(panel.Plan.Axes[r.Index])))
     {
      if(changed.Select(r=>r.Name.Trim()).Distinct().Count()>1)throw new InvalidOperationException("Một tuyến đang nhập nhiều tên khác nhau.");
      var name=changed.First().Name.Trim();foreach(var row in rows.Where(r=>AxisScope.Key(panel.Plan.Axes[r.Index])==changed.Key))row.Name=name;
     }
     foreach(var g in rows.GroupBy(r=>AxisScope.Key(panel.Plan.Axes[r.Index])))if(g.Select(r=>r.Name.Trim()).Distinct().Count()>1)throw new InvalidOperationException("Các đoạn cùng tuyến phải có cùng tên.");
     panel.Edit(p=>{while(p.AxisNames.Count<p.Axes.Count)p.AxisNames.Add(null);foreach(var row in rows){var name=row.Name.Trim();if(name!=panel.Plan.AxisDisplayName(row.Index)||p.AxisIssueKeys.Contains(AxisScope.Key(p.Axes[row.Index]))){p.AxisNameOverrides[AxisScope.Key(p.Axes[row.Index])]=name;}p.AxisNames[row.Index]=name;}p.AxisIssueKeys.Clear();p.AxisWarnings.Clear();UpdateBeamLabels(p);});win.Close();
    }catch(Exception ex){error.Text=ex.Message;}
   };
   win.Closed+=(s,e)=>{panel.Preview.HighlightAxes.Clear();panel.Preview.InvalidateVisual();};Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(win);
  }
  internal sealed class Head {internal Point Point;internal string Tag,Text;}
  internal static void ReadHeads(Entity entity,Transaction tx,Matrix3d parent,List<Head> heads,int depth=0)
  {
   if(depth>16)throw new InvalidOperationException("Block lồng quá sâu.");if(!(entity is BlockReference block))return;
   foreach(ObjectId id in block.AttributeCollection)
   {
    var a=(AttributeReference)tx.GetObject(id,OpenMode.ForRead);if(string.IsNullOrWhiteSpace(a.TextString))continue;var p=block.Position.TransformBy(parent);heads.Add(new Head{Point=new Point(p.X,p.Y),Tag=a.Tag,Text=a.TextString.Trim()});
   }
   var def=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);if(def.IsFromExternalReference)return;foreach(ObjectId id in def)if(tx.GetObject(id,OpenMode.ForRead) is Entity child)ReadHeads(child,tx,parent*block.BlockTransform,heads,depth+1);
  }
  internal static List<string> Match(Plan plan,IEnumerable<Head> source,double tolerance,List<string> warnings,HashSet<string> uncertain=null)
  {
   var values=Enumerable.Range(0,plan.Axes.Count).Select(_=>new HashSet<string>()).ToArray();
   foreach(var h in source)
   {
    var candidates=plan.Axes.Select((axis,i)=>new{axis,i,Distance=Math.Min((h.Point-axis.A).Length,(h.Point-axis.B).Length)}).Where(x=>x.Distance<=tolerance).OrderBy(x=>x.Distance).ToArray();
    if(candidates.Length==0){warnings.Add(h.Text+": không gần đầu trục");continue;}
    var best=candidates[0];if(candidates.Skip(1).Any(c=>!AxisScope.SameLine(c.axis,best.axis)&&Math.Abs(c.Distance-best.Distance)<1)){warnings.Add(h.Text+": có nhiều trục gần như nhau, cần sửa trong bảng");foreach(var c in candidates.Where(c=>Math.Abs(c.Distance-best.Distance)<1))uncertain?.Add(AxisScope.Key(c.axis));continue;}
    for(int i=0;i<plan.Axes.Count;i++)if(AxisScope.SameLine(plan.Axes[i],best.axis))values[i].Add(h.Text);
   }
   return values.Select((v,i)=>{if(v.Count>1){uncertain?.Add(AxisScope.Key(plan.Axes[i]));warnings.Add("Trục "+plan.AxisDisplayName(i)+": hai đầu khác tên ("+string.Join(", ",v)+")");return (string)null;}return v.SingleOrDefault();}).ToList();
  }
  internal static void Receive(Document doc,Panel panel)
  {
   if(panel.Plan.Axes.Count==0)throw new InvalidOperationException("Quét nhận trục trước khi ghép ATT.");var pick=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nQuét block ATT tên trục: "});if(pick.Status!=PromptStatus.OK)return;
   var heads=new List<Head>();using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction())foreach(var id in pick.Value.GetObjectIds())ReadHeads((Entity)tx.GetObject(id,OpenMode.ForRead),tx,Matrix3d.Identity,heads);
   if(heads.Count==0)throw new InvalidOperationException("Không tìm thấy ATT trong các block đã chọn.");
   var body=new StackPanel{Margin=new Thickness(12)};body.Children.Add(new TextBlock{Text="Chọn tag chứa tên trục. Dung sai tính từ điểm chèn block tới đầu đoạn trục.",TextWrapping=TextWrapping.Wrap});var tags=new ComboBox{ItemsSource=heads.Select(h=>h.Tag).Distinct().OrderBy(x=>x).ToArray(),SelectedIndex=0,MinHeight=30};if(!string.IsNullOrEmpty(panel.Plan.AxisAttTag)&&tags.Items.Contains(panel.Plan.AxisAttTag))tags.SelectedItem=panel.Plan.AxisAttTag;body.Children.Add(tags);double tolerance=1000;Panel.Number(body,"Dung sai ghép (mm)",tolerance,v=>tolerance=v);var error=new TextBlock{TextWrapping=TextWrapping.Wrap};body.Children.Add(error);var ok=new Button{Content="Nhận tên và đối chiếu"};body.Children.Add(ok);var win=Window(panel,"Nhận tên trục từ block ATT",body);
   ok.Click+=(s,e)=>{try{if(tolerance<=0||tolerance>10000)throw new InvalidOperationException("Dung sai phải từ 0 đến 10000 mm.");var local=heads.Where(h=>h.Tag==(string)tags.SelectedItem).Select(h=>new Head{Tag=h.Tag,Text=h.Text,Point=h.Point-(panel.Plan.Origin-new Point())});var warnings=new List<string>();var uncertain=new HashSet<string>();var incoming=Match(panel.Plan,local,tolerance,warnings,uncertain);var edits=new Dictionary<string,string>(panel.Plan.AxisNameOverrides);var names=Resolve(panel,panel.Plan.Axes,incoming,edits,warnings);panel.Edit(p=>{for(int i=0;i<names.Count;i++)if(string.IsNullOrWhiteSpace(names[i]))names[i]=p.AxisDisplayName(i);p.AxisNames=names;p.AxisAttTag=(string)tags.SelectedItem;p.AxisNameOverrides=edits;p.AxisWarnings=warnings;p.AxisIssueKeys=uncertain.ToList();UpdateBeamLabels(p);});win.Close();if(warnings.Count>0)MessageBox.Show(string.Join("\n",warnings.Distinct()),"Đối chiếu tên trục");}catch(Exception ex){error.Text=ex.Message;}};
   Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(win);
  }
 }
}
