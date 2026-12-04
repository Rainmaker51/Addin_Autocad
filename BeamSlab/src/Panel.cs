using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace BeamSlab
{
    internal sealed partial class Panel : UserControl
    {
        internal Plan Plan = new Plan();
        internal List<Plan> Saved = new List<Plan>();
        internal readonly HashSet<string> Selection = new HashSet<string>();
        internal readonly PlanPreview Preview;
        internal readonly SectionCard CrossCard = new SectionCard();
        internal readonly TextBlock Status = new TextBlock();
        internal string Filter = "Tất cả";
        internal HashSet<string> OpeningWarnings { get; private set; } = new HashSet<string>();
        internal bool Dirty;
        readonly Action<string> request;
        readonly Stack<Plan> undo = new Stack<Plan>(), redo = new Stack<Plan>();
        readonly StackPanel properties = new StackPanel(), types = new StackPanel(), resources = new StackPanel();
        readonly ComboBox plans = new ComboBox { MinWidth = 140, DisplayMemberPath = nameof(Plan.Name), SelectedValuePath = nameof(Plan.Id) };
        readonly DataGrid table = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Extended };
        string typeId;
        bool refreshing;
        internal string RequestedPlan => plans.SelectedValue as string;
        internal BeamType Type => Plan.Types.FirstOrDefault(t => t.Id == typeId && t.Group=="beam") ?? Plan.Types.First(t=>t.Group=="beam");
        internal double RouteSide;
        internal int ResourceRevision=-1;
        internal string ResourceFingerprint;
        internal bool ResourceChoicesDirty;

        internal Panel(Action<string> request)
        {
            this.request = request;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BeamSlab.Theme.xaml"))
                Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
            SetResourceReference(BackgroundProperty, "ToolBackground");
            SetResourceReference(ForegroundProperty, "ToolText");
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
            FontSize = 13;
            Preview = new PlanPreview(this);

            var layout = new DockPanel { LastChildFill = true, Margin = new Thickness(8) };
            var header = new StackPanel();
            header.Children.Add(new TextBlock { Text = "Dầm sàn kết cấu", FontSize = 21 });
            header.Children.Add(new TextBlock { Text = "BeamSlab 0.12.0 · Bản nháp → Áp dụng vào CAD" });
            var head = Bar();
            head.Children.Add(new TextBlock { Text = "Mặt bằng", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            head.Children.Add(plans);
            Menu(head, "Quản lý mặt bằng", ("Danh sách / thông tin tầng", () => request("floors")), ("Mở mặt bằng", () => request("open")), ("Lưu cập nhật", () => request("save")),
                ("Lưu bản mới", () => request("copy")), ("Đổi tên", () => request("rename")), ("Xóa", () => request("delete-plan")), ("Mặt bằng mới", () => request("new")));
            header.Children.Add(head);
            var source = Bar();
            Menu(source, "Nguồn CAD", ("Chọn lưới trục", () => request("grid-select")), ("Quét nhận trục", () => request("grid")),
                ("Cập nhật trục", () => request("grid-refresh")),("Quản lý / sửa tên trục",()=>request("axis-names")),("Nhận tên trục từ ATT",()=>request("axis-att")),("Quét bổ sung cột",()=>request("column-add")),("Chọn layer cột",()=>request("column-layers")),("Cập nhật cột",()=>request("column-refresh")));
            Menu(source, "Nền CAD", ("Chọn layer tường",()=>request("wall-layers")), ("Quét bổ sung nền CAD", () => request("background-add")), ("Chọn lại nền CAD", () => request("background")), ("Cập nhật nền CAD", () => request("background-refresh")), ("Bỏ nền", () => Edit(p =>
            {
                p.Background.Clear();
                p.WallLines.Clear();p.WallLayers.Clear();p.WallWarnings.Clear();p.WallReviewLines.Clear();
                foreach(var handle in p.BackgroundSources.Where(h=>!p.AxisSources.Contains(h)&&!p.ColumnSources.Contains(h)))p.SourceSignatures.Remove(handle);
                p.BackgroundSources.Clear();
            })));
            Button(source, "Đọc lại DWG", () => request("reload"));
            header.Children.Add(source);
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);

            var footer = new DockPanel { LastChildFill = true };
            Status.TextWrapping = TextWrapping.Wrap;
            DockPanel.SetDock(Status, Dock.Top);
            footer.Children.Add(Status);
            var rightActions = Bar();
            Button(rightActions, "Di chuyển mặt bằng", () => request("move"));
            Button(rightActions, "Áp dụng vào CAD", () => request("apply")).SetResourceReference(StyleProperty, "ToolPrimaryButton");
            DockPanel.SetDock(rightActions, Dock.Right);
            footer.Children.Add(rightActions);
            var leftActions = Bar();
            Button(leftActions, "Hoàn tác", () => History(false));
            Button(leftActions, "Làm lại", () => History(true));
            Button(leftActions, "Xóa chọn", DeleteSelection);
            Menu(leftActions, "Tiện ích", ("Đánh số lại", Renumber), ("Tách loại riêng / gộp loại", () => Edit(p => {var groups=p.Beams.Where(b=>Selection.Contains(b.Id)).Select(b=>b.Group).ToArray();foreach(var b in p.Beams.Where(b=>groups.Contains(b.Group)))b.SeparateType=!b.SeparateType;})), ("Đặt vị trí nhãn", () => Preview.ChangeMode("label")),
                ("Thêm nhãn lặp", () => Preview.ChangeMode("repeat-label")), ("Xóa nhãn lặp tại điểm", () => Preview.ChangeMode("delete-label")));
            Menu(leftActions, "Khôi phục", ("Kết nối lại mặt bằng",()=>request("reconnect")),("Chọn điểm chèn block",()=>request("anchor")),
                ("Nhãn / ghi chú về mặc định",()=>request("reset-labels")),("Bảng về mặc định",()=>request("reset-tables")),
                ("Tất cả nhãn / bảng",()=>request("reset-all")),("Khôi phục hình", () => request("restore")),
                ("Xóa toàn bộ để làm lại",()=>request("clear")));
            Button(leftActions, "Kiểm tra", () => Run(() => { Drawing.Validate(Plan); Status.Text = "Dữ liệu mặt bằng hợp lệ."; }));
            Menu(leftActions, "Xuất", ("Xuất chi tiết dầm", () => request("details")), ("Xuất chi tiết vào một DWG riêng",()=>request("details-file")), ("Cấu hình block mặt bằng",()=>request("tag-settings")), ("Xuất block dầm / ký hiệu sàn",()=>request("tags")), ("Chọn khung / vùng trình bày",()=>request("detail-frame")), ("Cấu hình khung",()=>request("detail-frame-settings")), ("Xuất bảng CSV", () => request("csv")));
            footer.Children.Add(leftActions);
            DockPanel.SetDock(footer, Dock.Bottom);
            layout.Children.Add(footer);

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star), MinWidth = 250 });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(7, GridUnitType.Star), MinWidth = 410 });
            var tab = new TabControl();
            foreach (var pair in new[] { ("Thông số", properties), ("Quản lý loại", types), ("Tài nguyên CAD", resources) })
                tab.Items.Add(new TabItem { Header = pair.Item1, Content = new ScrollViewer { Content = pair.Item2, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
            body.Children.Add(tab);
            var splitter = new GridSplitter { Width = 5, HorizontalAlignment = HorizontalAlignment.Stretch };
            splitter.SetResourceReference(BackgroundProperty, "ToolBorder");
            Grid.SetColumn(splitter, 1);
            body.Children.Add(splitter);
            var right = new DockPanel { LastChildFill = true, Margin = new Thickness(5, 0, 0, 0) };
            var tools = Bar();
            Button(tools, "Chọn", () => Preview.ChangeMode("select"));
            Menu(tools, "Vẽ Sàn", ("Vẽ ô / biên sàn", () => Preview.ChangeMode("border")), ("Lấy biên kín CAD", () => request("border")),
                ("Vẽ ô chờ", () => Preview.ChangeMode("opening")), ("Lấy biên ô chờ CAD", () => request("opening")),
                ("Đặt ô đang chọn thành ô chờ", OpeningFromZone), ("Xóa ô sàn đang chọn", DeleteSelection));
            Button(tools, "Vẽ Dầm ▾", () => DrawType(false));
            Button(tools, "Lấy tuyến CAD", () => DrawType(true));
            Button(tools, "Bố trí tự động", Automatic);
            Menu(tools, "Gộp / Tách", ("Gộp cấu kiện", Merge), ("Tách tại điểm chọn", () => Preview.ChangeMode("split")), ("Tách theo dầm giao", SplitCrossing),
                ("Tách theo trục tại đoạn chọn", SeparateGroup), ("Bỏ gộp", SeparateGroup));
            Toggle(tools, "Bắt điểm", true, x => Preview.Snap = x);
            Toggle(tools, "Khóa phương", true, x => Preview.Ortho = x);
            Menu(tools, "Khung nhìn", ("Vừa khung", () => Preview.Fit()), ("Đến cấu kiện chọn", () => Preview.Fit(true)));
            DisplayButton(tools);
            var filter = Combo(new[] { "Tất cả", "Dầm", "Sàn", "Ô chờ" }, "Tất cả");
            filter.SelectionChanged += (s, e) => { Filter = (string)filter.SelectedItem; Selection.Clear(); Refresh(); };
            tools.Children.Add(filter);
            DockPanel.SetDock(tools, Dock.Top);
            right.Children.Add(tools);
            table.Height = 175;
            table.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
            foreach (var col in new[] { ("Mã","Code",85), ("Loại dầm","BeamRole",85), ("Loại","Type",130), ("Vị trí / trục","Axis",115), ("Tiết diện / dày (mm)","Section",138),
                ("L (m) / S (m²)","Size",116), ("Cốt (mm)","Top",95), ("Trạng thái","State",140) })
                table.Columns.Add(new DataGridTextColumn { Header = col.Item1, Binding = new System.Windows.Data.Binding(col.Item2),
                    Width = new DataGridLength(col.Item3), ElementStyle = (Style)Resources["ToolCellText"] });
            table.IsReadOnly=false;
            foreach(var column in table.Columns)column.IsReadOnly=true;
            var roleColumn=table.Columns.First(c=>Equals(c.Header,"Loại dầm"));int roleIndex=table.Columns.IndexOf(roleColumn);table.Columns.Remove(roleColumn);
            table.Columns.Insert(roleIndex,new DataGridComboBoxColumn{Header="Loại dầm",ItemsSource=new[]{"Chính","Phụ"},SelectedItemBinding=new System.Windows.Data.Binding("BeamRole"){Mode=System.Windows.Data.BindingMode.TwoWay},Width=85});
            table.CellEditEnding+=(s,e)=>{if(e.EditAction==DataGridEditAction.Commit && Equals(e.Column.Header,"Loại dầm") && e.Row.Item is Row row && e.EditingElement is ComboBox pick && pick.SelectedItem is string role)
              Dispatcher.BeginInvoke(new Action(()=>Edit(p=>{var member=p.Beams.FirstOrDefault(b=>b.Id==row.Id);if(member!=null)foreach(var b in p.Beams.Where(b=>b.Group==member.Group))b.RoleOverride=role;})));};
            table.SelectionChanged += (s, e) =>
            {
                if (refreshing) return;
                Selection.Clear();
                foreach (Row row in table.SelectedItems) Selection.Add(row.Id);
                RefreshProperties();
                RefreshCrossCard();
                Preview.InvalidateVisual();
            };
            DockPanel.SetDock(table, Dock.Bottom);
            right.Children.Add(table);
            var viewport=new Grid{ClipToBounds=true};
            viewport.Children.Add(Preview);
            CrossCard.HorizontalAlignment=HorizontalAlignment.Left;
            CrossCard.VerticalAlignment=VerticalAlignment.Bottom;
            CrossCard.Margin=new Thickness(8);
            viewport.Children.Add(CrossCard);
            right.Children.Add(viewport);
            Grid.SetColumn(right, 2);
            body.Children.Add(right);
            layout.Children.Add(body);
            Content = layout;
            Loaded += (s, e) => Preview.Fit();
            Button(resources, "Đọc tài nguyên kho", () => request("library"));

            Refresh();
        }

        static WrapPanel Bar() => new WrapPanel { Margin = new Thickness(0, 3, 0, 3) };
        static Button Button(System.Windows.Controls.Panel target, string label, Action run)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 1, 5, 1), MinHeight = 31, Padding = new Thickness(8, 3, 8, 3) };
            button.Click += (s, e) => run();
            target.Children.Add(button);
            return button;
        }
        internal System.Windows.Controls.Primitives.Popup DisplayPopup;
        void DisplayButton(System.Windows.Controls.Panel target)
        {
            Button button = null;
            button = Button(target, "Thể hiện ▾", () =>
            {
                var form = new StackPanel();
                void Check(string label, bool value, Action<Plan, bool> assign) =>
                    Toggle(form, label, value, enabled => Edit(p => assign(p, enabled)));
                Check("Mã và tiết diện dầm chính", Plan.ShowBeamLabels&&Plan.ShowMainBeamLabels, (p,v) => {p.ShowBeamLabels=true;p.ShowMainBeamLabels=v;});
                Check("Mã và tiết diện dầm phụ", Plan.ShowBeamLabels&&Plan.ShowSecondaryBeamLabels, (p,v) => {p.ShowBeamLabels=true;p.ShowSecondaryBeamLabels=v;});
                Check("Mã, cốt và chiều dày sàn", Plan.ShowSlabLabels, (p,v) => p.ShowSlabLabels=v);
                Check("Ký hiệu ô chờ / thông tầng", Plan.ShowOpeningLabels, (p,v) => p.ShowOpeningLabels=v);
                Check("Hatch sàn và ô chờ", Plan.ShowHatches, (p,v) => p.ShowHatches=v);
                Check("Tim dầm", Plan.ShowCenters, (p,v) => p.ShowCenters=v);
                Check("Nền", Plan.ShowBackground, (p,v) => p.ShowBackground=v);
                Check("Trục", Plan.ShowAxes, (p,v) => p.ShowAxes=v);
                Check("Dim trục", Plan.ShowAxisDimensions, (p,v) => p.ShowAxisDimensions=v);
                Number(form, "Tỷ lệ thể hiện 1 :", Plan.Scale, n => Edit(p => p.Scale=Positive(n)));
                Check("Xuất bảng thống kê vào CAD", Plan.ShowTable, (p,v) => p.ShowTable=v);
                DisplayPopup = Popup(button, form,250);
                DisplayPopup.IsOpen = true;
            });
        }

        static System.Windows.Controls.Primitives.Popup Popup(Button button, FrameworkElement content,double minimum=160)
        {
            var border = new Border { Child=content, Padding=new Thickness(minimum>200?8:2), BorderThickness=new Thickness(1), MinWidth=minimum };
            border.SetResourceReference(BackgroundProperty,"ToolSurface");
            border.SetResourceReference(Border.BorderBrushProperty,"ToolBorder");
            var popup = new System.Windows.Controls.Primitives.Popup { PlacementTarget=button, Child=border,
                Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom, StaysOpen=false, AllowsTransparency=true };
            popup.Resources = button.Resources;
            // A detached popup needs the owning control's theme dictionary.
            var parent = button as DependencyObject;
            while (parent != null && !(parent is Panel)) parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
            if (parent is Panel panel) popup.Resources = panel.Resources;
            content.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty,"ToolText");
            popup.Opened+=(s,e)=>content.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));
            content.PreviewKeyDown+=(s,e)=>
            {
                if(e.Key==System.Windows.Input.Key.Escape){popup.IsOpen=false;button.Focus();e.Handled=true;}
            };
            return popup;
        }

        static void Menu(System.Windows.Controls.Panel target, string label, params (string Text, Action Run)[] items)
        {
            Button button = null;
            button = Button(target, label + " ▾", () =>
            {
                var form = new StackPanel();
                System.Windows.Controls.Primitives.Popup menu = null;
                foreach (var item in items)
                {
                    var entry = new Button { Content=item.Text,MinHeight=23,Padding=new Thickness(13,2,10,2),
                        BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Left };
                    entry.Template=(ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='row' Background='{DynamicResource ToolSurface}' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='row' Property='Background' Value='{DynamicResource ToolSelected}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='row' Property='Background' Value='{DynamicResource ToolSelected}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
                    entry.Click+=(s,e)=>{menu.IsOpen=false;item.Run();};
                    form.Children.Add(entry);
                }
                menu=Popup(button,form);
                menu.IsOpen = true;
            });
        }
        static void Toggle(System.Windows.Controls.Panel target, string label, bool value, Action<bool> changed)
        {
            var check = new CheckBox { Content = label, IsChecked = value, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4) };
            check.Checked += (s, e) => changed(true);
            check.Unchecked += (s, e) => changed(false);
            target.Children.Add(check);
        }
        static ComboBox Combo<T>(IEnumerable<T> items, T selected) =>
            new ComboBox { ItemsSource = items.ToList(), SelectedItem = selected, Margin = new Thickness(0, 1, 5, 1), MinHeight = 30 };

        internal void Run(Action operation)
        {
            try { operation(); }
            catch (System.Exception ex) { Status.Text = ex.Message; }
        }

        internal void Load(Plan plan, List<Plan> saved)
        {
            BeamClassification.Consolidate(plan);
            Plan = plan;
            Saved = saved;
            Dirty = false;
            undo.Clear();
            redo.Clear();
            Selection.Clear();
            Preview.ChangeMode("select");
            Refresh();
            Preview.Fit();
        }

        internal void Edit(Action<Plan> change, bool rebuild = false)
        {
            Run(() =>
            {
                var before = Plan;
                var draft = Plan.Copy(Plan);
                change(draft);
                if (rebuild) { PlanGeometry.UpdateEnvelope(draft); PlanGeometry.Rebuild(draft); }
                BeamClassification.Consolidate(draft);
                var graphics = PlanGeometry.Scene(draft);
                undo.Push(before);
                redo.Clear();
                Plan = draft;
                Dirty = true;
                Preview.Edges = graphics;
                Refresh(false);
            });
        }

        void History(bool forward)
        {
            var source = forward ? redo : undo;
            if (source.Count == 0) return;
            (forward ? undo : redo).Push(Plan);
            Plan = source.Pop();
            Dirty = true;
            Selection.Clear();
            Refresh();
        }

        internal void Refresh(bool scene = true)
        {
            refreshing = true;
            try
            {
                if (scene) Preview.Edges = PlanGeometry.Scene(Plan);
                OpeningWarnings = PlanGeometry.OpeningWarnings(Plan);
                var planSelection = plans.SelectedValue as string ?? Plan.Id;
                plans.ItemsSource = Saved.Where(p => p.Id != Plan.Id).Concat(new[] { Plan }).OrderBy(p => p.Name).ToArray();
                plans.SelectedValue = planSelection;
                if (plans.SelectedItem == null) plans.SelectedValue = Plan.Id;
                var rows = Rows().ToArray();
                table.ItemsSource = rows;
                foreach (var row in rows.Where(r => Selection.Contains(r.Id))) table.SelectedItems.Add(row);
                if(table.SelectedItems.Count>0)table.ScrollIntoView(table.SelectedItems[0]);
                RefreshProperties();
                RefreshTypes();
                RefreshCrossCard();
                Status.Text = $"{Plan.Name} · {Plan.Beams.Select(b => b.Group).Distinct().Count()} dầm · {Plan.Zones.Count} ô sàn · {Plan.Openings.Count} ô chờ";
                int offLevel=Plan.Beams.Where(b=>Math.Abs(b.Top-Plan.Top)>.05).Select(b=>b.Group).Distinct().Count();
                if(offLevel>0)Status.Text+=" · "+offLevel+" dầm khác cốt chung";
                if (Plan.Zones.Any(z => z.NeedsReview)) Status.Text += " · Kiểm tra vùng sàn khác cốt / chiều dày vừa nhập";
                if (OpeningWarnings.Count > 0) Status.Text += " · " + OpeningWarnings.Count + " ô chờ giao dầm hoặc vượt biên sàn";
                if(Plan.Zones.Any(z=>z.BottomLevelMissing))Status.Text+=" · Có sàn đáy dầm chưa xác định được dầm bao; giữ cốt cũ";
                if(Plan.LayoutWarnings.Count>0)Status.Text+=" · "+Plan.LayoutWarnings.Count+" dầm đã chỉnh ngoài phạm vi";
                if(Plan.AxisWarnings.Count>0)Status.Text+=" · "+Plan.AxisWarnings.Count+" cảnh báo tên trục";
                if(Plan.WallWarnings.Count>0)Status.Text+=" · "+Plan.WallWarnings.Count+" cảnh báo tường: "+Plan.WallWarnings[0];
                Status.ToolTip=string.Join("\n",Plan.LayoutWarnings.Concat(Plan.AxisWarnings).Concat(Plan.WallWarnings));
                Preview.InvalidateVisual();
            }
            finally { refreshing = false; }
        }

        internal sealed class Row
        {
            public string Id { get; set; }
            public string Code { get; set; }
            public string Type { get; set; }
            public string BeamRole {get;set;}
            public string Axis { get; set; }
            public string Section { get; set; }
            public string Size { get; set; }
            public string Top { get; set; }
            public string State { get; set; }
        }

        internal IEnumerable<Row> Rows()
        {
            if (Filter == "Tất cả" || Filter == "Dầm")
                foreach (var d in Plan.Beams)
                    yield return new Row { Id = d.Id, Code = d.Code, BeamRole=BeamRoles.Role(Plan,d), Type = Plan.Types.FirstOrDefault(t => t.Id == d.TypeId)?.Name ?? "Dầm",
                        Axis = d.AxisLabel ?? "Bổ sung", Section = d.Width + " × " + d.Depth, Size = (StructuralDetails.Protocol.BeamMeasures.DisplayLength(BeamConnections.Length(Plan,new[]{d})) / 1000).ToString("0.000"),
                        Top = d.Top.ToString("0.##"), State = (Math.Abs(d.Top-Plan.Top)>.05?"Khác cốt chung · ":"")+(d.Edited ? "Đã chỉnh riêng" : "") };
            if (Filter == "Tất cả" || Filter == "Sàn")
                foreach (var z in Plan.Zones)
                    yield return new Row { Id = z.Id, Code = z.Code, Type = ZoneLabel(z.Kind), Section = (z.Depth ?? Plan.SlabDepth).ToString("0.##"),
                        Size = PlanGeometry.Area(Plan, z).ToString("0.000"), Top = (z.Top ?? Plan.Top).ToString("0.##"), State = z.NeedsReview ? "Chờ xác nhận" : "" };
            if (Filter == "Tất cả" || Filter == "Ô chờ")
                foreach (var z in Plan.Openings)
                    yield return new Row { Id = z.Id, Code = z.Code, Type = "Ô chờ", State = OpeningWarnings.Contains(z.Id) ? "Kiểm tra biên" : "" };
        }

        static string ZoneLabel(ZoneKind kind) => kind == ZoneKind.Lowered ? "Sàn hạ cốt" : kind == ZoneKind.AtBeamBottom ? "Sàn đáy dầm" :
            kind == ZoneKind.Opening ? "Ô chờ" : "Sàn thường";

        void RefreshProperties()
        {
            properties.Children.Clear();
            properties.Margin = new Thickness(8);
            var common = Bar();
            Number(common, "Cốt mặt trên sàn (mm)", Plan.Top, x => Edit(p => {var old=p.Top;p.Top=x;foreach(var b in p.Beams.Where(b=>!b.IndependentTop&&Math.Abs(b.Top-old)<.01))b.Top=x;}));
            Number(common, "Chiều dày mặc định (mm)", Plan.SlabDepth, x => Edit(p => p.SlabDepth = Positive(x)));
            properties.Children.Add(common);
            var beams = Plan.Beams.Where(b => Selection.Contains(b.Id)).ToArray();
            var zones = Plan.Zones.Where(z => Selection.Contains(z.Id)).ToArray();
            var openings=Plan.Openings.Where(z=>Selection.Contains(z.Id)).ToArray();
            if (beams.Length > 0)
            {
                var b = beams[0];
                TextBoxField(properties, "Mã dầm", b.Code, x => Edit(p =>
                {
                    var groups = p.Beams.Where(t => Selection.Contains(t.Id)).Select(t => t.Group).ToHashSet();
                    var signatures=groups.Select(g=>BeamClassification.Signature(p,g)).Distinct().ToArray();
                    if(string.IsNullOrWhiteSpace(x)||signatures.Length!=1||p.BeamCodes.Any(k=>k.Key!=signatures[0]&&k.Value==x))throw new InvalidOperationException("Mỗi mã dùng cho một loại dầm; chọn các dầm cùng loại và mã chưa dùng.");
                    p.BeamCodes[signatures[0]]=x;
                }));
                var values = Bar();
                Number(values, "B (mm)", b.Width, x => ChangeBeams(t => t.Width = Positive(x), true));
                Number(values, "H (mm)", b.Depth, x => ChangeBeams(t => t.Depth = Positive(x), true));
                Number(values, "Cốt mặt trên (mm)", b.Top, x => ChangeBeams(t => {t.Top = x;t.IndependentTop=true;}));
                Number(values, "Đường kính thép chủ", b.Diameter??(BeamRoles.Role(Plan,b)=="Chính"?20:18), x => Edit(p=>{var groups=p.Beams.Where(m=>Selection.Contains(m.Id)).Select(m=>m.Group).ToArray();foreach(var member in p.Beams.Where(m=>groups.Contains(m.Group)))member.Diameter=Positive(x);}));
                Number(values, "Dịch tim theo tuyến (mm)", b.Shift, x => ChangeBeams(t => t.Shift = x, true));
                properties.Children.Add(values);
                Button(properties,"Chọn dầm đỡ cho tuyến này",()=>BearingChoices.Show(this,b.Group));
                Button(properties,"Áp cốt chung cho dầm được chọn",()=>ChangeBeams(t=>{t.Top=Plan.Top;t.IndependentTop=false;}));
                Button(properties, "Áp cốt này cho cả dầm", () => Edit(p =>
                {
                    foreach (var m in p.Beams.Where(t => t.Group == b.Group)) { m.Top = b.Top; m.IndependentTop=true;m.Edited = true; }
                }));
            }
            else if (zones.Length > 0)
            {
                var z = zones[0];
                var kind = Combo(new[] { ZoneKind.Slab, ZoneKind.Lowered, ZoneKind.AtBeamBottom }, z.Kind);
                kind.ItemTemplate = null;
                kind.ItemsSource = new[] { ZoneKind.Slab, ZoneKind.Lowered, ZoneKind.AtBeamBottom }
                    .Select(k => new KeyValuePair<ZoneKind, string>(k, ZoneLabel(k))).ToArray();
                kind.DisplayMemberPath = "Value";
                kind.SelectedValuePath = "Key";
                kind.SelectedValue = z.Kind;
                kind.SelectionChanged += (s, e) =>
                {
                    if (kind.SelectedValue is ZoneKind k) ChangeZones(t => t.Kind = k);
                };
                properties.Children.Add(kind);
                Number(properties, "Cốt ô (mm)", z.Top ?? Plan.Top, x => ChangeZones(t => t.Top = x));
                Number(properties, "Độ hạ so với cốt chung (mm)", Plan.Top - (z.Top ?? Plan.Top), x => ChangeZones(t => t.Top = Plan.Top - x));
                Number(properties, "Chiều dày ô (mm)", z.Depth ?? Plan.SlabDepth, x => ChangeZones(t => t.Depth = Positive(x)));
                Button(properties, "Về cốt / chiều dày mặc định", () => ChangeZones(t => { t.Top = null; t.Depth = null; }));
                if (zones.Any(t => t.NeedsReview))
                {
                    Button(properties, "Giữ các vùng thông số riêng", () => ChangeZones(t => t.NeedsReview = false));
                    Button(properties, "Hợp các vùng đã chọn theo ô đầu", () => Edit(p =>
                    {
                        foreach (var zone in p.Zones.Where(t => Selection.Contains(t.Id)))
                        { zone.Top = z.Top; zone.Depth = z.Depth; zone.Kind = z.Kind; zone.NeedsReview = false; }
                    }, true));
                }
            }
            else if(openings.Length>0)
            {
                var opening=openings[0];
                void ChangeOpening(Action<Zone> change)=>Edit(p=>{foreach(var z in p.Openings.Where(z=>Selection.Contains(z.Id)))change(z);});
                TextBoxField(properties,"Nội dung ô chờ",opening.Code,x=>ChangeOpening(z=>z.Code=x.Trim()));
                Number(properties,"Độ vát cạnh trái (mm)",opening.OpeningInsetX,x=>ChangeOpening(z=>z.OpeningInsetX=Positive(x)));
                Number(properties,"Độ vát cạnh dưới (mm)",opening.OpeningInsetY,x=>ChangeOpening(z=>z.OpeningInsetY=Positive(x)));
            }
        }

        internal static double Positive(double value)
        {
            if (value < 1) throw new InvalidOperationException("Kích thước phải từ 1 mm.");
            return value;
        }

        void ChangeBeams(Action<Member> operation, bool rebuild = false) => Edit(p =>
        {
            foreach (var b in p.Beams.Where(x => Selection.Contains(x.Id))) { operation(b); b.Edited = true; }
        }, rebuild);

        void ChangeZones(Action<Zone> operation) => Edit(p =>
        {
            foreach (var z in p.Zones.Where(x => Selection.Contains(x.Id))){var oldTop=z.Top;var kind=z.Kind;operation(z);if(kind==ZoneKind.AtBeamBottom&&z.Kind==kind&&z.Top!=oldTop)z.Kind=ZoneKind.Lowered;}
        });

        void RefreshTypes() => BuildTypeManager();

        internal void ShowResources(List<AssetChoice> choices, int revision, Dictionary<string, AssetChoice> current)
        {
            ResourceRevision=revision;ResourceChoicesDirty=false;
            ResourceFingerprint=Newtonsoft.Json.JsonConvert.SerializeObject(current.OrderBy(x=>x.Key).ToArray());
            resources.Children.Clear();

            resources.Margin = new Thickness(8);
            Button(resources, "Đọc lại tài nguyên kho", () => request("library"));
            var fields = new Dictionary<string, ComboBox>();
            foreach (var role in CadResources.Roles)
            {
                current.TryGetValue(role.Role, out var saved);
                var options = choices.Where(a => a.Kind == role.Kind).OrderBy(a => a.Name).ToArray();
                var pick = Combo(options, options.FirstOrDefault(a => a.Id == saved?.Id && a.SourceId == saved.SourceId));
                resources.Children.Add(new TextBlock { Text = role.Label });
                resources.Children.Add(pick);
                fields[role.Role] = pick;
                pick.SelectionChanged+=(s,e)=>ResourceChoicesDirty=true;
            }
            Button(resources, "Lưu lựa chọn", () => Run(() =>
            {
                CadResources.Save(fields.Where(x => x.Value.SelectedItem != null).ToDictionary(x => x.Key, x => (AssetChoice)x.Value.SelectedItem), revision);
                request("library");
            }));
        }

        internal void RefreshCrossCard() => CrossCard.Set(Plan,Selection);

        internal TypePicker CreateTypePicker(bool importing)
        {
            return new TypePicker(Plan.Types.Where(t=>t.Group=="beam").ToList(),Type,RouteSide,Resources,importing,()=>EditType(new BeamType{Name="Dầm mới"}));
        }

        void Automatic()
        {
            Run(() =>
            {
                if (Plan.Axes.Count == 0) throw new InvalidOperationException("Quét nhận trục trước khi bố trí.");
                var form = new StackPanel { Margin = new Thickness(14) };
                form.Children.Add(new TextBlock { Text = "Lưới nhận từ CAD · " + Plan.Axes.Count +
                    " trục\nBố trí dầm và sàn chỉ thay đổi bản nháp.", TextWrapping = TextWrapping.Wrap });
                ComboBox Picker(string label)
                {
                    form.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 3) });
                    var box = Combo(Plan.Types.Where(t=>t.Group=="beam").ToList(), Type);
                    form.Children.Add(box);
                    return box;
                }
                var edge = Picker("Loại tiết diện dầm biên");
                var middle = Picker("Loại tiết diện dầm giữa");
                var wall=Picker("Loại tiết diện dầm đỡ tường (theo layer đã chọn)");wall.SelectedItem=Plan.Types.FirstOrDefault(t=>t.Id==Plan.WallBeamTypeId)??Type;
                double x = Plan.ColumnFaceX, y = Plan.ColumnFaceY, top = Plan.Top, depth = Plan.SlabDepth, tolerance=Plan.BorderTolerance;
                Number(form, "Mép cột theo phương X (mm)", x, n => x = n);
                Number(form, "Mép cột theo phương Y (mm)", y, n => y = n);
                form.Children.Add(new TextBlock { Text = "Khoảng cách từ trục đến mép ngoài cột. Nhập 0 khi trục chính là mép ngoài dầm.",
                    TextWrapping = TextWrapping.Wrap });
                Number(form, "Cốt mặt trên sàn (mm)", top, n => top = n);
                Number(form, "Chiều dày sàn mặc định (mm)", depth, n => depth = n);
                Number(form, "Dung sai biên sàn (mm)", tolerance, n => tolerance = n);
                var overwrite = new CheckBox { Content = "Bố trí lại cả dầm đã chỉnh riêng", IsChecked = false, Margin = new Thickness(0, 8, 0, 8) };
                form.Children.Add(overwrite);
                form.Children.Add(new TextBlock { Text = "Mặc định giữ dầm đã chỉnh riêng và mã đã có. Dầm vẽ thủ công được giữ.",
                    TextWrapping = TextWrapping.Wrap });
                var message = new TextBlock { TextWrapping = TextWrapping.Wrap };
                form.Children.Add(message);
                var window = Dialog("Bố trí dầm sàn trên hệ trục", new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
                window.Width = 510;
                window.MaxHeight = SystemParameters.WorkArea.Height - 40;
                Button(form, "Bố trí trên preview", () =>
                {
                    var revision = undo.Count;
                    Edit(p =>
                    {
                        if (x < 0 || y < 0) throw new InvalidOperationException("Khoảng cách mép cột phải ≥ 0.");
                        p.ColumnFaceX = x; p.ColumnFaceY = y;
                        p.BorderTolerance=tolerance;
                        p.Top = top; p.SlabDepth = Positive(depth);
                        p.WallBeamTypeId=((BeamType)wall.SelectedItem).Id;
                        p.Automatic((BeamType)middle.SelectedItem, (BeamType)edge.SelectedItem, overwrite.IsChecked == true);
                    });
                    if (undo.Count > revision) { Preview.Fit(); window.Close(); }
                    else message.Text = Status.Text;
                }).SetResourceReference(StyleProperty, "ToolPrimaryButton");
                Button(form, "Chọn đường bao sàn trong CAD", () => { window.Close(); request("border"); });
                Button(form, "Đóng", () => window.Close());
                Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(window);
            });
        }

        void DrawType(bool importing)
        {
            var picker=CreateTypePicker(importing);
            if(Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(picker)!=true)return;
            typeId=picker.Selected.Id;
            RouteSide=picker.RouteSide;
            if(picker.Action=="preview")Preview.ChangeMode("beam");
            else request(picker.Action=="route"?"route":"draw-cad");
        }

        Window Dialog(string title, FrameworkElement content)
        {
            var window = new Window { Title = title, Width = 380, Content = content, SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, Resources = Resources };
            window.SetResourceReference(BackgroundProperty, "ToolBackground");
            window.SetResourceReference(ForegroundProperty, "ToolText");
            return window;
        }

        internal string NamePrompt(string name)
        {
            var form = new StackPanel { Margin = new Thickness(12) };
            var value = new TextBox { Text = name, Margin = new Thickness(0, 0, 0, 6) };
            form.Children.Add(value);
            var window = Dialog("Tên mặt bằng", form);
            Button(form, "Xác nhận", () => { if (!string.IsNullOrWhiteSpace(value.Text)) window.DialogResult = true; });
            return Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(window) == true ? value.Text.Trim() : null;
        }

        internal static void Number(System.Windows.Controls.Panel target, string label, double value, Action<double> assign) =>
            TextBoxField(target, label, value.ToString("0.###", CultureInfo.InvariantCulture), s =>
            {
                var text = s.Trim().Replace(',', '.');
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && !double.IsNaN(n) && !double.IsInfinity(n)) assign(n);
            });

        static void TextBoxField(System.Windows.Controls.Panel target, string label, string initial, Action<string> assign)
        {
            var box = new StackPanel { Margin = new Thickness(0, 3, 6, 6) };
            box.Children.Add(new TextBlock { Text = label });
            var text = new TextBox { Text = initial ?? "", MinWidth = 105, MinHeight = 30 };
            void Commit()
            {
                if (text.Text == initial || string.IsNullOrWhiteSpace(text.Text)) return;
                assign(text.Text);
            }
            text.LostKeyboardFocus += (s, e) => Commit();
            text.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { Commit(); e.Handled = true; } };
            box.Children.Add(text);
            target.Children.Add(box);
        }

        internal void AddBeam(IEnumerable<Trace> traces, bool exactLength = false)
        {
            var path = traces.Where(t => t.Length >= PlanGeometry.Tolerance).ToList();
            if (path.Count == 0) return;
            var kind = Type;
            Edit(p =>
            {
                var code = Plan.NextCode("D", p.Beams.Select(x => x.Code));
                var group = Plan.NewId();
                foreach (var t in path)
                {
                    if(exactLength && !t.IsArc)
                    {
                        var probe=new Member{Route=Plan.Copy(t),Group=group,Width=kind.Width,Depth=kind.Depth,Top=p.Top,Shift=RouteSide*kind.Width/2};
                        var direction=t.B-t.A;direction.Normalize();
                        var shift=direction*BeamConnections.Extension(p,probe,true);
                        t.A-=shift;t.B-=shift;
                    }
                    if(p.Beams.Any(b=>Math.Abs(b.Width-kind.Width)<.05 && Math.Abs(b.Top-p.Top)<.05 &&
                        (((b.Route.A-t.A).Length<.05 && (b.Route.B-t.B).Length<.05 && Math.Abs(b.Route.Bulge-t.Bulge)<1e-9) || ((b.Route.A-t.B).Length<.05 && (b.Route.B-t.A).Length<.05 && Math.Abs(b.Route.Bulge+t.Bulge)<1e-9))))
                        throw new InvalidOperationException("Tuyến trùng dầm đã có.");
                    p.Beams.Add(new Member { Route = t, Group = group, Code = code, Width = kind.Width,
                    Depth = kind.Depth, TypeId = kind.Id, Top = p.Top, Shift = RouteSide * kind.Width / 2, ExactLength=exactLength });
                }
            }, true);
            if(exactLength)
            {
                var added=Plan.Beams.Last();
                Status.Text=BeamConnections.AtFarSupport(Plan,added,false)?"Đã giữ chiều dài nhập và nối tới mép ngoài dầm đích.":
                    "Đã giữ chiều dài nhập. Đầu cuối chưa khớp mép ngoài dầm đích; kiểm tra trên preview.";
            }
        }

        internal void AddBorder(List<Trace> ring, bool opening)
        {
            Edit(p =>
            {
                if (ring.Count < 2 || (ring[0].A - ring.Last().B).Length >= PlanGeometry.Tolerance ||
                    PlanGeometry.Path(new[] { ring }).GetArea() <= 1)
                    throw new InvalidOperationException("Chọn đường bao kín có diện tích.");
                if (opening) p.Openings.Add(new Zone { Kind = ZoneKind.Opening, Code = "Ô CHỜ THANG",
                    Loops = new List<List<Trace>> { ring } });
                else p.Borders.Add(ring);
            }, true);
        }

        void OpeningFromZone() => Edit(p =>
        {
            foreach (var z in p.Zones.Where(z => Selection.Contains(z.Id)))
            {
                var opening = Plan.Copy(z);
                opening.Id = Plan.NewId(); opening.Code = "Ô CHỜ THANG"; opening.Kind = ZoneKind.Opening;
                p.Openings.Add(opening);
            }
        }, true);

        internal void DeleteSelection() => Edit(p =>
        {
            p.SuppressedSpans.AddRange(p.Beams.Where(x => Selection.Contains(x.Id) && x.AxisKey != null).Select(x => x.AxisKey));
            p.Beams.RemoveAll(x => Selection.Contains(x.Id));
            p.Openings.RemoveAll(x => Selection.Contains(x.Id));
            p.Zones.RemoveAll(x => Selection.Contains(x.Id));
        }, Plan.Beams.Any(b=>Selection.Contains(b.Id)) || Plan.Openings.Any(z=>Selection.Contains(z.Id)));

        void Renumber() => Edit(p => BeamClassification.Consolidate(p,true));

        void SplitCrossing()
        {
            var selected=Plan.Beams.Where(b=>Selection.Contains(b.Id)).ToArray();
            if(selected.Length!=2)throw new InvalidOperationException("Chọn đúng hai đoạn dầm giao nhau.");
            var form=new StackPanel{Margin=new Thickness(12)};
            var choice=new ComboBox{ItemsSource=new[]{"Tách dầm "+selected[0].Code,"Tách dầm "+selected[1].Code,"Tách cả hai dầm"},SelectedIndex=0};form.Children.Add(choice);
            var win=Dialog("Tách theo dầm giao",form);
            Button(form,"Tách tại giao điểm",()=>{Edit(p=>BeamClassification.SplitCrossing(p,p.Beams.Single(b=>b.Id==selected[0].Id),p.Beams.Single(b=>b.Id==selected[1].Id),choice.SelectedIndex),true);win.DialogResult=true;});
            Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(win);
        }

        void Merge() => Edit(p =>
        {
            var selected = p.Beams.Where(b => Selection.Contains(b.Id)).ToArray();
            if (selected.Length < 2) return;
            var first = selected[0];
            foreach (var b in selected) { b.Group = first.Group; b.Code = first.Code; b.Edited = true; }
        });

        void SeparateGroup() => Edit(p =>
        {
            var code = Plan.NextCode("D", p.Beams.Select(x => x.Code));
            var group = Plan.NewId();
            foreach (var b in p.Beams.Where(x => Selection.Contains(x.Id))) { b.Group = group; b.Code = code; b.Edited = true; }
        });

        internal void SplitAt(Point point) => Edit(p =>
        {
            var beam = p.Beams.FirstOrDefault(b => Selection.Contains(b.Id));
            if (beam == null) throw new InvalidOperationException("Chọn đoạn dầm trước khi tách.");
            double t = beam.Route.IsArc ? Enumerable.Range(0, 501).OrderBy(i => (beam.Route.At(i / 500d) - point).LengthSquared).First() / 500d :
                Vector.Multiply(point - beam.Route.A, beam.Route.B - beam.Route.A) / (beam.Route.B - beam.Route.A).LengthSquared;
            if (t <= .001 || t >= .999) throw new InvalidOperationException("Điểm tách cần nằm giữa đoạn dầm đã chọn.");
            var next = Plan.Copy(beam);
            next.Id = Plan.NewId(); next.Group = Plan.NewId(); next.Code = Plan.NextCode("D", p.Beams.Select(x => x.Code));
            next.AxisKey = null; next.AxisLabel = null; next.Edited = true;
            next.Route = beam.Route.Part(t, 1);
            beam.Route = beam.Route.Part(0, t); beam.Edited = true;
            p.Beams.Add(next);
        }, true);

        internal void MoveGrip(string id, int grip, Point point) => Edit(p =>
        {
            var b = p.Beams.Single(x => x.Id == id);
            if (grip == 1) b.Route.A = point;
            else if (grip == 3) b.Route.B = point;
            else
            {
                var shift = point - b.Route.At(.5);
                foreach(var member in p.Beams.Where(m=>m.Group==b.Group)){member.Route.A+=shift;member.Route.B+=shift;member.Edited=true;}
            }
            b.Edited = true;
        }, true);

        internal void PlaceLabel(Point point) => Edit(p =>
        {
            var id = Selection.FirstOrDefault();
            if (id == null) throw new InvalidOperationException("Chọn cấu kiện trước khi đặt nhãn.");
            var owner = p.Beams.FirstOrDefault(b => b.Id == id)?.Group ?? id;
            if (Preview.Mode == "repeat-label") p.ExtraLabels.Add(new ExtraLabel { Owner = owner, Position = point });
            else p.Labels[owner] = point;
            Preview.ChangeMode("select");
        });

        internal void RemoveExtraLabel(Point point, double tolerance) => Edit(p =>
        {
            var best = p.ExtraLabels.OrderBy(x => (point - x.Position).LengthSquared).FirstOrDefault();
            if (best == null || (best.Position - point).Length > tolerance) throw new InvalidOperationException("Bấm gần điểm chèn nhãn lặp.");
            p.ExtraLabels.Remove(best);
            Preview.ChangeMode("select");
        });

        internal void Pick(Point start, Point end, bool crossing, bool append, double tolerance)
        {
            if (!append) Selection.Clear();
            bool isPoint = (end - start).Length < tolerance / 2;
            var bounds = new Rect(start, end);
            var box = new System.Windows.Media.RectangleGeometry(bounds);
            bool Hit(List<List<Trace>> loops)
            {
                var shape = PlanGeometry.Path(loops);
                if (isPoint) return shape.FillContains(end);
                return crossing ? shape.FillContainsWithDetail(box) != System.Windows.Media.IntersectionDetail.Empty : bounds.Contains(shape.Bounds);
            }
            if (Filter == "Tất cả" || Filter == "Dầm")
                foreach (var b in Plan.Beams.Where(b => Hit(new List<List<Trace>> { PlanGeometry.Outline(b) }))) Selection.Add(b.Id);
            if (!isPoint || Selection.Count == 0)
                foreach (var z in Plan.Openings.Concat(Plan.Zones).Where(z => (Filter == "Tất cả" || (Filter == "Ô chờ") == (z.Kind == ZoneKind.Opening)) && Filter != "Dầm" && Hit(z.Loops)))
                {
                    Selection.Add(z.Id);
                    if (isPoint) break;
                }
            Refresh(false);
        }
    }
}
