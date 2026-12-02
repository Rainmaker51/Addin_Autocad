using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
namespace FoundationStrip
{
    internal static partial class Cad
    {
        internal static Project ResetAnnotations(Database db,Transaction tx,int expected,string group,Library.Resolved assets)
        {
            var p=Load(db,tx);if(p.Revision!=expected)throw new InvalidOperationException("Đọc lại DWG trước khi khôi phục ghi chú.");VerifyBlock(db,tx,p);
            var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);var used=new HashSet<string>();
            Func<V,Point3d> point=v=>new Point3d(v.X+p.Origin.X,v.Y+p.Origin.Y,0);
            Action<Entity,string,string> put=(fresh,role,id)=>{
                var old=p.Outputs.FirstOrDefault(o=>o.Role==role&&o.FootingId==id&&!used.Contains(o.Handle));var existing=old==null?null:Resolve(db,tx,old.Handle);
                if(existing!=null&&existing.GetType()!=fresh.GetType())throw new InvalidOperationException("Đối tượng liên kết đã đổi loại #"+old.Handle+". Chọn lại liên kết trước khi khôi phục.");
                if(existing!=null){existing.UpgradeOpen();if(existing is DBText a&&fresh is DBText b)a.Position=b.Position;else if(existing is Table t&&fresh is Table n)t.Position=n.Position;else if(existing is AlignedDimension d&&fresh is AlignedDimension nd){d.XLine1Point=nd.XLine1Point;d.XLine2Point=nd.XLine2Point;d.DimLinePoint=nd.DimLinePoint;d.UsingDefaultTextPosition=true;d.RecomputeDimensionBlock(true);}fresh.Dispose();used.Add(old.Handle);}
                else{fresh.SetDatabaseDefaults(db);fresh.LayerId=assets.Ids[role=="dimension"?"dimension":"annotation"];if(fresh is DBText text)text.TextStyleId=assets.Ids["text"];model.AppendEntity(fresh);tx.AddNewlyCreatedDBObject(fresh,true);if(fresh is AlignedDimension dim){dim.Dimscale=p.Scale;dim.RecomputeDimensionBlock(true);}if(old!=null)p.Outputs.Remove(old);var output=new OutputRef{Handle=fresh.Handle.ToString(),Role=role,FootingId=id};p.Outputs.Add(output);used.Add(output.Handle);}
            };
            if(group=="labels"||group=="all-annotations")foreach(var f in p.Footings.Where(f=>p.IsRepresentative(f))){f.LabelOffset=new V(0,f.Width/2+150);if(p.ShowLabel)put(new DBText{Position=point((f.A+f.B)*.5+f.Offset(f.LabelOffset)),TextString=f.DisplayLabel,Height=2.5*p.Scale,TextStyleId=assets.Ids["text"]},"annotation",f.Id);}
            if(group=="labels"||group=="all-annotations")foreach(var repeat in p.RepeatLabels){var f=p.Footings.FirstOrDefault(v=>v.Id==repeat.FootingId);if(f==null||!p.ShowLabel)continue;repeat.Offset=repeat.DefaultOffset;put(new DBText{Position=point((f.A+f.B)*.5+f.Offset(repeat.Offset)),TextString=f.DisplayLabel,Height=2.5*p.Scale,TextStyleId=assets.Ids["text"]},"annotation-repeat",repeat.Id);}
            if(group=="tables"||group=="all-annotations")WriteTables(db,tx,p,assets,put,point);
            foreach(var o in p.Outputs.Where(o=>used.Contains(o.Handle))){var e=Resolve(db,tx,o.Handle);if(e!=null)RefreshSignature(o,e,tx);}p.Revision++;Save(db,tx,p);PlanStore.Sync(db,tx,p);return p;
        }
    }
}
