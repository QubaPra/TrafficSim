using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class TrafficBoundary : MapEntity
    {
        public EntityId RoadId { get; }
        public RoadEnd End { get; }
        public string Name { get; }
        public double SourceWeight { get; }
        public double DestinationWeight { get; }
        public TrafficBoundary(EntityId id,EntityId road,RoadEnd end,string name,double sourceWeight=1,double destinationWeight=1):base(id)
        {
            if(road.IsEmpty||!Enum.IsDefined(typeof(RoadEnd),end)||string.IsNullOrWhiteSpace(name)||name.Length>80)throw new ArgumentException("Punkt ruchu wymaga drogi, końca i nazwy (1–80 znaków).");
            if(Measurements.Finite(sourceWeight,nameof(sourceWeight))<0||sourceWeight>1000000||Measurements.Finite(destinationWeight,nameof(destinationWeight))<0||destinationWeight>1000000)throw new ArgumentException("Wagi punktu: 0–1 000 000. Zero wyłącza wybór tego źródła lub celu.");
            RoadId=road;End=end;Name=name.Trim();SourceWeight=sourceWeight;DestinationWeight=destinationWeight;
        }
        public TrafficBoundary WithAnchor(EntityId road,RoadEnd end)=>new TrafficBoundary(Id,road,end,Name,SourceWeight,DestinationWeight);
    }
    public sealed class BoundaryGeometry
    {
        public TrafficBoundary Boundary { get; }
        public Road Road { get; }
        public RoadEndpointEditing.EndFrame Frame { get; }
        public IReadOnlyList<LaneEndpoint> Sources { get; }
        public IReadOnlyList<LaneEndpoint> Destinations { get; }
        public string Error { get; }
        public bool Valid=>Error==null;
        internal BoundaryGeometry(TrafficBoundary boundary,Road road,RoadEndpointEditing.EndFrame frame,IEnumerable<LaneEndpoint> sources,IEnumerable<LaneEndpoint> destinations,string error)
        {Boundary=boundary;Road=road;Frame=frame;Sources=Array.AsReadOnly(sources.ToArray());Destinations=Array.AsReadOnly(destinations.ToArray());Error=error;}
    }
    public sealed class CompiledTrafficBoundary
    {
        public EntityId Id { get; }
        public EntityId RoadId { get; }
        public RoadEnd End { get; }
        public string Name { get; }
        public WorldPoint Point { get; }
        public double SourceWeight { get; }
        public double DestinationWeight { get; }
        public IReadOnlyList<int> SourceLanes { get; }
        public IReadOnlyList<int> DestinationLanes { get; }
        internal CompiledTrafficBoundary(BoundaryGeometry geometry,IReadOnlyDictionary<EntityId,int> lanes)
        {var b=geometry.Boundary;Id=b.Id;RoadId=b.RoadId;End=b.End;Name=b.Name;Point=geometry.Frame.Point;SourceWeight=geometry.Sources.Count>0?b.SourceWeight:0;DestinationWeight=geometry.Destinations.Count>0?b.DestinationWeight:0;SourceLanes=Array.AsReadOnly(geometry.Sources.Select(p=>lanes[p.LaneId]).ToArray());DestinationLanes=Array.AsReadOnly(geometry.Destinations.Select(p=>lanes[p.LaneId]).ToArray());}
    }
    public readonly struct TrafficChoice
    {
        public readonly EntityId Boundary;
        public readonly double Weight,Probability;
        internal TrafficChoice(EntityId id,double weight,double sum){Boundary=id;Weight=weight;Probability=weight/sum;}
    }
    public static class TrafficBoundaries
    {
        /// <summary>One editor weight belongs to the whole endpoint, never to an individual lane.</summary>
        public static TrafficBoundary WithWeight(MapDocument map,EntityId roadId,RoadEnd end,double weight,EntityId? id=null,string name="Punkt ruchu")
        {
            var probe=new TrafficBoundary(id??EntityId.New(),roadId,end,name,0,0);var geometry=Describe(map,probe);
            if(!geometry.Valid)throw new ArgumentException(geometry.Error);
            return new TrafficBoundary(probe.Id,roadId,end,name,geometry.Sources.Count>0?weight:0,geometry.Destinations.Count>0?weight:0);
        }
        public static BoundaryGeometry Describe(MapDocument map,TrafficBoundary boundary)
        {
            var road=(Road)map.Entities[boundary.RoadId];var frame=new RoadEndpointEditing.EndFrame(road,boundary.End);double station=boundary.End==RoadEnd.Start?0:frame.Axis.Length;var occupied=map.Entities.Values.OfType<LaneConnection>().SelectMany(c=>new[]{c.From,c.To}).Where(e=>e.RoadId==road.Id&&e.End==boundary.End).Select(e=>e.LaneId).ToHashSet();var lanes=road.Lanes.Where(l=>l.IsTrafficLane&&l.WidthAt(station,frame.Axis.Length)>=0.1&&!occupied.Contains(l.Id)).ToArray();
            var sources=lanes.Where(l=>(l.Direction==LaneDirection.AlongAlignment)==(boundary.End==RoadEnd.Start)).Select(l=>new LaneEndpoint(road.Id,l.Id,boundary.End)).ToArray();var destinations=lanes.Where(l=>(l.Direction==LaneDirection.AlongAlignment)!=(boundary.End==RoadEnd.Start)).Select(l=>new LaneEndpoint(road.Id,l.Id,boundary.End)).ToArray();string error=null;
            var owner=JunctionRules.Owner(map,road.Id);
            if(owner!=null&&(!owner.Arms.Contains(road.Id)||boundary.End!=RoadEnd.End))error="Punkt ruchu można umieścić na zewnętrznym końcu wlotu, poza wnętrzem skrzyżowania lub obwiednią ronda.";
            else if(lanes.Length==0)error="Brak wolnych czynnych pasów na tym końcu. Przenieś punkt na koniec sieci lub go usuń.";
            else if(boundary.SourceWeight>0&&sources.Length==0&&!road.Lanes.Any(l=>l.IsTrafficLane&&l.WidthAt(station,frame.Axis.Length)>=.1&&(l.Direction==LaneDirection.AlongAlignment)==(boundary.End==RoadEnd.Start)))error="Ten koniec nie ma pasa wjazdu do sieci. Waga źródła musi wynosić 0.";
            else if(boundary.DestinationWeight>0&&destinations.Length==0&&!road.Lanes.Any(l=>l.IsTrafficLane&&l.WidthAt(station,frame.Axis.Length)>=.1&&(l.Direction==LaneDirection.AlongAlignment)!=(boundary.End==RoadEnd.Start)))error="Ten koniec nie ma pasa wyjazdu z sieci. Waga celu musi wynosić 0.";
            return new BoundaryGeometry(boundary,road,frame,sources,destinations,error);
        }
        public static IReadOnlyList<BoundaryGeometry> Analyze(MapDocument map,ICollection<NetworkIssue> issues=null,bool readiness=false)
        {
            var values=new List<BoundaryGeometry>();foreach(var b in map.Entities.Values.OfType<TrafficBoundary>().OrderBy(b=>b.Id))
            {try{var g=Describe(map,b);if(!g.Valid){if(issues==null)throw new ArgumentException(g.Error);issues.Add(new NetworkIssue(readiness?NetworkSeverity.Error:NetworkSeverity.Warning,"InvalidTrafficBoundary",b.Id,g.Error));}values.Add(g);}catch(ArgumentException e){if(issues==null)throw;issues.Add(new NetworkIssue(readiness?NetworkSeverity.Error:NetworkSeverity.Warning,"InvalidTrafficBoundary",b.Id,e.Message));}}
            return values.AsReadOnly();
        }
        public static IEnumerable<TrafficBoundary> Remap(MapDocument source,IEnumerable<RoadStationRemap> remapping,IEnumerable<MapEntity> supplied)
        {
            var groups=remapping.GroupBy(r=>r.SourceRoad).ToDictionary(g=>g.Key,g=>g.ToArray());var values=supplied.ToDictionary(e=>e.Id);foreach(var b in source.Entities.Values.OfType<TrafficBoundary>().Where(b=>!values.ContainsKey(b.Id)))if(groups.TryGetValue(b.RoadId,out var mappings))
            {
                var old=(Road)source.Entities[b.RoadId];double station=b.End==RoadEnd.Start?0:AlignmentTable.Build(old.Alignment,old.Elevation).Length;var range=mappings.FirstOrDefault(r=>station>=r.From-1e-6&&station<=r.To+1e-6);if(range==null)throw new ArgumentException("Przebudowa usuwa koniec z punktem ruchu. Przenieś lub usuń punkt przed tą operacją.");
                var road=values.TryGetValue(range.TargetRoad,out var e)?(Road)e:(Road)source.Entities[range.TargetRoad];double length=AlignmentTable.Build(road.Alignment,road.Elevation).Length,s=range.MapStation(station);RoadEnd end;if(Math.Abs(s)<1e-5)end=RoadEnd.Start;else if(Math.Abs(s-length)<1e-5)end=RoadEnd.End;else throw new ArgumentException("Punkt ruchu znalazłby się wewnątrz scalonej drogi. Usuń lub przenieś go przed scalaniem.");yield return b.WithAnchor(road.Id,end);
            }
        }
        public static IReadOnlyList<EntityId> DependentDeletes(MapDocument source,IEnumerable<EntityId> deletes,IEnumerable<MapEntity> upserts=null)
        {var ids=deletes.ToHashSet();var updated=(upserts??Array.Empty<MapEntity>()).Select(e=>e.Id).ToHashSet();foreach(var b in source.Entities.Values.OfType<TrafficBoundary>().Where(b=>ids.Contains(b.RoadId)&&!updated.Contains(b.Id)))ids.Add(b.Id);return Array.AsReadOnly(ids.OrderBy(id=>id).ToArray());}
        public static void Diagnose(NetworkSnapshot snapshot,ICollection<NetworkIssue> issues,bool ready)
        {
            if(snapshot.TrafficBoundaries.Count==0)return;var severity=ready?NetworkSeverity.Error:NetworkSeverity.Warning;
            if(!snapshot.TrafficBoundaries.Any(b=>b.SourceWeight>0))issues.Add(new NetworkIssue(severity,"NoTrafficSource",snapshot.MapId,"Żaden punkt ruchu nie ma dodatniej wagi źródła."));
            if(!snapshot.TrafficBoundaries.Any(b=>b.DestinationWeight>0))issues.Add(new NetworkIssue(severity,"NoTrafficDestination",snapshot.MapId,"Żaden punkt ruchu nie ma dodatniej wagi celu."));
            foreach(var b in snapshot.TrafficBoundaries.Where(b=>b.SourceWeight>0))if(snapshot.ReachableTrafficDestinations(b.Id,VehicleAccess.All).Count==0)issues.Add(new NetworkIssue(severity,"UnreachableTrafficDestination",b.Id,"Źródło nie ma osiągalnego, innego celu z dodatnią wagą. Sprawdź kierunki, połączenia, dostęp klas pojazdów i wagi."));
        }
    }
    public sealed partial class NetworkSnapshot
    {
        public IReadOnlyList<CompiledTrafficBoundary> TrafficBoundaries { get; }
        private static void CheckVehicle(VehicleAccess vehicle,bool multiple=false)
        {int mask=(int)vehicle;if(mask<=0||mask>31||!multiple&&(mask&(mask-1))!=0)throw new ArgumentException("Wybierz jedną klasę pojazdu.");}
        public IReadOnlyList<TrafficChoice> TrafficSources(VehicleAccess vehicle=VehicleAccess.Cars)
        {CheckVehicle(vehicle);var active=TrafficBoundaries.Where(b=>b.SourceWeight>0&&b.SourceLanes.Any(l=>(Lanes[l].Access&vehicle)!=0)).ToArray();double sum=active.Sum(b=>b.SourceWeight);return Array.AsReadOnly(active.Select(b=>new TrafficChoice(b.Id,b.SourceWeight,sum)).ToArray());}
        public IReadOnlyList<TrafficChoice> ReachableTrafficDestinations(EntityId source,VehicleAccess vehicle=VehicleAccess.Cars)
        {
            CheckVehicle(vehicle,true);var start=TrafficBoundaries.SingleOrDefault(b=>b.Id==source);if(start==null||start.SourceWeight<=0)return Array.Empty<TrafficChoice>();var seen=new VehicleAccess[Nodes.Count];var queue=new Queue<int>();foreach(int lane in start.SourceLanes){int node=Lanes[lane].EntryNode;var access=Lanes[lane].Access&vehicle;if(node>=0&&access!=0){seen[node]|=access;queue.Enqueue(node);}}
            while(queue.Count>0){int node=queue.Dequeue();for(int i=Offsets[node];i<Offsets[node+1];i++){var edge=Edges[i];var access=seen[node]&edge.Access&Lanes[Nodes[edge.To].Lane].Access;if((access&~seen[edge.To])==0)continue;seen[edge.To]|=access;queue.Enqueue(edge.To);}}
            var choices=TrafficBoundaries.Where(b=>b.Id!=source&&b.DestinationWeight>0&&b.DestinationLanes.Any(l=>Lanes[l].ExitNode>=0&&seen[Lanes[l].ExitNode]!=0)).ToArray();double sum=choices.Sum(b=>b.DestinationWeight);return Array.AsReadOnly(choices.Select(b=>new TrafficChoice(b.Id,b.DestinationWeight,sum)).ToArray());
        }
        public IReadOnlyList<int> FindTrafficPath(EntityId source,EntityId destination,VehicleAccess vehicle=VehicleAccess.Cars)
        {
            CheckVehicle(vehicle);var a=TrafficBoundaries.SingleOrDefault(b=>b.Id==source);var b=TrafficBoundaries.SingleOrDefault(b=>b.Id==destination);if(a==null||b==null||a.Id==b.Id||a.SourceWeight<=0||b.DestinationWeight<=0)return Array.Empty<int>();var goals=b.DestinationLanes.Where(l=>(Lanes[l].Access&vehicle)!=0).Select(l=>Lanes[l].ExitNode).Where(n=>n>=0).ToHashSet();var previous=Enumerable.Repeat(-1,Nodes.Count).ToArray();var queue=new Queue<int>();
            foreach(int lane in a.SourceLanes){int node=Lanes[lane].EntryNode;if(node>=0&&(Lanes[lane].Access&vehicle)!=0&&previous[node]<0){previous[node]=node;queue.Enqueue(node);}}
            int end=-1;while(queue.Count>0){int n=queue.Dequeue();if(goals.Contains(n)){end=n;break;}for(int i=Offsets[n];i<Offsets[n+1];i++){var edge=Edges[i];if(previous[edge.To]>=0||(edge.Access&vehicle)==0)continue;previous[edge.To]=n;queue.Enqueue(edge.To);}}
            if(end<0)return Array.Empty<int>();var path=new List<int>();for(int n=end;;n=previous[n]){path.Add(n);if(previous[n]==n)break;}path.Reverse();return path.AsReadOnly();
        }
    }
}
