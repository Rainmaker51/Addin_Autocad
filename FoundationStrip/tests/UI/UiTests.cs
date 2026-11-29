using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FoundationStrip;
class UiTests
{
    [STAThread] static int Main(string[] args)
    {
        try{
            var panel=new FoundationStrip.Panel(s=>{},args[0]);var p=new Project();
            p.Footings.Add(new Footing{A=new V(0,0),B=new V(8000,0),Section=new Section{Name="M1",Side=1}});
            p.Footings.Add(new Footing{A=new V(0,5000),B=new V(8000,5000),Section=new Section{Name="M1",Side=-1}});
            p.Footings.Add(new Footing{A=new V(0,-150),B=new V(0,5150),Section=new Section{Name="M2",Side=-1}});
            p.Footings.Add(new Footing{A=new V(8000,-150),B=new V(8000,5150),Section=new Section{Name="M2",Side=1}});
            p.Normalize();panel.Set(p);panel.Preview.Selected.Add(p.Footings[0].Id);panel.Preview.SelectionChanged();panel.Preview.Refresh(panel.Draft);
            var window=new Window{Content=panel,ShowActivated=false,ShowInTaskbar=false,Opacity=0,WindowStyle=WindowStyle.None,Width=1440,Height=1000};window.Show();
            var gridLines=new List<BackgroundLine>();foreach(double x in new[]{0.0,4000,8000})gridLines.Add(new BackgroundLine{A=new V(x,0),B=new V(x,5000)});foreach(double y in new[]{0.0,2500,5000})gridLines.Add(new BackgroundLine{A=new V(0,y),B=new V(8000,y)});panel.Draft.Grid=AxisPlan.Recognize(gridLines);panel.Preview.Refresh(panel.Draft);if(panel.Preview.AxisMeasures().Count!=6)throw new Exception("Axis bay/total dimensions missing");
            foreach(var size in new[]{new Size(1440,1000),new Size(1000,800)}){
                window.Width=size.Width;window.Height=size.Height;
                panel.Width=size.Width;panel.Height=size.Height;panel.Measure(size);panel.Arrange(new Rect(size));panel.UpdateLayout();panel.Preview.Fit();panel.UpdateLayout();
                if(panel.CrossCard.ActualWidth>220||panel.CrossCard.ActualHeight>190||panel.CrossCard.ActualWidth>=panel.Preview.ActualWidth/2)throw new Exception("Section card consumes a full row");
                var adaptive=Descendants(panel).OfType<AdaptiveFields>().Single();if(adaptive.Columns!=(size.Width>=1400?2:1))throw new Exception("Section fields did not adapt between two columns and one");
                var bmp=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);bmp.Render(panel);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var file=File.Create(Path.Combine(args[0],"panel-"+size.Width+".png")))png.Save(file);
            }
            panel.Change(()=>panel.Draft.Footings[2].Section.Height=900);if(!panel.Dirty)throw new Exception("Edit not dirty");
            panel.Preview.Selected.Clear();panel.Preview.Selected.Add(panel.Draft.Footings[0].Id);panel.Preview.Selected.Add(panel.Draft.Footings[2].Id);panel.Preview.SelectionChanged();
            var fields=(Dictionary<string,TextBox>)typeof(FoundationStrip.Panel).GetField("fields",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);
            int side0=panel.Draft.Footings[0].Section.Side,side2=panel.Draft.Footings[2].Section.Side;
            fields["width"].Text="1600";panel.Flush();
            if(panel.Draft.Footings[0].Section.Width!=1600||panel.Draft.Footings[2].Section.Width!=1600||panel.Draft.Footings[2].Section.Height!=900||panel.Draft.Footings[0].Section.Side!=side0||panel.Draft.Footings[2].Section.Side!=side2)throw new Exception("Batch edit overwrote unrelated fields");
            var snapshot=Codec.Write(panel.Draft);panel.Flush();if(snapshot!=Codec.Write(panel.Draft))throw new Exception("Flush mutated untouched multi-selection");
            typeof(FoundationStrip.Panel).GetMethod("History",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(panel,new object[]{false});if(panel.Draft.Footings[0].Section.Width==1600)throw new Exception("Undo failed");
            typeof(FoundationStrip.Panel).GetMethod("History",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(panel,new object[]{true});if(panel.Draft.Footings[0].Section.Width!=1600)throw new Exception("Redo failed");
            var target=panel.Draft.Footings[0];double otherWidth=panel.Draft.Footings[1].Section.Width;
            if(!panel.EditTableValue(target.Id,"beam","350")||panel.Draft.Footings[0].Section.Beam!=350||panel.Draft.Footings[1].Section.Width!=otherWidth)throw new Exception("Table edit did not isolate row");
            if(panel.EditTableValue(target.Id,"width","100")||panel.Draft.Footings[0].Section.Width!=1600)throw new Exception("Invalid table edit was accepted");
            if(panel.EditTableValue(target.Id,"code",panel.Draft.Footings[1].Code))throw new Exception("Duplicate table code accepted");if(panel.EditTableValue(target.Id,"length","5"))throw new Exception("Calculated length is editable");
            target=panel.Draft.Footings[0];var column=panel.List.Columns.First(c=>c.SortMemberPath=="Width");panel.List.SelectedItem=target;panel.List.ScrollIntoView(target,column);panel.List.UpdateLayout();panel.List.CurrentCell=new DataGridCellInfo(target,column);if(!panel.List.BeginEdit())throw new Exception("Grid could not enter edit mode");panel.List.UpdateLayout();var editor=column.GetCellContent(target) as TextBox;if(editor==null)throw new Exception("No table text editor");editor.Text="1750";panel.CommitTable();if(panel.Draft.Footings[0].Section.Width!=1750)throw new Exception("Actual DataGrid commit did not change draft");
            target=panel.Draft.Footings[0];panel.List.SelectedItem=target;panel.List.ScrollIntoView(target,column);panel.List.UpdateLayout();panel.List.CurrentCell=new DataGridCellInfo(target,column);if(!panel.List.BeginEdit())throw new Exception("Second grid edit did not start");panel.List.UpdateLayout();((TextBox)column.GetCellContent(target)).Text="1900";panel.List.CancelEdit(DataGridEditingUnit.Cell);panel.List.CancelEdit(DataGridEditingUnit.Row);panel.CommitTable();if(panel.Draft.Footings[0].Section.Width!=1750)throw new Exception("Cancelled table value changed draft");
            if(panel.List.Columns.Any(c=>c.ActualWidth<70))throw new Exception("Collapsed grid column");panel.Preview.Selected.Clear();panel.Preview.SelectionChanged();if(panel.CrossCard.Visibility!=Visibility.Collapsed)throw new Exception("Unselected section card still visible");RenderPartial(panel,window,args[0]);window.Close();panel.Stop();Console.WriteLine("PASS WPF responsive fields, compact section, axis bay/total dimensions, actual DataGrid commit/cancel, row isolation and invalid-value rollback, batch edit, Undo/Redo, two render sizes and partial-axis preview");return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
    static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject node){for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){var child=VisualTreeHelper.GetChild(node,i);yield return child;foreach(var descendant in Descendants(child))yield return descendant;}}
    static void RenderPartial(FoundationStrip.Panel panel,Window window,string folder)
    {
        var lines=new List<BackgroundLine>();foreach(double x in new[]{0.0,4500,9220,13990})lines.Add(new BackgroundLine{A=new V(x,-1000),B=new V(x,7280)});foreach(double y in new[]{0.0,6280})lines.Add(new BackgroundLine{A=new V(-1000,y),B=new V(14990,y)});lines.Add(new BackgroundLine{A=new V(8800,5680),B=new V(14500,5680)});
        var grid=AxisPlan.Recognize(lines);var local=grid.Axes.Single(a=>!a.Vertical&&Math.Abs(a.A.Y-5680)<0.01);local.Label="B′";grid.Axes.Single(a=>!a.Vertical&&Math.Abs(a.A.Y-6280)<0.01).Label="B";var p=new Project{Grid=grid};grid.Rebuild(p,new Section{Name="Biên"},new Section{Name="Giữa"},110,110,false);panel.Set(p);
        if(grid.Nodes(local).Count!=2||panel.Preview.AxisMeasures().Count!=7)throw new Exception("Partial-axis preview nodes/dimensions incorrect");
        window.Width=1440;window.Height=1000;panel.Width=1440;panel.Height=1000;panel.Measure(new Size(1440,1000));panel.Arrange(new Rect(0,0,1440,1000));panel.UpdateLayout();panel.Preview.Fit();panel.UpdateLayout();var bmp=new RenderTargetBitmap(1440,1000,96,96,PixelFormats.Pbgra32);bmp.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var output=File.Create(Path.Combine(folder,"partial-grid-preview.png")))png.Save(output);
    }
}
