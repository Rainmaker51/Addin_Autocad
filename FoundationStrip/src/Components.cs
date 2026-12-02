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
        readonly Dictionary<string,TextBox> componentFields=new Dictionary<string,TextBox>();
        readonly Dictionary<string,ComboBox> componentSides=new Dictionary<string,ComboBox>();
        readonly Dictionary<string,Expander> componentGroups=new Dictionary<string,Expander>();
        bool componentEdited;
        readonly HashSet<string> componentTouched=new HashSet<string>();
        readonly ComboBox extendEnd=new ComboBox{ItemsSource=new[]{"Đầu A","Cuối B","Bên trái","Bên phải","Phía dưới","Phía trên"},SelectedIndex=2};
        readonly ComboBox extendDirection=new ComboBox{ItemsSource=new[]{"Theo tuyến hiện tại","Theo X","Theo Y"},SelectedIndex=0};
        readonly TextBox extendAmount=new TextBox{Text="500"};
        void BuildComponents(StackPanel form)
        {
            foreach(var kind in new[]{"beam","pad","stair"}){
                string title=kind=="beam"?"Dầm riêng":kind=="pad"?"Móng đơn":"Dầm chân thang";var body=new StackPanel();var cells=new AdaptiveFields();body.Children.Add(cells);
                Action<string,string,string> field=(key,label,value)=>{var stack=new StackPanel();stack.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,6,0,2)});var input=new TextBox{Text=value,ToolTip=label,IsReadOnly=key=="name"};componentFields[kind+"."+key]=input;stack.Children.Add(input);cells.Add(stack);input.TextChanged+=(s,e)=>{if(!loading){componentEdited=true;componentTouched.Add(kind+"."+key);}};};
                field("name","Tên loại",kind=="beam"?"D1":kind=="pad"?"MD1":"DT1");
                field("b",kind=="pad"?"B rộng móng (mm)":"B dầm (mm)",kind=="pad"?"1000":"220");field("h",kind=="pad"?"Dày móng (mm)":"H dầm (mm)","300");field("level","Cao độ đỉnh (mm)","0");
                field("lean","Dày bê tông lót (mm)","100");field("overhang","Lót nhô cạnh (mm)",kind=="pad"?"100":"55");
                field("end","Lót nhô đầu/cuối (mm)",kind=="pad"?"100":"55");
                if(kind=="pad"){field("length","L dài móng (mm)","1000");field("angle","Góc đặt móng (độ)","0");}
                if(kind=="pad"){field("cx","Cột theo B (mm)","220");field("cy","Cột theo L (mm)","220");field("edge","Dày mép đế (mm)","200");field("root","Cao chân vát (mm)","400");BuildPadControls(cells);}
                else{var combo=new ComboBox{ItemsSource=new[]{"Giữa · lót hai bên","Biên · lót bên trái","Biên · lót bên phải"},SelectedIndex=0};componentSides[kind]=combo;cells.Add("Vị trí / phía có lót (theo A → B)",combo);combo.SelectionChanged+=(s,e)=>{if(!loading){componentEdited=true;componentTouched.Add(kind+".side");}};}
                Button(body,"Áp dụng thông số cho cấu kiện chọn",()=>ApplyComponentSelection(kind));
                Button(body,"Lưu thành loại mới",()=>EditDesignType(NewDesignType(kind),true));
                var group=new Expander{Header=title+" · tinh chỉnh tiết diện / lót",Content=body};componentGroups[kind]=group;form.Children.Add(group);
            }
            var exact=new StackPanel();exact.Children.Add(new TextBlock{Text="Chọn một móng/dầm. Số dương kéo dài, số âm rút ngắn; giữ đầu còn lại.",TextWrapping=TextWrapping.Wrap});exact.Children.Add(new TextBlock{Text="Đầu cần thay đổi"});exact.Children.Add(extendEnd);exact.Children.Add(new TextBlock{Text="Phương thay đổi"});exact.Children.Add(extendDirection);exact.Children.Add(new TextBlock{Text="Khoảng thêm/bớt hoặc tổng L (mm)"});exact.Children.Add(extendAmount);
            Button(exact,"Kéo dài / rút ngắn theo số nhập",()=>ExtendSelected(false));Button(exact,"Đặt tổng chiều dài theo tuyến",()=>ExtendSelected(true));form.Children.Add(new Expander{Header="Kéo dài / rút ngắn chính xác",Content=exact});
        }
        double ComponentNumber(string kind,string key)
        {
            double value;var text=componentFields[kind+"."+key].Text;if((!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value)&&!double.TryParse(text,NumberStyles.Float,CultureInfo.CurrentCulture,out value))||double.IsNaN(value)||double.IsInfinity(value))throw new InvalidOperationException("Nhập số hợp lệ: "+componentFields[kind+"."+key].ToolTip);return value;
        }
        internal Section ReadComponentPreset(string kind)
        {
            double b=ComponentNumber(kind,"b"),h=ComponentNumber(kind,"h");var s=new Section{Name=componentFields[kind+".name"].Text.Trim(),Width=b,Beam=b,Height=h,Level=ComponentNumber(kind,"level"),Lean=ComponentNumber(kind,"lean"),Overhang=ComponentNumber(kind,"overhang"),Edge=Math.Min(200,h),Root=Math.Min(200,h),Sloped=false};
            if(kind!="pad")s.Side=componentSides[kind].SelectedIndex==1?1:componentSides[kind].SelectedIndex==2?-1:0;else{s.Sloped=padShape.SelectedIndex==1;s.Beam=Math.Min(b,ComponentNumber("pad","cx")+80);s.Edge=s.Sloped?ComponentNumber("pad","edge"):h;s.Root=s.Sloped?ComponentNumber("pad","root"):h;ReadPad().Validate(b,ComponentNumber("pad","length"));}
            var error=s.Validate();if(error!=null)throw new InvalidOperationException(error);if(ComponentNumber(kind,"end")<0)throw new InvalidOperationException("Lót nhô đầu/cuối phải ≥ 0.");if(kind=="pad"&&ComponentNumber(kind,"length")<1)throw new InvalidOperationException("Chiều dài móng đơn phải ≥ 1 mm.");return s;
        }
        internal void CommitComponentPresets()
        {
            if(!componentEdited||componentFields.Count==0)return;var beam=ReadComponentPreset("beam");var pad=ReadComponentPreset("pad");var stair=ReadComponentPreset("stair");
            var text=componentFields.ToDictionary(p=>p.Key,p=>p.Value.Text);var sides=componentSides.ToDictionary(p=>p.Key,p=>p.Value.SelectedIndex);var touched=componentTouched.ToList();var padChoices=new[]{padShape.SelectedIndex,padPosition.SelectedIndex,padSideX.SelectedIndex,padSideY.SelectedIndex};
            if(!Change(()=>{Draft.BeamPreset=beam;Draft.PadPreset=pad;Draft.StairPreset=stair;Draft.BeamLeanEnd=ComponentNumber("beam","end");Draft.StairLeanEnd=ComponentNumber("stair","end");Draft.PadLeanEnd=ComponentNumber("pad","end");Draft.PadLength=ComponentNumber("pad","length");Draft.PadAngle=ComponentNumber("pad","angle");Draft.PadColumnPreset=ReadPad();},false))throw new InvalidOperationException(Status.Text);
            bool prior=loading;loading=true;foreach(var p in text)componentFields[p.Key].Text=p.Value;foreach(var p in sides)componentSides[p.Key].SelectedIndex=p.Value;padShape.SelectedIndex=padChoices[0];padPosition.SelectedIndex=padChoices[1];padSideX.SelectedIndex=padChoices[2];padSideY.SelectedIndex=padChoices[3];loading=prior;componentEdited=false;componentTouched.Clear();foreach(var key in touched)componentTouched.Add(key);
        }
        void WriteComponent(string kind,Section section,double end,double length=1000,double angle=0)
        {
            bool prior=loading;loading=true;foreach(var kv in new Dictionary<string,double>{{"b",section.Width},{"h",section.Height},{"level",section.Level},{"lean",section.Lean},{"overhang",section.Overhang},{"end",end}})componentFields[kind+"."+kv.Key].Text=kv.Value.ToString("R",CultureInfo.InvariantCulture);componentFields[kind+".name"].Text=section.Name;
            if(kind=="pad"){componentFields[kind+".length"].Text=length.ToString("R",CultureInfo.InvariantCulture);componentFields[kind+".angle"].Text=angle.ToString("R",CultureInfo.InvariantCulture);}else componentSides[kind].SelectedIndex=section.Side==0?0:section.Side==1?1:2;loading=prior;
        }
        void LoadComponentPresets(){if(componentFields.Count==0)return;WriteComponent("beam",Draft.BeamPreset,Draft.BeamLeanEnd);WriteComponent("pad",Draft.PadPreset,Draft.PadLeanEnd,Draft.PadLength,Draft.PadAngle);WriteComponent("stair",Draft.StairPreset,Draft.StairLeanEnd);WritePad(Draft.PadColumnPreset,Draft.PadPreset);componentEdited=false;}
        void LoadComponentSelection(string kind){var f=One();if(f.Group!=kind)throw new InvalidOperationException("Chọn đúng loại cấu kiện "+kind+".");WriteComponent(kind,f.Section,f.LeanStart,f.Length,Math.Atan2(f.Direction.Y,f.Direction.X)*180/Math.PI);componentEdited=true;}
        void ApplyComponentSelection(string kind)
        {
            var section=ReadComponentPreset(kind);var column=kind=="pad"?ReadPad():null;var selected=Selected().Where(f=>f.Group==kind).ToList();if(selected.Count==0)throw new InvalidOperationException("Chọn ít nhất một cấu kiện đúng nhóm.");var touched=new HashSet<string>(componentTouched.Where(k=>k.StartsWith(kind+".")).Select(k=>k.Substring(kind.Length+1)));
            Change(()=>{foreach(var f in selected){
                if(touched.Contains("b")){f.Section.Width=section.Width;if(!f.PadOnly)f.Section.Beam=section.Beam;}
                if(touched.Contains("h")){f.Section.Height=section.Height;if(!f.PadOnly||!f.Section.Sloped)f.Section.Edge=f.Section.Root=f.PadOnly?section.Height:Math.Min(f.Section.Edge,section.Height);}
                if(touched.Contains("level"))f.Section.Level=section.Level;if(touched.Contains("lean"))f.Section.Lean=section.Lean;if(touched.Contains("overhang"))f.Section.Overhang=section.Overhang;if(touched.Contains("side"))f.Section.Side=section.Side;
                if(f.PadOnly){if(touched.Contains("cx"))f.Pad.X=column.X;if(touched.Contains("cy"))f.Pad.Y=column.Y;if(touched.Contains("position"))f.Pad.Position=column.Position;if(touched.Contains("sidex"))f.Pad.SideX=column.SideX;if(touched.Contains("sidey"))f.Pad.SideY=column.SideY;if(touched.Contains("shape"))f.Section.Sloped=section.Sloped;f.Section.Beam=Math.Min(f.Width,f.Pad.X+80);if(touched.Contains("edge"))f.Section.Edge=section.Edge;if(touched.Contains("root"))f.Section.Root=section.Root;}
                if(touched.Contains("end"))f.LeanStart=f.LeanEnd=ComponentNumber(kind,"end");
                if(f.PadOnly&&(touched.Contains("length")||touched.Contains("angle"))){var center=(f.A+f.B)*0.5;double angle=touched.Contains("angle")?ComponentNumber(kind,"angle")*Math.PI/180:Math.Atan2(f.Direction.Y,f.Direction.X);var d=new V(Math.Cos(angle),Math.Sin(angle))*((touched.Contains("length")?ComponentNumber(kind,"length"):f.Length)/2);f.A=center-d;f.B=center+d;}
            }});componentTouched.Clear();
        }
        internal void StartComponent(string kind){CommitComponentPresets();componentGroups[kind].IsExpanded=true;Preview.Mode=kind=="pad"?"place-pad":kind=="stair"?"draw-stair":"draw-beam";Preview.InvalidateVisual();}
        internal Footing CreateComponent(V a,V b,string kind)
        {
            var s=ReadComponentPreset(kind);if(kind!="pad")ApplyInputReference(ref a,ref b,s.Beam);var f=new Footing{A=a,B=b,BeamOnly=kind!="pad",PadOnly=kind=="pad",Stair=kind=="stair",Section=s,Pad=kind=="pad"?ReadPad():new PadColumn(),LeanStart=ComponentNumber(kind,"end"),LeanEnd=ComponentNumber(kind,"end"),LabelOffset=new V(0,s.Width/2+200),DimOffset=new V(0,s.Width/2+500)};AttachDrawType(f);return f;
        }
        internal void AddComponent(V a,V b,string kind){Flush();if(!Change(()=>{var f=CreateComponent(a,b,kind);Draft.Number(f);f.KeepEndpoints=Preview.ExactInput;Draft.Footings.Add(f);}))throw new InvalidOperationException(Status.Text);}
        internal void AddPad(V center){Flush();var column=ReadPad();double a=ComponentNumber("pad","angle")*Math.PI/180;var direction=new V(Math.Cos(a),Math.Sin(a));if(DrawReference>0)center-=direction.Normal()*(column.SideX*column.X/2);if(DrawReference==2)center-=direction*(column.SideY*column.Y/2);if(column.Position!="center")center-=direction.Normal()*((ComponentNumber("pad","b")-column.X)/2*column.SideX);if(column.Position=="corner")center-=direction*((ComponentNumber("pad","length")-column.Y)/2*column.SideY);var d=direction*(ComponentNumber("pad","length")/2);AddComponent(center-d,center+d,"pad");}
        internal bool ExtendSelected(bool total)
        {
            var f=One();double amount;if(!double.TryParse(extendAmount.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out amount)&&!double.TryParse(extendAmount.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out amount))throw new InvalidOperationException("Nhập số mm hợp lệ.");return Change(()=>ResizeEnd(f,extendEnd.SelectedIndex,extendDirection.SelectedIndex,amount,total),false);
        }
        internal static void ResizeEnd(Footing f,int end,int direction,double amount,bool total)
        {
            if(f.PadOnly)throw new InvalidOperationException("Sửa B/L trong nhóm Móng đơn.");if(double.IsNaN(amount)||double.IsInfinity(amount))throw new InvalidOperationException("Chiều dài phải hữu hạn.");
            bool start=end==0||end==2&&f.A.X<f.B.X||end==3&&f.A.X>f.B.X||end==4&&f.A.Y<f.B.Y||end==5&&f.A.Y>f.B.Y;
            if((end==2||end==3)&&Math.Abs(f.A.X-f.B.X)<0.01||(end==4||end==5)&&Math.Abs(f.A.Y-f.B.Y)<0.01)throw new InvalidOperationException("Hai đầu cùng tọa độ theo phương này; chọn Đầu A hoặc Cuối B.");
            var outward=f.Direction*(start?-1:1);if(total){amount-=f.Length;direction=0;}if(direction==1){if(Math.Abs(outward.X)<1e-8)throw new InvalidOperationException("Tuyến đứng; dùng Theo Y hoặc Theo tuyến.");outward=new V(Math.Sign(outward.X),0);}if(direction==2){if(Math.Abs(outward.Y)<1e-8)throw new InvalidOperationException("Tuyến ngang; dùng Theo X hoặc Theo tuyến.");outward=new V(0,Math.Sign(outward.Y));}
            var fixedEnd=start?f.B:f.A;var moved=(start?f.A:f.B)+outward*amount;if((moved-fixedEnd).Dot(f.Direction*(start?-1:1))<1)throw new InvalidOperationException("Chiều dài còn lại phải ≥ 1 mm, không đảo đầu tuyến.");if(start)f.A=moved;else f.B=moved;
        }
    }
}
