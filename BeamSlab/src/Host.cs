using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using AICad.Contracts;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using PaletteSet = Autodesk.AutoCAD.Windows.PaletteSet;
using App = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(BeamSlab.Host))]
[assembly: ExtensionApplication(typeof(BeamSlab.Host))]

namespace BeamSlab
{
    public sealed partial class Host : ICadManagedAddin, IExtensionApplication
    {
        static readonly Guid PaletteId = new Guid("bd6733b8-6462-444c-8783-b5f1a92ecef4");
        static readonly Dictionary<Document, Plan> drafts = new Dictionary<Document, Plan>();
        static Action<string> dispatch;
        static Panel panel;
        static PaletteSet palette;
        static Document active;
        static string pending;
        static bool registered, busy;

        public IReadOnlyList<CadRibbonPin> ManagedCommands => new[]
        {
            new CadRibbonPin { Command = "BSOPEN", Label = "Dầm sàn", Icon = "Tường", Description = "Triển khai mặt bằng kết cấu dầm sàn" },
            new CadRibbonPin { Command = "BSACTION", Label = "Thao tác Dầm sàn (không ghim)" }
        };

        public void Initialize() => Observe();
        public void InitializeManaged(Action<string> callback) { dispatch = callback; Observe(); }

        public void Terminate()
        {
            if (registered)
            {
                App.DocumentManager.DocumentActivated -= Activated;
                App.DocumentManager.DocumentToBeDestroyed -= Closed;
            }
            registered = false;
            if(active!=null)active.CommandEnded-=CommandEnded;
            palette?.Dispose();
            palette = null;
            panel = null;
            pending = null;
            drafts.Clear();
            dispatch = null;
        }

        static void Observe()
        {
            if (registered) return;
            registered = true;
            App.DocumentManager.DocumentActivated += Activated;
            App.DocumentManager.DocumentToBeDestroyed += Closed;
        }

        static void Activated(object sender, DocumentCollectionEventArgs e)
        {
            if (panel == null || e.Document == active || busy) return;
            if (active != null && panel.Dirty) drafts[active] = Plan.Copy(panel.Plan);
            Bind(e.Document);
            panel.Run(() => Load(e.Document, null, true));
        }

        static void Closed(object sender, DocumentCollectionEventArgs e)
        {
            drafts.Remove(e.Document);
            if (active == e.Document) Bind(null);
        }

        static void Bind(Document document)
        {
            if(active!=null)active.CommandEnded-=CommandEnded;
            active=document;
            if(active!=null)active.CommandEnded+=CommandEnded;
        }
        static void CommandEnded(object sender,CommandEventArgs e)
        {
            if(busy || panel==null || active==null || pending!=null)return;
            panel.Run(()=>
            {
                if(new[]{"U","UNDO","REDO","MREDO"}.Contains(e.GlobalCommandName) && !panel.Dirty)
                {Load(active,panel.Plan.Id,false);return;}
                using(var tx=active.Database.TransactionManager.StartOpenCloseTransaction())
                    Drawing.SyncLabels(active.Database,tx,panel.Plan);
                panel.Preview.InvalidateVisual();
            });
        }

        [CommandMethod("BSOPEN")]
        public void Open()
        {
            Observe();
            if (palette == null)
            {
                panel = new Panel(Request);
                palette = new PaletteSet("Dầm sàn · BeamSlab", PaletteId)
                {
                    MinimumSize = new System.Drawing.Size(820, 560),
                    Size = new System.Drawing.Size(1380, 900)
                };
                palette.AddVisual("Mặt bằng dầm sàn", panel, true);
                Bind(App.DocumentManager.MdiActiveDocument);
                if (active != null) panel.Run(() => Load(active, null, true));
            }
            palette.Visible = true;
        }

        static void Load(Document doc, string id, bool keepDraft)
        {
            if (doc == null) return;
            using (var tx = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                var plans = Drawing.Load(doc.Database, tx);
                if (keepDraft && drafts.TryGetValue(doc, out var draft))
                {
                    panel.Load(Plan.Copy(draft), plans);
                    panel.Dirty = true;
                }
                else panel.Load(plans.FirstOrDefault(p => p.Id == id) ?? plans.OrderBy(p => p.Name).FirstOrDefault() ?? new Plan(), plans);
            }
        }

