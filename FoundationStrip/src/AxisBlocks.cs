using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace FoundationStrip
{
    internal static class AxisBlocks
    {
        internal static void Read(Entity entity,Transaction tx,Matrix3d transform,string inherited,string handle,string signature,List<BackgroundLine> lines,List<Tuple<V,string>> heads,int depth=0)
        {
            if(depth>16||lines.Count>10000)throw new InvalidOperationException("Block trục quá sâu hoặc vượt 10.000 nét. Chọn phạm vi nhỏ hơn.");
            string layer=entity.Layer=="0"&&inherited!=null?inherited:entity.Layer;
            if(entity is BlockReference block){var record=(BlockTableRecord)tx.GetObject(block.BlockTableRecord,OpenMode.ForRead);if(record.IsFromExternalReference)throw new InvalidOperationException("Chưa nhận trục trong Xref. Chọn block nội bộ hoặc bind trên bản sao.");var matrix=transform*block.BlockTransform;
                var attributes=block.AttributeCollection.Cast<ObjectId>().Select(id=>tx.GetObject(id,OpenMode.ForRead)).OfType<AttributeReference>().Where(a=>ShortLabel(a.TextString)).ToList();if(attributes.Count==1){var p=block.Position.TransformBy(transform);heads.Add(Tuple.Create(new V(p.X,p.Y),attributes[0].TextString.Trim()));}
                foreach(ObjectId id in record){var child=tx.GetObject(id,OpenMode.ForRead) as Entity;if(child!=null)Read(child,tx,matrix,layer,handle,signature,lines,heads,depth+1);}return;
            }
            if(entity is Line||entity is Polyline||entity is Polyline2d){if(entity is Line axisLine&&(Math.Abs(axisLine.StartPoint.Z)>.000001||Math.Abs(axisLine.EndPoint.Z)>.000001)||entity is Polyline axisPoly&&Enumerable.Range(0,axisPoly.NumberOfVertices).Any(i=>Math.Abs(axisPoly.GetPoint3dAt(i).Z)>.000001)||entity is Polyline2d axisOld&&axisOld.Cast<ObjectId>().Select(id=>(Vertex2d)tx.GetObject(id,OpenMode.ForRead)).Any(v=>Math.Abs(v.Position.Z)>.000001))throw new InvalidOperationException("Đường tim trục phải có Z = 0.");foreach(var l in Cad.Lines(entity,tx)){var a=new Point3d(l.A.X,l.A.Y,0).TransformBy(transform);var b=new Point3d(l.B.X,l.B.Y,0).TransformBy(transform);if(Math.Abs(a.Z)>.000001||Math.Abs(b.Z)>.000001)throw new InvalidOperationException("Trục trong block phải nằm trên WCS XY, Z = 0.");lines.Add(new BackgroundLine{A=new V(a.X,a.Y),B=new V(b.X,b.Y),Handle=handle,Signature=signature,Caption=layer});}}
        }
        static bool ShortLabel(string value)=>!string.IsNullOrWhiteSpace(value)&&value.Trim().Length<=12&&value.Trim().All(c=>char.IsLetterOrDigit(c)||c=='-'||c=='\''||c=='.');
        internal static string[] ChooseLayers(Database db,Transaction tx,ObjectId[] selection,System.Windows.ResourceDictionary resources)
        {
            var lines=new List<BackgroundLine>();var heads=new List<Tuple<V,string>>();foreach(var id in selection){var e=tx.GetObject(id,OpenMode.ForRead) as Entity;if(e!=null)Read(e,tx,Matrix3d.Identity,null,e.Handle.ToString(),"",lines,heads);}
            var layers=lines.Select(l=>l.Caption).Distinct().OrderBy(x=>x).ToArray();if(layers.Length<=1)return layers;
            var form=new StackPanel{Margin=new Thickness(12)};var window=new Window{Title="Nhận trục trong CAD / block",Width=420,MaxHeight=650,SizeToContent=SizeToContent.Height,Resources=resources,Content=new ScrollViewer{Content=form},WindowStartupLocation=WindowStartupLocation.CenterScreen};window.SetResourceReference(Window.BackgroundProperty,"ToolBackground");window.SetResourceReference(Window.ForegroundProperty,"ToolText");form.Children.Add(new TextBlock{Text="Chọn các layer chứa đường tim trục. Bỏ layer tường/cột. Kiểm tra kết quả trước khi nhận.",TextWrapping=TextWrapping.Wrap});var checks=new List<CheckBox>();foreach(var layer in layers){var check=new CheckBox{Content=layer,IsChecked=layer.IndexOf("axis",StringComparison.OrdinalIgnoreCase)>=0||layer.IndexOf("truc",StringComparison.OrdinalIgnoreCase)>=0,Margin=new Thickness(0,4,0,0)};checks.Add(check);form.Children.Add(check);}var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};form.Children.Add(status);var preview=new Button{Content="Kiểm tra nhận trục"};form.Children.Add(preview);bool accepted=false;string[] result=null;preview.Click+=(s,e)=>{try{var names=checks.Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToArray();var grid=GridReader.Scan(db,tx,selection,names);status.Text=grid.Axes.Count+" trục: "+string.Join(", ",grid.Axes.Select(a=>a.Label))+". Các trục cục bộ giữ nguyên phạm vi.";}catch(Exception ex){status.Text=ex.Message;}};var ok=new Button{Content="Nhận vào preview",Margin=new Thickness(0,8,0,0)};form.Children.Add(ok);ok.Click+=(s,e)=>{try{result=checks.Where(c=>c.IsChecked==true).Select(c=>(string)c.Content).ToArray();GridReader.Scan(db,tx,selection,result);accepted=true;window.Close();}catch(Exception ex){status.Text=ex.Message;}};Autodesk.AutoCAD.ApplicationServices.Core.Application.ShowModalWindow(window);return accepted?result:null;
        }
    }
}
