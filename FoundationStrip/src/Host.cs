using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using AICad.Contracts;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using Microsoft.Win32;
using App=Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly:CommandClass(typeof(FoundationStrip.Host))]
[assembly:ExtensionApplication(typeof(FoundationStrip.Host))]
namespace FoundationStrip
{
    public sealed class Host : ICadManagedAddin,IExtensionApplication
    {
        static PaletteSet palette;static Panel panel;static Action<string> dispatch;static Document document;static bool busy,registered;static int libraryRevision;
        static Dictionary<string,Binding> loadedBindings=new Dictionary<string,Binding>();
        public IReadOnlyList<CadRibbonPin> ManagedCommands=>new[]{new CadRibbonPin{Command="FSMOPEN",Label="Móng băng",Icon="Tường",Description="Mặt bằng móng băng, preview tương tác và thống kê chiều dài"},new CadRibbonPin{Command="FSMACTION",Label="Thao tác Móng băng (không ghim)"}};
        static string pending;static bool pendingLabelSync;
        public void Initialize(){Events();}
        public void InitializeManaged(Action<string> callback){dispatch=callback;Events();}
        public void Terminate(){if(registered){App.DocumentManager.DocumentActivated-=Activated;App.DocumentManager.DocumentToBeDestroyed-=Closing;App.Idle-=SyncIdle;}registered=false;Observe(null);panel?.Stop();palette?.Dispose();palette=null;panel=null;dispatch=null;pending=null;drafts.Clear();}
        static void Events(){if(registered)return;registered=true;App.DocumentManager.DocumentActivated+=Activated;App.DocumentManager.DocumentToBeDestroyed+=Closing;App.Idle+=SyncIdle;Observe(App.DocumentManager.MdiActiveDocument);}
        static void Observe(Document doc){if(document!=null){document.ImpliedSelectionChanged-=Selected;document.CommandEnded-=Ended;}document=doc;if(document!=null){document.ImpliedSelectionChanged+=Selected;document.CommandEnded+=Ended;}}
        static void Ended(object sender,CommandEventArgs e){if(busy||panel==null||document==null)return;pendingLabelSync=true;try{if(new[]{"U","UNDO","REDO","MREDO"}.Contains(e.GlobalCommandName)&&!panel.Dirty&&!panel.HasPendingInput){using(var tx=document.Database.TransactionManager.StartOpenCloseTransaction()){panel.Set(Cad.Load(document.Database,tx));panel.SetPlans(PlanStore.Read(document.Database,tx));}panel.Status.Text="Đã đọc lại móng sau Undo/Redo CAD.";}}catch(System.Exception ex){panel.Status.Text=ex.Message;}}
        static void SyncIdle(object sender,EventArgs e)
        {
            if(!pendingLabelSync||busy||panel==null||document==null||panel.HasPendingInput)return;
            pendingLabelSync=false;try{using(var tx=document.Database.TransactionManager.StartOpenCloseTransaction()){if(Cad.SyncLabels(document.Database,tx,panel.Draft)){Cad.SyncLabels(document.Database,tx,panel.Baseline);panel.Preview.Refresh(panel.Draft);panel.Status.Text="Đã đồng bộ vị trí nhãn CAD vào preview.";}}}catch(System.Exception ex){panel.Status.Text=ex.Message;}
        }
        static readonly Dictionary<Document,Project> drafts=new Dictionary<Document,Project>();
        static void Activated(object sender,DocumentCollectionEventArgs e)
        {
            if(busy)return;if(document!=null&&panel!=null&&panel.Dirty)drafts[document]=Codec.Clone(panel.Draft);Observe(e.Document);if(panel!=null)Load();
        }
        static void Closing(object sender,DocumentCollectionEventArgs e){drafts.Remove(e.Document);if(e.Document==document){Observe(null);panel?.Set(new Project());}}
        static void Selected(object sender,EventArgs e)
        {
            if(panel==null||busy||document==null)return;var selection=document.Editor.SelectImplied();if(selection.Status!=PromptStatus.OK)return;var handles=new HashSet<string>(selection.Value.GetObjectIds().Select(id=>id.Handle.ToString()));var ids=panel.Draft.Outputs.Where(o=>handles.Contains(o.Handle)&&o.FootingId!=null).Select(o=>o.FootingId).ToList();if(ids.Count==0)return;panel.Preview.Selected=new HashSet<string>(ids);panel.Preview.SelectionChanged();panel.Preview.InvalidateVisual();
        }
        [CommandMethod("FSMOPEN")]
        public void Open()
        {
            Events();if(palette==null){panel=new Panel(Request);palette=new PaletteSet("Móng băng · FoundationStrip",new Guid("2590f19b-2119-4950-96b2-c6d63115c28b")){MinimumSize=new System.Drawing.Size(860,650),Size=new System.Drawing.Size(1380,900)};palette.AddVisual("Mặt bằng móng",panel,true);Load();}palette.Visible=true;
        }
        static void Load()
        {
            try{if(document==null){panel.Set(new Project());panel.Status.Text="Mở DWG để làm việc.";return;}using(var tx=document.Database.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(document.Database,tx);panel.Set(saved);panel.SetPlans(PlanStore.Read(document.Database,tx));Project draft;if(drafts.TryGetValue(document,out draft)){panel.Draft=Codec.Clone(draft);panel.Baseline.Revision=draft.Revision;panel.Dirty=true;panel.Refresh();}panel.Preview.Fit();}
                ReadLibrary(false);
            }catch(System.Exception ex){panel.Status.Text=ex.Message;}
        }
        static void ReadLibrary(bool explicitRefresh)
        {
            var options=Library.Options();var settings=Library.ReadSettings();libraryRevision=(int)settings["Revision"];var current=Library.Current(settings);
            var merged=Codec.Clone(panel.Draft.Bindings);foreach(var item in current)merged[item.Key]=item.Value;loadedBindings=Codec.Clone(current);panel.SetResources(options,merged);
            if(explicitRefresh)panel.Status.Text="Đã đọc lại tài nguyên kho. Chọn đủ vai trò rồi lưu lựa chọn.";
        }
        static void Request(string action)
        {
            if(busy||pending!=null)return;
            if(dispatch==null){panel.Status.Text="Mở qua Manager để điều phối thao tác. Không gửi lệnh bằng NETLOAD độc lập.";return;}
            if(Convert.ToInt32(App.GetSystemVariable("CMDACTIVE"))!=0){panel.Status.Text="Kết thúc lệnh CAD hiện tại rồi thử lại.";return;}
            pending=action;try{dispatch("FSMACTION");}catch{pending=null;throw;}
        }
        [CommandMethod("FSMACTION")]
        public void Action()
        {
            if(busy||pending==null||panel==null)return;var action=pending;pending=null;var doc=App.DocumentManager.MdiActiveDocument;if(doc==null||doc!=document){panel.Status.Text="DWG đã đổi. Chọn lại thao tác.";return;}
            busy=true;panel.IsEnabled=false;
            try{
                if(action!="clear-all")panel.Flush();using(doc.LockDocument()){
                    if(action=="clear-all"){
                        if(MessageBox.Show("Xóa toàn bộ móng băng, móng đơn, dầm riêng, dầm chân thang, mã và bảng thống kê của addin trong DWG này?\nHệ trục, nền CAD, loại tiết diện, bộ thông số riêng và thư viện được giữ. Hình đã mất được bỏ qua. Các hình khác không bị xóa.\nCó thể dùng Undo CAD để khôi phục ngay sau thao tác.","Xóa toàn bộ để làm lại",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
                        Project clean;using(var tx=doc.Database.TransactionManager.StartTransaction()){clean=Cad.Clear(doc.Database,tx,panel.Draft,panel.Baseline.Revision);tx.Commit();}drafts.Remove(doc);panel.ResetAfterClear(clean);doc.Editor.Regen();panel.Status.Text="Đã xóa toàn bộ dữ liệu/hình móng và dầm riêng; giữ trục, nền, loại và thư viện. Có thể bố trí lại từ MB01 / DM01 / MD01 / DT01.";return;
                    }
                    if(action.StartsWith("plan-")){
                        var operation=action.Substring(5);if(operation=="delete"&&MessageBox.Show("Xóa mặt bằng đã chọn và hình mặt bằng thuộc nó? Chi tiết đã xuất độc lập được giữ.","Xóa mặt bằng",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                        Project result;using(var tx=doc.Database.TransactionManager.StartTransaction()){result=PlanStore.Execute(doc.Database,tx,panel.Draft,panel.Baseline.Revision,operation,panel.SelectedPlanId,panel.planName.Text);tx.Commit();}drafts.Remove(doc);panel.Set(result);using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction())panel.SetPlans(PlanStore.Read(doc.Database,tx));doc.Editor.Regen();panel.Status.Text="Đã "+operation+" mặt bằng. Save DWG để giữ dữ liệu.";return;
                    }
                    if(action=="library"){ReadLibrary(true);return;}
                    if(action=="export-notes"){
                        DemandModel(doc.Database);
                        if(Codec.Write(panel.Draft.Footings)!=Codec.Write(panel.Baseline.Footings)||Codec.Write(panel.Draft.RepeatLabels)!=Codec.Write(panel.Baseline.RepeatLabels))throw new InvalidOperationException("Áp dụng các thay đổi cấu kiện/nhãn vào CAD trước khi xuất block ATT.");
                        var scope=panel.ChooseAnnotationScope();if(scope==null)return;List<AnnotationRequest> requests;ObjectId blockLayer,leaderLayer;
                        using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(doc.Database,tx);if(saved.Revision!=panel.Baseline.Revision)throw new InvalidOperationException("DWG đã đổi, đọc lại trước khi xuất nhãn.");requests=AnnotationExport.ReadPositions(doc.Database,tx,panel.Draft,scope);}
                        using(var tx=doc.Database.TransactionManager.StartTransaction())using(var assets=Library.ImportAnnotations(doc.Database,tx,panel.Draft.Bindings)){blockLayer=assets.Ids["note-block"];leaderLayer=assets.Ids["note-leader"];assets.Verify();tx.Commit();}
                        var exported=AnnotationExport.Export(doc.Database,panel.Draft,requests,blockLayer,leaderLayer);
                        using(var tx=doc.Database.TransactionManager.StartTransaction()){
                            var p=Cad.Load(doc.Database,tx);p.AnnotationSettings=Codec.Clone(panel.Draft.AnnotationSettings);foreach(var role in Library.AnnotationSpecs)p.Bindings[role.Role]=Codec.Clone(panel.Draft.Bindings[role.Role]);p.Revision++;Cad.Save(doc.Database,tx,p);PlanStore.Sync(doc.Database,tx,p);tx.Commit();panel.Baseline.Revision=panel.Draft.Revision=p.Revision;panel.Baseline.AnnotationSettings=Codec.Clone(p.AnnotationSettings);foreach(var role in Library.AnnotationSpecs)panel.Baseline.Bindings[role.Role]=Codec.Clone(p.Bindings[role.Role]);
                        }doc.Editor.Regen();panel.Status.Text="Đã xuất thêm "+requests.Count+" block ATT tại vị trí text CAD, kèm "+(exported.Count-requests.Count)+" nét Polyline rộng 30 mm. Text gốc giữ nguyên; block xuất độc lập, không cập nhật ngược.";return;
                    }
                    if(action=="save-library"){Library.SaveSettings(panel.Draft.Bindings,libraryRevision);libraryRevision++;loadedBindings=Codec.Clone(panel.Draft.Bindings);panel.Status.Text="Đã lưu lựa chọn thư viện theo Manager ID.";return;}
                    if(action=="reload"){if(panel.Dirty&&MessageBox.Show("Bỏ bản nháp và đọc lại dữ liệu đã áp dụng trong DWG?","Móng băng",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;drafts.Remove(doc);Load();return;}
                    if(action=="excel"){if(panel.Dirty)throw new InvalidOperationException("Áp dụng vào CAD trước khi xuất Excel để bảng khớp DWG.");var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Excel workbook (*.xlsx)|*.xlsx",FileName="Thong ke mong.xlsx",OverwritePrompt=true};if(dialog.ShowDialog()==true){Schedule.Export(panel.Draft,dialog.FileName);panel.Status.Text="Đã xuất "+dialog.FileName;}return;}
                    if(action=="details"){
                        var dialog=new DetailWindow(panel,settings=>{
                            using(doc.LockDocument())using(var tx=doc.Database.TransactionManager.StartTransaction()){
                                var revision=Cad.SaveDetailSettings(doc.Database,tx,settings,panel.Baseline.Revision);tx.Commit();
                                panel.Draft.DetailSettings=Codec.Clone(settings);panel.Baseline.DetailSettings=Codec.Clone(settings);
                                panel.Draft.Revision=panel.Baseline.Revision=revision;panel.Draft.NeedsApply=true;panel.Baseline.NeedsApply=true;panel.Dirty=true;panel.Refresh();
                            }
                        });
                        DemandModel(doc.Database);App.ShowModalWindow(dialog);
                        if(dialog.BatchDirectory!=null){
                            if(doc!=App.DocumentManager.MdiActiveDocument)throw new InvalidOperationException("DWG hiện hành đã thay đổi. Chọn lại thao tác xuất chi tiết.");
                            dialog.SaveSettings();
                            var point=doc.Editor.GetPoint("\nChọn góc trên bên trái để đặt các chi tiết móng: ");
                            if(point.Status!=PromptStatus.OK){panel.Status.Text="Đã hủy đặt chi tiết. DWG chưa được chèn thêm hình.";DetailExport.CleanSuccessfulRun(dialog.RunDirectory);return;}
                            var anchor=point.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                            using(doc.LockDocument())DetailCad.Insert(doc.Database,dialog.BatchDirectory,dialog.Jobs,anchor,0,dialog.Settings.Gap);
                            DetailExport.CleanSuccessfulRun(dialog.RunDirectory);doc.Editor.Regen();panel.Status.Text="Đã đặt "+dialog.Jobs.Count+" chi tiết móng/dầm trong DWG đang mở. Lưu DWG để giữ kết quả; Undo CAD để hoàn tác đợt đặt.";
                        }return;
                    }
                    DemandModel(doc.Database);
                    if(action.StartsWith("grid-",StringComparison.Ordinal)){
                        if(action=="grid-auto"){panel.Automatic();return;}
                        using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction()){
                            if(action=="grid-boundary"){
                                if(panel.Draft.Grid==null)throw new InvalidOperationException("Nhận trục trước khi chọn đường bao.");var picked=doc.Editor.GetEntity("\nChọn Polyline kín theo trục làm đường bao bố trí: ");if(picked.Status!=PromptStatus.OK)return;
                                var poly=tx.GetObject(picked.ObjectId,OpenMode.ForRead) as Polyline;if(poly==null||!poly.Closed||poly.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(doc.Database)||Enumerable.Range(0,poly.NumberOfVertices).Any(i=>Math.Abs(poly.GetBulgeAt(i))>1e-9||Math.Abs(poly.GetPoint3dAt(i).Z)>1e-6))throw new InvalidOperationException("Cần Polyline kín cạnh thẳng trên WCS XY trong Model.");
                                var boundary=Enumerable.Range(0,poly.NumberOfVertices).Select(i=>new V(poly.GetPoint3dAt(i).X,poly.GetPoint3dAt(i).Y)-panel.Draft.Origin).ToList();boundary=panel.Draft.Grid.SnapBoundary(boundary);panel.Draft.Grid.ValidateBoundary(boundary);panel.Change(()=>panel.Draft.Grid.Boundary=boundary);return;
                            }
                            AxisPlan grid;
                            if(action=="grid-select"){
                                var pick=doc.Editor.GetEntity("\nChọn đối tượng thuộc lưới Axis cần triển khai móng: ");if(pick.Status!=PromptStatus.OK)return;var entity=(Entity)tx.GetObject(pick.ObjectId,OpenMode.ForRead);var id=GridReader.FindManagedId(entity,tx);if(id==null)throw new InvalidOperationException("Đối tượng chưa thuộc lưới Axis. Dùng Quét nhận trục.");grid=GridReader.Managed(doc.Database,tx,id);
                            }else if(action=="grid-refresh")grid=GridReader.Refresh(doc.Database,tx,panel.Draft.Grid,panel.Draft.Origin);
                            else{var selection=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nQuét chọn trục Line/Polyline hoặc block chứa trục / đầu trục: "});if(selection.Status!=PromptStatus.OK)return;var ids=selection.Value.GetObjectIds();var layers=AxisBlocks.ChooseLayers(doc.Database,tx,ids,panel.Resources);if(layers==null)return;grid=GridReader.Scan(doc.Database,tx,ids,layers);}
                            if(action!="grid-refresh")GridReader.Localize(grid,panel.Draft.Origin);panel.Change(()=>panel.Draft.Grid=grid);panel.Preview.Fit();panel.Status.Text="Đã nhận "+grid.Axes.Count+" trục · "+grid.Name+". Kiểm tra preview rồi Bố trí móng tự động; móng đã có chưa bị dịch chuyển.";return;
                        }
                    }
                    if(action=="pick"){
                        var picked=doc.Editor.GetEntity("\nChọn hình móng đã tạo: ");if(picked.Status!=PromptStatus.OK)return;
                        if(panel.Draft.GeometryReference!=picked.ObjectId.Handle.ToString()&&!panel.Draft.Outputs.Any(o=>o.Handle==picked.ObjectId.Handle.ToString()))throw new InvalidOperationException("Chọn đối tượng do Móng băng tạo trong DWG này.");
                        var point=picked.PickedPoint.TransformBy(doc.Editor.CurrentUserCoordinateSystem);var p=new V(point.X-panel.Draft.Origin.X,point.Y-panel.Draft.Origin.Y);
                        var f=panel.Draft.Footings.OrderBy(x=>V.Distance(p,x.A,x.B)).FirstOrDefault();if(f!=null){panel.Preview.Selected=new HashSet<string>{f.Id};panel.Preview.SelectionChanged();panel.Preview.Fit(new[]{f});}return;
                    }
                    if(action.StartsWith("reset-",StringComparison.Ordinal)){
                        if(panel.Dirty)throw new InvalidOperationException("Áp dụng hoặc đọc lại bản nháp trước khi khôi phục ghi chú.");Project restored;
                        using(var tx=doc.Database.TransactionManager.StartTransaction())using(var assets=Library.Import(doc.Database,tx,panel.Draft.Bindings)){restored=Cad.ResetAnnotations(doc.Database,tx,panel.Baseline.Revision,action.Substring(6),assets);tx.Commit();}
                        drafts.Remove(doc);panel.Set(restored);using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction())panel.SetPlans(PlanStore.Read(doc.Database,tx));doc.Editor.Regen();panel.Status.Text="Đã khôi phục đối tượng mất / đưa đối tượng còn liên kết về mặc định. Hình móng giữ nguyên.";return;
                    }
                    if(action=="reconnect"||action=="anchor"){
                        if(panel.Dirty)throw new InvalidOperationException("Áp dụng hoặc đọc lại bản nháp trước khi thao tác vị trí.");
                        Project connected;
                        if(action=="reconnect"){var pick=doc.Editor.GetEntity("\nChọn block mặt bằng gốc đã MOVE: ");if(pick.Status!=PromptStatus.OK)return;using(var tx=doc.Database.TransactionManager.StartTransaction()){connected=Cad.Reconnect(doc.Database,tx,panel.Baseline.Revision,pick.ObjectId);tx.Commit();}}
                        else{var anchor=Point(doc,"Chọn điểm chèn mới (giữ nguyên vị trí hình)");using(var tx=doc.Database.TransactionManager.StartTransaction()){connected=Cad.SetAnchor(doc.Database,tx,panel.Baseline.Revision,anchor);tx.Commit();}}
                        drafts.Remove(doc);panel.Set(connected);using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction())panel.SetPlans(PlanStore.Read(doc.Database,tx));doc.Editor.Regen();panel.Status.Text="Đã cập nhật liên kết/vị trí mặt bằng.";return;
                    }
                    if(action=="place"){
                        if(panel.Dirty)throw new InvalidOperationException("Áp dụng bản nháp vào CAD trước khi di chuyển toàn bộ mặt bằng.");
                        var from=Point(doc,"Chọn điểm gốc trên mặt bằng móng");var extras=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nQuét chọn thêm trục/nền/đối tượng đi cùng, Enter để bỏ qua: "});if(extras.Status==PromptStatus.Cancel)return;var options=new PromptPointOptions("\nChọn điểm đích hoặc nhập khoảng dịch: "){UseBasePoint=true,BasePoint=new Autodesk.AutoCAD.Geometry.Point3d(from.X,from.Y,0).TransformBy(doc.Editor.CurrentUserCoordinateSystem.Inverse())};
                        var picked=doc.Editor.GetPoint(options);if(picked.Status!=PromptStatus.OK)return;var to=picked.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem);Project moved;
                        using(var tx=doc.Database.TransactionManager.StartTransaction()){moved=Cad.MovePlan(doc.Database,tx,panel.Baseline.Revision,new V(to.X-from.X,to.Y-from.Y),extras.Status==PromptStatus.OK?extras.Value.GetObjectIds():new ObjectId[0]);tx.Commit();}
                        drafts.Remove(doc);panel.Set(moved);using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction())panel.SetPlans(PlanStore.Read(doc.Database,tx));doc.Editor.Regen();panel.Status.Text="Đã di chuyển toàn bộ mặt bằng và cập nhật vị trí. Có thể tiếp tục chỉnh sửa; Undo CAD để hoàn tác.";return;
                    }
                    if(action=="pad-point"){panel.AddPad(Point(doc,"Chọn tâm móng đơn"));panel.Preview.Fit();return;}if(action=="points"||action=="beam-points"||action=="stair-points"||action=="brick-points"){var a=Point(doc,"Đầu tuyến tim dầm móng");var b=Point(doc,"Cuối tuyến tim dầm móng");if(action=="brick-points")panel.AddBrick(a,b);else if(action=="points")panel.Add(a,b);else panel.AddComponent(a,b,action=="stair-points"?"stair":"beam");panel.Preview.Fit();return;}
                    if(action=="background"||action=="import"){
                        var result=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding=action=="background"?"\nChọn nền trục / cột 2D: ":"\nChọn Line / Polyline tuyến tim dầm: "});if(result.Status!=PromptStatus.OK)return;
                        var lines=new List<BackgroundLine>();var skipped=new List<string>();using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction()){foreach(var id in result.Value.GetObjectIds()){var e=(Entity)tx.GetObject(id,OpenMode.ForRead);if(e.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(doc.Database))throw new InvalidOperationException("Chọn đối tượng trực tiếp trong Model.");if(action=="import"&&!(e is Line)&&!(e is Polyline))throw new InvalidOperationException("Tuyến chỉ nhận Line / Polyline cạnh thẳng.");lines.AddRange(action=="background"?Cad.BackgroundLines(e,tx,skipped):Cad.Lines(e,tx));if(lines.Count>10000)throw new InvalidOperationException("Nền quá nhiều nét; chọn phạm vi nhỏ hơn.");}}
                        if(action=="background"){if(lines.Count==0)throw new InvalidOperationException("Không có nét nền được hỗ trợ. Bỏ qua: "+string.Join(", ",skipped.Take(6)));foreach(var line in lines){line.A-=panel.Draft.Origin;line.B-=panel.Draft.Origin;}panel.Change(()=>panel.Draft.Background=lines);panel.Status.Text="Đã đọc "+lines.Count+" đoạn nền"+(skipped.Count==0?".":"; bỏ qua "+skipped.Count+" đối tượng: "+string.Join(", ",skipped.Take(6))+". Các đối tượng bị bỏ qua không hiển thị và không theo dõi trong nền.");}else {var local=lines.Select(l=>new BackgroundLine{A=l.A-panel.Draft.Origin,B=l.B-panel.Draft.Origin}).ToList();panel.ImportLines(local);}panel.Preview.Fit();return;
                    }
                    if(action=="apply"||action=="restore"){
                        if(action=="restore"&&MessageBox.Show("Tái tạo hình từ dữ liệu đang hiện trên preview?\nCác hình còn tồn tại thuộc addin sẽ được thay; dữ liệu móng, mã và thông số được giữ. Thay đổi thủ công trên các hình đó không được giữ. Trục/nền không bị sửa.","Khôi phục hình móng",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
                        if(panel.Draft.Footings.Count==0&&panel.Baseline.Footings.Count==0)throw new InvalidOperationException("Chưa có móng.");
                        // Re-read shared settings so a QA merge cannot be undone from an old UI cache.
                        var current=Library.ReadSettings();var actual=Library.Current(current);
                        if((int)current["Revision"]!=libraryRevision||Codec.Write(actual)!=Codec.Write(loadedBindings))throw new InvalidOperationException("Cấu hình kho đã đổi. Đọc lại thư viện và kiểm tra trước khi áp dụng.");
                        if(Codec.Write(panel.Draft.Bindings)!=Codec.Write(loadedBindings))throw new InvalidOperationException("Lưu lựa chọn thư viện trước khi áp dụng.");
                        var candidate=Codec.Clone(panel.Draft);candidate.Normalize();if(candidate.Validate().Count>0)throw new InvalidOperationException(string.Join("\n",candidate.Validate()));
                        string changed;using(var check=doc.Database.TransactionManager.StartOpenCloseTransaction())changed=Cad.ChangedBackground(doc.Database,check,candidate);
                        if(changed!=null){if(MessageBox.Show("Nền CAD đã thay đổi (#"+changed+"). Bỏ liên kết nền cũ và tiếp tục áp dụng móng?\nChọn Không để hủy và chọn lại nền; hình móng không tự dịch theo nền.","Nền tham chiếu đã đổi",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;candidate.Background.Clear();}
                        // Complete all work in one command transaction; rollback also restores erased output.
                        using(var tx=doc.Database.TransactionManager.StartTransaction())using(var assets=Library.Import(doc.Database,tx,candidate.Bindings)){Cad.Apply(doc.Database,tx,candidate,panel.Baseline.Revision,assets,action=="restore");tx.Commit();}
                        drafts.Remove(doc);panel.Set(candidate);doc.Editor.Regen();panel.Status.Text="Đã áp dụng "+candidate.Footings.Count+" cấu kiện. Save DWG để giữ dữ liệu và liên kết.";
                    }
                }
            }catch(System.Exception ex){panel.Status.Text=(ex is Rainmaker.Library.Reader.LibraryReadException re?re.Code+" · ":"")+ex.Message;doc.Editor.WriteMessage("\nFoundationStrip: "+panel.Status.Text);try{var dir=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FoundationStrip","diagnostics");System.IO.Directory.CreateDirectory(dir);System.IO.File.WriteAllText(System.IO.Path.Combine(dir,"last-error.txt"),DateTime.UtcNow.ToString("o")+"\nAction="+action+"\nRevision="+panel.Baseline.Revision+"\n"+ex);}catch{} }
            finally{busy=false;panel.IsEnabled=true;}
        }
        static void DemandModel(Database db){if(!db.TileMode)throw new InvalidOperationException("Chuyển sang Model trước khi thao tác.");if(db.Insunits!=UnitsValue.Millimeters&&db.Insunits!=UnitsValue.Undefined)throw new InvalidOperationException("Bản đầu dùng tọa độ mm. Chuyển đổi bản vẽ về mm trước khi dùng.");}
        static V Point(Document doc,string prompt){var r=doc.Editor.GetPoint("\n"+prompt+": ");if(r.Status!=PromptStatus.OK)throw new OperationCanceledException("Đã hủy.");var p=r.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem);return new V(p.X,p.Y);}
    }
}
