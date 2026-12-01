using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace FoundationStrip
{
    internal sealed partial class Panel
    {
        TextBlock typePlaceholder;
        Action pendingTableEdit;bool finishingTable;
        readonly Dictionary<DataGridColumn,string> tableKeys=new Dictionary<DataGridColumn,string>();
        void UpdateTypePlaceholder(){if(typePlaceholder!=null){typePlaceholder.Text=Draft.Types.Count==0?"Chưa lưu loại tiết diện":"Chọn loại đã lưu";typePlaceholder.Visibility=types.SelectedItem==null?Visibility.Visible:Visibility.Collapsed;}}
        void ConfigureTable()
        {
            AddTableColumn("Mã","Code","code");AddTableColumn("Loại","TypeDisplay","type");AddTableColumn("Vị trí / trục","Location","location");
            AddTableColumn("Vị trí dầm","SideName","side",new[]{"Cân","Lệch trái","Lệch phải"});AddTableColumn("Dạng đế","BaseShapeName","shape",new[]{"Vát","Chữ nhật"});
            AddTableColumn("B đế (mm)","Width","width");AddTableColumn("B dầm (mm)","Section.Beam","beam");AddTableColumn("H dầm / dày móng (mm)","Section.Height","height");AddTableColumn("Ø chủ / DK (mm)","MainDiameterDisplay","diameter");AddTableColumn("L (m) · tự tính","LengthM","length",null,true);
            AddTableColumn("Cao độ (mm)","Section.Level","level");AddTableColumn("Dày mép (mm)","Section.Edge","edge");AddTableColumn("Dày chân (mm)","Section.Root","root");AddTableColumn("Dày lót (mm)","Section.Lean","lean");AddTableColumn("Nhô lót (mm)","Section.Overhang","overhang");AddTableColumn("Ghi chú","Note","note");
            AddTableColumn("Tiết diện (mm)","BeamSize","beamSize",null,true);AddTableColumn("Trạng thái","TypeState","state",null,true);SetExtendedColumns(false);
            List.BeginningEdit+=(s,e)=>{if(loading||e.Column.IsReadOnly){e.Cancel=true;return;}if(timer.IsEnabled){try{Flush();}catch(Exception ex){Status.Text=ex.Message;}e.Cancel=true;}};
            List.CellEditEnding+=(s,e)=>{
                if(loading||e.EditAction!=DataGridEditAction.Commit)return;
                var f=e.Row.Item as Footing;if(f==null)return;string value=e.EditingElement is TextBox text?text.Text:(e.EditingElement as ComboBox)?.SelectedItem as string;
                string id=f.Id,key=tableKeys[e.Column];
                pendingTableEdit=()=>{if(!EditTableValue(id,key,value))throw new InvalidOperationException(Status.Text);};
                Dispatcher.BeginInvoke(new Action(()=>{try{CommitTable();}catch(Exception ex){Status.Text=ex.Message;}}),DispatcherPriority.Background);
            };
            List.ToolTip="Bấm đúp hoặc F2 để sửa. Enter chốt, Esc hủy. Mỗi ô chỉ sửa dòng đó. L là giá trị hình học tự tính.";
        }
        void AddTableColumn(string title,string path,string key,string[] options=null,bool readOnly=false)
        {
            DataGridColumn column=new DraftColumn{Header=title,Path=path,Options=options,OptionSource=key=="type"?new Func<Footing,string[]>(f=>Draft.DesignTypes.Where(t=>t.Group==f.Group).Select(t=>t.Name).ToArray()):null};
            column.IsReadOnly=readOnly;column.SortMemberPath=path;column.MinWidth=90;column.Width=new DataGridLength(key=="note"?150:key=="diameter"?135:100);tableKeys[column]=key;List.Columns.Add(column);
        }
        internal void CommitTable()
        {
            if(finishingTable)return;finishingTable=true;
            try{
                if(!List.CommitEdit(DataGridEditingUnit.Cell,true)||!List.CommitEdit(DataGridEditingUnit.Row,true))throw new InvalidOperationException("Chốt hoặc hủy ô đang sửa trước.");
                var action=pendingTableEdit;pendingTableEdit=null;if(action!=null){List.CancelEdit(DataGridEditingUnit.Cell);List.CancelEdit(DataGridEditingUnit.Row);action();}
            }finally{finishingTable=false;}
        }
        internal bool EditTableValue(string id,string key,string value)
        {
            var selected=Draft.Footings.SingleOrDefault(f=>f.Id==id);if(selected==null){Status.Text="Móng đã gộp/xóa; chọn lại dòng hiện hành.";return false;}
            Preview.Selected=new HashSet<string>{id};
            return Change(()=>{
                var f=Draft.Footings.Single(x=>x.Id==id);var input=(value??"").Trim();
                if(f.Brick!=null&&!new[]{"code","type","location","note"}.Contains(key))throw new InvalidOperationException("Sửa từng bậc/kích thước trong nhóm Móng gạch rồi Áp dụng cho móng gạch chọn.");
                if(key=="code"){if(Draft.SharedNaming)throw new InvalidOperationException("Mã tự đánh theo trục và cấu tạo; không sửa riêng một tuyến.");if(input.Length==0)throw new InvalidOperationException("Mã không được để trống.");f.Code=input;}
                else if(key=="diameter"){if(f.PadOnly)throw new InvalidOperationException("Móng đơn chưa có mẫu thép chủ.");double d;if(!double.TryParse(input,NumberStyles.Float,CultureInfo.InvariantCulture,out d)||double.IsNaN(d)||double.IsInfinity(d)||d<=0)throw new InvalidOperationException("Nhập đường kính thép chủ / DK > 0.");DetailOverride row;if(!Draft.DetailSettings.Overrides.TryGetValue(f.Id,out row))Draft.DetailSettings.Overrides[f.Id]=row=new DetailOverride();row.MainDiameter=d;}
                else if(key=="location")f.Location=value??"";
                else if(key=="note")f.Note=value??"";
                else if(key=="type"){
                    var type=Draft.DesignTypes.FirstOrDefault(t=>t.Group==f.Group&&t.Name==input);if(type==null)throw new InvalidOperationException("Chọn loại đã lưu trong danh sách hoặc tạo loại ở tab Quản lý loại.");type.Apply(f);
                }else if(key=="side"){
                    if(f.PadOnly)throw new InvalidOperationException("Móng đơn hiện đặt cân tâm.");if(input!="Cân"&&input!="Lệch trái"&&input!="Lệch phải")throw new InvalidOperationException("Chọn Cân / Lệch trái / Lệch phải.");f.Section.Side=input=="Cân"?0:input=="Lệch trái"?1:-1;
                }else if(key=="shape"){
                    if(f.BeamOnly||f.PadOnly)throw new InvalidOperationException("Dầm riêng không có đế; móng đơn dùng bản chữ nhật.");if(input!="Vát"&&input!="Chữ nhật")throw new InvalidOperationException("Chọn Vát / Chữ nhật.");f.Section.Sloped=input=="Vát";if(!f.Section.Sloped)f.Section.Root=f.Section.Edge;
                }else{
                    if(key=="length")throw new InvalidOperationException("Chiều dài tự tính; chỉnh đầu/cuối tuyến để thay đổi.");
                    if(f.BeamOnly&&new[]{"width","edge","root"}.Contains(key))throw new InvalidOperationException("Dầm riêng không có đế.");if(f.PadOnly&&new[]{"beam","edge","root"}.Contains(key))throw new InvalidOperationException("Sửa B/L/dày móng đơn trong bộ thông số riêng.");
                    var names=new Dictionary<string,string>{{"width","Width"},{"beam","Beam"},{"height","Height"},{"level","Level"},{"edge","Edge"},{"root","Root"},{"lean","Lean"},{"overhang","Overhang"}};
                    if(!names.ContainsKey(key))throw new InvalidOperationException("Cột chưa hỗ trợ chỉnh sửa.");double number;
                    if(!double.TryParse(input,NumberStyles.Float,CultureInfo.InvariantCulture,out number)&&!double.TryParse(input,NumberStyles.Float,CultureInfo.CurrentCulture,out number)||double.IsNaN(number)||double.IsInfinity(number))throw new InvalidOperationException("Nhập số hợp lệ cho "+key+".");
                    typeof(Section).GetProperty(names[key]).SetValue(f.Section,number,null);
                }
                if(f.BeamOnly){f.Section.Width=f.Section.Beam;f.Section.Sloped=false;f.Section.Edge=Math.Min(f.Section.Edge,f.Section.Height);f.Section.Root=f.Section.Edge;}
            });
        }
        internal void ResetAfterClear(Project clean)
        {
            timer.Stop();pendingTableEdit=null;finishingTable=true;try{List.CancelEdit(DataGridEditingUnit.Cell);List.CancelEdit(DataGridEditingUnit.Row);}finally{finishingTable=false;}
            Set(clean);LoadSection(clean.Types.FirstOrDefault()??new Section());loading=true;
            foreach(var key in new[]{"startExtra","endExtra","ax","ay","by","dx","dy","angle","labelX","dimX"})fields[key].Text="0";
            fields["leanStart"].Text=fields["leanEnd"].Text="100";fields["bx"].Text="5000";fields["labelY"].Text="250";fields["dimY"].Text="500";fields["code"].Text=fields["note"].Text=fields["location"].Text="";loading=false;
        }
    }
    // Editors hold a draft value, never a live two-way binding into the design model.
    // This permits validation/Undo and editing calculated display properties through the command handler.
    internal sealed class DraftColumn : DataGridColumn
    {
        internal string Path;internal string[] Options;internal Func<Footing,string[]> OptionSource;
        object Value(object item){object value=item;foreach(string name in Path.Split('.'))value=value?.GetType().GetProperty(name)?.GetValue(value,null);return value;}
        protected override FrameworkElement GenerateElement(DataGridCell cell,object dataItem){var text=new TextBlock{VerticalAlignment=VerticalAlignment.Center};if(dataItem is Footing f&&(f.BeamOnly&&Path=="Width"||f.PadOnly&&Path=="Section.Beam")){text.Text="—";return text;}text.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(Path){Mode=BindingMode.OneWay});return text;}
        protected override FrameworkElement GenerateEditingElement(DataGridCell cell,object dataItem){string value=Convert.ToString(Value(dataItem),CultureInfo.CurrentCulture);var options=OptionSource!=null?OptionSource((Footing)dataItem):Options;if(options!=null)return new ComboBox{ItemsSource=options,SelectedItem=OptionSource!=null?((Footing)dataItem).Type:value,MinWidth=80,IsTextSearchEnabled=true};return new TextBox{Text=value??"",MinWidth=60};}
        protected override object PrepareCellForEdit(FrameworkElement editingElement,RoutedEventArgs editingEventArgs){editingElement.Focus();if(editingElement is TextBox text){text.SelectAll();return text.Text;}return (editingElement as ComboBox)?.SelectedItem;}
    }
}
