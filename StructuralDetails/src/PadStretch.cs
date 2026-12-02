using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace StructuralDetails.Native
{
    internal sealed class PadStretch
    {
        readonly Template t;readonly Dictionary<string,double> v;readonly double scale,planBottom,newPlanBottom;readonly bool centered,corner;
        readonly List<ObjectId> dotArrays=new List<ObjectId>(),meshBars=new List<ObjectId>();Entity dotPrototype;Line barPrototype;
        internal PadStretch(Template template,Dictionary<string,double> values)
        {
            t=template;v=values;scale=t.Source["S"];planBottom=t.Source["PY"];newPlanBottom=planBottom+t.Source["L"]-v["L"];centered=t.Form=="center";corner=t.Form=="corner";
            if(v["B"]<v["CX"]+80||v["L"]<v["CY"]+80||v["CX"]<100||v["CY"]<100||v["D"]<=0||(v["SLOPED"]>0&&(v["H"]<=v["R"]||v["R"]<=v["T"]))||v["YARD0"]<=100||v["YARDB"]<=0)throw new InvalidOperationException("Kiểm tra B/L, cột, chiều cao, dày chân/mép và cao độ móng đơn.");
        }
        static double Map(double p,double[] source,double[] target)
        {
            for(int i=0;i<source.Length-1;i++)if(p<=source[i+1])return target[i]+(p-source[i])/(source[i+1]-source[i])*(target[i+1]-target[i]);return p+target.Last()-source.Last();
        }
        internal Point3d Point(Point3d p)
        {
            double x=(p.X-t.Recipe.OriginX)/scale,y=(p.Y-t.Recipe.OriginY)/scale;
            double b=v["B"],cx=v["CX"],cy=v["CY"],nx=cx+80;
            double mappedX;
            if(x>t.Source["B"]+150){double c=t.Source["CROSSX"];mappedX=Map(x,new[]{c-110,c-80,c+80,c+110},new[]{c+b-t.Source["B"]-cx/2,c+b-t.Source["B"]-cx/2+30,c+b-t.Source["B"]+cx/2-30,c+b-t.Source["B"]+cx/2});}
            else if(centered)mappedX=Map(x,new[]{-100d,0,450,480,490,710,720,750,790,1200,1300},new[]{-v["OH"],0,b/2-nx/2,b/2-nx/2+30,b/2-cx/2,b/2+cx/2,b/2+nx/2-30,b/2+nx/2,b/2+cx/2+80,b,b+v["OH"]});
            else mappedX=Map(x,new[]{-100d,0,30,55,110,220,245,270,300,1200,1300},new[]{-100d,0,30,55,cx/2,cx,nx-55,nx-30,nx,b,b+v["OH"]});
            double mappedY;double edge=v["SLOPED"]>0?v["T"]:v["H"],root=v["SLOPED"]>0?v["R"]:v["H"];
            if(y< -500){
                if(corner)mappedY=Map(y,new[]{planBottom-100,planBottom,planBottom+25,planBottom+219.8,planBottom+300,planBottom+900,planBottom+980,planBottom+1200},new[]{newPlanBottom-(v.ContainsKey("PADSTART")?v["PADSTART"]:v["OH"]),newPlanBottom,newPlanBottom+25,newPlanBottom+219.8,newPlanBottom+300,newPlanBottom+v["L"]-cy-80,newPlanBottom+v["L"]-cy,newPlanBottom+v["L"]});
                else mappedY=Map(y,new[]{planBottom-100,planBottom,planBottom+25,planBottom+219.8,planBottom+300,planBottom+450,planBottom+490,planBottom+710,planBottom+750,planBottom+1200,planBottom+1300},new[]{newPlanBottom-(v.ContainsKey("PADSTART")?v["PADSTART"]:v["OH"]),newPlanBottom,newPlanBottom+25,newPlanBottom+219.8,newPlanBottom+300,newPlanBottom+v["L"]/2-cy/2-40,newPlanBottom+v["L"]/2-cy/2,newPlanBottom+v["L"]/2+cy/2,newPlanBottom+v["L"]/2+cy/2+40,newPlanBottom+v["L"],newPlanBottom+v["L"]+(v.ContainsKey("PADEND")?v["PADEND"]:v["OH"])});
            }
            else if(x>t.Source["B"]-300&&y>1200){double c=t.Source["CROSSY"],delta=v["H"]+v["YARD0"]+v["YARDB"]-1500;mappedY=Map(y,new[]{c-110,c-80,c+80,c+110},new[]{c+delta-cy/2,c+delta-cy/2+30,c+delta+cy/2-30,c+delta+cy/2});}
            else if(t.Source["SLOPED"]==0)mappedY=Map(y,new[]{-100d,0,30,55,545,570,600,1050,1400,1500},new[]{-v["D"],0,30,55,v["H"]-55,v["H"]-30,v["H"],v["H"]+v["YARDB"],v["H"]+v["YARDB"]+v["YARD0"]-100,v["H"]+v["YARDB"]+v["YARD0"]});
            else mappedY=Map(y,new[]{-100d,0,30,55,200,400,545,570,600,1050,1400,1500},new[]{-v["D"],0,30,55,edge,root,v["H"]-55,v["H"]-30,v["H"],v["H"]+v["YARDB"],v["H"]+v["YARDB"]+v["YARD0"]-100,v["H"]+v["YARDB"]+v["YARD0"]});
            return new Point3d(t.Recipe.OriginX+mappedX*scale,t.Recipe.OriginY+mappedY*scale,p.Z);
        }
        internal void Prepare(Database db,Transaction tx,List<ObjectId> ids)
        {
            foreach(var id in ids){var e=(Entity)tx.GetObject(id,OpenMode.ForRead);var box=e.GeometricExtents;double y=(box.MinPoint.Y-t.Recipe.OriginY)/scale;
                if(e is BlockReference block&&y>30&&y<60&&(box.MaxPoint.Y-box.MinPoint.Y)/scale<20&&(box.MaxPoint.X-box.MinPoint.X)/scale>100){
                    var pieces=new DBObjectCollection();block.Explode(pieces);foreach(DBObject obj in pieces){if(dotPrototype==null&&obj is Entity item){var b=item.GeometricExtents;if(b.MaxPoint.X-b.MinPoint.X<20*scale&&b.MaxPoint.Y-b.MinPoint.Y<20*scale&&b.MaxPoint.X>b.MinPoint.X)dotPrototype=(Entity)item.Clone();}obj.Dispose();}dotArrays.Add(id);
                }
                if((e is Solid||e is Circle||e is Polyline)&&y>30&&y<60&&(box.MaxPoint.Y-box.MinPoint.Y)/scale<20&&(box.MaxPoint.X-box.MinPoint.X)/scale<20&&box.MaxPoint.X>box.MinPoint.X){dotArrays.Add(id);if(dotPrototype==null)dotPrototype=(Entity)e.Clone();}
                if(e is Line line&&Math.Abs(line.StartPoint.X-line.EndPoint.X)<.01&&Math.Abs(y-planBottom-25)<.1&&Math.Abs((box.MaxPoint.Y-box.MinPoint.Y)/scale-194.8)<1){meshBars.Add(id);if(barPrototype==null)barPrototype=(Line)line.Clone();}
                if(v["SLOPED"]==0&&e is Line slope&&y>planBottom+200&&y<planBottom+1200&&Math.Abs(slope.EndPoint.X-slope.StartPoint.X)>200*scale&&Math.Abs(slope.EndPoint.Y-slope.StartPoint.Y)>200*scale){e.UpgradeOpen();e.Visible=false;}
            }
        }
        internal void RefreshSteel(Database db,Transaction tx,List<ObjectId> ids)
        {
            // Preserve the original tag and its FIELD graph; replace only the formula
            // for the two orthogonal meshes now that B and L may differ.
            var tag=CadEngine.Resolve(db,tx,t.Recipe.PadObjects["mesh"]) as BlockReference;
            var dimB=CadEngine.Resolve(db,tx,t.Recipe.PadObjects["B"]) as Dimension;var dimL=CadEngine.Resolve(db,tx,t.Recipe.PadObjects["L"]) as Dimension;
            if(tag==null||dimB==null||dimL==null)throw new InvalidOperationException("Mẫu móng đơn thiếu tag thép đế hoặc dim hai phương.");
            var quantity=tag.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForWrite)).Single(a=>a.Tag=="SL");
            if(!quantity.HasFields)throw new InvalidOperationException("Giữ FIELD số lượng thép đế của mẫu móng đơn.");
            var field=(Field)tx.GetObject(quantity.GetField(),OpenMode.ForWrite);string a=v["A"].ToString("0.########",CultureInfo.InvariantCulture);
            field.SetFieldCode("%<\\AcExpr (round(%<\\AcObjProp Object("+dimB.ObjectId.OldIdPtr+").Measurement>%/"+a+")+round(%<\\AcObjProp Object("+dimL.ObjectId.OldIdPtr+").Measurement>%/"+a+")+2) \\f \"%lu2%pr0\">%");
            foreach(var block in ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>()){
                var at=block.AttributeCollection.Cast<ObjectId>().Select(id=>(AttributeReference)tx.GetObject(id,OpenMode.ForWrite)).ToList();if(at.FirstOrDefault(x=>x.Tag=="SH")?.TextString!="2")continue;
                foreach(var item in at.Where(x=>!x.HasFields)){if(item.Tag=="L1")item.TextString=(v["CX"]-60).ToString("0.###",CultureInfo.InvariantCulture);if(item.Tag=="L2")item.TextString=(v["CY"]-60).ToString("0.###",CultureInfo.InvariantCulture);if(item.Tag=="SL")item.TextString=Math.Max(1,Math.Round((v["YARD0"]+v["YARDB"]-100)/100)).ToString("0",CultureInfo.InvariantCulture);}
            }
            var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);int count=(int)Math.Round(v["B"]/v["A"],MidpointRounding.AwayFromZero)+1;if(count<2||count>2000)throw new InvalidOperationException("Số thanh thép đế vượt phạm vi.");
            if(dotArrays.Count>0&&dotPrototype==null)throw new InvalidOperationException("Không nhận dạng được ký hiệu chấm thép gốc.");
            foreach(var id in dotArrays.Concat(meshBars)){var obj=tx.GetObject(id,OpenMode.ForWrite);obj.Erase();ids.Remove(id);}
            if(dotPrototype!=null){var bounds=dotPrototype.GeometricExtents;var center=bounds.MinPoint+(bounds.MaxPoint-bounds.MinPoint)*.5;for(int i=0;i<count;i++){var item=(Entity)dotPrototype.Clone();double x=t.Recipe.OriginX+(i==count-1?v["B"]-25:Math.Min(v["B"]-25,25+i*v["A"]))*scale;var target=new Point3d(x,t.Recipe.OriginY+46.7*scale,center.Z);item.TransformBy(Matrix3d.Displacement(target-center));model.AppendEntity(item);tx.AddNewlyCreatedDBObject(item,true);ids.Add(item.ObjectId);}dotPrototype.Dispose();}
            if(barPrototype!=null){for(int i=0;i<count;i++){var line=(Line)barPrototype.Clone();double x=t.Recipe.OriginX+(i==count-1?v["B"]-25:Math.Min(v["B"]-25,25+i*v["A"]))*scale;line.StartPoint=new Point3d(x,t.Recipe.OriginY+(newPlanBottom+25)*scale,0);line.EndPoint=new Point3d(x,t.Recipe.OriginY+(newPlanBottom+219.8)*scale,0);model.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);ids.Add(line.ObjectId);}barPrototype.Dispose();}
            foreach(var d in ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<Dimension>().Where(d=>Math.Abs(d.Measurement)<.001)){d.UpgradeOpen();d.Visible=false;}
        }
    }
}
