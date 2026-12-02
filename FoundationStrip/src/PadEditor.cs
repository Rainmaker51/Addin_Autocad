using System;
using System.Windows;
using System.Windows.Controls;
namespace FoundationStrip
{
    internal sealed partial class Panel
    {
        readonly ComboBox padPosition=new ComboBox{ItemsSource=new[]{"Cột giữa","Cột mép","Cột góc"},SelectedIndex=0};
        readonly ComboBox padShape=new ComboBox{ItemsSource=new[]{"Đế không vát","Đế vát"},SelectedIndex=0};
        readonly ComboBox padSideX=new ComboBox{ItemsSource=new[]{"Mép trái","Mép phải"},SelectedIndex=0},padSideY=new ComboBox{ItemsSource=new[]{"Góc phía đầu A","Góc phía cuối B"},SelectedIndex=1};
        void BuildPadControls(AdaptiveFields cells)
        {
            cells.Add("Dạng đế",padShape);cells.Add("Vị trí cột",padPosition);cells.Add("Phía cột theo B",padSideX);cells.Add("Phía cột theo L",padSideY);
            foreach(var pair in new System.Collections.Generic.Dictionary<string,ComboBox>{{"shape",padShape},{"position",padPosition},{"sidex",padSideX},{"sidey",padSideY}}){var key=pair.Key;pair.Value.SelectionChanged+=(s,e)=>{if(!loading){componentEdited=true;componentTouched.Add("pad."+key);}};}
        }
        PadColumn ReadPad()=>new PadColumn{Position=new[]{"center","edge","corner"}[padPosition.SelectedIndex],X=ComponentNumber("pad","cx"),Y=ComponentNumber("pad","cy"),SideX=padSideX.SelectedIndex==0?-1:1,SideY=padSideY.SelectedIndex==0?-1:1};
        void WritePad(PadColumn column,Section section){bool prior=loading;loading=true;padPosition.SelectedIndex=Array.IndexOf(new[]{"center","edge","corner"},column.Position);padShape.SelectedIndex=section.Sloped?1:0;padSideX.SelectedIndex=column.SideX<0?0:1;padSideY.SelectedIndex=column.SideY<0?0:1;componentFields["pad.cx"].Text=column.X.ToString(System.Globalization.CultureInfo.InvariantCulture);componentFields["pad.cy"].Text=column.Y.ToString(System.Globalization.CultureInfo.InvariantCulture);componentFields["pad.edge"].Text=section.Edge.ToString(System.Globalization.CultureInfo.InvariantCulture);componentFields["pad.root"].Text=section.Root.ToString(System.Globalization.CultureInfo.InvariantCulture);loading=prior;}
    }
}
