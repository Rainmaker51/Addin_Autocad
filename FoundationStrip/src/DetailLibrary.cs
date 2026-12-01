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
            if(!s.UseDetailLibrary){RequireLegacy(s,f);return null;}
            var store=Open(s);
            try{var hit=store.Select(store.Read(),Query(f,row));ValidateRecipe(f,hit);return hit;}
            catch(NoCompatibleTemplateException){if(!s.AllowDwgFallback||!string.IsNullOrEmpty(row?.LibraryTemplateId))throw;RequireLegacy(s,f);return null;}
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
        internal static Query Query(Footing f,DetailOverride row=null)=>new Query{Category=f.Group,Form=f.Section.Side==0?"center":"edge",B=f.BeamOnly?f.Section.Beam:f.Width,H=f.Section.Height,BD=f.Section.Beam,TemplateId=row?.LibraryTemplateId,Revision=row?.LibraryRevision};
        internal static void Prepare(Project project,DetailSettings settings,List<DetailJob> jobs)
        {
            var store=Open(settings);var snapshot=store.Read();settings.DetailLibraryId=snapshot.LibraryId;
            foreach(var j in jobs){var f=project.Footings.Single(x=>x.Id==j.FootingId);DetailOverride row=null;settings.Overrides?.TryGetValue(f.Id,out row);
                Match match;
                try{match=store.Select(snapshot,Query(f,row));}
                catch(NoCompatibleTemplateException){if(!settings.AllowDwgFallback||!string.IsNullOrEmpty(row?.LibraryTemplateId))throw new InvalidOperationException(j.Code+": chưa có mẫu kho tương thích.");RequireLegacy(settings,f);j.LibraryJobJson=null;continue;}
                var t=match.Template;
                ValidateRecipe(f,match);
                foreach(var member in j.FootingIds){DetailOverride other=null;settings.Overrides?.TryGetValue(member,out other);var resolved=store.Select(snapshot,Query(project.Footings.Single(x=>x.Id==member),other));if(resolved.Template.Id!=t.Id||resolved.Template.Revision!=t.Revision)throw new InvalidOperationException(j.Code+": các tuyến cùng mã phải dùng cùng mẫu và phiên bản.");}var p=new Dictionary<string,double>(t.Source){["B"]=j.Width,["BD"]=f.Section.Beam,["H"]=j.Height,["T"]=j.Edge,["R"]=j.Root,["D"]=j.Lean,["OH"]=j.Overhang,["OL"]=j.Side==0?j.Overhang:0,["OR"]=j.Overhang,["L"]=j.Length,["DK"]=j.MainDiameter,["A"]=j.Spacing,["Q"]=j.Quantity,["LEVEL"]=j.TopLevel,["YARD0"]=j.YardToZero,["YARDB"]=j.YardToBeam};
                if(j.Steel!=null){p["TOPCOUNT"]=j.Steel.TopCount;p["BOTTOMCOUNT"]=j.Steel.BottomCount;p["STIRRUP"]=j.Steel.StirrupDiameter;p["BASE"]=j.Steel.BaseDiameter;}
                if(row?.MainDiameter==null&&string.IsNullOrEmpty(row?.SteelProfileId)){j.MainDiameter=t.Source["DK"];p["DK"]=j.MainDiameter;}
                // A canonical eccentric detail is used for either plan side; no mirror.
                var job=new Job{Name=j.Name,Code=j.Code,Asset=store.InRoot(t.Asset),AssetHash=t.AssetHash,Template=t,Values=p,ShowNote=j.ShowPileNote};
                j.LibraryJobJson=StructuralDetails.Protocol.Json.Write(job);
                foreach(var id in j.FootingIds){DetailOverride saved=null;settings.Overrides.TryGetValue(id,out saved);if(saved==null)settings.Overrides[id]=saved=new DetailOverride();saved.LibraryTemplateId=t.Id;saved.LibraryRevision=t.Revision;}
            }
        }
    }
}
