using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FoundationStrip
{
    internal sealed partial class Panel : UserControl
    {
        internal Project Draft=new Project{SharedNaming=true};
        internal Project Baseline=new Project();
        internal Preview Preview=new Preview();
        internal SectionPreview Cross=new SectionPreview();
        internal Border CrossCard;
        internal TextBlock Status=new TextBlock{TextWrapping=TextWrapping.Wrap};
        readonly ListBox errorsList=new ListBox{MaxHeight=100,Visibility=Visibility.Collapsed};
        internal bool Dirty;
        internal bool InputEdge;
        internal Action<string> Request;
        internal DataGrid List=new DataGrid{AutoGenerateColumns=false,IsReadOnly=false,SelectionMode=DataGridSelectionMode.Extended,MinHeight=160};
        readonly Dictionary<string,TextBox> fields=new Dictionary<string,TextBox>();
        readonly Dictionary<string,ComboBox> resources=new Dictionary<string,ComboBox>();
        readonly Dictionary<string,CheckBox> checks=new Dictionary<string,CheckBox>();
        readonly Stack<string> undo=new Stack<string>(),redo=new Stack<string>();
        readonly ComboBox side=new ComboBox{ItemsSource=new[]{"Cân","Lệch mở trái","Lệch mở phải"},SelectedIndex=0};
        readonly ComboBox shape=new ComboBox{ItemsSource=new[]{"Đế vát","Đế chữ nhật"},SelectedIndex=0};
        readonly ComboBox types=new ComboBox{ItemTemplate=NamedTemplate()};
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
        readonly HashSet<string> edited=new HashSet<string>();
        bool loading;
        Grid root;ColumnDefinition left,right;string localFile;
        internal Panel(Action<string> request,string settingsRoot=null)
        {
            Request=request;using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("FoundationStrip.Theme.xaml"))Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
            FontFamily=new System.Windows.Media.FontFamily("Segoe UI");FontSize=13;SetResourceReference(BackgroundProperty,"ToolBackground");SetResourceReference(ForegroundProperty,"ToolText");
            localFile=Path.Combine(settingsRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FoundationStrip"),"layout.json");
            root=new Grid();root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition());root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var heading=new StackPanel();heading.Children.Add(new TextBlock{Text="Móng & dầm kết cấu",FontSize=22,Margin=new Thickness(6,2,0,0)});heading.Children.Add(new TextBlock{Text="FoundationStrip 0.12.0 · Bản nháp → Áp dụng vào CAD",Margin=new Thickness(6,3,0,6)});BuildPlanHeader(heading);
            var toolbar=new WrapPanel();heading.Children.Add(toolbar);
            Button(toolbar,"Chọn lưới trục",()=>Request("grid-select"));Button(toolbar,"Quét nhận trục",()=>Request("grid-scan"));Button(toolbar,"Cập nhật trục",()=>Request("grid-refresh"));Button(toolbar,"Nền CAD",()=>Request("background"));Button(toolbar,"Lấy tuyến CAD",()=>Request("import"));Button(toolbar,"Chỉ tuyến CAD",()=>Request("points"));Button(toolbar,"Chọn móng CAD",()=>Request("pick"));Button(toolbar,"Đọc lại DWG",()=>Request("reload"));
            root.Children.Add(heading);
            var work=new Grid();left=new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star),MinWidth=290};right=new ColumnDefinition{Width=new GridLength(7,GridUnitType.Star),MinWidth=300};
            work.ColumnDefinitions.Add(left);work.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(7)});work.ColumnDefinitions.Add(right);
            try{if(File.Exists(localFile)){var ratio=Codec.Read<double>(File.ReadAllText(localFile));if(ratio>=0.2&&ratio<=0.75){left.Width=new GridLength(ratio,GridUnitType.Star);right.Width=new GridLength(1-ratio,GridUnitType.Star);}}}catch(IOException){}
            var tabs=new TabControl();editorTabs=tabs;var form=new StackPanel{Margin=new Thickness(6)};BuildSelectionHeader(form);
            tabs.Items.Add(new TabItem{Header="Thông số",Content=new ScrollViewer{Content=form}});
            var section=new StackPanel();var sectionCells=new AdaptiveFields();section.Children.Add(sectionCells);var typeBox=new Grid();typeBox.Children.Add(types);typePlaceholder=new TextBlock{Text="Chưa lưu loại tiết diện",IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,25,0),FontSize=11};typePlaceholder.SetResourceReference(ForegroundProperty,"ToolMuted");typeBox.Children.Add(typePlaceholder);types.SelectionChanged+=(s,e)=>{UpdateTypePlaceholder();if(!loading&&types.SelectedItem is Section t){LoadSection(t);var definition=Draft.DesignTypes.FirstOrDefault(d=>d.Group=="strip"&&d.Name==t.Name);if(definition!=null)Change(()=>{foreach(var f in Selected().Where(f=>f.Group=="strip"))definition.Apply(f);});}};
            Action<string,string,string> cell=(key,label,value)=>{var stack=new StackPanel();Field(stack,key,label,value);sectionCells.Add(stack);};
            cell("name","Tên loại","M1");sectionCells.Add("Dạng đế",shape);sectionCells.Add("Vị trí dầm",side);
            cell("width","Tổng rộng đế (mm)","1200");cell("beam","Rộng dầm (mm)","300");cell("height","Cao dầm từ đáy đế (mm)","600");cell("level","Cao độ đỉnh dầm (mm)","0");cell("edge","Dày mép đế (mm)","200");cell("root","Dày tại chân dầm (mm)","350");
            cell("lean","Dày lót (mm)","100");cell("overhang","Lót nhô cạnh ngang (mm)","100");
            Button(section,"Đảo phía lệch",()=>{side.SelectedIndex=side.SelectedIndex==1?2:side.SelectedIndex==2?1:0;ApplyFields();});
            Button(section,"Lưu thành loại mới",()=>EditDesignType(DesignType.From(Selected().FirstOrDefault()??new Footing{Section=ReadSection()}),true));
            stripEditor=new Expander{Header="Tinh chỉnh tiết diện / lót",IsExpanded=false,Content=section};form.Children.Add(stripEditor);BuildComponents(form);BuildBricks(form);
            var auto=new StackPanel();auto.Children.Add(new TextBlock{Text="Nhận trục trước. Chọn loại móng biên / giữa, kiểm tra khoảng cách mép cột và phạm vi trước khi bố trí.",TextWrapping=TextWrapping.Wrap});
            Button(auto,"Thiết lập / Bố trí móng tự động",()=>Request("grid-auto"),true);Button(auto,"Chọn đường bao móng",()=>Request("grid-boundary"));autoEditor=auto;
            var ends=new StackPanel();Field(ends,"code","Mã móng (chọn một móng)","");Field(ends,"startExtra","Đế nhô đầu (mm)","0");Field(ends,"endExtra","Đế nhô cuối (mm)","0");Field(ends,"leanStart","Lót nhô đầu từ đế (mm)","100");Field(ends,"leanEnd","Lót nhô cuối từ đế (mm)","100");Field(ends,"location","Vị trí / trục","");Field(ends,"note","Ghi chú","");
            form.Children.Add(new Expander{Header="Đầu cuối và ghi chú",Content=ends});
            var exact=new StackPanel();Field(exact,"ax","Đầu X (mm)","0");Field(exact,"ay","Đầu Y (mm)","0");Field(exact,"bx","Cuối X (mm)","5000");Field(exact,"by","Cuối Y (mm)","0");
            Button(exact,"Tạo tuyến theo tọa độ",()=>Add(new V(Number("ax"),Number("ay")),new V(Number("bx"),Number("by"))));
            Button(exact,"Đặt tọa độ cho móng chọn",()=>Change(()=>{var f=One();f.A=new V(Number("ax"),Number("ay"));f.B=new V(Number("bx"),Number("by"));}));
            Field(exact,"dx","Dịch X (mm)","0");Field(exact,"dy","Dịch Y (mm)","0");Field(exact,"angle","Góc xoay quanh đầu tuyến (độ)","90");
            Field(exact,"labelX","Mã dịch dọc tuyến (mm)","0");Field(exact,"labelY","Mã dịch vuông góc tuyến (mm)","250");Field(exact,"dimX","Dim dịch dọc tuyến (mm)","0");Field(exact,"dimY","Dim dịch vuông góc tuyến (mm)","500");
            Button(exact,"Dịch móng chọn",()=>Change(()=>{var d=new V(Number("dx"),Number("dy"));foreach(var f in Selected()){f.A+=d;f.B+=d;}}));
            Button(exact,"Xoay móng chọn",()=>Change(()=>{double a=Number("angle")*Math.PI/180;foreach(var f in Selected()){var d=f.B-f.A;f.B=f.A+new V(d.X*Math.Cos(a)-d.Y*Math.Sin(a),d.X*Math.Sin(a)+d.Y*Math.Cos(a));}}));
            Button(exact,"Tách tại vị trí đổi tiết diện / cao độ",Split);
            Button(exact,"Giao T: cuối nhánh → dầm chính",()=>Join(false));Button(exact,"Giao T: đầu nhánh → dầm chính",()=>Join(true));
            exact.Children.Add(new TextBlock{Text="Chọn đúng 2 móng: móng chọn đầu là nhánh, dòng chọn sau là dầm chính.",TextWrapping=TextWrapping.Wrap});
            form.Children.Add(new Expander{Header="Chỉnh hình học / giao móng",Content=exact});
            var display=new StackPanel();Field(display,"scale","Tỷ lệ thể hiện 1 :","50");
            Check(display,"Dim chiều dài",true,v=>{Draft.ShowDim=v;Preview.InvalidateVisual();});Check(display,"Mã và loại móng",true,v=>{Draft.ShowLabel=v;Preview.InvalidateVisual();});Check(display,"Bê tông lót",true,v=>{Draft.ShowLean=v;Preview.ShowLean=v;Preview.InvalidateVisual();});Check(display,"Đường vát",true,v=>{Draft.ShowSlope=v;Preview.InvalidateVisual();});Check(display,"Bảng thống kê CAD",true,v=>Draft.ShowTable=v);
            Check(display,"Tim dầm",true,v=>{Draft.ShowBeamCenter=v;Preview.Model.ShowBeamCenter=v;Preview.InvalidateVisual();});displayEditor=display;work.Children.Add(tabs);
            BuildTypeManager(tabs);
            var lib=new StackPanel{Margin=new Thickness(6)};Button(lib,"Đọc lại thư viện",()=>Request("library"));
            foreach(var spec in Library.Specs){lib.Children.Add(new TextBlock{Text=spec.Label,Margin=new Thickness(0,8,0,2)});var combo=new ComboBox{IsTextSearchEnabled=true,MinWidth=240};resources[spec.Role]=combo;lib.Children.Add(combo);combo.SelectionChanged+=(s,e)=>{if(loading)return;if(combo.SelectedItem is Binding value){Draft.Bindings[spec.Role]=Codec.Clone(value);Dirty=true;}};}
            Button(lib,"Lưu lựa chọn thư viện",()=>Request("save-library"));
            lib.Children.Add(new TextBlock{Text="Chọn bằng mã / tên. Thiếu tài nguyên sẽ chặn thao tác phụ thuộc. Lựa chọn dùng ID kho; không thay thế bằng tài nguyên cùng tên.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)});
            tabs.Items.Add(new TabItem{Header="Tài nguyên CAD",Content=new ScrollViewer{Content=lib}});
            foreach(TabItem tab in tabs.Items){tab.Padding=new Thickness(5,4,5,4);tab.FontSize=12;}
            var splitter=new GridSplitter{Width=7,HorizontalAlignment=HorizontalAlignment.Stretch};Grid.SetColumn(splitter,1);work.Children.Add(splitter);splitter.DragCompleted+=(s,e)=>SaveLayout();
            var visual=new Grid();visual.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});visual.RowDefinitions.Add(new RowDefinition());visual.RowDefinitions.Add(new RowDefinition{Height=new GridLength(180)});
            var tools=new WrapPanel();foreach(var mode in new[]{new[]{"select","Chọn"},new[]{"move","Di chuyển"},new[]{"label","Kéo mã"},new[]{"dim","Kéo dim"}})Button(tools,mode[1],()=>{Preview.Mode=mode[0];Preview.InvalidateVisual();});
            Button(tools,"Vừa khung",()=>Preview.Fit());Button(tools,"Đến móng chọn",()=>Preview.Fit(Selected()));
            DrawMenu(tools,"Vẽ Móng ▾",new[]{"Móng Băng","Móng Đơn","Móng Gạch"},new Action[]{()=>ChooseDrawType("strip"),()=>ChooseDrawType("pad"),()=>ChooseDrawType("brick")});
            DrawMenu(tools,"Vẽ Dầm ▾",new[]{"Vẽ Dầm","Dầm Chân Thang","Dầm theo điểm CAD"},new Action[]{()=>ChooseDrawType("beam"),()=>ChooseDrawType("stair"),()=>ChooseDrawType("beam",true)});
            Button(tools,"Bố trí tự động",()=>ShowToolWindow("Bố trí theo hệ trục",autoEditor));Button(tools,"Thể hiện",()=>ShowToolWindow("Thiết lập bản vẽ",displayEditor));
            Check(tools,"Bắt điểm",true,v=>Preview.Snap=v);Check(tools,"Khóa phương",true,v=>Preview.Ortho=v);Check(tools,"Nền",true,v=>{Preview.ShowBackground=v;Preview.InvalidateVisual();});Check(tools,"Tuyến nhập là mép ngoài dầm",false,v=>InputEdge=v);
            Check(tools,"Trục",true,v=>{Draft.ShowAxes=v;Preview.InvalidateVisual();});Check(tools,"Dim trục",true,v=>{Draft.ShowAxisDimensions=v;Preview.InvalidateVisual();});
            groupFilter.MinWidth=130;groupFilter.SelectionChanged+=(s,e)=>{if(!loading){Preview.Selected.Clear();Refresh();Pick();}};tools.Children.Add(groupFilter);visual.Children.Add(tools);var viewport=new Grid{ClipToBounds=true};viewport.Children.Add(Preview);
            var crossBox=new StackPanel();var crossTitle=new DockPanel();var collapse=new Button{Content="−",Width=26,Height=24,Padding=new Thickness(0)};DockPanel.SetDock(collapse,Dock.Right);crossTitle.Children.Add(collapse);crossTitle.Children.Add(new TextBlock{Text="Tiết diện đang chọn",FontSize=11,VerticalAlignment=VerticalAlignment.Center});crossBox.Children.Add(crossTitle);crossBox.Children.Add(Cross);collapse.Click+=(s,e)=>{Cross.Visibility=Cross.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;collapse.Content=Cross.Visibility==Visibility.Visible?"−":"+";};
            CrossCard=new Border{Child=crossBox,Width=210,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(8),Padding=new Thickness(4),BorderThickness=new Thickness(1),Visibility=Visibility.Collapsed};CrossCard.SetResourceReference(Border.BackgroundProperty,"ToolSurface");CrossCard.SetResourceReference(Border.BorderBrushProperty,"ToolBorder");viewport.Children.Add(CrossCard);Grid.SetRow(viewport,1);visual.Children.Add(viewport);
            ConfigureTable();
            List.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);List.SelectionChanged+=(s,e)=>{if(loading)return;Preview.Selected=new HashSet<string>(List.SelectedItems.Cast<Footing>().Select(f=>f.Id));Pick();Preview.InvalidateVisual();};Grid.SetRow(List,2);visual.Children.Add(List);Grid.SetColumn(visual,2);work.Children.Add(visual);Grid.SetRow(work,1);root.Children.Add(work);
            var footer=new StackPanel{Margin=new Thickness(6)};footer.Children.Add(Status);footer.Children.Add(errorsList);errorsList.SelectionChanged+=(s,e)=>{if(errorsList.SelectedItem is string message){Preview.Selected=new HashSet<string>(Draft.Footings.Where(f=>message.Contains(f.Code+":")||message.Contains(f.Code+" /")||message.Contains("/ "+f.Code)).Select(f=>f.Id));Preview.SelectionChanged();if(Selected().Count>0)Preview.Fit(Selected());}};
            var actions=new WrapPanel();Button(actions,"Hoàn tác",()=>History(false));Button(actions,"Làm lại",()=>History(true));Button(actions,"Xóa móng chọn",()=>Change(()=>Draft.Footings.RemoveAll(f=>Preview.Selected.Contains(f.Id))));Button(actions,"Xóa toàn bộ để làm lại",()=>Request("clear-all"));Button(actions,"Khôi phục hình",()=>Request("restore"));Button(actions,"Đánh số lại",Renumber);Button(actions,"Kiểm tra",CheckDraft);Button(actions,"Xuất Excel",()=>Request("excel"));Button(actions,"Xuất chi tiết",()=>Request("details"));Button(actions,"Thông số mở rộng",()=>SetExtendedColumns(!extendedColumns));Button(actions,"Đặt vị trí CAD",()=>Request("place"));Button(actions,"Áp dụng vào CAD",()=>Request("apply"),true);footer.Children.Add(actions);Grid.SetRow(footer,2);root.Children.Add(footer);Content=root;
            Preview.Edit=a=>Change(a);Preview.Draw=(a,b)=>{try{if(Preview.Mode=="draw-brick")AddBrick(a,b);else if(Preview.Mode=="draw-stair")AddComponent(a,b,"stair");else Add(a,b,Preview.Mode=="draw-beam");}catch(Exception ex){Status.Text=ex.Message;}};Preview.Place=p=>{try{AddPad(p);}catch(Exception ex){Status.Text=ex.Message;}};Preview.SelectionChanged=()=>{loading=true;List.SelectedItems.Clear();foreach(var f in Selected())List.SelectedItems.Add(f);loading=false;Pick();};
            Preview.PreviewMouseDown+=(s,e)=>{try{if(timer.IsEnabled)Flush();}catch(Exception ex){Status.Text=ex.Message;e.Handled=true;}};List.PreviewMouseDown+=(s,e)=>{try{if(timer.IsEnabled)Flush();}catch(Exception ex){Status.Text=ex.Message;e.Handled=true;}};
            timer.Tick+=(s,e)=>{timer.Stop();ApplyFields();};
            foreach(var item in fields.Where(x=>!new[]{"ax","ay","bx","by","dx","dy","angle"}.Contains(x.Key))){var key=item.Key;item.Value.TextChanged+=(s,e)=>Queue(key);}side.SelectionChanged+=(s,e)=>Queue("side");shape.SelectionChanged+=(s,e)=>Queue("shape");
            fields["name"].IsReadOnly=true;
            Refresh();
        }
        void Queue(string key){if(!loading){edited.Add(key);timer.Stop();timer.Start();}}
        internal void Flush(){CommitTable();if(timer.IsEnabled){timer.Stop();ApplyFields(true);}CommitComponentPresets();var errors=Draft.Validate();if(errors.Count>0)throw new InvalidOperationException(string.Join("\n",errors));}
        internal void Stop(){timer.Stop();SaveLayout();}
        void SaveLayout(){try{Directory.CreateDirectory(Path.GetDirectoryName(localFile));File.WriteAllText(localFile,Codec.Write(left.ActualWidth/(left.ActualWidth+right.ActualWidth)));}catch(IOException){}}
        internal void Set(Project p){componentTouched.Clear();timer.Stop();edited.Clear();Draft=Codec.Clone(p);if(Draft.DrawTypeIds==null)Draft.DrawTypeIds=new Dictionary<string,string>();TypeLibrary.Migrate(Draft);Baseline=Codec.Clone(p);undo.Clear();redo.Clear();Preview.Selected.Clear();loading=true;fields["scale"].Text=p.Scale.ToString("R",CultureInfo.InvariantCulture);foreach(var item in new Dictionary<string,bool>{{"Dim chiều dài",p.ShowDim},{"Mã và loại móng",p.ShowLabel},{"Bê tông lót",p.ShowLean},{"Đường vát",p.ShowSlope},{"Bảng thống kê CAD",p.ShowTable},{"Tim dầm",p.ShowBeamCenter},{"Trục",p.ShowAxes},{"Dim trục",p.ShowAxisDimensions}})checks[item.Key].IsChecked=item.Value;Preview.ShowLean=p.ShowLean;loading=false;Dirty=p.NeedsApply;RefreshBricks();LoadComponentPresets();Refresh();Pick();Preview.Fit();}
        internal void SetResources(List<Binding> options,Dictionary<string,Binding> saved)
        {
            loading=true;try{Draft.Bindings=saved;foreach(var spec in Library.Specs){var combo=resources[spec.Role];combo.ItemsSource=options.Where(o=>o.Kind==spec.Kind).ToList();Binding key;Draft.Bindings.TryGetValue(spec.Role,out key);combo.SelectedItem=options.FirstOrDefault(o=>key!=null&&o.SourceId==key.SourceId&&o.Kind==key.Kind&&o.Id==key.Id);}}finally{loading=false;}
        }
        internal bool Change(Action action,bool normalize=true)
        {
            var before=Codec.Write(Draft);try{action();if(normalize)Draft.Normalize();var errors=Draft.Validate();if(errors.Count>0)throw new InvalidOperationException(string.Join("\n",errors));if(before!=Codec.Write(Draft)){undo.Push(before);redo.Clear();Dirty=true;}Refresh();Pick();return true;}
            catch(Exception e){Draft=Codec.Read<Project>(before);Refresh();Status.Text=e.Message;return false;}
        }
        void History(bool forward){timer.Stop();componentEdited=false;edited.Clear();var from=forward?redo:undo;var to=forward?undo:redo;if(from.Count==0)return;to.Push(Codec.Write(Draft));Draft=Codec.Read<Project>(from.Pop());Draft.Revision=Baseline.Revision;Dirty=true;RefreshBricks();LoadComponentPresets();Refresh();Pick();}
        internal Section ReadSection()
        {
            var s=new Section{Name=fields["name"].Text.Trim(),Width=Number("width"),Beam=Number("beam"),Height=Number("height"),Edge=Number("edge"),Root=shape.SelectedIndex==0?Number("root"):Number("edge"),Level=Number("level"),Lean=Number("lean"),Overhang=Number("overhang"),Sloped=shape.SelectedIndex==0,Side=side.SelectedIndex==1?1:side.SelectedIndex==2?-1:0};var error=s.Validate();if(error!=null)throw new InvalidOperationException(error);return s;
        }
        internal void Automatic()
        {
            var grid=Draft.Grid;if(grid==null)throw new InvalidOperationException("Chọn lưới trục hoặc Quét nhận trục trước.");
            var choices=Draft.Types.Select(s=>s.Copy()).ToList();var current=ReadSection();if(!choices.Any(s=>s.Name==current.Name))choices.Insert(0,current);if(choices.Count==0)choices.Add(current);
            var form=new StackPanel{Margin=new Thickness(14)};var win=new Window{Title="Bố trí móng trên hệ trục",Width=510,SizeToContent=SizeToContent.Height,Resources=Resources,Background=Background,Foreground=Foreground,FontSize=13,FontFamily=FontFamily,Content=form,WindowStartupLocation=WindowStartupLocation.CenterScreen};
            form.Children.Add(new TextBlock{Text=grid.Name+" · "+grid.Axes.Count+" trục\nMóng biên mở đế vào trong; móng giữa cân. Bố trí chỉ thay đổi bản nháp.",TextWrapping=TextWrapping.Wrap});
            Func<string,ComboBox> picker=label=>{form.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,10,0,2)});var combo=new ComboBox{ItemsSource=choices,DisplayMemberPath="Name",SelectedIndex=0};form.Children.Add(combo);return combo;};
            var edge=picker("Loại tiết diện móng biên");var middle=picker("Loại tiết diện móng giữa");
            form.Children.Add(new TextBlock{Text="Khoảng cách từ trục đến mép ngoài cột (mm). Tim dầm được dịch để mép ngoài dầm bám mép cột. Không nhập 0 trừ khi trục chính là mép cột.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,4)});
            form.Children.Add(new TextBlock{Text="Mép cột theo phương X (cho trục gần đứng)"});var fx=new TextBox{Text=grid.SimpleColumnFaces?grid.ColumnHalfX.ToString("R",CultureInfo.InvariantCulture):""};form.Children.Add(fx);
            form.Children.Add(new TextBlock{Text="Mép cột theo phương Y (cho trục gần ngang)"});var fy=new TextBox{Text=grid.SimpleColumnFaces?grid.ColumnHalfY.ToString("R",CultureInfo.InvariantCulture):""};form.Children.Add(fy);
            form.Children.Add(new TextBlock{Text=grid.SimpleColumnFaces?"Đã gợi ý từ cột Axis đồng đều, đặt tâm trục. Kiểm tra lại trước khi bố trí.":"Chưa có dữ liệu mép cột đồng đều đáng tin cậy. Nhập khoảng cách thực tế; với cột lệch/khác kích thước hãy chỉnh từng móng sau bố trí.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)});
            var overwrite=new CheckBox{Content="Cập nhật cả móng tự động đã chỉnh riêng",IsChecked=false,Margin=new Thickness(0,10,0,4)};form.Children.Add(overwrite);form.Children.Add(new TextBlock{Text="Mặc định giữ móng đã chỉnh riêng và mã đã có. Các móng vẽ thủ công được giữ. Đường bao mặc định là các trục ngoài cùng; mặt bằng lõm cần Chọn đường bao móng theo trục.",TextWrapping=TextWrapping.Wrap});
            var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};form.Children.Add(status);var ok=new Button{Content="Bố trí trên preview",Margin=new Thickness(0,12,0,0)};ok.SetResourceReference(StyleProperty,"ToolPrimaryButton");form.Children.Add(ok);
            ok.Click+=(s,e)=>{try{double x=double.Parse(fx.Text,CultureInfo.InvariantCulture),y=double.Parse(fy.Text,CultureInfo.InvariantCulture);int kept=0;if(Change(()=>kept=grid.Rebuild(Draft,(Section)edge.SelectedItem,(Section)middle.SelectedItem,x,y,overwrite.IsChecked==true))){Preview.Fit();Status.Text="Đã bố trí "+Draft.Footings.Count+" móng trong bản nháp; giữ "+kept+" móng đã chỉnh riêng. Kiểm tra rồi Áp dụng vào CAD.";win.Close();}else status.Text=Status.Text;}catch(Exception ex){status.Text=ex.Message;}};
            Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(win);
        }
        void ApplyFields(bool strict=false)
        {
            if(loading)return;try{var section=ReadSection();Cross.Section=section;Cross.InvalidateVisual();double scale=Number("scale");if(scale<=0)throw new InvalidOperationException("Tỷ lệ phải > 0.");
                var selected=Selected();var changes=new HashSet<string>(edited);
                var sectionFields=new Dictionary<string,string>{{"name","Name"},{"width","Width"},{"beam","Beam"},{"height","Height"},{"edge","Edge"},{"root","Root"},{"level","Level"},{"lean","Lean"},{"overhang","Overhang"},{"side","Side"},{"shape","Sloped"}};
                bool ok=Change(()=>{Draft.Scale=scale;foreach(var f in selected){
                    if(f.Group=="strip")foreach(var kv in sectionFields.Where(kv=>changes.Contains(kv.Key))){var property=typeof(Section).GetProperty(kv.Value);property.SetValue(f.Section,property.GetValue(section,null),null);}
                    if(f.Group=="strip"&&!f.Section.Sloped)f.Section.Root=f.Section.Edge;
                    if(changes.Contains("startExtra"))f.StartExtra=Number("startExtra");if(changes.Contains("endExtra"))f.EndExtra=Number("endExtra");if(changes.Contains("leanStart"))f.LeanStart=Number("leanStart");if(changes.Contains("leanEnd"))f.LeanEnd=Number("leanEnd");
                    if(changes.Contains("location"))f.Location=fields["location"].Text;if(changes.Contains("note"))f.Note=fields["note"].Text;
                    f.LabelOffset=new V(changes.Contains("labelX")?Number("labelX"):f.LabelOffset.X,changes.Contains("labelY")?Number("labelY"):f.LabelOffset.Y);f.DimOffset=new V(changes.Contains("dimX")?Number("dimX"):f.DimOffset.X,changes.Contains("dimY")?Number("dimY"):f.DimOffset.Y);
                    if(changes.Contains("code")&&Draft.SharedNaming)throw new InvalidOperationException("Mã đang tự đánh theo trục và cấu tạo; dùng Đánh số lại để cập nhật.");if(changes.Contains("code")&&selected.Count==1&&!string.IsNullOrWhiteSpace(fields["code"].Text))f.Code=fields["code"].Text.Trim();
                }});if(ok)edited.Clear();else if(strict)throw new InvalidOperationException(Status.Text);
            }catch(Exception e){Status.Text=e.Message;if(strict)throw;}
        }
        internal Footing Create(V a,V b,bool beamOnly=false){if(beamOnly)return CreateComponent(a,b,"beam");var section=ReadSection();if((b-a).Length<1)throw new InvalidOperationException("Tuyến phải dài ít nhất 1 mm.");if(InputEdge&&!beamOnly){if(section.Side==0)throw new InvalidOperationException("Chọn phía móng lệch khi nhập theo mép ngoài dầm.");var offset=(b-a).Unit().Normal()*(section.Side*section.Beam/2);a+=offset;b+=offset;}var f=new Footing{A=a,B=b,Section=section,StartExtra=Number("startExtra"),EndExtra=Number("endExtra"),LeanStart=Number("leanStart"),LeanEnd=Number("leanEnd"),Location=fields["location"].Text,Note=fields["note"].Text};AttachDrawType(f);return f;}
        internal void Add(V a,V b,bool beamOnly=false){if(beamOnly){AddComponent(a,b,"beam");return;}Flush();Change(()=>{var f=Create(a,b,beamOnly);Draft.Number(f);Draft.Footings.Add(f);});}
        void SaveType(){var section=ReadSection();Change(()=>{Draft.Types.RemoveAll(t=>t.Name==section.Name);Draft.Types.Add(section.Copy());var type=Draft.DesignTypes.FirstOrDefault(t=>t.Group=="strip"&&t.Name==section.Name);if(type==null){type=new DesignType{Name=section.Name,Section=section.Copy()};Draft.DesignTypes.Add(type);}else type.Section=section.Copy();foreach(var f in Draft.Footings.Where(f=>f.Group=="strip"&&(f.DesignTypeId==type.Id||f.Type==section.Name)))type.Apply(f);});}
        void Split()
        {
            var f=One();var form=new StackPanel{Margin=new Thickness(14)};var controls=new List<TextBox>();
            string[] labels={"Khoảng cách từ đầu tuyến đến chỗ tách (mm)","Tên loại đoạn sau","Rộng đế đoạn sau (mm)","Rộng dầm đoạn sau (mm)","Cao dầm đoạn sau (mm)","Cao độ đoạn sau (mm)"};
            string[] values={(f.Length/2).ToString("R",CultureInfo.InvariantCulture),f.Type+"B",f.Section.Width.ToString("R",CultureInfo.InvariantCulture),f.Section.Beam.ToString("R",CultureInfo.InvariantCulture),f.Section.Height.ToString("R",CultureInfo.InvariantCulture),f.Section.Level.ToString("R",CultureInfo.InvariantCulture)};
            for(int i=0;i<labels.Length;i++){form.Children.Add(new TextBlock{Text=labels[i],Margin=new Thickness(0,5,0,2)});var box=new TextBox{Text=values[i]};controls.Add(box);form.Children.Add(box);}
            var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};form.Children.Add(status);
            var win=new Window{Title="Tách móng · "+f.Code,Content=form,Resources=Resources,Background=Background,Foreground=Foreground,FontFamily=FontFamily,FontSize=13,Width=420,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterScreen};
            var ok=new Button{Content="Tách và gán đoạn sau",Margin=new Thickness(0,10,0,0)};form.Children.Add(ok);
            ok.Click+=(s,e)=>{try{Func<int,double> number=i=>double.Parse(controls[i].Text,CultureInfo.InvariantCulture);double distance=number(0);if(distance<1||distance>f.Length-1)throw new InvalidOperationException("Vị trí tách phải nằm trong tuyến.");var section=f.Section.Copy();section.Name=controls[1].Text.Trim();section.Width=number(2);section.Beam=number(3);section.Height=number(4);section.Level=number(5);var error=section.Validate();if(error!=null)throw new InvalidOperationException(error);if(section.Signature()==f.Section.Signature())throw new InvalidOperationException("Cùng toàn bộ thông số sẽ tự gộp. Cần đổi tiết diện hoặc cao độ đoạn sau.");
                if(Change(()=>{var b=Codec.Clone(f);b.Id=Guid.NewGuid().ToString("N");b.Code=null;b.Section=section;var mid=f.A+f.Direction*distance;b.A=mid;f.B=mid;f.EndExtra=b.StartExtra=0;Draft.Number(b);Draft.Footings.Add(b);}))win.Close();else status.Text=Status.Text;
            }catch(Exception ex){status.Text=ex.Message;}};
            win.ShowDialog();
        }
        internal List<Footing> Selected()=>Draft.Footings.Where(f=>Preview.Selected.Contains(f.Id)).ToList();
        Footing One(){var p=Selected();if(p.Count!=1)throw new InvalidOperationException("Chọn đúng một móng.");return p[0];}
        void Join(bool start){var ids=List.SelectedItems.Cast<Footing>().Select(f=>f.Id).ToArray();Change(()=>{if(ids.Length!=2)throw new InvalidOperationException("Chọn nhánh trước, Ctrl chọn dầm chính sau.");Draft.JoinEnd(Draft.Footings.Single(f=>f.Id==ids[0]),start,Draft.Footings.Single(f=>f.Id==ids[1]));});}
        void Pick(){componentTouched.Clear();timer.Stop();var f=Selected().FirstOrDefault();if(CrossCard!=null)CrossCard.Visibility=f==null?Visibility.Collapsed:Visibility.Visible;if(f==null){UpdateSelectionEditor();return;}if(f.Group=="strip")LoadSection(f.Section);else if(f.Brick!=null){bool old=loading;loading=true;WriteBrick(f.Brick);loading=old;Cross.Section=f.Section.Copy();}else{WriteComponent(f.Group,f.Section,f.LeanStart,f.Length,Math.Atan2(f.Direction.Y,f.Direction.X)*180/Math.PI);componentEdited=false;Cross.Section=f.Section.Copy();}Cross.Brick=f.Brick;Cross.PadOnly=f.PadOnly;Cross.BeamOnly=f.BeamOnly;Cross.InvalidateVisual();loading=true;foreach(var kv in new Dictionary<string,double>{{"startExtra",f.StartExtra},{"endExtra",f.EndExtra},{"leanStart",f.LeanStart},{"leanEnd",f.LeanEnd},{"ax",f.A.X},{"ay",f.A.Y},{"bx",f.B.X},{"by",f.B.Y},{"labelX",f.LabelOffset.X},{"labelY",f.LabelOffset.Y},{"dimX",f.DimOffset.X},{"dimY",f.DimOffset.Y}})fields[kv.Key].Text=kv.Value.ToString("R",CultureInfo.InvariantCulture);fields["code"].Text=f.Code;fields["location"].Text=f.Location;fields["note"].Text=f.Note;loading=false;UpdateSelectionEditor();}
        void LoadSection(Section s){loading=true;fields["name"].Text=s.Name;foreach(var kv in new Dictionary<string,double>{{"width",s.Width},{"beam",s.Beam},{"height",s.Height},{"edge",s.Edge},{"root",s.Root},{"level",s.Level},{"lean",s.Lean},{"overhang",s.Overhang}})fields[kv.Key].Text=kv.Value.ToString("R",CultureInfo.InvariantCulture);side.SelectedIndex=s.Side==0?0:s.Side==1?1:2;shape.SelectedIndex=s.Sloped?0:1;types.SelectedItem=Draft.Types.FirstOrDefault(t=>t.Name==s.Name);UpdateTypePlaceholder();loading=false;Cross.Section=s.Copy();Cross.InvalidateVisual();}
        internal void Refresh(){TypeLibrary.Migrate(Draft);Draft.Types=Draft.DesignTypes.Where(t=>t.Group=="strip").Select(t=>{var section=t.Section.Copy();section.Name=t.Name;return section;}).ToList();RefreshTypeManager();foreach(var f in Draft.Footings){try{f.MainDiameterDisplay=f.PadOnly?"—":ComponentNaming.Diameter(Draft,f).ToString("0.###",CultureInfo.InvariantCulture);}catch{f.MainDiameterDisplay="Chưa có bộ thép";}}loading=true;var ids=Preview.Selected.ToList();List.ItemsSource=Draft.Footings.Where(Visible).ToList();List.Items.Refresh();foreach(var f in Draft.Footings.Where(f=>ids.Contains(f.Id)))List.SelectedItems.Add(f);types.ItemsSource=Draft.Types;types.SelectedItem=Draft.Types.FirstOrDefault(t=>t.Name==fields["name"].Text);UpdateTypePlaceholder();Preview.Refresh(new Project{DetailSettings=Draft.DetailSettings,Footings=Draft.Footings.Where(Visible).ToList(),Grid=Draft.Grid,Background=Draft.Background,ShowAxes=Draft.ShowAxes,ShowAxisDimensions=Draft.ShowAxisDimensions,ShowDim=Draft.ShowDim,ShowLabel=Draft.ShowLabel,ShowLean=Draft.ShowLean,ShowSlope=Draft.ShowSlope,ShowBeamCenter=Draft.ShowBeamCenter});loading=false;UpdateSelectionEditor();Status.Text=(Dirty?"Bản nháp chưa áp dụng · ":"")+string.Join(" · ",new[]{"strip","beam","pad","stair","brick"}.Select(g=>Schedule.SheetName(g)+": "+Draft.Footings.Count(f=>f.Group==g)))+" · L móng băng "+(Draft.Footings.Where(f=>f.Group=="strip").Sum(f=>f.Length)/1000).ToString("0.000")+" m";}
        void Renumber(){Change(()=>{Draft.SharedNaming=true;ComponentNaming.Assign(Draft);});}
        void CheckDraft(){var errors=Draft.Validate();errorsList.ItemsSource=errors;errorsList.Visibility=errors.Count==0?Visibility.Collapsed:Visibility.Visible;Status.Text=errors.Count==0?"Hợp lệ về dữ liệu. Kiểm tra giao và đầu cuối trên preview trước khi áp dụng.":"Chọn dòng lỗi để định vị móng.";}
        double Number(string key){double n;if(!double.TryParse(fields[key].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&!double.TryParse(fields[key].Text,NumberStyles.Float,CultureInfo.CurrentCulture,out n)||double.IsNaN(n)||double.IsInfinity(n))throw new InvalidOperationException("Giá trị số chưa hợp lệ: "+fields[key].ToolTip);return n;}
        void Field(StackPanel parent,string key,string label,string value){parent.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,6,0,2)});var t=new TextBox{Text=value,ToolTip=label};fields[key]=t;parent.Children.Add(t);}
        void Button(System.Windows.Controls.Panel p,string caption,Action action,bool primary=false){var b=new Button{Content=caption,Margin=new Thickness(3),Padding=new Thickness(8,3,8,3),MinHeight=32};if(primary)b.SetResourceReference(StyleProperty,"ToolPrimaryButton");b.Click+=(s,e)=>{try{if(caption!="Xóa toàn bộ để làm lại"&&caption!="Hoàn tác"&&caption!="Làm lại")Flush();action();}catch(Exception ex){Status.Text=ex.Message;}};p.Children.Add(b);}
        void Check(System.Windows.Controls.Panel p,string caption,bool value,Action<bool> change){var c=new CheckBox{Content=caption,IsChecked=value,Margin=new Thickness(4)};checks[caption]=c;c.Checked+=(s,e)=>{if(!loading){change(true);Dirty=true;}};c.Unchecked+=(s,e)=>{if(!loading){change(false);Dirty=true;}};p.Children.Add(c);}
    }
}
