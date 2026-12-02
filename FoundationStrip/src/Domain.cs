using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace FoundationStrip
{
    public struct V
    {
        public double X {get;set;} public double Y {get;set;}
        public V(double x,double y){X=x;Y=y;}
        [ScriptIgnore] public double Length=>Math.Sqrt(X*X+Y*Y);
        public static V operator +(V a,V b)=>new V(a.X+b.X,a.Y+b.Y);
        public static V operator -(V a,V b)=>new V(a.X-b.X,a.Y-b.Y);
        public static V operator *(V a,double s)=>new V(a.X*s,a.Y*s);
        public static V operator /(V a,double s)=>a*(1/s);
        public double Dot(V b)=>X*b.X+Y*b.Y;
        public double Cross(V b)=>X*b.Y-Y*b.X;
        public V Unit()=>this*(1/Length);
        public V Normal()=>new V(-Y,X);
        public static double Distance(V p,V a,V b){var d=b-a;var t=d.Length<1e-9?0:Math.Max(0,Math.Min(1,(p-a).Dot(d)/d.Dot(d)));return (p-a-d*t).Length;}
    }
    public sealed class Section
    {
        public string Name {get;set;}="M1";
        public double Width {get;set;}=1200;
        public double Beam {get;set;}=300;
        public double Height {get;set;}=600;
        public double Edge {get;set;}=200;
        public double Root {get;set;}=350;
        public double Lean {get;set;}=100;
        public double Overhang {get;set;}=100;
        public bool Sloped {get;set;}=true;
        // -1 extends to the right, +1 to the left, 0 is centred; relative to A -> B.
        public int Side {get;set;}
        public double Level {get;set;}
        public Section Copy()=>Codec.Clone(this);
        public string Signature()=>string.Join("|",new[]{Width,Beam,Height,Edge,Root,Lean,Overhang,Sloped?1:0,Side,Level}.Select(x=>x.ToString("R",CultureInfo.InvariantCulture)));
        public string Validate()
        {
            if(new[]{Width,Beam,Height,Edge,Root,Lean,Overhang,Level}.Any(x=>double.IsNaN(x)||double.IsInfinity(x)))return "Thông số phải là số hữu hạn.";
            if(Beam<=0||Width<Beam||Height<=0||Edge<=0||Edge>Height||Root<Edge||Root>Height||Lean<0||Overhang<0||Math.Abs(Side)>1)return "Cần: rộng đế ≥ rộng dầm > 0; 0 < dày mép ≤ dày chân dầm ≤ cao dầm; lót/nhô ≥ 0.";
            if(string.IsNullOrWhiteSpace(Name))return "Nhập tên loại tiết diện.";
            return null;
        }
    }
    public sealed partial class Footing
    {
        public string Id {get;set;}=Guid.NewGuid().ToString("N");
        public string AxisKey {get;set;} public string AutoStamp {get;set;}
        public bool BeamOnly {get;set;}public bool KeepEndpoints {get;set;}public string MergeId {get;set;}public double? MergedLength {get;set;}
        public bool PadOnly {get;set;}
        public bool Stair {get;set;}
        public BrickProfile Brick {get;set;} public bool BrickFlipped {get;set;}
        [ScriptIgnore] public string Group=>Brick!=null?"brick":PadOnly?"pad":Stair?"stair":BeamOnly?"beam":"strip";
        [ScriptIgnore] public string GroupName=>Brick!=null?"Móng gạch":PadOnly?"Móng đơn":Stair?"Dầm chân thang":BeamOnly?"Dầm riêng":"Móng băng";
        public List<string> HostFootingIds {get;set;}=new List<string>();
        public string DesignTypeId {get;set;} public string TypeSectionSignature {get;set;} public string TypeBrickSignature {get;set;} public string TypeTemplate {get;set;} public string TypeSteelId {get;set;} public string TypeTallSteelId {get;set;}
        public double? TypePadLength {get;set;}
        [ScriptIgnore] public bool TypeModified=>!string.IsNullOrEmpty(DesignTypeId)&&(TypeSectionSignature!=DesignType.Signature(Section)||(Brick!=null&&TypeBrickSignature!=DesignType.BrickSignature(Brick))||(PadOnly&&TypePadLength.HasValue&&Math.Abs(Length-TypePadLength.Value)>.01));
        [ScriptIgnore] public string MainDiameterDisplay {get;set;}
        [ScriptIgnore] public string TypeDisplay=>Type+(TypeModified?" · đã chỉnh riêng":"");
        [ScriptIgnore] public string TypeState=>TypeModified?"Đã chỉnh riêng":"Theo loại";
        [ScriptIgnore] public double ReportedLength=>MergedLength??Length;
        [ScriptIgnore] public string DisplayLabel=>(BeamOnly?Code+"("+(Section.Beam/10).ToString("0.#",CultureInfo.InvariantCulture)+"x"+(Section.Height/10).ToString("0.#",CultureInfo.InvariantCulture)+")":Code+". "+Type)+". "+ReportedLength.ToString("0.##",CultureInfo.InvariantCulture);
        public string Code {get;set;}
        public V A {get;set;} public V B {get;set;}
        public Section Section {get;set;}=new Section();
        public double StartExtra {get;set;} public double EndExtra {get;set;}
        public double LeanStart {get;set;}=100; public double LeanEnd {get;set;}=100;
        public string Location {get;set;}=""; public string Note {get;set;}="";
        public V LabelOffset {get;set;}=new V(0,250);
        public V DimOffset {get;set;}=new V(0,500);
        [ScriptIgnore] public double Length=>(B-A).Length;
        [ScriptIgnore] public string LengthM=>(ReportedLength/1000).ToString("0.000",CultureInfo.InvariantCulture);
        [ScriptIgnore] public string Type=>Section.Name;
        [ScriptIgnore] public string Shape=>Brick!=null?"Móng gạch · mẫu "+Brick.Template:PadOnly?(Section.Sloped?"Vát":"Không vát")+" / "+Pad.Label:BeamOnly?(Stair?"Dầm chân thang":"Dầm riêng"):(Section.Side==0?"Cân":"Lệch")+(Section.Sloped?" / vát":" / chữ nhật");
        [ScriptIgnore] public double Width=>Section.Width;
        [ScriptIgnore] public string BeamSize=>PadOnly?Section.Width+" x "+Length.ToString("0.##",CultureInfo.InvariantCulture)+" x "+Section.Height:Section.Beam+" × "+Section.Height;
        [ScriptIgnore] public string SideName=>Section.Side==0?"Cân":Section.Side==1?"Lệch trái":"Lệch phải";
        [ScriptIgnore] public string BaseShapeName=>BeamOnly?"Không có đế":Section.Sloped?"Vát":"Chữ nhật";
        [ScriptIgnore] public V Direction=>(B-A).Unit();
        [ScriptIgnore] public V N=>Direction.Normal();
        public V Offset(V local)=>Direction*local.X+N*local.Y;
        public V[] Outline(string role)
        {
            double left=Section.Beam/2,right=left,start=0,end=0;
            if(role!="beam"&&(!BeamOnly||role=="lean")){
                if(Section.Side==0)left=right=Section.Width/2;
                else if(Section.Side==1)left=Section.Width-Section.Beam/2;
                else right=Section.Width-Section.Beam/2;
                start=StartExtra;end=EndExtra;
                if(role=="lean"){
                    if(Section.Side!=-1)left+=Section.Overhang;
                    if(Section.Side!=1)right+=Section.Overhang;
                    start+=LeanStart;end+=LeanEnd;
                }
            }
            if(PadOnly&&role=="lean"&&Pad.Position!="center"){if(Pad.SideX>0)left=Section.Width/2;else right=Section.Width/2;if(Pad.Position=="corner"){if(Pad.SideY>0)end=0;else start=0;}}
            var a=A-Direction*start;var b=B+Direction*end;
            return new[]{a+N*left,b+N*left,b-N*right,a-N*right};
        }
    }
    public sealed class BackgroundLine
    { public V A {get;set;} public V B {get;set;} public string Handle {get;set;} public string Signature {get;set;} public string Caption {get;set;} }
    public sealed class Binding
    { public string SourceId {get;set;} public string Kind {get;set;} public string Id {get;set;} public string Name {get;set;} public string Code {get;set;} [ScriptIgnore] public string Details {get;set;} public override string ToString()=>Code+" · "+Name; }
    public sealed class OutputRef
    { public string Handle {get;set;} public string Signature {get;set;} public string GeometrySignature {get;set;} public string FootingId {get;set;} public string Role {get;set;} public string GeneratedKey {get;set;} }
    public sealed partial class Project
    {
        public int Schema {get;set;}=9;
        public bool SharedNaming {get;set;}
        public int Revision {get;set;}
        public DetailSettings DetailSettings {get;set;}=new DetailSettings();
        public string PlanId {get;set;}public string PlanName {get;set;}
        public bool NeedsApply {get;set;}
        public List<BrickProfile> BrickProfiles {get;set;}=BrickProfile.Defaults();public int NextBrickNumber {get;set;}=1;
        public int NextNumber {get;set;}=1;
        public int NextBeamNumber {get;set;}=1;
        public int NextPadNumber {get;set;}=1;public int NextStairNumber {get;set;}=1;
        public Section BeamPreset {get;set;}=NewBeamPreset("D1");
        public Section StairPreset {get;set;}=NewBeamPreset("DT1");
        public Section PadPreset {get;set;}=new Section{Name="MC1",Width=1000,Beam=1000,Height=300,Edge=300,Root=300,Sloped=false};
        public double PadLength {get;set;}=1000;
        public double PadAngle {get;set;}
        public double BeamLeanEnd {get;set;}=55;public double StairLeanEnd {get;set;}=55;public double PadLeanEnd {get;set;}=100;
        public static Section NewBeamPreset(string name)=>new Section{Name=name,Width=220,Beam=220,Height=300,Edge=200,Root=200,Sloped=false,Lean=100,Overhang=55};
        public List<Footing> Footings {get;set;}=new List<Footing>();
        public List<Section> Types {get;set;}=new List<Section>();
        public List<DesignType> DesignTypes {get;set;}=new List<DesignType>();
        public Dictionary<string,string> DrawTypeIds {get;set;}=new Dictionary<string,string>();
        public string LastImportGroup {get;set;}
        public List<BackgroundLine> Background {get;set;}=new List<BackgroundLine>();
        public AxisPlan Grid {get;set;}
        public Dictionary<string,Binding> Bindings {get;set;}=new Dictionary<string,Binding>();
        public string GeometryReference {get;set;}public string GeometryDefinition {get;set;}
        public List<OutputRef> Outputs {get;set;}=new List<OutputRef>();
        public V Origin {get;set;}
        public V GeometryAnchor {get;set;}
        public bool Placed {get;set;}
        public double Scale {get;set;}=50;
        public bool ShowDim {get;set;} public bool ShowLabel {get;set;}=true; public bool ShowLean {get;set;}=true; public bool ShowSlope {get;set;}=true;
        public bool ShowTable {get;set;}
        public bool ShowBeamCenter {get;set;}=true;
        public bool ShowAxes {get;set;}=true; public bool ShowAxisDimensions {get;set;}=true;
        public void Number(Footing f){if(string.IsNullOrEmpty(f.Code)){do{f.Code=f.Brick!=null?"MG-"+(NextBrickNumber++).ToString("00"):f.PadOnly?"MC-"+(NextPadNumber++).ToString("00"):f.Stair?(NextStairNumber++==1?"DM-CT":"DM-CT-"+(NextStairNumber-1).ToString("00")):f.BeamOnly?"DM-"+(NextBeamNumber++).ToString("00"):"MB-"+(NextNumber++).ToString("00");}while(Footings.Any(x=>x!=f&&x.Code==f.Code));}}
        public void Normalize()
        {
            ShowDim=false;RepeatLabels.RemoveAll(l=>!Footings.Any(f=>f.Id==l.FootingId));
            foreach(var f in Footings.Where(f=>f.Brick!=null)){f.Brick.Validate();f.Section.Level=f.Brick.Level;f.Section.Side=f.Brick.Template==2?0:(f.BrickFlipped?1:-1);f.Section.Width=f.Brick.Width;f.Section.Beam=f.Brick.Beam;f.Section.Height=f.Brick.Height;f.Section.Lean=f.Brick.Lean;f.Section.Overhang=f.Brick.Overhang;f.Section.Sloped=false;f.Section.Edge=f.Section.Root=Math.Min(f.Brick.Height,f.Brick.Courses.Last().Height);}
            foreach(var f in Footings.Where(f=>f.BeamOnly)){var s=f.Section;s.Width=s.Beam;s.Sloped=false;s.Edge=s.Root=Math.Min(s.Edge,s.Height);f.StartExtra=f.EndExtra=0;}
            foreach(var f in Footings.Where(f=>f.PadOnly)){var s=f.Section;s.Side=0;if(!s.Sloped)s.Edge=s.Root=s.Height;f.StartExtra=f.EndExtra=0;}
            foreach(var f in Footings)Number(f);
            TypeLibrary.Migrate(this);
            ConnectEnds();
            bool changed=true;
            while(changed){changed=false;
                for(int i=0;i<Footings.Count&&!changed;i++)for(int j=i+1;j<Footings.Count;j++){
                    var a=Footings[i];var b=Footings[j];var u=a.Direction;
                    if(a.KeepEndpoints||b.KeepEndpoints||a.PadOnly||b.PadOnly||a.Group!=b.Group||a.DesignTypeId!=b.DesignTypeId||DesignType.BrickSignature(a.Brick)!=DesignType.BrickSignature(b.Brick)||a.Section.Signature()!=OrientedSignature(a,b)||a.Location!=b.Location||a.Note!=b.Note)continue;
                    if(Math.Abs(u.Cross(b.Direction))>1e-8||Math.Abs((b.A-a.A).Cross(u))>0.01)continue;
                    double t=(b.A-a.A).Dot(u),s=(b.B-a.A).Dot(u),lo=Math.Min(t,s),hi=Math.Max(t,s);
                    if(lo>a.Length+0.01||hi< -0.01)continue;
                    // Endpoint extras are retained only at the two outer endpoints.
                    var points=new[]{Tuple.Create(0.0,a.A,a.StartExtra,a.LeanStart),Tuple.Create(a.Length,a.B,a.EndExtra,a.LeanEnd),Tuple.Create(t,b.A,b.StartExtra,b.LeanStart),Tuple.Create(s,b.B,b.EndExtra,b.LeanEnd)}.OrderBy(x=>x.Item1).ToList();
                    a.A=points.First().Item2;a.B=points.Last().Item2;a.StartExtra=points.First().Item3;a.LeanStart=points.First().Item4;a.EndExtra=points.Last().Item3;a.LeanEnd=points.Last().Item4;
                    int an,bn;if(int.TryParse(a.Code?.Replace("MB","").Replace("-",""),out an)&&int.TryParse(b.Code?.Replace("MB","").Replace("-",""),out bn)?an>bn:string.CompareOrdinal(a.Code,b.Code)>0)a.Code=b.Code;
                    Footings.RemoveAt(j);changed=true;break;
                }
            }
            RebuildMergedComponents();if(SharedNaming)ComponentNaming.Assign(this);
            foreach(var beam in Footings.Where(f=>f.BeamOnly))beam.HostFootingIds=Footings.Where(f=>!f.BeamOnly&&new[]{beam.A,beam.B,(beam.A+beam.B)*0.5}.Any(p=>Contains(f.Outline("base"),p))).Select(f=>f.Id).ToList();
        }
        static bool Contains(V[] polygon,V point){double sign=0;for(int i=0;i<polygon.Length;i++){double cross=(polygon[(i+1)%polygon.Length]-polygon[i]).Cross(point-polygon[i]);if(Math.Abs(cross)<0.01)continue;if(sign!=0&&Math.Sign(cross)!=Math.Sign(sign))return false;sign=cross;}return true;}
        void ConnectEnds()
        {
            foreach(var branch in Footings.Where(f=>f.Length>=1&&!f.PadOnly&&!f.Stair&&!f.KeepEndpoints).ToList())foreach(bool start in new[]{true,false}){
                var p=start?branch.A:branch.B;
                // A change of section/placement on the same line is a split, not a branch end.
                if(Footings.Any(f=>f!=branch&&f.Length>=1&&Math.Abs(f.Direction.Cross(branch.Direction))<1e-8&&Math.Min((p-f.A).Length,(p-f.B).Length)<0.01))continue;
                var candidates=Footings.Where(f=>f!=branch&&!f.PadOnly&&(branch.BeamOnly||!f.BeamOnly)&&f.Length>=1&&Math.Abs(DetailData.PlanTop(DetailSettings,f)-DetailData.PlanTop(DetailSettings,branch))<.01&&Math.Abs(f.Direction.Cross(branch.Direction))>0.05&&V.Distance(p,f.A,f.B)<=f.Section.Beam/2+0.01).OrderBy(f=>V.Distance(p,f.A,f.B)).ToList();
                if(candidates.Count==0)continue;
                try{JoinEnd(branch,start,candidates[0]);}catch(InvalidOperationException){/* Ambiguous/outside extent remains unchanged for explicit review. */}
            }
        }
        static string OrientedSignature(Footing a,Footing b){var s=b.Section.Copy();if(a.Direction.Dot(b.Direction)<0)s.Side=-s.Side;return s.Signature();}
        public string MergeSelected(string firstId,string secondId)
        {
            if(firstId==secondId)throw new InvalidOperationException("Chọn đúng hai cấu kiện khác nhau.");
            var a=Footings.Single(f=>f.Id==firstId);var b=Footings.Single(f=>f.Id==secondId);
            if(a.MergeId!=null||b.MergeId!=null)return MergeComponents(new[]{firstId,secondId});
            if(a.PadOnly||b.PadOnly||a.Group!=b.Group)throw new InvalidOperationException("Chỉ gộp hai móng hoặc hai dầm cùng nhóm.");
            if(a.Section.Signature()!=OrientedSignature(a,b)||Math.Abs(DetailData.PlanTop(DetailSettings,a)-DetailData.PlanTop(DetailSettings,b))>.01||DesignType.BrickSignature(a.Brick)!=DesignType.BrickSignature(b.Brick))throw new InvalidOperationException("Khác tiết diện, vị trí, cao độ hoặc bậc móng gạch.");
            var ca=Codec.Clone(a);var cb=Codec.Clone(b);ca.A=cb.A=new V();ca.B=cb.B=new V(1000,0);ca.StartExtra=cb.StartExtra=ca.EndExtra=cb.EndExtra=0;ca.LeanStart=cb.LeanStart=ca.LeanEnd=cb.LeanEnd=0;ca.Note=cb.Note="";
            if(ComponentNaming.Key(this,ca)!=ComponentNaming.Key(this,cb)||a.Note!=b.Note)throw new InvalidOperationException("Khác cấu tạo thép hoặc ghi chú; kiểm tra trước khi gộp.");
            var direction=a.Direction;
            if(Math.Abs(direction.Cross(b.Direction))>1e-8||Math.Abs((b.A-a.A).Cross(direction))>.01)throw new InvalidOperationException("Hai tuyến phải thẳng hàng.");
            double lo=Math.Min((b.A-a.A).Dot(direction),(b.B-a.A).Dot(direction)),hi=Math.Max((b.A-a.A).Dot(direction),(b.B-a.A).Dot(direction));
            if(lo>a.Length+.01||hi<-.01)throw new InvalidOperationException("Hai tuyến phải nối tiếp, không được có khoảng hở.");
            var ends=new[]{Tuple.Create(0.0,a.A,a.StartExtra,a.LeanStart),Tuple.Create(a.Length,a.B,a.EndExtra,a.LeanEnd),Tuple.Create((b.A-a.A).Dot(direction),b.A,b.StartExtra,b.LeanStart),Tuple.Create((b.B-a.A).Dot(direction),b.B,b.EndExtra,b.LeanEnd)}.OrderBy(e=>e.Item1).ToList();
            a.A=ends.First().Item2;a.B=ends.Last().Item2;a.StartExtra=ends.First().Item3;a.EndExtra=ends.Last().Item3;a.LeanStart=ends.First().Item4;a.LeanEnd=ends.Last().Item4;
            Footings.Remove(b);DetailSettings.Overrides?.Remove(b.Id);a.KeepEndpoints=true;if(SharedNaming)ComponentNaming.Assign(this);return a.Id;
        }
        public List<string> Validate()
        {
            var errors=new List<string>();
            ValidateMergedComponents(errors);
            foreach(var f in Footings){if(f.PadOnly){try{f.Pad.Validate(f.Width,f.Length);}catch(Exception ex){errors.Add(f.Code+": "+ex.Message);}}var e=f.Section.Validate();if(e!=null)errors.Add(f.Code+": "+e);if(f.Length<1||new[]{f.A.X,f.A.Y,f.B.X,f.B.Y,f.StartExtra,f.EndExtra,f.LeanStart,f.LeanEnd}.Any(x=>double.IsNaN(x)||double.IsInfinity(x))||Math.Min(Math.Min(f.StartExtra,f.EndExtra),Math.Min(f.LeanStart,f.LeanEnd))<0)errors.Add(f.Code+": tuyến/độ nhô không hợp lệ.");}
            foreach(var group in Footings.GroupBy(f=>f.Code).Where(g=>g.Count()>1)){try{if((group.Select(ComponentId).Distinct().Count()!=1&&!SharedNaming)||group.Select(f=>ComponentNaming.Key(this,f)).Distinct().Count()!=1)errors.Add("Mã "+group.Key+": trùng mã nhưng khác cấu tạo / L / thép.");}catch(Exception ex){errors.Add(ex.Message);}}
            if(Scale<=0||double.IsNaN(Scale)||double.IsInfinity(Scale))errors.Add("Tỷ lệ phải > 0.");
            for(int i=0;i<Footings.Count;i++)for(int j=i+1;j<Footings.Count;j++){
                var a=Footings[i];var b=Footings[j];if(a.Length<1||b.Length<1||a.PadOnly||b.PadOnly||a.Group!=b.Group||a.Section.Level!=b.Section.Level)continue;
                if(Math.Abs(a.Direction.Cross(b.Direction))<1e-8&&Math.Abs((b.A-a.A).Cross(a.Direction))<0.01){double t=(b.A-a.A).Dot(a.Direction),s=(b.B-a.A).Dot(a.Direction);if(Math.Min(a.Length,Math.Max(t,s))-Math.Max(0,Math.Min(t,s))>0.01)errors.Add(a.Code+" / "+b.Code+": các tuyến đồng trục chồng nhau, cần sửa/tách tại đổi tiết diện.");}
            }
            return errors;
        }
        public void JoinEnd(Footing branch,bool atStart,Footing main)
        {
            var dir=branch.Direction*(atStart?-1:1);var p=atStart?branch.A:branch.B;var n=main.N;
            var den=dir.Dot(n);if(Math.Abs(den)<1e-6)throw new InvalidOperationException("Hai tuyến song song; không xác định giao T.");
            double distance=((main.A-p).Dot(n)+Math.Sign(den)*main.Section.Beam/2)/den;
            var end=p+dir*distance;double along=(end-main.A).Dot(main.Direction);
            if(along< -0.01||along>main.Length+0.01)throw new InvalidOperationException("Điểm giao nằm ngoài chiều dài dầm chính.");
            if(atStart){if((branch.B-end).Dot(branch.Direction)<1)throw new InvalidOperationException("Giao làm đảo tuyến.");branch.A=end;}else{if((end-branch.A).Dot(branch.Direction)<1)throw new InvalidOperationException("Giao làm đảo tuyến.");branch.B=end;}
        }
    }
    public static class Codec
    {
        public static string Write<T>(T value)=>new JavaScriptSerializer{MaxJsonLength=32*1024*1024}.Serialize(value);
        public static T Read<T>(string value)=>new JavaScriptSerializer{MaxJsonLength=32*1024*1024}.Deserialize<T>(value);
        public static T Clone<T>(T value)=>Read<T>(Write(value));
    }
}
