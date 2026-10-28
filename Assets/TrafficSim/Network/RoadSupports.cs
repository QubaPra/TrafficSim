using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public readonly struct SupportSolid
    {
        public readonly WorldPoint Centre;
        public readonly Vector3d Right,Along;
        public readonly double HalfWidth,HalfLength,Bottom,Top;
        public readonly bool Column;
        public SupportSolid(WorldPoint centre,Vector3d right,Vector3d along,double halfWidth,double halfLength,double bottom,double top,bool column)
        {Centre=centre;Right=right;Along=along;HalfWidth=halfWidth;HalfLength=halfLength;Bottom=bottom;Top=top;Column=column;}
        public Point2d[] Footprint(double margin=0)
        {var result=new Point2d[4];int i=0;foreach(var p in new[]{(-1,-1),(1,-1),(1,1),(-1,1)})result[i++]=new Point2d(Centre.X+Right.X*p.Item1*(HalfWidth+margin)+Along.X*p.Item2*(HalfLength+margin),Centre.Z+Right.Z*p.Item1*(HalfWidth+margin)+Along.Z*p.Item2*(HalfLength+margin));return result;}
        public Bounds3 Bounds {get{var p=Footprint(Column?0.25:0);return new Bounds3(new WorldPoint(p.Min(v=>v.X),Bottom,p.Min(v=>v.Y)),new WorldPoint(p.Max(v=>v.X),Top,p.Max(v=>v.Y)));}}
    }
    public sealed class SupportRow
    {
        public EntityId Owner { get; }
        public double Station { get; }
        public IReadOnlyList<SupportSolid> Solids { get; }
        internal SupportRow(EntityId owner,double station,IEnumerable<SupportSolid> solids){Owner=owner;Station=station;Solids=Array.AsReadOnly(solids.ToArray());}
    }
    public readonly struct ProfileObstacle
    {
        public readonly double From,To,FromHeight,ToHeight,Thickness,Clearance;
        public ProfileObstacle(double from,double to,double fromHeight,double toHeight,RoadPhysicalProfile profile){From=from;To=to;FromHeight=fromHeight;ToHeight=toHeight;Thickness=profile.DeckThickness;Clearance=profile.RequiredClearance;}
    }
    /// <summary>Derived, deterministic support layout. Does not change map entities or simulation topology.</summary>
    public sealed class RoadSupports
    {
        private static double Area(IReadOnlyList<Point2d> p)
        {if(p.Count<3)return 0;var o=p[0];return PlanarPolygons.Area(p.Select(v=>new Point2d(v.X-o.X,v.Y-o.Y)).ToArray());}
        private static Point2d[] Overlap(Point2d[] p,Point2d[] q)
        {var o=p[0];return PlanarPolygons.IntersectConvex(p.Select(v=>new Point2d(v.X-o.X,v.Y-o.Y)).ToArray(),q.Select(v=>new Point2d(v.X-o.X,v.Y-o.Y)).ToArray()).Select(v=>new Point2d(v.X+o.X,v.Y+o.Y)).ToArray();}
        private sealed class Face
        {
            public EntityId Owner;public WorldPoint[] Points;public Point2d[] Plan;public RoadPhysicalProfile Profile;public double From,To;
            public double Height(Point2d p)
            {var a=Plan[0];var b=Plan[1];var c=Plan[2];double den=(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);return Points[0].Y+((p.X-a.X)*(c.Y-a.Y)-(p.Y-a.Y)*(c.X-a.X))/den*(Points[1].Y-Points[0].Y)+((b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X))/den*(Points[2].Y-Points[0].Y);}
        }
        private readonly List<Face> faces=new List<Face>();
        private readonly SpatialIndex<int> index=new SpatialIndex<int>(24);
        private readonly Dictionary<EntityId,List<Face>> carriers=new Dictionary<EntityId,List<Face>>();
        private readonly Dictionary<EntityId,RoadGeometry> geometries;
        private readonly List<SupportRow> rows=new List<SupportRow>();
        private readonly IGroundSurface ground;
        public IReadOnlyList<SupportRow> Rows=>rows.AsReadOnly();
        public int Skipped { get; private set; }
        public RoadSupports(MapDocument map,IReadOnlyDictionary<EntityId,RoadGeometry> roadGeometry=null,IReadOnlyDictionary<EntityId,JunctionGeometry> junctionGeometry=null,IGroundSurface ground=null)
        {
            this.ground=ground??FlatGroundSurface.Default;var roads=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);geometries=roadGeometry?.ToDictionary(p=>p.Key,p=>p.Value)??roads.Values.ToDictionary(r=>r.Id,r=>RoadGeometry.Build(r));
            var junctions=map.Entities.Values.OfType<Junction>().OrderBy(j=>j.Id).ToArray();if(!geometries.Values.Any(g=>g.Axis.Samples.Any(s=>s.Point.Y-this.ground.HeightAt(s.Point.X,s.Point.Z)>0.1))&&!junctions.Any(j=>j.Centre.Y-this.ground.HeightAt(j.Centre.X,j.Centre.Z)>0.1))return;var owned=junctions.SelectMany(j=>j.OwnedRoads).ToHashSet();var rings=junctions.SelectMany(j=>j.Roundabout?.Sections.Select(s=>s.RoadId)??Array.Empty<EntityId>()).ToHashSet();
            foreach(var road in roads.Values.Where(r=>!rings.Contains(r.Id)).OrderBy(r=>r.Id))if(geometries.TryGetValue(road.Id,out var g))Add(road.Id,g.Vertices.Select(v=>v.Position).ToArray(),g.SurfaceTriangles,road.Physical,g.Axis);
            var nodes=new Dictionary<EntityId,JunctionGeometry>();
            foreach(var j in junctions){JunctionGeometry g;if(junctionGeometry!=null){if(!junctionGeometry.TryGetValue(j.Id,out g))continue;}else g=JunctionGeometry.Build(j,roads);nodes[j.Id]=g;Add(j.Id,g.Vertices,g.Triangles,RoadPhysicalProfile.Envelope(j.OwnedRoads.Select(id=>roads[id].Physical)));}
            foreach(var road in roads.Values.Where(r=>!owned.Contains(r.Id)).OrderBy(r=>r.Id))if(geometries.TryGetValue(road.Id,out var g))RoadRows(road,g);
            foreach(var j in junctions)if(nodes.TryGetValue(j.Id,out var g))NodeRows(j,g,RoadPhysicalProfile.Envelope(j.OwnedRoads.Select(id=>roads[id].Physical)));
        }
        private void Add(EntityId owner,IReadOnlyList<WorldPoint> points,IReadOnlyList<int> triangles,RoadPhysicalProfile profile,AlignmentTable axis=null)
        {
            var list=new List<Face>();carriers[owner]=list;
            for(int i=0;i<triangles.Count;i+=3)
            {
                var ids=new[]{triangles[i],triangles[i+1],triangles[i+2]};var world=ids.Select(k=>points[k]).ToArray();var plan=world.Select(p=>new Point2d(p.X,p.Z)).ToArray();if(Math.Abs(Area(plan))<1e-10)continue;
                var f=new Face{Owner=owner,Points=world,Plan=plan,Profile=profile,From=axis==null?0:ids.Min(k=>axis.Samples[Math.Min(k/2,axis.Samples.Count-1)].Station),To=axis==null?double.MaxValue:ids.Max(k=>axis.Samples[Math.Min(k/2,axis.Samples.Count-1)].Station)};
                index.Upsert(faces.Count,new Bounds3(new WorldPoint(world.Min(p=>p.X),world.Min(p=>p.Y)-profile.DeckThickness,world.Min(p=>p.Z)),new WorldPoint(world.Max(p=>p.X),world.Max(p=>p.Y)+profile.RequiredClearance,world.Max(p=>p.Z))));faces.Add(f);list.Add(f);
            }
        }
        public bool IsBlocked(SupportSolid solid)
        {
            var hits=new HashSet<int>();index.Query(solid.Bounds,hits);var footprint=solid.Footprint(solid.Column?0.25:0);
            foreach(int k in hits)
            {
                var f=faces[k];var clip=Overlap(footprint,f.Plan);if(Math.Abs(Area(clip))<1e-8)continue;var heights=clip.Select(f.Height).ToArray();
                if(solid.Top>heights.Min()-f.Profile.DeckThickness+0.001&&solid.Bottom<heights.Max()+f.Profile.RequiredClearance-0.001)return true;
            }
            return false;
        }
        private double? Ceiling(EntityId owner,Point2d[] footprint,double station)
        {
            if(!carriers.TryGetValue(owner,out var local))return null;double area=0,min=double.PositiveInfinity;
            var nearby=new HashSet<int>();index.Query(new Bounds3(new WorldPoint(footprint.Min(p=>p.X),-20000,footprint.Min(p=>p.Y)),new WorldPoint(footprint.Max(p=>p.X),20000,footprint.Max(p=>p.Y))),nearby);
            foreach(int k in nearby)
            {
                var f=faces[k];if(f.Owner!=owner)continue;
                if(f.To<station-3||f.From>station+3)continue;var clip=Overlap(footprint,f.Plan);double a=Math.Abs(Area(clip));if(a<1e-9)continue;area+=a;min=Math.Min(min,clip.Min(f.Height)-f.Profile.DeckThickness);
            }
            return !double.IsInfinity(min)&&area>=Math.Abs(Area(footprint))*0.999?min:(double?)null;
        }
        private SupportRow Row(EntityId owner,double station,WorldPoint p,Vector3d along,double width,bool node=false)
        {
            double terrain=ground.HeightAt(p.X,p.Z);if(width<0.5||p.Y-terrain<2)return null;var right=new Vector3d(along.Z,0,-along.X);var cap=new SupportSolid(p,right,along,node?0.8:width*0.48,0.8,0,1,false);var ceiling=Ceiling(owner,cap.Footprint(),station);if(!ceiling.HasValue||ceiling.Value-terrain<1.2)return null;
            double top=ceiling.Value;cap=new SupportSolid(p,right,along,cap.HalfWidth,cap.HalfLength,top-0.35,top,false);var solids=new List<SupportSolid>{cap};
            foreach(double offset in node?new[]{0.0}:new[]{-width*0.28,width*0.28})
            {
                var centre=(right*offset).AddTo(p);double bottom=ground.HeightAt(centre.X,centre.Z);if(top-0.35<=bottom)return null;solids.Add(new SupportSolid(centre,right,along,node?0.45:Math.Min(0.45,width*0.08),0.45,bottom,top-0.35,true));
            }
            return solids.Any(IsBlocked)?null:new SupportRow(owner,station,solids);
        }
        private void RoadRows(Road road,RoadGeometry g)
        {
            double last=-100,length=g.Axis.Length;double spacing=Math.Max(24,(length-12)/8192);var desired=length<24?new[]{length/2}:Enumerable.Range(0,(int)Math.Ceiling((length-12)/spacing)).Select(i=>12.0+i*spacing).ToArray();
            foreach(double wanted in desired)
            {
                var at=g.Axis.PointAt(g.Axis.ParameterAtStation(wanted));if(at.Y-ground.HeightAt(at.X,at.Z)<Math.Max(2,road.Physical.DeckThickness+0.75))continue;SupportRow chosen=null;
                foreach(double offset in new[]{0.0,-2,2,-4,4,-6,6,-8,8,-10,10})
                {
                    double s=wanted+offset;if(s<1||s>length-1||s-last<10)continue;double parameter=g.Axis.ParameterAtStation(s);var point=g.Axis.PointAt(parameter);var t=g.Axis.AxisDerivative(parameter);var along=new Vector3d(t.X,0,t.Z).Normalized;var right=new Vector3d(along.Z,0,-along.X);var section=RoadCrossSection.At(road,s,length);point=(right*((section.Boundaries[0]+section.Boundaries.Last())/2)).AddTo(point);
                    chosen=Row(road.Id,s,point,along,section.Width);if(chosen!=null)break;
                }
                if(chosen==null)Skipped++;else{rows.Add(chosen);last=chosen.Station;}
            }
        }
        private void NodeRows(Junction j,JunctionGeometry g,RoadPhysicalProfile profile)
        {
            if(j.Centre.Y-ground.HeightAt(j.Centre.X,j.Centre.Z)<Math.Max(2,profile.DeckThickness+0.75))return;int count=rows.Count;var accepted=new List<WorldPoint>();double step=Math.Max(4,Math.Max(g.Bounds.Max.X-g.Bounds.Min.X,g.Bounds.Max.Z-g.Bounds.Min.Z)/64);
            var candidates=new List<WorldPoint>{j.Centre};for(double x=g.Bounds.Min.X+1;x<g.Bounds.Max.X;x+=step)for(double z=g.Bounds.Min.Z+1;z<g.Bounds.Max.Z;z+=step)candidates.Add(new WorldPoint(x,j.Centre.Y,z));
            foreach(var p in candidates)
            {
                if(accepted.Any(q=>Vector3d.Between(p,q).HorizontalLength<12))continue;var row=Row(j.Id,0,p,new Vector3d(1,0,0),2,true);if(row==null)continue;rows.Add(row);accepted.Add(p);
            }
            if(rows.Count==count)Skipped++;
        }
        public IReadOnlyList<ProfileObstacle> Section(EntityId road)
        {
            if(!geometries.TryGetValue(road,out var g))return Array.Empty<ProfileObstacle>();var result=new List<ProfileObstacle>();var hits=new HashSet<int>();var samples=g.Axis.Samples;
            for(int i=1;i<samples.Count;i++)
            {
                var a=samples[i-1];var b=samples[i];index.Query(new Bounds3(new WorldPoint(Math.Min(a.Point.X,b.Point.X),-20000,Math.Min(a.Point.Z,b.Point.Z)),new WorldPoint(Math.Max(a.Point.X,b.Point.X),20000,Math.Max(a.Point.Z,b.Point.Z))),hits);
                foreach(int k in hits)
                {
                    var f=faces[k];if(f.Owner==road)continue;double lo=0,hi=1,sign=Math.Sign(Area(f.Plan));bool inside=true;
                    for(int e=0;e<3;e++){var p=f.Plan[e];var q=f.Plan[(e+1)%3];double first=sign*((q.X-p.X)*(a.Point.Z-p.Y)-(q.Y-p.Y)*(a.Point.X-p.X));double delta=sign*((q.X-p.X)*(b.Point.Z-a.Point.Z)-(q.Y-p.Y)*(b.Point.X-a.Point.X));if(Math.Abs(delta)<1e-12){if(first<0){inside=false;break;}}else if(delta>0)lo=Math.Max(lo,-first/delta);else hi=Math.Min(hi,-first/delta);}
                    if(!inside||hi-lo<1e-8)continue;Point2d At(double t)=>new Point2d(a.Point.X+(b.Point.X-a.Point.X)*t,a.Point.Z+(b.Point.Z-a.Point.Z)*t);result.Add(new ProfileObstacle(a.Station+(b.Station-a.Station)*lo,a.Station+(b.Station-a.Station)*hi,f.Height(At(lo)),f.Height(At(hi)),f.Profile));
                }
            }
            return result.AsReadOnly();
        }
    }
}
