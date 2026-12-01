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
            if(args.Length>2&&args[1]=="--library"){TestLibraryBatch(args[0],args[2]);return 0;}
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
                var adaptive=Descendants(panel).OfType<AdaptiveFields>().First();if(adaptive.Columns!=2)throw new Exception("Section fields did not adapt between two columns and one");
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
            if(!panel.EditTableValue(panel.Draft.Footings[0].Id,"diameter","22")||panel.Draft.DetailSettings.Overrides[panel.Draft.Footings[0].Id].MainDiameter!=22)throw new Exception("Main-table DK edit not shared with detail settings");
            TestComponents(panel);TestTypeDropdown(panel,args[0]);TestFilterAndBrick(panel);TestDetailWindow(panel,args[0]);
            if(panel.List.Columns.Any(c=>c.ActualWidth<70))throw new Exception("Collapsed grid column");panel.Preview.Selected.Clear();panel.Preview.SelectionChanged();if(panel.CrossCard.Visibility!=Visibility.Collapsed)throw new Exception("Unselected section card still visible");RenderPartial(panel,window,args[0]);RenderComponents(panel,args[0]);RenderSharedNaming(panel,args[0]);window.Close();panel.Stop();if(args.Length>1)TestDetailBatch(args[0],args[1]);if(!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SDK_LIBRARY_TEST_ROOT")))TestLibraryBatch(args[0],Environment.GetEnvironmentVariable("SDK_LIBRARY_TEST_ROOT"));Console.WriteLine("PASS WPF responsive fields, DataGrid commit/cancel, Undo/Redo, component presets and insertion, exact endpoint extension, orthogonal constraint and axis-line projection snap, two sizes and component/partial-axis previews, detail export dialog");return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
    static void TestTypeDropdown(FoundationStrip.Panel panel,string root)
    {
        var tabs=Descendants(panel).OfType<TabControl>().First();if(string.Join("|",tabs.Items.Cast<TabItem>().Select(t=>t.Header))!="Thông số|Quản lý loại|Thư viện")throw new Exception("Type tab order incorrect");
        var target=panel.Draft.Footings.First(f=>f.Group=="strip");var definition=DesignType.From(target);definition.Name="M-UI";definition.Section.Name=definition.Name;definition.Section.Width=1800;definition.SteelId="strip-600";definition.TallSteelId="strip-700";panel.Draft.DesignTypes.Add(definition);panel.Refresh();
        var column=panel.List.Columns.First(c=>c.SortMemberPath=="TypeDisplay");panel.List.SelectedItem=target;panel.List.ScrollIntoView(target,column);panel.List.UpdateLayout();panel.List.CurrentCell=new DataGridCellInfo(target,column);if(!panel.List.BeginEdit())throw new Exception("Type cell did not enter editing");panel.List.UpdateLayout();var editor=column.GetCellContent(target) as ComboBox;if(editor==null||!editor.Items.Cast<string>().Contains("M-UI")||editor.Items.Cast<string>().Any(name=>panel.Draft.DesignTypes.Any(t=>t.Name==name&&t.Group!="strip")))throw new Exception("Type dropdown is not category filtered");var before=Codec.Clone(target);editor.SelectedItem="M-UI";panel.CommitTable();target=panel.Draft.Footings.Single(f=>f.Id==target.Id);if(target.DesignTypeId!=definition.Id||target.Width!=1800||target.Code!=before.Code||target.Section.Side!=before.Section.Side||target.Section.Level!=before.Section.Level||(target.A-before.A).Length>.01||(target.B-before.B).Length>.01)throw new Exception("Type assignment lost route/identity/placement");
        tabs.SelectedIndex=1;panel.UpdateLayout();var image=new RenderTargetBitmap((int)panel.ActualWidth,(int)panel.ActualHeight,96,96,PixelFormats.Pbgra32);image.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var output=File.Create(Path.Combine(root,"type-manager.png")))png.Save(output);tabs.SelectedIndex=0;
        if(panel.EditTableValue(target.Id,"type","Missing type"))throw new Exception("Missing type accepted");
    }
    static void TestFilterAndBrick(FoundationStrip.Panel panel)
    {
        panel.AddBrick(new V(20000,10000),new V(25000,10000));if(!panel.Draft.Footings.Any(f=>f.Group=="brick"&&f.Code.StartsWith("MG")))throw new Exception("Brick insertion failed");var filter=(ComboBox)typeof(FoundationStrip.Panel).GetField("groupFilter",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);var snapshot=Codec.Write(panel.Draft);filter.SelectedIndex=2;if(panel.List.Items.Cast<Footing>().Any(f=>f.Group!="beam")||panel.Preview.Model.Footings.Any(f=>f.Group!="beam"))throw new Exception("Beam filter did not match preview/table");filter.SelectedIndex=5;if(panel.List.Items.Count!=1||panel.Preview.Model.Footings.Single().Group!="brick")throw new Exception("Brick filter failed");filter.SelectedIndex=0;if(snapshot!=Codec.Write(panel.Draft))throw new Exception("Filter mutated design data");
    }
    static void TestDetailWindow(FoundationStrip.Panel panel,string root)
    {
        var before=Codec.Write(panel.Draft);var dialog=new DetailWindow(panel,s=>{});dialog.ShowActivated=false;dialog.ShowInTaskbar=false;dialog.Opacity=0;dialog.Show();
        foreach(var width in new[]{1160,850}){dialog.Width=width;dialog.UpdateLayout();var grid=Descendants(dialog).OfType<DataGrid>().Single();if(grid.Columns.Count!=14||grid.Items.Count!=panel.Draft.Footings.Count(f=>!f.PadOnly))throw new Exception("Detail table does not match source");var content=(FrameworkElement)dialog.Content;content.Margin=new Thickness(0);dialog.UpdateLayout();var image=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);image.Render(content);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(Path.Combine(root,"detail-dialog-"+width+".png")))png.Save(file);}
        dialog.Close();if(before!=Codec.Write(panel.Draft))throw new Exception("Opening detail dialog mutated source");
        if(DetailExport.Quote("C:\\folder with space\\")!="\"C:\\folder with space\\\\\"")throw new Exception("Windows trailing slash quoting failed");
    }
    static void TestDetailBatch(string root,string template)
    {
        var p=new Project();for(int i=0;i<4;i++){var f=new Footing{Code="MB"+(i+1).ToString("00"),A=new V(0,i*5000),B=new V(6500,i*5000),Section=new Section{Width=new[]{1000,1200,1500,900}[i],Height=new[]{600,700,800,650}[i],Root=i==0?350:400,Side=i%2==0?0:-1}};p.Footings.Add(f);}
        p.Footings[1].Section.Side=1;
        var settings=new DetailSettings{TemplateFile=template};settings.Overrides[p.Footings[2].Id]=new DetailOverride{YardToZero=600,YardToBeam=500};settings.Overrides[p.Footings[3].Id]=new DetailOverride{YardToBeam=600,Spacing=180};p.DetailSettings=settings;
        for(int i=0;i<5;i++){
            double width=i<2?300:220;var section=Project.NewBeamPreset(i==4?"DT1":"D1");section.Beam=section.Width=width;section.Height=new[]{700,450,400,300,450}[i];section.Lean=i==1?80:100;section.Side=new[]{0,-1,0,1,0}[i];
            var f=new Footing{Code=i==4?"DM-CT":"DM"+(i+1).ToString("00"),A=new V(0,30000+i*5000),B=new V(new[]{6500,5030,4000,3250,1260}[i],30000+i*5000),BeamOnly=true,Stair=i==4,Section=section};p.Footings.Add(f);
            if(i==1)settings.Overrides[f.Id]=new DetailOverride{Spacing=180};if(i==3)settings.Overrides[f.Id]=new DetailOverride{TopLevel=-1050};
        }
        settings.SteelProfiles.Add(new SteelProfile{Id="custom-800",Name="Thử 4 thanh Ø22",MinHeight=800,MaxHeight=900,TopCount=4,BottomCount=4,MainDiameter=22});settings.Overrides[p.Footings[2].Id].SteelProfileId="custom-800";
        foreach(var brick in p.BrickProfiles){var f=new Footing{Code="MG0"+brick.Template,A=new V(0,60000+brick.Template*5000),B=new V(1510,60000+brick.Template*5000),Brick=Codec.Clone(brick),Section=new Section{Name=brick.Name,Width=brick.Width,Beam=brick.Beam,Height=brick.Height,Root=140,Edge=140,Sloped=false}};p.Footings.Add(f);}
        var duplicate=Codec.Clone(p.Footings[0]);duplicate.Id=Guid.NewGuid().ToString("N");duplicate.A+=new V(30000,0);duplicate.B+=new V(30000,0);p.Footings.Add(duplicate);
        TypeLibrary.Migrate(p);var portable=TypeLibrary.Export(p,p.DesignTypes.Select(t=>t.Id));var text=Codec.Write(portable);File.WriteAllText(Path.Combine(root,"portable-types.json"),text);var loaded=new Project();Codec.Read<TypeLibrary>(text).Import(loaded,"keep",Path.Combine(root,"type-assets"));if(loaded.DesignTypes.Count!=p.DesignTypes.Count||!File.Exists(loaded.DetailSettings.TemplateFile)||!File.ReadAllBytes(loaded.DetailSettings.TemplateFile).SequenceEqual(Convert.FromBase64String(portable.TemplateData)))throw new Exception("Portable type DWG asset did not survive import");Console.WriteLine("PASS portable type JSON contains steel and hash-verified DWG asset usable on another drawing");
        File.WriteAllText(Path.Combine(root,"detail-source-project.json"),Codec.Write(p));var jobs=DetailData.Create(p,settings,p.Footings.Select(f=>f.Id));
        var output=System.Threading.Tasks.Task.Run(()=>DetailExport.Run(settings,jobs,Path.Combine(root,"detail-runtime-final"),s=>Console.WriteLine(s))).GetAwaiter().GetResult();
        if(Directory.GetFiles(output,"*.dwg").Length!=jobs.Count||!File.Exists(Path.Combine(output,"complete.txt")))throw new Exception("Batch incomplete");
        var evidence=Path.Combine(root,"details","validated-batch");Directory.CreateDirectory(evidence);foreach(var file in Directory.GetFiles(output))File.Copy(file,Path.Combine(evidence,Path.GetFileName(file)),true);
        Console.WriteLine("PASS table snapshot → "+jobs.Count+" temporary native footing/B30/B22/stair details for current-DWG insertion, FIELD/tag/hatch checks: "+output);
    }
    static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject node){for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){var child=VisualTreeHelper.GetChild(node,i);yield return child;foreach(var descendant in Descendants(child))yield return descendant;}}
    static void TestLibraryBatch(string root,string library)
    {
        var p=new Project();var settings=new DetailSettings{UseDetailLibrary=true,DetailLibraryRoot=library};p.DetailSettings=settings;
        for(int i=0;i<5;i++){var f=new Footing{Code="MB-"+(i+1).ToString("00"),A=new V(0,i*5000),B=new V(8824,i*5000),Section=new Section{Width=i==2?1250:1200,Height=new[]{600,700,675,600,600}[i],Root=350,Side=i==0?0:1}};if(i>=3){f.Code="DM-"+(i-2).ToString("00");f.BeamOnly=true;f.Section=Project.NewBeamPreset("D1");f.Section.Beam=f.Section.Width=i==3?220:300;f.Section.Height=i==3?400:750;f.Section.Side=i==3?0:1;}p.Footings.Add(f);}
        p.Normalize();var store=DetailLibrary.Open(settings);var snapshot=store.Read();var exact=store.Select(snapshot,DetailLibrary.Query(p.Footings[0]));var fallback=store.Select(snapshot,DetailLibrary.Query(p.Footings[2]));if(!exact.Exact||fallback.Exact)throw new Exception("Library prepared/fallback selection");
        var jobs=DetailData.Create(p,settings,p.Footings.Select(f=>f.Id));DetailLibrary.Prepare(p,settings,jobs);if(jobs.Any(j=>string.IsNullOrEmpty(j.LibraryJobJson))||settings.Overrides.Values.Any(o=>o.LibraryRevision==null))throw new Exception("Pinned template revision missing");
        var panel=new FoundationStrip.Panel(s=>{},root);panel.Set(p);var dialog=new DetailWindow(panel,s=>{});dialog.ShowActivated=false;dialog.ShowInTaskbar=false;dialog.Show();
        foreach(int width in new[]{1160,850}){dialog.Width=width;dialog.UpdateLayout();var grid=Descendants(dialog).OfType<DataGrid>().Single();if(grid.Items.Count!=5||grid.ActualHeight<100||grid.Items.Cast<DetailRow>().Any(r=>!r.Ready||string.IsNullOrEmpty(r.LibraryTemplateId)))throw new Exception("Library UI template/pinned state missing");var content=(FrameworkElement)dialog.Content;var bmp=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(content);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(Path.Combine(root,"library-dialog-"+width+".png")))png.Save(f);}
        var read=(DetailSettings)typeof(DetailWindow).GetMethod("Read",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(dialog,null);if(read.Overrides.Values.Any(o=>o.LibraryRevision==null))throw new Exception("Reopening dialog lost pinned revision");dialog.Close();panel.Stop();
        var rejected=Codec.Clone(settings);rejected.DetailLibraryId=Guid.NewGuid().ToString("N");bool mismatch=false;try{DetailLibrary.Open(rejected);}catch(InvalidOperationException){mismatch=true;}if(!mismatch)throw new Exception("Library identity mismatch accepted");
        var output=System.Threading.Tasks.Task.Run(()=>DetailExport.Run(settings,jobs,Path.Combine(root,"library-runtime-3"),s=>Console.WriteLine(s))).GetAwaiter().GetResult();var evidence=Path.Combine(root,"library-details");Directory.CreateDirectory(evidence);foreach(var file in Directory.GetFiles(output))File.Copy(file,Path.Combine(evidence,Path.GetFileName(file)));
        File.WriteAllText(Path.Combine(root,"library-jobs.json"),Codec.Write(jobs));File.WriteAllText(Path.Combine(root,"library-project.json"),Codec.Write(p));Console.WriteLine("PASS independent library exact/fallback selection, pinned revisions, identity guard, five table-driven details via embedded worker");
    }
    static void TestComponents(FoundationStrip.Panel panel)
    {
        var fields=(Dictionary<string,TextBox>)typeof(FoundationStrip.Panel).GetField("componentFields",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);double stripWidth=panel.Draft.Footings[0].Width;
        fields["beam.b"].Text="240";panel.CommitComponentPresets();panel.AddComponent(new V(12000,0),new V(17000,0),"beam");if(panel.Draft.Footings.Single(f=>f.BeamOnly).Section.Beam!=240||panel.Draft.Footings[0].Width!=stripWidth)throw new Exception("Beam controls overwrite strip or ignore independent preset");
        panel.AddPad(new V(12000,5000));panel.AddComponent(new V(12000,8000),new V(15000,8000),"stair");if(panel.Draft.Footings.Count(f=>f.PadOnly)!=1||panel.Draft.Footings.Count(f=>f.Stair)!=1)throw new Exception("Pad/stair insertion failed");
        var f=new Footing{A=new V(0,0),B=new V(1000,0)};FoundationStrip.Panel.ResizeEnd(f,2,0,500,false);if(f.A.X!=-500||f.B.X!=1000)throw new Exception("Exact left extension changed wrong endpoint");FoundationStrip.Panel.ResizeEnd(f,2,0,2000,true);if(f.A.X!=-1000||f.Length!=2000)throw new Exception("Exact total length incorrect");bool rejected=false;try{FoundationStrip.Panel.ResizeEnd(f,2,0,-2500,false);}catch(InvalidOperationException){rejected=true;}if(!rejected||f.Length!=2000)throw new Exception("Inverted extension accepted");
        var ortho=Preview.Orthogonal(new V(200,8),new V(0,0));if(ortho.X!=200||ortho.Y!=0)throw new Exception("Endpoint orthogonal constraint failed");var model=new Project();model.Background.Add(new BackgroundLine{A=new V(0,0),B=new V(5000,0)});panel.Preview.Refresh(model);var snap=panel.Preview.SnapWorld(new V(2500,8),null,20);if(snap.X!=2500||snap.Y!=0)throw new Exception("Could not snap to middle of axis line");snap=panel.Preview.SnapWorld(new V(-100,8),null,20);if(snap.X!=-100||snap.Y!=8)throw new Exception("Axis snap extended beyond finite segment");panel.Preview.Refresh(panel.Draft);
        var strip=panel.Draft.Footings.First(x=>x.Group=="strip");panel.Preview.Selected=new HashSet<string>{strip.Id};panel.Preview.SelectionChanged();var before=Codec.Clone(strip);var amount=(TextBox)typeof(FoundationStrip.Panel).GetField("extendAmount",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);amount.Text="500";if(!panel.ExtendSelected(false))throw new Exception("Exact extension control failed");var after=panel.Draft.Footings.Single(x=>x.Id==strip.Id);if(Math.Abs(after.A.X-before.A.X+500)>0.01||(after.B-before.B).Length>0.01)throw new Exception("Exact extension UI changed fixed endpoint");typeof(FoundationStrip.Panel).GetMethod("History",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(panel,new object[]{false});if(Math.Abs(panel.Draft.Footings.Single(x=>x.Id==strip.Id).Length-before.Length)>0.01)throw new Exception("Exact extension Undo failed");
    }
    static void RenderPartial(FoundationStrip.Panel panel,Window window,string folder)
    {
        var lines=new List<BackgroundLine>();foreach(double x in new[]{0.0,4500,9220,13990})lines.Add(new BackgroundLine{A=new V(x,-1000),B=new V(x,7280)});foreach(double y in new[]{0.0,6280})lines.Add(new BackgroundLine{A=new V(-1000,y),B=new V(14990,y)});lines.Add(new BackgroundLine{A=new V(8800,5680),B=new V(14500,5680)});
        var grid=AxisPlan.Recognize(lines);var local=grid.Axes.Single(a=>!a.Vertical&&Math.Abs(a.A.Y-5680)<0.01);local.Label="B′";grid.Axes.Single(a=>!a.Vertical&&Math.Abs(a.A.Y-6280)<0.01).Label="B";var p=new Project{Grid=grid};grid.Rebuild(p,new Section{Name="Biên"},new Section{Name="Giữa"},110,110,false);panel.Set(p);
        if(grid.Nodes(local).Count!=2||panel.Preview.AxisMeasures().Count!=7)throw new Exception("Partial-axis preview nodes/dimensions incorrect");
        window.Width=1440;window.Height=1000;panel.Width=1440;panel.Height=1000;panel.Measure(new Size(1440,1000));panel.Arrange(new Rect(0,0,1440,1000));panel.UpdateLayout();panel.Preview.Fit();panel.UpdateLayout();var bmp=new RenderTargetBitmap(1440,1000,96,96,PixelFormats.Pbgra32);bmp.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var output=File.Create(Path.Combine(folder,"partial-grid-preview.png")))png.Save(output);
    }
    static void RenderSharedNaming(FoundationStrip.Panel panel,string folder)
    {
        var p=new Project();var top=new Footing{A=new V(0,9000),B=new V(8001,9000),Section=new Section{Side=1}};var bottom=new Footing{A=new V(0,0),B=new V(8004,0),Section=new Section{Side=-1}};var left=new Footing{A=new V(-5000,0),B=new V(-5000,6000)};var right=new Footing{A=new V(15000,0),B=new V(15000,6000)};p.Footings.AddRange(new[]{right,bottom,left,top});p.Normalize();panel.Set(p);typeof(FoundationStrip.Panel).GetMethod("Renumber",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(panel,null);if(panel.Draft.Footings.First().Id!=top.Id||panel.Draft.Footings.Count!=4||panel.Draft.Footings.Select(f=>f.Code).Distinct().Count()!=2)throw new Exception("Renumber UI does not use shared ordered codes");panel.UpdateLayout();panel.Preview.Fit();panel.UpdateLayout();var bmp=new RenderTargetBitmap(1440,1000,96,96,PixelFormats.Pbgra32);bmp.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var output=File.Create(Path.Combine(folder,"shared-codes-preview.png")))png.Save(output);
        var target=panel.Draft.Footings.Single(f=>f.Id==right.Id);var column=panel.List.Columns.First(c=>c.SortMemberPath=="MainDiameterDisplay");panel.List.SelectedItem=target;panel.List.ScrollIntoView(target,column);panel.List.UpdateLayout();panel.List.CurrentCell=new DataGridCellInfo(target,column);if(!panel.List.BeginEdit())throw new Exception("DK cell cannot edit");panel.List.UpdateLayout();var editor=column.GetCellContent(target) as TextBox;if(editor==null)throw new Exception("DK editor missing");editor.Text="22";panel.CommitTable();if(panel.Draft.Footings.Select(f=>f.Code).Distinct().Count()!=3||panel.Draft.DetailSettings.Overrides[right.Id].MainDiameter!=22)throw new Exception("DK cell commit did not split shared code");
    }
    static void RenderComponents(FoundationStrip.Panel panel,string folder)
    {
        panel.AddComponent(new V(2000,1000),new V(12000,1000),"beam");panel.AddPad(new V(16500,3000));panel.AddComponent(new V(10000,3000),new V(12500,3000),"stair");foreach(var e in Descendants(panel).OfType<Expander>()){if(Convert.ToString(e.Header)=="Tiết diện móng băng")e.IsExpanded=false;if(Convert.ToString(e.Header).StartsWith("Dầm riêng ·"))e.IsExpanded=true;}
        panel.UpdateLayout();panel.Preview.Fit();panel.UpdateLayout();var bmp=new RenderTargetBitmap(1440,1000,96,96,PixelFormats.Pbgra32);bmp.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using(var output=File.Create(Path.Combine(folder,"components-preview.png")))png.Save(output);
    }
}
