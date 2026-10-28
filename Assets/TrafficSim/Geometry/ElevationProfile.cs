using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public enum ElevationInterpolation { Linear, Smooth }
    public readonly struct ElevationKey
    {
        public double Station { get; }
        public double Height { get; }
        public double? IncomingSlope { get; }
        public double? OutgoingSlope { get; }
        public ElevationKey(double station,double height,double? incomingSlope=null,double? outgoingSlope=null)
        {
            if(Measurements.Finite(station,nameof(station))<0)throw new ArgumentOutOfRangeException(nameof(station));
            Station=station;Height=Measurements.Finite(height,nameof(height));IncomingSlope=incomingSlope.HasValue?Measurements.Finite(incomingSlope.Value,nameof(incomingSlope)):null;OutgoingSlope=outgoingSlope.HasValue?Measurements.Finite(outgoingSlope.Value,nameof(outgoingSlope)):null;
        }
    }
    /// <summary>Height at horizontal station. Smooth profiles use Hermite segments and optional one-sided gradients.</summary>
    public sealed class ElevationProfile
    {
        public IReadOnlyList<ElevationKey> Keys { get; }
        public ElevationInterpolation Interpolation { get; }
        private readonly double[] automatic;
        public ElevationProfile(IEnumerable<ElevationKey> keys,ElevationInterpolation interpolation=ElevationInterpolation.Linear)
        {
            var copy=(keys??throw new ArgumentNullException(nameof(keys))).ToArray();
            if(copy.Length==0||copy[0].Station!=0||!Enum.IsDefined(typeof(ElevationInterpolation),interpolation))throw new ArgumentException("Elevation must start at station zero with a supported interpolation.");
            for(int i=1;i<copy.Length;i++)if(copy[i].Station<=copy[i-1].Station)throw new ArgumentException("Elevation stations must strictly increase.");
            Keys=Array.AsReadOnly(copy);Interpolation=interpolation;automatic=new double[copy.Length];
            for(int i=1;i+1<copy.Length;i++)
            {double a=Secant(i-1),b=Secant(i);if(a*b<=0)continue;double x=copy[i].Station-copy[i-1].Station,y=copy[i+1].Station-copy[i].Station,w1=2*y+x,w2=y+2*x;automatic[i]=(w1+w2)/(w1/a+w2/b);}
        }
        public static ElevationProfile Constant(double height)=>new ElevationProfile(new[]{new ElevationKey(0,height)});
        private double Secant(int i)=>(Keys[i+1].Height-Keys[i].Height)/(Keys[i+1].Station-Keys[i].Station);
        public double IncomingSlope(int index)=>Interpolation==ElevationInterpolation.Smooth?Keys[index].IncomingSlope??automatic[index]:index>0?Secant(index-1):0;
        public double OutgoingSlope(int index)=>Interpolation==ElevationInterpolation.Smooth?Keys[index].OutgoingSlope??automatic[index]:index+1<Keys.Count?Secant(index):0;
        private (double a,double b,double c,double d,double length) Polynomial(int i)
        {
            var p=Keys[i];var q=Keys[i+1];double length=q.Station-p.Station;
            if(Interpolation==ElevationInterpolation.Linear)return (0,0,q.Height-p.Height,p.Height,length);
            double x=OutgoingSlope(i)*length,y=IncomingSlope(i+1)*length;return (2*p.Height-2*q.Height+x+y,-3*p.Height+3*q.Height-2*x-y,x,p.Height,length);
        }
        public double HeightAt(double station)
        {int i=Interval(station);if(i<0)return Keys[0].Height;if(i>=Keys.Count-1)return Keys.Last().Height;var p=Polynomial(i);double t=(station-Keys[i].Station)/p.length;return ((p.a*t+p.b)*t+p.c)*t+p.d;}
        public double SlopeAt(double station)=>SlopeAtSide(station,false);
        public double SlopeAtSide(double station,bool incoming)
        {
            if(Keys.Count==1){Measurements.Finite(station,nameof(station));return 0;}
            int i=Interval(station);if(i<0||station>Keys.Last().Station)return 0;
            if(incoming&&i>0&&Math.Abs(station-Keys[i].Station)<1e-8)i--;
            if(i>=Keys.Count-1)return Interpolation==ElevationInterpolation.Smooth?IncomingSlope(Keys.Count-1):0;
            var p=Polynomial(i);double t=(station-Keys[i].Station)/p.length;return ((3*p.a*t+2*p.b)*t+p.c)/p.length;
        }
        public IEnumerable<double> CriticalStations()
        {
            for(int i=0;i+1<Keys.Count;i++)
            {
                var p=Polynomial(i);double a=3*p.a,b=2*p.b,c=p.c;
                if(Math.Abs(a)<1e-14){if(Math.Abs(b)>1e-14){double t=-c/b;if(t>0&&t<1)yield return Keys[i].Station+t*p.length;}continue;}
                double d=b*b-4*a*c;if(d<0)continue;foreach(double t in new[]{(-b-Math.Sqrt(d))/(2*a),(-b+Math.Sqrt(d))/(2*a)})if(t>0&&t<1)yield return Keys[i].Station+t*p.length;
            }
        }
        public (double min,double max) HeightRange
        {get{var values=Keys.Select(k=>k.Height).Concat(CriticalStations().Select(HeightAt)).ToArray();return (values.Min(),values.Max());}}
        public double MaximumSlope
        {
            get{double result=0;for(int i=0;i+1<Keys.Count;i++){var p=Polynomial(i);double max=Math.Max(Math.Abs(p.c/p.length),Math.Abs((3*p.a+2*p.b+p.c)/p.length));if(Math.Abs(p.a)>1e-14){double t=-p.b/(3*p.a);if(t>0&&t<1)max=Math.Max(max,Math.Abs(((3*p.a*t+2*p.b)*t+p.c)/p.length));}result=Math.Max(result,max);}return result;}
        }
        public IEnumerable<double> RefinementStations(double error,int budget)
        {
            foreach(double s in CriticalStations())yield return s;
            int total=0;
            for(int i=0;i+1<Keys.Count;i++)
            {var p=Polynomial(i);double second=Math.Max(Math.Abs(2*p.b),Math.Abs(6*p.a+2*p.b))/(p.length*p.length);double needed=Math.Ceiling(p.length*Math.Sqrt(second/(8*error)));if(needed>budget||total+needed>budget)throw new ArgumentException("Profil wysokości przekracza budżet próbkowania. Złagodź profil lub podziel drogę.");int n=Math.Max(1,(int)needed);total+=n;for(int k=1;k<n;k++)yield return Keys[i].Station+p.length*k/n;}
        }
        public ElevationProfile Remap(double from,double to,Func<double,double> map,IEnumerable<double> anchors=null)
        {
            if(from<0||to<=from)throw new ArgumentException("Nieprawidłowy zakres profilu.");var stations=new[]{from,to}.Concat(Keys.Select(k=>k.Station).Concat(anchors??Array.Empty<double>()).Where(s=>s>from&&s<to)).Distinct().OrderBy(s=>s).ToArray();var mapped=stations.Select(map).ToArray();double origin=mapped[0];
            var keys=stations.Select((s,i)=>new ElevationKey(mapped[i]-origin,HeightAt(s),Interpolation==ElevationInterpolation.Smooth?(double?)(SlopeAtSide(s,true)*(i>0?(s-stations[i-1])/(mapped[i]-mapped[i-1]):1)):null,Interpolation==ElevationInterpolation.Smooth?(double?)(SlopeAtSide(s,false)*(i+1<stations.Length?(stations[i+1]-s)/(mapped[i+1]-mapped[i]):1)):null));return new ElevationProfile(keys,Interpolation);
        }
        public ElevationProfile Stretch(double oldLength,double newLength)=>Remap(0,oldLength,s=>s/oldLength*newLength);
        public ElevationProfile AddLinear(double start,double end,double length)
        {
            var p=Remap(0,length,s=>s);double slope=(end-start)/length;
            return new ElevationProfile(p.Keys.Select((k,i)=>new ElevationKey(k.Station,k.Height+start+slope*k.Station,Interpolation==ElevationInterpolation.Smooth?(double?)(p.IncomingSlope(i)+slope):null,Interpolation==ElevationInterpolation.Smooth?(double?)(p.OutgoingSlope(i)+slope):null)),Interpolation);
        }
        public ElevationProfile WithInterpolation(ElevationInterpolation value)=>new ElevationProfile(Keys.Select(k=>new ElevationKey(k.Station,k.Height)),value);
        private int Interval(double station)
        {Measurements.Finite(station,nameof(station));if(station<0)return -1;int lo=0,hi=Keys.Count;while(lo+1<hi){int mid=(lo+hi)/2;if(Keys[mid].Station<=station)lo=mid;else hi=mid;}return lo;}
    }
}
