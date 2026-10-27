using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum JunctionIslandKind { Raised, Traversable, Painted }
    public enum JunctionIslandShape { Rectangle, Triangle, Circle, Ellipse }
    /// <summary>Authored contour in the junction's unrotated local X/Z frame, independent of rendering.</summary>
    public sealed class JunctionIsland
    {
        public EntityId Id { get; }
        public JunctionIslandKind Kind { get; }
        public IReadOnlyList<Point2d> Contour { get; }
        public double Height { get; }
        public VehicleAccess Access { get; }
        public static JunctionIsland Create(JunctionIslandKind kind,JunctionIslandShape shape,double width=3,double length=5)
        {
            if(!Enum.IsDefined(typeof(JunctionIslandShape),shape))throw new ArgumentException("Nieznany kształt wyspy.");
            double x=Measurements.Positive(width,"width")/2,z=shape==JunctionIslandShape.Circle?x:Measurements.Positive(length,"length")/2;Point2d[] contour;
            if(shape==JunctionIslandShape.Rectangle)contour=new[]{new Point2d(-x,-z),new Point2d(x,-z),new Point2d(x,z),new Point2d(-x,z)};
            else if(shape==JunctionIslandShape.Triangle)contour=new[]{new Point2d(-x,-z),new Point2d(x,-z),new Point2d(0,z)};
            else
            {
                int count=Math.Min(128,Math.Max(24,(int)Math.Ceiling(Math.PI/Math.Acos(1-Math.Min(0.02,Math.Max(x,z)*0.1)/Math.Max(x,z)))));count=(count+3)/4*4;
                contour=Enumerable.Range(0,count).Select(i=>new Point2d(x*Math.Cos(2*Math.PI*i/count),z*Math.Sin(2*Math.PI*i/count))).ToArray();
            }
            return new JunctionIsland(EntityId.New(),kind,contour,kind==JunctionIslandKind.Traversable?0.04:0.15);
        }
        public JunctionIsland(EntityId id,JunctionIslandKind kind,IEnumerable<Point2d> contour,double height=0.15,VehicleAccess access=VehicleAccess.Emergency)
        {
            if(id.IsEmpty||!Enum.IsDefined(typeof(JunctionIslandKind),kind))throw new ArgumentException("Niepoprawna wyspa.");
            if(Measurements.Finite(height,"island height")<0.02||height>0.5||(access&~VehicleAccess.All)!=0)throw new ArgumentException("Wysokość wyspy: 0,02–0,5 m; niepoprawna maska dostępu.");
            var points=contour?.ToArray()??throw new ArgumentNullException(nameof(contour));
            if(points.Length<3||points.Length>128)throw new ArgumentException("Kontur wyspy wymaga 3–128 punktów.");
            foreach(var p in points)if(Math.Abs(Measurements.Finite(p.X,"island X"))>300||Math.Abs(Measurements.Finite(p.Y,"island Z"))>300)throw new ArgumentException("Kontur wyspy poza lokalnym zakresem ±300 m.");
            for(int i=0;i<points.Length;i++){var a=points[i];var b=points[(i+1)%points.Length];if((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y)<0.01)throw new ArgumentException("Punkty wyspy wymagają odstępu 0,1 m.");}
            double area=PlanarPolygons.Area(points);if(Math.Abs(area)<0.1)throw new ArgumentException("Wyspa wymaga co najmniej 0,1 m².");
            var world=points.Select(p=>new WorldPoint(p.X,0,p.Y)).ToArray();if(PolylineIntersections.HasSelfIntersection(world.Append(world[0]).ToArray(),true))throw new ArgumentException("Kontur wyspy przecina sam siebie.");
            if(area<0)Array.Reverse(points);Id=id;Kind=kind;Contour=Array.AsReadOnly(points);Height=height;Access=kind==JunctionIslandKind.Traversable?access:VehicleAccess.None;
        }
        public JunctionIsland With(IEnumerable<Point2d> contour=null,JunctionIslandKind? kind=null,double? height=null,VehicleAccess? access=null)=>new JunctionIsland(Id,kind??Kind,contour??Contour,height??Height,access??Access);
        public IReadOnlyList<Point2d> LocalContour(JunctionSettings settings)
        {double a=settings.YawDegrees*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);return Array.AsReadOnly(Contour.Select(p=>new Point2d(c*p.X-s*p.Y,s*p.X+c*p.Y)).ToArray());}
    }
    public sealed class JunctionIslandGeometry
    {
        public JunctionIsland Island { get; }
        public IReadOnlyList<Point2d> Contour { get; }
        public PolygonMesh Mesh { get; }
        internal JunctionIslandGeometry(JunctionIsland island,JunctionSettings settings)
        {Island=island;Contour=island.LocalContour(settings);Mesh=PolygonBackend.Triangulate(new[]{Contour});}
        internal bool Intersects(IReadOnlyList<Point2d> swept)
        {
            if(!PlanarPolygons.BoundsOverlap(swept,Contour))return false;
            for(int i=0;i<Mesh.Triangles.Count;i+=3)
            {
                var triangle=new[]{Mesh.Vertices[Mesh.Triangles[i]],Mesh.Vertices[Mesh.Triangles[i+1]],Mesh.Vertices[Mesh.Triangles[i+2]]};
                if(PlanarPolygons.BoundsOverlap(swept,triangle)&&Math.Abs(PlanarPolygons.Area(PlanarPolygons.IntersectConvex(swept,triangle)))>1e-7)return true;
            }
            return false;
        }
    }
    public sealed class CompiledJunctionIsland
    {
        public EntityId Id { get; }
        public EntityId JunctionId { get; }
        public JunctionIslandKind Kind { get; }
        public VehicleAccess Access { get; }
        public double Height { get; }
        public IReadOnlyList<WorldPoint> Contour { get; }
        internal CompiledJunctionIsland(Junction junction,JunctionIsland island)
        {
            Id=island.Id;JunctionId=junction.Id;Kind=island.Kind;Access=island.Access;Height=island.Kind==JunctionIslandKind.Painted?0:island.Height;
            Contour=Array.AsReadOnly(island.Contour.Select(p=>junction.Settings.Transform(junction.Centre,p.X,p.Y)).ToArray());
        }
    }
    public static class JunctionIslandRules
    {
        public const double VehicleHalfWidth=0.9,VehicleHalfLength=2.25;
        public static VehicleAccess PathAccess(Junction junction,AlignmentTable axis,IReadOnlyList<JunctionIslandGeometry> islands,VehicleAccess access)
        {
            if(islands.Count==0)return access;var origin=junction.Centre;
            foreach(var sample in axis.Samples)
            {
                var f=sample.Tangent;var r=new Vector3d(f.Z,0,-f.X);var footprint=new[]{r*-VehicleHalfWidth+f*-VehicleHalfLength,r*VehicleHalfWidth+f*-VehicleHalfLength,r*VehicleHalfWidth+f*VehicleHalfLength,r*-VehicleHalfWidth+f*VehicleHalfLength}.Select(v=>{var p=v.AddTo(sample.Point);return new Point2d(p.X-origin.X,p.Z-origin.Z);}).ToArray();
                foreach(var island in islands)if(island.Intersects(footprint))access&=island.Island.Access;if(access==VehicleAccess.None)return access;
            }
            for(int i=1;i<axis.Samples.Count&&access!=VehicleAccess.None;i++)
            {
                var a=axis.Samples[i-1];var b=axis.Samples[i];var d=Vector3d.Between(a.Point,b.Point).Normalized;var right=new Vector3d(d.Z,0,-d.X);
                var start=(d*-VehicleHalfLength).AddTo(a.Point);var end=(d*VehicleHalfLength).AddTo(b.Point);
                var sweep=new[]{(right*-VehicleHalfWidth).AddTo(start),(right*VehicleHalfWidth).AddTo(start),(right*VehicleHalfWidth).AddTo(end),(right*-VehicleHalfWidth).AddTo(end)}.Select(p=>new Point2d(p.X-origin.X,p.Z-origin.Z)).ToArray();
                foreach(var island in islands)if(island.Intersects(sweep))access&=island.Island.Access;
            }
            return access;
        }
    }
}
