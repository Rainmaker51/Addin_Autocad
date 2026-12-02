using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace FoundationStrip
{
    internal static class ProfileWindows
    {
        internal static List<SteelProfile> Steel(Window owner,IEnumerable<SteelProfile> source)
        {
            var rows=Codec.Clone(source.ToList());var win=new Window{Owner=owner,Title="Bộ bố trí thép · khoảng H tự chọn (mm)",Width=1100,Height=550,Resources=owner.Resources,Background=owner.Background,Foreground=owner.Foreground,FontFamily=owner.FontFamily,FontSize=13,WindowStartupLocation=WindowStartupLocation.CenterOwner};var root=new DockPanel{Margin=new Thickness(12)};win.Content=root;
            var message=new TextBlock{Text="Nhóm: strip / beam30 / beam22 / stair. Min ≤ H < Max sẽ chọn bộ có Min lớn nhất. Bộ H≥700 lấy từ mẫu; sửa theo thiết kế đã duyệt.",TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(message,Dock.Top);root.Children.Add(message);var actions=new WrapPanel();DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);var table=new DataGrid{AutoGenerateColumns=false,CanUserAddRows=false,ItemsSource=rows};
            foreach(var col in new[]{new[]{"Tên","Name"},new[]{"Nhóm","Group"},new[]{"H từ","MinHeight"},new[]{"H dưới","MaxHeight"},new[]{"Thanh trên","TopCount"},new[]{"Thanh dưới","BottomCount"},new[]{"Ø chủ","MainDiameter"},new[]{"Ø đai","StirrupDiameter"},new[]{"Ø đế","BaseDiameter"},new[]{"Bước","Spacing"}})table.Columns.Add(new DataGridTextColumn{Header=col[0],Binding=new System.Windows.Data.Binding(col[1]){Mode=BindingMode.TwoWay},Width=col[1]=="Name"?200:85});root.Children.Add(table);List<SteelProfile> result=null;
            Action<string,Action> button=(title,action)=>{var b=new Button{Content=title,Margin=new Thickness(4)};b.Click+=(s,e)=>{try{action();}catch(Exception ex){message.Text=ex.Message;}};actions.Children.Add(b);};button("Thêm bộ",()=>{rows.Add(new SteelProfile());table.Items.Refresh();});button("Nhân bản",()=>{if(table.SelectedItem is SteelProfile p){var copy=Codec.Clone(p);copy.Id=Guid.NewGuid().ToString("N");copy.Name+=" (bản sao)";rows.Add(copy);table.Items.Refresh();}});button("Xóa bộ",()=>{if(table.SelectedItem is SteelProfile p){rows.Remove(p);table.Items.Refresh();}});button("Lưu",()=>{if(!table.CommitEdit(DataGridEditingUnit.Cell,true)||!table.CommitEdit(DataGridEditingUnit.Row,true))throw new InvalidOperationException("Kiểm tra giá trị số trong ô đang sửa.");foreach(var r in rows){r.Validate();if(!new[]{"strip","beam30","beam22","stair"}.Contains(r.Group))throw new InvalidOperationException("Nhóm bộ thép không hợp lệ.");}if(rows.Select(r=>r.Id).Distinct().Count()!=rows.Count||rows.GroupBy(r=>r.Name.Trim(),StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new InvalidOperationException("Tên bộ thép bị trùng.");result=rows;win.Close();});button("Hủy",()=>win.Close());win.ShowDialog();return result;
        }
    }
    internal sealed partial class Panel
    {
        readonly ComboBox brickProfiles=new ComboBox{DisplayMemberPath="Name"};readonly TextBox brickName=new TextBox(),brickCourses=new TextBox(),brickBeam=new TextBox{Text="220"},brickBeamHeight=new TextBox{Text="200"},brickLean=new TextBox{Text="100"},brickOverhang=new TextBox{Text="100"},brickLevel=new TextBox{Text="0"};
        BrickProfile currentBrick;
        void BuildBricks(StackPanel form)
        {
            var body=new StackPanel();var cells=new AdaptiveFields();body.Children.Add(cells);cells.Add("Mẫu móng gạch đã lưu",brickProfiles);cells.Add("Tên cấu hình",brickName);cells.Add("Rộng giằng/dầm (mm)",brickBeam);cells.Add("Cao giằng/dầm (mm)",brickBeamHeight);cells.Add("Dày lót (mm)",brickLean);cells.Add("Nhô lót (mm)",brickOverhang);cells.Add("Cao độ đỉnh (mm)",brickLevel);body.Children.Add(new TextBlock{Text="Bậc từ trên xuống: rộng × cao (mm), cách nhau bằng ;",TextWrapping=TextWrapping.Wrap});body.Children.Add(brickCourses);brickProfiles.SelectionChanged+=(s,e)=>{if(brickProfiles.SelectedItem is BrickProfile p)WriteBrick(p);};
            Button(body,"Áp dụng cho móng gạch chọn",()=>{var p=ReadBrick();Change(()=>{foreach(var f in Selected().Where(f=>f.Brick!=null)){f.Brick=Codec.Clone(p);f.Section.Name=p.Name;}});});Button(body,"Lưu thành loại mới",()=>EditDesignType(NewDesignType("brick"),true));brickEditor=new Expander{Header="Móng gạch · tinh chỉnh từng bậc",Content=body};form.Children.Add(brickEditor);RefreshBricks();
        }
        void RefreshBricks(){if(brickProfiles==null)return;brickProfiles.ItemsSource=Draft.BrickProfiles;brickProfiles.Items.Refresh();brickProfiles.SelectedItem=Draft.BrickProfiles.FirstOrDefault();}
        void WriteBrick(BrickProfile p){currentBrick=p;brickName.Text=p.Name;brickBeam.Text=p.Beam.ToString(CultureInfo.InvariantCulture);brickBeamHeight.Text=p.BeamHeight.ToString(CultureInfo.InvariantCulture);brickLean.Text=p.Lean.ToString(CultureInfo.InvariantCulture);brickOverhang.Text=p.Overhang.ToString(CultureInfo.InvariantCulture);brickLevel.Text=p.Level.ToString(CultureInfo.InvariantCulture);brickCourses.Text=string.Join("; ",p.Courses.Select(c=>c.Width.ToString(CultureInfo.InvariantCulture)+"x"+c.Height.ToString(CultureInfo.InvariantCulture)));}
        internal BrickProfile ReadBrick(){var p=Codec.Clone(currentBrick??Draft.BrickProfiles.First());Func<TextBox,double> n=t=>double.Parse(t.Text,CultureInfo.InvariantCulture);p.Name=brickName.Text.Trim();p.Beam=n(brickBeam);p.BeamHeight=n(brickBeamHeight);p.Lean=n(brickLean);p.Overhang=n(brickOverhang);p.Level=n(brickLevel);p.Courses=brickCourses.Text.Split(';').Where(t=>t.Trim()!="").Select(t=>{var a=t.ToLowerInvariant().Replace('×','x').Split('x');if(a.Length!=2)throw new InvalidOperationException("Nhập bậc theo rộng x cao.");return new BrickCourse{Width=double.Parse(a[0],CultureInfo.InvariantCulture),Height=double.Parse(a[1],CultureInfo.InvariantCulture)};}).ToList();p.Validate();return p;}
        void SaveBrick(bool copy){var p=ReadBrick();if(copy)p.Id=Guid.NewGuid().ToString("N");if(Draft.BrickProfiles.Any(x=>x.Id!=p.Id&&string.Equals(x.Name,p.Name,StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Tên cấu hình đã tồn tại.");Change(()=>{Draft.BrickProfiles.RemoveAll(x=>x.Id==p.Id);Draft.BrickProfiles.Add(p);},false);RefreshBricks();brickProfiles.SelectedItem=Draft.BrickProfiles.Single(x=>x.Id==p.Id);}
        internal void AddBrick(V a,V b){Flush();var p=ReadBrick();if(!Change(()=>{var f=new Footing{A=a,B=b,Brick=p,Section=new Section{Name=p.Name,Width=p.Width,Beam=p.Beam,Height=p.Height,Edge=p.Courses.Last().Height,Root=p.Courses.Last().Height,Sloped=false,Lean=p.Lean,Overhang=p.Overhang,Level=p.Level,Side=p.Template==2?0:-1},LeanStart=p.Overhang,LeanEnd=p.Overhang};AttachDrawType(f);Draft.Number(f);f.KeepEndpoints=Preview.ExactInput;Draft.Footings.Add(f);}))throw new InvalidOperationException(Status.Text);}
    }
}