        static void Request(string action)
        {
            panel.Run(() =>
            {
                if (pending != null || busy) return;
                if (dispatch == null) throw new InvalidOperationException("Mở Dầm sàn qua CAD Tool Manager.");
                if (Convert.ToInt32(App.GetSystemVariable("CMDACTIVE")) != 0) throw new InvalidOperationException("Kết thúc lệnh CAD đang chạy.");
                pending = action;
                try { dispatch("BSACTION"); }
                catch { pending = null; throw; }
            });
        }

        [CommandMethod("BSACTION")]
        public void Action()
        {
            string action = pending;
            pending = null;
            var doc = App.DocumentManager.MdiActiveDocument;
            if (action == null || doc == null || doc != active || busy || panel == null) return;
            busy = true;
            try { panel.Run(() => Execute(doc, action)); }
            finally { busy = false; }
        }

        static bool ConfirmDraft()
        {
            if(!panel.Dirty)return true;
            var answer=MessageBox.Show("Mặt bằng đang có thay đổi. Có: lưu vào DWG; Không: bỏ thay đổi; Hủy: ở lại.","Dầm sàn",MessageBoxButton.YesNoCancel);
            if(answer==MessageBoxResult.Cancel)return false;
            if(answer==MessageBoxResult.Yes){var doc=App.DocumentManager.MdiActiveDocument;var next=Plan.Copy(panel.Plan);BeamClassification.Consolidate(next);using(doc.LockDocument())using(var tx=doc.Database.TransactionManager.StartTransaction()){Drawing.Save(doc.Database,tx,next);tx.Commit();}panel.Dirty=false;}
            return true;
        }

