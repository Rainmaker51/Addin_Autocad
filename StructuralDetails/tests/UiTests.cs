using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StructuralDetails;
using StructuralDetails.Protocol;
class UiTests
{
    static int checks;
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);checks++;}
    static void Reject(Action a){try{a();}catch(InvalidOperationException){checks++;return;}throw new Exception("Expected rejection");}
    [STAThread] static int Main(string[] args){try{
        string root=args[0];Directory.CreateDirectory(root);var store=new Store(Path.Combine(root,"unit-warehouse"));var c=store.Create();var t=new Template();Presets.Grid(t);t.Validate();
        Check(StructuralDetails.Protocol.Expression.Eval("(B-BD)/2",t.Source)==450,"Expression");Reject(()=>StructuralDetails.Protocol.Expression.Eval("B/0",t.Source));Reject(()=>StructuralDetails.Protocol.Expression.Eval("System.IO()",t.Source));Reject(()=>store.InRoot("../escape.dwg"));Reject(()=>store.InRoot(Path.GetFullPath("escape.dwg")));
        string asset=Path.Combine(root,"dummy.dwg");File.WriteAllText(asset,"fixture bytes");Reject(()=>store.Publish(t,asset,0,false));var published=store.Publish(t,asset,0,true);Check(store.Resolve(published).Id==t.Id,"Resolve");Reject(()=>store.Publish(t,asset,0,true));
        Check(store.Select(store.Read(),new Query{Category="strip",Form="center",B=1200,H=650,BD=300}).Exact,"Prepared width");Check(!store.Select(store.Read(),new Query{Category="strip",Form="center",B=1400,H=650,BD=300}).Exact,"Fallback");Reject(()=>store.Select(store.Read(),new Query{Category="strip",Form="center",B=1200,H=700,BD=300}));
        t.Name="Revision2";var next=store.Publish(t,asset,store.Read().Revision,true);Check(next.Revision==2&&File.Exists(store.InRoot(published.Asset)),"Immutable revision");store.Retire(t.Id,true,store.Read().Revision);Reject(()=>store.Resolve(published));store.Retire(t.Id,false,store.Read().Revision);Check(store.Resolve(published).Revision==1,"Pinned version");
        File.AppendAllText(store.InRoot(next.Asset),"changed");Reject(()=>store.Resolve(next));Check(store.Resolve(published).Revision==1,"Other version intact");
        var panel=new StructuralDetails.Panel(s=>{});panel.Root.Text=store.Root;panel.Reload();panel.SetDraft(t,asset);panel.Read();Check(panel.Draft.Category=="strip"&&panel.Draft.Form=="center","Localized options retain IDs");
        var window=new Window{Content=panel,ShowActivated=false,ShowInTaskbar=false,Width=1380,Height=900};window.Show();
        foreach(var size in new[]{new Size(1380,900),new Size(1000,750)}){window.Width=size.Width;window.Height=size.Height;panel.Measure(size);panel.Arrange(new Rect(size));panel.UpdateLayout();Check(panel.Preview.ActualWidth>300,"Preview width");var image=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);image.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var f=File.Create(Path.Combine(root,"library-"+size.Width+".png")))png.Save(f);}
        window.Close();File.WriteAllText(Path.Combine(root,"ui-result.txt"),"PASS "+checks+" protocol and WPF checks");Console.WriteLine("PASS "+checks+" protocol and WPF checks");return 0;
    }catch(Exception e){Console.WriteLine(e);return 1;}}
}
