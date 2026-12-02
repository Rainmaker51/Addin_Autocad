using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StructuralDetails;
using StructuralDetails.Protocol;
internal static class AnnotationUiChecks
{
    internal static void Run(StructuralDetails.Panel panel,string root,Store store,string asset,Action<bool,string> check)
    {
        var annotations=new AnnotationStore(store.Root);var spec=new AnnotationTemplate{Name="Label fixture",Group="strip",BlockName="GC_MBKC",BlockHandle="1"};var original=annotations.Publish(new[]{Tuple.Create(spec,asset)},0).Single();
        panel.OpenAnnotationManager(true);panel.AnnotationList.SelectedIndex=0;panel.AnnotationName.Text="Renamed annotation";var button=Children(panel.AnnotationWindow).OfType<Button>().Single(b=>Equals(b.Content,"Lưu tên"));button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var updated=annotations.Resolve(spec.Id);check(updated.Revision==2&&updated.Name=="Renamed annotation"&&updated.AssetHash==original.AssetHash,"Real annotation rename retains stable ID and unchanged asset");
        panel.AnnotationWindow.UpdateLayout();var body=(FrameworkElement)panel.AnnotationWindow.Content;var image=new RenderTargetBitmap((int)body.ActualWidth,(int)body.ActualHeight,96,96,PixelFormats.Pbgra32);image.Render(body);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(Path.Combine(root,"annotation-manager.png")))png.Save(output);
        panel.AnnotationWindow.Close();panel.OpenAnnotationManager(true);check(panel.AnnotationList.Items.Count==1,"Annotation manager closes/reopens without duplicate visual parents");panel.AnnotationWindow.Close();
    }
    static IEnumerable<DependencyObject> Children(DependencyObject node){for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){var child=VisualTreeHelper.GetChild(node,i);yield return child;foreach(var nested in Children(child))yield return nested;}}
}
