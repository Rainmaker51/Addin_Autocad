using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using FoundationStrip;
internal static class UpdateUi
{
    internal static void Run(FoundationStrip.Panel panel,string root)
    {
        var snapshot=Codec.Clone(panel.Draft);var names=UiTests.Elements(panel).OfType<Button>().Select(b=>Convert.ToString(b.Content)).ToList();
        if(!names.Contains("Lấy tuyến CAD")||!names.Contains("Di chuyển mặt bằng")||names.Any(n=>new[]{"Di chuyển","Dịch nhãn","Đảo phía móng gạch","Đặt vị trí CAD"}.Contains(n)))throw new Exception("Outdated toolbar actions remain");
        foreach(string group in new[]{"strip","beam","stair","brick"}){
            panel.Preview.Selected.Clear();panel.EnsureDrawTypes(group);var t=panel.Draft.DesignTypes.First(x=>x.Group==group);panel.UseDrawType(t);panel.DrawReference=1;panel.ImportGroup=group;int count=panel.Draft.Footings.Count;
            panel.ImportLines(new[]{new BackgroundLine{A=new V(90000,10000),B=new V(95000,10000)}});var f=panel.Draft.Footings.Single(x=>x.A.X>89000&&x.B.X<96000);if(f.Group!=group||Math.Abs(f.A.Y-(10000-f.Section.Beam/2))>.01)throw new Exception("CAD route category or edge reference ignored: "+group);
            typeof(FoundationStrip.Panel).GetMethod("History",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(panel,new object[]{false});if(panel.Draft.Footings.Count!=count)throw new Exception("CAD import not one undo action");
        }
        panel.DrawReference=0;panel.Preview.Refresh(panel.Draft);panel.UpdateLayout();panel.Preview.Fit();var first=panel.Draft.Footings[0];var screen=(Point)typeof(Preview).GetMethod("Screen",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(panel.Preview,new object[]{(first.A+first.B)*.5+first.Offset(first.LabelOffset)});var oldA=first.A;var oldOffset=first.LabelOffset;
        if(!panel.Preview.BeginLabelDrag(screen+new Vector(5,5)))throw new Exception("Cannot pick label directly");var world=(V)typeof(Preview).GetMethod("World",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(panel.Preview,new object[]{screen+new Vector(5,5)});panel.Preview.FinishDrag(world+new V(300,400));first=panel.Draft.Footings.Single(x=>x.Id==first.Id);if((first.A-oldA).Length>.01||(first.LabelOffset-oldOffset).Length<1)throw new Exception("Label drag moved geometry or ignored offset");
        panel.Set(snapshot);Release16Ui.Run(panel);Release17Ui.Run(panel);panel.DrawReference=0;Console.WriteLine("PASS revised toolbar, all four CAD import groups, left-edge placement, atomic import undo and direct label drag without member displacement");
    }
}
