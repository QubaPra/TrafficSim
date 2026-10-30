using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum NetworkEdgeKind { Traverse, Continuation, LaneChange, Merge, Split, Junction }
    public enum NetworkSeverity { Info, Warning, Error }
    public sealed class NetworkIssue
    {
        public NetworkSeverity Severity { get; }
        public string Code { get; }
        public EntityId Entity { get; }
        public EntityId? Lane { get; }
        public string Message { get; }
        public NetworkIssue(NetworkSeverity severity,string code,EntityId entity,string message,EntityId? lane=null)
        {Severity=severity;Code=code;Entity=entity;Message=message;Lane=lane;}
    }
    public sealed class NetworkCompileOptions
    {
        public double GraphStepMetres { get; }
        public bool SimulationReadiness { get; }
        public NetworkCompileOptions(bool simulationReadiness=false,double graphStepMetres=25)
        {if(Measurements.Positive(graphStepMetres,nameof(graphStepMetres))<1||graphStepMetres>1000)throw new ArgumentOutOfRangeException(nameof(graphStepMetres));GraphStepMetres=graphStepMetres;SimulationReadiness=simulationReadiness;}
    }
    public readonly struct NetworkNode
    {
        public readonly int Lane;
        public readonly double Station,Width;
        public readonly WorldPoint Point;
        public NetworkNode(int lane,double station,double width,WorldPoint point){Lane=lane;Station=station;Width=width;Point=point;}
    }
    public readonly struct NetworkEdge
    {
        public readonly int From,To;
        public readonly NetworkEdgeKind Kind;
        public readonly EntityId Source;
        public readonly VehicleAccess Access;
        public readonly double LengthMetres;
        public NetworkEdge(int from,int to,NetworkEdgeKind kind,EntityId source,VehicleAccess access,double length)
        {From=from;To=to;Kind=kind;Source=source;Access=access;LengthMetres=length;}
    }
    public sealed class CompiledLane
    {
        public EntityId RoadId { get; }
        public EntityId LaneId { get; }
        public LaneDirection Direction { get; }
        public LaneKind Kind { get; }
        public VehicleAccess Access { get; }
        public int EntryNode { get; }
        public int ExitNode { get; }
        public IReadOnlyList<WorldPoint> Geometry { get; }
        public IReadOnlyList<double> Stations { get; }
        public double LengthMetres { get; }
        public RoadPhysicalProfile Physical { get; }
        internal CompiledLane(Road road,Lane lane,int entry,int exit,IEnumerable<WorldPoint> points,IEnumerable<double> stations,double length)
        {RoadId=road.Id;LaneId=lane.Id;Direction=lane.Direction;Kind=lane.Kind;Access=lane.Access;EntryNode=entry;ExitNode=exit;Geometry=Array.AsReadOnly(points.ToArray());Stations=Array.AsReadOnly(stations.ToArray());LengthMetres=length;Physical=road.Physical;}
    }
    public readonly struct CompiledSpeedLimit
    {
        public readonly EntityId Id;
        public readonly int Lane;
        public readonly double Station;
        public readonly MeasuredValue MetresPerSecond;
        public readonly SpeedRuleKind Kind;
        public CompiledSpeedLimit(EntityId id,int lane,double station,MeasuredValue value,SpeedRuleKind kind=SpeedRuleKind.Limit){Id=id;Lane=lane;Station=station;MetresPerSecond=value;Kind=kind;}
    }
    public enum JunctionMovementRole { Crossing, RoundaboutEntry, RoundaboutExit, RoundaboutBypass }
    public sealed class CompiledJunctionMovement
    {
        public EntityId Id { get; }
        public EntityId JunctionId { get; }
        public JunctionTurn Turn { get; }
        public JunctionMovementRole Role { get; }
        public IReadOnlyList<WorldPoint> Geometry { get; }
        public IReadOnlyList<double> Distances { get; }
        public double LengthMetres=>Distances[Distances.Count-1];
        internal CompiledJunctionMovement(EntityId junction,JunctionMovement movement,AlignmentTable axis,JunctionMovementRole role=JunctionMovementRole.Crossing)
        {Id=movement.Id;JunctionId=junction;Turn=movement.Turn;Role=role;Geometry=Array.AsReadOnly(axis.Samples.Select(s=>s.Point).ToArray());Distances=Array.AsReadOnly(axis.Samples.Select(s=>s.SpatialDistance).ToArray());}
        public WorldPoint PointAt(double progress)
        {
            double distance=Math.Max(0,Math.Min(1,progress))*LengthMetres;int lo=0,hi=Distances.Count-1;
            while(lo+1<hi){int mid=(lo+hi)/2;if(Distances[mid]<=distance)lo=mid;else hi=mid;}
            return CurveMath.Lerp(Geometry[lo],Geometry[hi],(distance-Distances[lo])/(Distances[hi]-Distances[lo]));
        }
    }
    /// <summary>Immutable CSR graph. Contains no scenes, mutable authoring collections or Unity references.</summary>
    public sealed partial class NetworkSnapshot
    {
        public const int CompilerVersion=17;
        public EntityId MapId { get; }
        public MapCoordinates Coordinates { get; }
        public long SourceRevision { get; }
        public string Fingerprint { get; }
        public IReadOnlyList<CompiledLane> Lanes { get; }
        public IReadOnlyList<NetworkNode> Nodes { get; }
        public IReadOnlyList<NetworkEdge> Edges { get; }
        public IReadOnlyList<int> Offsets { get; }
        public IReadOnlyList<CompiledSpeedLimit> SpeedLimits { get; }
        public IReadOnlyList<CompiledSpeedSection> SpeedSections { get; }
        public IReadOnlyList<CompiledJunctionControl> JunctionControls { get; }
        public IReadOnlyList<CrossingGeometry> PedestrianCrossings { get; }
        public IReadOnlyList<CompiledSignal> Signals { get; }
        public IReadOnlyList<SignalGroup> SignalGroups { get; }
        public IReadOnlyList<JunctionPrecedence> JunctionPrecedence { get; }
        public IReadOnlyDictionary<EntityId,int> LaneIndices { get; }
        public IReadOnlyDictionary<EntityId,CompiledJunctionMovement> JunctionMovements { get; }
        public IReadOnlyList<JunctionConflict> JunctionConflicts { get; }
        public IReadOnlyList<CompiledJunctionIsland> JunctionIslands { get; }
        public IReadOnlyList<CompiledRoundabout> Roundabouts { get; }
        internal NetworkSnapshot(MapDocument map,CompiledLane[] lanes,NetworkNode[] nodes,NetworkEdge[] edges,int[] offsets,CompiledSpeedLimit[] speeds,string fingerprint,CompiledJunctionMovement[] movements,JunctionConflict[] conflicts,CompiledJunctionIsland[] islands,IReadOnlyList<CompiledSpeedSection> speedSections,IReadOnlyList<CompiledJunctionControl> controls,IReadOnlyList<JunctionPrecedence> precedence,IReadOnlyList<CrossingGeometry> crossings,IReadOnlyList<CompiledSignal> signals,IReadOnlyList<CompiledTrafficBoundary> boundaries)
        {MapId=map.Id;Coordinates=map.Coordinates;SourceRevision=map.Revision;Lanes=Array.AsReadOnly(lanes);Nodes=Array.AsReadOnly(nodes);Edges=Array.AsReadOnly(edges);Offsets=Array.AsReadOnly(offsets);SpeedLimits=Array.AsReadOnly(speeds);SpeedSections=speedSections;JunctionControls=controls;JunctionPrecedence=precedence;PedestrianCrossings=crossings;Signals=signals;TrafficBoundaries=boundaries;SignalGroups=Array.AsReadOnly(map.Entities.Values.OfType<SignalGroup>().OrderBy(g=>g.Id).ToArray());Fingerprint=fingerprint;LaneIndices=new ReadOnlyDictionary<EntityId,int>(lanes.Select((l,i)=>(l,i)).ToDictionary(p=>p.l.LaneId,p=>p.i));JunctionMovements=new ReadOnlyDictionary<EntityId,CompiledJunctionMovement>(movements.ToDictionary(m=>m.Id));JunctionConflicts=Array.AsReadOnly(conflicts);JunctionIslands=Array.AsReadOnly(islands);Roundabouts=Array.AsReadOnly(map.Entities.Values.OfType<Junction>().Where(j=>j.Roundabout!=null).OrderBy(j=>j.Id).Select(j=>new CompiledRoundabout(map,j)).ToArray());}
        public IReadOnlyList<int> FindPath(int from,int to,VehicleAccess vehicle=VehicleAccess.Cars)
        {
            if(from<0||from>=Nodes.Count||to<0||to>=Nodes.Count)throw new ArgumentOutOfRangeException();
            int mask=(int)vehicle;if(mask<=0||(mask&(mask-1))!=0||mask>16)throw new ArgumentException("Wybierz jedną klasę pojazdu.");
            if((Lanes[Nodes[from].Lane].Access&vehicle)==0||(Lanes[Nodes[to].Lane].Access&vehicle)==0)return Array.Empty<int>();
            var previous=Enumerable.Repeat(-1,Nodes.Count).ToArray();var queue=new Queue<int>();queue.Enqueue(from);previous[from]=from;
            while(queue.Count>0)
            {
                int node=queue.Dequeue();if(node==to)break;
                for(int i=Offsets[node];i<Offsets[node+1];i++)
                {var edge=Edges[i];if((edge.Access&vehicle)==0||previous[edge.To]>=0)continue;previous[edge.To]=node;queue.Enqueue(edge.To);}
            }
            if(previous[to]<0)return Array.Empty<int>();var path=new List<int>();for(int n=to;;n=previous[n]){path.Add(n);if(n==from)break;}path.Reverse();return path.AsReadOnly();
        }
        public bool CanReach(EntityId from,EntityId to,VehicleAccess vehicle=VehicleAccess.Cars)
        {return LaneIndices.TryGetValue(from,out int a)&&LaneIndices.TryGetValue(to,out int b)&&Lanes[a].EntryNode>=0&&Lanes[b].ExitNode>=0&&FindPath(Lanes[a].EntryNode,Lanes[b].ExitNode,vehicle).Count>0;}
        public WorldPoint PointOnEdge(int edgeIndex,double progress)
        {
            if(edgeIndex<0||edgeIndex>=Edges.Count||Measurements.Finite(progress,nameof(progress))<0||progress>1)throw new ArgumentOutOfRangeException();
            var edge=Edges[edgeIndex];var a=Nodes[edge.From];var b=Nodes[edge.To];
            if(edge.Kind==NetworkEdgeKind.Junction)return JunctionMovements[edge.Source].PointAt(progress);
            if(edge.Kind==NetworkEdgeKind.Continuation)return CurveMath.Lerp(a.Point,b.Point,progress);
            double station=a.Station+(b.Station-a.Station)*progress;
            return CurveMath.Lerp(PointOnLane(a.Lane,station),PointOnLane(b.Lane,station),progress);
        }
        private WorldPoint PointOnLane(int index,double station)
        {
            var lane=Lanes[index];bool forward=lane.Direction==LaneDirection.AlongAlignment;var ss=lane.Stations;int lo=0,hi=ss.Count-1;
            while(lo+1<hi){int mid=(lo+hi)/2;if(forward?ss[mid]<=station:ss[mid]>=station)lo=mid;else hi=mid;}
            double span=ss[hi]-ss[lo];double t=Math.Abs(span)<1e-12?0:(station-ss[lo])/span;
            return CurveMath.Lerp(lane.Geometry[lo],lane.Geometry[hi],Math.Max(0,Math.Min(1,t)));
        }
    }
    public sealed class NetworkCompilation
    {
        public NetworkSnapshot Snapshot { get; }
        public IReadOnlyList<NetworkIssue> Issues { get; }
        public int Components { get; }
        public bool ReadyForSimulation { get; }
        public int ErrorCount=>Issues.Count(i=>i.Severity==NetworkSeverity.Error);
        public string Summary=>Snapshot==null?$"Nie skompilowano sieci · błędy: {ErrorCount}":$"Pasy: {Snapshot.Lanes.Count} · krawędzie: {Snapshot.Edges.Count} · składowe: {Components}\nBłędy: {ErrorCount} · ostrzeżenia: {Issues.Count(i=>i.Severity==NetworkSeverity.Warning)} · "+(ReadyForSimulation?"sieć domknięta":"szkic wymaga uzupełnienia");
        internal NetworkCompilation(NetworkSnapshot snapshot,IEnumerable<NetworkIssue> issues,int components,bool ready)
        {Snapshot=snapshot;Issues=Array.AsReadOnly(issues.OrderByDescending(i=>i.Severity).ThenBy(i=>i.Entity).ThenBy(i=>i.Lane).ThenBy(i=>i.Code,StringComparer.Ordinal).ToArray());Components=components;ReadyForSimulation=ready;}
    }
}
