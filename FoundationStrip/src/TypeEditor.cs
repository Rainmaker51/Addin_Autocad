using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace FoundationStrip
{
    internal sealed partial class Panel
    {
        static readonly string[] TypeGroups={"strip","beam","pad","stair","brick"};
        void OpenTypeEditor(DesignType existing,bool copy)
        {
            var selected=Selected().FirstOrDefault();var t=existing==null?(selected==null?NewDesignType("strip"):DesignType.From(selected)):Codec.Clone(existing);
            if(copy){t.Id=Guid.NewGuid().ToString("N");t.Name+=" bản sao";}
            bool isNew=!Draft.DesignTypes.Any(x=>x.Id==t.Id);string originalName=t.Name;
            if(isNew){int n=2;while(Draft.DesignTypes.Any(x=>x.Group==t.Group&&x.Name==t.Name))t.Name=originalName+" ("+(n++)+")";}
            var form=new StackPanel{Margin=new Thickness(14)};
            var win=new Window{Title=isNew?"Tạo loại tiết diện":"Sửa loại tiết diện",Width=540,MaxHeight=820,SizeToContent=SizeToContent.Height,Resources=Resources,Background=Background,Foreground=Foreground,FontFamily=FontFamily,FontSize=13,Content=new ScrollViewer{Content=form},WindowStartupLocation=WindowStartupLocation.CenterScreen};
            form.Children.Add(new TextBlock{Text="Nhóm cấu kiện"});var group=new ComboBox{ItemsSource=TypeGroups.Select(Schedule.SheetName).ToList(),SelectedIndex=Array.IndexOf(TypeGroups,t.Group),IsEnabled=isNew};form.Children.Add(group);
            form.Children.Add(new TextBlock{Text="Tên loại",Margin=new Thickness(0,8,0,3)});var name=new TextBox{Text=t.Name};form.Children.Add(name);
            var controls=new StackPanel();form.Children.Add(controls);var values=new Dictionary<string,TextBox>();ComboBox template=null,normal=null,tall=null,padKind=null,padX=null,padY=null;CheckBox sloped=null;TextBox courses=null;var cross=new SectionPreview();form.Children.Add(cross);
            Action render=()=>{
                controls.Children.Clear();values.Clear();courses=null;
                Action<string,string,double> field=(key,label,value)=>{controls.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,6,0,2)});var input=new TextBox{Text=value.ToString("R",CultureInfo.InvariantCulture)};values[key]=input;controls.Children.Add(input);};
                string g=t.Group;
                if(g=="strip"||g=="pad")field("Width",g=="pad"?"B rộng móng (mm)":"Tổng B đế (mm)",t.Section.Width);
                if(g!="pad")field("Beam",g=="brick"?"B giằng (mm)":"B dầm (mm)",t.Section.Beam);
                field("Height",g=="pad"?"Dày móng (mm)":g=="brick"?"Cao giằng (mm)":"H dầm từ đáy đế (mm)",g=="brick"?t.Brick.BeamHeight:t.Section.Height);
                if(g=="pad"){field("PadLength","L dài móng (mm)",t.PadLength??1000);var c=t.Pad??new PadColumn();field("ColumnX","Cổ/cột theo B (mm)",c.X);field("ColumnY","Cổ/cột theo L (mm)",c.Y);padKind=new ComboBox{ItemsSource=new[]{"Cột giữa","Cột biên","Cột góc"},SelectedIndex=Array.IndexOf(new[]{"center","edge","corner"},c.Position)};controls.Children.Add(padKind);padX=new ComboBox{ItemsSource=new[]{"Cột phía trái đế","Cột phía phải đế"},SelectedIndex=c.SideX<0?0:1};controls.Children.Add(padX);padY=new ComboBox{ItemsSource=new[]{"Cột phía đầu A","Cột phía cuối B"},SelectedIndex=c.SideY<0?0:1};controls.Children.Add(padY);}
                if(g=="strip"||g=="pad"){field("Edge","Dày mép đế (mm)",Math.Min(t.Section.Edge,t.Section.Height));field("Root","Dày tại chân cổ/dầm (mm)",Math.Min(t.Section.Root,t.Section.Height));}
                field("Lean","Dày lót (mm)",t.Section.Lean);field("Overhang","Lót nhô cạnh (mm)",t.Section.Overhang);field("LeanStart","Lót nhô đầu mặc định (mm)",t.LeanStart??(g=="beam"||g=="stair"?55:100));field("LeanEnd","Lót nhô cuối mặc định (mm)",t.LeanEnd??(g=="beam"||g=="stair"?55:100));field("Level","Cao độ đỉnh mặc định khi vẽ mới (mm)",t.Section.Level);
                sloped=new CheckBox{Content="Đế vát",IsChecked=t.Section.Sloped,Visibility=g=="strip"||g=="pad"?Visibility.Visible:Visibility.Collapsed,Margin=new Thickness(0,7,0,0)};controls.Children.Add(sloped);
                if(g=="brick"){controls.Children.Add(new TextBlock{Text="Bậc gạch từ trên xuống · rộng × cao, cách nhau bằng ;",TextWrapping=TextWrapping.Wrap});courses=new TextBox{Text=string.Join("; ",t.Brick.Courses.Select(c=>c.Width+"x"+c.Height))};controls.Children.Add(courses);}
                var profiles=new List<SteelProfile>{new SteelProfile{Id="",Name="Tự động theo mẫu / H"}};profiles.AddRange(Draft.DetailSettings.SteelProfiles.Where(p=>g=="strip"?p.Group=="strip":g=="stair"?p.Group=="stair":g=="beam"?(p.Group=="beam22"||p.Group=="beam30"):false));
                Func<string,string,ComboBox> steel=(label,id)=>{controls.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,7,0,2)});var picker=new ComboBox{ItemsSource=profiles,ItemTemplate=NamedTemplate(),SelectedItem=profiles.FirstOrDefault(p=>p.Id==id)??profiles[0]};controls.Children.Add(picker);return picker;};normal=steel("Bộ thép",t.SteelId);tall=steel("Bộ thép khi H ≥ 700",t.TallSteelId);
                controls.Children.Add(new TextBlock{Text="Mẫu chi tiết",Margin=new Thickness(0,7,0,2)});template=new ComboBox{ItemsSource=DesignType.AllowedTemplates(g),SelectedItem=t.Template};if(template.SelectedItem==null)template.SelectedIndex=0;controls.Children.Add(template);
                cross.Section=t.Section;cross.Brick=t.Brick;cross.BeamOnly=g=="beam"||g=="stair";cross.PadOnly=g=="pad";cross.Pad=t.Pad??new PadColumn();cross.InvalidateVisual();
            };
            group.SelectionChanged+=(s,e)=>{if(group.SelectedIndex<0)return;var next=NewDesignType(TypeGroups[group.SelectedIndex]);next.Id=t.Id;next.Name=name.Text;t=next;render();};render();
            var error=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};form.Children.Add(error);
            Button(form,"Lưu định nghĩa loại",()=>{
                try{
                    var updated=Codec.Clone(t);updated.Name=name.Text.Trim();updated.Section.Name=updated.Name;
                    Func<string,double> number=key=>{double n;if(!double.TryParse(values[key].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)||double.IsNaN(n)||double.IsInfinity(n))throw new InvalidOperationException("Nhập số hợp lệ: "+key);return n;};
                    foreach(var pair in values.Where(p=>typeof(Section).GetProperty(p.Key)!=null))typeof(Section).GetProperty(pair.Key).SetValue(updated.Section,number(pair.Key));
                    updated.LeanStart=number("LeanStart");updated.LeanEnd=number("LeanEnd");updated.Section.Sloped=(updated.Group=="strip"||updated.Group=="pad")&&sloped.IsChecked==true;
                    if(updated.Group=="beam"||updated.Group=="stair"){updated.Section.Width=updated.Section.Beam;updated.Section.Edge=updated.Section.Root=Math.Min(200,updated.Section.Height);}
                    if(updated.Group=="pad"){updated.PadLength=number("PadLength");updated.Pad=new PadColumn{X=number("ColumnX"),Y=number("ColumnY"),Position=new[]{"center","edge","corner"}[padKind.SelectedIndex],SideX=padX.SelectedIndex==0?-1:1,SideY=padY.SelectedIndex==0?-1:1};updated.Pad.Validate(updated.Section.Width,updated.PadLength.Value);updated.Section.Beam=Math.Min(updated.Section.Width,updated.Pad.X+80);if(!updated.Section.Sloped)updated.Section.Edge=updated.Section.Root=updated.Section.Height;}
                    if(updated.Group=="strip"&&!updated.Section.Sloped)updated.Section.Root=updated.Section.Edge;
                    if(updated.Group=="brick"){
                        var b=updated.Brick;b.Name=updated.Name;b.Beam=updated.Section.Beam;b.BeamHeight=number("Height");b.Lean=updated.Section.Lean;b.Overhang=updated.Section.Overhang;b.Level=updated.Section.Level;
                        b.Courses=courses.Text.Split(';').Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>{var a=x.ToLowerInvariant().Replace('×','x').Split('x');if(a.Length!=2)throw new InvalidOperationException("Nhập bậc gạch theo rộng x cao.");return new BrickCourse{Width=double.Parse(a[0],CultureInfo.InvariantCulture),Height=double.Parse(a[1],CultureInfo.InvariantCulture)};}).ToList();b.Validate();updated.Section.Width=b.Width;updated.Section.Height=b.Height;updated.Section.Edge=updated.Section.Root=b.Courses.Last().Height;
                    }
                    updated.Template=(string)template.SelectedItem;updated.SteelId=((SteelProfile)normal.SelectedItem).Id;updated.TallSteelId=((SteelProfile)tall.SelectedItem).Id;updated.Validate();
                    if(Draft.DesignTypes.Any(x=>x.Id!=updated.Id&&x.Group==updated.Group&&string.Equals(x.Name,updated.Name,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Tên loại đã tồn tại trong nhóm.");
                    if(Change(()=>{Draft.DesignTypes.RemoveAll(x=>x.Id==updated.Id);Draft.DesignTypes.Add(updated);foreach(var f in Draft.Footings.Where(x=>x.DesignTypeId==updated.Id))f.Section.Name=updated.Name;},false)){win.Close();Status.Text="Đã lưu loại. Cấu kiện đã vẽ giữ kích thước; dùng Cập nhật cấu kiện cùng loại khi cần.";}
                }catch(Exception ex){error.Text=ex.Message;}
            },true);Button(form,"Hủy",()=>win.Close());win.ShowDialog();
        }
    }
}
