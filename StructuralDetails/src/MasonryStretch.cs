using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Protocol;
namespace StructuralDetails.Native
{
    internal sealed class MasonryStretch
    {
        readonly Template t;readonly Dictionary<string,double> p;readonly MasonryProfile source,target;readonly SortedDictionary<double,double> x=new SortedDictionary<double,double>(),y=new SortedDictionary<double,double>();
        internal MasonryStretch(Template template,Dictionary<string,double> values,MasonryProfile requested)
        {
            t=template;p=values;source=t.Recipe.Masonry;target=requested??source;target.Validate();
            if(target.Template!=source.Template||target.Courses.Any(c=>c.Width<p["BD"]))throw new InvalidOperationException("Họ/bậc móng gạch không tương thích.");
            if(Math.Abs(p["B"]-target.Courses.Max(c=>c.Width))>.01||Math.Abs(p["H"]-target.BeamHeight-target.Courses.Sum(c=>c.Height))>.01)throw new InvalidOperationException("B/H không khớp cấu hình bậc móng.");
            double s=p["S"],bd=t.Source["BD"];x[0]=0;x[bd*s]=p["BD"]*s;
            for(int i=0;i<source.Courses.Count;i++){int j=(int)Math.Round(i*(target.Courses.Count-1.0)/Math.Max(1,source.Courses.Count-1));var a=source.Courses[i];var b=target.Courses[j];x[(source.Template==2?(bd+a.Width)/2:a.Width)*s]=(target.Template==2?(p["BD"]+b.Width)/2:b.Width)*s;if(source.Template==2)x[(bd-a.Width)*s/2]=(p["BD"]-b.Width)*s/2;}
            double oldWidth=source.Courses.Last().Width,newWidth=target.Courses.Last().Width;
            double oldRight=source.Template==2?(bd+oldWidth)*s/2:oldWidth*s,newRight=source.Template==2?(p["BD"]+newWidth)*s/2:newWidth*s;
            if(t.Source["OH"]>0)x[oldRight+t.Source["OH"]*s]=newRight+p["OH"]*s;
            if(source.Template==2&&t.Source["OH"]>0)x[(bd-oldWidth)*s/2-t.Source["OH"]*s]=(p["BD"]-newWidth)*s/2-p["OH"]*s;
            y[-t.Source["D"]*s]=-p["D"]*s;y[0]=0;double cumulative=0;
            for(int i=source.Courses.Count-1;i>=0;i--){cumulative+=source.Courses[i].Height;int j=(int)Math.Round(i*(target.Courses.Count-1.0)/Math.Max(1,source.Courses.Count-1));y[cumulative*s]=target.Courses.Skip(j).Sum(c=>c.Height)*s;}
            double bottom=source.Courses.Sum(c=>c.Height)*s,newBottom=target.Courses.Sum(c=>c.Height)*s;
            y[bottom+100]=newBottom+100;y[bottom+source.BeamHeight*s-100]=newBottom+target.BeamHeight*s-100;y[bottom+source.BeamHeight*s]=newBottom+target.BeamHeight*s;
        }
        static double MapAxis(double v,SortedDictionary<double,double> map){var a=map.ToArray();if(v<=a[0].Key)return v+a[0].Value-a[0].Key;for(int i=1;i<a.Length;i++)if(v<=a[i].Key)return a[i-1].Value+(v-a[i-1].Key)*(a[i].Value-a[i-1].Value)/(a[i].Key-a[i-1].Key);return v+a.Last().Value-a.Last().Key;}
        internal Point3d Map(Point3d v)=>new Point3d(t.Recipe.OriginX+MapAxis(v.X-t.Recipe.OriginX,x),t.Recipe.OriginY+MapAxis(v.Y-t.Recipe.OriginY,y),v.Z);
        internal void Rebuild(Database db,Transaction tx,List<ObjectId> ids)
        {
            double s=p["S"],ox=t.Recipe.OriginX,oy=t.Recipe.OriginY,top=oy+target.Courses.Sum(c=>c.Height)*s;
            Func<double,double> left=w=>target.Template==2?ox+(p["BD"]-w)*s/2:ox;Func<double,double> right=w=>left(w)+w*s;
            var outline=CadEngine.Resolve(db,tx,t.Recipe.Outline);var layer=outline.LayerId;var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
            var points=new List<Point2d>{new Point2d(left(target.Courses[0].Width),top),new Point2d(right(target.Courses[0].Width),top)};double level=top;
            for(int i=0;i<target.Courses.Count;i++){var c=target.Courses[i];level-=c.Height*s;points.Add(new Point2d(right(c.Width),level));if(i+1<target.Courses.Count)points.Add(new Point2d(right(target.Courses[i+1].Width),level));}
            points.Add(new Point2d(left(target.Courses.Last().Width),oy));for(int i=target.Courses.Count-1;i>=0;i--){double h=oy+target.Courses.Skip(i).Sum(c=>c.Height)*s;points.Add(new Point2d(left(target.Courses[i].Width),h));if(i>0)points.Add(new Point2d(left(target.Courses[i-1].Width),h));}
            Action<Polyline,IEnumerable<Point2d>> polygon=(poly,vertices)=>{poly.UpgradeOpen();var list=vertices.ToList();while(poly.NumberOfVertices>list.Count)poly.RemoveVertexAt(poly.NumberOfVertices-1);for(int i=0;i<list.Count;i++){if(i<poly.NumberOfVertices){poly.SetPointAt(i,list[i]);poly.SetBulgeAt(i,0);}else poly.AddVertexAt(i,list[i],0,0,0);}poly.Closed=true;};
            if(target.Template!=2){var body=points.ToList();if(target.Template==3){body.RemoveAt(0);body.InsertRange(0,new[]{new Point2d(ox,top+target.BeamHeight*s),new Point2d(ox+p["BD"]*s,top+target.BeamHeight*s),new Point2d(ox+p["BD"]*s,top)});for(int k=body.Count-1;k>0;k--)if(body[k].GetDistanceTo(body[k-1])<.001)body.RemoveAt(k);}polygon((Polyline)outline,body);}
            else{var courseOutline=CadEngine.Resolve(db,tx,t.Recipe.CourseOutline) as Polyline;if(courseOutline==null){foreach(var line in ids.Select(id=>tx.GetObject(id,OpenMode.ForWrite)).OfType<Line>().ToList()){var b=line.GeometricExtents;if(b.MinPoint.Y>=oy-p["D"]*s-.01&&b.MaxPoint.Y<=top+.01&&b.MinPoint.X>=left(p["B"])-p["OH"]*s-.01&&b.MaxPoint.X<=right(p["B"])+p["OH"]*s+.01){line.Erase();ids.Remove(line.ObjectId);}}courseOutline=new Polyline();courseOutline.LayerId=layer;model.AppendEntity(courseOutline);tx.AddNewlyCreatedDBObject(courseOutline,true);ids.Add(courseOutline.ObjectId);t.Recipe.CourseOutline=courseOutline.Handle.ToString();}polygon(courseOutline,points);}
            var lean=new[]{new Point2d(left(target.Courses.Last().Width)-(target.Template==2?p["OH"]*s:0),oy),new Point2d(right(target.Courses.Last().Width)+p["OH"]*s,oy),new Point2d(right(target.Courses.Last().Width)+p["OH"]*s,oy-p["D"]*s),new Point2d(left(target.Courses.Last().Width)-(target.Template==2?p["OH"]*s:0),oy-p["D"]*s)};
            var oldLean=CadEngine.Resolve(db,tx,t.Recipe.LeanOutline) as Polyline;if(oldLean==null){oldLean=new Polyline();oldLean.LayerId=layer;model.AppendEntity(oldLean);tx.AddNewlyCreatedDBObject(oldLean,true);ids.Add(oldLean.ObjectId);t.Recipe.LeanOutline=oldLean.Handle.ToString();}polygon(oldLean,lean);
            var hatches=ids.Select(id=>tx.GetObject(id,OpenMode.ForWrite)).OfType<Hatch>().ToList();foreach(var hatch in hatches.Where(h=>h.PatternName=="ANSI31"||h==hatches.Where(z=>z.PatternName=="AR-CONC").OrderBy(z=>z.GeometricExtents.MinPoint.Y).FirstOrDefault())){
                hatch.Associative=false;while(hatch.NumberOfLoops>0)hatch.RemoveLoopAt(0);var vertices=hatch.PatternName=="ANSI31"?points:lean.ToList();hatch.AppendLoop(HatchLoopTypes.External,new Point2dCollection(vertices.ToArray()),new DoubleCollection(new double[vertices.Count]));hatch.EvaluateHatch(true);
            }
            var dimensions=ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<RotatedDimension>().ToList();var style=dimensions.Count>0?dimensions[0].DimensionStyle:db.Dimstyle;foreach(var d in dimensions){d.UpgradeOpen();d.Visible=false;}
            foreach(var text in ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<DBText>().Where(v=>!(v is AttributeReference)).ToList()){double number;if(double.TryParse(text.TextString,out number)){text.UpgradeOpen();text.Visible=false;}}
            Action<Point3d,Point3d,Point3d,double> dim=(a,b,pos,angle)=>{var d=new RotatedDimension(angle,a,b,pos,"",style);d.SetDatabaseDefaults(db);d.Dimscale=1;d.Dimlfac=1/s;d.Dimtxt=100;d.Dimgap=30;d.Dimasz=80;d.LayerId=layer;model.AppendEntity(d);tx.AddNewlyCreatedDBObject(d,true);ids.Add(d.ObjectId);d.RecomputeDimensionBlock(true);};
            double column=right(p["B"])+700;foreach(var tag in ids.Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<BlockReference>().Where(b=>b.AttributeCollection.Cast<ObjectId>().Any(a=>((AttributeReference)tx.GetObject(a,OpenMode.ForRead)).Tag=="SH")))column=Math.Max(column,tag.GeometricExtents.MaxPoint.X+300);
            level=top;foreach(var c in target.Courses){dim(new Point3d(right(c.Width),level,0),new Point3d(right(c.Width),level-c.Height*s,0),new Point3d(column,level,0),Math.PI/2);if(Math.Abs(c.Width-p["BD"])>.01)dim(new Point3d(left(c.Width),level,0),new Point3d(right(c.Width),level,0),new Point3d(ox,level+140,0),0);level-=c.Height*s;}
            dim(new Point3d(ox,top,0),new Point3d(ox+p["BD"]*s,top,0),new Point3d(ox,top+target.BeamHeight*s+300,0),0);dim(new Point3d(ox,top,0),new Point3d(ox,top+target.BeamHeight*s,0),new Point3d(column,top,0),Math.PI/2);
        }
    }
}
