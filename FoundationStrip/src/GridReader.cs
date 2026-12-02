using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Newtonsoft.Json.Linq;

namespace FoundationStrip
{
    // Read-only adapter for the versioned Axis NOD format. It never rewrites Axis entities or records.
    internal static class GridReader
    {
        static string Text(Xrecord record){using(var data=record.Data)return string.Concat(data.AsArray().Select(v=>v.Value as string));}
        internal static string FindManagedId(Entity entity,Transaction tx)
        {
            if(entity.ExtensionDictionary.IsNull)return null;var dictionary=(DBDictionary)tx.GetObject(entity.ExtensionDictionary,OpenMode.ForRead);
            return dictionary.Contains("QA_AXIS_GRID")?Text((Xrecord)tx.GetObject(dictionary.GetAt("QA_AXIS_GRID"),OpenMode.ForRead)):null;
        }
        internal static AxisPlan Managed(Database db,Transaction tx,string id)
        {
            var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForRead);
            if(!nod.Contains("QA_AXIS_GRIDS"))throw new InvalidOperationException("DWG không có lưới Axis được quản lý.");
            var grids=(DBDictionary)tx.GetObject(nod.GetAt("QA_AXIS_GRIDS"),OpenMode.ForRead);if(!grids.Contains(id))throw new InvalidOperationException("Lưới Axis đã bị xóa quản lý. Quét nhận lại trục.");
            string raw=Text((Xrecord)tx.GetObject(grids.GetAt(id),OpenMode.ForRead));var data=JObject.Parse(raw);int schema=(int?)data["SchemaVersion"]??0;if(schema!=1&&schema!=2)throw new InvalidOperationException("Chưa hỗ trợ schema lưới Axis này.");
            var p=data["Parameters"];if(p==null)throw new InvalidOperationException("Thiếu thông số lưới Axis.");
            var result=new AxisPlan{ManagedId=id,Revision=(int?)data["Revision"]??0,Name=(string)data["Name"]};using(var sha=SHA256.Create())result.SourceHash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(raw))).Replace("-","");
            double x=(double?)data["X"]??0,y=(double?)data["Y"]??0;var origin=new V(x,y);
            var xb=((JArray)p["XBays"]).Values<double>().ToArray();var yb=((JArray)p["YBays"]).Values<double>().ToArray();
            var xs=new List<double>{x};foreach(var b in xb)xs.Add(xs.Last()+b);var ys=new List<double>{y};foreach(var b in yb)ys.Add(ys.Last()+b);
            var xl=((JArray)p["XLabels"]).Values<string>().ToArray();var yl=((JArray)p["YLabels"]).Values<string>().ToArray();
            if(xs.Count!=xl.Length||ys.Count!=yl.Length||xs.Count<2||ys.Count<2||xs.Count>50||ys.Count>50)throw new InvalidOperationException("Thông số số trục/nhịp không khớp.");
            for(int family=0;family<2;family++){
                bool vertical=family==0;var labels=vertical?xl:yl;var ids=data[vertical?"XAxisIds":"YAxisIds"] as JArray;var topology=p["Topology"]?[vertical?"Vertical":"Horizontal"] as JArray;
                for(int i=0;i<labels.Length;i++){
                    V a,b;if(topology!=null&&topology.Count==labels.Length){var t=topology[i];a=origin+new V((double)t["X1"],(double)t["Y1"]);b=origin+new V((double)t["X2"],(double)t["Y2"]);}else if(vertical){a=new V(xs[i],ys.First());b=new V(xs[i],ys.Last());}else{a=new V(xs.First(),ys[i]);b=new V(xs.Last(),ys[i]);}
                    if((b-a).Length<1)throw new InvalidOperationException("Tuyến trục không hợp lệ.");result.Axes.Add(new GridAxis{Key=(vertical?"X":"Y")+(ids!=null&&ids.Count>i?(string)ids[i]:i.ToString()),Label=labels[i],A=a,B=b,Vertical=vertical});
                }
            }
            foreach(var member in (data["Members"] as JObject)?.Properties()??Enumerable.Empty<JProperty>()){
                var entity=Cad.Resolve(db,tx,member.Name);if(!(entity is Line)&&!(entity is Polyline))continue;
                // Match the actual axis lines rather than collecting wall/column outlines in the same grid.
                var lines=Cad.Lines(entity,tx);foreach(var line in lines)if(result.Axes.Any(axis=>OnLine(line.A,axis)&&OnLine(line.B,axis)))result.Sources.Add(line);
            }
            if(result.Axes.Any(axis=>!result.Sources.Any(line=>OnLine(line.A,axis)&&OnLine(line.B,axis))))throw new InvalidOperationException("Hình trục đã khác thông số Axis hoặc bị xóa. Cập nhật tại Axis hoặc Quét nhận trục từ hình CAD hiện hành.");
            foreach(var axis in result.Axes){
                var originAxis=axis.A;var direction=(axis.B-axis.A).Unit();double length=(axis.B-axis.A).Length;
                var ranges=result.Sources.Where(l=>OnLine(l.A,axis)&&OnLine(l.B,axis)).Select(l=>new[]{(l.A-originAxis).Dot(direction),(l.B-originAxis).Dot(direction)}).Select(v=>new[]{Math.Max(0,v.Min()),Math.Min(length,v.Max())}).Where(v=>v[1]>v[0]+0.01).OrderBy(v=>v[0]).ToArray();
                if(ranges.Length==0)throw new InvalidOperationException("Không có đoạn trục thực trong phạm vi lưới Axis.");double reached=ranges[0][1];foreach(var range in ranges.Skip(1)){if(range[0]>reached+0.01)throw new InvalidOperationException("Trục nguồn có đoạn bị hở. Không tự nối qua khoảng trống.");reached=Math.Max(reached,range[1]);}
                axis.A=originAxis+direction*ranges[0][0];axis.B=originAxis+direction*reached;
            }
            if(result.Axes.Any(axis=>result.Nodes(axis).Count<2))throw new InvalidOperationException("Mỗi đoạn trục cần ít nhất hai giao điểm thực. Dùng Quét nhận trục để kiểm tra phạm vi.");
            result.SimpleColumnFaces=(bool?)p["Columns"]==true&&((string)p["ColumnAnchor"]??"Center")=="Center"&&Math.Abs((double?)p["ColumnOffsetX"]??0)<0.001&&Math.Abs((double?)p["ColumnOffsetY"]??0)<0.001&&Math.Abs((double?)p["ColumnRotation"]??0)<0.001&&!((bool?)p["ColumnFaceAnchors"]??false)&&((p["ColumnOverrides"] as JObject)?.Count??0)==0&&result.Axes.All(a=>Math.Abs((a.B-a.A).X)<0.01||Math.Abs((a.B-a.A).Y)<0.01);
            result.ColumnHalfX=((double?)p["ColumnB"]??0)/2;result.ColumnHalfY=((double?)p["ColumnH"]??0)/2;
            result.Boundary=result.DefaultBoundary();return result;
        }
        static bool OnLine(V p,GridAxis axis)=>Math.Abs((p-axis.A).Cross((axis.B-axis.A).Unit()))<0.01;
        internal static AxisPlan Scan(Database db,Transaction tx,ObjectId[] selection,string[] layers=null)
        {
            if(selection.Length>10000)throw new InvalidOperationException("Tối đa 10.000 đối tượng mỗi lần nhận trục.");var lines=new List<BackgroundLine>();var heads=new List<Tuple<V,string>>();
            var refs=new List<OutputRef>();foreach(var id in selection){var e=tx.GetObject(id,OpenMode.ForRead) as Entity;if(e==null||!(e is Line||e is Polyline||e is Polyline2d||e is BlockReference)||e.OwnerId!=SymbolUtilityServices.GetBlockModelSpaceId(db))continue;
                var signature=Cad.Signature(e,tx);AxisBlocks.Read(e,tx,Autodesk.AutoCAD.Geometry.Matrix3d.Identity,null,e.Handle.ToString(),signature,lines,heads);refs.Add(new OutputRef{Handle=e.Handle.ToString(),Signature=signature});
            }
            if(layers!=null)lines=lines.Where(l=>layers.Contains(l.Caption)).ToList();
            var result=AxisPlan.Recognize(lines);result.ScanLayers=layers;result.ScanReferences=refs;foreach(var axis in result.Axes){
                var references=lines.GroupBy(l=>l.Handle).SelectMany(g=>g.Select((line,index)=>new {line,key=g.Key+"-"+index})).Where(v=>OnLine(v.line.A,axis)&&OnLine(v.line.B,axis)).Select(v=>v.key).OrderBy(v=>v,StringComparer.Ordinal).ToArray();axis.Key=(axis.Vertical?"X":"Y")+string.Join("_",references);
                var names=heads.Where(h=>OnLine(h.Item1,axis)).Select(h=>h.Item2).Distinct().ToArray();if(names.Length>1)throw new InvalidOperationException("Hai đầu trục có tên khác nhau. Chỉ chọn trục và đầu trục tương ứng.");if(names.Length==1){axis.Label=names[0];axis.SourceLabel=true;}}return result;
        }
        internal static void Localize(AxisPlan grid,V origin){foreach(var a in grid.Axes){a.A-=origin;a.B-=origin;}grid.Boundary=grid.Boundary.Select(v=>v-origin).ToList();}
        internal static AxisPlan Refresh(Database db,Transaction tx,AxisPlan old,V origin=default(V))
        {
            if(old==null)throw new InvalidOperationException("Chưa nhận hệ trục.");AxisPlan fresh;
            if(old.ManagedId!=null)fresh=Managed(db,tx,old.ManagedId);
            else{var handles=old.Sources.Select(s=>s.Handle).Concat(old.ScanReferences.Select(s=>s.Handle)).Distinct().ToArray();var ids=handles.Select(handle=>Cad.Resolve(db,tx,handle)?.ObjectId??ObjectId.Null).Where(id=>!id.IsNull).Distinct().ToArray();if(ids.Length!=handles.Length)throw new InvalidOperationException("Trục nguồn đã xóa. Quét nhận lại đầy đủ.");fresh=Scan(db,tx,ids,old.ScanLayers);foreach(var axis in fresh.Axes){var prior=old.Axes.FirstOrDefault(a=>a.Key==axis.Key);if(prior!=null&&!axis.SourceLabel)axis.Label=prior.Label;}}
            Localize(fresh,origin);if(old.Boundary.Count>0&&Codec.Write(old.Boundary)!=Codec.Write(old.DefaultBoundary())){fresh.ValidateBoundary(old.Boundary);fresh.Boundary=old.Boundary;}return fresh;
        }
        internal static void Verify(Database db,Transaction tx,AxisPlan grid)
        {
            if(grid==null)return;
            if(grid.ManagedId!=null&&Managed(db,tx,grid.ManagedId).SourceHash!=grid.SourceHash)throw new InvalidOperationException("Hệ trục Axis đã đổi. Cập nhật trục và bố trí/xem lại móng trước khi áp dụng.");
            foreach(var reference in grid.ScanReferences){var e=Cad.Resolve(db,tx,reference.Handle);if(e==null||Cad.Signature(e,tx)!=reference.Signature)throw new InvalidOperationException("Block / đầu trục nguồn đã đổi. Cập nhật trục trước khi áp dụng.");}
            foreach(var source in grid.Sources.GroupBy(s=>s.Handle).Select(g=>g.First())){var e=Cad.Resolve(db,tx,source.Handle);if(e==null||Cad.Signature(e,tx)!=source.Signature)throw new InvalidOperationException("Trục nguồn đã sửa/xóa. Cập nhật trục trước khi áp dụng.");}
        }
    }
}
