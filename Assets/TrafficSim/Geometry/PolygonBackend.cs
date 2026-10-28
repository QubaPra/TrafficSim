using System;
using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using LibTessDotNet.Double;

namespace TrafficSim.Geometry
{
    public enum PolygonOperation { Union, Difference, Intersection }
    public sealed class PolygonMesh
    {
        public IReadOnlyList<Point2d> Vertices { get; }
        public IReadOnlyList<int> Triangles { get; }
        public PolygonMesh(IEnumerable<Point2d> vertices,IEnumerable<int> triangles)
        {Vertices=Array.AsReadOnly(vertices.ToArray());Triangles=Array.AsReadOnly(triangles.ToArray());}
    }
    /// <summary>Only adapter to pinned vendor sources. Inputs are local metres; boolean precision is 0.1 mm.</summary>
    public static class PolygonBackend
    {
        public const double PrecisionMetres=0.0001;
        private const double Scale=10000;
        private static Paths64 Paths(IEnumerable<IReadOnlyList<Point2d>> paths)
        {
            var result=new Paths64();int count=0;
            foreach(var path in paths)
            {
                if(path.Count<3)throw new ArgumentException("Kontur wymaga co najmniej trzech punktów.");
                if((count+=path.Count)>100000)throw new ArgumentException("Przekroczono budżet konturów.");
                var p=new Path64();foreach(var q in path)
                {if(double.IsNaN(q.X)||double.IsInfinity(q.X)||double.IsNaN(q.Y)||double.IsInfinity(q.Y)||Math.Abs(q.X)>1e6||Math.Abs(q.Y)>1e6)throw new ArgumentException("Backend wymaga skończonych lokalnych współrzędnych do 1000 km.");p.Add(new Point64(q.X*Scale,q.Y*Scale));}
                result.Add(p);
            }
            return result;
        }
        public static IReadOnlyList<IReadOnlyList<Point2d>> Combine(IEnumerable<IReadOnlyList<Point2d>> subject,IEnumerable<IReadOnlyList<Point2d>> clip,PolygonOperation operation)
        {
            var a=Paths(subject);var b=Paths(clip??Array.Empty<IReadOnlyList<Point2d>>());
            var result=Clipper.BooleanOp(operation==PolygonOperation.Union?ClipType.Union:operation==PolygonOperation.Difference?ClipType.Difference:ClipType.Intersection,a,b,FillRule.NonZero);
            // Canonical rotation/order makes meshes stable under input ordering and serialized reloads.
            var paths=result.Where(p=>Math.Abs(Clipper.Area(p))>1).Select(p=>
            {
                int first=Enumerable.Range(0,p.Count).OrderBy(i=>p[i].X).ThenBy(i=>p[i].Y).First();
                return (IReadOnlyList<Point2d>)Array.AsReadOnly(Enumerable.Range(0,p.Count).Select(i=>new Point2d(p[(first+i)%p.Count].X/Scale,p[(first+i)%p.Count].Y/Scale)).ToArray());
            }).OrderByDescending(p=>Math.Abs(PlanarPolygons.Area(p))).ThenBy(p=>p[0].X).ThenBy(p=>p[0].Y).ToArray();
            return Array.AsReadOnly(paths);
        }
        public static IReadOnlyList<IReadOnlyList<Point2d>> CloseGaps(IEnumerable<IReadOnlyList<Point2d>> contours,double toleranceMetres)
        {
            if(double.IsNaN(toleranceMetres)||toleranceMetres<=0||toleranceMetres>0.005)throw new ArgumentOutOfRangeException(nameof(toleranceMetres));
            var expanded=Clipper.InflatePaths(Paths(contours),toleranceMetres*Scale,JoinType.Round,EndType.Polygon);
            var closed=Clipper.InflatePaths(expanded,-toleranceMetres*Scale,JoinType.Round,EndType.Polygon);
            return Combine(closed.Where(p=>p.Count>=3).Select(p=>(IReadOnlyList<Point2d>)p.Select(q=>new Point2d(q.X/Scale,q.Y/Scale)).ToArray()),null,PolygonOperation.Union);
        }
        public static PolygonMesh Triangulate(IEnumerable<IReadOnlyList<Point2d>> contours)
        {
            var paths=contours.ToArray();if(paths.Length==0)return new PolygonMesh(Array.Empty<Point2d>(),Array.Empty<int>());
            Paths(paths);var tess=new Tess(new CheckedPool());
            foreach(var path in paths)tess.AddContour(path.Select(p=>new ContourVertex{Position=new Vec3(p.X,p.Y,0)}).ToArray());
            try{tess.Tessellate(WindingRule.NonZero,ElementType.Polygons,3,null,new Vec3(0,0,1));}
            catch(InvalidOperationException e){throw new ArgumentException("Nie można triangulować konturów.",e);}
            var vertices=tess.Vertices.Select(v=>new Point2d(v.Position.X,v.Position.Y)).ToArray();var triangles=new List<int>();
            for(int i=0;i<tess.ElementCount;i++)
            {
                int a=tess.Elements[i*3],b=tess.Elements[i*3+1],c=tess.Elements[i*3+2];if(a<0||b<0||c<0)throw new ArgumentException("Niepełny trójkąt.");
                var p=vertices[a];var q=vertices[b];var r=vertices[c];double cross=(q.X-p.X)*(r.Y-p.Y)-(q.Y-p.Y)*(r.X-p.X);
                if(Math.Abs(cross)<1e-12)continue;triangles.Add(a);triangles.Add(cross>0?c:b);triangles.Add(cross>0?b:c);
            }
            double expected=paths.Sum(PlanarPolygons.Area);double actual=0;
            for(int i=0;i<triangles.Count;i+=3)actual+=Math.Abs(PlanarPolygons.Area(new[]{vertices[triangles[i]],vertices[triangles[i+1]],vertices[triangles[i+2]]}));
            double perimeter=paths.Sum(p=>Enumerable.Range(0,p.Count).Sum(i=>{var a=p[i];var b=p[(i+1)%p.Count];return Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));}));
            if(Math.Abs(actual-Math.Abs(expected))>Math.Max(1e-7,perimeter*PrecisionMetres))throw new ArgumentException("Triangulacja nie zachowuje powierzchni w tolerancji backendu.");
            return new PolygonMesh(vertices,triangles);
        }
        // The vendor's DEBUG pool scans its entire queue on every return. Keep the
        // duplicate-return invariant, but use identity membership instead of O(n²) scans.
        private sealed class CheckedPool : DefaultPool
        {
            public override void Register<T>(ITypePool typePool)=>base.Register<T>(new CheckedTypePool<T>());
        }
        private sealed class CheckedTypePool<T> : ITypePool where T:class,Pooled<T>,new()
        {
            private readonly Queue<T> available=new Queue<T>();
            private readonly HashSet<T> members=new HashSet<T>(new IdentityComparer<T>());
            public object Get()
            {
                if(available.Count==0)return new T();
                var value=available.Dequeue();members.Remove(value);return value;
            }
            public void Return(object obj)
            {
                var value=(T)obj;if(!members.Add(value))throw new InvalidOperationException("object already pooled");available.Enqueue(value);
            }
        }
        private sealed class IdentityComparer<T> : IEqualityComparer<T> where T:class
        {
            public bool Equals(T a,T b)=>ReferenceEquals(a,b);
            public int GetHashCode(T value)=>System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
        }
    }
}
