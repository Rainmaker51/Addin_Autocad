param([Parameter(Mandatory=$true)][string]$InputFile,[Parameter(Mandatory=$true)][string]$OutputFile,[int]$Width=1800,[int]$Height=1000)
$ErrorActionPreference='Stop'
Add-Type -ReferencedAssemblies System.Drawing,System.Web.Extensions -TypeDefinition @'
using System;using System.IO;using System.Collections.Generic;using System.Drawing;using System.Drawing.Drawing2D;using System.Web.Script.Serialization;
public static class BeamPlot {
 public static void Render(string input,string output,int width,int height){
 var parser=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};var data=(Dictionary<string,object>)parser.DeserializeObject(File.ReadAllText(input));
 var shapes=(object[])data["Shapes"];double x0=double.MaxValue,y0=double.MaxValue,x1=double.MinValue,y1=double.MinValue;
 foreach(Dictionary<string,object> s in shapes){var pp=(string)s["Type"]=="Curve"?(object[])s["Points"]:new object[]{s["Position"]};foreach(object[] p in pp){double x=Convert.ToDouble(p[0]),y=Convert.ToDouble(p[1]);x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}}
 double scale=Math.Min((width-40)/Math.Max(1,x1-x0),(height-40)/Math.Max(1,y1-y0));
 using(var bitmap=new Bitmap(width,height))using(var g=Graphics.FromImage(bitmap))using(var pen=new Pen(Color.LightGray,1))using(var brush=new SolidBrush(Color.LightSkyBlue)){
 g.Clear(Color.FromArgb(16,23,32));g.SmoothingMode=SmoothingMode.AntiAlias;
 foreach(Dictionary<string,object> shape in shapes){if((string)shape["Type"]=="Curve"){
 var points=new List<PointF>();foreach(object[] p in (object[])shape["Points"]){double x=Convert.ToDouble(p[0]),y=Convert.ToDouble(p[1]);points.Add(new PointF((float)(20+(x-x0)*scale),(float)(20+(y1-y)*scale)));}if(points.Count>1)g.DrawLines(pen,points.ToArray());
 }else{var p=(object[])shape["Position"];double x=Convert.ToDouble(p[0]),y=Convert.ToDouble(p[1]);float h=(float)Math.Max(7,Math.Min(45,Convert.ToDouble(shape["Height"])*scale));using(var font=new Font("Arial",h,FontStyle.Regular,GraphicsUnit.Pixel)){g.DrawString(((string)shape["Text"]).Replace("%%C",((char)216).ToString()).Replace("%%c",((char)216).ToString()),font,brush,(float)(20+(x-x0)*scale),(float)(20+(y1-y)*scale)-h);}}}
 bitmap.Save(output,System.Drawing.Imaging.ImageFormat.Png);}
 }
}
'@
[BeamPlot]::Render([IO.Path]::GetFullPath($InputFile),[IO.Path]::GetFullPath($OutputFile),$Width,$Height)
