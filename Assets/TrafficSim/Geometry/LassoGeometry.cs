using System;
using System.Collections.Generic;

namespace TrafficSim.Geometry
{
    public readonly struct Point2d
    {
        public readonly double X,Y;
        public Point2d(double x,double y){X=x;Y=y;}
    }
    public static class LassoGeometry
    {
        public static bool Contains(IReadOnlyList<Point2d> polygon,Point2d point)
        {
            bool inside=false;
            for(int i=0,j=polygon.Count-1;i<polygon.Count;j=i++)
            {
                var a=polygon[j];var b=polygon[i];
                if(OnSegment(a,b,point))return true;
                if((a.Y>point.Y)!=(b.Y>point.Y) && point.X<(b.X-a.X)*(point.Y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
            }
            return inside;
        }
        public static bool IntersectsTriangle(IReadOnlyList<Point2d> polygon,Point2d a,Point2d b,Point2d c)
        {
            if(polygon.Count<3)return false;
            if(Contains(polygon,a)||Contains(polygon,b)||Contains(polygon,c))return true;
            for(int i=0;i<polygon.Count;i++)
            {
                var p=polygon[i];var q=polygon[(i+1)%polygon.Count];
                if(InTriangle(p,a,b,c)||Crosses(p,q,a,b)||Crosses(p,q,b,c)||Crosses(p,q,c,a))return true;
            }
            return false;
        }
        private static double Side(Point2d a,Point2d b,Point2d p)=>(b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X);
        private static bool OnSegment(Point2d a,Point2d b,Point2d p)=>Math.Abs(Side(a,b,p))<1e-7 && p.X>=Math.Min(a.X,b.X)-1e-7 && p.X<=Math.Max(a.X,b.X)+1e-7 && p.Y>=Math.Min(a.Y,b.Y)-1e-7 && p.Y<=Math.Max(a.Y,b.Y)+1e-7;
        private static bool InTriangle(Point2d p,Point2d a,Point2d b,Point2d c)
        {if(Math.Abs(Side(a,b,c))<1e-8)return OnSegment(a,b,p)||OnSegment(b,c,p)||OnSegment(c,a,p);double x=Side(a,b,p),y=Side(b,c,p),z=Side(c,a,p);return (x>=0&&y>=0&&z>=0)||(x<=0&&y<=0&&z<=0);}
        private static bool Crosses(Point2d a,Point2d b,Point2d c,Point2d d)
        {double x=Side(a,b,c),y=Side(a,b,d),z=Side(c,d,a),w=Side(c,d,b);return x*y<0&&z*w<0||OnSegment(a,b,c)||OnSegment(a,b,d)||OnSegment(c,d,a)||OnSegment(c,d,b);}
    }
}
