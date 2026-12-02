using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using FoundationStrip;
internal static class IndependentLibraryTests
{
    internal static void Run(string root,List<string> passes)
    {
        using(var source=new Database(true,true))using(var target=new Database(true,true)){
            ObjectId layerId;
            using(var tx=source.TransactionManager.StartTransaction()){var table=(LayerTable)tx.GetObject(source.LayerTableId,OpenMode.ForWrite);var layer=new LayerTableRecord{Name="QA_KH_Ko In",IsPlottable=false,ViewportVisibilityDefault=false};layerId=table.Add(layer);tx.AddNewlyCreatedDBObject(layer,true);var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForWrite);var entity=new Line(Point3d.Origin,new Point3d(1000,0,0)){LayerId=layerId};model.AppendEntity(entity);tx.AddNewlyCreatedDBObject(entity,true);tx.Commit();}
            using(var tx=target.TransactionManager.StartTransaction()){var table=(LayerTable)tx.GetObject(target.LayerTableId,OpenMode.ForWrite);var layer=new LayerTableRecord{Name="QA_KH_Ko In",IsPlottable=false,ViewportVisibilityDefault=true,IsOff=true,IsLocked=true};table.Add(layer);tx.AddNewlyCreatedDBObject(layer,true);tx.Commit();}
            using(var read=source.TransactionManager.StartOpenCloseTransaction())StructuralDetails.Native.ResourceNames.Verify(source,read,target);
            using(var tx=target.TransactionManager.StartTransaction()){var table=(LayerTable)tx.GetObject(target.LayerTableId,OpenMode.ForRead);var layer=(LayerTableRecord)tx.GetObject(table["QA_KH_Ko In"],OpenMode.ForWrite);if(!layer.ViewportVisibilityDefault||!layer.IsOff||!layer.IsLocked)throw new Exception("Layer state overwritten during resource check");layer.IsPlottable=true;tx.Commit();}
            bool rejected=false;try{using(var read=source.TransactionManager.StartOpenCloseTransaction())StructuralDetails.Native.ResourceNames.Verify(source,read,target);}catch(InvalidOperationException e){rejected=e.Message.Contains("IsPlottable");}if(!rejected)throw new Exception("Plot-affecting mismatch was not reported");
            passes.Add("PASS original layer names: viewport/off/lock states retained without conflict; plot differences still rejected explicitly");
        }
        string json=Path.Combine(root,"library-jobs.json");if(!File.Exists(json))return;
        var jobs=Codec.Read<List<DetailJob>>(File.ReadAllText(json));string output=Path.Combine(root,"library-inserted.dwg");
        using(var db=new Database(true,true)){
            ObjectId existingLayer;string before;
            using(var tx=db.TransactionManager.StartTransaction()){var layers=(LayerTable)tx.GetObject(db.LayerTableId,OpenMode.ForWrite);var own=new LayerTableRecord{Name="EXISTING_PROJECT_LAYER",LinetypeObjectId=db.ContinuousLinetype,Color=Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci,2)};layers.Add(own);tx.AddNewlyCreatedDBObject(own,true);existingLayer=own.ObjectId;before=StructuralDetails.Native.ResourceNames.State(own,tx,0);tx.Commit();}
            var ids=DetailCad.Insert(db,Path.Combine(root,"library-details"),jobs,new Point3d(30000,40000,0),2,1000);
            using(var tx=db.TransactionManager.StartOpenCloseTransaction()){
                if(((LayerTableRecord)tx.GetObject(existingLayer,OpenMode.ForRead)).Name!="EXISTING_PROJECT_LAYER")throw new Exception("Existing project layer name changed");
                string after=StructuralDetails.Native.ResourceNames.State(tx.GetObject(existingLayer,OpenMode.ForRead),tx,0);if(after!=before)throw new Exception("Existing project layer properties changed: "+string.Join(";",before.Split('|').Except(after.Split('|'))));
                foreach(var tableId in new[]{db.LayerTableId,db.BlockTableId,db.TextStyleTableId,db.DimStyleTableId,db.LinetypeTableId})foreach(ObjectId id in (SymbolTable)tx.GetObject(tableId,OpenMode.ForRead)){var record=(SymbolTableRecord)tx.GetObject(id,OpenMode.ForRead);if(StructuralDetails.Native.CadLayers.OriginalName(record.Name)!=record.Name)throw new Exception("Renamed original resource: "+record.Name);}
            }
            if(ids.Count!=jobs.Count)throw new Exception("Independent library insertion count");db.SaveAs(output,DwgVersion.AC1032);
        }
        using(var db=new Database(false,true)){db.ReadDwgFile(output,FileOpenMode.OpenForReadAndAllShare,false,null);using(var tx=db.TransactionManager.StartTransaction()){
            var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);foreach(ObjectId id in model){var b=(BlockReference)tx.GetObject(id,OpenMode.ForRead);if(!b.ExtensionDictionary.IsValid)throw new Exception("Template metadata missing");var definition=(BlockTableRecord)tx.GetObject(b.BlockTableRecord,OpenMode.ForRead);var children=definition.Cast<ObjectId>().ToList();DetailCad.Evaluate(db,tx,children);
                var blocks=children.Select(cid=>tx.GetObject(cid,OpenMode.ForRead)).OfType<BlockReference>().ToList();var attrs=blocks.SelectMany(br=>br.AttributeCollection.Cast<ObjectId>().Select(aid=>(AttributeReference)tx.GetObject(aid,OpenMode.ForRead))).ToList();
                var title=attrs.FirstOrDefault(a=>a.Tag=="TCK"&&!a.HasFields);if(title==null||!jobs.Any(j=>j.Code==title.TextString))throw new Exception("Library title not preserved");
                foreach(var a in attrs.Where(a=>a.HasFields)){var field=(Field)tx.GetObject(a.GetField(),OpenMode.ForRead);if(a.TextString!=Convert.ToString(field.Value,System.Globalization.CultureInfo.InvariantCulture)||a.TextString.Contains("_FldId"))throw new Exception("Visible FIELD cache is stale");}
                var titleBlock=(BlockReference)tx.GetObject(title.OwnerId,OpenMode.ForRead);var diameter=titleBlock.AttributeCollection.Cast<ObjectId>().Select(aid=>(AttributeReference)tx.GetObject(aid,OpenMode.ForWrite)).First(a=>a.Tag=="DK");string original=diameter.TextString;diameter.TextString="24";DetailCad.Evaluate(db,tx,children);
                foreach(var tag in blocks){var at=tag.AttributeCollection.Cast<ObjectId>().Select(aid=>(AttributeReference)tx.GetObject(aid,OpenMode.ForRead)).ToList();string number=at.FirstOrDefault(a=>a.Tag=="SH")?.TextString;if(number!="1"&&number!="2")continue;var dk=at.FirstOrDefault(a=>a.Tag=="DK"&&a.HasFields);if(dk!=null&&dk.TextString!="24")throw new Exception("DK FIELD stopped being live after display cache refresh");}
                diameter.TextString=original;DetailCad.Evaluate(db,tx,children);
            }tx.Commit();}}
        passes.Add("PASS combined structural warehouse/DWG: "+jobs.Count+" grouped details cloned, metadata/FIELD/ATT/quantity persisted after DWG reopen; visible text cache equals fields and DK links remain live");
    }
}
