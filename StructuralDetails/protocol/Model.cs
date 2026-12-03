using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
namespace StructuralDetails.Protocol
{
    internal sealed class NoCompatibleTemplateException : InvalidOperationException
    {internal NoCompatibleTemplateException():base("Chưa có mẫu sẵn hoặc mẫu gốc tương thích cho nhóm/dạng/B/H này.") {}}
    internal static class Json
    {
        internal static string Write<T>(T v)=>new JavaScriptSerializer{MaxJsonLength=32*1024*1024}.Serialize(v);
        internal static T Read<T>(string v)=>new JavaScriptSerializer{MaxJsonLength=32*1024*1024}.Deserialize<T>(v);
        internal static T Copy<T>(T v)=>Read<T>(Write(v));
    }
    internal sealed class Knot {public double Source {get;set;}public string Target {get;set;}}
    internal sealed class Segment {public double X1 {get;set;}public double Y1 {get;set;}public double X2 {get;set;}public double Y2 {get;set;}}
    internal sealed class MasonryCourse {public MasonryCourse(){}public double Width {get;set;}public double Height {get;set;}}
    internal sealed class MasonryProfile
    {
        public int Template {get;set;}=1;public double BeamHeight {get;set;}=200;public List<MasonryCourse> Courses {get;set;}=new List<MasonryCourse>();
        internal void Validate(){if(Template<1||Template>3||BeamHeight<100||double.IsNaN(BeamHeight)||double.IsInfinity(BeamHeight)||Courses==null||Courses.Count<1||Courses.Count>12||Courses.Any(c=>c.Width<=0||c.Height<=0||double.IsNaN(c.Width)||double.IsInfinity(c.Width)||double.IsNaN(c.Height)||double.IsInfinity(c.Height)))throw new InvalidOperationException("Kiểm tra cấu hình bậc móng gạch.");for(int i=1;i<Courses.Count;i++)if(Courses[i].Width<Courses[i-1].Width)throw new InvalidOperationException("Bậc dưới không được hẹp hơn bậc trên.");}
    }
    internal sealed class Recipe
    {
        public BeamAssemblyRecipe BeamAssembly {get;set;}
        public BeamDetailInput BeamExample {get;set;}
        public Dictionary<string,string> PadObjects {get;set;}=new Dictionary<string,string>();
        public string Kind {get;set;}="grid"; // fixed, grid, dynamic
        public int GeometryRevision {get;set;}
        public double OriginX {get;set;}public double OriginY {get;set;}
        public List<Knot> X {get;set;}=new List<Knot>();public List<Knot> Y {get;set;}=new List<Knot>();
        public string Title {get;set;}public string Outline {get;set;}public string Note {get;set;}public string Tag4 {get;set;}
        public string LeanOutline {get;set;}public string CourseOutline {get;set;}public MasonryProfile Masonry {get;set;}
        public List<string> TopBars {get;set;}=new List<string>();public List<string> BottomBars {get;set;}=new List<string>();public List<string> Dots {get;set;}=new List<string>();public List<string> Rigid {get;set;}=new List<string>();
        public Dictionary<string,string> Attributes {get;set;}=new Dictionary<string,string>{{"TCK","Code"},{"CD","L"},{"SL","Q"},{"DK","DK"},{"COS","LEVEL"}};
        public Dictionary<string,string> Dynamic {get;set;}=new Dictionary<string,string>();
        public Dictionary<string,string> SteelTags {get;set;}=new Dictionary<string,string>{{"1","bottom"},{"2","top"},{"3","stirrup"},{"4","base"},{"5","base"}};
    }
    internal sealed class Template
    {
        public string Id {get;set;}=Guid.NewGuid().ToString("N");public string Code {get;set;}public string Name {get;set;}="Mẫu mới";
        public string Category {get;set;}="strip";public string Family {get;set;}="strip-center";public string Form {get;set;}="center";
        public int Revision {get;set;}public bool Retired {get;set;}public string Description {get;set;}="";
        public string TemplateRole {get;set;}
        public string SteelSetName {get;set;}="Thép gốc theo mẫu";
        [ScriptIgnore] public string EffectiveRole=>TemplateRole??(ExactB||ExactH?"sized":"prototype");
        public double MinH {get;set;}=0;public double MaxH {get;set;}=700;public double MinB {get;set;}=100;public double MaxB {get;set;}=5000;
        public bool ExactB {get;set;}public bool ExactH {get;set;}public bool Fallback {get;set;}=true;
        public double BeamWidth {get;set;}=300;
        public Dictionary<string,double> Source {get;set;}=Defaults();public Recipe Recipe {get;set;}=new Recipe();
        public string Asset {get;set;}public string AssetHash {get;set;}public string SpecHash {get;set;}public string PreviewHash {get;set;}
        public List<Segment> Preview {get;set;}=new List<Segment>();
        public static Dictionary<string,double> Defaults()=>new Dictionary<string,double>{{"B",1200},{"BD",300},{"H",600},{"T",200},{"R",350},{"D",100},{"OH",100},{"OL",100},{"OR",100},{"S",1},{"YARD0",450},{"YARDB",450},{"L",5000},{"DK",20},{"A",150},{"Q",1},{"LEVEL",-900},{"TOPCOUNT",3},{"BOTTOMCOUNT",3},{"STIRRUP",8},{"BASE",12}};
        internal double MainSteelDiameter()
        {
            if(Source==null||!Source.TryGetValue("DK",out double diameter)||diameter<=0||double.IsNaN(diameter)||double.IsInfinity(diameter))throw new InvalidOperationException("Mẫu thiếu DK thép chủ hợp lệ.");
            return diameter;
        }
        public void Validate()
        {
            if(TemplateRole!=null&&!new[]{"prototype","sized"}.Contains(TemplateRole))throw new InvalidOperationException("Chọn vai trò Mẫu gốc tự kéo hoặc Mẫu kích thước.");
            if(TemplateRole=="sized"&&(!ExactB||!ExactH||Fallback))throw new InvalidOperationException("Mẫu kích thước phải khớp B/H và không tự kéo.");
            if(!Guid.TryParseExact(Id,"N",out var id)||string.IsNullOrWhiteSpace(Name)||!new[]{"strip","beam","beam-slab","stair","brick","pad","slab","column","wall","other"}.Contains(Category)||string.IsNullOrWhiteSpace(Family)||!new[]{"center","edge","corner","any"}.Contains(Form))throw new InvalidOperationException("Nhập tên, nhóm, họ mẫu và dạng hợp lệ.");
            if(Source==null||Recipe==null||Preview==null||Preview.Count>30000||!new[]{"fixed","grid","dynamic","masonry","pad","beam-section","beam-line"}.Contains(Recipe.Kind))throw new InvalidOperationException("Dữ liệu mẫu không hợp lệ.");
            if((Recipe.Kind=="beam-section"||Recipe.Kind=="beam-line")&&(Category!="beam-slab"||Recipe.GeometryRevision<4||Recipe.Kind=="beam-section"&&!Recipe.PadObjects.ContainsKey("beam-core")))throw new InvalidOperationException("Mẫu dầm sàn chưa được hiệu chuẩn thân dầm/FIELD.");
            if(Recipe.Kind=="beam-line"&&Recipe.GeometryRevision>=5){if(Recipe.BeamAssembly==null)throw new InvalidOperationException("Thiếu bộ cụm mẫu dầm chính.");Recipe.BeamAssembly.Validate();}
            if(Recipe.Kind=="masonry"){if(Category!="brick"||Recipe.Masonry==null)throw new InvalidOperationException("Mẫu móng gạch thiếu bậc nguồn.");Recipe.Masonry.Validate();}
            if(Recipe.SteelTags==null||Recipe.SteelTags.Any(p=>string.IsNullOrWhiteSpace(p.Key)||!new[]{"top","bottom","stirrup","base"}.Contains(p.Value)))throw new InvalidOperationException("Vai trò tag thép của mẫu không hợp lệ.");
            if(new[]{MinH,MaxH,MinB,MaxB,BeamWidth}.Concat(Source.Values).Any(v=>double.IsNaN(v)||double.IsInfinity(v))||MinH<0||MaxH<=MinH||MinB<=0||MaxB<MinB||BeamWidth<0||!Source.ContainsKey("B")||!Source.ContainsKey("H")||Source["B"]<=0||Source["H"]<=0||!Source.ContainsKey("S")||Source["S"]<=0)throw new InvalidOperationException("Kiểm tra kích thước gốc, tỷ lệ và phạm vi B/H.");
            if(Defaults().Keys.Any(k=>!Source.ContainsKey(k))||Recipe.X==null||Recipe.Y==null||Recipe.Attributes==null||Recipe.Dynamic==null||Recipe.TopBars==null||Recipe.BottomBars==null||Recipe.Dots==null||Recipe.Rigid==null||Source["DK"]<=0||Source["A"]<=0||Source["BD"]<=0||Source["D"]<0||!double.IsNaN(Recipe.OriginX)&&double.IsInfinity(Recipe.OriginX)||double.IsNaN(Recipe.OriginX)||double.IsNaN(Recipe.OriginY)||double.IsInfinity(Recipe.OriginY))throw new InvalidOperationException("Thiếu thông số hoặc quy tắc mẫu không hợp lệ.");
            if(Recipe.Kind=="fixed"&&(!ExactB||!ExactH||Fallback))throw new InvalidOperationException("Mẫu cố định phải khớp B/H, không dùng làm mẫu tự kéo.");
            if(Recipe.Kind=="pad"&&(Category!="pad"||new[]{"CX","CY","PY","CROSSX","CROSSY","L","SLOPED"}.Any(k=>!Source.ContainsKey(k))||new[]{"B","L","mesh"}.Any(k=>!Recipe.PadObjects.ContainsKey(k))))throw new InvalidOperationException("MC prototype calibration is missing; select a registered MC original.");
            if(Recipe.Kind=="grid"){new AxisMap(Recipe.X,Source);new AxisMap(Recipe.Y,Source);}
            foreach(var e in Recipe.Dynamic.Values)Expression.Eval(e,Source);
        }
    }
    internal sealed class Catalog
    {
        public int Schema {get;set;}=1;public string LibraryId {get;set;}=Guid.NewGuid().ToString("N");public int Revision {get;set;}public int NextCode {get;set;}=1;public List<Template> Items {get;set;}=new List<Template>();
    }
    internal sealed class Query
    {
        public Dictionary<string,double> Parameters {get;set;}
        public string Category {get;set;}public string Family {get;set;}public string Form {get;set;}public double B {get;set;}public double H {get;set;}public double BD {get;set;}public double L {get;set;}public double CX {get;set;}public double CY {get;set;}public string TemplateId {get;set;}public int? Revision {get;set;}
    }
    internal sealed class Match {public Template Template {get;set;}public bool Exact {get;set;}public string Status {get;set;}}
    internal sealed class MaintenanceUpdate {public Template Template {get;set;}public string Asset {get;set;}public string AssetHash {get;set;}}
    internal sealed class MaintenancePlan {public string LibraryId {get;set;}public int CatalogRevision {get;set;}public List<MaintenanceUpdate> Updates {get;set;}public List<string> RetireIds {get;set;}}
    internal sealed class Job {public string Name {get;set;}public string Asset {get;set;}public string AssetHash {get;set;}public Template Template {get;set;}public Dictionary<string,double> Values {get;set;}public string Code {get;set;}public bool ShowNote {get;set;}=true;public MasonryProfile Masonry {get;set;}public BeamDetailInput Beam {get;set;}}
}
