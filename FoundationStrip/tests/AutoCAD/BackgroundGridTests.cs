using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using FoundationStrip;
using Section=FoundationStrip.Section;

internal static class BackgroundGridTests
{
    internal static void Run(string root,string app,Dictionary<string,Binding> bindings,List<string> passes)
    {
        using(var db=new Database(true,true)){
            db.Insunits=UnitsValue.Millimeters;
            ObjectId arcId;var model=new Project{Bindings=bindings};
            using(var tx=db.TransactionManager.StartTransaction()){
                var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
                Action<Entity> put=e=>{ms.AppendEntity(e);tx.AddNewlyCreatedDBObject(e,true);};
                var arc=new Arc(new Point3d(1000,1000,0),1000,0,Math.PI/2);put(arc);arcId=arc.ObjectId;
                var skipped=new List<string>();var segments=Cad.BackgroundLines(arc,tx,skipped);
                if(segments.Count<9||(segments.First().A-new V(2000,1000)).Length>0.01||(segments.Last().B-new V(1000,2000)).Length>0.01)throw new Exception("Arc background endpoints/tessellation incorrect");
                model.Background.AddRange(segments);
                var wrapped=new Arc(new Point3d(1000,5000,0),700,5.5,0.5);put(wrapped);var wrapLines=Cad.BackgroundLines(wrapped,tx,skipped);if((wrapLines.First().A-new V(wrapped.StartPoint.X,wrapped.StartPoint.Y)).Length>0.01||(wrapLines.Last().B-new V(wrapped.EndPoint.X,wrapped.EndPoint.Y)).Length>0.01||wrapLines.Count>30)throw new Exception("Arc crossing angle zero sampled incorrectly");model.Background.AddRange(wrapLines);
                var poly=new Polyline();poly.AddVertexAt(0,new Point2d(3000,0),1,0,0);poly.AddVertexAt(1,new Point2d(5000,0),0,0,0);put(poly);
                var curved=Cad.BackgroundLines(poly,tx,skipped);if(curved.Count<18||curved.All(l=>Math.Abs(l.A.Y)<0.01))throw new Exception("Bulged polyline flattened");model.Background.AddRange(curved);
                var legacy=new Polyline2d();put(legacy);var va=new Vertex2d{Position=new Point3d(3000,3000,0),Bulge=1};legacy.AppendVertex(va);tx.AddNewlyCreatedDBObject(va,true);var vb=new Vertex2d{Position=new Point3d(5000,3000,0)};legacy.AppendVertex(vb);tx.AddNewlyCreatedDBObject(vb,true);var legacyCurves=Cad.BackgroundLines(legacy,tx,skipped);if(legacyCurves.Count<18)throw new Exception("Curved Polyline2d background not supported");model.Background.AddRange(legacyCurves);
                bool rejected=false;try{Cad.Lines(poly,tx);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Curved polyline accepted as footing/grid route");
                var bt=(BlockTable)tx.GetObject(db.BlockTableId,OpenMode.ForWrite);var definition=new BlockTableRecord{Name="DoorBackgroundFixture"};bt.Add(definition);tx.AddNewlyCreatedDBObject(definition,true);
                var childArc=new Arc(Point3d.Origin,1000,0,Math.PI/2);definition.AppendEntity(childArc);tx.AddNewlyCreatedDBObject(childArc,true);
                var text=new MText{Contents="Ignored fixture annotation",Location=Point3d.Origin};definition.AppendEntity(text);tx.AddNewlyCreatedDBObject(text,true);
                var block=new BlockReference(new Point3d(8000,0,0),definition.ObjectId){ScaleFactors=new Scale3d(2,1,1),Rotation=0.3};put(block);
                var nested=Cad.BackgroundLines(block,tx,skipped);if(nested.Count<9||!skipped.Any(s=>s.StartsWith("MText")))throw new Exception("Block arc or skipped annotation failed");
                var expected=childArc.StartPoint.TransformBy(block.BlockTransform);if((nested.First().A-new V(expected.X,expected.Y)).Length>0.01)throw new Exception("Scaled/rotated block arc transform incorrect");model.Background.AddRange(nested);
                var directText=new MText{Contents="Direct ignored annotation"};put(directText);if(Cad.BackgroundLines(directText,tx,skipped).Count!=0||skipped.Count!=2)throw new Exception("Unsupported background entity did not report/skip");
                model.Footings.Add(new Footing{A=new V(0,0),B=new V(6000,0)});using(var assets=Library.Import(db,tx,bindings,app))Cad.Apply(db,tx,model,0,assets);tx.Commit();
            }
            db.SaveAs(Path.Combine(root,"curved-background-fixture.dwg"),DwgVersion.Current);
            using(var tx=db.TransactionManager.StartOpenCloseTransaction())Cad.VerifyExisting(db,tx,Cad.Load(db,tx));
            using(var tx=db.TransactionManager.StartTransaction()){((Arc)tx.GetObject(arcId,OpenMode.ForWrite)).Radius=1200;tx.Commit();}
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){bool blocked=false;try{Cad.VerifyExisting(db,tx,Cad.Load(db,tx));}catch(InvalidOperationException){blocked=true;}if(!blocked)throw new Exception("Modified background Arc not detected");}
        }
        passes.Add("PASS Arc and bulged Polyline backgrounds, transformed block curves, skipped entities and changed-Arc guard");
        using(var db=new Database(true,true)){
            db.Insunits=UnitsValue.Millimeters;var ids=new List<ObjectId>();AxisPlan managed,scanned;
            using(var tx=db.TransactionManager.StartTransaction()){
                var ms=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForWrite);
                Action<double,double,double,double> line=(x1,y1,x2,y2)=>{var e=new Line(new Point3d(x1,y1,0),new Point3d(x2,y2,0));ms.AppendEntity(e);tx.AddNewlyCreatedDBObject(e,true);ids.Add(e.ObjectId);};
                foreach(double x in new[]{0.0,4500,9220,13990})line(x,-1000,x,7280);line(-1000,0,14990,0);line(-1000,6280,14990,6280);line(8800,5680,14500,5680);
                scanned=GridReader.Scan(db,tx,ids.ToArray());if(scanned.Axes.Count!=7||scanned.Nodes(scanned.Axes.Single(a=>!a.Vertical&&Math.Abs(a.A.Y-5680)<0.01)).Count!=2)throw new Exception("Partial axis native scan has phantom intersections");
                var raw=Codec.Write(new{SchemaVersion=2,Id="partial-fixture",Name="Trục cục bộ B′",Revision=1,X=0.0,Y=0.0,XAxisIds=new[]{"v1","v2","v3","v4"},YAxisIds=new[]{"h1","hp","h2"},Parameters=new{XBays=new[]{4500.0,4720,4770},YBays=new[]{5680.0,600},XLabels=new[]{"1","2","3","4"},YLabels=new[]{"A","B′","B"}},Members=ids.ToDictionary(id=>id.Handle.ToString(),id=>"fixture")});
                // Metadata may describe full grid lines while native B′ has only been drawn locally.
                var nod=(DBDictionary)tx.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForWrite);var folder=new DBDictionary();nod.SetAt("QA_AXIS_GRIDS",folder);tx.AddNewlyCreatedDBObject(folder,true);var rec=new Xrecord();folder.SetAt("partial-fixture",rec);tx.AddNewlyCreatedDBObject(rec,true);using(var data=new ResultBuffer()){for(int i=0;i<raw.Length;i+=120)data.Add(new TypedValue(1,raw.Substring(i,Math.Min(120,raw.Length-i))));rec.Data=data;}
                managed=GridReader.Managed(db,tx,"partial-fixture");var local=managed.Axes.Single(a=>a.Label=="B′");if(managed.Nodes(local).Count!=2||managed.Nodes(local).First().X!=9220)throw new Exception("Managed local axis was extended");
                var project=new Project{Bindings=bindings,Grid=managed};managed.Rebuild(project,new Section{Name="Biên"},new Section{Name="Giữa"},110,110,false);var member=project.Footings.Single(f=>f.Location=="Trục B′");if(member.Section.Side!=0||member.A.X<9070||member.Length>5100)throw new Exception("Managed local footing extends beyond real grid");using(var assets=Library.Import(db,tx,bindings,app))Cad.Apply(db,tx,project,0,assets);tx.Commit();
            }
            db.SaveAs(Path.Combine(root,"partial-grid-fixture.dwg"),DwgVersion.Current);
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var saved=Cad.Load(db,tx);GridReader.Verify(db,tx,saved.Grid);Cad.VerifyExisting(db,tx,saved);if(saved.Footings.Count!=7)throw new Exception("Partial grid save lost members");}
        }
        passes.Add("PASS partial native/managed axes keep only real 3-4 intersections and local centred footing, save and verify");
    }
}
