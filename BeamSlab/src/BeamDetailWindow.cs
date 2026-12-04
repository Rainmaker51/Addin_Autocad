using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;
using StructuralDetails.Protocol;
namespace BeamSlab
{
 internal sealed class BeamExportRow
 {
  public bool Export {get;set;}=true;public string Group {get;set;}public string Code {get;set;}public string Role {get;set;}public string Mode {get;set;}
  public double B {get;set;}public double H {get;set;}double actualLength;public double Length {get=>BeamMeasures.DisplayLength(actualLength);set=>actualLength=value;}internal double ActualLength=>actualLength;public double Level {get;set;}public double Diameter {get;set;}=18;
  public double Dense {get;set;}=150;public double Normal {get;set;}=200;public double Support {get;set;}=220;public double Wing {get;set;}=200;
  public int Form {get;set;}public bool Flipped {get;set;}public string Status {get;set;}public string TemplateId {get;set;}public int? Revision {get;set;}
  internal BeamSection Section;internal Action<BeamExportRow> Choose;
 }
 internal sealed class SectionChoiceButton:Button
 {
  public SectionChoiceButton()
  {
   Background=Brushes.Transparent;BorderThickness=new Thickness(0);Padding=new Thickness(0);MinHeight=0;MinWidth=0;Width=68;Height=34;
   Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate>");
   ToolTip="Chọn dạng mặt cắt đại diện";DataContextChanged+=(s,e)=>Render();Click+=(s,e)=>{if(DataContext is BeamExportRow row){row.Choose?.Invoke(row);Render();}};
  }

