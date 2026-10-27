using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class JunctionGeometry
    {
        public IReadOnlyList<WorldPoint> Outline { get; }
        public IReadOnlyList<int> Triangles { get; }
        public IReadOnlyList<int> BorderEdges { get; }
        public IReadOnlyDictionary<EntityId,AlignmentTable> Paths { get; }
        public Bounds3 Bounds { get; }
        private JunctionGeometry(List<WorldPoint> outline,int[] triangles,List<int> borders,Dictionary<EntityId,AlignmentTable> paths)
        {
            Outline=outline.AsReadOnly();Triangles=Array.AsReadOnly(triangles);BorderEdges=borders.AsReadOnly();Paths=new System.Collections.ObjectModel.ReadOnlyDictionary<EntityId,AlignmentTable>(paths);
            Bounds=new Bounds3(new WorldPoint(outline.Min(p=>p.X),outline.Min(p=>p.Y),outline.Min(p=>p.Z)),new WorldPoint(outline.Max(p=>p.X),outline.Max(p=>p.Y),outline.Max(p=>p.Z)));
        }
        public static JunctionGeometry Build(TJunction junction,IReadOnlyDictionary<EntityId,Road> roads)
        {
            JunctionRules.ValidateReferences(junction,roads);
            var p=junction.Settings;double r=p.Radius,w=p.HalfWidth;var outline=new List<WorldPoint>();var borders=new List<int>();
            void Add(double x,double z,bool edgeFromPrevious)
            {if(edgeFromPrevious&&outline.Count>0)borders.Add(outline.Count-1);outline.Add(p.Transform(junction.Centre,x,z));}
            Add(-r,w,false);Add(r,w,true);Add(r,-w,false);
            for(int i=1;i<=16;i++){double a=i*Math.PI/32;Add(r-(r-w)*Math.Sin(a),-r+(r-w)*Math.Cos(a),true);}
            Add(-w,-r,false);
            for(int i=1;i<=16;i++){double a=i*Math.PI/32;Add(-r+(r-w)*Math.Cos(a),-r+(r-w)*Math.Sin(a),true);}
            var polygon=outline.Select(q=>new Point2d(q.X-junction.Centre.X,q.Z-junction.Centre.Z)).ToArray();var triangles=PlanarPolygons.Triangulate(polygon);
            var paths=new Dictionary<EntityId,AlignmentTable>();
            foreach(var movement in junction.Movements)
            {
                var a=new RoadEndpointEditing.EndFrame(roads[movement.From.RoadId],movement.From.End);var b=new RoadEndpointEditing.EndFrame(roads[movement.To.RoadId],movement.To.End);
                var axis=AlignmentTable.Build(movement.Path,tolerance:new GeometryToleranceProfile(0.02,1));
                if(Vector3d.Between(axis.PointAt(0),a.Port(movement.From.LaneId)).Length>0.001||Vector3d.Between(axis.PointAt(movement.Path.Segments.Count),b.Port(movement.To.LaneId)).Length>0.001||
                    Vector3d.Dot(axis.AxisDerivative(0).Normalized,a.Tangent*-1)<0.999||Vector3d.Dot(axis.AxisDerivative(movement.Path.Segments.Count).Normalized,b.Tangent)<0.999)
                    throw new ArgumentException("Ruch skrzyżowania nie pasuje do pozycji lub stycznych wlotu.");
                foreach(var sample in axis.Samples)
                {
                    if(Math.Abs(sample.Point.Y-junction.Centre.Y)>0.001)throw new ArgumentException("Pierwszy wariant T wymaga wspólnej płaskiej wysokości.");
                    if(!PlanarPolygons.ContainsOrNear(polygon,new Point2d(sample.Point.X-junction.Centre.X,sample.Point.Z-junction.Centre.Z),0.005))throw new ArgumentException("Przebieg pasa wychodzi poza nawierzchnię skrzyżowania.");
                    int index=Math.Min((int)sample.Parameter,movement.Path.Segments.Count-1);double t=sample.Parameter-index;
                    var d=CurveMath.Derivative(movement.Path.Segments[index],t);var dd=CurveMath.SecondDerivative(movement.Path.Segments[index],t);double speed=d.HorizontalLength;
                    if(speed<0.01||Math.Abs(d.X*dd.Z-d.Z*dd.X)/(speed*speed*speed)>1.0/6)throw new ArgumentException("Skręt ma zbyt mały promień. Zwiększ rozmiar skrzyżowania.");
                }
                paths.Add(movement.Id,axis);
            }
            return new JunctionGeometry(outline,triangles,borders,paths);
        }
        internal static bool Overlap(IReadOnlyList<WorldPoint> a,IReadOnlyList<int> ai,IReadOnlyList<WorldPoint> b,IReadOnlyList<int> bi)
        {
            if(a.Count==0||b.Count==0)return false;
            if(a.Max(p=>p.X)<b.Min(p=>p.X)||b.Max(p=>p.X)<a.Min(p=>p.X)||a.Max(p=>p.Z)<b.Min(p=>p.Z)||b.Max(p=>p.Z)<a.Min(p=>p.Z)||a.Max(p=>p.Y)<b.Min(p=>p.Y)-0.2||b.Max(p=>p.Y)<a.Min(p=>p.Y)-0.2)return false;
            var origin=a[0];
            for(int i=0;i<ai.Count;i+=3)for(int j=0;j<bi.Count;j+=3)
            {
                var aa=new[]{a[ai[i]],a[ai[i+1]],a[ai[i+2]]};var bb=new[]{b[bi[j]],b[bi[j+1]],b[bi[j+2]]};
                if(aa.Max(p=>p.Y)<bb.Min(p=>p.Y)-0.2||bb.Max(p=>p.Y)<aa.Min(p=>p.Y)-0.2)continue;
                var x=aa.Select(p=>new Point2d(p.X-origin.X,p.Z-origin.Z)).ToArray();var y=bb.Select(p=>new Point2d(p.X-origin.X,p.Z-origin.Z)).ToArray();
                if(!PlanarPolygons.BoundsOverlap(x,y))continue;var overlap=PlanarPolygons.IntersectConvex(x,y);
                if(Math.Abs(PlanarPolygons.Area(overlap))<=0.01)continue;
                double Height(Point2d p,Point2d[] q,WorldPoint[] world)
                {
                    double denominator=(q[1].X-q[0].X)*(q[2].Y-q[0].Y)-(q[1].Y-q[0].Y)*(q[2].X-q[0].X);if(Math.Abs(denominator)<1e-12)return world[0].Y;
                    double u=((p.X-q[0].X)*(q[2].Y-q[0].Y)-(p.Y-q[0].Y)*(q[2].X-q[0].X))/denominator;
                    double v=((q[1].X-q[0].X)*(p.Y-q[0].Y)-(q[1].Y-q[0].Y)*(p.X-q[0].X))/denominator;
                    return world[0].Y+u*(world[1].Y-world[0].Y)+v*(world[2].Y-world[0].Y);
                }
                var differences=overlap.Select(p=>Height(p,x,aa)-Height(p,y,bb)).ToArray();if(differences.Min()<=0.2&&differences.Max()>=-0.2)return true;
            }
            return false;
        }
    }
    public enum JunctionConflictKind { Crossing, Merge, SharedEntry }
    public sealed class JunctionConflict
    {
        public EntityId Junction { get; }
        public EntityId First { get; }
        public EntityId Second { get; }
        public JunctionConflictKind Kind { get; }
        public Bounds3 Bounds { get; }
        public double FirstFrom { get; }
        public double FirstTo { get; }
        public double SecondFrom { get; }
        public double SecondTo { get; }
        internal JunctionConflict(EntityId junction,EntityId a,EntityId b,JunctionConflictKind kind,Bounds3 bounds,double a0,double a1,double b0,double b1)
        {Junction=junction;First=a;Second=b;Kind=kind;Bounds=bounds;FirstFrom=a0;FirstTo=a1;SecondFrom=b0;SecondTo=b1;}
    }
    public static class JunctionConflicts
    {
        private sealed class Sweep
        {
            public Point2d[] Polygon;
            public double From,To;
        }
        // Initial car envelope: 1.8 m wide and 4.5 m long. It is separate from future priority rules.
        public static IReadOnlyList<JunctionConflict> Build(TJunction junction,JunctionGeometry geometry)
        {
            var moves=junction.Movements.Where(m=>m.Enabled).OrderBy(m=>m.Id).ToArray();var sweeps=new Dictionary<EntityId,List<Sweep>>();var origin=junction.Centre;
            foreach(var move in moves)
            {
                var axis=geometry.Paths[move.Id];var list=new List<Sweep>();
                for(int i=1;i<axis.Samples.Count;i++)
                {
                    var a=axis.Samples[i-1];var b=axis.Samples[i];var d=Vector3d.Between(a.Point,b.Point).Normalized;var right=new Vector3d(d.Z,0,-d.X);
                    var start=(d*-2.25).AddTo(a.Point);var end=(d*2.25).AddTo(b.Point);
                    list.Add(new Sweep{From=a.Station,To=b.Station,Polygon=new[]{(right*-0.9).AddTo(start),(right*0.9).AddTo(start),(right*0.9).AddTo(end),(right*-0.9).AddTo(end)}.Select(p=>new Point2d(p.X-origin.X,p.Z-origin.Z)).ToArray()});
                }
                sweeps.Add(move.Id,list);
            }
            var result=new List<JunctionConflict>();
            for(int i=0;i<moves.Length;i++)for(int j=i+1;j<moves.Length;j++)
            {
                var points=new List<Point2d>();double a0=double.PositiveInfinity,a1=0,b0=double.PositiveInfinity,b1=0;
                foreach(var a in sweeps[moves[i].Id])foreach(var b in sweeps[moves[j].Id])
                {
                    if(!PlanarPolygons.BoundsOverlap(a.Polygon,b.Polygon))continue;var overlap=PlanarPolygons.IntersectConvex(a.Polygon,b.Polygon);
                    if(Math.Abs(PlanarPolygons.Area(overlap))<0.001)continue;points.AddRange(overlap);a0=Math.Min(a0,a.From);a1=Math.Max(a1,a.To);b0=Math.Min(b0,b.From);b1=Math.Max(b1,b.To);
                }
                if(points.Count==0)continue;
                var kind=RoadPorts.Same(moves[i].From,moves[j].From)?JunctionConflictKind.SharedEntry:RoadPorts.Same(moves[i].To,moves[j].To)?JunctionConflictKind.Merge:JunctionConflictKind.Crossing;
                result.Add(new JunctionConflict(junction.Id,moves[i].Id,moves[j].Id,kind,new Bounds3(new WorldPoint(origin.X+points.Min(p=>p.X),origin.Y,origin.Z+points.Min(p=>p.Y)),new WorldPoint(origin.X+points.Max(p=>p.X),origin.Y,origin.Z+points.Max(p=>p.Y))),a0,a1,b0,b1));
            }
            return result.AsReadOnly();
        }
    }
}
