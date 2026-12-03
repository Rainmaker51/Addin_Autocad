using System;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using StructuralDetails.Protocol;
using StructuralDetails.Native;
using App=Autodesk.AutoCAD.ApplicationServices.Core.Application;
namespace StructuralDetails
{
    public sealed partial class Host
    {
        static void AnnotationAction(Document doc,string action)
        {
            if(panel.AnnotationWindow!=null)panel.AnnotationWindow.IsEnabled=false;
            try{
                var store=panel.AnnotationStore;var old=panel.SelectedAnnotation;
                if(action=="note-open"){if(old==null)throw new InvalidOperationException("Chọn mẫu nhãn.");var t=store.Resolve(old.Id);var file=NewWork("annotation.dwg");File.Copy(store.InRoot(t.Asset),file);App.DocumentManager.Open(file,false);panel.Status.Text="Đã mở bản sao làm việc của mẫu nhãn; gói trong kho giữ nguyên.";return;}
                if(doc==null)throw new InvalidOperationException("Mở DWG soạn mẫu nhãn.");if(action=="note-update"&&old==null)throw new InvalidOperationException("Chọn mẫu cần cập nhật.");
                var group=action=="note-update"?old.Group:(string)panel.AnnotationGroup.SelectedValue;var name=panel.AnnotationName.Text.Trim();var expected=panel.AnnotationSnapshot.Revision;
                using(doc.LockDocument()){
                    var pick=doc.Editor.GetEntity((group=="slab"?"\nChọn block ký hiệu sàn có ATT CAO_DO, C_DAY_SAN: ":"\nChọn block nhãn có ATT TCK, TD, CD: "));if(pick.Status!=PromptStatus.OK)return;
                    var leaderOptions=new PromptEntityOptions("\nChọn Line/Polyline nét chỉ nguồn hoặc Enter dùng nét trong block: "){AllowNone=true};var leader=doc.Editor.GetEntity(leaderOptions);if(leader.Status==PromptStatus.Cancel)return;
                    var file=NewWork("annotation.dwg");var spec=AnnotationCad.Capture(doc.Database,pick.ObjectId,file,group,name,leader.Status==PromptStatus.OK?(Autodesk.AutoCAD.DatabaseServices.ObjectId?)leader.ObjectId:null);
                    if(old!=null&&action=="note-update"){if(spec.BlockName!=old.BlockName)throw new InvalidOperationException("Cập nhật phải giữ tên block mẫu "+old.BlockName+".");spec.Id=old.Id;}
                    var saved=store.Publish(new[]{Tuple.Create(spec,file)},expected)[0];panel.ReloadAnnotations();panel.Status.Text="Đã lưu nhãn "+saved.Code+" · r"+saved.Revision+". Tên block: "+saved.BlockName;
                }
            }finally{if(panel.AnnotationWindow!=null)panel.AnnotationWindow.IsEnabled=true;}
        }
    }
}
