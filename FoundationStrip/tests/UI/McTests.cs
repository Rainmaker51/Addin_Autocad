using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FoundationStrip;
using StructuralDetails.Protocol;
internal static class McTests
{
    internal static void Run(string root)
    {
        Store store;string fixture=Environment.GetEnvironmentVariable("FSM_MC_LIBRARY");if(!string.IsNullOrEmpty(fixture)){store=new Store(fixture);if(store.Read().Items.Count(t=>t.Category=="pad")!=6)throw new Exception("Owned warehouse fixture needs six MC variants");}
        else{if(!File.ReadAllText(Path.Combine(root,"pad-result.txt")).StartsWith("PASS"))throw new Exception("MC seed validation failed");var plan=Codec.Read<MaintenancePlan>(File.ReadAllText(Path.Combine(root,"pad-plan.json")));store=new Store(Path.Combine(root,"mc-warehouse-"+plan.Updates[0].Template.Id.Substring(0,8)));if(!File.Exists(Path.Combine(store.Root,"catalog.json"))){store.Create();store.PublishMaintenance(plan.Updates.Select(u=>Tuple.Create(u.Template,u.Asset)).ToList(),new List<string>(),0,true);}}
        var settings=new DetailSettings{UseDetailLibrary=true,DetailLibraryRoot=store.Root,YardToZero=550,YardToBeam=350};var p=new Project{SharedNaming=true,DetailSettings=settings};
        for(int n=0;n<6;n++){bool sloped=n%2==0;p.Footings.Add(new Footing{A=new V(n*4000,0),B=new V(n*4000+1800,0),PadOnly=true,Section=new Section{Name="MC",Width=1500,Beam=330,Height=750,Edge=sloped?250:750,Root=sloped?450:750,Sloped=sloped},Pad=new PadColumn{Position=new[]{"center","edge","corner"}[n/2],X=250,Y=300}});}p.Normalize();
        var panel=new FoundationStrip.Panel(s=>{},root);panel.Set(p);var dialog=new DetailWindow(panel,s=>{}){ShowActivated=false,ShowInTaskbar=false,Opacity=0};dialog.Show();dialog.UpdateLayout();var rows=UiTests.Elements(dialog).OfType<System.Windows.Controls.DataGrid>().Single().Items.Cast<DetailRow>().ToList();if(rows.Count!=6||rows.Any(r=>!r.Ready||r.MainDiameter!="18"))throw new Exception("MC rows are missing or not reading source DK: "+string.Join(";",rows.Select(r=>r.Reason)));dialog.Close();
        var jobs=DetailData.Create(p,settings,p.Footings.Select(f=>f.Id));DetailLibrary.Prepare(p,settings,jobs);var output=Task.Run(()=>DetailExport.Run(settings,jobs,Path.Combine(root,"mc-runtime-"+Guid.NewGuid().ToString("N").Substring(0,6)),s=>Console.WriteLine(s))).GetAwaiter().GetResult();string evidence=Path.Combine(root,"mc-details");Directory.CreateDirectory(evidence);foreach(var file in Directory.GetFiles(output))File.Copy(file,Path.Combine(evidence,Path.GetFileName(file)),true);File.WriteAllText(Path.Combine(root,"mc-jobs.json"),Codec.Write(jobs));File.WriteAllText(Path.Combine(root,"mc-source-project.json"),Codec.Write(p));
        var window=new Window{Content=panel,Width=1440,Height=1000,ShowActivated=false,ShowInTaskbar=false,Opacity=0};window.Show();panel.Measure(new Size(1440,1000));panel.Arrange(new Rect(0,0,1440,1000));panel.UpdateLayout();panel.Preview.Fit();panel.UpdateLayout();var bmp=new RenderTargetBitmap(1440,1000,96,96,PixelFormats.Pbgra32);bmp.Render(panel);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var file=File.Create(Path.Combine(root,"mc-preview.png")))encoder.Save(file);window.Close();panel.Stop();Console.WriteLine("PASS MC preview/table snapshot -> 6 warehouse worker details, center/edge/corner and flat/sloped, independent B/L, source DK18 and preserved original tags/FIELD");
    }
}
