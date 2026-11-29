// Recognition algorithm adapted from Rainmaker.Axis; kept local to avoid a DLL dependency on Axis.
using System;
using System.Collections.Generic;
using System.Linq;

namespace FoundationStrip {

internal readonly struct AxisSegment
{
 internal readonly double X1,Y1,X2,Y2;
 internal AxisSegment(double x1,double y1,double x2,double y2){X1=x1;Y1=y1;X2=x2;Y2=y2;}
}
internal sealed class RecognizedAxes
{
 internal double[] X=Array.Empty<double>(),Y=Array.Empty<double>();
 internal AxisTopology Topology;
}
internal static class AxisGridRecognition
{
 // Numerical join tolerance in WCS millimetres, never a wall-thickness snap.
 internal const double Tolerance=0.01;
 internal static RecognizedAxes Read(IEnumerable<AxisSegment> source)
 {
  var segments=source.ToArray();
  if(segments.Length>10000)throw new ArgumentException("Tối đa 10.000 đoạn trục trong một lần nhận.");
  return AxisTopology.Recognize(segments);
 }

}

}
