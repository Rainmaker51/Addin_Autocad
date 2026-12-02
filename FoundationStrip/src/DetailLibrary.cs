using System;
using System.Collections.Generic;
using System.Linq;
using StructuralDetails.Protocol;
namespace FoundationStrip
{
    internal static class DetailLibrary
    {
        internal static Match Find(DetailSettings s,Footing f,DetailOverride row=null)
        {

            ValidateGeometry(f);var store=Open(s);
            try{var snapshot=store.Read();RefreshPin(snapshot,row);var hit=store.Select(snapshot,Query(f,row,s));ValidateRecipe(f,hit);return hit;}
            catch(NoCompatibleTemplateException){throw new InvalidOperationException(f.Code+": kho chưa có mẫu kích thước hoặc mẫu gốc tự kéo tương thích.");}
        }
        internal static void RefreshPin(Catalog snapshot,DetailOverride row){if(row==null||string.IsNullOrEmpty(row.LibraryTemplateId))return;var latest=snapshot.Items.Where(t=>t.Id==row.LibraryTemplateId).OrderByDescending(t=>t.Revision).FirstOrDefault();if(latest==null||latest.Retired){row.LibraryTemplateId=null;row.LibraryRevision=null;}else if(row.LibraryRevision.HasValue&&row.LibraryRevision<latest.Revision&&latest.Recipe.GeometryRevision>=3)row.LibraryRevision=null;}
        internal static void ValidateGeometry(Footing f)
        {
            var s=f.Section;var error=s.Validate();if(error!=null)throw new InvalidOperationException(f.Code+": "+error);
            if(!f.PadOnly)return;f.Pad.Validate(f.Width,f.Length);
            if(f.Width<f.Pad.X+80||f.Length<f.Pad.Y+80||s.Lean<=0)throw new InvalidOperationException(f.Code+": mẫu móng đơn cần B/L lớn hơn kích thước cột ít nhất 80 mm và lót > 0.");
            if(s.Sloped&&(s.Height<=s.Root||s.Root<=s.Edge))throw new InvalidOperationException(f.Code+": móng vát cần H > dày chân > dày mép. Hiện tại H="+s.Height+", chân="+s.Root+", mép="+s.Edge+" mm.");
        }
        static void ValidateRecipe(Footing f,Match match){if(match.Template.Recipe.GeometryRevision<2)throw new InvalidOperationException(f.Code+": mẫu trước bản sửa hatch/thép/tên tài nguyên. Chọn lại phiên bản mẫu mới trong kho trước khi xuất.");}
        internal static void RequireLegacy(DetailSettings s,Footing f)
        {
            var error=DetailData.Unsupported(f);if(error!=null)throw new InvalidOperationException(f.Code+": "+error);
            if(!System.IO.File.Exists(s.TemplateFile))throw new InvalidOperationException(f.Code+": chưa có mẫu trong kho. Chọn DWG dự phòng trong Thiết lập nguồn mẫu.");
        }
        internal static Store Open(DetailSettings s)
        {
            var store=new Store(s.DetailLibraryRoot);var c=store.Read();
            if(!string.IsNullOrEmpty(s.DetailLibraryId)&&s.DetailLibraryId!=c.LibraryId)throw new InvalidOperationException("Thư mục đang trỏ sang kho khác. Chọn lại kho để xác nhận liên kết.");
            return store;
        }
        internal static Query Query(Footing f,DetailOverride row=null,DetailSettings settings=null)=>new Query{Parameters=f.PadOnly?new Dictionary<string,double>{{"YARD0",row?.YardToZero??settings?.YardToZero??450},{"YARDB",row?.YardToBeam??settings?.YardToBeam??450},{"LEVEL",DetailData.PlanTop(settings??new DetailSettings(),f)},{"D",f.Section.Lean},{"OH",f.Section.Overhang},{"T",f.Section.Edge},{"R",f.Section.Root}}:null,Category=f.Group,Family=f.PadOnly?(f.Section.Sloped?"pad-sloped":"pad-flat"):f.Brick==null?null:"brick"+f.Brick.Template,Form=f.PadOnly?f.Pad.Position:f.Section.Side==0?"center":"edge",B=f.BeamOnly?f.Section.Beam:f.Width,H=f.Section.Height,BD=f.PadOnly?0:f.Section.Beam,L=f.Length,CX=f.PadOnly?f.Pad.X:0,CY=f.PadOnly?f.Pad.Y:0,TemplateId=row?.LibraryTemplateId,Revision=row?.LibraryRevision};
        internal static void Prepare(Project project,DetailSettings settings,List<DetailJob> jobs)
        {
            var store=Open(settings);var snapshot=store.Read();settings.DetailLibraryId=snapshot.LibraryId;
            foreach(var j in jobs){var f=project.Footings.Single(x=>x.Id==j.FootingId);ValidateGeometry(f);DetailOverride row=null;settings.Overrides?.TryGetValue(f.Id,out row);
                Match match;
                try{RefreshPin(snapshot,row);match=store.Select(snapshot,Query(f,row,settings));}
                catch(NoCompatibleTemplateException){throw new InvalidOperationException(j.Code+": chưa có mẫu kho tương thích.");}
                var t=match.Template;
                double sampleSpacing;if(row?.Spacing==null){if(!t.Source.TryGetValue("A",out sampleSpacing)||sampleSpacing<=0)throw new InvalidOperationException(j.Code+": mẫu chưa khai báo bước thép A > 0.");j.Spacing=sampleSpacing;}
                ValidateRecipe(f,match);
                foreach(var member in j.FootingIds){DetailOverride other=null;settings.Overrides?.TryGetValue(member,out other);RefreshPin(snapshot,other);var resolved=store.Select(snapshot,Query(project.Footings.Single(x=>x.Id==member),other,settings));if(resolved.Template.Id!=t.Id||resolved.Template.Revision!=t.Revision)throw new InvalidOperationException(j.Code+": các tuyến cùng mã phải dùng cùng mẫu và phiên bản.");}var p=new Dictionary<string,double>(t.Source){["B"]=j.Width,["BD"]=f.Section.Beam,["H"]=j.Height,["T"]=j.Edge,["R"]=j.Root,["D"]=j.Lean,["OH"]=j.Overhang,["OL"]=j.Side==0?j.Overhang:0,["OR"]=j.Overhang,["L"]=j.Length,["DK"]=j.MainDiameter,["A"]=j.Spacing,["Q"]=j.Quantity,["LEVEL"]=j.TopLevel,["YARD0"]=j.YardToZero,["YARDB"]=j.YardToBeam};
                if(j.Pad!=null){p["PADSTART"]=f.Pad.Position=="corner"&&f.Pad.SideY<0?f.LeanEnd:f.LeanStart;p["PADEND"]=f.LeanEnd;p["CX"]=j.Pad.X;p["CY"]=j.Pad.Y;p["SLOPED"]=j.Sloped?1:0;p["L"]=f.Length;}
                if(j.Steel!=null&&!string.IsNullOrEmpty(row?.SteelProfileId)){p["TOPCOUNT"]=j.Steel.TopCount;p["BOTTOMCOUNT"]=j.Steel.BottomCount;p["STIRRUP"]=j.Steel.StirrupDiameter;p["BASE"]=j.Steel.BaseDiameter;}
                double templateDiameter=t.MainSteelDiameter();
                if(row?.MainDiameter==null){j.MainDiameter=templateDiameter;p["DK"]=j.MainDiameter;}
                // A canonical eccentric detail is used for either plan side; no mirror.
                var workerTemplate=StructuralDetails.Protocol.Json.Copy(t);workerTemplate.Preview.Clear();var job=new Job{Name=j.Name,Code=j.Code,Asset=store.InRoot(t.Asset),AssetHash=t.AssetHash,Template=workerTemplate,Values=p,ShowNote=true};
                if(j.Brick!=null)job.Masonry=new MasonryProfile{Template=j.Brick.Template,BeamHeight=j.Brick.BeamHeight,Courses=j.Brick.Courses.Select(c=>new MasonryCourse{Width=c.Width,Height=c.Height}).ToList()};
                j.LibraryJobJson=StructuralDetails.Protocol.Json.Write(job);
                foreach(var id in j.FootingIds){DetailOverride saved=null;settings.Overrides.TryGetValue(id,out saved);if(saved==null)settings.Overrides[id]=saved=new DetailOverride();saved.LibraryTemplateId=t.Id;saved.LibraryRevision=t.Revision;}
            }
        }
    }
}
