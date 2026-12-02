using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using FoundationStrip;
internal static class Release17Ui
{
    internal static void Run(FoundationStrip.Panel panel)
    {
        var saved=Codec.Clone(panel.Draft);var p=new Project{SharedNaming=true};var a=new Footing{A=new V(0,0),B=new V(3000,0),Brick=BrickProfile.Defaults()[0],KeepEndpoints=true};var b=new Footing{A=new V(3000,0),B=new V(3000,4500),Brick=BrickProfile.Defaults()[0],KeepEndpoints=true};p.Footings.AddRange(new[]{a,b});p.Normalize();p.MergeComponents(new[]{a.Id,b.Id});panel.Set(p);panel.Preview.Selected=p.ExpandComponents(new[]{a.Id});panel.Preview.SelectionChanged();
        var menu=UiTests.Elements(panel).OfType<Button>().Single(v=>v.ContextMenu!=null&&v.ContextMenu.Items.OfType<MenuItem>().Any(i=>Equals(i.Header,"Bỏ gộp"))).ContextMenu;menu.Items.OfType<MenuItem>().Single(v=>Equals(v.Header,"Bỏ gộp")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(panel.Draft.Validate().Count>0||panel.Draft.Footings.Any(f=>f.MergeId!=null)||panel.Draft.Footings.Select(f=>f.Code).Distinct().Count()!=2)throw new Exception("Real unmerge button still fails for masonry");
        panel.Draft.Background.Add(new BackgroundLine{A=new V(0,0),B=new V(5000,0),Handle="owned-test"});panel.Draft.Grid=new AxisPlan();panel.ClearBackground();if(panel.Draft.Background.Count!=0||panel.Draft.Footings.Count!=2||panel.Draft.Grid==null)throw new Exception("Clear background altered members/grid");
        var chosen=panel.Draft.Footings.First();panel.Preview.Selected=panel.Draft.ExpandComponents(new[]{chosen.Id});panel.Preview.PlaceLabel(new V(2000,1500));if(panel.Draft.RepeatLabels.Count!=1||Project.LogicalMembers(panel.Draft.Footings).Count!=2)throw new Exception("Repeat-label UI changed member count");
        panel.UpdateLayout();panel.Preview.Refresh(panel.Draft);var repeat=panel.Draft.RepeatLabels.Single();var f=panel.Draft.Footings.Single(v=>v.Id==repeat.FootingId);var point=(Point)typeof(Preview).GetMethod("Screen",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(panel.Preview,new object[]{(f.A+f.B)*.5+f.Offset(repeat.Offset)});if(!panel.Preview.BeginLabelDrag(point+new Vector(2,2))||panel.Preview.SelectedRepeatLabel!=repeat.Id)throw new Exception("Cannot select/drag repeat label directly");var world=(V)typeof(Preview).GetMethod("World",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(panel.Preview,new object[]{point+new Vector(2,2)});var old=repeat.Offset;panel.Preview.FinishDrag(world+new V(100,200));if((panel.Draft.RepeatLabels.Single().Offset-old).Length<1)throw new Exception("Repeat label failed to move");
        var tabs=UiTests.Elements(panel).OfType<TabControl>().First();int oldTab=tabs.SelectedIndex;tabs.SelectedIndex=2;panel.UpdateLayout();
        if(!UiTests.Elements(panel).OfType<TextBlock>().Any(t=>t.Text=="Layer xuất block ATT")||!UiTests.Elements(panel).OfType<TextBlock>().Any(t=>t.Text.StartsWith("Layer nét chỉ Polyline")))throw new Exception("Two annotation layer selectors missing");
        tabs.SelectedIndex=oldTab;panel.UpdateLayout();
        panel.Set(saved);Console.WriteLine("PASS 0.17 real masonry unmerge, optional clear background retains grid/members, repeat-label placement/direct drag and two ATT/polyline layer roles");
    }
}
