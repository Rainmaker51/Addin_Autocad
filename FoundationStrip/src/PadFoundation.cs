using System;
using System.Linq;
namespace FoundationStrip
{
    public sealed class PadColumn
    {
        public string Position {get;set;}="center";
        public double X {get;set;}=220;public double Y {get;set;}=220;
        public int SideX {get;set;}=-1;public int SideY {get;set;}=1;
        [System.Web.Script.Serialization.ScriptIgnore] public string Label=>Position=="center"?"Cột giữa":Position=="edge"?"Cột mép":"Cột góc";
        public void Validate(double b,double l){if(!new[]{"center","edge","corner"}.Contains(Position)||double.IsNaN(X)||double.IsInfinity(X)||double.IsNaN(Y)||double.IsInfinity(Y)||X<100||Y<100||X>b||Y>l||Math.Abs(SideX)!=1||Math.Abs(SideY)!=1)throw new InvalidOperationException("Kiểm tra vị trí, hướng và kích thước cột móng đơn.");}
    }
    public sealed partial class Project
    {
        public PadColumn PadColumnPreset {get;set;}=new PadColumn();
    }
    public sealed partial class Footing
    {
        public PadColumn Pad {get;set;}=new PadColumn();
        public V[] ColumnOutline()
        {
            return PadRectangle(Pad.X,Pad.Y);
        }
        public V[] NeckOutline()=>PadRectangle(Math.Min(Width,Pad.X+80),Math.Min(Length,Pad.Y+80));
        V[] PadRectangle(double x,double y){var c=(A+B)*.5;if(Pad.Position!="center")c+=N*((Width-x)/2*Pad.SideX);if(Pad.Position=="corner")c+=Direction*((Length-y)/2*Pad.SideY);return new[]{c-Direction*(y/2)+N*(x/2),c+Direction*(y/2)+N*(x/2),c+Direction*(y/2)-N*(x/2),c-Direction*(y/2)-N*(x/2)};}
    }
}
