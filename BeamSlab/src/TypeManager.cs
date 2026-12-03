using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Newtonsoft.Json;
namespace BeamSlab
{
    internal sealed partial class Panel
    {
        string typeFilter="Tất cả",typeQuery="",conflictPolicy="Giữ loại đã có";
        readonly HashSet<string> selectedTypes=new HashSet<string>();
        bool buildingTypes;
        void BuildTypeManager()
        {
            if(buildingTypes)return;
            buildingTypes=true;
            try
            {
                types.Children.Clear();types.Margin=new Thickness(6);
                types.Children.Add(new TextBlock{Text="Loại dùng chung: tiết diện + bộ thép + mẫu chi tiết. Đổi loại giữ tuyến, vị trí, phía lệch và cao độ.",TextWrapping=TextWrapping.Wrap});
                var groups=Combo(new[]{"Tất cả","Dầm","Sàn"},typeFilter);types.Children.Add(groups);
                var search=new TextBox{Text=typeQuery,ToolTip="Tìm tên / kích thước",MinHeight=28};types.Children.Add(search);
                var list=new ListBox{SelectionMode=SelectionMode.Extended,MinHeight=130,MaxHeight=210,DisplayMemberPath="Name"};
                list.SetResourceReference(BackgroundProperty,"ToolInput");list.SetResourceReference(ForegroundProperty,"ToolText");
                types.Children.Add(list);
                var info=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};types.Children.Add(info);
                bool choosing=false;
                void RefreshList()
                {
                    choosing=true;
                    list.ItemsSource=Plan.Types.Where(t=>(typeFilter=="Tất cả" || t.Group==(typeFilter=="Dầm"?"beam":"slab")) &&
                        (t.Name+" "+t.Width+"x"+t.Depth).IndexOf(typeQuery.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToList();
                    foreach(var t in list.Items.Cast<BeamType>().Where(t=>selectedTypes.Contains(t.Id)).ToArray())list.SelectedItems.Add(t);
                    choosing=false;Describe();
                }
                void Describe()
                {
                    var t=list.SelectedItem as BeamType;
                    info.Text=t==null?"Chọn loại để xem thông số.":t.Name+" · "+(t.Group=="beam"?t.Width+"×"+t.Depth:"S="+t.Depth)+
                        "\nThép: "+(string.IsNullOrWhiteSpace(t.Steel)?"Theo mẫu":t.Steel)+" · Mẫu: "+t.Template+
                        "\nĐang dùng: "+string.Join(", ",Plan.Beams.Where(b=>b.TypeId==t.Id).Select(b=>b.Code).Concat(Plan.Zones.Where(z=>z.TypeId==t.Id).Select(z=>z.Code)).Distinct());
                }
                BeamType Chosen()=>list.SelectedItem as BeamType??throw new InvalidOperationException("Chọn loại trong danh sách.");
                list.SelectionChanged+=(s,e)=>{if(choosing)return;selectedTypes.Clear();foreach(BeamType t in list.SelectedItems)selectedTypes.Add(t.Id);if(list.SelectedItem is BeamType b && b.Group=="beam")typeId=b.Id;Describe();};
                groups.SelectionChanged+=(s,e)=>{typeFilter=(string)groups.SelectedItem;RefreshList();};
                search.TextChanged+=(s,e)=>{typeQuery=search.Text;RefreshList();};
                Button(types,"Tạo loại từ cấu kiện / thông số",()=>Run(()=>EditType(null)));
                Button(types,"Sửa tên / tiết diện / thép / mẫu",()=>Run(()=>EditType(Chosen())));
                Button(types,"Nhân bản loại",()=>Run(()=>{var t=Plan.Copy(Chosen());t.Id=Plan.NewId();t.Name+=" bản sao";EditType(t);}));
                Button(types,"Áp dụng loại cho cấu kiện chọn",()=>Run(()=>ApplyType(Chosen(),false)));
                Button(types,"Cập nhật cấu kiện cùng loại",()=>Run(()=>ApplyType(Chosen(),true)));
                Button(types,"Xóa loại chưa dùng",()=>Run(()=>
                {
                    var t=Chosen();
                    if(Plan.Beams.Any(b=>b.TypeId==t.Id)||Plan.Zones.Any(z=>z.TypeId==t.Id))throw new InvalidOperationException("Loại đang dùng. Đổi loại cho cấu kiện trước khi xóa.");
                    if(t.Group=="beam" && Plan.Types.Count(x=>x.Group=="beam")==1)throw new InvalidOperationException("Cần giữ ít nhất một loại dầm.");
                    Edit(p=>p.Types.RemoveAll(x=>x.Id==t.Id));
                }));
                void Export(bool all)
                {
                    var picked=all?Plan.Types:Plan.Types.Where(t=>selectedTypes.Contains(t.Id)).ToList();
                    if(picked.Count==0)throw new InvalidOperationException("Chọn loại để xuất.");
                    var dialog=new SaveFileDialog{Filter="Thư viện loại (*.json)|*.json",FileName="BeamSlab-types.json"};
                    if(dialog.ShowDialog()==true)File.WriteAllText(dialog.FileName,JsonConvert.SerializeObject(new BeamTypeLibrary{Types=Plan.Copy(picked)},Formatting.Indented),System.Text.Encoding.UTF8);
                }
                Button(types,"Xuất loại đang chọn ra JSON",()=>Run(()=>Export(false)));
                Button(types,"Xuất toàn bộ loại ra JSON",()=>Run(()=>Export(true)));
                types.Children.Add(new TextBlock{Text="Khi nhập bị trùng loại"});
                var conflict=Combo(new[]{"Giữ loại đã có","Thay định nghĩa loại trùng","Tạo bản sao loại trùng"},conflictPolicy);types.Children.Add(conflict);
                conflict.SelectionChanged+=(s,e)=>conflictPolicy=(string)conflict.SelectedItem;
                Button(types,"Nạp loại từ JSON",()=>Run(()=>
                {
                    var dialog=new OpenFileDialog{Filter="Thư viện loại (*.json)|*.json"};if(dialog.ShowDialog()!=true)return;
                    if(new FileInfo(dialog.FileName).Length>48*1024*1024)throw new InvalidOperationException("File loại vượt 48 MB.");
                    var library=JsonConvert.DeserializeObject<BeamTypeLibrary>(File.ReadAllText(dialog.FileName));
                    Edit(p=>library.Import(p,conflict.SelectedIndex));
                    Status.Text="Đã nạp định nghĩa. Cấu kiện đã vẽ giữ thông số; dùng Cập nhật cấu kiện cùng loại khi cần.";
                }));
                types.Children.Add(new TextBlock{Text="JSON mang theo thông tin thép và DWG mẫu đã chọn. Sửa định nghĩa không tự đổi kích thước cấu kiện đã vẽ. Mẫu/thép dành cho bước xuất chi tiết.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,0)});
                RefreshList();
            }
            finally{buildingTypes=false;}
        }
        internal void ApplyType(BeamType type,bool all)
        {
            if(!all && Selection.Count==0)throw new InvalidOperationException("Chọn cấu kiện trên preview hoặc bảng trước.");
            if(all && MessageBox.Show("Cập nhật tất cả cấu kiện cùng loại? Thông số tiết diện chỉnh riêng sẽ được thay bằng loại.","Cập nhật loại",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
            Edit(p=>
            {
                var beams=p.Beams.Where(b=>all?b.TypeId==type.Id:Selection.Contains(b.Id)).ToArray();
                var zones=p.Zones.Where(z=>all?z.TypeId==type.Id:Selection.Contains(z.Id)).ToArray();
                if((!all && p.Openings.Any(z=>Selection.Contains(z.Id))) || type.Group=="beam" && zones.Length>0 || type.Group=="slab" && beams.Length>0)
                    throw new InvalidOperationException("Loại khác nhóm cấu kiện đang chọn.");
                foreach(var b in beams){b.Width=type.Width;b.Depth=type.Depth;b.TypeId=type.Id;b.Edited=true;}
                foreach(var z in zones){z.Depth=type.Depth;z.TypeId=type.Id;}
            },type.Group=="beam");
        }
        BeamType EditType(BeamType existing)
        {
            var beam=Plan.Beams.FirstOrDefault(b=>Selection.Contains(b.Id));var zone=Plan.Zones.FirstOrDefault(z=>Selection.Contains(z.Id));
            var t=existing==null?(zone!=null?new BeamType{Group="slab",Name="Sàn mới",Depth=zone.Depth??Plan.SlabDepth}:
                new BeamType{Name="Dầm mới",Width=beam?.Width??Type.Width,Depth=beam?.Depth??Type.Depth}):Plan.Copy(existing);
            if(existing==null)
            {
                var source=Plan.Types.FirstOrDefault(x=>x.Id==(zone?.TypeId??beam?.TypeId));
                if(source!=null){var name=t.Name;var width=t.Width;var depth=t.Depth;t=Plan.Copy(source);t.Id=Plan.NewId();t.Name=name;t.Width=width;t.Depth=depth;}
            }
            var form=new StackPanel{Margin=new Thickness(12)};
            var dialog=Dialog(Plan.Types.Any(x=>x.Id==t.Id)?"Sửa định nghĩa loại":"Tạo loại",form);
            var group=Combo(new[]{"Dầm","Sàn"},t.Group=="beam"?"Dầm":"Sàn");group.IsEnabled=!Plan.Types.Any(x=>x.Id==t.Id);form.Children.Add(group);
            var inputs=new Dictionary<string,TextBox>();
            void Field(string key,string label,string value)
            {
                form.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,5,0,2)});
                var box=new TextBox{Text=value??"",MinHeight=30};inputs[key]=box;form.Children.Add(box);
            }
            Field("name","Tên loại",t.Name);
            Field("width","B dầm (mm) · bỏ qua với sàn",t.Width.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Field("depth","H dầm / chiều dày sàn (mm)",t.Depth.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Field("steel","Bộ thép / cấu tạo theo mẫu",t.Steel);
            Field("tall","Bộ thép dầm H ≥ 700",t.TallSteel);
            Field("template","Tên mẫu chi tiết",t.Template);
            var sketch=new SectionSketch{Height=125,Section=new BeamSection{Width=t.Width,Height=t.Depth,Top=0}};form.Children.Add(sketch);
            void PreviewType()
            {
                if(double.TryParse(inputs["width"].Text,out var w)&&double.TryParse(inputs["depth"].Text,out var h)&&w>0&&h>0)
                {sketch.Section=new BeamSection{Width=w,Height=h,Top=0};sketch.InvalidateVisual();}
            }
            inputs["width"].TextChanged+=(s,e)=>PreviewType();inputs["depth"].TextChanged+=(s,e)=>PreviewType();
            Button(form,"Chọn DWG mẫu kèm theo loại",()=>Run(()=>
            {
                var file=new OpenFileDialog{Filter="DWG (*.dwg)|*.dwg"};if(file.ShowDialog()!=true)return;
                if(new FileInfo(file.FileName).Length>20*1024*1024)throw new InvalidOperationException("Mẫu DWG vượt 20 MB.");
                t.TemplateData=Convert.ToBase64String(File.ReadAllBytes(file.FileName));inputs["template"].Text=Path.GetFileName(file.FileName);
            }));
            var error=new TextBlock{TextWrapping=TextWrapping.Wrap};form.Children.Add(error);
            bool saved=false;
            Button(form,"Lưu định nghĩa loại",()=>
            {
                try
                {
                    double NumberValue(string key)=>double.Parse(inputs[key].Text.Trim().Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture);
                    t.Name=inputs["name"].Text.Trim();t.Width=NumberValue("width");t.Depth=NumberValue("depth");
                    t.Steel=inputs["steel"].Text;t.TallSteel=inputs["tall"].Text;t.Template=inputs["template"].Text.Trim();
                    t.Group=Equals(group.SelectedItem,"Sàn")?"slab":"beam";BeamTypeLibrary.Validate(t);
                    if(Plan.Types.Any(x=>x.Id!=t.Id && x.Group==t.Group && string.Equals(x.Name,t.Name,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Tên loại đã tồn tại trong nhóm.");
                    selectedTypes.Clear();selectedTypes.Add(t.Id);Edit(p=>{p.Types.RemoveAll(x=>x.Id==t.Id);p.Types.Add(t);});saved=true;dialog.Close();
                }catch(Exception ex){error.Text=ex.Message;}
            });
            Button(form,"Hủy",()=>dialog.Close());
            Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(dialog);
            return saved?t:null;
        }
    }
    public sealed class BeamTypeLibrary
    {
        public int Version {get;set;}=1;
        public List<BeamType> Types {get;set;}=new List<BeamType>();
        internal static void Validate(BeamType t)
        {
            if(t==null || string.IsNullOrWhiteSpace(t.Id)||string.IsNullOrWhiteSpace(t.Name) || (t.Group!="beam"&&t.Group!="slab") ||
               double.IsNaN(t.Width)||double.IsInfinity(t.Width)||double.IsNaN(t.Depth)||double.IsInfinity(t.Depth)||t.Width<1||t.Depth<1)
                throw new InvalidOperationException("Loại có tên, nhóm hoặc kích thước không hợp lệ.");
            if(t.TemplateData!=null){if(t.TemplateData.Length>28000000)throw new InvalidOperationException("Mẫu vượt 20 MB.");Convert.FromBase64String(t.TemplateData);}
        }
        internal void Import(Plan plan,int conflict)
        {
            if(Version!=1 || Types==null || Types.Count>1000 || conflict<0||conflict>2)throw new InvalidOperationException("Thư viện loại không hợp lệ.");
            foreach(var t in Types)Validate(t);
            if(Types.Select(t=>t.Id).Distinct().Count()!=Types.Count)throw new InvalidOperationException("File có ID loại trùng.");
            foreach(var incoming in Types)
            {
                var t=Plan.Copy(incoming);var old=plan.Types.FirstOrDefault(x=>x.Id==t.Id || x.Group==t.Group&&string.Equals(x.Name,t.Name,StringComparison.OrdinalIgnoreCase));
                if(old!=null)
                {
                    if(conflict==0)continue;
                    if(conflict==1){if(old.Group!=t.Group)throw new InvalidOperationException("ID loại trùng khác nhóm.");t.Id=old.Id;plan.Types.Remove(old);}
                    else {t.Id=Plan.NewId();var name=t.Name;int i=2;while(plan.Types.Any(x=>x.Group==t.Group&&x.Name==t.Name))t.Name=name+" ("+(i++)+")";}
                }
                plan.Types.Add(t);
            }
        }
    }
}
