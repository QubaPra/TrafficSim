using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class RoadClearanceConflict
    {
        public EntityId First { get; }
        public EntityId Second { get; }
        public WorldPoint Point { get; }
        public double Available { get; }
        public double Required { get; }
        public string Code { get; }
        public string Message=>Code=="SurfaceCollision"?$"Nawierzchnie dróg przecinają się przy X {Point.X:0.##}, Z {Point.Z:0.##}. Połącz je skrzyżowaniem albo rozdziel poziomy.":$"Za mały prześwit przy X {Point.X:0.##}, Z {Point.Z:0.##}: {Available:0.###} m pod pomostem; wymagane {Required:0.###} m. Uwzględniono grubość pomostu.";
        internal RoadClearanceConflict(EntityId a,EntityId b,WorldPoint point,double available,double required,string code){First=a;Second=b;Point=point;Available=available;Required=required;Code=code;}
    }
    /// <summary>Vertical prism clearance over intersecting sampled surface triangles, independent of Unity.</summary>
    public static class RoadClearance
    {
        private sealed class Triangle
        {
            public readonly int A,B,C;public readonly WorldPoint[] Points;public readonly Bounds3 Bounds;
            public Triangle(IReadOnlyList<WorldPoint> points,int a,int b,int c)
            {A=a;B=b;C=c;Points=new[]{points[a],points[b],points[c]};Bounds=new Bounds3(new WorldPoint(Points.Min(p=>p.X),Points.Min(p=>p.Y),Points.Min(p=>p.Z)),new WorldPoint(Points.Max(p=>p.X),Points.Max(p=>p.Y),Points.Max(p=>p.Z)));}
            public bool SharesVertex(Triangle other)=>A==other.A||A==other.B||A==other.C||B==other.A||B==other.B||B==other.C||C==other.A||C==other.B||C==other.C;
        }
        private sealed class MeshBody
        {
            public readonly Triangle[] Triangles;public readonly SpatialIndex<int> Index=new SpatialIndex<int>(16);public readonly Bounds3 Bounds;
            public MeshBody(IReadOnlyList<WorldPoint> points,IReadOnlyList<int> indices)
            {
                Triangles=Enumerable.Range(0,indices.Count/3).Select(i=>new Triangle(points,indices[i*3],indices[i*3+1],indices[i*3+2])).ToArray();
                Bounds=new Bounds3(new WorldPoint(points.Min(p=>p.X),points.Min(p=>p.Y),points.Min(p=>p.Z)),new WorldPoint(points.Max(p=>p.X),points.Max(p=>p.Y),points.Max(p=>p.Z)));
                for(int i=0;i<Triangles.Length;i++)Index.Upsert(i,Expand(Triangles[i].Bounds,RoadPhysicalProfile.MaximumDeckThickness,RoadPhysicalProfile.MaximumRequiredClearance));
            }
        }
        private sealed class Surface
        {
            public EntityId Id,Owner;public MeshBody Body;public RoadPhysicalProfile Profile;public bool Self;
            public Bounds3 Envelope=>Expand(Body.Bounds,Profile.DeckThickness,Profile.RequiredClearance);
        }
        private static readonly ConditionalWeakTable<Road,MeshBody> roadBodies=new ConditionalWeakTable<Road,MeshBody>();
        private static readonly ConditionalWeakTable<JunctionGeometry,MeshBody> junctionBodies=new ConditionalWeakTable<JunctionGeometry,MeshBody>();
        private sealed class BoundsBox{public readonly Bounds3 Value;public BoundsBox(Bounds3 value){Value=value;}}
        private static readonly ConditionalWeakTable<Road,BoundsBox> roadBounds=new ConditionalWeakTable<Road,BoundsBox>();
        private static Bounds3 Expand(Bounds3 b,double down,double up)=>new Bounds3(new WorldPoint(b.Min.X,b.Min.Y-down,b.Min.Z),new WorldPoint(b.Max.X,b.Max.Y+up,b.Max.Z));
        private static Bounds3 Rough(Road road)=>Expand(roadBounds.GetValue(road,r=>
        {
            var points=r.Alignment.Segments.SelectMany(s=>new[]{s.Start,s.Control1,s.Control2,s.End}).ToArray();double width=r.Lanes.Sum(l=>l.WidthProfile?.Keys.Max(k=>k.Width)??l.WidthMetres.Value??0)+Math.Abs(r.LateralOffset);
            var range=r.Elevation.HeightRange;return new BoundsBox(new Bounds3(new WorldPoint(points.Min(p=>p.X)-width,points.Min(p=>p.Y)+range.min,points.Min(p=>p.Z)-width),new WorldPoint(points.Max(p=>p.X)+width,points.Max(p=>p.Y)+range.max,points.Max(p=>p.Z)+width)));
        }).Value,road.Physical.DeckThickness,road.Physical.RequiredClearance);
        private static Bounds3 Rough(Junction j,IReadOnlyDictionary<EntityId,Road> roads)
        {
            var points=j.Movements.SelectMany(m=>m.Path.Segments).SelectMany(s=>new[]{s.Start,s.Control1,s.Control2,s.End}).Concat(j.Arms.SelectMany(id=>new[]{j.Settings.Start(j.Centre,j.Arms.ToList().IndexOf(id)),new RoadEndpointEditing.EndFrame(roads[id],RoadEnd.End).Point})).Append(j.Centre).ToArray();
            double extra=j.Settings.HalfWidth+j.Corners.SelectMany(c=>new[]{Math.Abs(c.First.X),Math.Abs(c.First.Y),Math.Abs(c.Second.X),Math.Abs(c.Second.Y)}).DefaultIfEmpty(0).Max()+ (j.Settings.Roundabout?.OuterRadius??0);var profile=RoadPhysicalProfile.Envelope(j.OwnedRoads.Select(id=>roads[id].Physical));
            return new Bounds3(new WorldPoint(points.Min(p=>p.X)-extra,j.Centre.Y-profile.DeckThickness,points.Min(p=>p.Z)-extra),new WorldPoint(points.Max(p=>p.X)+extra,j.Centre.Y+profile.RequiredClearance,points.Max(p=>p.Z)+extra));
        }
        private static bool SamePhysical(Road a,Road b)=>ReferenceEquals(a.Alignment,b.Alignment)&&ReferenceEquals(a.Elevation,b.Elevation)&&a.Physical.Equals(b.Physical)&&a.Anchor==b.Anchor&&a.LateralOffset==b.LateralOffset&&a.Lanes.Count==b.Lanes.Count&&a.Lanes.Zip(b.Lanes,(x,y)=>x.WidthMetres.Value==y.WidthMetres.Value&&ReferenceEquals(x.WidthProfile,y.WidthProfile)).All(v=>v);
        public static IReadOnlyList<RoadClearanceConflict> Analyze(MapDocument map,IEnumerable<Road> updates=null,IEnumerable<Junction> junctionUpdates=null,IEnumerable<EntityId> deletes=null,CancellationToken cancellation=default,IReadOnlyDictionary<EntityId,RoadGeometry> prepared=null,IReadOnlyDictionary<EntityId,JunctionGeometry> preparedJunctions=null)
        {
            cancellation.ThrowIfCancellationRequested();bool all=updates==null&&junctionUpdates==null;var removed=(deletes??Array.Empty<EntityId>()).ToHashSet();var roads=map.Entities.Values.OfType<Road>().Where(r=>!removed.Contains(r.Id)).ToDictionary(r=>r.Id);var junctions=map.Entities.Values.OfType<Junction>().Where(j=>!removed.Contains(j.Id)).ToDictionary(j=>j.Id);var changed=new HashSet<EntityId>();
            foreach(var road in updates??Array.Empty<Road>()){if(!roads.TryGetValue(road.Id,out var before)||!SamePhysical(road,before))changed.Add(road.Id);roads[road.Id]=road;}
            foreach(var j in junctionUpdates??Array.Empty<Junction>())
            {if(!junctions.TryGetValue(j.Id,out var old)||!ReferenceEquals(j.Settings,old.Settings)||j.Movements.Any(m=>!old.Movements.Any(n=>n.Id==m.Id&&ReferenceEquals(m.Path,n.Path)))||!j.Islands.SequenceEqual(old.Islands))changed.Add(j.Id);junctions[j.Id]=j;}
            var owners=new Dictionary<EntityId,EntityId>();foreach(var j in junctions.Values)foreach(var id in j.OwnedRoads){owners[id]=j.Id;if(changed.Contains(id))changed.Add(j.Id);}
            if(!all&&changed.Count==0)return Array.Empty<RoadClearanceConflict>();
            var activeIndex=new SpatialIndex<EntityId>();if(!all)foreach(var id in changed){if(roads.TryGetValue(id,out var r))activeIndex.Upsert(id,Rough(r));else if(junctions.TryGetValue(id,out var j))activeIndex.Upsert(id,Rough(j,roads));}
            var hits=new HashSet<EntityId>();bool Relevant(Bounds3 bounds){if(all)return true;hits.Clear();activeIndex.Query(bounds,hits);return hits.Count>0;}
            var rings=junctions.Values.SelectMany(j=>j.Roundabout?.Sections.Select(s=>s.RoadId)??Array.Empty<EntityId>()).ToHashSet();var surfaces=new List<Surface>();
            foreach(var road in roads.Values.Where(r=>!rings.Contains(r.Id)).OrderBy(r=>r.Id))
            {
                cancellation.ThrowIfCancellationRequested();var owner=owners.TryGetValue(road.Id,out var id)?id:road.Id;
                if(!Relevant(Rough(road)))continue;
                try{var body=roadBodies.GetValue(road,r=>{var g=prepared!=null&&prepared.TryGetValue(r.Id,out var ready)?ready:RoadGeometry.Build(r,cancellation:cancellation);return new MeshBody(g.Vertices.Select(v=>v.Position).ToArray(),g.SurfaceTriangles);});surfaces.Add(new Surface{Id=road.Id,Owner=owner,Body=body,Profile=road.Physical,Self=owner==road.Id});}
                catch(ArgumentException)when(all||!changed.Contains(owner)&&!changed.Contains(road.Id)){}
            }
            foreach(var j in junctions.Values.OrderBy(j=>j.Id))
            {
                cancellation.ThrowIfCancellationRequested();
                if(!Relevant(Rough(j,roads))||preparedJunctions!=null&&!preparedJunctions.ContainsKey(j.Id))continue;
                try{var g=preparedJunctions!=null?preparedJunctions[j.Id]:JunctionGeometry.Build(j,roads);var body=junctionBodies.GetValue(g,key=>new MeshBody(key.Vertices,key.Triangles));surfaces.Add(new Surface{Id=j.Id,Owner=j.Id,Body=body,Profile=RoadPhysicalProfile.Envelope(j.OwnedRoads.Select(id=>roads[id].Physical))});}
                catch(ArgumentException)when(all||!changed.Contains(j.Id)){}
            }
            var index=new SpatialIndex<int>();for(int i=0;i<surfaces.Count;i++)index.Upsert(i,surfaces[i].Envelope);
            var conflicts=new Dictionary<(EntityId,EntityId),RoadClearanceConflict>();
            void Keep(RoadClearanceConflict conflict)
            {if(conflict==null)return;var key=conflict.First.CompareTo(conflict.Second)<=0?(conflict.First,conflict.Second):(conflict.Second,conflict.First);if(!conflicts.TryGetValue(key,out var old)||conflict.Available-conflict.Required<old.Available-old.Required)conflicts[key]=conflict;}
            IReadOnlyList<IReadOnlyList<Point2d>> Docking(Surface a,Surface b)
            {
                var windows=new List<IReadOnlyList<Point2d>>();
                if(junctions.TryGetValue(a.Owner,out var first))
                {
                    if(junctions.TryGetValue(b.Owner,out var second)){foreach(var arm in second.Arms)windows.AddRange(RoundaboutGeometry.DockingAreas(first,roads,roads[arm]));foreach(var arm in first.Arms)windows.AddRange(RoundaboutGeometry.DockingAreas(second,roads,roads[arm]));}
                    else if(roads.TryGetValue(b.Id,out var road))windows.AddRange(RoundaboutGeometry.DockingAreas(first,roads,road));
                }
                else if(junctions.TryGetValue(b.Owner,out var owner)&&roads.TryGetValue(a.Id,out var road))windows.AddRange(RoundaboutGeometry.DockingAreas(owner,roads,road));
                return windows;
            }
            for(int i=0;i<surfaces.Count;i++)
            {
                var a=surfaces[i];bool active=all||changed.Contains(a.Owner)||changed.Contains(a.Id);if(a.Self&&active)Compare(a,a,true,Keep,cancellation);
                var nearby=new HashSet<int>();index.Query(a.Envelope,nearby);
                foreach(int k in nearby.Where(k=>k>i).OrderBy(k=>k))
                {var b=surfaces[k];if(a.Owner==b.Owner||!active&&!changed.Contains(b.Owner)&&!changed.Contains(b.Id))continue;Compare(a,b,false,Keep,cancellation,()=>Docking(a,b));}
            }
            return Array.AsReadOnly(conflicts.Values.OrderBy(c=>c.First).ThenBy(c=>c.Second).ToArray());
        }
        public static void ValidateChanges(MapDocument map,IEnumerable<Road> updates,IEnumerable<Junction> junctions=null,IEnumerable<EntityId> deletes=null,CancellationToken cancellation=default,IReadOnlyDictionary<EntityId,RoadGeometry> prepared=null)
        {var conflict=Analyze(map,updates,junctions,deletes,cancellation,prepared).FirstOrDefault();if(conflict!=null)throw new ArgumentException(conflict.Message);}
        public static void ValidatePlan(JunctionEditPlan plan,CancellationToken cancellation=default)=>ValidateChanges(plan.Source,plan.Upserts.OfType<Road>(),plan.Upserts.OfType<Junction>(),plan.Deletes,cancellation);
        private static void Compare(Surface a,Surface b,bool self,Action<RoadClearanceConflict> keep,CancellationToken cancellation,Func<IReadOnlyList<IReadOnlyList<Point2d>>> docking=null)
        {
            IReadOnlyList<IReadOnlyList<Point2d>> windows=null;
            var nearby=new HashSet<int>();
            for(int i=0;i<a.Body.Triangles.Length;i++)
            {
                cancellation.ThrowIfCancellationRequested();var x=a.Body.Triangles[i];nearby.Clear();b.Body.Index.Query(Expand(x.Bounds,a.Profile.DeckThickness,a.Profile.RequiredClearance),nearby);
                foreach(int k in nearby)
                {
                    var y=b.Body.Triangles[k];if(self&&(k<=i||x.SharesVertex(y)))continue;if(!Expand(x.Bounds,a.Profile.DeckThickness,a.Profile.RequiredClearance).Intersects(Expand(y.Bounds,b.Profile.DeckThickness,b.Profile.RequiredClearance)))continue;
                    var origin=x.Points[0];var p=x.Points.Select(v=>new Point2d(v.X-origin.X,v.Z-origin.Z)).ToArray();var q=y.Points.Select(v=>new Point2d(v.X-origin.X,v.Z-origin.Z)).ToArray();var overlap=PlanarPolygons.IntersectConvex(p,q);if(Math.Abs(PlanarPolygons.Area(overlap))<=0.01)continue;
                    double Height(Point2d point,Point2d[] triangle,WorldPoint[] world)
                    {double dx=point.X-triangle[0].X,dz=point.Y-triangle[0].Y,ax=triangle[1].X-triangle[0].X,az=triangle[1].Y-triangle[0].Y,bx=triangle[2].X-triangle[0].X,bz=triangle[2].Y-triangle[0].Y,den=ax*bz-az*bx;if(Math.Abs(den)<1e-12)return world[0].Y;return world[0].Y+(dx*bz-dz*bx)/den*(world[1].Y-world[0].Y)+(ax*dz-az*dx)/den*(world[2].Y-world[0].Y);}
                    var samples=overlap.Select(point=>(point,ha:Height(point,p,x.Points),hb:Height(point,q,y.Points))).ToArray();double min=samples.Min(s=>s.ha-s.hb),max=samples.Max(s=>s.ha-s.hb);
                    if(docking!=null&&min>=-.001&&max<=.001)
                    {
                        windows??=docking();
                        if(windows.Count>0)
                        {
                            var masks=windows.Select(poly=>(IReadOnlyList<Point2d>)poly.Select(v=>new Point2d(v.X-origin.X,v.Y-origin.Z)).ToArray());
                            if(PolygonBackend.Combine(new[]{overlap},masks,PolygonOperation.Difference).Sum(poly=>Math.Abs(PlanarPolygons.Area(poly)))<=.01)continue;
                        }
                    }
                    if(min<=0.001&&max>=-0.001){var s=samples.OrderBy(s=>Math.Abs(s.ha-s.hb)).First();keep(new RoadClearanceConflict(a.Owner,b.Owner,new WorldPoint(origin.X+s.point.X,(s.ha+s.hb)/2,origin.Z+s.point.Y),0,Math.Max(a.Profile.RequiredClearance,b.Profile.RequiredClearance),"SurfaceCollision"));continue;}
                    bool above=min>0;var worst=above?samples.OrderBy(s=>s.ha-s.hb).First():samples.OrderBy(s=>s.hb-s.ha).First();double free=(above?worst.ha-worst.hb:worst.hb-worst.ha)-(above?a.Profile.DeckThickness:b.Profile.DeckThickness),required=above?b.Profile.RequiredClearance:a.Profile.RequiredClearance;
                    if(free+0.001<required)keep(new RoadClearanceConflict(above?a.Owner:b.Owner,above?b.Owner:a.Owner,new WorldPoint(origin.X+worst.point.X,Math.Min(worst.ha,worst.hb),origin.Z+worst.point.Y),free,required,"RoadClearance"));
                }
            }
        }
    }
}
