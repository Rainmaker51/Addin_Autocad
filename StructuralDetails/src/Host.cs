using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using AICad.Contracts;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
using App=Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Exception=System.Exception;
[assembly:CommandClass(typeof(StructuralDetails.Host))]
[assembly:ExtensionApplication(typeof(StructuralDetails.Host))]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("StructuralDetails.NativeTests")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("StructuralDetails.UiTests")]
namespace StructuralDetails
{
    public sealed partial class Host : ICadManagedAddin,IExtensionApplication
    {
        static PaletteSet palette;static Panel panel;static Action<string> dispatch;static string pending;static Document requested;static bool busy;
        static Job testedJob;static string testedFile;
        public IReadOnlyList<CadRibbonPin> ManagedCommands=>new[]{new CadRibbonPin{Command="SDKOPEN",Label="Thư viện chi tiết kết cấu",Icon="Thư viện",Description="Kho mẫu kết cấu độc lập: đăng ký, quy tắc, xuất thử và phiên bản"},new CadRibbonPin{Command="SDKACTION",Label="Thao tác thư viện chi tiết (không ghim)"}};
        public void Initialize(){}public void InitializeManaged(Action<string> callback){dispatch=callback;}
        public void Terminate(){panel?.AnnotationWindow?.Close();palette?.Dispose();palette=null;panel=null;dispatch=null;pending=null;requested=null;}
        [CommandMethod("SDKOPEN")]public void Open(){if(palette==null){panel=new Panel(Request);palette=new PaletteSet("Thư viện chi tiết kết cấu",new Guid("c53fa0f4-2788-42bf-a24c-11f4485ed749")){MinimumSize=new System.Drawing.Size(880,650),Size=new System.Drawing.Size(1380,900)};palette.AddVisual("Quản lý mẫu",panel,true);}palette.Visible=true;}
        static void Request(string action){if(busy||pending!=null)return;if(dispatch==null){panel.Status.Text="Mở qua Manager để điều phối thao tác.";return;}if(Convert.ToInt32(App.GetSystemVariable("CMDACTIVE"))!=0){panel.Status.Text="Kết thúc lệnh CAD trước.";return;}requested=App.DocumentManager.MdiActiveDocument;pending=action;try{dispatch("SDKACTION");}catch{pending=null;throw;}}
        [CommandMethod("SDKACTION",CommandFlags.Session)]public void Action()
        {
            if(pending==null||busy||panel==null)return;string action=pending;pending=null;var doc=App.DocumentManager.MdiActiveDocument;if(doc!=requested){panel.Status.Text="DWG đã đổi; chọn lại thao tác.";return;}busy=true;panel.IsEnabled=false;
            try{
                if(action.StartsWith("note-",StringComparison.Ordinal)){AnnotationAction(doc,action);return;}
                if(action=="beam-config"){ConfigureBeamTest();return;}
                if(action=="beam-import"||action=="beam-main-import")
                {
                    var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Mẫu chi tiết dầm (*.dwg)|*.dwg"};if(dialog.ShowDialog()!=true)return;
                    var directory=Path.GetDirectoryName(NewWork("beam-import.dwg"));
                    var models=action=="beam-main-import"?new List<Tuple<Template,string>>{CadEngine.RegisterBeamAssembly(dialog.FileName,directory)}:CadEngine.RegisterBeamModels(dialog.FileName,directory);
                    var before=panel.Store.Read();
                    foreach(var model in models)
                    {
                        var old=before.Items.Where(t=>!t.Retired && t.Family==model.Item1.Family && Math.Abs(t.Source["B"]-model.Item1.Source["B"])<.01 && Math.Abs(t.Source["H"]-model.Item1.Source["H"])<.01).OrderByDescending(t=>t.Revision).FirstOrDefault();
                        if(old!=null)model.Item1.Id=old.Id;
                        panel.Store.Publish(model.Item1,model.Item2,panel.Store.Read().Revision,true);
                    }
                    panel.Reload();panel.Status.Text="Đã thử FIELD/tai sàn và đăng ký "+models.Count+" mẫu dầm. Bản vẽ nguồn giữ nguyên.";return;
                }
                if(action=="choose-root"){using(var dialog=new System.Windows.Forms.FolderBrowserDialog{Description="Chọn thư mục kho mẫu kết cấu riêng, khác kho QA",SelectedPath=panel.Root.Text})if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK){panel.Root.Text=dialog.SelectedPath;Store.Configure(dialog.SelectedPath);panel.Reload();}return;}
                if(action=="create-root"){panel.Store=new Store(panel.Root.Text);panel.Store.Create();Store.Configure(panel.Root.Text);panel.Reload();return;}
                if(action=="edit"||action=="variant"){var chosen=panel.Selected??throw new InvalidOperationException("Chọn mẫu.");var spec=panel.Store.Resolve(chosen);if(action=="variant"){spec.Id=Guid.NewGuid().ToString("N");spec.Revision=0;spec.Code=null;spec.Name+=" · biến thể";}string copy=NewWork("source.dwg");File.Copy(panel.Store.InRoot(chosen.Asset),copy);panel.SetDraft(spec,copy);App.DocumentManager.Open(copy,false);panel.Status.Text="Đã mở bản chụp làm việc riêng. Không sửa gói mẫu đã xuất. Với biến thể, nhập B/H ở tab Xuất thử rồi Lưu kết quả làm biến thể.";return;}
                if(action=="register"){if(doc==null)throw new InvalidOperationException("Mở DWG soạn mẫu.");Register(doc);return;}
                if(action=="publish"){panel.Read();panel.Draft.Validate();if(panel.TestedStamp!=Stamp())throw new InvalidOperationException("Thông số/quy tắc đã đổi hoặc chưa thử. Xuất thử lại trước.");var published=panel.Store.Publish(panel.Draft,panel.DraftAsset,panel.Snapshot.Revision,true);panel.Reload();panel.SetDraft(published,panel.DraftAsset);panel.Status.Text="Đã xuất "+published.Code+" · r"+published.Revision+". Addin sử dụng có thể Đọc lại kho, không cần mở addin quản lý.";return;}
                if(action=="test"){Test(doc);return;}
                if(action=="variant-result"){VariantResult();return;}
                if(action=="bindings"){Bindings();return;}
                if(doc==null||panel.Draft==null||!string.Equals(Path.GetFullPath(doc.Name),Path.GetFullPath(panel.DraftAsset??"."),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Mở bản chụp làm việc của mẫu để chọn vai trò; dùng Sửa mẫu hoặc Đăng ký mẫu từ CAD.");
                using(doc.LockDocument()){
                    if(action=="title"||action=="note"||action=="tag4"){var pick=doc.Editor.GetEntity("\nChọn đối tượng vai trò "+action+": ");if(pick.Status!=PromptStatus.OK)return;using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction()){var e=tx.GetObject(pick.ObjectId,OpenMode.ForRead) as Entity;if(e==null||e.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(doc.Database))throw new InvalidOperationException("Chọn đối tượng trực tiếp trong Model.");if(action=="title"&&!(e is BlockReference)||action=="note"&&!(e is MText)||action=="tag4"&&!(e is BlockReference))throw new InvalidOperationException("Sai loại đối tượng vai trò.");if(action=="title")panel.Draft.Recipe.Title=e.Handle.ToString();if(action=="note")panel.Draft.Recipe.Note=e.Handle.ToString();if(action=="tag4")panel.Draft.Recipe.Tag4=e.Handle.ToString();}}
                    else{var select=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nChọn đối tượng "+action+": "});if(select.Status!=PromptStatus.OK)return;var handles=select.Value.GetObjectIds().Select(id=>id.Handle.ToString()).ToList();if(action=="top-bars"){panel.Draft.Recipe.TopBars=handles;panel.Draft.Source["TOPCOUNT"]=handles.Count;}if(action=="bottom-bars"){panel.Draft.Recipe.BottomBars=handles;panel.Draft.Source["BOTTOMCOUNT"]=handles.Count;}if(action=="dots")panel.Draft.Recipe.Dots=handles;if(action=="rigid")panel.Draft.Recipe.Rigid=handles;}
                    panel.TestedStamp=null;panel.Status.Text="Đã gán vai trò "+action+"; xuất thử để kiểm tra.";
                }
            }catch(Exception ex){panel.Status.Text=ex.Message;doc?.Editor.WriteMessage("\nStructuralDetails: "+ex.Message);}finally{busy=false;panel.IsEnabled=true;}
        }
        static string NewWork(string file){string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StructuralDetails","working",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"owner.json"),StructuralDetails.Protocol.Json.Write(new{component="StructuralDetails",purpose="user template draft"}));return Path.Combine(dir,file);}
        static string Stamp()=>Store.HashFile(panel.DraftAsset)+"|"+StructuralDetails.Protocol.Json.Write(panel.Draft);
        static void Register(Document doc)
        {
            panel.Read();var spec=StructuralDetails.Protocol.Json.Copy(panel.Draft);spec.Id=Guid.NewGuid().ToString("N");spec.Code=null;spec.Revision=0;spec.Recipe=new Recipe{Kind=(string)panel.Kind.SelectedValue};
            using(doc.LockDocument()){
                var selection=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nQuét chọn toàn bộ một mẫu chi tiết, gồm dim, tag, tên và ghi chú: "});if(selection.Status!=PromptStatus.OK)return;
                var title=doc.Editor.GetEntity("\nChọn block tên chi tiết có ATT: ");if(title.Status!=PromptStatus.OK)return;var outline=doc.Editor.GetEntity("\nChọn polyline kín đường bao bê tông / bản đế chính: ");if(outline.Status!=PromptStatus.OK)return;
                using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction()){
                    var block=tx.GetObject(title.ObjectId,OpenMode.ForRead) as BlockReference;var shape=tx.GetObject(outline.ObjectId,OpenMode.ForRead) as Polyline;if(block==null||block.AttributeCollection.Count==0||shape==null||!shape.Closed)throw new InvalidOperationException("Cần block có ATT và polyline kín.");var bounds=shape.GeometricExtents;bool masonry=spec.Recipe.Kind=="masonry";double sourceWidth=masonry&&spec.Recipe.Masonry.Template==2?spec.Source["BD"]:spec.Source["B"];double scale=(bounds.MaxPoint.X-bounds.MinPoint.X)/sourceWidth;if(scale<=0||(!masonry&&Math.Abs((bounds.MaxPoint.Y-bounds.MinPoint.Y)/spec.Source[spec.Category=="pad"?"L":"H"]-scale)>.01))throw new InvalidOperationException("B/H gốc không khớp đường bao. Nhập đúng kích thước trước khi đăng ký.");spec.Source["S"]=scale;spec.Source["OL"]=spec.Form=="edge"?0:spec.Source["OH"];spec.Source["OR"]=spec.Source["OH"];
                    spec.Recipe.Title=block.Handle.ToString();spec.Recipe.Outline=shape.Handle.ToString();spec.Recipe.OriginX=spec.Form=="edge"?bounds.MinPoint.X+spec.Source["BD"]*scale/2:(bounds.MinPoint.X+bounds.MaxPoint.X)/2;spec.Recipe.OriginY=bounds.MinPoint.Y;if(masonry){spec.Recipe.OriginX=bounds.MinPoint.X;if(spec.Recipe.Masonry.Template==2)spec.Recipe.OriginY-=spec.Recipe.Masonry.Courses.Sum(c=>c.Height)*scale;}
                    var heights=Enumerable.Range(0,shape.NumberOfVertices).Select(i=>(shape.GetPoint3dAt(i).Y-bounds.MinPoint.Y)/scale).Where(h=>h>.01&&h<spec.Source["H"]-.01).Distinct().OrderBy(h=>h).ToList();if(spec.Category=="strip"&&heights.Count>=2){spec.Source["T"]=heights.First();spec.Source["R"]=heights.Last();}var dk=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForRead)).FirstOrDefault(a=>a.Tag=="DK");if(dk!=null&&double.TryParse(dk.TextString,NumberStyles.Float,CultureInfo.InvariantCulture,out double diameter))spec.Source["DK"]=diameter;
                }
                if(spec.Recipe.Kind=="grid")Presets.Grid(spec);if(spec.Recipe.Kind=="fixed"){spec.ExactB=spec.ExactH=true;spec.Fallback=false;}spec.Validate();string file=NewWork("source.dwg");spec=CadEngine.Capture(doc.Database,selection.Value.GetObjectIds(),spec,file);panel.SetDraft(spec,file);
            }
            App.DocumentManager.Open(panel.DraftAsset,false);panel.Status.Text="Đã đăng ký bản nháp trên bản chụp riêng. Gán ghi chú/chấm thép/tag ở tab Quy tắc, xuất thử rồi xuất vào kho. DWG soạn mẫu giữ nguyên.";
        }
        static void Test(Document doc)
        {
            panel.Read();panel.Draft.Validate();if(!File.Exists(panel.DraftAsset))throw new InvalidOperationException("Đăng ký hoặc chọn mẫu để sửa trước.");if(doc!=null&&string.Equals(doc.Name,panel.DraftAsset,StringComparison.OrdinalIgnoreCase))using(doc.LockDocument())doc.Database.SaveAs(panel.DraftAsset,DwgVersion.AC1032);
            string output=NewWork("test.dwg");var values=new Dictionary<string,double>(panel.Draft.Source){["B"]=panel.Number("TestB"),["H"]=panel.Number("TestH"),["DK"]=panel.Number("TestDK")};if(panel.Draft.Category=="pad")values["L"]=panel.Number("TestL");var job=new Job{Name="test",Code="THU-MAU",Asset=panel.DraftAsset,AssetHash=Store.HashFile(panel.DraftAsset),Template=StructuralDetails.Protocol.Json.Copy(panel.Draft),Values=values};if(panel.Draft.Recipe.Kind=="beam-section"||panel.Draft.Recipe.Kind=="beam-line")
            {
                job.Beam=panel.Draft.Recipe.BeamExample==null?new BeamDetailInput{LeftLevel=values["LEVEL"],RightLevel=values["LEVEL"]-150,SectionForm=6,Spans={new BeamSpan{Length=4500,B=values["B"],H=values["H"],Level=values["LEVEL"]},new BeamSpan{Length=2500,B=values["B"],H=values["H"],Level=values["LEVEL"]}}}:Protocol.Json.Copy(panel.Draft.Recipe.BeamExample);
                job.Beam.Longitudinal=panel.Draft.Recipe.Kind=="beam-line";
                foreach(var span in job.Beam.Spans){span.B=values["B"];span.H=values["H"];}
            };if(panel.Draft.Recipe.Kind=="masonry"){job.Masonry=StructuralDetails.Protocol.Json.Copy(panel.Draft.Recipe.Masonry);job.Masonry.Courses.Last().Width=values["B"];job.Masonry.BeamHeight=values["H"]-job.Masonry.Courses.Sum(c=>c.Height);}CadEngine.Generate(job,output);testedJob=job;testedFile=output;
            using(var db=new Database(false,true)){db.ReadDwgFile(output,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);panel.Preview.Lines=CadEngine.Sketch(db,tx,model.Cast<ObjectId>());panel.Preview.InvalidateVisual();}}
            panel.TestedStamp=Stamp();App.DocumentManager.Open(output,false);panel.Status.Text="Xuất thử đạt kiểm tra FIELD và lưu/mở lại. Kiểm tra hình trên CAD. Có thể Xuất mẫu vào kho hoặc Lưu kết quả thử làm biến thể.";
        }
        static void VariantResult(){if(testedJob==null||!File.Exists(testedFile))throw new InvalidOperationException("Xuất thử trước.");var t=StructuralDetails.Protocol.Json.Copy(testedJob.Template);t.Id=Guid.NewGuid().ToString("N");t.Code=null;t.Revision=0;t.Name=panel.NameBox.Text+" · B"+testedJob.Values["B"]+" H"+testedJob.Values["H"];t.Source=new Dictionary<string,double>(testedJob.Values);if(testedJob.Masonry!=null)t.Recipe.Masonry=StructuralDetails.Protocol.Json.Copy(testedJob.Masonry);foreach(var k in t.Recipe.X.Concat(t.Recipe.Y))k.Source=StructuralDetails.Protocol.Expression.Eval(k.Target,t.Source);if(t.Category=="pad")t.Recipe.Kind="fixed";t.TemplateRole="sized";t.ExactB=t.ExactH=true;t.Fallback=false;t.Preview=panel.Preview.Lines.ToList();string copy=NewWork("source.dwg");File.Copy(testedFile,copy);panel.SetDraft(t,copy);App.DocumentManager.Open(copy,false);panel.Status.Text="Đã tạo biến thể từ kết quả kéo. Xuất thử lại rồi xuất vào kho.";}
        static void Bindings()
        {
            if(panel.Draft==null)throw new InvalidOperationException("Chọn/đăng ký mẫu.");var body=new StackPanel{Margin=new Thickness(12)};var text=new TextBox{AcceptsReturn=true,Height=180,Text=string.Join(Environment.NewLine,panel.Draft.Recipe.Attributes.Select(p=>p.Key+"="+p.Value)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};body.Children.Add(new TextBlock{Text="ATT = giá trị (Code, L, Q, DK, LEVEL). Mỗi dòng một cặp.",TextWrapping=TextWrapping.Wrap});body.Children.Add(text);var dynamic=new TextBox{AcceptsReturn=true,Height=100,Text=string.Join(Environment.NewLine,panel.Draft.Recipe.Dynamic.Select(p=>p.Key+"="+p.Value))};body.Children.Add(new TextBlock{Text="Tham số block động = công thức, ví dụ Width=B*S"});body.Children.Add(dynamic);var numbers=new TextBox{AcceptsReturn=true,Height=125,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Text=string.Join(Environment.NewLine,panel.Draft.Source.Where(p=>!new[]{"B","BD","H","T","R","D","OH"}.Contains(p.Key)).Select(p=>p.Key+"="+p.Value.ToString("R",CultureInfo.InvariantCulture)))};body.Children.Add(new TextBlock{Text="Thông số gốc khác: S=tỷ lệ, A=bước, OL/OR=lót trái/phải, DK=đường kính, LEVEL=cốt, YARD0/YARDB=cao độ tương đối." ,TextWrapping=TextWrapping.Wrap});body.Children.Add(numbers);var status=new TextBlock{TextWrapping=TextWrapping.Wrap};body.Children.Add(status);var ok=new Button{Content="Lưu"};body.Children.Add(ok);var window=new System.Windows.Window{Title="Liên kết mẫu",Width=440,SizeToContent=SizeToContent.Height,Resources=panel.Resources,Background=panel.Background,Foreground=panel.Foreground,Content=body};ok.Click+=(s,e)=>{try{Func<string,Dictionary<string,string>> parse=value=>value.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>line.Split(new[]{'='},2)).ToDictionary(a=>a[0].Trim(),a=>a.Length==2?a[1].Trim():throw new InvalidOperationException("Cần dạng tên=giá trị."));var source=parse(numbers.Text).ToDictionary(p=>p.Key.ToUpperInvariant(),p=>double.Parse(p.Value,CultureInfo.InvariantCulture));foreach(var p in source)panel.Draft.Source[p.Key]=p.Value;panel.Draft.Recipe.Attributes=parse(text.Text);panel.Draft.Recipe.Dynamic=parse(dynamic.Text);panel.TestedStamp=null;window.Close();}catch(Exception ex){status.Text=ex.Message;}};App.ShowModalWindow(window);
        }
    }
}
