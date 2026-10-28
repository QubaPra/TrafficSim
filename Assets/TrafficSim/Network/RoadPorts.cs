using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum PortState { Connected, Open, WrongDirection, Misaligned, Incompatible, Occupied }
    public sealed class RoadPort
    {
        public LaneEndpoint Endpoint { get; }
        public WorldPoint Point { get; }
        public Vector3d Travel { get; }
        public VehicleAccess Access { get; }
        public double Width { get; }
        public bool Exit { get; }
        public PortState State { get; internal set; }=PortState.Open;
        public RoadPort Peer { get; internal set; }
        public bool IsJunctionPort { get; internal set; }
        public bool IsInternal { get; internal set; }
        internal RoadPort(Road road,Lane lane,RoadEnd end,WorldPoint point,Vector3d tangent,double width)
        {Endpoint=new LaneEndpoint(road.Id,lane.Id,end);Point=point;Travel=tangent*(lane.Direction==LaneDirection.AlongAlignment?1:-1);Exit=(lane.Direction==LaneDirection.AlongAlignment)==(end==RoadEnd.End);Access=lane.Access;Width=width;}
    }
    /// <summary>Direct end sockets only. Spatial buckets avoid quadratic scans; junction movements belong to E6/E7.</summary>
    public sealed class RoadPorts
    {
        public IReadOnlyList<RoadPort> Ports { get; }
        public RoadPorts(IEnumerable<Road> roads,Func<Road,AlignmentTable> getAxis=null,double tolerance=0.2,IEnumerable<LaneConnection> preferred=null,IEnumerable<Junction> junctions=null)
        {
            var ports=new List<RoadPort>();var ordered=roads.OrderBy(r=>r.Id).ToArray();var owners=(junctions??Array.Empty<Junction>()).ToArray();
            foreach(var road in ordered)
            {
                var axis=getAxis?.Invoke(road)??AlignmentTable.Build(road.Alignment,road.Elevation);
                foreach(var end in new[]{RoadEnd.Start,RoadEnd.End})
                {
                    double parameter=end==RoadEnd.Start?0:road.Alignment.Segments.Count,station=end==RoadEnd.Start?0:axis.Length;
                    var section=RoadCrossSection.At(road,station,axis.Length);var tangent=axis.AxisDerivative(parameter).Normalized;var right=new Vector3d(tangent.Z,0,-tangent.X).Normalized;
                    for(int i=0;i<road.Lanes.Count;i++)if(road.Lanes[i].IsTrafficLane && section.Widths[i]>0.05)
                        ports.Add(new RoadPort(road,road.Lanes[i],end,(right*section.Centre(i)).AddTo(axis.PointAt(parameter)),tangent,section.Widths[i]));
                }
            }
            var buckets=new Dictionary<(long x,long y,long z),List<RoadPort>>();
            var ring=owners.SelectMany(j=>j.Roundabout?.Sections.Select(s=>s.RoadId)??Array.Empty<EntityId>()).ToHashSet();foreach(var port in ports)port.IsInternal=ring.Contains(port.Endpoint.RoadId);
            var byRoad=ordered.ToDictionary(r=>r.Id);var internalPairs=new HashSet<(EntityId,EntityId,EntityId,EntityId)>();
            foreach(var junction in owners.Where(j=>j.Roundabout!=null))
            {
                var sections=junction.Roundabout.Sections;
                for(int i=0;i<sections.Count;i++)if(byRoad.TryGetValue(sections[i].RoadId,out var a)&&byRoad.TryGetValue(sections[(i+1)%sections.Count].RoadId,out var b))
                    for(int k=0;k<Math.Min(a.Lanes.Count,b.Lanes.Count);k++)internalPairs.Add((a.Id,a.Lanes[k].Id,b.Id,b.Lanes[k].Id));
            }
            foreach(var junction in owners)foreach(var port in ports.Where(p=>junction.Arms.Contains(p.Endpoint.RoadId)&&p.Endpoint.End==RoadEnd.Start))
            {port.IsJunctionPort=true;if(junction.Movements.Any(m=>m.Enabled&&(Same(m.From,port.Endpoint)||Same(m.To,port.Endpoint))))port.State=PortState.Connected;}
            (long x,long y,long z) Cell(WorldPoint p)=>((long)Math.Floor(p.X/tolerance),(long)Math.Floor(p.Y/tolerance),(long)Math.Floor(p.Z/tolerance));
            foreach(var p in ports){var key=Cell(p.Point);if(!buckets.TryGetValue(key,out var list))buckets.Add(key,list=new List<RoadPort>());list.Add(p);}
            bool Compatible(RoadPort a,RoadPort b)
            {
                if(a.Exit==b.Exit||(a.Access&b.Access)==VehicleAccess.None||Vector3d.Dot(a.Travel,b.Travel)<=0.98)return false;
                if(!a.IsInternal&&!b.IsInternal)return true;var from=a.Exit?a:b;var to=a.Exit?b:a;
                return a.IsInternal&&b.IsInternal&&from.Endpoint.End==RoadEnd.End&&to.Endpoint.End==RoadEnd.Start&&internalPairs.Contains((from.Endpoint.RoadId,from.Endpoint.LaneId,to.Endpoint.RoadId,to.Endpoint.LaneId));
            }
            var byEnd=ports.ToDictionary(p=>(p.Endpoint.RoadId,p.Endpoint.LaneId,p.Endpoint.End));
            foreach(var connection in (preferred??Array.Empty<LaneConnection>()).OrderBy(c=>c.Id))
            {
                if(!byEnd.TryGetValue((connection.From.RoadId,connection.From.LaneId,connection.From.End),out var a)||!byEnd.TryGetValue((connection.To.RoadId,connection.To.LaneId,connection.To.End),out var b))continue;
                if(!a.IsJunctionPort&&!b.IsJunctionPort&&a.Peer==null&&b.Peer==null&&Compatible(a,b)&&Vector3d.Between(a.Point,b.Point).Length<=tolerance)
                {a.Peer=b;b.Peer=a;a.State=b.State=PortState.Connected;}
            }
            foreach(var port in ports)
            {
                if(port.IsJunctionPort)continue;
                var cell=Cell(port.Point);var nearby=new List<RoadPort>();
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++)
                    if(buckets.TryGetValue((cell.x+x,cell.y+y,cell.z+z),out var list))nearby.AddRange(list.Where(p=>!ReferenceEquals(p,port)&&
                        (p.Endpoint.RoadId!=port.Endpoint.RoadId||p.Endpoint.End!=port.Endpoint.End)&&Vector3d.Between(p.Point,port.Point).Length<=tolerance));
                if(port.Peer!=null)continue;
                var matching=nearby.Where(p=>!p.IsJunctionPort&&p.Peer==null&&Compatible(p,port))
                    .OrderBy(p=>Vector3d.Between(port.Point,p.Point).Length).ThenBy(p=>p.Endpoint.RoadId).ThenBy(p=>p.Endpoint.LaneId).FirstOrDefault();
                if(matching!=null){port.Peer=matching;matching.Peer=port;port.State=matching.State=PortState.Connected;}
                else if(nearby.Count>0)port.State=nearby.Any(p=>p.Peer!=null&&Compatible(p,port))?PortState.Occupied:nearby.All(p=>p.Exit==port.Exit)?PortState.WrongDirection:
                    nearby.All(p=>(p.Access&port.Access)==VehicleAccess.None)?PortState.Incompatible:PortState.Misaligned;
            }
            Ports=ports.AsReadOnly();
        }
        public static bool Same(LaneEndpoint a,LaneEndpoint b)=>a.RoadId==b.RoadId && a.LaneId==b.LaneId && a.End==b.End;
        public IEnumerable<LaneConnection> Connections(IEnumerable<LaneConnection> existing,ISet<EntityId> affected)
        {
            var old=existing.ToArray();
            foreach(var port in Ports.Where(p=>p.Exit&&p.Peer!=null&&(affected.Contains(p.Endpoint.RoadId)||affected.Contains(p.Peer.Endpoint.RoadId))))
            {
                var match=old.FirstOrDefault(c=>Same(c.From,port.Endpoint)&&Same(c.To,port.Peer.Endpoint));
                yield return match??new LaneConnection(EntityId.New(),port.Endpoint,port.Peer.Endpoint);
            }
        }
    }
}
