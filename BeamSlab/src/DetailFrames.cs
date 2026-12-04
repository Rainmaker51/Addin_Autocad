using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using StructuralDetails.Native;
using StructuralDetails.Protocol;
using WPoint=System.Windows.Point;
namespace BeamSlab
{
 public sealed class DetailFrameSettings
 {
  public bool Enabled {get;set;}
  public string Drawing {get;set;}
  public double Width {get;set;}public double Height {get;set;}
  public double X {get;set;}public double Y {get;set;}public double RegionWidth {get;set;}public double RegionHeight {get;set;}
  public double Margin {get;set;}=10;
  public double Gap {get;set;}=20;public bool Horizontal {get;set;}=true;
 }
 internal sealed class DetailCell
 {
  internal Job Job;internal int Sheet,Column,Row,Columns;internal double Scale,X,Y,Width,Height,DrawingWidth,DrawingHeight,MinX,MaxY;internal List<Segment> Sketch;internal bool Overflow;
 }
 internal static class DetailFrames
 {
  static void Transform(Entity entity,Transaction tx,Matrix3d matrix)
  {
   var block=entity as BlockReference;var expected=block==null?new Dictionary<ObjectId,Point3d>():block.AttributeCollection.Cast<ObjectId>().ToDictionary(id=>id,id=>((AttributeReference)tx.GetObject(id,OpenMode.ForRead)).Position.TransformBy(matrix));
   entity.TransformBy(matrix);foreach(var pair in expected){var attribute=(AttributeReference)tx.GetObject(pair.Key,OpenMode.ForWrite);if(attribute.Position.DistanceTo(pair.Value)>.001)attribute.TransformBy(matrix);}
  }
  internal static DetailFrameSettings Capture(Database db,ObjectId blockId,ObjectId rectangleId)
  {
   using(var tx=db.TransactionManager.StartOpenCloseTransaction())
   {
    var block=tx.GetObject(blockId,OpenMode.ForRead) as BlockReference??throw new InvalidOperationException("Chọn block khung.");
    var rectangle=tx.GetObject(rectangleId,OpenMode.ForRead) as Polyline;
    if(rectangle==null||!rectangle.Closed||rectangle.NumberOfVertices!=4||Enumerable.Range(0,4).Any(i=>Math.Abs(rectangle.GetBulgeAt(i))>1e-9))throw new InvalidOperationException("Vùng trình bày phải là RECTANG kín, bốn đỉnh không bo góc.");
    for(int i=0;i<4;i++){var a=rectangle.GetPoint2dAt(i);var b=rectangle.GetPoint2dAt((i+1)%4);if(Math.Abs(a.X-b.X)>.001&&Math.Abs(a.Y-b.Y)>.001)throw new InvalidOperationException("Vùng trình bày cần song song X/Y của CAD.");}
    var bounds=block.GeometricExtents;var region=rectangle.GeometricExtents;
    if(region.MinPoint.X<bounds.MinPoint.X-.01||region.MinPoint.Y<bounds.MinPoint.Y-.01||region.MaxPoint.X>bounds.MaxPoint.X+.01||region.MaxPoint.Y>bounds.MaxPoint.Y+.01)throw new InvalidOperationException("Vùng trình bày phải nằm trong block khung.");
    string file=Path.Combine(Path.GetTempPath(),"bs-frame-"+Guid.NewGuid().ToString("N")+".dwg");
    try
    {
     using(var copy=db.Wblock(new ObjectIdCollection(new[]{blockId}),Point3d.Origin))
     {
      var copiedBounds=Bounds(copy);using(var move=copy.TransactionManager.StartTransaction()){var model=(BlockTableRecord)move.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(copy),OpenMode.ForRead);var transform=Matrix3d.Displacement(new Vector3d(-copiedBounds.MinPoint.X,-copiedBounds.MaxPoint.Y,0));foreach(ObjectId id in model)Transform((Entity)move.GetObject(id,OpenMode.ForWrite),move,transform);move.Commit();}copy.Insbase=Point3d.Origin;copy.SaveAs(file,DwgVersion.Current);
     }
     var bytes=File.ReadAllBytes(file);if(bytes.Length>18*1024*1024)throw new InvalidOperationException("Block khung vượt 18 MB; chọn khung nhẹ hơn.");
     return new DetailFrameSettings{Enabled=true,Drawing=Convert.ToBase64String(bytes),Width=bounds.MaxPoint.X-bounds.MinPoint.X,Height=bounds.MaxPoint.Y-bounds.MinPoint.Y,X=region.MinPoint.X-bounds.MinPoint.X,Y=region.MaxPoint.Y-bounds.MaxPoint.Y,RegionWidth=region.MaxPoint.X-region.MinPoint.X,RegionHeight=region.MaxPoint.Y-region.MinPoint.Y};
    }
    finally{if(File.Exists(file))File.Delete(file);}
   }
  }
  internal static List<DetailCell> Layout(DetailFrameSettings config,IList<Job> jobs,string directory)
  {
   if(config==null||string.IsNullOrEmpty(config.Drawing)||new[]{config.Width,config.Height,config.RegionWidth,config.RegionHeight}.Any(v=>double.IsNaN(v)||double.IsInfinity(v)||v<=0)||new[]{config.Margin,config.Gap,config.X,config.Y}.Any(v=>double.IsNaN(v)||double.IsInfinity(v))||config.Margin<0||config.Gap<0)throw new InvalidOperationException("Kiểm tra khung, lề và khoảng cách khung.");
   int sheet=0;var result=new List<DetailCell>();
   foreach(bool main in new[]{true,false})
   {
    int columns=main?1:3,capacity=columns*2,index=0;
    foreach(var job in jobs.Where(j=>j.Beam.Longitudinal==main))
    {
     int local=index%capacity;if(local==0&&index>0)sheet++;
     int col=local%columns,row=local/columns;double w=config.RegionWidth/columns,h=config.RegionHeight/2,scale=1;
     using(var source=new Database(false,true))
     {
      source.ReadDwgFile(Path.Combine(directory,job.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);var bounds=Bounds(source);
      double dw=(bounds.MaxPoint.X-bounds.MinPoint.X)*scale,dh=(bounds.MaxPoint.Y-bounds.MinPoint.Y)*scale;

      List<Segment> sketch;using(var tx=source.TransactionManager.StartOpenCloseTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead);sketch=CadEngine.Sketch(source,tx,model.Cast<ObjectId>());}
      result.Add(new DetailCell{Job=job,Sheet=sheet,Column=col,Row=row,Columns=columns,Scale=scale,X=config.X+col*w,Y=config.Y-row*h,Width=w,Height=h,DrawingWidth=dw,DrawingHeight=dh,MinX=bounds.MinPoint.X,MaxY=bounds.MaxPoint.Y,Sketch=sketch,Overflow=dw>w-2*config.Margin+.001||dh>h-2*config.Margin+.001});
     }
     index++;
    }
    if(index>0)sheet++;
   }
   return result;
  }
  internal static WPoint Position(DetailCell cell,DetailFrameSettings config)=>new WPoint(cell.X+(cell.DrawingWidth>cell.Width-2*config.Margin?config.Margin:(cell.Width-cell.DrawingWidth)/2),cell.Y-(cell.DrawingHeight>cell.Height-2*config.Margin?config.Margin:(cell.Height-cell.DrawingHeight)/2));
  internal static Extents3d Bounds(Database db)
  {
   using(var tx=db.TransactionManager.StartOpenCloseTransaction()){var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);var bounds=new Extents3d();bool have=false;foreach(ObjectId id in model)if(tx.GetObject(id,OpenMode.ForRead) is Entity entity&&entity.Visible)try{bounds.AddExtents(entity.GeometricExtents);have=true;}catch(Autodesk.AutoCAD.Runtime.Exception){}if(!have)throw new InvalidOperationException("Chi tiết / khung không có hình hiển thị.");return bounds;}
  }
  static ObjectId IsolatedGuideLayer(Database target)
  {
   using(var source=new Database(true,true))
   {
    ObjectId layer;
    using(var tx=source.TransactionManager.StartTransaction()){var assets=CadResources.Import(source,tx,new[]{"hidden"});layer=assets.Symbols["hidden"];assets.Snapshot.VerifyUnchanged();tx.Commit();}
    using(var map=new IdMapping()){source.WblockCloneObjects(new ObjectIdCollection(new[]{layer}),target.LayerTableId,map,DuplicateRecordCloning.Ignore,false);return map[layer].Value;}
   }
  }
  internal static void Insert(Database target,DetailFrameSettings config,IList<Job> jobs,string directory,Point3d point,Func<Database,Transaction,ObjectId> testHiddenLayer=null,bool isolateResources=false)
  {
   var cells=Layout(config,jobs,directory);string file=Path.Combine(Path.GetTempPath(),"bs-frame-"+Guid.NewGuid().ToString("N")+".dwg");
   try
   {
    File.WriteAllBytes(file,Convert.FromBase64String(config.Drawing));
    using(var composed=new Database(true,true))using(var source=new Database(false,true))
    {
     source.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);source.CloseInput(true);
     if(isolateResources)ResourceNames.SeedExport(source,composed);
     foreach(var sheet in cells.GroupBy(c=>c.Sheet))
     {
      double ox=point.X+(config.Horizontal?sheet.Key*(config.Width+config.Gap):0),oy=point.Y-(config.Horizontal?0:sheet.Key*(config.Height+config.Gap));
      using(var frameCopy=new Database(false,true)){frameCopy.ReadDwgFile(file,FileOpenMode.OpenForReadAndAllShare,false,null);frameCopy.CloseInput(true);try{Clone(frameCopy,composed,Matrix3d.Displacement(new Vector3d(ox,oy,point.Z)),isolateResources:isolateResources);}catch(ResourceConflictException){throw;}catch(Exception ex){throw new InvalidOperationException("Khung thứ "+(sheet.Key+1)+": "+ex.Message,ex);}}
      using(var tx=composed.TransactionManager.StartTransaction())
      {
       var assets=testHiddenLayer==null&&!isolateResources?CadResources.Import(composed,tx,new[]{"hidden"}):null;var hidden=testHiddenLayer!=null?testHiddenLayer(composed,tx):isolateResources?IsolatedGuideLayer(composed):assets.Symbols["hidden"];var model=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(composed),OpenMode.ForWrite);int columns=sheet.First().Columns;
       void Line(double x1,double y1,double x2,double y2){var line=new Line(new Point3d(ox+x1,oy+y1,point.Z),new Point3d(ox+x2,oy+y2,point.Z)){LayerId=hidden};model.AppendEntity(line);tx.AddNewlyCreatedDBObject(line,true);}
       Line(config.X,config.Y,config.X+config.RegionWidth,config.Y);Line(config.X,config.Y-config.RegionHeight,config.X+config.RegionWidth,config.Y-config.RegionHeight);Line(config.X,config.Y,config.X,config.Y-config.RegionHeight);Line(config.X+config.RegionWidth,config.Y,config.X+config.RegionWidth,config.Y-config.RegionHeight);Line(config.X,config.Y-config.RegionHeight/2,config.X+config.RegionWidth,config.Y-config.RegionHeight/2);
       for(int col=1;col<columns;col++)Line(config.X+col*config.RegionWidth/columns,config.Y,config.X+col*config.RegionWidth/columns,config.Y-config.RegionHeight);
       assets?.Snapshot.VerifyUnchanged();tx.Commit();
      }
      foreach(var cell in sheet)
      {
       using(var detail=new Database(false,true))
       {
        detail.ReadDwgFile(Path.Combine(directory,cell.Job.Name+".dwg"),FileOpenMode.OpenForReadAndAllShare,false,null);detail.CloseInput(true);var bounds=Bounds(detail);
        var at=Position(cell,config);var position=new Point3d(ox+at.X,oy+at.Y,point.Z);
        Clone(detail,composed,Matrix3d.Displacement(position-Point3d.Origin)*Matrix3d.Displacement(new Vector3d(-bounds.MinPoint.X,-bounds.MaxPoint.Y,0)),true,isolateResources);
       }
      }
     }
     string ready=Path.ChangeExtension(file,".ready.dwg");
     try{composed.SaveAs(ready,DwgVersion.AC1032);using(var reopened=new Database(false,true)){reopened.ReadDwgFile(ready,FileOpenMode.OpenForReadAndAllShare,false,null);reopened.CloseInput(true);if(isolateResources)ResourceNames.SeedExport(reopened,target);Clone(reopened,target,Matrix3d.Identity,isolateResources:isolateResources);}}
     finally{if(File.Exists(ready))File.Delete(ready);}
    }
   }
   finally{if(File.Exists(file))File.Delete(file);}
  }
  static void Clone(Database source,Database target,Matrix3d transform,bool asBlock=false,bool isolateResources=false)
  {
   var created=new HashSet<ObjectId>();bool success=false;var previous=HostApplicationServices.WorkingDatabase;
   try
   {
    HostApplicationServices.WorkingDatabase=target;
    ObjectId[] model;
    using(var read=source.TransactionManager.StartOpenCloseTransaction())
    {ResourceNames.Verify(source,read,target);model=((BlockTableRecord)read.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(source),OpenMode.ForRead)).Cast<ObjectId>().ToArray();}
    {
     ObjectId owner=SymbolUtilityServices.GetBlockModelSpaceId(target);
     if(asBlock)using(var tx=target.TransactionManager.StartTransaction()){var table=(BlockTable)tx.GetObject(target.BlockTableId,OpenMode.ForWrite);var def=new BlockTableRecord{Name="BS_FRAMED_DETAIL_"+Guid.NewGuid().ToString("N")};table.Add(def);tx.AddNewlyCreatedDBObject(def,true);owner=def.ObjectId;created.Add(owner);tx.Commit();}
     using(var map=new IdMapping())
     {
      try{source.WblockCloneObjects(new ObjectIdCollection(model),owner,map,DuplicateRecordCloning.Ignore,false);}
      finally{foreach(IdPair pair in map)if(pair.IsCloned)created.Add(pair.Value);}
      using(var tx=target.TransactionManager.StartTransaction())
      {
       if(asBlock){var space=(BlockTableRecord)tx.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(target),OpenMode.ForWrite);var reference=new BlockReference(Point3d.Origin,owner);reference.TransformBy(transform);space.AppendEntity(reference);tx.AddNewlyCreatedDBObject(reference,true);created.Add(reference.ObjectId);}
       else foreach(ObjectId id in model){var entity=(Entity)tx.GetObject(map[id].Value,OpenMode.ForWrite);Transform(entity,tx,transform);}
       CadEngine.Evaluate(target,tx,model.Select(id=>map[id].Value));tx.Commit();
      }
     }
    }
    success=true;
   }
   catch(ResourceConflictException){throw;}
   catch(Exception ex){throw new InvalidOperationException("Chèn khung / chi tiết từ "+source.Filename+": "+ex.Message,ex);}
   finally{try{if(!success)using(var tx=target.TransactionManager.StartTransaction()){foreach(var id in created.Reverse())if(id.IsValid&&!id.IsErased)try{tx.GetObject(id,OpenMode.ForWrite).Erase();}catch(Autodesk.AutoCAD.Runtime.Exception){}tx.Commit();}}finally{HostApplicationServices.WorkingDatabase=previous;}}
  }
 }
 internal sealed class DetailFrameWindow:Window
 {
  internal DetailFrameSettings Settings;
  internal DetailFrameWindow(Panel panel,DetailFrameSettings settings,IList<Job> jobs=null,string directory=null)
  {
   Settings=Plan.Copy(settings);Title=jobs==null?"Khung trình bày chi tiết":"Xem trước bố cục chi tiết";Width=950;Height=730;Resources=panel.Resources;Background=panel.Background;Foreground=panel.Foreground;
   var body=new DockPanel{Margin=new Thickness(12)};Content=body;var fields=new WrapPanel();DockPanel.SetDock(fields,Dock.Top);body.Children.Add(fields);
   var enabled=new CheckBox{Content="Dùng khung",IsChecked=Settings.Enabled,Margin=new Thickness(5)};fields.Children.Add(enabled);
   var direction=new ComboBox{ItemsSource=new[]{"Xếp khung sang phải","Xếp khung xuống dưới"},SelectedIndex=Settings.Horizontal?0:1,Margin=new Thickness(5)};fields.Children.Add(direction);
   Panel.Number(fields,"Lề mỗi ô",Settings.Margin,n=>Settings.Margin=n);Panel.Number(fields,"Khoảng cách khung",Settings.Gap,n=>Settings.Gap=n);
   var error=new TextBlock{TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(error,Dock.Bottom);body.Children.Add(error);var actions=new WrapPanel();DockPanel.SetDock(actions,Dock.Bottom);body.Children.Add(actions);
   var canvas=new Canvas{Background=Brushes.Transparent};body.Children.Add(new ScrollViewer{Content=canvas,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   void Preview()
   {
    canvas.Children.Clear();var cells=jobs==null?new List<DetailCell>():DetailFrames.Layout(Settings,jobs,directory);int count=Math.Max(1,cells.Select(c=>c.Sheet+1).DefaultIfEmpty(1).Max());
    WPoint Sheet(int i)=>new WPoint(Settings.Horizontal?i*(Settings.Width+Settings.Gap):0,Settings.Horizontal?0:i*(Settings.Height+Settings.Gap));
    var bounds=new Rect(0,0,Math.Max(1,Settings.Width),Math.Max(1,Settings.Height));
    for(int i=0;i<count;i++){var at=Sheet(i);bounds.Union(new Rect(at.X,at.Y,Settings.Width,Settings.Height));}
    foreach(var cell in cells){var sheet=Sheet(cell.Sheet);var at=DetailFrames.Position(cell,Settings);bounds.Union(new Rect(sheet.X+at.X,sheet.Y-at.Y,cell.DrawingWidth,cell.DrawingHeight));}
    double zoom=Math.Min(800/Math.Max(1,bounds.Width),480/Math.Max(1,bounds.Height));canvas.Width=bounds.Width*zoom+40;canvas.Height=bounds.Height*zoom+40;
    void Rect(double x,double y,double w,double h,Brush brush){var shape=new System.Windows.Shapes.Rectangle{Width=w*zoom,Height=h*zoom,Stroke=brush,StrokeThickness=1};Canvas.SetLeft(shape,20+(x-bounds.Left)*zoom);Canvas.SetTop(shape,20+(y-bounds.Top)*zoom);canvas.Children.Add(shape);}
    for(int i=0;i<count;i++){var at=Sheet(i);Rect(at.X,at.Y,Settings.Width,Settings.Height,Brushes.SlateGray);}
    foreach(var cell in cells){var sheet=Sheet(cell.Sheet);double top=sheet.Y-cell.Y;Rect(sheet.X+cell.X,top,cell.Width,cell.Height,Brushes.Cyan);var at=DetailFrames.Position(cell,Settings);var drawing=new DetailCellSketch{Cell=cell,Zoom=zoom,Width=cell.DrawingWidth*zoom,Height=cell.DrawingHeight*zoom};Canvas.SetLeft(drawing,20+(sheet.X+at.X-bounds.Left)*zoom);Canvas.SetTop(drawing,20+(sheet.Y-at.Y-bounds.Top)*zoom);canvas.Children.Add(drawing);var label=new TextBlock{Text=cell.Job.Code+" · SL "+cell.Job.Values["Q"],Foreground=Brushes.White};Canvas.SetLeft(label,25+(sheet.X+cell.X-bounds.Left)*zoom);Canvas.SetTop(label,25+(top-bounds.Top)*zoom);canvas.Children.Add(label);}
    error.Text=jobs==null?"Dầm chính: 1 × 2 ô. Dầm phụ: 3 × 2 ô. Khung và vùng trình bày được lưu cùng mặt bằng trong DWG.":cells.Count+" loại dầm · "+count+" khung · Giữ nguyên tỷ lệ. "+cells.Count(c=>c.Overflow)+" chi tiết vượt ô vẫn được xuất.";
   }
   void Button(string text,Action run){var b=new Button{Content=text,Margin=new Thickness(4)};actions.Children.Add(b);b.Click+=(s,e)=>{try{Settings.Enabled=enabled.IsChecked==true;Settings.Horizontal=direction.SelectedIndex==0;run();}catch(Exception ex){error.Text=ex.Message;}};}
   Button("Kiểm tra / xem trước",Preview);Button(jobs==null?"Lưu cấu hình":"Chèn theo bố cục này",()=>{if(Settings.Enabled){if(string.IsNullOrEmpty(Settings.Drawing))throw new InvalidOperationException("Chưa chọn block khung và vùng trình bày.");DetailFrames.Layout(Settings,jobs??new List<Job>(),directory);}DialogResult=true;});Button("Đóng",()=>Close());try{Preview();}catch(Exception ex){error.Text=ex.Message;}
  }
 }
 internal sealed class DetailCellSketch:FrameworkElement
 {
  internal DetailCell Cell;internal double Zoom;
  protected override void OnRender(DrawingContext context)
  {
   var pen=new Pen(Brushes.LightSkyBlue,.7);double scale=Cell.Scale*Zoom;
   foreach(var line in Cell.Sketch??new List<Segment>())context.DrawLine(pen,new WPoint((line.X1-Cell.MinX)*scale,(Cell.MaxY-line.Y1)*scale),new WPoint((line.X2-Cell.MinX)*scale,(Cell.MaxY-line.Y2)*scale));
  }
 }
}
