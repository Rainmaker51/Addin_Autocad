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
        TabControl editorTabs;
        Expander stripEditor,brickEditor;
        StackPanel displayEditor;
        readonly ComboBox selectedType=new ComboBox{ItemTemplate=NamedTemplate(),IsTextSearchEnabled=true};
        readonly TextBlock selectionSummary=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};
        readonly TextBox contextLevel=new TextBox(),contextLocation=new TextBox();
        readonly ComboBox contextSide=new ComboBox{ItemsSource=new[]{"Cân / lót hai bên","Mở trái / lót trái","Mở phải / lót phải"}};
        readonly ComboBox brickOpenSide=new ComboBox{ItemsSource=new[]{"Mở trái","Mở phải"}};
        StackPanel brickOpenContainer;
        bool contextLoading;
        string drawGroup="strip";
        internal int DrawReference;
        internal string ImportGroup;
        bool selectingType,extendedColumns;
        void BuildPlanHeader(StackPanel heading)
        {
            var row=new WrapPanel{Margin=new Thickness(6,3,0,5)};heading.Children.Add(row);
            row.Children.Add(new TextBlock{Text="Mặt bằng",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});
            savedPlans.MinWidth=180;row.Children.Add(savedPlans);
            savedPlans.SelectionChanged+=(s,e)=>{if(savedPlans.SelectedItem is SavedPlan p)planName.Text=p.Name;};
            Button(row,"Quản lý mặt bằng",()=>{var content=new StackPanel();BuildPlansManager(content);ShowToolWindow("Mặt bằng đã lưu",content);});
        }
        void BuildPlansManager(StackPanel content)
        {
            if(planName.Parent is StackPanel old)old.Children.Remove(planName);content.Children.Add(new TextBlock{Text="Tên mặt bằng"});content.Children.Add(planName);
            var row=new WrapPanel();content.Children.Add(row);
            foreach(var p in new[]{new[]{"save","Lưu / cập nhật"},new[]{"copy","Lưu bản mới"},new[]{"open","Mở"},new[]{"rename","Đổi tên"},new[]{"delete","Xóa"}}){var action=p[0];Button(row,p[1],()=>Request("plan-"+action));}
            Button(content,"Mở mặt bằng đang chọn",()=>Request("plan-open"));
        }
        void BuildSelectionHeader(StackPanel form)
        {
            TextSearch.SetTextPath(selectedType,"Name");
            form.Children.Add(new TextBlock{Text="Loại tiết diện đang chọn",Margin=new Thickness(0,4,0,6)});form.Children.Add(selectedType);form.Children.Add(selectionSummary);
            var context=new AdaptiveFields();context.Add("Cao độ đỉnh (mm)",contextLevel);context.Add("Vị trí dầm / phía lót",contextSide);context.Add("Vị trí / trục",contextLocation);form.Children.Add(context);
            brickOpenContainer=new StackPanel{Visibility=Visibility.Collapsed};brickOpenContainer.Children.Add(new TextBlock{Text="Phía mở móng gạch (theo đầu → cuối)"});brickOpenContainer.Children.Add(brickOpenSide);form.Children.Add(brickOpenContainer);
            brickOpenSide.SelectionChanged+=(s,e)=>{if(contextLoading||loading||brickOpenSide.SelectedIndex<0)return;var rows=Selected().Where(f=>f.Brick!=null&&f.Brick.Template!=2).ToList();int target=brickOpenSide.SelectedIndex==0?1:-1;Change(()=>{foreach(var f in rows){if(f.Section.Side!=target)Draft.FlipBrick(new[]{f.Id});}});};
            contextLevel.LostKeyboardFocus+=(s,e)=>CommitContextField("level",contextLevel.Text);
            contextLocation.LostKeyboardFocus+=(s,e)=>CommitContextField("location",contextLocation.Text);
            contextSide.SelectionChanged+=(s,e)=>{if(!contextLoading&&contextSide.SelectedIndex>=0)CommitContextField("side",contextSide.SelectedIndex.ToString(CultureInfo.InvariantCulture));};
            selectedType.SelectionChanged+=(s,e)=>{
                if(loading||selectingType||!(selectedType.SelectedItem is DesignType t))return;
                try{Flush();var rows=Selected();if(rows.Count>0){Change(()=>{foreach(var f in rows)t.Apply(f);});}else UseDrawType(t);UpdateSelectionEditor();}catch(Exception ex){Status.Text=ex.Message;UpdateSelectionEditor();}
            };
        }
        void CommitContextField(string key,string value)
        {
            if(contextLoading||loading||selectingType)return;var rows=Selected();
            if(key=="level"&&string.IsNullOrWhiteSpace(value))return;
            try{
                double n=0;if(key=="level"&&(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out n)||double.IsNaN(n)||double.IsInfinity(n)))throw new InvalidOperationException("Nhập cao độ hợp lệ (mm).");
                if(rows.Count==0){
                    bool old=loading;loading=true;try{if(key=="location")fields["location"].Text=value;
                        else if(drawGroup=="strip"){if(key=="level")fields["level"].Text=value;else side.SelectedIndex=int.Parse(value,CultureInfo.InvariantCulture);}
                        else if(drawGroup=="brick"){if(key=="level")brickLevel.Text=value;}
                        else{if(key=="level")componentFields[drawGroup+".level"].Text=value;else if(componentSides.ContainsKey(drawGroup))componentSides[drawGroup].SelectedIndex=int.Parse(value,CultureInfo.InvariantCulture);componentEdited=true;}
                    }finally{loading=old;}return;
                }
                Change(()=>{foreach(var f in rows){if(key=="level"){f.Section.Level=n;if(f.Brick!=null)f.Brick.Level=n;}else if(key=="location")f.Location=value;else if(key=="side"&&!f.PadOnly&&f.Brick==null)f.Section.Side=value=="1"?1:value=="2"?-1:0;}});
            }catch(Exception ex){Status.Text=ex.Message;}
        }
        void ShowToolWindow(string title,StackPanel content)
        {
            // Tool content is retained between opens; detach before attaching a new window.
            if(content.Parent is ContentControl previous)previous.Content=null;
            var win=new Window{Title=title,Content=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Resources=Resources,Background=Background,Foreground=Foreground,FontFamily=FontFamily,FontSize=13,Width=520,MaxHeight=760,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterScreen};
            win.Closed+=(s,e)=>{((ScrollViewer)win.Content).Content=null;};win.ShowDialog();
        }
        internal void UseDrawType(DesignType type)
        {
            type.Validate();drawGroup=type.Group;
            // Reading a preset never applies it to a previously selected member.
            bool wasLoading=loading;loading=true;
            try{
                Draft.DrawTypeIds[drawGroup]=type.Id;
                var s=type.Section.Copy();s.Name=type.Name;
                if(drawGroup=="strip"){LoadSection(s);loading=true;fields["startExtra"].Text="0";fields["endExtra"].Text="0";fields["leanStart"].Text=(type.LeanStart??100).ToString(CultureInfo.InvariantCulture);fields["leanEnd"].Text=(type.LeanEnd??100).ToString(CultureInfo.InvariantCulture);}
                else if(drawGroup=="brick"){WriteBrick(type.Brick);}
                else{
                    double end=type.LeanStart??(drawGroup=="pad"?100:55);
                    WriteComponent(drawGroup,s,end,type.PadLength??Draft.PadLength,drawGroup=="pad"?Draft.PadAngle:0);if(drawGroup=="pad")WritePad(type.Pad??Draft.PadColumnPreset,s);
                    if(drawGroup=="beam"){Draft.BeamPreset=s;Draft.BeamLeanEnd=end;}
                    else if(drawGroup=="stair"){Draft.StairPreset=s;Draft.StairLeanEnd=end;}
                    else{Draft.PadColumnPreset=Codec.Clone(type.Pad??Draft.PadColumnPreset);Draft.PadPreset=s;Draft.PadLength=type.PadLength??Draft.PadLength;Draft.PadLeanEnd=end;}
                }
                componentEdited=false;componentTouched.Clear();edited.Clear();timer.Stop();Dirty=true;
            }finally{loading=wasLoading;}
            UpdateSelectionEditor();
        }
        internal void AttachDrawType(Footing f)
        {
            string id;if(Draft.DrawTypeIds.TryGetValue(f.Group,out id)){
                var t=Draft.DesignTypes.FirstOrDefault(x=>x.Id==id&&x.Group==f.Group);if(t!=null){
                    // Keep the actual geometry/preset edits; attach identity and detail settings.
                    t.Attach(f);if(f.Group!="strip"&&t.LeanEnd.HasValue&&t.LeanStart.HasValue&&Math.Abs(f.LeanStart-t.LeanStart.Value)<.001)f.LeanEnd=t.LeanEnd.Value;
                }
            }
        }
        internal void EnsureDrawTypes(string group)
        {
            TypeLibrary.Migrate(Draft);if(Draft.DesignTypes.Any(t=>t.Group==group))return;
            if(group=="brick")foreach(var b in Draft.BrickProfiles){var f=new Footing{A=new V(0,0),B=new V(5000,0),Brick=Codec.Clone(b),Section=new Section{Name=b.Name,Width=b.Width,Beam=b.Beam,Height=b.Height,Edge=b.Courses.Last().Height,Root=b.Courses.Last().Height,Sloped=false,Lean=b.Lean,Overhang=b.Overhang,Level=b.Level,Side=b.Template==2?0:-1}};Draft.DesignTypes.Add(DesignType.From(f));}
            else{var s=group=="strip"?ReadSection():group=="beam"?Draft.BeamPreset:group=="stair"?Draft.StairPreset:Draft.PadPreset;Draft.DesignTypes.Add(new DesignType{Group=group,Name=s.Name,Section=s.Copy(),PadLength=group=="pad"?(double?)Draft.PadLength:null,LeanStart=group=="strip"?100:group=="pad"?Draft.PadLeanEnd:group=="beam"?Draft.BeamLeanEnd:Draft.StairLeanEnd,LeanEnd=group=="strip"?100:group=="pad"?Draft.PadLeanEnd:group=="beam"?Draft.BeamLeanEnd:Draft.StairLeanEnd});}
            Dirty=true;Refresh();
        }
        internal void ChooseDrawType(string group,bool cad=false,bool importing=false)
        {
            Flush();EnsureDrawTypes(group);
            var body=new StackPanel{Margin=new Thickness(14)};var win=new Window{Title="Chọn loại để vẽ · "+Schedule.SheetName(group),Width=540,MaxHeight=780,SizeToContent=SizeToContent.Height,Resources=Resources,Background=Background,Foreground=Foreground,FontFamily=FontFamily,FontSize=13,Content=new ScrollViewer{Content=body},WindowStartupLocation=WindowStartupLocation.CenterScreen};
            body.Children.Add(new TextBlock{Text="Tìm loại theo tên / kích thước"});var search=new TextBox();body.Children.Add(search);
            var list=new ListBox{ItemTemplate=NamedTemplate(),MinHeight=100,MaxHeight=200};body.Children.Add(list);
            var cross=new SectionPreview();body.Children.Add(cross);var info=new TextBlock{TextWrapping=TextWrapping.Wrap};body.Children.Add(info);
            var reference=new ComboBox{ItemsSource=group=="pad"?new[]{"Tim cột","Mép cột theo B","Góc cột"}:new[]{"Tim dầm / giằng","Mép trái dầm / giằng","Mép phải dầm / giằng"},SelectedIndex=0};body.Children.Add(new TextBlock{Text=group=="pad"?"Điểm đặt hình (không thay vị trí cột trên móng)":"Đường nhập theo · trái/phải theo điểm đầu → cuối"});body.Children.Add(reference);
            var referenceHint=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,5)};body.Children.Add(referenceHint);reference.SelectionChanged+=(s,e)=>referenceHint.Text=reference.SelectedIndex==0?"Đường bạn chọn là tim; hình bố trí đều theo tiết diện.":"Mép được chọn bám đường vẽ; tim dịch nửa rộng dầm về phía đối diện. Phía mở đế/lót giữ theo thông số.";
            var guide=new ReferenceGuide{Pad=group=="pad"};body.Children.Add(guide);reference.SelectionChanged+=(s,e)=>{guide.Reference=reference.SelectedIndex;guide.InvalidateVisual();};
            Action refresh=()=>{string query=search.Text.Trim();list.ItemsSource=Draft.DesignTypes.Where(t=>t.Group==group&&(query.Length==0||(t.Name+" "+t.Section.Width+" "+t.Section.Beam+" "+t.Section.Height).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)).OrderByDescending(t=>Draft.DrawTypeIds.ContainsKey(group)&&Draft.DrawTypeIds[group]==t.Id).ThenBy(t=>t.Name).ToList();list.SelectedIndex=list.Items.Count==0?-1:0;};
            list.SelectionChanged+=(s,e)=>{var t=list.SelectedItem as DesignType;cross.Visibility=t==null?Visibility.Collapsed:Visibility.Visible;if(t==null){info.Text="Không có loại phù hợp. Tạo loại mới hoặc đổi nội dung tìm.";return;}cross.Section=t.Section;cross.Brick=t.Brick;cross.BeamOnly=group=="beam"||group=="stair";cross.PadOnly=group=="pad";cross.Pad=t.Pad??new PadColumn();cross.InvalidateVisual();info.Text=Schedule.SheetName(group)+" · "+t.Name+"\nB="+t.Section.Width+" · Dầm "+t.Section.Beam+"×"+t.Section.Height+" mm"+(group=="pad"?" · L="+(t.PadLength??Draft.PadLength):"")+"\nLót "+t.Section.Lean+" · nhô cạnh "+t.Section.Overhang+" mm\nBộ thép: "+(Draft.DetailSettings.SteelProfiles.FirstOrDefault(x=>x.Id==t.SteelId)?.Name??"Tự động theo mẫu / H");};search.TextChanged+=(s,e)=>refresh();
            var buttons=new WrapPanel{Margin=new Thickness(0,12,0,0)};body.Children.Add(buttons);
            Action<bool> start=onCad=>{var t=list.SelectedItem as DesignType;if(t==null)throw new InvalidOperationException("Chọn loại tiết diện trước khi vẽ.");CommitTable();Preview.Selected.Clear();List.SelectedItems.Clear();UseDrawType(t);DrawReference=reference.SelectedIndex;InputEdge=false;Preview.Mode=group=="strip"?"draw":group=="pad"?"place-pad":group=="brick"?"draw-brick":group=="stair"?"draw-stair":"draw-beam";Preview.InvalidateVisual();UpdateSelectionEditor();win.Close();if(importing){ImportGroup=group;Request("import");}else if(onCad&&group=="pad")Request("pad-point");};
            Button(buttons,importing?"Chọn tuyến trong CAD":"Vẽ trên preview",()=>start(false),true);Button(buttons,"Tạo loại mới",()=>{EditDesignType(NewDesignType(group),false);refresh();});Button(buttons,"Hủy",()=>win.Close());refresh();win.ShowDialog();
        }
        void ChooseImportType()
        {
            var panel=new StackPanel{Margin=new Thickness(12)};var group=new ComboBox{ItemsSource=new[]{"Móng băng","Móng gạch","Dầm móng","Dầm chân thang"},SelectedIndex=Array.IndexOf(new[]{"strip","brick","beam","stair"},Draft.LastImportGroup??ImportGroup??"strip")};if(group.SelectedIndex<0)group.SelectedIndex=0;panel.Children.Add(new TextBlock{Text="Chọn nhóm cấu kiện lấy từ tuyến CAD"});panel.Children.Add(group);string chosen=null;
            var win=new Window{Title="Lấy tuyến CAD",Content=panel,Width=380,SizeToContent=SizeToContent.Height,Resources=Resources,Background=Background,Foreground=Foreground,WindowStartupLocation=WindowStartupLocation.CenterScreen};Button(panel,"Chọn loại tiết diện",()=>{chosen=new[]{"strip","brick","beam","stair"}[group.SelectedIndex];win.Close();},true);win.ShowDialog();if(chosen!=null)ChooseDrawType(chosen,false,true);
        }
        internal void ApplyInputReference(ref V a,ref V b,double beam)
        {
            if(DrawReference==0)return;if((b-a).Length<1)throw new InvalidOperationException("Tuyến phải dài ít nhất 1 mm.");var offset=(b-a).Unit().Normal()*((DrawReference==1?-1:1)*beam/2);a+=offset;b+=offset;
        }
        internal void ImportLines(IEnumerable<BackgroundLine> lines)
        {
            if(string.IsNullOrEmpty(ImportGroup))throw new InvalidOperationException("Chọn nhóm và loại cấu kiện trước khi lấy tuyến CAD.");
            Flush();if(!Change(()=>{Draft.LastImportGroup=ImportGroup;foreach(var l in lines){Footing f;if(ImportGroup=="strip")f=Create(l.A,l.B);else if(ImportGroup=="brick"){var b=ReadBrick();var a=l.A;var end=l.B;ApplyInputReference(ref a,ref end,b.Beam);f=new Footing{A=a,B=end,Brick=b,Section=new Section{Name=b.Name,Width=b.Width,Beam=b.Beam,Height=b.Height,Edge=b.Courses.Last().Height,Root=b.Courses.Last().Height,Lean=b.Lean,Overhang=b.Overhang,Level=b.Level,Sloped=false,Side=b.Template==2?0:-1},LeanStart=b.Overhang,LeanEnd=b.Overhang};AttachDrawType(f);}else f=CreateComponent(l.A,l.B,ImportGroup);Draft.Number(f);Draft.Footings.Add(f);}}))throw new InvalidOperationException(Status.Text);
        }
        DesignType NewDesignType(string group)
        {
            var f=new Footing{A=new V(0,0),B=new V(group=="pad"?ComponentNumber("pad","length"):5000,0),BeamOnly=group=="beam"||group=="stair",Stair=group=="stair",PadOnly=group=="pad",Pad=group=="pad"?ReadPad():new PadColumn(),Section=(group=="strip"?ReadSection():group=="brick"?new Section():ReadComponentPreset(group)).Copy()};
            f.LeanStart=group=="strip"?Number("leanStart"):group=="brick"?100:ComponentNumber(group,"end");f.LeanEnd=group=="strip"?Number("leanEnd"):f.LeanStart;
            if(group=="brick"){f.Brick=ReadBrick();f.Section=new Section{Name=f.Brick.Name,Width=f.Brick.Width,Beam=f.Brick.Beam,Height=f.Brick.Height,Edge=f.Brick.Courses.Last().Height,Root=f.Brick.Courses.Last().Height,Sloped=false,Lean=f.Brick.Lean,Overhang=f.Brick.Overhang};}
            var t=DesignType.From(f);t.Name="Loại mới";t.Section.Name=t.Name;return t;
        }
        void UpdateSelectionEditor()
        {
            if(stripEditor==null)return;var rows=Selected();string group=rows.Count==0?drawGroup:rows.Select(f=>f.Group).Distinct().Count()==1?rows[0].Group:"mixed";
            stripEditor.Visibility=group=="strip"?Visibility.Visible:Visibility.Collapsed;
            foreach(var p in componentGroups)p.Value.Visibility=p.Key==group?Visibility.Visible:Visibility.Collapsed;
            if(brickEditor!=null)brickEditor.Visibility=group=="brick"?Visibility.Visible:Visibility.Collapsed;
            selectingType=true;try{selectedType.ItemsSource=Draft.DesignTypes.Where(t=>t.Group==group).ToList();string id=rows.Count>0&&rows.All(f=>f.DesignTypeId==rows[0].DesignTypeId)?rows[0].DesignTypeId:rows.Count==0&&Draft.DrawTypeIds.ContainsKey(group)?Draft.DrawTypeIds[group]:null;selectedType.SelectedItem=Draft.DesignTypes.FirstOrDefault(t=>t.Id==id&&t.Group==group);selectedType.IsEnabled=group!="mixed";}finally{selectingType=false;}
            selectionSummary.Text=rows.Count==0?"Chuẩn bị vẽ · "+Schedule.SheetName(group)+"\nBấm Vẽ Móng / Vẽ Dầm để chọn loại.":rows.Count>1?rows.Count+" cấu kiện đang chọn · "+(group=="mixed"?"Nhiều nhóm — chọn cùng nhóm để đổi loại.":"Chỉ thay đổi thuộc tính bạn sửa; các giá trị khác có thể khác nhau."):rows[0].DisplayLabel+"\n"+rows[0].BeamSize+" mm · L="+rows[0].LengthM+" m\n"+(rows[0].TypeModified?"Đã chỉnh riêng — loại gốc giữ nguyên":"Theo loại đã lưu");
            if(rows.Count>1&&Project.LogicalMembers(rows).Count==1)selectionSummary.Text=rows[0].DisplayLabel+"\nCấu kiện gộp · "+rows.Count+" đoạn · L="+rows[0].LengthM+" m";
            contextLoading=true;try{if(brickOpenContainer!=null){brickOpenContainer.Visibility=group=="brick"&&rows.Count>0&&rows.All(f=>f.Brick.Template!=2)?Visibility.Visible:Visibility.Collapsed;brickOpenSide.SelectedIndex=rows.Count>0&&rows.All(f=>f.Section.Side==rows[0].Section.Side)?rows[0].Section.Side>0?0:1:-1;}contextLevel.IsEnabled=contextLocation.IsEnabled=group!="mixed";contextSide.IsEnabled=group!="mixed"&&group!="pad"&&group!="brick";contextLevel.Text=rows.Count>0&&rows.All(f=>f.Section.Level==rows[0].Section.Level)?rows[0].Section.Level.ToString(CultureInfo.InvariantCulture):"";contextLocation.Text=rows.Count>0&&rows.All(f=>f.Location==rows[0].Location)?rows[0].Location:"";contextSide.SelectedIndex=rows.Count>0&&rows.All(f=>f.Section.Side==rows[0].Section.Side)?rows[0].Section.Side==1?1:rows[0].Section.Side==-1?2:0:-1;
                if(rows.Count==0){contextLevel.Text=group=="strip"?fields["level"].Text:group=="brick"?brickLevel.Text:componentFields[group+".level"].Text;contextLocation.Text=fields["location"].Text;contextSide.SelectedIndex=group=="strip"?side.SelectedIndex:componentSides.ContainsKey(group)?componentSides[group].SelectedIndex:-1;}
                contextLevel.ToolTip=rows.Count>1?"Trống: nhiều giá trị; nhập để đổi cho các cấu kiện chọn":"Cao độ riêng của cấu kiện";
            }finally{contextLoading=false;}
        }
        internal void SetExtendedColumns(bool show)
        {
            extendedColumns=show;foreach(var c in List.Columns){string key;if(tableKeys.TryGetValue(c,out key))c.Visibility=show||new[]{"code","type","location","beamSize","length","level","state"}.Contains(key)?Visibility.Visible:Visibility.Collapsed;}
            var order=new[]{"code","type","location","beamSize","length","level","state"};for(int i=0;i<order.Length;i++){var c=List.Columns.FirstOrDefault(x=>tableKeys.ContainsKey(x)&&tableKeys[x]==order[i]);if(c!=null)c.DisplayIndex=i;}
        }
    }
}
