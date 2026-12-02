using System;
using System.Collections.Generic;
using System.Linq;

namespace FoundationStrip
{
    public sealed class GridAxis
    {
        public string Key {get;set;} public string Label {get;set;} public bool SourceLabel {get;set;}
        public V A {get;set;} public V B {get;set;}
        public bool Vertical {get;set;}
    }
    public sealed class AxisPlan
    {
        public string ManagedId {get;set;} public int Revision {get;set;}
        public string Name {get;set;} public string SourceHash {get;set;}
        public string[] ScanLayers {get;set;}
        public List<OutputRef> ScanReferences {get;set;}=new List<OutputRef>();
        public List<GridAxis> Axes {get;set;}=new List<GridAxis>();
        public List<BackgroundLine> Sources {get;set;}=new List<BackgroundLine>();
        public List<V> Boundary {get;set;}=new List<V>();
        public bool SimpleColumnFaces {get;set;}
        public double ColumnHalfX {get;set;} public double ColumnHalfY {get;set;}
        public V Node(GridAxis a,GridAxis b){var p=AxisTopology.Intersect(new AxisSegment(a.A.X,a.A.Y,a.B.X,a.B.Y),new AxisSegment(b.A.X,b.A.Y,b.B.X,b.B.Y));return new V(p.x,p.y);}
        public static bool OnSegment(GridAxis axis,V p)=>V.Distance(p,axis.A,axis.B)<=0.01;
        public List<V> Nodes(GridAxis axis)=>Axes.Where(a=>a.Vertical!=axis.Vertical).Select(a=>new{axis=a,p=Node(axis,a)}).Where(n=>OnSegment(axis,n.p)&&OnSegment(n.axis,n.p)).Select(n=>n.p).OrderBy(p=>(p-axis.A).Dot((axis.B-axis.A).Unit())).ToList();
        public List<V> DefaultBoundary()
        {
            var v=Axes.Where(a=>a.Vertical).ToList();var h=Axes.Where(a=>!a.Vertical).ToList();
            if(v.Count<2||h.Count<2)throw new InvalidOperationException("Cần ít nhất hai trục mỗi phương.");
            return new List<V>{Node(v.First(),h.First()),Node(v.Last(),h.First()),Node(v.Last(),h.Last()),Node(v.First(),h.Last())};
        }
        internal static AxisPlan Recognize(List<BackgroundLine> source)
        {
            var recognized=AxisGridRecognition.Read(source.Select(l=>new AxisSegment(l.A.X,l.A.Y,l.B.X,l.B.Y)));
            var plan=new AxisPlan{Name="Lưới nhận từ CAD",Sources=source};
            double loX=recognized.X.First(),loY=recognized.Y.First();
            for(int i=0;i<recognized.X.Length;i++){var trace=recognized.Topology?.Vertical[i];plan.Axes.Add(new GridAxis{Key="X"+i,Label=(i+1).ToString(),Vertical=true,A=trace==null?new V(recognized.X[i],recognized.Y.First()):new V(loX+trace.X1,loY+trace.Y1),B=trace==null?new V(recognized.X[i],recognized.Y.Last()):new V(loX+trace.X2,loY+trace.Y2)});}
            for(int i=0;i<recognized.Y.Length;i++){var trace=recognized.Topology?.Horizontal[i];plan.Axes.Add(new GridAxis{Key="Y"+i,Label=((char)('A'+i%26)).ToString()+(i>=26?(i/26).ToString():""),Vertical=false,A=trace==null?new V(recognized.X.First(),recognized.Y[i]):new V(loX+trace.X1,loY+trace.Y1),B=trace==null?new V(recognized.X.Last(),recognized.Y[i]):new V(loX+trace.X2,loY+trace.Y2)});}
            plan.Boundary=plan.DefaultBoundary();return plan;
        }
        public static bool Inside(List<V> poly,V p)
        {
            bool inside=false;for(int i=0,j=poly.Count-1;i<poly.Count;j=i++){
                var a=poly[i];var b=poly[j];if(V.Distance(p,a,b)<0.001)return true;
                if((a.Y>p.Y)!=(b.Y>p.Y)&&p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
            }return inside;
        }
        public void ValidateBoundary(List<V> polygon)
        {
            polygon=SnapBoundary(polygon);
            if(polygon.Count<3||polygon.Any(p=>double.IsNaN(p.X)||double.IsNaN(p.Y)||double.IsInfinity(p.X)||double.IsInfinity(p.Y)))throw new InvalidOperationException("Đường bao không hợp lệ.");
            for(int i=0;i<polygon.Count;i++){
                var a=polygon[i];var b=polygon[(i+1)%polygon.Count];if((b-a).Length<1)throw new InvalidOperationException("Cạnh đường bao quá ngắn.");
                if(!Axes.Any(axis=>Math.Abs((b-a).Unit().Cross((axis.B-axis.A).Unit()))<1e-8&&Math.Abs((a-axis.A).Cross((axis.B-axis.A).Unit()))<0.01))throw new InvalidOperationException("Đường bao bố trí phải chạy theo các tuyến trục đã nhận (kể cả đoạn lõm).");
                for(int j=i+2;j<polygon.Count;j++){if(i==0&&j==polygon.Count-1)continue;var c=polygon[j];var d=polygon[(j+1)%polygon.Count];double den=(b-a).Cross(d-c);if(Math.Abs(den)<1e-9)continue;double t=(c-a).Cross(d-c)/den,s=(c-a).Cross(b-a)/den;if(t>=0&&t<=1&&s>=0&&s<=1)throw new InvalidOperationException("Đường bao tự cắt.");}
            }
            double area=0;for(int i=0;i<polygon.Count;i++)area+=polygon[i].Cross(polygon[(i+1)%polygon.Count]);if(Math.Abs(area)<1)throw new InvalidOperationException("Đường bao không có diện tích.");
        }
        public List<V> SnapBoundary(List<V> polygon)
        {
            if(polygon==null||polygon.Count<3||polygon.Any(p=>double.IsNaN(p.X)||double.IsInfinity(p.X)||double.IsNaN(p.Y)||double.IsInfinity(p.Y)))throw new InvalidOperationException("Đường bao không hợp lệ.");
            double area=0;for(int i=0;i<polygon.Count;i++)area+=polygon[i].Cross(polygon[(i+1)%polygon.Count]);if(Math.Abs(area)<1)throw new InvalidOperationException("Đường bao không có diện tích.");
            var chosen=new List<GridAxis>();
            for(int i=0;i<polygon.Count;i++){
                var a=polygon[i];var b=polygon[(i+1)%polygon.Count];if((b-a).Length<1)throw new InvalidOperationException("Cạnh đường bao quá ngắn.");var dir=(b-a).Unit();var inward=dir.Normal()*(area>0?1:-1);
                var options=Axes.Select(axis=>new{Axis=axis,D1=(axis.A-a).Dot(inward),D2=(axis.B-a).Dot(inward),Parallel=Math.Abs(dir.Cross((axis.B-axis.A).Unit()))}).Where(x=>x.Parallel<1e-6&&x.D1>=-.02&&x.D1<=110.02&&Math.Abs(x.D1-x.D2)<.02).OrderBy(x=>Math.Abs(x.D1)).ToList();
                if(options.Count==0){var nearest=Axes.Where(axis=>Math.Abs(dir.Cross((axis.B-axis.A).Unit()))<1e-4).OrderBy(axis=>Math.Abs((axis.A-a).Dot(inward))).FirstOrDefault();string detail=nearest==null?"Không có trục cùng hướng.":"Gần trục "+nearest.Label+", lệch "+Math.Abs((nearest.A-a).Dot(inward)).ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+" mm"+((nearest.A-a).Dot(inward)<-.02?" vào trong":" ra ngoài")+".";throw new InvalidOperationException("Cạnh đường bao "+(i+1)+": "+detail+" Cho phép trùng tim hoặc lệch ra ngoài tối đa 110 mm.");}
                if(options.Count>1&&Math.Abs(options[0].D1-options[1].D1)<.02&&Math.Abs((options[0].Axis.A-options[1].Axis.A).Cross(dir))>.02)throw new InvalidOperationException("Cạnh "+(i+1)+" gần nhiều trục, chọn lại đường bao.");chosen.Add(options[0].Axis);
            }
            var result=new List<V>();for(int i=0;i<chosen.Count;i++){var a=chosen[(i+chosen.Count-1)%chosen.Count];var b=chosen[i];var u=a.B-a.A;var v=b.B-b.A;double den=u.Cross(v);if(Math.Abs(den)<1e-9){var vertex=polygon[i];result.Add(b.A+v*((vertex-b.A).Dot(v)/v.Dot(v)));}else result.Add(a.A+u*((b.A-a.A).Cross(v)/den));}return result;
        }
        public List<Footing> Generate(Section edge,Section middle,double faceX,double faceY)
        {
            if(edge.Validate()!=null||middle.Validate()!=null||faceX<0||faceY<0||double.IsNaN(faceX)||double.IsNaN(faceY)||double.IsInfinity(faceX)||double.IsInfinity(faceY))throw new InvalidOperationException("Kiểm tra tiết diện và khoảng cách từ trục tới mép ngoài cột.");
            var polygon=SnapBoundary(Boundary.Count>0?Boundary:DefaultBoundary());ValidateBoundary(polygon);var result=new List<Footing>();
            foreach(var axis in Axes){var direction=(axis.B-axis.A).Unit();var normal=direction.Normal();
                var nodes=Nodes(axis);if(nodes.Count<2)continue;var coordinates=nodes.Select(p=>(p-axis.A).Dot(direction)).ToList();
                double lo=coordinates.Min(),hi=coordinates.Max();
                foreach(var vertex in polygon)if(OnSegment(axis,vertex)){double t=(vertex-axis.A).Dot(direction);if(t>=lo-0.01&&t<=hi+0.01)coordinates.Add(t);}
                var sorted=coordinates.OrderBy(t=>t).Aggregate(new List<double>(),(list,t)=>{if(list.Count==0||t-list.Last()>0.01)list.Add(t);return list;});
                for(int i=1;i<sorted.Count;i++){
                    double begin=sorted[i-1],end=sorted[i];if(end-begin<1)continue;var p=axis.A+direction*((begin+end)/2);if(!Inside(polygon,p))continue;
                    bool left=Inside(polygon,p+normal*0.1),right=Inside(polygon,p-normal*0.1);bool boundary=left!=right;
                    if(!left&&!right)continue;
                    var section=(boundary?edge:middle).Copy();section.Side=boundary?(left?1:-1):0;
                    double face=axis.Vertical?faceX:faceY;var shift=boundary?normal*(section.Side*(section.Beam/2-face)):new V();
                    var f=new Footing{A=axis.A+direction*begin+shift,B=axis.A+direction*end+shift,Section=section,Location="Trục "+axis.Label,AxisKey=axis.Key+":"+i,LabelOffset=new V(0,section.Width/2+150),DimOffset=new V(0,section.Side==0?section.Width/2+600:-section.Side*(face+1000))};
                    result.Add(f);
                }
            }
            // Adjacent intervals with the same classification form one continuous member.
            var project=new Project{Footings=result};project.Normalize();foreach(var f in project.Footings)f.AutoStamp=Stamp(f);return project.Footings;
        }
        public static string Stamp(Footing f)=>Codec.Write(new {f.A,f.B,f.Section,f.StartExtra,f.EndExtra,f.LeanStart,f.LeanEnd});
        public int Rebuild(Project project,DesignType edge,DesignType middle,double faceX,double faceY,bool overwrite)
        {
            if(edge==null||middle==null||edge.Group!="strip"||middle.Group!="strip")throw new InvalidOperationException("Chọn loại móng băng cho móng biên và móng giữa.");
            edge.Validate();middle.Validate();var e=edge.Section.Copy();e.Name=edge.Name;var m=middle.Section.Copy();m.Name=middle.Name;
            return Rebuild(project,e,m,faceX,faceY,overwrite,f=>{var type=f.Section.Side==0?middle:edge;type.Attach(f);f.LeanStart=type.LeanStart??f.LeanStart;f.LeanEnd=type.LeanEnd??f.LeanEnd;});
        }
        public int Rebuild(Project project,Section edge,Section middle,double faceX,double faceY,bool overwrite,Action<Footing> configure=null)
        {
            var generated=Generate(edge,middle,faceX,faceY);foreach(var f in generated)configure?.Invoke(f);var existing=project.Footings.Where(f=>!string.IsNullOrEmpty(f.AxisKey)).ToList();int preserved=0;
            var protectedMembers=existing.Where(o=>!overwrite&&o.AutoStamp!=Stamp(o)).Select(o=>Codec.Clone(o)).ToList();
            var next=project.Footings.Where(f=>string.IsNullOrEmpty(f.AxisKey)||f.BeamOnly||f.PadOnly).ToList();
            foreach(var f in generated){var old=existing.FirstOrDefault(o=>o.AxisKey==f.AxisKey);if(old!=null){if(!overwrite&&old.AutoStamp!=Stamp(old)){next.Add(Codec.Clone(old));preserved++;continue;}f.Id=old.Id;f.Code=old.Code;f.LabelOffset=old.LabelOffset;f.DimOffset=old.DimOffset;f.Note=old.Note;}
                else f.Code=null;project.Number(f);next.Add(f);
            }
            foreach(var old in existing.Where(o=>!generated.Any(f=>f.AxisKey==o.AxisKey)))if(!overwrite&&old.AutoStamp!=Stamp(old)){next.Add(Codec.Clone(old));preserved++;}
            project.Footings=next;project.Normalize();foreach(var old in protectedMembers){int index=project.Footings.FindIndex(f=>f.Id==old.Id);project.Footings.RemoveAll(f=>f.Id==old.Id);project.Footings.Insert(Math.Max(0,Math.Min(index,project.Footings.Count)),old);}
            foreach(var f in project.Footings.Where(f=>!string.IsNullOrEmpty(f.AxisKey)&&!protectedMembers.Any(o=>o.Id==f.Id)))f.AutoStamp=Stamp(f);
            project.SharedNaming=true;ComponentNaming.Assign(project);return preserved;
        }
    }
}
