using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
namespace StructuralDetails.Protocol
{
    internal sealed class Expression
    {
        string text;int i;Dictionary<string,double> vars;
        public static double Eval(string expression,Dictionary<string,double> values){if(string.IsNullOrWhiteSpace(expression)||expression.Length>200)throw new InvalidOperationException("Công thức trống hoặc quá dài.");var p=new Expression{text=expression,vars=values};double n=p.Sum();p.Space();if(p.i!=p.text.Length||double.IsNaN(n)||double.IsInfinity(n))throw new InvalidOperationException("Công thức không hợp lệ: "+expression);return n;}
        void Space(){while(i<text.Length&&char.IsWhiteSpace(text[i]))i++;}
        double Sum(){double n=Product();while(true){Space();if(i>=text.Length||text[i]!='+'&&text[i]!='-')return n;char op=text[i++];double b=Product();n=op=='+'?n+b:n-b;}}
        double Product(){double n=Atom();while(true){Space();if(i>=text.Length||text[i]!='*'&&text[i]!='/')return n;char op=text[i++];double b=Atom();if(op=='/'&&Math.Abs(b)<1e-12)throw new InvalidOperationException("Công thức chia cho 0.");n=op=='*'?n*b:n/b;}}
        double Atom(){Space();if(i>=text.Length)throw new InvalidOperationException("Công thức thiếu giá trị.");if(text[i]=='+'||text[i]=='-'){char c=text[i++];return (c=='-'?-1:1)*Atom();}if(text[i]=='('){i++;double n=Sum();Space();if(i>=text.Length||text[i++]!=')')throw new InvalidOperationException("Thiếu dấu đóng ngoặc.");return n;}int start=i;if(char.IsLetter(text[i])||text[i]=='_'){while(i<text.Length&&(char.IsLetterOrDigit(text[i])||text[i]=='_'))i++;string key=text.Substring(start,i-start).ToUpperInvariant();if(!vars.TryGetValue(key,out double n))throw new InvalidOperationException("Thông số chưa khai báo: "+key);return n;}while(i<text.Length&&(char.IsDigit(text[i])||text[i]=='.'))i++;if(start==i||!double.TryParse(text.Substring(start,i-start),NumberStyles.Float,CultureInfo.InvariantCulture,out double value))throw new InvalidOperationException("Chỉ dùng số, tham số, + - * / và ngoặc.");return value;}
    }
    internal sealed class AxisMap
    {
        double[] source,target;
        public AxisMap(IEnumerable<Knot> knots,Dictionary<string,double> values){var a=knots?.OrderBy(k=>k.Source).ToList();if(a==null||a.Count<2||a.Count>32)throw new InvalidOperationException("Mỗi phương cần 2–32 mốc kéo.");source=a.Select(k=>k.Source).ToArray();target=a.Select(k=>Expression.Eval(k.Target,values)).ToArray();for(int n=1;n<a.Count;n++)if(!Finite(source[n-1])||!Finite(source[n])||source[n]<=source[n-1]+1e-7||target[n]<=target[n-1]+1e-7)throw new InvalidOperationException("Mốc kéo phải tăng, không trùng hoặc đảo hình.");}
        static bool Finite(double n)=>!double.IsNaN(n)&&!double.IsInfinity(n);
        public double Map(double p){if(p<=source[0])return p+target[0]-source[0];for(int n=1;n<source.Length;n++)if(p<=source[n])return target[n-1]+(p-source[n-1])*(target[n]-target[n-1])/(source[n]-source[n-1]);return p+target.Last()-source.Last();}
    }
    internal static class Presets
    {
        public static void Grid(Template t)
        {
            var p=t.Source;double s=p["S"],b=p["B"],bd=p["BD"],h=p["H"],edge=p["T"],root=p["R"],lean=p["D"];
            var x=t.Category=="beam"||t.Category=="stair"?new[]{"-BD*S/2-OL*S","-BD*S/2","BD*S/2","BD*S/2+OR*S"}:t.Form=="edge"?new[]{"-BD*S/2","BD*S/2","(B-BD/2)*S","(B-BD/2+OH)*S"}:new[]{"(-B/2-OH)*S","-B*S/2","-BD*S/2","BD*S/2","B*S/2","(B/2+OH)*S"};
            var y=t.Category=="beam"||t.Category=="stair"?new[]{"-D*S","0","50*S","(H-50)*S","H*S"}:new[]{"-D*S","0","T*S","R*S","H*S","(H+YARDB)*S","(H+YARDB+YARD0-100)*S","(H+YARDB+YARD0)*S"};
            Func<string[],List<Knot>> make=expressions=>expressions.Select(e=>new Knot{Source=Expression.Eval(e,p),Target=e}).GroupBy(k=>Math.Round(k.Source,6)).Select(g=>g.First()).OrderBy(k=>k.Source).ToList();t.Recipe.X=make(x);t.Recipe.Y=make(y);t.Recipe.Kind="grid";
        }
    }
}
