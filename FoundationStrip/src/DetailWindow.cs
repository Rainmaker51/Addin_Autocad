using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
namespace FoundationStrip
{
    internal sealed class DetailRow
    {
        public bool Export {get;set;}public string Id {get;set;}public List<string> Ids {get;set;}=new List<string>();public int Quantity {get;set;}=1;
        public string Code {get;set;}public string Shape {get;set;}public double Width {get;set;}public double Height {get;set;}public double Length {get;set;}
        public string YardToZero {get;set;}public string YardToBeam {get;set;}public string TopLevel {get;set;}
        string spacingValue="";public bool AutomaticSpacing {get;private set;}=true;
        public string Spacing {get=>spacingValue;set{spacingValue=value;AutomaticSpacing=string.IsNullOrWhiteSpace(value);}}
        internal void SetAutoSpacing(double value){if(AutomaticSpacing)spacingValue=value.ToString("0.###",CultureInfo.InvariantCulture);}
        public string SteelProfileId {get;set;}public string Group {get;set;}public string AutoSteel {get;set;}public string DiameterSource {get;set;}
        public string Reason {get;set;}public string LibraryTemplateId {get;set;}public int? LibraryRevision {get;set;}public bool Ready {get;set;}public bool Conflict {get;set;}
        string diameter="";public bool AutomaticDiameter {get;private set;}=true;
        public string MainDiameter {get=>diameter;set{diameter=value;AutomaticDiameter=string.IsNullOrWhiteSpace(value);}}
        internal void SetAutoDiameter(double? value,string origin){if(!AutomaticDiameter)return;diameter=value?.ToString("0.###",CultureInfo.CurrentCulture)??"";DiameterSource=origin;}
        internal void ResetDiameter(){diameter="";AutomaticDiameter=true;}
        public string Individual=>new[]{YardToZero,YardToBeam,TopLevel}.Any(v=>!string.IsNullOrWhiteSpace(v))?"Đã chỉnh":"Theo chung";
    }
    internal sealed class DetailWindow : Window
    {
        readonly Project source;readonly List<DetailRow> rows;readonly Action<DetailSettings> save;
        readonly TextBox template=new TextBox(),libraryRoot=new TextBox(),zero=new TextBox(),beam=new TextBox(),spacing=new TextBox(),columns=new TextBox(),gap=new TextBox();
        readonly CheckBox useLibrary=new CheckBox{Content="Ưu tiên kho chi tiết kết cấu riêng"},fallback=new CheckBox{Content="Tự dùng DWG dự phòng khi chưa có mẫu trong kho"},pileEnabled=new CheckBox{Content="Giữ ghi chú cọc tre gốc"};
        readonly DataGrid table=new DataGrid();readonly TextBlock status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)},sourceStatus=new TextBlock{TextWrapping=TextWrapping.Wrap};
        readonly StackPanel form=new StackPanel();readonly Button export=new Button{Content="Xuất chi tiết móng"},cancel=new Button{Content="Đóng"};
        bool running;string run,libraryId;List<SteelProfile> steelProfiles;
        internal Func<string> CreateRun=DetailExport.NewRun;
        internal string BatchDirectory {get;private set;}internal string RunDirectory=>run;internal List<DetailJob> Jobs {get;private set;}internal DetailSettings Settings {get;private set;}
        internal DetailWindow(Panel panel,Action<DetailSettings> saveSettings)
        {
            source=Codec.Clone(panel.Draft);save=saveSettings;var settings=source.DetailSettings??new DetailSettings();steelProfiles=Codec.Clone(settings.SteelProfiles??SteelProfile.Defaults());
            Resources=panel.Resources;Background=panel.Background;Foreground=panel.Foreground;FontFamily=panel.FontFamily;FontSize=13;
            Title="Xuất chi tiết móng/dầm · FoundationStrip 0.17.0";Width=1280;Height=780;MinWidth=850;MinHeight=600;WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var root=new DockPanel{Margin=new Thickness(12),Background=Background};Content=root;var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);bottom.Children.Add(status);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};bottom.Children.Add(actions);export.SetResourceReference(StyleProperty,"ToolPrimaryButton");export.Margin=cancel.Margin=new Thickness(4);actions.Children.Add(export);actions.Children.Add(cancel);
            DockPanel.SetDock(form,Dock.Top);root.Children.Add(form);form.Children.Add(new TextBlock{Text="Đặt các chi tiết vào DWG đang mở",FontSize=20});
            form.Children.Add(new TextBlock{Text="Mỗi mã một dòng · Số lượng theo cấu kiện, nhóm gộp tính 1 · L làm tròn gần nhất 10 mm",Margin=new Thickness(0,4,0,6)});
            template.Text=settings.TemplateFile;libraryRoot.Text=settings.DetailLibraryRoot;libraryId=settings.DetailLibraryId;
            try{if(string.IsNullOrEmpty(libraryRoot.Text))libraryRoot.Text=StructuralDetails.Protocol.Store.ConfiguredRoot();}catch(InvalidOperationException){}
            useLibrary.IsChecked=settings.UseDetailLibrary;fallback.IsChecked=settings.AllowDwgFallback;
            var sources=new StackPanel();PathField(sources,"Kho chi tiết kết cấu riêng",libraryRoot,()=>{using(var d=new System.Windows.Forms.FolderBrowserDialog{SelectedPath=libraryRoot.Text})if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK){new StructuralDetails.Protocol.Store(d.SelectedPath).Read();libraryRoot.Text=d.SelectedPath;libraryId=null;RefreshLibrary();}});
            form.Children.Add(new Expander{Header="Kho mẫu chi tiết kết cấu",Content=sources,IsExpanded=string.IsNullOrEmpty(libraryRoot.Text)});form.Children.Add(sourceStatus);
            zero.Text=N(settings.YardToZero);beam.Text=N(settings.YardToBeam);spacing.Text=N(settings.Spacing);columns.Text=N(settings.Columns);gap.Text=N(settings.Gap);
            var common=new WrapPanel();NumberField(common,"Sân → ±0.00 (mm)",zero);NumberField(common,"Sân → mặt dầm (mm)",beam);NumberField(common,"Khoảng trống CAD",gap);form.Children.Add(common);
            try{var snapshot=new StructuralDetails.Protocol.Store(libraryRoot.Text).Read();if(settings.Overrides!=null&&(string.IsNullOrEmpty(libraryId)||snapshot.LibraryId==libraryId))foreach(var pin in settings.Overrides.Values)DetailLibrary.RefreshPin(snapshot,pin);}catch(InvalidOperationException){}
            var selected=panel.Preview.Selected;rows=new List<DetailRow>();
            foreach(var group in ComponentNaming.Ordered(source).GroupBy(f=>f.Code)){
                var members=group.ToList();var f=members[0];DetailOverride o=null;settings.Overrides?.TryGetValue(f.Id,out o);
                var r=new DetailRow{Id=f.Id,Ids=members.Select(m=>m.Id).ToList(),Quantity=members.Select(Project.ComponentId).Distinct().Count(),Code=f.Code,Shape=f.PadOnly?f.Shape:f.Stair?"Chân thang":f.Brick!=null?"Móng gạch":f.BeamOnly?"Dầm B"+N(f.Section.Beam/10):members.Select(m=>m.Section.Side).Distinct().Count()>1?"Lệch trái/phải":f.SideName,Width=f.Width,Height=f.Section.Height,Length=DetailData.RoundedLength(f.ReportedLength),Group=f.Group,SteelProfileId=o?.SteelProfileId,LibraryTemplateId=o?.LibraryTemplateId,LibraryRevision=o?.LibraryRevision,YardToZero=Nullable(o?.YardToZero),YardToBeam=Nullable(o?.YardToBeam),Spacing=Nullable(o?.Spacing),TopLevel=Nullable(o?.TopLevel),Export=selected.Count==0||members.Any(m=>selected.Contains(m.Id))};
                if(o?.MainDiameter!=null)r.MainDiameter=Nullable(o.MainDiameter);
                try{r.Conflict=members.Select(m=>ComponentNaming.Key(source,m)).Distinct().Count()>1||members.Select(m=>{DetailOverride a=null;settings.Overrides?.TryGetValue(m.Id,out a);return Codec.Write(new{a?.LibraryTemplateId,a?.LibraryRevision});}).Distinct().Count()>1;}catch{r.Conflict=true;}
                rows.Add(r);
            }
            var choose=new WrapPanel{Margin=new Thickness(0,6,0,4)};form.Children.Add(choose);
            AddButton(choose,"Chọn tất cả hợp lệ",SelectAllReady);AddButton(choose,"Bỏ chọn",()=>{Commit();foreach(var r in rows)r.Export=false;table.Items.Refresh();});
            var filter=new ComboBox{ItemsSource=new[]{"Tất cả","Móng băng","Dầm móng","Dầm chân thang","Móng gạch"},SelectedIndex=0,MinWidth=130};choose.Children.Add(filter);filter.SelectionChanged+=(s,e)=>CollectionViewSource.GetDefaultView(rows).Filter=v=>filter.SelectedIndex==0||((DetailRow)v).Group==new[]{"","strip","beam","stair","brick"}[filter.SelectedIndex];
            AddButton(choose,"Thông số riêng",EditIndividual);AddButton(choose,"Đọc lại mẫu",RefreshLibrary);AddButton(choose,"Chọn mẫu",PickTemplate);
            AddButton(choose,"Bộ thép",()=>{var updated=ProfileWindows.Steel(this,steelProfiles);if(updated!=null){steelProfiles=updated;foreach(var col in table.Columns.OfType<DataGridComboBoxColumn>())col.ItemsSource=steelProfiles;RefreshLibrary();}});
            table.AutoGenerateColumns=false;table.CanUserAddRows=false;table.CanUserDeleteRows=false;table.ItemsSource=rows;table.FrozenColumnCount=3;table.Margin=new Thickness(0,4,0,4);
            table.Columns.Add(new DataGridCheckBoxColumn{Header="Xuất",Binding=new System.Windows.Data.Binding("Export"),Width=45});Column("Mã","Code",80);Column("SL","Quantity",45);Column("Dạng","Shape",110);Column("B (mm)","Width",70);Column("H (mm)","Height",70);Column("Ø chủ / DK","MainDiameter",90,false);Column("L (mm)","Length",80);Column("Bước thép (mm)","Spacing",105,false);Column("Thiết lập riêng","Individual",105);Column("Nguồn mẫu / kiểm tra","Reason",310);
            table.Columns.Add(new DataGridComboBoxColumn{Header="Bộ thép riêng",ItemsSource=steelProfiles,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValueBinding=new System.Windows.Data.Binding("SteelProfileId"){Mode=BindingMode.TwoWay},Width=165});Column("Nguồn DK","DiameterSource",120);Column("Bộ thép tự chọn","AutoSteel",170);root.Children.Add(table);
            table.CellEditEnding+=(s,e)=>{if(e.EditAction==DataGridEditAction.Commit)Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle,new Action(()=>{if(!running){Commit();RefreshLibrary();}}));};
            useLibrary.Checked+=(s,e)=>RefreshLibrary();useLibrary.Unchecked+=(s,e)=>RefreshLibrary();fallback.Checked+=(s,e)=>RefreshLibrary();fallback.Unchecked+=(s,e)=>RefreshLibrary();RefreshLibrary();
            export.Click+=async(s,e)=>{try{
                Commit();var chosen=rows.Where(r=>r.Export).ToList();RefreshLibrary();if(chosen.Count==0)throw new InvalidOperationException("Chọn ít nhất một mã hợp lệ.");
                var bad=chosen.Where(r=>!r.Ready).ToList();if(bad.Count>0)throw new InvalidOperationException(string.Join("\n",bad.Select(r=>r.Code+": "+r.Reason)));
                var config=Read();if(source.SharedNaming){var evaluated=Codec.Clone(source);evaluated.DetailSettings=config;ComponentNaming.Assign(evaluated);if(evaluated.Footings.Any(f=>source.Footings.Single(old=>old.Id==f.Id).Code!=f.Code))throw new InvalidOperationException("DK/bộ thép làm thay đổi nhóm mã. Đánh số lại trên mặt bằng trước khi xuất.");}
                var jobs=DetailData.Create(source,config,chosen.SelectMany(r=>r.Ids));if(config.UseDetailLibrary)DetailLibrary.Prepare(source,config,jobs);
                running=true;form.IsEnabled=table.IsEnabled=export.IsEnabled=false;cancel.Content="Dừng xuất";run=CreateRun();status.Text="Đang tạo "+jobs.Count+" chi tiết / "+jobs.Sum(j=>j.Quantity)+" cấu kiện…";
                var output=await DetailExport.Run(config,jobs,run,message=>Dispatcher.BeginInvoke(new Action(()=>status.Text=message))).ConfigureAwait(false);
                await Dispatcher.InvokeAsync(()=>{BatchDirectory=output;Jobs=jobs;Settings=config;running=false;Close();});
            }catch(Exception ex){var message=DetailDiagnostics.Write("export",ex,run);await Dispatcher.InvokeAsync(()=>status.Text=message);}finally{await Dispatcher.InvokeAsync(()=>{running=false;form.IsEnabled=table.IsEnabled=export.IsEnabled=true;cancel.IsEnabled=true;cancel.Content="Đóng";});}};
            cancel.Click+=(s,e)=>{if(running){Directory.CreateDirectory(run);File.WriteAllText(Path.Combine(run,"cancel.flag"),"cancel");cancel.IsEnabled=false;status.Text="Đang dừng xuất…";}else Close();};Closing+=(s,e)=>{if(running){e.Cancel=true;status.Text="Dùng Dừng xuất trước khi đóng.";}};
        }
        void Commit(){if(!table.CommitEdit(DataGridEditingUnit.Cell,true)||!table.CommitEdit(DataGridEditingUnit.Row,true))throw new InvalidOperationException("Kiểm tra ô đang sửa.");}
        internal void SelectAllReady(){Commit();RefreshLibrary();foreach(var r in rows)r.Export=r.Ready;table.Items.Refresh();}
        DetailRow SelectedRow(){Commit();return table.SelectedItem as DetailRow??throw new InvalidOperationException("Chọn một mã trong bảng trước.");}
        internal void RefreshLibrary()
        {
            if(rows==null)return;DetailSettings config;try{config=Read();}catch(Exception ex){status.Text=ex.Message;return;}
            foreach(var r in rows){var f=source.Footings.Single(x=>x.Id==r.Id);try{
                if(r.Conflict)throw new InvalidOperationException("Các tuyến chung mã khác cấu tạo/thông số; đánh số lại mặt bằng.");var o=config.Overrides[r.Id];var match=DetailLibrary.Find(config,f,o);
                r.Reason=match==null?"DWG dự phòng · tự điều chỉnh":match.Status+" · "+match.Template.Code+" r"+match.Template.Revision;r.AutoSteel=!string.IsNullOrEmpty(o.SteelProfileId)?DetailData.SelectSteel(config,f,o).Name:match?.Template.SteelSetName??"Thép gốc theo mẫu";
                double diameter=match.Template.MainSteelDiameter();
                double sampleSpacing;if(!match.Template.Source.TryGetValue("A",out sampleSpacing)||sampleSpacing<=0)throw new InvalidOperationException("Mẫu chưa khai báo bước thép A > 0.");r.SetAutoSpacing(sampleSpacing);
                r.LibraryTemplateId=o.LibraryTemplateId;r.LibraryRevision=o.LibraryRevision;r.SetAutoDiameter(diameter,"DK mẫu");if(!r.AutomaticDiameter)r.DiameterSource="Chỉnh riêng";r.Ready=true;
            }catch(Exception ex){r.Reason=ex.Message;r.Ready=false;r.Export=false;r.SetAutoDiameter(null,"Chưa có mẫu");}}
            RefreshTable();sourceStatus.Text="Nguồn: mẫu kích thước phù hợp → mẫu gốc tự kéo trong cùng kho";status.Text=rows.Count+" mã / "+rows.Sum(r=>r.Quantity)+" cấu kiện · "+rows.Count(r=>r.Ready)+" mã hợp lệ. Chọn mã sẽ xuất đủ số lượng trong nhóm.";
        }
        internal void SaveSettings()=>save(Settings);
        void RefreshTable()
        {
            var view=CollectionViewSource.GetDefaultView(rows) as System.ComponentModel.IEditableCollectionView;
            if(view!=null&&(view.IsAddingNew||view.IsEditingItem))return;
            table.Items.Refresh();
        }
        void EditIndividual()
        {
            var r=SelectedRow();var body=new StackPanel{Margin=new Thickness(12)};var inputs=new[]{new TextBox{Text=r.YardToZero},new TextBox{Text=r.YardToBeam},new TextBox{Text=r.TopLevel}};var labels=new[]{"Sân → ±0.00 riêng (mm)","Sân → mặt dầm riêng (mm)","Cốt mặt trên riêng (mm)"};for(int n=0;n<3;n++){body.Children.Add(new TextBlock{Text=labels[n],Margin=new Thickness(0,6,0,2)});body.Children.Add(inputs[n]);}body.Children.Add(new TextBlock{Text="Để trống dùng thông số chung. Áp dụng cho "+r.Quantity+" cấu kiện cùng mã.",TextWrapping=TextWrapping.Wrap});var feedback=new TextBlock{TextWrapping=TextWrapping.Wrap};body.Children.Add(feedback);var buttons=new WrapPanel();body.Children.Add(buttons);
            var window=Dialog("Thông số riêng · "+r.Code,body);AddButton(buttons,"Theo chung",()=>{foreach(var i in inputs)i.Text="";});AddButton(buttons,"Lưu",()=>{try{foreach(var i in inputs)Optional(i.Text);r.YardToZero=inputs[0].Text;r.YardToBeam=inputs[1].Text;r.TopLevel=inputs[2].Text;window.Close();RefreshLibrary();}catch(Exception ex){feedback.Text=ex.Message;}});AddButton(buttons,"Hủy",()=>window.Close());window.ShowDialog();
        }
        void PickTemplate()
        {
            var row=SelectedRow();var store=new StructuralDetails.Protocol.Store(libraryRoot.Text);var c=store.Read();var f=source.Footings.Single(x=>x.Id==row.Id);var choices=new List<TemplateChoice>{new TemplateChoice{Id=null,Name="Tự chọn từ kho mẫu"}};
            foreach(var t in c.Items.GroupBy(t=>t.Id).Select(g=>g.OrderByDescending(t=>t.Revision).First()).Where(t=>!t.Retired))try{store.Select(c,DetailLibrary.Query(f,new DetailOverride{LibraryTemplateId=t.Id}));choices.Add(new TemplateChoice{Id=t.Id,Name=t.Code+" · "+t.Name+" · r"+t.Revision});}catch(StructuralDetails.Protocol.NoCompatibleTemplateException){}
            var list=new ComboBox{ItemsSource=choices,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=row.LibraryTemplateId,MinWidth=330};if(list.SelectedIndex<0)list.SelectedIndex=0;var body=new StackPanel{Margin=new Thickness(12),Children={list}};var window=Dialog("Chọn mẫu · "+row.Code,body);AddButton(body,"Dùng mẫu",()=>{row.LibraryTemplateId=(string)list.SelectedValue;row.LibraryRevision=null;window.Close();RefreshLibrary();});window.ShowDialog();
        }
        Window Dialog(string title,object body)=>new Window{Title=title,Owner=this,Content=body,Width=510,SizeToContent=SizeToContent.Height,Resources=Resources,Background=Background,Foreground=Foreground,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        sealed class TemplateChoice{public string Id{get;set;}public string Name{get;set;}public override string ToString()=>Name;}
        static string N(double n)=>n.ToString("R",CultureInfo.CurrentCulture);static string Nullable(double? n)=>n.HasValue?N(n.Value):"";
        static double Number(string text){if(!double.TryParse(text,NumberStyles.Float,CultureInfo.CurrentCulture,out double n)||double.IsNaN(n)||double.IsInfinity(n))throw new InvalidOperationException("Giá trị không hợp lệ: "+text);return n;}
        static double? Optional(string text)=>string.IsNullOrWhiteSpace(text)?(double?)null:Number(text);
        DetailSettings Read()
        {
            var result=Codec.Clone(source.DetailSettings??new DetailSettings());result.SteelProfiles=Codec.Clone(steelProfiles);result.ShowPileNote=true;result.TemplateFile=template.Text.Trim();result.UseDetailLibrary=true;result.AllowDwgFallback=false;result.DetailLibraryRoot=libraryRoot.Text.Trim();result.DetailLibraryId=libraryId;result.YardToZero=Number(zero.Text);result.YardToBeam=Number(beam.Text);result.Spacing=150;result.Columns=0;result.Gap=Number(gap.Text);if(result.Gap<0)throw new InvalidOperationException("Khoảng trống phải ≥ 0.");if(result.Overrides==null)result.Overrides=new Dictionary<string,DetailOverride>();
            foreach(var row in rows)foreach(var id in row.Ids)result.Overrides[id]=new DetailOverride{YardToZero=Optional(row.YardToZero),YardToBeam=Optional(row.YardToBeam),Spacing=row.AutomaticSpacing?null:Optional(row.Spacing),TopLevel=Optional(row.TopLevel),SteelProfileId=row.SteelProfileId,MainDiameter=row.AutomaticDiameter?null:Optional(row.MainDiameter),LibraryTemplateId=row.LibraryTemplateId,LibraryRevision=row.LibraryRevision};return result;
        }
        void Column(string title,string path,double width,bool readOnly=true)=>table.Columns.Add(new DataGridTextColumn{Header=title,Binding=new System.Windows.Data.Binding(path){Mode=readOnly?BindingMode.OneWay:BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.LostFocus},IsReadOnly=readOnly,Width=width});
        void PathField(StackPanel parent,string label,TextBox field,Action browse){parent.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,6,0,3)});var row=new DockPanel();var b=new Button{Content="Chọn…",MinWidth=70,Margin=new Thickness(6,0,0,0)};b.Click+=(s,e)=>{try{browse();}catch(Exception ex){status.Text=ex.Message;}};DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);row.Children.Add(field);parent.Children.Add(row);}
        static void NumberField(WrapPanel parent,string label,TextBox input){var p=new StackPanel{Width=190,Margin=new Thickness(0,5,10,0)};p.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,0,0,3)});p.Children.Add(input);parent.Children.Add(p);}
        void AddButton(System.Windows.Controls.Panel parent,string text,Action action){var b=new Button{Content=text,Margin=new Thickness(0,0,6,0)};b.Click+=(s,e)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};parent.Children.Add(b);}
    }
}