        static void Execute(Document doc, string action)
        {
            if(action=="axis-names"){AxisNames.Show(panel);return;}
            if(action=="axis-att"){AxisNames.Receive(doc,panel);return;}
            if(action=="detail-frame"||action=="detail-frame-settings")
            {
                var config=Plan.Copy(panel.Plan.DetailSettings.Frame);
                if(action=="detail-frame")
                {
                    var block=doc.Editor.GetEntity("\nChọn block khung trình bày: ");if(block.Status!=PromptStatus.OK)return;
                    var region=doc.Editor.GetEntity("\nChọn RECTANG vùng trình bày nằm trong khung: ");if(region.Status!=PromptStatus.OK)return;
                    config=DetailFrames.Capture(doc.Database,block.ObjectId,region.ObjectId);
                }
                var window=new DetailFrameWindow(panel,config);if(App.ShowModalWindow(window)==true)panel.Edit(p=>p.DetailSettings.Frame=window.Settings);return;
            }
            if(action=="tag-settings")
            {
                var window=new PlanTagWindow(panel);if(App.ShowModalWindow(window)==true)panel.Edit(p=>p.TagSettings=window.Settings);return;
            }
            if(action=="tags")
            {
                if(panel.Dirty)throw new InvalidOperationException("Lưu mặt bằng trước khi xuất block.");
                var next=Plan.Copy(panel.Plan);List<PlanTag> requests;
                using(var tx=doc.Database.TransactionManager.StartOpenCloseTransaction()){Drawing.VerifySources(doc.Database,tx,next);requests=PlanTags.Requests(doc.Database,tx,next,panel.Selection);}
                int count;using(doc.LockDocument())count=PlanTags.Export(doc.Database,next,requests);
                using(doc.LockDocument())using(var tx=doc.Database.TransactionManager.StartTransaction()){Drawing.Save(doc.Database,tx,next);tx.Commit();}
                Load(doc,next.Id,false);doc.Editor.Regen();panel.Status.Text="Đã xuất "+count+" block độc lập; FIELD trong mẫu được giữ.";return;
            }
            if(action=="floors")
            {
                if(!ConfirmDraft())return;Load(doc,panel.Plan.Id,false);
                var window=new FloorWindow(panel);if(App.ShowModalWindow(window)!=true)return;
                using(doc.LockDocument())using(var tx=doc.Database.TransactionManager.StartTransaction()){foreach(var p in window.Plans)Drawing.Save(doc.Database,tx,p);tx.Commit();}
                drafts.Remove(doc);Load(doc,window.SelectedId,false);panel.Status.Text="Đã lưu danh sách mặt bằng trong DWG hiện tại. Lưu DWG để giữ kết quả.";return;
            }
            if (action == "library")
            {
                var settings = CadResources.Settings();
                panel.ShowResources(CadResources.Choices(), settings.Revision, settings.Bindings);
                panel.Status.Text = "Đã đọc lựa chọn tài nguyên.";
                return;
            }
            if(action=="details" || action=="details-update" || action=="details-file")
            {
                if(panel.Dirty)throw new InvalidOperationException("Lưu cập nhật hoặc Áp dụng mặt bằng trước khi xuất chi tiết để giữ liên kết cấu kiện.");
                using(var read=doc.Database.TransactionManager.StartOpenCloseTransaction())Drawing.VerifySources(doc.Database,read,panel.Plan);
                var window=new BeamDetailWindow(panel);
                if(App.ShowModalWindow(window)!=true)return;
                try
                {
                    if(window.Settings.Frame.Enabled)
                    {
                        var layout=new DetailFrameWindow(panel,window.Settings.Frame,window.Jobs,window.Directory);if(App.ShowModalWindow(layout)!=true)return;window.Settings.Frame=layout.Settings;
                    }
                    bool SaveSingleFile()
                    {
                        var save=new Microsoft.Win32.SaveFileDialog{Title="Xuất tất cả chi tiết vào một DWG riêng",Filter="AutoCAD Drawing (*.dwg)|*.dwg",DefaultExt=".dwg",AddExtension=true,OverwritePrompt=true,FileName="Chi-tiet-dam-"+panel.Plan.Name+".dwg"};
                        if(save.ShowDialog()!=true)return false;
                        if(string.Equals(Path.GetFullPath(save.FileName),Path.GetFullPath(doc.Name),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Chọn file khác bản vẽ đang mở.");
                        var path=DetailRunner.SaveSingle(window.Jobs,window.Directory,save.FileName,window.Settings);
                        // A standalone export must not write even plan metadata into the source DWG.
                        panel.Plan.DetailSettings=Plan.Copy(window.Settings);
                        panel.Status.Text="Đã lưu tất cả chi tiết vào: "+path;return true;
                    }
                    if(action=="details-file"){SaveSingleFile();return;}
                    var picked=doc.Editor.GetPoint("\nChọn điểm đặt chi tiết dầm: ");if(picked.Status!=PromptStatus.OK)return;
                    try{using(doc.LockDocument()){if(window.Settings.Frame.Enabled)DetailFrames.Insert(doc.Database,window.Settings.Frame,window.Jobs,window.Directory,picked.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem));else StructuralDetails.Native.BeamDetailPlacement.Insert(doc.Database,window.Jobs,window.Directory,picked.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem),window.Settings.Gap,action=="details-update");}}
                    catch(StructuralDetails.Native.ResourceConflictException ex)
                    {
                        panel.Status.Text=ex.Message;
                        if(System.Windows.MessageBox.Show(ex.Message+"\n\nXuất tất cả vào một DWG riêng, giữ bố cục và FIELD?","Trùng tên tài nguyên CAD",System.Windows.MessageBoxButton.OKCancel)==System.Windows.MessageBoxResult.OK)SaveSingleFile();
                        return;
                    }
                    var next=Plan.Copy(panel.Plan);next.DetailSettings=window.Settings;
                    using(doc.LockDocument())using(var tx=doc.Database.TransactionManager.StartTransaction()){Drawing.Save(doc.Database,tx,next);tx.Commit();}
                    drafts.Remove(doc);Load(doc,next.Id,false);
                    doc.Editor.Regen();panel.Status.Text="Đã xuất "+window.Jobs.Count+" chi tiết, giữ liên kết FIELD. Lưu DWG để giữ kết quả.";
                }
                finally{DetailRunner.Clean(window.RunDirectory);}
                return;
            }
            if (action == "csv") { Export(); return; }
            if (action == "reload" || action == "open" || action == "new")
            {
                if (!ConfirmDraft()) return;
                drafts.Remove(doc);
                if (action == "new")
                {
                    var name = panel.NamePrompt((panel.Saved.Select(p=>p.FloorNumber).DefaultIfEmpty(0).Max()+1).ToString());
                    if (name != null){if(!int.TryParse(name,out int n)||n<1||panel.Saved.Any(p=>p.FloorNumber==n))throw new InvalidOperationException("Nhập số tầng dương, chưa có trong danh sách.");panel.Load(new Plan { Name = "Mặt bằng "+n,FloorNumber=n }, panel.Saved);}
                    return;
                }
                Load(doc, action == "open" ? panel.RequestedPlan : panel.Plan.Id, false);
                return;
            }
            var db = doc.Database;
            if (db.TileMode == false || (db.Insunits != UnitsValue.Millimeters && db.Insunits != UnitsValue.Undefined))
                throw new InvalidOperationException("Mở Model trên DWG dùng mm.");
            if(action=="reconnect" || action=="anchor" || action.StartsWith("reset-") || action=="clear")
            {
                if(action!="clear" && panel.Dirty)throw new InvalidOperationException("Áp dụng hoặc đọc lại bản nháp trước khi khôi phục.");
                var next=Plan.Copy(panel.Plan);
                ObjectId chosen=ObjectId.Null;Point point=new Point();
                if(action=="reconnect")
                {
                    var pick=doc.Editor.GetEntity("\nChọn block mặt bằng gốc đã MOVE: ");
                    if(pick.Status!=PromptStatus.OK)return;chosen=pick.ObjectId;
                }
                if(action=="anchor")
                {
                    var pick=doc.Editor.GetPoint("\nChọn điểm chèn mới: ");
                    if(pick.Status!=PromptStatus.OK)return;point=Drawing.XY(pick.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem));
                }
                if(action=="clear" && MessageBox.Show("Xóa cấu kiện, ô sàn và đầu ra của mặt bằng đang mở để làm lại?","Dầm sàn",
                    MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                using(doc.LockDocument())using(var tx=db.TransactionManager.StartTransaction())
                {
                    if(action=="reconnect")Drawing.Reconnect(db,tx,next,chosen);
                    else if(action=="anchor")Drawing.SetAnchor(db,tx,next,point);
                    else if(action=="clear")Drawing.Clear(db,tx,next);
                    else Drawing.ResetAnnotations(db,tx,next,action!="reset-tables",action!="reset-labels");
                    tx.Commit();
                }
                drafts.Remove(doc);Load(doc,next.Id,false);doc.Editor.Regen();return;
            }
            if (action == "apply" || action == "restore" || action == "save" || action == "rename" || action == "copy" || action == "delete-plan")
            {
                if(action=="apply" || action=="restore")
                {
                    if(panel.ResourceChoicesDirty)throw new InvalidOperationException("Lưu lựa chọn tài nguyên trước khi áp dụng.");
                    var settings=CadResources.Settings();
                    var fingerprint=Newtonsoft.Json.JsonConvert.SerializeObject(settings.Bindings.OrderBy(x=>x.Key).ToArray());
                    if(panel.ResourceRevision>=0 && (settings.Revision!=panel.ResourceRevision || fingerprint!=panel.ResourceFingerprint))
                        throw new InvalidOperationException("Lựa chọn kho đã đổi. Đọc lại Tài nguyên CAD trước khi áp dụng.");
                }
                var next = Plan.Copy(panel.Plan);
                if (action == "rename" || action == "copy")
                {
                    var name = panel.NamePrompt(action == "copy" ? (panel.Saved.Select(p=>p.FloorNumber).DefaultIfEmpty(0).Max()+1).ToString() : next.FloorNumber.ToString());
                    if (name == null) return;
                    if(!int.TryParse(name,out int floor)||floor<1||panel.Saved.Any(p=>(action=="copy"||p.Id!=next.Id)&&p.FloorNumber==floor))throw new InvalidOperationException("Nhập số tầng dương, chưa dùng cho mặt bằng khác.");
                    name="Mặt bằng "+floor;next.FloorNumber=floor;
                    if (panel.Saved.Any(p => p.Id != next.Id && string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase)))
                        throw new InvalidOperationException("Tên mặt bằng đã có.");
                    next.Name = name;
                    if (action == "copy") { next.Id = Plan.NewId(); next.Revision = 0; next.Output = null; next.OutputSignature = null;
                        next.GeometrySignature=null;next.Annotations.Clear(); }
                }
                if (action == "delete-plan")
                {
                    next = panel.Saved.FirstOrDefault(p => p.Id == panel.RequestedPlan) ?? next;
                    if (MessageBox.Show("Xóa mặt bằng và đầu ra của " + next.Name + "?", "Xóa mặt bằng", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                }
                if (action == "restore" && MessageBox.Show("Dựng lại hình mặt bằng từ dữ liệu đang mở?", "Khôi phục", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                using (doc.LockDocument())
                using (var tx = db.TransactionManager.StartTransaction())
                {
                    if (action == "delete-plan") Drawing.Delete(db, tx, next);
                    else if (action == "apply" || action == "restore") Drawing.Apply(db, tx, next, action == "restore");
                    else Drawing.Save(db, tx, next);
                    tx.Commit();
                }
                drafts.Remove(doc);
                Load(doc, next.Id, false);
                doc.Editor.Regen();
                panel.Status.Text = "Đã cập nhật. Lưu DWG để giữ kết quả.";
                return;
            }
            if (action == "move")
            {
                if(panel.Dirty)throw new InvalidOperationException("Áp dụng bản nháp trước khi di chuyển mặt bằng.");
                var a = doc.Editor.GetPoint("\nChọn điểm gốc: ");
                if (a.Status != PromptStatus.OK) return;
                var extras=doc.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nQuét chọn thêm trục/nền hoặc Enter để bỏ qua: "});
                if(extras.Status==PromptStatus.Cancel)return;
                var b = doc.Editor.GetPoint(new PromptPointOptions("\nChọn điểm đích: ") { UseBasePoint = true, BasePoint = a.Value });
                if (b.Status == PromptStatus.OK)
                {
                    var delta = Drawing.XY(b.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem)) - Drawing.XY(a.Value.TransformBy(doc.Editor.CurrentUserCoordinateSystem));
                    var next=Plan.Copy(panel.Plan);
                    using(doc.LockDocument())using(var tx=db.TransactionManager.StartTransaction())
                    {
                        Drawing.Move(db,tx,next,delta,extras.Status==PromptStatus.OK?extras.Value.GetObjectIds():Array.Empty<ObjectId>());
                        tx.Commit();
                    }
                    drafts.Remove(doc);Load(doc,next.Id,false);doc.Editor.Regen();
                    panel.Status.Text = "Đã di chuyển mặt bằng và cập nhật liên kết. Có thể Undo CAD.";
                }
                return;
            }
            if (action == "draw-cad")
            {
                var a = doc.Editor.GetPoint("\nĐiểm đầu dầm: ");
                if (a.Status != PromptStatus.OK) return;
                var b = doc.Editor.GetPoint(new PromptPointOptions("\nĐiểm cuối dầm: ") { UseBasePoint = true, BasePoint = a.Value });
                if (b.Status == PromptStatus.OK) AddInput(new List<Trace> { new Trace { A = World(a.Value), B = World(b.Value) } }, "route");
                return;
            }
            if(action=="wall-layers"){ChooseWallLayers(doc);return;}
            if(action=="column-layers"||action=="column-refresh"||action=="column-add"){ReadColumns(doc,action=="column-refresh",action=="column-add");return;}
            if (action == "grid" || action == "grid-select" || action == "grid-refresh" || action.StartsWith("background"))
            {
                ReadSource(doc, action);
                return;
            }
            var entity = doc.Editor.GetEntity(action == "route" ? "\nChọn Line, ARC hoặc Polyline tuyến dầm: " : "\nChọn Polyline kín: ");
            if (entity.Status != PromptStatus.OK) return;
            using (var tx = db.TransactionManager.StartOpenCloseTransaction())
            {
                var input = tx.GetObject(entity.ObjectId, OpenMode.ForRead) as Entity;
                if (input == null || (action != "route" && (!(input is Polyline poly) || !poly.Closed)))
                    throw new InvalidOperationException("Cần chọn polyline kín.");
                var route = Drawing.Curves(input, Matrix3d.Identity);
                if (route.Count == 0) throw new InvalidOperationException("Chọn Line, ARC hoặc polyline 2D.");
                AddInput(route, action);
            }

            Point World(Point3d p)
            {
                var value = p.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                if (Math.Abs(value.Z) > .001) throw new InvalidOperationException("Điểm dầm phải nằm trên WCS XY.");
                return Drawing.XY(value);
            }
        }

        static void Localize(IEnumerable<Trace> curves, Point origin)
        {
            var shift = origin - new Point();
            foreach (var curve in curves) { curve.A -= shift; curve.B -= shift; }
        }

        static void AddInput(List<Trace> curves, string action)
        {
            Prime(curves[0].A);
            Localize(curves, panel.Plan.Origin);
            if (action == "route") panel.AddBeam(curves);
            else panel.AddBorder(curves, action == "opening");
            panel.Preview.Fit();
        }

        static void Prime(Point origin)
        {
            if (panel.Plan.Columns.Count==0&&panel.Plan.Axes.Count == 0 && panel.Plan.Background.Count == 0 && panel.Plan.Beams.Count == 0 &&
                panel.Plan.Borders.Count == 0 && panel.Plan.Openings.Count == 0 && panel.Plan.Output == null &&
                panel.Plan.Origin == new Point())
                panel.Edit(p => { p.Origin = origin; p.Placement = origin; });
        }

        static void ReadSource(Document doc, string action)
        {
            var db = doc.Database;
            ObjectId[] ids;
            string managed=action=="grid-refresh"?panel.Plan.ManagedGridId:null;
            if(action=="background-refresh")
            {
                ids=panel.Plan.BackgroundSources.Select(h=>Drawing.Resolve(db,h)).Where(id=>!id.IsNull).ToArray();
            }
            else if (action == "grid-refresh")
            {
                ids = managed!=null?Array.Empty<ObjectId>():panel.Plan.AxisSources.Select(h => Drawing.Resolve(db, h)).Where(id => !id.IsNull).ToArray();
                if (managed==null && ids.Length != panel.Plan.AxisSources.Count) throw new InvalidOperationException("Nguồn trục bị thiếu. Quét nhận lại.");
            }
            else if (action == "grid-select")
            {
                var picked = doc.Editor.GetEntity("\nChọn block lưới trục: ");
                if (picked.Status != PromptStatus.OK) return;
                ids = new[] { picked.ObjectId };
                using(var tx=db.TransactionManager.StartOpenCloseTransaction())
                    managed=Drawing.GridId((Entity)tx.GetObject(picked.ObjectId,OpenMode.ForRead),tx);
            }
            else
            {
                var picked = doc.Editor.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nQuét đường hoặc block CAD: " });
                if (picked.Status != PromptStatus.OK) return;
                ids = picked.Value.GetObjectIds();
            }
            int already=0;
            if(action=="background-add")
            {
                already=ids.Count(id=>panel.Plan.BackgroundSources.Contains(id.Handle.ToString()));
                ids=ids.Where(id=>!panel.Plan.BackgroundSources.Contains(id.Handle.ToString())).Distinct().ToArray();
                if(ids.Length==0){panel.Status.Text="Đã có "+already+" đối tượng nền; không thêm trùng.";return;}
            }
            if(managed!=null)
            {
                var next=Plan.Copy(panel.Plan);
                using(var tx=db.TransactionManager.StartOpenCloseTransaction())Drawing.ReadManaged(db,tx,next,managed);
                Prime(PlanAutomation.GridOrigin(next.Axes));
                Localize(next.Axes,panel.Plan.Origin);
                var warnings=new List<string>();var edits=new Dictionary<string,string>(panel.Plan.AxisNameOverrides);next.AxisNames=AxisNames.Resolve(panel,next.Axes,next.AxisNames,edits,warnings);
                panel.Edit(p=>{p.AxisNameOverrides=edits;p.AxisWarnings=warnings;p.Axes=next.Axes;p.AxisSources=next.AxisSources;p.AxisNames=next.AxisNames;p.AxisLayers=next.AxisLayers;
                    p.SourceSignatures=next.SourceSignatures;p.ManagedGridId=next.ManagedGridId;p.ManagedGridSignature=next.ManagedGridSignature;p.Anchor=PlanAutomation.GridOrigin(p.Axes);AxisNames.UpdateBeamLabels(p);});
                panel.Preview.Fit();return;
            }
            var curves = new List<(string Layer, Trace Curve)>();
            var heads=new List<Tuple<Point,string>>();
            var signatures=new Dictionary<string,string>();
            using (var tx = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                    if (tx.GetObject(id, OpenMode.ForRead) is Entity element)
                    {
                        Drawing.ReadNested(element, tx, Matrix3d.Identity, null, curves);
                        Drawing.ReadHeads(element,tx,Matrix3d.Identity,heads);
                        signatures[element.Handle.ToString()]=Drawing.SourceSignature(element,tx);
                    }
            }
            if (curves.Count == 0 && action!="background-refresh") throw new InvalidOperationException("Không có nét CAD phù hợp.");
            bool background = action.StartsWith("background");
            var selected = background ? curves.Select(c => c.Curve).ToList() :
                action=="grid-refresh" && panel.Plan.AxisLayers.Count>0
                ? curves.Where(c=>panel.Plan.AxisLayers.Contains(c.Layer) && !c.Curve.IsArc).Select(c=>c.Curve).ToList():PickAxes(curves);
            if (selected == null) return;
            var layers=curves.Where(c=>selected.Contains(c.Curve)).Select(c=>c.Layer).Distinct().ToList();
            if(!background)
            {
                Plan.WorldGrid(selected);
                selected=AxisScope.Segments(selected);
            }
            var axisWarnings=new List<string>();
            var names=background?new List<string>():selected.Select(axis=>
            {
                var labels=heads.Where(h=>Math.Abs(Vector.CrossProduct(h.Item1-axis.A,axis.B-axis.A))/
                    (axis.B-axis.A).Length<.01).Select(h=>h.Item2).Distinct().ToArray();
                if(labels.Length>1){axisWarnings.Add("Trục có hai đầu khác tên: "+string.Join(", ",labels)+". Sửa trong Quản lý trục.");return null;}
                if(labels.Length>0)return labels[0];
                var origin=panel.Plan.Origin-new Point();
                var local=axis.A-origin;
                var prior=panel.Plan.Axes.FindIndex(a=>!a.IsArc &&
                    Math.Abs(Vector.CrossProduct(local-a.A,a.B-a.A))/Math.Max(.001,(a.B-a.A).Length)<.01);
                return prior>=0 && prior<panel.Plan.AxisNames.Count?panel.Plan.AxisNames[prior]:null;
            }).ToList();
            if (!background) Plan.WorldGrid(selected);
            if(selected.Count>0)Prime(background?selected[0].A:PlanAutomation.GridOrigin(selected));
            Localize(selected, panel.Plan.Origin);
            var manualNames=new Dictionary<string,string>(panel.Plan.AxisNameOverrides);
            var issueKeys=background?new List<string>():selected.Where((a,i)=>string.IsNullOrWhiteSpace(names[i])&&!manualNames.ContainsKey(AxisScope.Key(a))).Select(AxisScope.Key).ToList();
            if(!background)names=AxisNames.Resolve(panel,selected,names,manualNames,axisWarnings);
            panel.Edit(p =>
            {
                var previous=background?p.BackgroundSources:p.AxisSources;
                var retained=background?p.AxisSources:p.BackgroundSources;
                foreach(var handle in previous.Where(h=>action!="background-add" && !retained.Contains(h)&&!p.ColumnSources.Contains(h)))p.SourceSignatures.Remove(handle);
                if (background) {
                    if(action=="background-add"){p.Background.AddRange(selected);p.BackgroundSources.AddRange(ids.Select(id=>id.Handle.ToString()));}
                    else {p.Background=selected;p.BackgroundSources=ids.Select(id=>id.Handle.ToString()).ToList();}
                    var walls=curves.Where(t=>p.WallLayers.Contains(t.Layer)).Select(t=>Plan.Copy(t.Curve)).ToList();Localize(walls,p.Origin);
                    if(action=="background-add")p.WallLines.AddRange(walls);else p.WallLines=walls;
                }
                else { p.Axes = selected; p.AxisSources = ids.Select(id => id.Handle.ToString()).ToList();
                    p.AxisLayers=layers;p.AxisNames=names;p.AxisNameOverrides=manualNames;p.AxisWarnings=axisWarnings;p.AxisIssueKeys=issueKeys;p.ManagedGridId=null;p.ManagedGridSignature=null;p.Anchor=PlanAutomation.GridOrigin(p.Axes);AxisNames.UpdateBeamLabels(p); }
                foreach(var entry in signatures)p.SourceSignatures[entry.Key]=entry.Value;
            });
            panel.Preview.Fit();
            if(background)panel.Status.Text="Đã nhận "+ids.Length+" đối tượng nền; đã có "+already+" đối tượng. Cấu kiện giữ nguyên.";
        }

        static List<Trace> PickAxes(List<(string Layer, Trace Curve)> curves)
        {
            var layers = curves.Where(x => !x.Curve.IsArc).GroupBy(x => x.Layer).OrderBy(x => x.Key).ToList();
            if (layers.Count <= 1) return layers.SelectMany(x => x.Select(y => y.Curve)).ToList();
            var form = new StackPanel { Margin = new Thickness(12) };
            var picks = layers.Select(l => new CheckBox { Content = l.Key, IsChecked = l.Key.IndexOf("truc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                l.Key.IndexOf("axis", StringComparison.OrdinalIgnoreCase) >= 0, Margin = new Thickness(2) }).ToList();
            foreach (var pick in picks) form.Children.Add(pick);
            var dialog = new Window { Title = "Chọn layer tim trục", Width = 380, MaxHeight = 650, SizeToContent = SizeToContent.Height,
                Resources = panel.Resources, Content = new ScrollViewer { Content = form } };
            dialog.SetResourceReference(Window.BackgroundProperty, "ToolBackground");
            dialog.SetResourceReference(Window.ForegroundProperty, "ToolText");
            var accept = new Button { Content = "Nhận trục", Margin = new Thickness(2, 8, 2, 2) };
            var report=new TextBlock{TextWrapping=TextWrapping.Wrap};
            var test=new Button{Content="Kiểm tra nhận trục",Margin=new Thickness(2,8,2,2)};
            test.Click+=(s,e)=>
            {
                try
                {
                    var selected=layers.Where((l,i)=>picks[i].IsChecked==true).SelectMany(l=>l.Select(x=>x.Curve)).ToArray();
                    Plan.WorldGrid(selected);
                    report.Text="Đã nhận hợp lệ "+selected.Length+" đoạn tim trục.";
                }
                catch(System.Exception ex){report.Text=ex.Message;}
            };
            form.Children.Add(test);form.Children.Add(report);
            accept.Click += (s, e) => { if (picks.Any(c => c.IsChecked == true)) dialog.DialogResult = true; };
            form.Children.Add(accept);
            return App.ShowModalWindow(dialog) == true
                ? layers.Where((l, i) => picks[i].IsChecked == true).SelectMany(l => l.Select(x => x.Curve)).ToList() : null;
        }

        static void Export()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "Bảng CSV (*.csv)|*.csv", FileName = "Thong ke dam san.csv", OverwritePrompt = true };
            if (dialog.ShowDialog() != true) return;
            string Cell(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
            var output = new[] { "Mã,Loại dầm,Loại,Vị trí,Tiết diện,L (m) / S (m²),Cốt (mm),Trạng thái" }
                .Concat(panel.Rows().Select(r => string.Join(",", new[] { r.Code,r.BeamRole,r.Type,r.Axis,r.Section,r.Size,r.Top,r.State }.Select(Cell))));
            File.WriteAllLines(dialog.FileName, output, new UTF8Encoding(true));
            panel.Status.Text = "Đã xuất bảng " + dialog.FileName;
        }
    }
}
