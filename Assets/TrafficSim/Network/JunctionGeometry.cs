using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum JunctionSurfaceKind { Carriageway, Shoulder, RaisedIsland, TraversableIsland, PaintedIsland }
    public sealed class JunctionCornerShape
    {
        public EntityId FromArm { get; }
        public EntityId ToArm { get; }
        public AlignmentSegment Curve { get; }
        internal JunctionCornerShape(EntityId from,EntityId to,AlignmentSegment curve){FromArm=from;ToArm=to;Curve=curve;}
    }
    public sealed class JunctionSurface
    {
        public JunctionSurfaceKind Kind { get; }
        public IReadOnlyList<IReadOnlyList<Point2d>> Contours { get; }
        public IReadOnlyList<WorldPoint> Vertices { get; }
        public IReadOnlyList<int> Triangles { get; }
        internal JunctionSurface(JunctionSurfaceKind kind,IReadOnlyList<IReadOnlyList<Point2d>> contours,WorldPoint origin)
        {Kind=kind;Contours=contours;var mesh=PolygonBackend.Triangulate(contours);Vertices=Array.AsReadOnly(mesh.Vertices.Select(p=>new WorldPoint(origin.X+p.X,origin.Y,origin.Z+p.Y)).ToArray());Triangles=mesh.Triangles;}
    }
    public sealed class JunctionGeometry
    {
        private sealed class Cached
        {
            public Road[] Roads;
            public JunctionGeometry Validated,Unchecked;
        }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Junction,Cached> cache=new System.Runtime.CompilerServices.ConditionalWeakTable<Junction,Cached>();
        private static readonly System.Collections.Concurrent.ConcurrentQueue<WeakReference<Junction>> recent=new System.Collections.Concurrent.ConcurrentQueue<WeakReference<Junction>>();
        public IReadOnlyList<WorldPoint> Outline { get; }
        public IReadOnlyList<WorldPoint> Vertices { get; }
        public IReadOnlyList<int> Triangles { get; }
        public IReadOnlyList<IReadOnlyList<WorldPoint>> EdgeLines { get; }
        public IReadOnlyList<JunctionSurface> Surfaces { get; }
        public IReadOnlyList<JunctionCornerShape> Corners { get; }
        public IReadOnlyDictionary<EntityId,AlignmentTable> Paths { get; }
        public IReadOnlyDictionary<EntityId,AlignmentTable> CirculationPaths { get; }
        public IReadOnlyList<JunctionIslandGeometry> Islands { get; }
        public IReadOnlyDictionary<EntityId,VehicleAccess> MovementAccess { get; }
        private readonly IReadOnlyList<Point2d> carriagewayOutline;
        private readonly IReadOnlyDictionary<EntityId,VehicleAccess> laneAccess;
        public Bounds3 Bounds { get; }
        internal JunctionGeometry(WorldPoint origin,Point2d[] outline,List<List<Point2d>> lines,IReadOnlyList<IReadOnlyList<Point2d>> outer,IReadOnlyList<IReadOnlyList<Point2d>> core,Dictionary<EntityId,AlignmentTable> paths,List<JunctionCornerShape> corners,IReadOnlyList<JunctionIslandGeometry> islands,Dictionary<EntityId,VehicleAccess> access,Dictionary<EntityId,VehicleAccess> common,Point2d[] baseCarriageway,Dictionary<EntityId,AlignmentTable> circulation=null)
        {
            Outline=Array.AsReadOnly(outer[0].Select(p=>new WorldPoint(origin.X+p.X,origin.Y,origin.Z+p.Y)).ToArray());
            var mesh=PolygonBackend.Triangulate(outer);Vertices=Array.AsReadOnly(mesh.Vertices.Select(p=>new WorldPoint(origin.X+p.X,origin.Y,origin.Z+p.Y)).ToArray());Triangles=mesh.Triangles;
            EdgeLines=Array.AsReadOnly(lines.Select(l=>(IReadOnlyList<WorldPoint>)Array.AsReadOnly(l.Select(p=>new WorldPoint(origin.X+p.X,origin.Y,origin.Z+p.Y)).ToArray())).ToArray());
            var holes=islands.Select(i=>i.Contour).ToArray();var driveable=holes.Length==0?core:PolygonBackend.Combine(core,holes,PolygonOperation.Difference);
            Surfaces=Array.AsReadOnly(new[]{new JunctionSurface(JunctionSurfaceKind.Carriageway,driveable,origin),new JunctionSurface(JunctionSurfaceKind.Shoulder,PolygonBackend.Combine(outer,core,PolygonOperation.Difference),origin)}.Concat(islands.Select(i=>new JunctionSurface(i.Island.Kind==JunctionIslandKind.Raised?JunctionSurfaceKind.RaisedIsland:i.Island.Kind==JunctionIslandKind.Traversable?JunctionSurfaceKind.TraversableIsland:JunctionSurfaceKind.PaintedIsland,i.Contours,new WorldPoint(origin.X,origin.Y+(i.Island.Kind==JunctionIslandKind.Painted?0:i.Island.Height),origin.Z)))).ToArray());
            Paths=new System.Collections.ObjectModel.ReadOnlyDictionary<EntityId,AlignmentTable>(paths);
            Corners=corners.AsReadOnly();CirculationPaths=new System.Collections.ObjectModel.ReadOnlyDictionary<EntityId,AlignmentTable>(circulation??new Dictionary<EntityId,AlignmentTable>());
            Islands=islands;MovementAccess=new System.Collections.ObjectModel.ReadOnlyDictionary<EntityId,VehicleAccess>(access);laneAccess=new System.Collections.ObjectModel.ReadOnlyDictionary<EntityId,VehicleAccess>(common);carriagewayOutline=Array.AsReadOnly(baseCarriageway);
            Bounds=new Bounds3(new WorldPoint(Outline.Min(p=>p.X),origin.Y,Outline.Min(p=>p.Z)),new WorldPoint(Outline.Max(p=>p.X),origin.Y,Outline.Max(p=>p.Z)));
        }
        private static (Point2d[] outline,List<List<Point2d>> lines,List<JunctionCornerShape> corners) Boundary(Junction junction,IReadOnlyDictionary<EntityId,Road> roads,bool shoulders)
        {
            var frames=junction.Arms.Select((id,i)=>(frame:new RoadEndpointEditing.EndFrame(roads[id],junction.Settings.BoundaryDriven?RoadEnd.End:RoadEnd.Start),index:i))
                .OrderBy(p=>Math.Atan2(p.frame.Tangent.Z,p.frame.Tangent.X)).ToArray();
            var points=new List<Point2d>();var lines=new List<List<Point2d>>();var corners=new List<JunctionCornerShape>();var origin=junction.Centre;
            WorldPoint Edge(RoadEndpointEditing.EndFrame frame,bool left)
            {
                int first=frame.Road.Lanes.ToList().FindIndex(l=>l.IsMotorLane),last=frame.Road.Lanes.ToList().FindLastIndex(l=>l.IsMotorLane);
                double offset=shoulders?(left?frame.Section.Boundaries[0]:frame.Section.Boundaries.Last()):(left?frame.Section.Boundaries[first]:frame.Section.Boundaries[last+1]);
                return (frame.Right*offset).AddTo(frame.Point);
            }
            Point2d Local(WorldPoint p)=>new Point2d(p.X-origin.X,p.Z-origin.Z);
            for(int i=0;i<frames.Length;i++)
            {
                var a=frames[i].frame;var b=frames[(i+1)%frames.Length].frame;
                var start=Edge(a,true);var end=Edge(b,false);var ar=Edge(a,false);
                points.Add(Local(ar));points.Add(Local(start));var curve=new List<Point2d>{Local(start)};
                var da=a.Tangent*-1;var db=b.Tangent;double cross=da.X*db.Z-da.Z*db.X;
                var delta=Vector3d.Between(start,end);double length=delta.HorizontalLength;
                AlignmentSegment segment;
                if(length<1e-7){lines.Add(curve);continue;}
                if(Vector3d.Dot(da,db)>0.85)
                {
                    segment=AlignmentSegment.Bezier(start,(da*(length/3)).AddTo(start),(db*(-length/3)).AddTo(end),end);
                }
                else
                {
                    if(Math.Abs(cross)<1e-8)throw new ArgumentException("Wloty nakładają się lub są równoległe w tym samym kierunku.");
                    // Cubic tangency at the real road edges; 0.5523 approximates a quarter-circle.
                    double t=(delta.X*db.Z-delta.Z*db.X)/cross;
                    double u=(da.X*delta.Z-da.Z*delta.X)/cross;
                    if(t<0||u<0||t>length*5||u>length*5)segment=AlignmentSegment.Line(start,end);
                    else
                    segment=AlignmentSegment.Bezier(start,(da*(t*0.5522847498)).AddTo(start),(db*(-u*0.5522847498)).AddTo(end),end);
                }
                WorldPoint? sharpCorner=null;
                if(junction.Settings.BoundaryDriven&&!shoulders&&Math.Abs(cross)>1e-8)
                {
                    var outerA=(a.Right*a.Section.Boundaries[0]).AddTo(a.Point);var outerB=(b.Right*b.Section.Boundaries.Last()).AddTo(b.Point);
                    if(Vector3d.Between(outerA,outerB).HorizontalLength<1e-6)
                    {
                        double t=(delta.X*db.Z-delta.Z*db.X)/cross,u=(da.X*delta.Z-da.Z*delta.X)/cross;
                        if(t>=0&&u>=0){sharpCorner=(da*t).AddTo(start);segment=AlignmentSegment.Bezier(start,sharpCorner.Value,sharpCorner.Value,end);}
                    }
                }
                var manual=junction.Corners.FirstOrDefault(c=>c.FromArm==a.Road.Id&&c.ToArm==b.Road.Id);
                if(manual!=null)
                {
                    Vector3d Offset(Point2d p){double angle=junction.Settings.YawDegrees*Math.PI/180;return new Vector3d(Math.Cos(angle)*p.X-Math.Sin(angle)*p.Y,0,Math.Sin(angle)*p.X+Math.Cos(angle)*p.Y);}
                    segment=AlignmentSegment.Bezier(start,Offset(manual.First).AddTo(segment.Control1),Offset(manual.Second).AddTo(segment.Control2),end);
                }
                corners.Add(new JunctionCornerShape(a.Road.Id,b.Road.Id,segment));
                int steps=Math.Min(128,Math.Max(16,(int)Math.Ceiling(length/0.5)));
                if(sharpCorner.HasValue&&manual==null){curve.Add(Local(sharpCorner.Value));curve.Add(Local(end));}
                else for(int k=1;k<=steps;k++)curve.Add(Local(CurveMath.Evaluate(segment,k/(double)steps)));
                lines.Add(curve);points.AddRange(curve.Skip(1).Take(curve.Count-2));
            }
            var outline=points.Where((p,i)=>i==0||Math.Abs(p.X-points[i-1].X)+Math.Abs(p.Y-points[i-1].Y)>1e-8).ToArray();
            if(outline.Length>1&&Math.Abs(outline[0].X-outline[outline.Length-1].X)+Math.Abs(outline[0].Y-outline[outline.Length-1].Y)<1e-8)outline=outline.Take(outline.Length-1).ToArray();
            if(PlanarPolygons.Area(outline)<0)throw new ArgumentException("Niepoprawna kolejność obrysu wlotów.");
            var world=outline.Select(p=>new WorldPoint(p.X,0,p.Y)).ToArray();
            if(PolylineIntersections.HasSelfIntersection(world.Concat(new[]{world[0]}).ToArray(),true))throw new ArgumentException("Obrys wlotów przecina sam siebie. Zmień odległości lub kąty.");
            if(junction.Corners.Any(c=>!corners.Any(s=>s.FromArm==c.FromArm&&s.ToArm==c.ToArm)))throw new ArgumentException("Ręczny narożnik nie leży już między sąsiednimi wlotami. Zresetuj jego nadpisanie.");
            return (outline,lines,corners);
        }
        public static JunctionGeometry Build(Junction junction,IReadOnlyDictionary<EntityId,Road> roads,bool validatePaths=true)
        {
            var entry=cache.GetValue(junction,key=>
            {
                recent.Enqueue(new WeakReference<Junction>(key));
                while(recent.Count>32&&recent.TryDequeue(out var previous))if(previous.TryGetTarget(out var old))cache.Remove(old);
                return new Cached();
            });
            lock(entry)
            {
                var owned=junction.OwnedRoads.Select(id=>roads.TryGetValue(id,out var road)?road:throw new ArgumentException("Brakuje drogi należącej do węzła.")).ToArray();
                if(entry.Roads==null||entry.Roads.Length!=owned.Length||owned.Where((r,i)=>!ReferenceEquals(r,entry.Roads[i])).Any())
                {entry.Roads=owned;entry.Validated=entry.Unchecked=null;}
                if(entry.Validated!=null)return entry.Validated;
                if(!validatePaths&&entry.Unchecked!=null)return entry.Unchecked;
                var geometry=BuildCore(junction,roads,validatePaths);
                if(validatePaths)entry.Validated=geometry;else entry.Unchecked=geometry;return geometry;
            }
        }
        private static JunctionGeometry BuildCore(Junction junction,IReadOnlyDictionary<EntityId,Road> roads,bool validatePaths)
        {
            if(junction.Roundabout!=null)return RoundaboutGeometry.Build(junction,roads,validatePaths);
            JunctionRules.ValidateReferences(junction,roads);
            var outerBoundary=Boundary(junction,roads,true);var coreBoundary=Boundary(junction,roads,false);
            var outer=PolygonBackend.Combine(new[]{outerBoundary.outline},null,PolygonOperation.Union);var core=PolygonBackend.Combine(new[]{coreBoundary.outline},null,PolygonOperation.Union);
            if(outer.Count!=1||core.Count!=1)throw new ArgumentException("Wloty nie tworzą jednego poprawnego obszaru.");
            var outside=PolygonBackend.Combine(core,outer,PolygonOperation.Difference);
            if(outside.Sum(p=>Math.Abs(PlanarPolygons.Area(p)))>0.01)throw new ArgumentException("Pobocza przecinają jezdnię. Zmień przekroje lub ustawienie wlotów.");
            var islands=junction.Islands.Select(i=>new JunctionIslandGeometry(i,junction.Settings)).ToArray();
            for(int i=0;i<islands.Length;i++)
            {
                var contour=islands[i].Contour;var outsideIsland=PolygonBackend.Combine(new[]{contour},core,PolygonOperation.Difference);
                if(outsideIsland.Sum(p=>Math.Abs(PlanarPolygons.Area(p)))>0.000001||contour.Any(p=>!LassoGeometry.Contains(coreBoundary.outline,p)))throw new ArgumentException("Wyspa musi w całości leżeć wewnątrz jezdni skrzyżowania.");
                for(int k=0;k<i;k++)if(PolygonBackend.Combine(new[]{contour},new[]{islands[k].Contour},PolygonOperation.Intersection).Sum(p=>Math.Abs(PlanarPolygons.Area(p)))>0.000001)throw new ArgumentException("Kontury wysp nie mogą się nakładać.");
            }
            var paths=new Dictionary<EntityId,AlignmentTable>();var access=new Dictionary<EntityId,VehicleAccess>();var common=new Dictionary<EntityId,VehicleAccess>();var origin=junction.Centre;
            foreach(var movement in junction.Movements)
            {
                for(int i=1;i<movement.Path.Segments.Count;i++)if(Vector3d.Dot(CurveMath.Derivative(movement.Path.Segments[i-1],1).Normalized,CurveMath.Derivative(movement.Path.Segments[i],0).Normalized)<0.999)
                    throw new ArgumentException("Wewnętrzne punkty toru wymagają zgodnych stycznych.");
                var a=new RoadEndpointEditing.EndFrame(roads[movement.From.RoadId],movement.From.End);var b=new RoadEndpointEditing.EndFrame(roads[movement.To.RoadId],movement.To.End);
                var axis=AlignmentTable.Build(movement.Path,tolerance:new GeometryToleranceProfile(0.02,1));
                common[movement.Id]=roads[movement.From.RoadId].Lanes.First(l=>l.Id==movement.From.LaneId).Access&roads[movement.To.RoadId].Lanes.First(l=>l.Id==movement.To.LaneId).Access;
                access[movement.Id]=JunctionIslandRules.PathAccess(junction,axis,islands,common[movement.Id]);
                if(!validatePaths){paths.Add(movement.Id,axis);continue;}
                if(movement.Enabled&&access[movement.Id]==VehicleAccess.None)throw new ArgumentException("Tor lub obwiednia pojazdu przecina wyspę/obszar wyłączony. Popraw tor albo wyłącz przejazd.");
                if(Vector3d.Between(axis.PointAt(0),a.Port(movement.From.LaneId)).Length>0.001||Vector3d.Between(axis.PointAt(movement.Path.Segments.Count),b.Port(movement.To.LaneId)).Length>0.001||
                    Vector3d.Dot(axis.AxisDerivative(0).Normalized,a.Tangent*-1)<0.999||Vector3d.Dot(axis.AxisDerivative(movement.Path.Segments.Count).Normalized,b.Tangent)<0.999)
                    throw new ArgumentException("Ruch nie pasuje do pozycji lub stycznych wlotu.");
                foreach(var sample in axis.Samples)
                {
                    if(Math.Abs(sample.Point.Y-origin.Y)>0.001)throw new ArgumentException("Ten krok wymaga wspólnej płaskiej wysokości skrzyżowania.");
                    if(!PlanarPolygons.ContainsOrNear(coreBoundary.outline,new Point2d(sample.Point.X-origin.X,sample.Point.Z-origin.Z),0.005))throw new ArgumentException("Tor pasa wychodzi poza jezdnię. Zmień wloty lub zwiększ obszar skrzyżowania.");
                    int index=Math.Min((int)sample.Parameter,movement.Path.Segments.Count-1);double t=sample.Parameter-index;
                    var d=CurveMath.Derivative(movement.Path.Segments[index],t);var dd=CurveMath.SecondDerivative(movement.Path.Segments[index],t);double speed=d.HorizontalLength;
                    if(speed<0.00001)throw new ArgumentException("Tor zawiera punkt zatrzymania stycznej. Popraw uchwyty.");
                }
                paths.Add(movement.Id,axis);
            }
            return new JunctionGeometry(origin,outerBoundary.outline,coreBoundary.lines,outer,core,paths,coreBoundary.corners,Array.AsReadOnly(islands),access,common,coreBoundary.outline);
        }
        public VehicleAccess IslandAccess(Junction junction,JunctionMovement movement)
        {
            if(Islands.Count==0)return laneAccess.TryGetValue(movement.Id,out var mask)?mask:VehicleAccess.All;
            var axis=Paths.TryGetValue(movement.Id,out var old)&&ReferenceEquals(old.Alignment,movement.Path)?old:AlignmentTable.Build(movement.Path,tolerance:new GeometryToleranceProfile(0.02,1));
            return JunctionIslandRules.PathAccess(junction,axis,Islands,laneAccess.TryGetValue(movement.Id,out var access)?access:VehicleAccess.All);
        }
        public bool PathFits(Junction junction,JunctionMovement movement)
        {
            try
            {
                if(IslandAccess(junction,movement)==VehicleAccess.None)return false;
                var axis=AlignmentTable.Build(movement.Path,tolerance:new GeometryToleranceProfile(0.02,1));
                foreach(var sample in axis.Samples)
                {
                    var point=new Point2d(sample.Point.X-junction.Centre.X,sample.Point.Z-junction.Centre.Z);if(!PlanarPolygons.ContainsOrNear(carriagewayOutline,point,0.005))return false;
                    int index=Math.Min((int)sample.Parameter,movement.Path.Segments.Count-1);double t=sample.Parameter-index;var s=movement.Path.Segments[index];var d=CurveMath.Derivative(s,t);var dd=CurveMath.SecondDerivative(s,t);double speed=d.HorizontalLength;
                    if(speed<0.00001)return false;
                }
                return true;
            }
            catch(ArgumentException){return false;}
        }
        public static IReadOnlyList<JunctionCornerShape> AutomaticCorners(Junction junction,IReadOnlyDictionary<EntityId,Road> roads)
        {var automatic=new Junction(junction.Id,junction.Centre,junction.Settings,junction.Arms,junction.Movements);return Boundary(automatic,roads,false).corners.AsReadOnly();}
        internal static bool Overlap(IReadOnlyList<WorldPoint> a,IReadOnlyList<int> ai,IReadOnlyList<WorldPoint> b,IReadOnlyList<int> bi,IReadOnlyList<IReadOnlyList<Point2d>> allowed=null)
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
                var differences=overlap.Select(p=>Height(p,x,aa)-Height(p,y,bb)).ToArray();
                if(allowed!=null&&allowed.Count>0&&differences.All(d=>Math.Abs(d)<=.001))
                {
                    var masks=allowed.Select(poly=>(IReadOnlyList<Point2d>)poly.Select(p=>new Point2d(p.X-origin.X,p.Y-origin.Z)).ToArray());
                    if(PolygonBackend.Combine(new[]{overlap},masks,PolygonOperation.Difference).Sum(poly=>Math.Abs(PlanarPolygons.Area(poly)))<=.01)continue;
                }
if(differences.Min()<=0.2&&differences.Max()>=-0.2)return true;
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
        public static IReadOnlyList<JunctionConflict> Build(Junction junction,JunctionGeometry geometry)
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
