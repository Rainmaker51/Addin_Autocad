using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace FoundationStrip
{
    internal sealed partial class Panel
    {
        internal readonly System.Collections.Generic.Dictionary<string,Popup> ToolPopups=new System.Collections.Generic.Dictionary<string,Popup>();
        void BuildSourceBar(WrapPanel row)
        {
            DrawMenu(row,"Nguồn CAD ▾",new[]{"Chọn lưới trục","Quét nhận trục","Cập nhật trục","Nền CAD","Lấy tuyến CAD","Chỉ tuyến CAD"},new Action[]{()=>Request("grid-select"),()=>Request("grid-scan"),()=>Request("grid-refresh"),()=>Request("background"),()=>Request("import"),()=>Request("points")});Button(row,"Đọc lại DWG",()=>Request("reload"));
        }
        void PopupControl(WrapPanel row,string caption,FrameworkElement content)
        {
            content.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty,"ToolText");content.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,FontFamily);content.SetValue(System.Windows.Documents.TextElement.FontSizeProperty,FontSize);var popup=new Popup{Resources=Resources,AllowsTransparency=true,StaysOpen=false,Placement=PlacementMode.Bottom};var border=new Border{Resources=Resources,Padding=new Thickness(12),BorderThickness=new Thickness(1),Child=content,MinWidth=260};border.SetResourceReference(Border.BackgroundProperty,"ToolSurface");border.SetResourceReference(Border.BorderBrushProperty,"ToolBorder");popup.Child=border;ToolPopups[caption]=popup;Button(row,caption,()=>{popup.PlacementTarget=row.Children.OfType<Button>().First(b=>Equals(b.Content,caption));popup.IsOpen=true;});
        }
        void MergeSelection(){var ids=Preview.Selected.ToArray();string merged=null;if(Change(()=>merged=Draft.MergeComponents(ids))){Preview.Mode="select";Preview.Selected=Draft.ExpandComponents(new[]{merged});Preview.SelectionChanged();}}
        void BuildTools(WrapPanel tools)
        {
            Button(tools,"Chọn",()=>Preview.Mode="select");DrawMenu(tools,"Vẽ Móng ▾",new[]{"Móng Băng","Móng Đơn","Móng Gạch","Tuyến nhập là mép ngoài dầm: bật/tắt"},new Action[]{()=>ChooseDrawType("strip"),()=>ChooseDrawType("pad"),()=>ChooseDrawType("brick"),()=>{InputEdge=!InputEdge;Status.Text="Tuyến nhập: "+(InputEdge?"mép ngoài dầm":"tim dầm");}});
            DrawMenu(tools,"Vẽ Dầm ▾",new[]{"Vẽ Dầm","Dầm Chân Thang","Dầm theo điểm CAD","Tuyến nhập là mép ngoài dầm: bật/tắt"},new Action[]{()=>ChooseDrawType("beam"),()=>ChooseDrawType("stair"),()=>ChooseDrawType("beam",true),()=>{InputEdge=!InputEdge;}});
            Button(tools,"Bố trí tự động",Automatic);Button(tools,"Di chuyển",()=>Preview.Mode="move");Button(tools,"Dịch nhãn",()=>Preview.Mode="label");
            DrawMenu(tools,"Gộp / Tách ▾",new[]{"Gộp cấu kiện","Tách tại điểm chọn","Tách theo khoảng cách","Bỏ gộp"},new Action[]{MergeSelection,()=>Preview.Mode="split",SplitAtDistance,()=>Change(()=>Draft.Unmerge(Preview.Selected))});
            Button(tools,"Đảo phía móng gạch",()=>Change(()=>Draft.FlipBrick(Preview.Selected)));
            Check(tools,"Bắt điểm",true,v=>Preview.Snap=v);Check(tools,"Khóa phương",true,v=>Preview.Ortho=v);
            DrawMenu(tools,"Khung nhìn ▾",new[]{"Vừa khung","Đến cấu kiện chọn"},new Action[]{()=>Preview.Fit(),()=>Preview.Fit(Selected())});
            var display=(StackPanel)displayEditor;Check(display,"Nền",true,v=>{Preview.ShowBackground=v;Preview.InvalidateVisual();});Check(display,"Trục",true,v=>{Draft.ShowAxes=v;Preview.Model.ShowAxes=v;Preview.InvalidateVisual();});Check(display,"Dim trục",true,v=>{Draft.ShowAxisDimensions=v;Preview.Model.ShowAxisDimensions=v;Preview.InvalidateVisual();});var scaleBox=fields["scale"];var scale=display.Children[display.Children.IndexOf(scaleBox)-1];display.Children.Remove(scale);display.Children.Remove(scaleBox);display.Children.Add(scale);display.Children.Add(scaleBox);var tableToggle=checks.Values.First(c=>c.Content.ToString().Contains("CAD")&&c.Content.ToString().StartsWith("Xu"));display.Children.Remove(tableToggle);display.Children.Add(tableToggle);PopupControl(tools,"Thể hiện ▾",displayEditor);
            groupFilter.MinWidth=130;groupFilter.SelectionChanged+=(s,e)=>{if(!loading){Preview.Selected.Clear();Refresh();Pick();}};tools.Children.Add(groupFilter);
        }
        void BuildActions(WrapPanel row)
        {
            Button(row,"Hoàn tác",()=>History(false));Button(row,"Làm lại",()=>History(true));Button(row,"Xóa chọn",()=>Change(()=>Draft.Footings.RemoveAll(f=>Preview.Selected.Contains(f.Id))));
            DrawMenu(row,"Tiện ích ▾",new[]{"Đánh số lại","Thông số mở rộng","Chọn cấu kiện từ CAD"},new Action[]{Renumber,()=>SetExtendedColumns(!extendedColumns),()=>Request("pick")});
            DrawMenu(row,"Khôi phục ▾",new[]{"Khôi phục hình","Xóa toàn bộ để làm lại"},new Action[]{()=>Request("restore"),()=>Request("clear-all")});Button(row,"Kiểm tra",CheckDraft);
            DrawMenu(row,"Xuất ▾",new[]{"Xuất Excel","Xuất chi tiết"},new Action[]{()=>Request("excel"),()=>Request("details")});Button(row,"Đặt vị trí CAD",()=>Request("place"));Button(row,"Áp dụng vào CAD",()=>Request("apply"),true);
        }
        void BuildActionFooter(StackPanel footer)
        {
            var bar=new DockPanel{LastChildFill=true};var actions=new WrapPanel();BuildActions(actions);var main=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};var place=actions.Children[actions.Children.Count-2];var apply=actions.Children[actions.Children.Count-1];actions.Children.Remove(place);actions.Children.Remove(apply);main.Children.Add(place);main.Children.Add(apply);DockPanel.SetDock(main,Dock.Right);bar.Children.Add(main);bar.Children.Add(actions);footer.Children.Add(bar);
        }
        void SplitAtDistance()
        {
            var member=One();var panel=new StackPanel();var amount=new TextBox{Text=(member.Length/2).ToString(System.Globalization.CultureInfo.InvariantCulture)};panel.Children.Add(new TextBlock{Text="Khoảng cách từ đầu A (mm)"});panel.Children.Add(amount);Button(panel,"Tách cấu kiện",()=>{double n;if(!double.TryParse(amount.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n))throw new InvalidOperationException("Nhập khoảng cách hợp lệ.");Change(()=>Draft.SplitMember(member.Id,n));});ShowToolWindow("Tách cấu kiện",panel);
        }
    }
}