  void Render(){if(DataContext is BeamExportRow row)Content=new SectionIcon{Form=row.Form,Mirror=row.Flipped^(row.Form==BeamExportData.Form(row.Section)&&(row.Section.LeftTop==null&&row.Section.RightTop!=null || row.Form==6&&row.Section.LeftTop>row.Section.RightTop)),Width=60,Height=30};}
 }
 internal sealed class SectionIcon:FrameworkElement
 {
  internal int Form=1;internal bool Mirror;
  protected override void OnRender(DrawingContext dc)
  {
   var pen=new Pen(Brushes.DeepPink,2.5);double x=ActualWidth*.5,y=8,b=ActualHeight-5,left=8,right=ActualWidth-8;
   if(Mirror)dc.PushTransform(new ScaleTransform(-1,1,ActualWidth/2,ActualHeight/2));
   dc.DrawLine(pen,new Point(x,y),new Point(x,b));
   if(new[]{1,2,4}.Contains(Form))dc.DrawLine(pen,new Point(left,y),new Point(x,y));
   if(new[]{3,5}.Contains(Form))dc.DrawLine(pen,new Point(left,b),new Point(x,b));
   if(Form==1)dc.DrawLine(pen,new Point(x,y),new Point(right,y));
   if(Form==4||Form==5)dc.DrawLine(pen,new Point(x,b),new Point(right,b));
   if(Form==6){dc.DrawLine(pen,new Point(left,y+12),new Point(x,y+12));dc.DrawLine(pen,new Point(x,y),new Point(right,y));}
   if(Mirror)dc.Pop();
   dc.DrawText(new FormattedText(Form.ToString(),System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(1,ActualHeight-15));
  }
 }
 internal sealed class BeamDetailWindow:Window
 {
  readonly Plan plan;readonly List<BeamExportRow> rows=new List<BeamExportRow>();readonly DataGrid table=new DataGrid();readonly TextBlock status=new TextBlock{TextWrapping=TextWrapping.Wrap};readonly TextBox root=new TextBox();
  internal List<Job> Jobs {get;private set;}internal string Directory {get;private set;}internal string RunDirectory {get;private set;}internal BeamExportSettings Settings {get;private set;}
  internal BeamDetailWindow(Panel panel)
  {
   plan=Plan.Copy(panel.Plan);Settings=Plan.Copy(plan.DetailSettings??new BeamExportSettings());Resources=panel.Resources;Background=panel.Background;Foreground=panel.Foreground;
   FontFamily=panel.FontFamily;FontSize=13;Title="Xuất chi tiết dầm · Kho kết cấu chi tiết";Width=1280;Height=760;MinWidth=950;MinHeight=620;WindowStartupLocation=WindowStartupLocation.CenterScreen;
   var layout=new DockPanel{Margin=new Thickness(12),Background=Background};Content=layout;
   var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
   header.Children.Add(new TextBlock{Text="Xuất chi tiết dầm từ kho kết cấu",FontSize=20});
   header.Children.Add(new TextBlock{Text="Chính: chi tiết toàn dầm, tai theo mẫu, đai a150/a200 · Phụ: mặt cắt, bấm hình chọn tai block mẫu · DK dùng chung",Margin=new Thickness(0,5,0,6)});
   try{root.Text=Settings.Root??Store.ConfiguredRoot();}catch{root.Text=Settings.Root??"";}header.Children.Add(root);
   var commands=new WrapPanel();header.Children.Add(commands);
   void Button(System.Windows.Controls.Panel target,string label,Action action){var b=new Button{Content=label,Margin=new Thickness(2)};b.Click+=(s,e)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};target.Children.Add(b);}
   Button(commands,"Chọn kho",()=>{using(var d=new System.Windows.Forms.FolderBrowserDialog{SelectedPath=root.Text})if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK){root.Text=d.SelectedPath;ReadLibrary();}});
   Button(commands,"Đọc lại mẫu",ReadLibrary);Button(commands,"Chọn mẫu cho dòng",()=>ChooseTemplate((BeamExportRow)table.SelectedItem));
   Button(commands,"Chọn tất cả",()=>{foreach(var r in rows)r.Export=true;table.Items.Refresh();});Button(commands,"Bỏ chọn",()=>{foreach(var r in rows)r.Export=false;table.Items.Refresh();});
   Button(commands,"Nhịp / gối dòng chọn",()=>EditSpans((BeamExportRow)table.SelectedItem));
   var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);footer.Children.Add(status);
   var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};footer.Children.Add(actions);
   var export=new Button{Content="Tạo chi tiết và chọn điểm đặt",Margin=new Thickness(3)};export.SetResourceReference(StyleProperty,"ToolPrimaryButton");actions.Children.Add(export);
   var cancel=new Button{Content="Đóng",Margin=new Thickness(3)};actions.Children.Add(cancel);bool running=false;
   cancel.Click+=(s,e)=>{if(running){System.IO.Directory.CreateDirectory(RunDirectory);File.WriteAllText(Path.Combine(RunDirectory,"cancel.flag"),"cancel");status.Text="Đang dừng xuất…";}else Close();};
   Closing+=(s,e)=>{if(running){e.Cancel=true;status.Text="Dùng Dừng xuất trước khi đóng.";}};
   Closed+=(s,e)=>{if(DialogResult!=true&&!string.IsNullOrEmpty(RunDirectory))DetailRunner.Clean(RunDirectory);};
   table.AutoGenerateColumns=false;table.CanUserAddRows=false;table.FrozenColumnCount=3;table.RowHeight=42;layout.Children.Add(table);
   table.Columns.Add(new DataGridCheckBoxColumn{Header="Xuất",Binding=new Binding("Export"),Width=42});
   void Col(string label,string property,double width,bool readOnly=false)=>table.Columns.Add(new DataGridTextColumn{Header=label,Binding=new Binding(property){Mode=BindingMode.TwoWay},Width=width,IsReadOnly=readOnly});
   Col("Mã","Code",75,true);Col("Loại dầm","Role",75,true);
   Col("Cách xuất","Mode",110,true);
   var factory=new FrameworkElementFactory(typeof(SectionChoiceButton));table.Columns.Add(new DataGridTemplateColumn{Header="Dạng mặt cắt",CellTemplate=new DataTemplate{VisualTree=factory},Width=80});
   Col("B","B",55,true);Col("H","H",55,true);Col("L (mm)","Length",85,true);Col("Cốt","Level",70,true);Col("DK","Diameter",55);Col("Gối mặc định","Support",90);Col("Mẫu / kiểm tra","Status",250,true);
   foreach(var group in BeamRoles.Ordered(plan).GroupBy(g=>g.First().Code).Select(g=>g.First()))
   {
    var b=group.First();var sections=BeamSection.Read(plan,group.Key);var section=sections.OrderByDescending(s=>s.Coverage).FirstOrDefault()??new BeamSection{Width=b.Width,Height=b.Depth,Top=b.Top};
    Settings.Overrides.TryGetValue(group.Key,out var saved);if(saved?.Representative!=null)section=sections.FirstOrDefault(s=>s.Signature==saved.Representative)??section;string role=BeamRoles.Role(plan,b);
    var row=new BeamExportRow{Group=group.Key,Code=b.Code,Role=role,Mode=role=="Chính"?"Chi tiết dọc":"Mặt cắt",B=section.Width,H=section.Height,Length=BeamConnections.Length(plan,group),Level=section.Top,
     Section=section,Form=role=="Chính"?1:saved?.Form??BeamExportData.Form(section),Flipped=saved?.Flipped??false,Diameter=b.Diameter??saved?.Diameter??(role=="Chính"?20:18),Dense=saved?.Dense??150,Normal=saved?.Normal??200,Support=saved?.Support??220,Wing=saved?.WingWidth??200,TemplateId=saved?.TemplateId,Revision=saved?.Revision,
     Export=panel.Selection.Count==0||plan.Beams.Any(m=>m.Code==b.Code&&panel.Selection.Contains(m.Id))};row.Choose=ChooseSection;rows.Add(row);
   }
   table.ItemsSource=rows;ReadLibrary();
   export.Click+=async(s,e)=>
   {
    try
    {
     if(!table.CommitEdit(DataGridEditingUnit.Cell,true)||!table.CommitEdit(DataGridEditingUnit.Row,true))throw new InvalidOperationException("Kiểm tra ô đang nhập.");
     Jobs=BuildJobs();running=true;header.IsEnabled=table.IsEnabled=export.IsEnabled=false;cancel.Content="Dừng xuất";
     if(!string.IsNullOrEmpty(RunDirectory))DetailRunner.Clean(RunDirectory);
     status.Text="Đang tạo "+Jobs.Count+" chi tiết; chưa chèn vào DWG…";RunDirectory=DetailRunner.NewRun();Directory=await DetailRunner.Run(Jobs,RunDirectory);
     // Keep the axis block from the warehouse recipe; BeamSpan carries only the plan axis name.
     running=false;DialogResult=true;
    }
    catch(Exception ex){status.Text=ex.Message;}
    finally{running=false;header.IsEnabled=table.IsEnabled=export.IsEnabled=true;cancel.Content="Đóng";}
   };
  }
  readonly Dictionary<string,List<BeamSpan>> editedSpans=new Dictionary<string,List<BeamSpan>>();readonly Dictionary<string,Tuple<double,double>> cantilevers=new Dictionary<string,Tuple<double,double>>();
  void EditSpans(BeamExportRow row)
  {
   if(row==null)throw new InvalidOperationException("Chọn một dòng dầm.");
   if(row.Role!="Chính")throw new InvalidOperationException("Dầm phụ chỉ xuất mặt cắt ngang.");
   var original=BeamExportData.Main(plan,row.Group,row.Support);var spans=editedSpans.TryGetValue(row.Group,out var existing)?Plan.Copy(existing):original.Spans;
   var grid=new DataGrid{ItemsSource=spans,AutoGenerateColumns=false,CanUserAddRows=true,MinHeight=220};
   foreach(var c in new[]{("Nhịp tim–tim","Length"),("Gối trái","LeftSupport"),("Gối phải","RightSupport"),("Trục trái","LeftAxis"),("Trục phải","RightAxis"),("B","B"),("H","H"),("Cốt","Level")})grid.Columns.Add(new DataGridTextColumn{Header=c.Item1,Binding=new Binding(c.Item2){Mode=BindingMode.TwoWay},Width=90});
   var kinds=new[]{new KeyValuePair<BeamSupportKind,string>(BeamSupportKind.Column,"Cột"),new KeyValuePair<BeamSupportKind,string>(BeamSupportKind.Beam,"Dầm đỡ")};
   foreach(var side in new[]{Tuple.Create("Loại gối trái","LeftKind"),Tuple.Create("Loại gối phải","RightKind")})grid.Columns.Add(new DataGridComboBoxColumn{Header=side.Item1,ItemsSource=kinds,DisplayMemberPath="Value",SelectedValuePath="Key",SelectedValueBinding=new Binding(side.Item2){Mode=BindingMode.TwoWay},Width=105});
   var form=new StackPanel{Margin=new Thickness(10)};form.Children.Add(new TextBlock{Text="Chỉ gối cột tạo gia cường/đai L thông thủy/4 làm tròn lên 100, đo từ mép cột. Gối dầm đỡ không tạo L/4 và không vẽ nét cột. Nhịp tim–tim <3000 dùng a150. Cột lấy từ layer cột; không tự suy ra từ giao trục.",TextWrapping=TextWrapping.Wrap});form.Children.Add(grid);
   var savedCantilevers=cantilevers.TryGetValue(row.Group,out var savedC)?savedC:Tuple.Create(original.LeftCantilever,original.RightCantilever);var leftC=new TextBox{Text=savedCantilevers.Item1.ToString(System.Globalization.CultureInfo.InvariantCulture)};var rightC=new TextBox{Text=savedCantilevers.Item2.ToString(System.Globalization.CultureInfo.InvariantCulture)};form.Children.Add(new TextBlock{Text="Công xôn trái (mm, 0 = không có)"});form.Children.Add(leftC);form.Children.Add(new TextBlock{Text="Công xôn phải (mm, 0 = không có)"});form.Children.Add(rightC);
   var error=new TextBlock{TextWrapping=TextWrapping.Wrap};form.Children.Add(error);var ok=new Button{Content="Lưu nhịp / gối"};form.Children.Add(ok);
   var win=new Window{Title="Nhịp / gối · "+row.Code,Width=850,SizeToContent=SizeToContent.Height,Content=form,Resources=Resources,Background=Background,Foreground=Foreground};
   ok.Click+=(s,e)=>{try{if(!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true))return;var check=new BeamDetailInput{Longitudinal=true,Spans=spans,LeftCantilever=double.Parse(leftC.Text,System.Globalization.CultureInfo.InvariantCulture),RightCantilever=double.Parse(rightC.Text,System.Globalization.CultureInfo.InvariantCulture)};check.Validate();editedSpans[row.Group]=spans;cantilevers[row.Group]=Tuple.Create(check.LeftCantilever,check.RightCantilever);row.Length=spans.Sum(x=>x.Length)+(check.LeftCantilever>0?check.LeftCantilever:spans.First().LeftSupport/2)+(check.RightCantilever>0?check.RightCantilever:spans.Last().RightSupport/2);table.Items.Refresh();win.Close();}catch(Exception ex){error.Text=ex.Message;}};
   Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(win);
  }
  void ChooseSection(BeamExportRow row)
  {
   if(row.Role=="Chính"){status.Text="Dầm chính giữ nguyên tai sàn của mẫu; mặt cắt tự chọn theo số hiệu gia cường.";return;}
   var form=new StackPanel{Margin=new Thickness(8)};var choices=new WrapPanel();form.Children.Add(choices);
   var preview=new SectionSketch{Height=160,Width=290};form.Children.Add(preview);
   var win=new Window{Title="Chọn mặt cắt đại diện · "+row.Code,Width=520,SizeToContent=SizeToContent.Height,Content=form,Resources=Resources,Background=Background,Foreground=Foreground};
   var profiles=BeamSection.Read(plan,row.Group);if(profiles.Count>1)
   {
    form.Children.Insert(0,new TextBlock{Text="Có "+profiles.Count+" dạng thực tế dọc dầm; mặc định lấy dạng dài nhất.",TextWrapping=TextWrapping.Wrap});
    var actual=new ComboBox{ItemsSource=profiles.Select((p,i)=>new{Index=i,Name=string.Join(", ",p.Ranges)}).ToList(),DisplayMemberPath="Name",SelectedIndex=profiles.IndexOf(row.Section)};form.Children.Insert(1,actual);
    actual.SelectionChanged+=(s,e)=>{if(actual.SelectedIndex>=0){row.Section=profiles[actual.SelectedIndex];row.B=row.Section.Width;row.H=row.Section.Height;row.Level=row.Section.Top;row.Form=BeamExportData.Form(row.Section);preview.Section=row.Section;preview.InvalidateVisual();}};
   }
   for(int i=1;i<=7;i++){int n=i;var button=new Button{Content=new SectionIcon{Form=n,Width=90,Height=55},Margin=new Thickness(3)};button.Click+=(s,e)=>{row.Form=n;preview.Section=SectionFor(row);preview.InvalidateVisual();};choices.Children.Add(button);}
   var mirror=new CheckBox{Content="Đảo tai trái / phải",IsChecked=row.Flipped,Margin=new Thickness(4)};form.Children.Add(mirror);
   mirror.Checked+=(s,e)=>{row.Flipped=true;preview.Section=SectionFor(row);preview.InvalidateVisual();};mirror.Unchecked+=(s,e)=>{row.Flipped=false;preview.Section=SectionFor(row);preview.InvalidateVisual();};
   preview.Section=SectionFor(row);var ok=new Button{Content="Dùng mặt cắt này",Margin=new Thickness(3)};form.Children.Add(ok);ok.Click+=(s,e)=>win.Close();
   Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(win);table.Items.Refresh();
  }
  BeamSection SectionFor(BeamExportRow row)
  {
   var input=Input(row);return new BeamSection{Width=row.B,Height=row.H,Top=row.Level,LeftTop=input.LeftLevel,RightTop=input.RightLevel,LeftDepth=input.LeftDepth,RightDepth=input.RightDepth};
  }
  BeamDetailInput Input(BeamExportRow r)
  {
   var s=r.Section;var input=new BeamDetailInput{PlanId=plan.Id,ComponentId=r.Group,Longitudinal=r.Mode=="Chi tiết dọc",SectionForm=r.Form,
    LeftLevel=s.LeftTop,RightLevel=s.RightTop,LeftDepth=s.LeftDepth??plan.SlabDepth,RightDepth=s.RightDepth??plan.SlabDepth,WingWidth=r.Wing,DenseSpacing=r.Dense,NormalSpacing=r.Normal};
   if(r.Form!=BeamExportData.Form(s))BeamExportData.SetForm(input,r.Form,r.Level,r.H);
   if(r.Flipped){var z=input.LeftLevel;input.LeftLevel=input.RightLevel;input.RightLevel=z;var d=input.LeftDepth;input.LeftDepth=input.RightDepth;input.RightDepth=d;}
   if(input.Longitudinal){var original=BeamExportData.Main(plan,r.Group,r.Support);input.Spans=editedSpans.TryGetValue(r.Group,out var spans)?Plan.Copy(spans):original.Spans;var c=cantilevers.TryGetValue(r.Group,out var saved)?saved:Tuple.Create(original.LeftCantilever,original.RightCantilever);input.LeftCantilever=c.Item1;input.RightCantilever=c.Item2;input.DenseSpacing=150;input.NormalSpacing=200;}
   return input;
  }
  Store Open(){var store=new Store(root.Text);var snapshot=store.Read();if(Settings.LibraryId!=null&&Settings.Root==root.Text&&Settings.LibraryId!=snapshot.LibraryId)throw new InvalidOperationException("Thư mục đã trỏ sang kho khác.");return store;}
  Match Match(Store store,Catalog snapshot,BeamExportRow r)
  {
   if(r.TemplateId!=null&&!snapshot.Items.Any(t=>t.Id==r.TemplateId&&(!r.Revision.HasValue||t.Revision==r.Revision)&&t.Recipe.GeometryRevision>=6)){r.TemplateId=null;r.Revision=null;}
   var compatible=Plan.Copy(snapshot);compatible.Items=compatible.Items.Where(t=>t.Category!="beam-slab"||t.Recipe.GeometryRevision>=6&&(r.Role!="Chính"||t.Recipe.BeamAssembly!=null)).ToList();
   if(r.Role=="Chính"&&!compatible.Items.Any(t=>t.Family=="beam-slab-line"))throw new InvalidOperationException("Nạp mẫu dầm chính đầy đủ bằng StructuralDetails 0.6.0 trước khi xuất.");
   return store.Select(compatible,new Query{Category="beam-slab",Family=r.Role=="Chính"?"beam-slab-line":"beam-slab-section",Form="any",B=r.B,H=r.H,BD=r.B,TemplateId=r.TemplateId,Revision=r.Revision});
  }
  void ReadLibrary()
  {
   try
   {
    var store=Open();var snapshot=store.Read();foreach(var row in rows)try{var hit=Match(store,snapshot,row);Input(row).Validate();row.Status=hit.Template.Code+" r"+hit.Template.Revision+" · "+hit.Status;}catch(Exception ex){row.Status=ex.Message;}
    status.Text="Đã đọc kho · "+snapshot.LibraryId;table.Items.Refresh();
   }catch(Exception ex){status.Text=ex.Message;}
  }
  void ChooseTemplate(BeamExportRow row)
  {
   if(row==null)throw new InvalidOperationException("Chọn một dòng.");var store=Open();var snapshot=store.Read();
   var choices=snapshot.Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).Where(t=>!t.Retired&&(t.Recipe.GeometryRevision>=6&&(row.Role!="Chính"||t.Recipe.BeamAssembly!=null))&&t.Family==(row.Mode=="Chi tiết dọc"?"beam-slab-line":"beam-slab-section")&&Math.Abs(t.BeamWidth-row.B)<.01).ToList();
   var pick=new ListBox{ItemsSource=choices,DisplayMemberPath="Name",MinHeight=180};var form=new StackPanel{Margin=new Thickness(10)};form.Children.Add(pick);var ok=new Button{Content="Chọn mẫu"};form.Children.Add(ok);
   var win=new Window{Title="Mẫu trong kho",Width=480,SizeToContent=SizeToContent.Height,Resources=Resources,Background=Background,Foreground=Foreground,Content=form};ok.Click+=(s,e)=>{if(pick.SelectedItem is Template t){row.TemplateId=t.Id;row.Revision=t.Revision;win.Close();}};
   Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(win);ReadLibrary();
  }
  static Template WorkerTemplate(Store store,Template template){var t=store.Resolve(template);t.Preview.Clear();return t;}
  internal List<Job> BuildJobs()
  {
   var store=Open();var snapshot=store.Read();var jobs=new List<Job>();
   foreach(var r in rows.Where(r=>r.Export))
   {
    var members=plan.Beams.Where(b=>b.Group==r.Group).ToArray();
    if(members.Select(b=>new{b.Width,b.Depth,b.Top}).Distinct().Count()>1&&r.Mode=="Mặt cắt")
     if(MessageBox.Show(r.Code+": dầm đổi tiết diện/cốt dọc tuyến. Xác nhận dùng một mặt cắt đại diện đã chọn?","Mặt cắt đại diện",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)throw new OperationCanceledException("Chưa xác nhận mặt cắt đại diện.");
    var hit=Match(store,snapshot,r);var input=Input(r);input.Validate();
    if(input.Longitudinal){var layout=BeamAssemblyLayout.Create(input,r.Diameter);r.Length=layout.End-layout.Start;}
    var values=new Dictionary<string,double>(hit.Template.Source){["B"]=r.B,["BD"]=r.B,["H"]=r.H,["L"]=r.ActualLength,["LEVEL"]=r.Level,["DK"]=r.Diameter,["Q"]=plan.Beams.Where(b=>b.Code==r.Code).Select(b=>b.Group).Distinct().Count(),["A"]=r.Dense};
    jobs.Add(new Job{Name="CT-"+(jobs.Count+1).ToString("000"),Code=r.Code,Asset=store.InRoot(hit.Template.Asset),AssetHash=hit.Template.AssetHash,Template=WorkerTemplate(store,hit.Template),Values=values,Beam=input});
    Settings.Overrides[r.Group]=new BeamDetailOverride{TemplateId=hit.Template.Id,Revision=hit.Template.Revision,Form=r.Form,Representative=r.Section.Signature,Flipped=r.Flipped,Diameter=r.Diameter,Dense=r.Dense,Normal=r.Normal,Support=r.Support,WingWidth=r.Wing,Mode=r.Mode};
    foreach(var group in plan.Beams.Where(b=>b.Code==r.Code).Select(b=>b.Group).Distinct())Settings.Overrides[group]=Plan.Copy(Settings.Overrides[r.Group]);
   }
   if(jobs.Count==0)throw new InvalidOperationException("Chọn ít nhất một dầm.");Settings.Root=root.Text;Settings.LibraryId=snapshot.LibraryId;return jobs;
  }
 }
}
