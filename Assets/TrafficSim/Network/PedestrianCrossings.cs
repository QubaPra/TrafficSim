using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class PedestrianCrossing : MapEntity
    {
        public EntityId RoadId { get; }
        public double Station { get; }
        public double Width { get; }
        public bool Refuge { get; }
        public PedestrianCrossing(EntityId id,EntityId roadId,double station,double width=4,bool refuge=false):base(id)
        {if(roadId.IsEmpty||Measurements.Finite(station,nameof(station))<0||Measurements.Finite(width,nameof(width))<2||width>10)throw new ArgumentException("Przejście: poprawna droga, stacja ≥0 i szerokość 2–10 m.");RoadId=roadId;Station=station;Width=width;Refuge=refuge;}
        public PedestrianCrossing WithAnchor(EntityId road,double station)=>new PedestrianCrossing(Id,road,station,Width,Refuge);
    }
    public sealed class CrossingLane
    {
        public EntityId Id { get; }
        public double StopStation { get; }
        public LaneDirection Direction { get; }
        internal CrossingLane(Lane lane,double stop){Id=lane.Id;Direction=lane.Direction;StopStation=stop;}
    }
    public sealed class PedestrianStage
    {
        public IReadOnlyList<WorldPoint> Path { get; }
        public IReadOnlyList<EntityId> CrossedLanes { get; }
        internal PedestrianStage(IEnumerable<WorldPoint> points,IEnumerable<EntityId> lanes){Path=Array.AsReadOnly(points.ToArray());CrossedLanes=Array.AsReadOnly(lanes.ToArray());}
    }
    public sealed class CrossingGeometry
    {
        public PedestrianCrossing Crossing { get; }
        public Road Road { get; }
        public AlignmentTable Axis { get; }
        public IReadOnlyList<CrossingLane> Lanes { get; }
        public IReadOnlyList<PedestrianStage> Stages { get; }
        public IReadOnlyList<WorldPoint> Refuge { get; }
        public IReadOnlyList<WorldPoint> Outline { get; }
        public WorldPoint LeftLanding { get; }
        public WorldPoint RightLanding { get; }
        public Bounds3 Bounds { get; }
        public IReadOnlyList<double> Stations { get; }
        public WorldPoint Point(double station,int lane,double fraction)
        {
            var section=RoadCrossSection.At(Road,Crossing.Station,Axis.Length);double centre=Axis.ParameterAtStation(Crossing.Station);var t=Axis.AxisDerivative(centre);var along=new Vector3d(t.X,0,t.Z).Normalized;var right=new Vector3d(along.Z,0,-along.X);var at=Axis.PointAt(centre);
            var point=(along*(station-Crossing.Station)+right*(section.Boundaries[lane]+(section.Boundaries[lane+1]-section.Boundaries[lane])*fraction)).AddTo(at);
            return new WorldPoint(point.X,Axis.PointAt(Axis.ParameterAtStation(station)).Y,point.Z);
        }
        public static CrossingGeometry Build(PedestrianCrossing crossing,Road road,RoadGeometry geometry=null)=>new CrossingGeometry(crossing,road,geometry);
        private CrossingGeometry(PedestrianCrossing c,Road road,RoadGeometry geometry)
        {
            Crossing=c;Road=road;Axis=geometry?.Axis??AlignmentTable.Build(road.Alignment,road.Elevation);double a=c.Station-c.Width/2,b=c.Station+c.Width/2,margin=c.Refuge?1.5:1;
            if(a<margin-1e-7||b>Axis.Length-margin+1e-7)throw new ArgumentException("Przejście musi mieścić się na jednym odcinku, z miejscem na dojścia. Odsuń je od końca lub wydłuż drogę.");
            var stations=new SortedSet<double>{a,b,c.Station};for(double s=a+0.5;s<b;s+=0.5)stations.Add(s);foreach(var s in RoadCrossSection.Breakpoints(road,Axis.Length).Where(s=>s>a&&s<b))stations.Add(s);Stations=Array.AsReadOnly(stations.ToArray());
            var active=road.Lanes.Select((l,i)=>(l,i)).Where(p=>p.l.IsTrafficLane&&p.l.WidthAt(c.Station,Axis.Length)>0.1).ToArray();if(active.Length==0)throw new ArgumentException("Brak czynnych pasów pod przejściem.");
            if(active.Any(p=>stations.Any(s=>p.l.WidthAt(s,Axis.Length)<0.5)))throw new ArgumentException("Przejście wymaga stałego czynnego przekroju. Przenieś je poza początek zwężenia lub włączenia pasa.");
            var medians=road.Lanes.Select((l,i)=>(l,i)).Where(p=>p.l.Kind==LaneKind.Median&&p.l.WidthAt(c.Station,Axis.Length)>0.1).ToArray();
            if(medians.Length>0&&!c.Refuge)throw new ArgumentException("Przez separator wyznacz przejście z azylem albo wybierz odcinek bez separatora.");
            if(c.Refuge&&(medians.Length!=1||stations.Any(s=>medians[0].l.WidthAt(s,Axis.Length)<1.5)))throw new ArgumentException("Azyl wymaga jednego istniejącego separatora o szerokości co najmniej 1,5 m. Użyj np. szablonu 2+2 z separatorem.");
            LeftLanding=Point(c.Station,0,0);RightLanding=Point(c.Station,road.Lanes.Count-1,1);
            var outline=stations.Select(s=>Point(s,0,0)).Concat(stations.Reverse().Select(s=>Point(s,road.Lanes.Count-1,1))).ToArray();Outline=Array.AsReadOnly(outline);Bounds=new Bounds3(new WorldPoint(outline.Min(p=>p.X),outline.Min(p=>p.Y),outline.Min(p=>p.Z)),new WorldPoint(outline.Max(p=>p.X),outline.Max(p=>p.Y),outline.Max(p=>p.Z)));
            Lanes=Array.AsReadOnly(active.Select(p=>new CrossingLane(p.l,Math.Max(0,Math.Min(Axis.Length,c.Station+(p.l.Direction==LaneDirection.AlongAlignment?-1:1)*(c.Width/2+1))))).ToArray());
            var stages=new List<PedestrianStage>();var refuge=new List<WorldPoint>();
            if(c.Refuge)
            {
                int median=medians[0].i;double width=medians[0].l.WidthAt(c.Station,Axis.Length),fraction=0.15/width;var ss=new SortedSet<double>(stations){a-1,b+1};foreach(double s in ss)refuge.Add(Point(s,median,fraction));foreach(double s in ss.Reverse())refuge.Add(Point(s,median,1-fraction));
                var wait=Point(c.Station,median,0.5);stages.Add(new PedestrianStage(new[]{LeftLanding,Point(c.Station,median,0),wait},active.Where(p=>p.i<median).Select(p=>p.l.Id)));stages.Add(new PedestrianStage(new[]{wait,Point(c.Station,median,1),RightLanding},active.Where(p=>p.i>median).Select(p=>p.l.Id)));
            }
            else stages.Add(new PedestrianStage(new[]{LeftLanding,RightLanding},active.Select(p=>p.l.Id)));
            if(stages.Any(s=>s.CrossedLanes.Count==0))throw new ArgumentException("Azyl powinien rozdzielać co najmniej dwa fragmenty jezdni.");Stages=stages.AsReadOnly();Refuge=refuge.AsReadOnly();
        }
    }
    public static class PedestrianCrossings
    {
        public static IEnumerable<double> Anchors(PedestrianCrossing c)=>new[]{c.Station-c.Width/2,c.Station,c.Station+c.Width/2};
        public static IEnumerable<PedestrianCrossing> Remap(MapDocument map,IEnumerable<RoadStationRemap> remapping,ISet<EntityId> supplied=null)
        {
            var maps=remapping.GroupBy(r=>r.SourceRoad).ToDictionary(g=>g.Key,g=>g.ToArray());
            foreach(var c in map.Entities.Values.OfType<PedestrianCrossing>().Where(c=>supplied==null||!supplied.Contains(c.Id)))if(maps.TryGetValue(c.RoadId,out var pieces))
            {var part=pieces.FirstOrDefault(p=>c.Station-c.Width/2-(c.Refuge?1:0)>=p.From-1e-7&&c.Station+c.Width/2+(c.Refuge?1:0)<=p.To+1e-7);if(part==null)throw new ArgumentException("Cięcie przebiega przez przejście. Przenieś albo usuń je przed podziałem lub utworzeniem skrzyżowania.");yield return c.WithAnchor(part.TargetRoad,part.MapStation(c.Station));}
        }
        /// <summary>Normalize only a continuous, compatible ordinary-road seam covered by the crossing footprint.</summary>
        public static (MapDocument Map,PedestrianCrossing Crossing) Place(MapDocument source,EntityId roadId,double station,double width,bool refuge=false)
        {
            var map=source;
            for(int attempt=0;attempt<8;attempt++)
            {
                var road=(Road)map.Entities[roadId];var axis=AlignmentTable.Build(road.Alignment,road.Elevation);
                double margin=width/2+(refuge?1.5:1);
                if(station>=margin-1e-7&&station<=axis.Length-margin+1e-7)
                {
                    var crossing=new PedestrianCrossing(EntityId.New(),roadId,station,width,refuge);
                    var next=map.WithEntities(map.Entities.Values.Append(crossing),map.Revision);
                    Analyze(next,scope:new HashSet<EntityId>{roadId});
                    return(map,crossing);
                }
                var end=station<margin?RoadEnd.Start:RoadEnd.End;
                var neighbours=map.Entities.Values.OfType<LaneConnection>().Where(c=>c.From.RoadId==roadId&&c.From.End==end||c.To.RoadId==roadId&&c.To.End==end).Select(c=>c.From.RoadId==roadId?c.To.RoadId:c.From.RoadId).Where(id=>id!=roadId).Distinct().ToArray();
                if(neighbours.Length!=1)throw new ArgumentException("Przejście wymaga ciągłej drogi z miejscem na dojścia. Podłącz zgodny odcinek albo odsuń je od wolnego końca.");
                var plan=RoadTopologyEditing.Merge(map,roadId,neighbours[0]);
                var remap=plan.Remapping.Single(r=>r.SourceRoad==roadId);
                station=remap.MapStation(station);roadId=remap.TargetRoad;map=plan.Apply(map,map.Revision);
            }
            throw new ArgumentException("Przejście obejmuje zbyt wiele krótkich odcinków. Scal lokalny łańcuch dróg przed jego ustawieniem.");
        }
        public static IReadOnlyList<CrossingGeometry> Analyze(MapDocument map,ICollection<NetworkIssue> issues=null,bool ready=false,IReadOnlyDictionary<EntityId,RoadGeometry> prepared=null,ISet<EntityId> scope=null)
        {
            var roads=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);var owned=map.Entities.Values.OfType<Junction>().SelectMany(j=>j.OwnedRoads).ToHashSet();var result=new List<CrossingGeometry>();var axes=prepared?.ToDictionary(p=>p.Key,p=>p.Value)??new Dictionary<EntityId,RoadGeometry>();
            foreach(var c in map.Entities.Values.OfType<PedestrianCrossing>().Where(c=>scope==null||scope.Contains(c.RoadId)).OrderBy(c=>c.Id))
            {
                try
                {
                    if(owned.Contains(c.RoadId))throw new ArgumentException("Przejścia umieszczaj na zwykłej drodze dojazdowej, poza placem skrzyżowania i obwiednią ronda.");var road=roads[c.RoadId];if(!axes.TryGetValue(road.Id,out var geometry))axes[road.Id]=geometry=RoadGeometry.Build(road);var g=CrossingGeometry.Build(c,road,geometry);
                    if(result.Any(p=>p.Road.Id==road.Id&&Math.Abs(p.Crossing.Station-c.Station)<(p.Crossing.Width+c.Width)/2+1))throw new ArgumentException("Przejścia na tym samym odcinku nakładają się lub są bliżej niż 1 m.");
                    foreach(var node in map.Entities.Values.OfType<Junction>())
                    {
                        if(Math.Abs(node.Centre.Y-g.Axis.PointAt(g.Axis.ParameterAtStation(c.Station)).Y)>0.5)continue;
                        var lookup=node.OwnedRoads.Select(id=>roads[id]).ToDictionary(r=>r.Id);var outline=node.Arms.Select(id=>new RoadEndpointEditing.EndFrame(roads[id],RoadEnd.End).Point).Append(node.Centre).ToArray();double radius=outline.Max(p=>Vector3d.Between(node.Centre,p).HorizontalLength)+(node.Settings.Roundabout?.OuterRadius??0)+10;
                        if(g.Bounds.Max.X<node.Centre.X-radius||g.Bounds.Min.X>node.Centre.X+radius||g.Bounds.Max.Z<node.Centre.Z-radius||g.Bounds.Min.Z>node.Centre.Z+radius)continue;
                        var plate=JunctionGeometry.Build(node,lookup);var origin=node.Centre;IReadOnlyList<IReadOnlyList<Point2d>> polygons=new[]{plate.Outline.Select(p=>new Point2d(p.X-origin.X,p.Z-origin.Z)).ToArray()};
                        if(node.Roundabout?.SplitterIslands.Count>0)
                        {
                            var splitters=plate.Islands.Where(isl=>node.Roundabout.SplitterIslands.Contains(isl.Island.Id)).SelectMany(isl=>isl.Contours).ToArray();
                            if(splitters.Length>0)polygons=PolygonBackend.Combine(polygons,splitters,PolygonOperation.Difference);
                        }
                        var band=g.Outline.Select(p=>new Point2d(p.X-origin.X,p.Z-origin.Z)).ToArray();var hit=PolygonBackend.Combine(new[]{band},polygons,PolygonOperation.Intersection);bool overlap=Math.Abs(hit.Sum(PlanarPolygons.Area))>0.01;
                        if(overlap)throw new ArgumentException("Przejście wchodzi na plac skrzyżowania lub rondo. Przesuń je dalej na drogę dojazdową.");
                    }
                    result.Add(g);
                }
                catch(ArgumentException e){if(issues==null)throw;issues.Add(new NetworkIssue(ready?NetworkSeverity.Error:NetworkSeverity.Warning,"InvalidCrossing",c.Id,e.Message));}
            }
            return result.AsReadOnly();
        }
        public static void ValidateChanges(MapDocument map,IEnumerable<Road> updates)
        {
            var changed=updates.ToDictionary(r=>r.Id);if(!map.Entities.Values.OfType<PedestrianCrossing>().Any(c=>changed.ContainsKey(c.RoadId)))return;var next=map.WithEntities(map.Entities.Values.Select(e=>changed.TryGetValue(e.Id,out var r)?r:e),map.Revision);Analyze(next,scope:changed.Keys.ToHashSet());
        }
        public static (Road road,double station) Approach(MapDocument map,Junction node,EntityId arm,double distance)
        {
            var road=(Road)map.Entities[arm];var lane=road.Lanes.FirstOrDefault(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);if(lane==null)throw new ArgumentException("Wybierz wlot z pasem wjazdowym.");
            var incoming=map.Entities.Values.OfType<LaneConnection>().ToArray();for(int hop=0;hop<128;hop++)
            {var axis=AlignmentTable.Build(road.Alignment,road.Elevation);if(distance<=axis.Length){if(JunctionRules.Owner(map,road.Id)!=null)throw new ArgumentException("Podłącz zwykłą drogę do wlotu i ustaw przejście poza węzłem.");return(road,lane.Direction==LaneDirection.AlongAlignment?axis.Length-distance:distance);}distance-=axis.Length;var links=incoming.Where(l=>l.To.RoadId==road.Id&&l.To.LaneId==lane.Id).ToArray();if(links.Length!=1)throw new ArgumentException("Wlot nie ma jednego podłączonego dojazdu. Zaznacz właściwą zwykłą drogę i dodaj przejście na niej.");road=(Road)map.Entities[links[0].From.RoadId];lane=road.Lanes.Single(l=>l.Id==links[0].From.LaneId);}
            throw new ArgumentException("Zbyt długi lub zapętlony dojazd.");
        }
    }
}
