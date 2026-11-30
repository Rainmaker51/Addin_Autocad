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
        public bool Export {get;set;}
        public string Id {get;set;} public string Code {get;set;} public string Shape {get;set;}
        public double Width {get;set;} public double Height {get;set;} public double Length {get;set;}
        public string YardToZero {get;set;} public string YardToBeam {get;set;} public string Spacing {get;set;}
        public string TopLevel {get;set;}
        public string Reason {get;set;}
    }
    internal sealed class DetailWindow : Window
    {
        readonly Project source;readonly List<DetailRow> rows;readonly Action<DetailSettings> save;
        readonly TextBox template=new TextBox(),zero=new TextBox(),beam=new TextBox(),spacing=new TextBox(),columns=new TextBox(),gap=new TextBox();
        readonly DataGrid table=new DataGrid();readonly TextBlock status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
        readonly StackPanel form=new StackPanel();readonly Button export=new Button{Content="Xuất chi tiết móng"},cancel=new Button{Content="Đóng"};
        bool running;string run;
        internal string BatchDirectory {get;private set;}
        internal string RunDirectory=>run;
        internal List<DetailJob> Jobs {get;private set;}
        internal DetailSettings Settings {get;private set;}
        internal DetailWindow(Panel panel,Action<DetailSettings> saveSettings)
        {
            source=Codec.Clone(panel.Draft);save=saveSettings;var settings=source.DetailSettings??new DetailSettings();
            Resources=panel.Resources;Background=panel.Background;Foreground=panel.Foreground;FontFamily=panel.FontFamily;FontSize=13;
            Title="Xuất hàng loạt chi tiết móng/dầm · FoundationStrip 0.6.0";Width=1160;Height=720;MinWidth=850;MinHeight=550;WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var root=new DockPanel{Margin=new Thickness(14),Background=Background};Content=root;
            var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);bottom.Children.Add(status);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};bottom.Children.Add(actions);
            export.SetResourceReference(StyleProperty,"ToolPrimaryButton");export.Margin=cancel.Margin=new Thickness(4);actions.Children.Add(export);actions.Children.Add(cancel);
            DockPanel.SetDock(form,Dock.Top);root.Children.Add(form);
            form.Children.Add(new TextBlock{Text="Đặt các chi tiết vào DWG đang mở",FontSize=20,Margin=new Thickness(0,0,0,8)});
            form.Children.Add(new TextBlock{Text=(panel.Dirty?"Nguồn: bảng bản nháp hiện tại.":"Nguồn: bảng dữ liệu hiện tại.")+" Kích thước và mã được lấy trực tiếp từ từng dòng.",TextWrapping=TextWrapping.Wrap});
            template.Text=settings.TemplateFile;
            PathField("File mẫu DWG đã duyệt",template,()=>{var d=new OpenFileDialog{Filter="AutoCAD drawing (*.dwg)|*.dwg",FileName=template.Text};if(d.ShowDialog()==true)template.Text=d.FileName;});
            zero.Text=N(settings.YardToZero);beam.Text=N(settings.YardToBeam);spacing.Text=N(settings.Spacing);
            var common=new WrapPanel();form.Children.Add(common);NumberField(common,"Sân lên ±0.00 (mm)",zero);NumberField(common,"Sân xuống mặt dầm (mm)",beam);NumberField(common,"Bước thép theo mẫu (mm)",spacing);
            columns.Text=settings.Columns.ToString(CultureInfo.CurrentCulture);gap.Text=N(settings.Gap);var layout=new WrapPanel();form.Children.Add(layout);NumberField(layout,"Số chi tiết mỗi hàng",columns);NumberField(layout,"Khoảng trống giữa chi tiết (CAD)",gap);
            form.Children.Add(new TextBlock{Text="Sau khi tạo xong, chọn điểm góc trên bên trái trong Model. Addin xếp các chi tiết sang phải rồi xuống hàng. Mỗi chi tiết là một block, giữ tỷ lệ của mẫu.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
            form.Children.Add(new TextBlock{Text="Cột cao độ/bước thép riêng để trống sẽ dùng giá trị chung. Móng lệch thể hiện theo hướng của mẫu đã duyệt. Thép dọc, đường kính và giằng giữ theo mẫu.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,6)});
            var selected=panel.Preview.Selected;
            rows=source.Footings.Where(f=>!f.PadOnly).Select(f=>{DetailOverride o=null;settings.Overrides?.TryGetValue(f.Id,out o);var reason=DetailData.Unsupported(f);return new DetailRow{Id=f.Id,Code=f.Code,Shape=f.Stair?"Dầm chân thang":f.BeamOnly?("Dầm B"+(f.Section.Beam/10).ToString("0.##",CultureInfo.InvariantCulture)):f.SideName,Width=f.Width,Height=f.Section.Height,Length=f.Length,Reason=reason??"Sẵn sàng",Export=reason==null&&(selected.Count==0||selected.Contains(f.Id)),YardToZero=Nullable(o?.YardToZero),YardToBeam=Nullable(o?.YardToBeam),Spacing=Nullable(o?.Spacing),TopLevel=Nullable(o?.TopLevel)};}).ToList();
            var choose=new WrapPanel();form.Children.Add(choose);AddButton(choose,"Chọn tất cả hợp lệ",()=>{foreach(var r in rows)r.Export=r.Reason=="Sẵn sàng";table.Items.Refresh();});AddButton(choose,"Bỏ chọn",()=>{foreach(var r in rows)r.Export=false;table.Items.Refresh();});
            table.AutoGenerateColumns=false;table.CanUserAddRows=false;table.CanUserDeleteRows=false;table.ItemsSource=rows;table.Margin=new Thickness(0,4,0,4);
            table.Columns.Add(new DataGridCheckBoxColumn{Header="Xuất",Binding=new System.Windows.Data.Binding("Export"),Width=50});
            Column("Mã","Code",80);Column("Dạng","Shape",95);Column("B (mm)","Width",80);Column("H (mm)","Height",80);Column("L (mm)","Length",95);
            Column("Sân → ±0.00 riêng","YardToZero",130,false);Column("Sân → mặt dầm riêng","YardToBeam",145,false);Column("Bước riêng","Spacing",90,false);Column("Kiểm tra mẫu","Reason",290);
            table.Columns.Insert(9,new DataGridTextColumn{Header="Cốt mặt trên riêng (mm)",Binding=new System.Windows.Data.Binding("TopLevel"){Mode=BindingMode.TwoWay},Width=165});
            root.Children.Add(table);
            status.Text=rows.Count+" cấu kiện. Dầm B30/B22 cùng cốt mặt dầm móng; dầm chân thang mặc định ±0.00, bước đai 200, giữ bệ/lót theo mẫu. Móng đơn cần mẫu riêng. Đơn vị mm.";
            export.Click+=async(s,e)=>{
                try{
                    if(!table.CommitEdit(DataGridEditingUnit.Cell,true)||!table.CommitEdit(DataGridEditingUnit.Row,true))throw new InvalidOperationException("Kiểm tra ô đang nhập.");
                    var config=Read();var jobs=DetailData.Create(source,config,rows.Where(r=>r.Export).Select(r=>r.Id));
                    if(!File.Exists(config.TemplateFile))throw new InvalidOperationException("Chọn file mẫu DWG đã duyệt.");
                    save(config);running=true;form.IsEnabled=table.IsEnabled=export.IsEnabled=false;cancel.Content="Dừng xuất";run=DetailExport.NewRun();
                    status.Text="Đang chuẩn bị "+jobs.Count+" chi tiết…";
                    var output=await DetailExport.Run(config,jobs,run,message=>Dispatcher.BeginInvoke(new Action(()=>status.Text="Đang xuất "+message.Substring(8))));
                    BatchDirectory=output;Jobs=jobs;Settings=config;running=false;Close();
                }catch(Exception ex){status.Text=ex.Message;}
                finally{running=false;form.IsEnabled=table.IsEnabled=export.IsEnabled=true;cancel.IsEnabled=true;cancel.Content="Đóng";}
            };
            cancel.Click+=(s,e)=>{if(running){Directory.CreateDirectory(run);File.WriteAllText(Path.Combine(run,"cancel.flag"),"cancel");cancel.IsEnabled=false;status.Text="Đang dừng bộ xuất…";}else Close();};
            Closing+=(s,e)=>{if(running){e.Cancel=true;status.Text="Dùng Dừng xuất để kết thúc đợt trước khi đóng.";}};
        }
        static string N(double n)=>n.ToString("R",CultureInfo.CurrentCulture);
        static string Nullable(double? n)=>n.HasValue?N(n.Value):"";
        static double Number(string text){double n;if(!double.TryParse(text,NumberStyles.Float,CultureInfo.CurrentCulture,out n)||double.IsNaN(n)||double.IsInfinity(n))throw new InvalidOperationException("Giá trị không hợp lệ: "+text);return n;}
        static double? Optional(string text)=>string.IsNullOrWhiteSpace(text)?(double?)null:Number(text);
        DetailSettings Read()
        {
            var result=Codec.Clone(source.DetailSettings??new DetailSettings());result.TemplateFile=template.Text.Trim();result.YardToZero=Number(zero.Text);result.YardToBeam=Number(beam.Text);result.Spacing=Number(spacing.Text);
            var count=Number(columns.Text);if(count<1||count>100||count!=Math.Truncate(count))throw new InvalidOperationException("Số chi tiết mỗi hàng phải là số nguyên từ 1 đến 100.");result.Columns=(int)count;result.Gap=Number(gap.Text);if(result.Gap<0)throw new InvalidOperationException("Khoảng trống phải ≥ 0.");
            if(result.Overrides==null)result.Overrides=new Dictionary<string,DetailOverride>();
            foreach(var row in rows)result.Overrides[row.Id]=new DetailOverride{YardToZero=Optional(row.YardToZero),YardToBeam=Optional(row.YardToBeam),Spacing=Optional(row.Spacing),TopLevel=Optional(row.TopLevel)};return result;
        }
        void Column(string title,string path,double width,bool readOnly=true)=>table.Columns.Add(new DataGridTextColumn{Header=title,Binding=new System.Windows.Data.Binding(path){Mode=readOnly?BindingMode.OneWay:BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.LostFocus},IsReadOnly=readOnly,Width=width});
        void PathField(string label,TextBox field,Action browse){form.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,8,0,3)});var row=new DockPanel();var b=new Button{Content="Chọn…",MinWidth=70,Margin=new Thickness(6,0,0,0)};b.Click+=(s,e)=>browse();DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);row.Children.Add(field);form.Children.Add(row);}
        static void NumberField(WrapPanel parent,string label,TextBox input){var p=new StackPanel{Width=220,Margin=new Thickness(0,8,12,0)};p.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,0,0,3)});p.Children.Add(input);parent.Children.Add(p);}
        static void AddButton(WrapPanel parent,string text,Action action){var b=new Button{Content=text,Margin=new Thickness(0,0,8,0)};b.Click+=(s,e)=>action();parent.Children.Add(b);}
    }
}
