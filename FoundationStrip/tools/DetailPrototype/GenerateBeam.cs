using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

public static partial class DetailPrototype
{
    static Point3d MapBeam(Point3d p)
    {
        if(input.Kind.StartsWith("brick"))return MapBrick(p);
        double top=input.SourceTop,bottom=top-4*input.SourceHeight,targetBottom=top-4*input.Height;
        double leanBottom=bottom-400,targetLeanBottom=targetBottom-4*input.Lean;
        double[] from={leanBottom,bottom,bottom+200,top-200,top};
        double[] to={targetLeanBottom,targetBottom,targetBottom+200,top-200,top};
        if(input.Kind=="stair"){
            // The 330 x 140 masonry base and 530 x 100 lean layer are kept as approved.
            from=new[]{bottom,bottom+200,top-200,top};to=new[]{targetBottom,targetBottom+200,top-200,top};
        }
        double y=p.Y;
        if(y<=from[0])y+=to[0]-from[0];
        else for(int n=1;n<from.Length;n++)if(y<=from[n]){y=to[n-1]+(y-from[n-1])*(to[n]-to[n-1])/(from[n]-from[n-1]);break;}
        double x=p.X;
        if(input.Kind!="stair"&&p.Y<=bottom+1){
            double left=input.Side==0?input.Overhang:0,right=input.Overhang;
            if(x<input.BeamLeft-.001)x-=4*(left-input.SourceLeftOverhang);
            if(x>input.BeamLeft+input.Width*4+.001)x+=4*(right-input.SourceRightOverhang);
        }
        return new Point3d(x,y,p.Z);
    }
    static void GenerateBeam(Database database,string run)
    {
        if((input.Kind!="beam30"&&input.Kind!="beam22"&&input.Kind!="stair"&&!input.Kind.StartsWith("brick"))||input.Height<150||input.Length<=0||input.Quantity<=0||input.Spacing<=0||input.Lean<=0)
            throw new InvalidOperationException("Beam parameters outside calibrated range.");
        var report=new List<string>();
        using(var tx=database.TransactionManager.StartTransaction()){
            var retained=new HashSet<ObjectId>(input.Handles.Select(h=>Resolve(database,h)));var queue=new Queue<ObjectId>(retained);
            while(queue.Count>0){var entity=(Entity)tx.GetObject(queue.Dequeue(),OpenMode.ForRead);foreach(var obj in WithAttributes(entity,tx))foreach(var referenceId in References(obj,tx)){var reference=referenceId;var target=tx.GetObject(reference,OpenMode.ForRead);if(target is AttributeReference)reference=target.OwnerId;if(retained.Add(reference))queue.Enqueue(reference);}}
            hatchBoundaries.Clear();hatchOutlines.Clear();hatchReplacements.Clear();
            foreach(var id in retained){var hatch=tx.GetObject(id,OpenMode.ForRead) as Hatch;if(hatch==null)continue;hatchBoundaries[hatch.Handle.ToString()]=CaptureLoops(hatch);var b=hatch.GeometricExtents;var outline=retained.Select(k=>tx.GetObject(k,OpenMode.ForRead) as Polyline).FirstOrDefault(p=>p!=null&&p.GeometricExtents.MinPoint.DistanceTo(b.MinPoint)<.01&&p.GeometricExtents.MaxPoint.DistanceTo(b.MaxPoint)<.01);if(outline!=null)hatchOutlines[hatch.Handle.ToString()]=outline.ObjectId;}
            var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(database),OpenMode.ForRead);
            foreach(ObjectId id in model){var e=(Entity)tx.GetObject(id,OpenMode.ForWrite);if(!retained.Contains(id)){e.Erase();continue;}if(!(e is Hatch))Move(e);}
            var title=(BlockReference)tx.GetObject(Resolve(database,input.TitleHandle),OpenMode.ForRead);
            foreach(ObjectId id in title.AttributeCollection){var a=(AttributeReference)tx.GetObject(id,OpenMode.ForWrite);if(a.Tag=="TCK")a.TextString=input.Code;if(a.Tag=="CD")a.TextString=input.Length.ToString("0.###",CultureInfo.InvariantCulture);if(a.Tag=="SL")a.TextString=input.Quantity.ToString("0",CultureInfo.InvariantCulture);if(a.Tag=="COS")a.TextString=BeamElevation();}
            ApplySteelAndNote(database,tx,retained);string originalSpacing=input.Kind=="stair"?"200":"150";
            foreach(var id in retained){var e=(Entity)tx.GetObject(id,OpenMode.ForRead);var hatch=e as Hatch;if(hatch!=null){hatch.UpgradeOpen();Move(hatch);}
                foreach(var obj in WithAttributes(e,tx)){
                    var a=obj as AttributeReference;
                    if(a!=null){a.UpgradeOpen();if(a.Tag=="COS_CD"&&!a.HasFields){if(input.Brick!=null){double original;bool isTop=a.TextString.Contains("%%p")||double.TryParse(a.TextString,NumberStyles.Float,CultureInfo.InvariantCulture,out original)&&Math.Abs(original)<.001;double level=input.TopLevel-(isTop?0:input.Brick.BeamHeight+input.Brick.Courses.Sum(c=>c.Height)+input.Brick.Lean);a.TextString=Math.Abs(level)<.001?"%%p0.00":(level/1000).ToString("0.000",CultureInfo.InvariantCulture);}else a.TextString=BeamElevation();}if(a.Tag=="THEPDAI"&&a.TextString=="A"+originalSpacing)a.TextString="A"+input.Spacing.ToString("0.###",CultureInfo.InvariantCulture);}
                    if(obj.HasFields){var f=(Field)tx.GetObject(obj.GetField(),OpenMode.ForWrite);f.SetFieldCode(f.GetFieldCode(FieldCodeFlags.AddMarkers).Replace("/"+originalSpacing,"/"+input.Spacing.ToString("0.########",CultureInfo.InvariantCulture)));}
                }
            }
            foreach(var replacement in hatchReplacements){retained.Remove(replacement.Key);retained.Add(replacement.Value);}
            RebuildBrickSteps(database,tx,retained);
            for(int pass=0;pass<3;pass++)foreach(var id in retained)foreach(var obj in WithAttributes((Entity)tx.GetObject(id,OpenMode.ForRead),tx))if(obj.HasFields){var f=(Field)tx.GetObject(obj.GetField(),OpenMode.ForWrite);f.SetFieldCode(f.GetFieldCode(FieldCodeFlags.AddMarkers));f.Evaluate((int)FieldEvaluationContext.Demand,database);if(f.EvaluationStatus.Status!=FieldEvaluationStatus.Success)throw new InvalidOperationException("Beam FIELD failed #"+obj.Handle);((Entity)obj).RecordGraphicsModified(true);if(pass==2)report.Add(obj.Handle+" value="+f.Value+" status="+f.EvaluationStatus.Status);}
            if(!input.Kind.StartsWith("brick")){var width=(RotatedDimension)tx.GetObject(Resolve(database,input.WidthDimension),OpenMode.ForRead);var height=(RotatedDimension)tx.GetObject(Resolve(database,input.HeightDimension),OpenMode.ForRead);
            if(!input.Kind.StartsWith("brick")&&(Math.Abs(width.Measurement-input.Width)>.01||Math.Abs(height.Measurement-input.Height)>.01))throw new InvalidOperationException("Beam dimensions do not match input.");}
            report.Insert(0,"Beam "+input.Kind+" B="+input.Width+" H="+input.Height+" L="+input.Length+" level="+input.TopLevel+" mm; original steel tags preserved");tx.Commit();
        }
        database.SaveAs(Path.Combine(run,input.Name+".dwg"),DwgVersion.AC1032);File.WriteAllLines(Path.Combine(run,input.Name+"-fields.txt"),report,Encoding.UTF8);
    }
    static string BeamElevation(){return Math.Abs(input.TopLevel)<.000001?"%%p0.00":(input.TopLevel/1000).ToString("0.000",CultureInfo.InvariantCulture);}
}
