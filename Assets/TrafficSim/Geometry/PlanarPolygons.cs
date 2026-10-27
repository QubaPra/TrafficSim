using System;
using System.Collections.Generic;
using System.Linq;

namespace TrafficSim.Geometry
{
    /// <summary>Double-precision tools for simple junction outlines and convex swept-footprint intersections.</summary>
    public static class PlanarPolygons
    {
        public static double Area(IReadOnlyList<Point2d> points)
        {double a=0;for(int i=0;i<points.Count;i++){var p=points[i];var q=points[(i+1)%points.Count];a+=p.X*q.Y-q.X*p.Y;}return a/2;}
        private static double Cross(Point2d a,Point2d b,Point2d c)=>(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);
        public static int[] Triangulate(IReadOnlyList<Point2d> outline)
        {
            if(outline.Count<3||Math.Abs(Area(outline))<1e-6)throw new ArgumentException("Obrys skrzyżowania jest zdegenerowany.");
            var indices=Enumerable.Range(0,outline.Count).ToList();double sign=Math.Sign(Area(outline));var result=new List<int>();
            while(indices.Count>3)
            {
                bool found=false;
                for(int k=0;k<indices.Count;k++)
                {
                    int a=indices[(k+indices.Count-1)%indices.Count],b=indices[k],c=indices[(k+1)%indices.Count];
                    if(Cross(outline[a],outline[b],outline[c])*sign<=1e-9)continue;
                    if(indices.Any(j=>j!=a&&j!=b&&j!=c&&Cross(outline[a],outline[b],outline[j])*sign>=-1e-9&&Cross(outline[b],outline[c],outline[j])*sign>=-1e-9&&Cross(outline[c],outline[a],outline[j])*sign>=-1e-9))continue;
                    if(sign<0)result.AddRange(new[]{a,b,c});else result.AddRange(new[]{a,c,b});
                    indices.RemoveAt(k);found=true;break;
                }
                if(!found)throw new ArgumentException("Obrys skrzyżowania przecina się lub nie daje się triangulować.");
            }
            if(sign<0)result.AddRange(indices);else result.AddRange(new[]{indices[0],indices[2],indices[1]});return result.ToArray();
        }
        public static Point2d[] IntersectConvex(IReadOnlyList<Point2d> polygon,IReadOnlyList<Point2d> clip)
        {
            var output=polygon.ToList();double sign=Math.Sign(Area(clip));
            for(int edge=0;edge<clip.Count&&output.Count>0;edge++)
            {
                var a=clip[edge];var b=clip[(edge+1)%clip.Count];var input=output;output=new List<Point2d>();var previous=input[input.Count-1];double dp=Cross(a,b,previous)*sign;
                foreach(var current in input)
                {
                    double dc=Cross(a,b,current)*sign;
                    if((dp>=-1e-9)!=(dc>=-1e-9))
                    {double t=dp/(dp-dc);output.Add(new Point2d(previous.X+(current.X-previous.X)*t,previous.Y+(current.Y-previous.Y)*t));}
                    if(dc>=-1e-9)output.Add(current);previous=current;dp=dc;
                }
            }
            return output.ToArray();
        }
        public static bool BoundsOverlap(IReadOnlyList<Point2d> a,IReadOnlyList<Point2d> b)=>
            a.Count>0&&b.Count>0&&a.Min(p=>p.X)<=b.Max(p=>p.X)&&a.Max(p=>p.X)>=b.Min(p=>p.X)&&a.Min(p=>p.Y)<=b.Max(p=>p.Y)&&a.Max(p=>p.Y)>=b.Min(p=>p.Y);
        public static bool ContainsOrNear(IReadOnlyList<Point2d> polygon,Point2d point,double tolerance)
        {
            if(LassoGeometry.Contains(polygon,point))return true;
            for(int i=0;i<polygon.Count;i++)
            {
                var a=polygon[i];var b=polygon[(i+1)%polygon.Count];double dx=b.X-a.X,dy=b.Y-a.Y,length=dx*dx+dy*dy;
                double t=length<1e-20?0:Math.Max(0,Math.Min(1,((point.X-a.X)*dx+(point.Y-a.Y)*dy)/length));
                double x=point.X-a.X-t*dx,y=point.Y-a.Y-t*dy;if(x*x+y*y<=tolerance*tolerance)return true;
            }
            return false;
        }
    }
}
