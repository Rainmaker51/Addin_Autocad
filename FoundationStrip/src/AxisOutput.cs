using System;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
namespace FoundationStrip
{
    internal static partial class Cad
    {
        static ObjectId BeamCenterLinetype(Database db,Transaction tx)
        {
            var table=(LinetypeTable)tx.GetObject(db.LinetypeTableId,OpenMode.ForRead);if(table.Has("CENTER"))return table["CENTER"];const string name="FSM_CENTER";if(table.Has(name))return table[name];table.UpgradeOpen();var line=new LinetypeTableRecord{Name=name,AsciiDescription="FoundationStrip axis",NumDashes=4,PatternLength=185};line.SetDashLengthAt(0,120);line.SetDashLengthAt(1,-30);line.SetDashLengthAt(2,5);line.SetDashLengthAt(3,-30);var id=table.Add(line);tx.AddNewlyCreatedDBObject(line,true);return id;
        }
        static void PutAxes(Database db,Project p,Library.Resolved assets,Action<Entity,string,string> put)
        {
            if(p.Grid==null)return;Func<V,Point3d> point=v=>new Point3d(v.X+p.Origin.X,v.Y+p.Origin.Y,0);
            if(p.ShowAxes)foreach(var axis in p.Grid.Axes){var line=new Line(point(axis.A),point(axis.B));put(line,"axis",axis.Key);line.LinetypeId=BeamCenterLinetype(db,db.TransactionManager.TopTransaction);foreach(var end in new[]{axis.A,axis.B}){put(new Circle(point(end),Vector3d.ZAxis,p.Scale*2),"axis",axis.Key);var text=new DBText{Position=point(end+new V(p.Scale*.7,p.Scale*.7)),TextString=axis.Label,Height=p.Scale*2};put(text,"axis-label",axis.Key);text.TextStyleId=assets.Ids["text"];}}
            if(p.ShowAxisDimensions)foreach(bool vertical in new[]{false,true}){
                var axes=p.Grid.Axes.Where(a=>a.Vertical==vertical).ToList();var cross=p.Grid.Axes.FirstOrDefault(a=>a.Vertical!=vertical);if(cross==null||axes.Count<2)continue;
                var nodes=axes.Select(a=>p.Grid.Node(a,cross)).OrderBy(v=>vertical?v.X:v.Y).ToList();
                Action<V,V,double> dim=(a,b,d)=>{var offset=vertical?new V(0,-d):new V(-d,0);var e=new AlignedDimension(point(a),point(b),point((a+b)*.5+offset),"",assets.Ids["dimstyle"]);put(e,"axis-dimension",null);e.Dimscale=p.Scale;e.RecomputeDimensionBlock(true);};
                for(int i=1;i<nodes.Count;i++)dim(nodes[i-1],nodes[i],p.Scale*12);dim(nodes[0],nodes[nodes.Count-1],p.Scale*20);
            }
        }
    }
}
