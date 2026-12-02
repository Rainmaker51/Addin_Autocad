using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using FoundationStrip;
internal static class Release16Ui
{
    internal static void MergedExport(string root)
    {
        root=System.IO.Path.GetFullPath(root);var p=new Project{SharedNaming=true};p.DetailSettings.DetailLibraryRoot=System.IO.Path.Combine(root,"warehouse");p.Footings.AddRange(new[]{new Footing{A=new V(0,0),B=new V(3000,0),KeepEndpoints=true},new Footing{A=new V(3000,0),B=new V(3000,2000),KeepEndpoints=true},new Footing{A=new V(3000,2000),B=new V(5000,2000),KeepEndpoints=true}});p.Normalize();p.MergeComponents(p.Footings.Select(f=>f.Id));
        var jobs=DetailData.Create(p,p.DetailSettings,new[]{p.Footings[0].Id});DetailLibrary.Prepare(p,p.DetailSettings,jobs);if(jobs.Count!=1||jobs[0].Quantity!=1||jobs[0].Length!=7000)throw new Exception("Merged detail loses total length/single quantity");
        var output=System.Threading.Tasks.Task.Run(()=>DetailExport.Run(p.DetailSettings,jobs,System.IO.Path.Combine(root,"merged-button-runtime"),s=>Console.WriteLine(s))).GetAwaiter().GetResult();var folder=System.IO.Path.Combine(root,"merged-details");System.IO.Directory.CreateDirectory(folder);foreach(var file in System.IO.Directory.GetFiles(output))System.IO.File.Copy(file,System.IO.Path.Combine(folder,System.IO.Path.GetFileName(file)),true);System.IO.File.WriteAllText(System.IO.Path.Combine(root,"merged-jobs.json"),Codec.Write(jobs));System.IO.File.WriteAllText(System.IO.Path.Combine(root,"merged-source-project.json"),Codec.Write(p));Console.WriteLine("PASS merged bent member exports one warehouse detail with total L7000 and quantity1");
    }
    internal static void ExportButton(string root)
    {
        root=System.IO.Path.GetFullPath(root);var p=new Project();p.DetailSettings.DetailLibraryRoot=System.IO.Path.Combine(root,"warehouse");p.DetailSettings.ShowPileNote=false;
        p.Footings.Add(new Footing{Code="DM-01",A=new V(0,0),B=new V(4760,0),BeamOnly=true,Section=Project.NewBeamPreset("D1")});
        var panel=new FoundationStrip.Panel(s=>{},root);panel.Set(p);bool saved=false;var dialog=new DetailWindow(panel,s=>saved=true){ShowActivated=false,ShowInTaskbar=false,Opacity=0,CreateRun=()=>System.IO.Path.Combine(root,"button-export-runtime-"+Guid.NewGuid().ToString("N").Substring(0,6))};dialog.Show();dialog.UpdateLayout();
        var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};var deadline=DateTime.UtcNow.AddSeconds(90);
        timer.Tick+=(s,e)=>{if(!dialog.IsVisible||DateTime.UtcNow>deadline)frame.Continue=false;};timer.Start();
        UiTests.Elements(dialog).OfType<Button>().Single(b=>Equals(b.Content,"Xuất chi tiết móng")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));System.Windows.Threading.Dispatcher.PushFrame(frame);timer.Stop();
        if(dialog.BatchDirectory==null){string feedback=string.Join(" | ",UiTests.Elements(dialog).OfType<TextBlock>().Select(t=>t.Text));dialog.Close();throw new Exception("Real export button failed: "+feedback);}
        if(saved)throw new Exception("CAD settings callback ran inside modal async export");if(!dialog.Settings.ShowPileNote)throw new Exception("Legacy unchecked note setting was retained");dialog.SaveSettings();if(!saved)throw new Exception("Deferred settings callback missing");panel.Stop();
        Console.WriteLine("PASS real async export button generates native warehouse DWG and closes without writing CAD settings; settings save deferred until command resumes; original note retention enforced");
    }
    internal static void Run(FoundationStrip.Panel panel)
    {
        var saved=Codec.Clone(panel.Draft);var p=new Project();var pad=new Footing{Code="MC-01",A=new V(0,0),B=new V(1000,0),PadOnly=true,Section=new Section{Width=1000,Beam=300,Height=300,Edge=300,Root=300,Sloped=true}};p.Footings.Add(pad);panel.Set(p);
        var d=new DetailWindow(panel,s=>{throw new Exception("Dialog wrote CAD settings before returning to command context");}){ShowActivated=false,ShowInTaskbar=false,Opacity=0};d.Show();d.UpdateLayout();
        var elements=UiTests.Elements(d).ToList();if(elements.OfType<TextBlock>().Any(t=>t.Text=="Số chi tiết mỗi hàng")||elements.OfType<CheckBox>().Any(c=>Equals(c.Content,"Giữ ghi chú cọc tre gốc")))throw new Exception("Removed export options still visible");
        var grid=elements.OfType<DataGrid>().Single();var row=grid.Items.Cast<DetailRow>().Single();if(row.Ready||row.Export||!row.Reason.Contains("H=300"))throw new Exception("Degenerate sloped pad still reported valid: "+row.Reason);d.SelectAllReady();if(row.Export)throw new Exception("Select-all accepted invalid pad");d.Close();
        panel.Preview.Refresh(panel.Draft);var column=pad.ColumnOutline();var mid=(column[0]+column[1])*.5;var snapped=panel.Preview.SnapWorld(mid+new V(2,2),null,10);if((snapped-mid).Length>.01)throw new Exception("Column edge midpoint snap missing");
        var screen=(Point)typeof(Preview).GetMethod("Screen",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(panel.Preview,new object[]{(pad.A+pad.B)*.5});panel.Preview.Selected.Clear();if(panel.Preview.BeginCenterDrag(screen))throw new Exception("Unselected center grip is hittable");
        panel.Set(saved);Console.WriteLine("PASS 0.16 invalid MC row blocks export/select-all, compact export controls, column-edge snap and selection-only center grip");
    }
}
