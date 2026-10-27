using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class NetworkCompilationTests
    {
        [TestCase(122.115459192586)][TestCase(100.00000000000003)][TestCase(127.3176794311123)][TestCase(246.112435432311)]
        public void TrueEndpointStationsAlwaysExistForNonIntegralConnectedRoadLengths(double length)
        {
            var a=Road(1,0,length);var b=Road(1,length,length+100);var map=Map(new[]{a,b});var lane=a.Lanes.Single(l=>l.IsMotorLane);
            foreach(bool strict in new[]{false,true})
            {
                var result=NetworkCompiler.Compile(map,new NetworkCompileOptions(strict));Assert.That(result.Snapshot,Is.Not.Null);
                Assert.That(result.Snapshot.CanReach(lane.Id,b.Lanes.Single(l=>l.IsMotorLane).Id),Is.True);
                double actual=RoadGeometry.Build(a).Axis.Length;
                Assert.That(result.Snapshot.Nodes.Any(n=>result.Snapshot.Lanes[n.Lane].LaneId==lane.Id&&n.Station==actual),Is.True);
            }
        }
        private static Road Road(int kind,double from=0,double to=100,double z=0)
        {var p=RoadProfiles.Create(kind).Instantiate();var r=RoadAuthoring.Segment(EntityId.New(),"Compile",AlignmentSegment.Line(new WorldPoint(from,0,z),new WorldPoint(to,0,z)),p.Lanes,0,0);return RoadProfiles.RepairRelations(p,Math.Abs(to-from)).Apply(r);}
        private static MapDocument Map(Road[] roads,bool connect=true)
        {var links=connect?new RoadPorts(roads).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet()).Cast<MapEntity>():Array.Empty<MapEntity>();return new MapDocument(EntityId.New(),"Compile",new MapCoordinates(),roads.Cast<MapEntity>().Concat(links));}
        [Test]
        public void CompiledConsumerReadsCsrAndReachesAnotherRoadWithoutScenes()
        {
            var a=Road(2);var b=Road(2,100,200);var map=Map(new[]{a,b});var result=NetworkCompiler.Compile(map);var snapshot=result.Snapshot;
            Assert.That(result.ErrorCount,Is.Zero);Assert.That(snapshot,Is.Not.Null);
            var first=a.Lanes.First(l=>l.IsMotorLane);var last=b.Lanes.Last(l=>l.IsMotorLane);
            Assert.That(snapshot.CanReach(first.Id,last.Id),Is.True);Assert.That(snapshot.CanReach(last.Id,first.Id),Is.False);
            Assert.That(snapshot.Edges.Any(e=>e.Kind==NetworkEdgeKind.Continuation),Is.True);Assert.That(snapshot.Edges.Any(e=>e.Kind==NetworkEdgeKind.LaneChange),Is.True);
            Assert.That(snapshot.Offsets.Count,Is.EqualTo(snapshot.Nodes.Count+1));Assert.That(snapshot.Offsets.Last(),Is.EqualTo(snapshot.Edges.Count));
            for(int n=0;n<snapshot.Nodes.Count;n++)for(int i=snapshot.Offsets[n];i<snapshot.Offsets[n+1];i++)Assert.That(snapshot.Edges[i].From,Is.EqualTo(n));
            for(int i=0;i<snapshot.Edges.Count;i++)
            {Assert.That(Vector3d.Between(snapshot.PointOnEdge(i,0),snapshot.Nodes[snapshot.Edges[i].From].Point).Length,Is.LessThan(1e-7));Assert.That(Vector3d.Between(snapshot.PointOnEdge(i,1),snapshot.Nodes[snapshot.Edges[i].To].Point).Length,Is.LessThan(1e-7));}
        }
        [Test]
        public void SnapshotAndReachabilityAreDeterministicAcrossOrderRevisionAndMapRoundTrip()
        {
            var roads=new[]{Road(2),Road(2,100,200)};var map=Map(roads);var a=NetworkCompiler.Compile(map).Snapshot;
            var b=NetworkCompiler.Compile(map.WithEntities(map.Entities.Values.Reverse(),12)).Snapshot;var c=NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(map))).Snapshot;
            Assert.That(b.Fingerprint,Is.EqualTo(a.Fingerprint));Assert.That(c.Fingerprint,Is.EqualTo(a.Fingerprint));Assert.That(b.SourceRevision,Is.EqualTo(12));
            var from=roads[0].Lanes.First(l=>l.IsMotorLane).Id;var to=roads[1].Lanes.Last(l=>l.IsMotorLane).Id;
            Assert.That(c.CanReach(from,to),Is.True);Assert.That(c.Edges.Select(e=>(e.From,e.To,e.Kind)),Is.EqualTo(a.Edges.Select(e=>(e.From,e.To,e.Kind))));
            Assert.Throws<NotSupportedException>(()=>((System.Collections.Generic.IList<NetworkNode>)a.Nodes)[0]=default);
        }
        [Test]
        public void CoincidentRoadsWithoutAuthoredConnectionsAreNotSilentlyConnected()
        {
            var a=Road(1);var b=Road(1,100,200);var result=NetworkCompiler.Compile(Map(new[]{a,b},false));
            Assert.That(result.Snapshot.CanReach(a.Lanes.Single(l=>l.IsMotorLane).Id,b.Lanes.Single(l=>l.IsMotorLane).Id),Is.False);
            Assert.That(result.Issues.Any(i=>i.Code=="MissingConnection"),Is.True);Assert.That(result.Components,Is.EqualTo(2));
        }
        [Test]
        public void AgainstAlignmentTrafficUsesTheOppositeRoadOrder()
        {
            var a=Road(0);var b=Road(0,100,200);var s=NetworkCompiler.Compile(Map(new[]{a,b})).Snapshot;
            var x=a.Lanes.Single(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Id;var y=b.Lanes.Single(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Id;
            Assert.That(s.CanReach(y,x),Is.True);Assert.That(s.CanReach(x,y),Is.False);
        }
        [TestCase(false)][TestCase(true)]
        public void EndingTaperHasDirectedMergeOrReverseSplitInsteadOfTeleportation(bool against)
        {
            var road=Road(8);if(against)road=road.With(lanes:road.Lanes.Select(l=>new Lane(l.Id,LaneDirection.AgainstAlignment,l.WidthMetres,l.Kind,l.Access,l.RightMarking,l.Turns,l.WidthProfile,l.Carriageway)));
            var result=NetworkCompiler.Compile(Map(new[]{road}));Assert.That(result.ErrorCount,Is.Zero);var snapshot=result.Snapshot;
            var lanes=road.Lanes.Where(l=>l.IsMotorLane).ToArray();
            Assert.That(snapshot.CanReach(against?lanes[1].Id:lanes[2].Id,against?lanes[2].Id:lanes[1].Id),Is.True);
            Assert.That(snapshot.CanReach(against?lanes[2].Id:lanes[1].Id,against?lanes[1].Id:lanes[2].Id),Is.False);
            Assert.That(snapshot.Edges.Where(e=>e.Kind==(against?NetworkEdgeKind.Split:NetworkEdgeKind.Merge)).All(e=>e.LengthMetres>0),Is.True);
        }
        [Test]
        public void LaneChangeCannotBeUsedToTravelBackwardsAlongTheRoad()
        {
            var road=Road(2);var s=NetworkCompiler.Compile(Map(new[]{road})).Snapshot;var lanes=road.Lanes.Where(l=>l.IsMotorLane).ToArray();
            int a=s.Nodes.Select((n,i)=>(n,i)).Single(p=>s.Lanes[p.n.Lane].LaneId==lanes[0].Id&&p.n.Station==75).i;
            int b=s.Nodes.Select((n,i)=>(n,i)).Single(p=>s.Lanes[p.n.Lane].LaneId==lanes[1].Id&&p.n.Station==25).i;
            Assert.That(s.FindPath(a,b),Is.Empty);
        }
        [Test]
        public void ReachabilityKeepsTheSameVehicleClassThroughEveryEdge()
        {
            var road=Road(2);var ids=road.Lanes.Where(l=>l.IsMotorLane).Select(l=>l.Id).ToArray();
            road=road.With(lanes:road.Lanes.Select(l=>l.Id==ids[1]?new Lane(l.Id,l.Direction,l.WidthMetres,LaneKind.Bus,VehicleAccess.Buses|VehicleAccess.Emergency,l.RightMarking,l.Turns,l.WidthProfile,l.Carriageway):l));
            var snapshot=NetworkCompiler.Compile(Map(new[]{road})).Snapshot;
            Assert.That(snapshot.CanReach(ids[0],ids[1],VehicleAccess.Cars),Is.False);Assert.That(snapshot.CanReach(ids[0],ids[1],VehicleAccess.Buses),Is.True);
            Assert.Throws<ArgumentException>(()=>snapshot.CanReach(ids[0],ids[1],VehicleAccess.All));
        }
        [Test]
        public void DraftCompilationAllowsOpenEndsButReadinessReportsThemAsErrors()
        {
            var map=Map(new[]{Road(1)});var draft=NetworkCompiler.Compile(map);var strict=NetworkCompiler.Compile(map,new NetworkCompileOptions(true));
            Assert.That(draft.Snapshot,Is.Not.Null);Assert.That(draft.ErrorCount,Is.Zero);Assert.That(draft.ReadyForSimulation,Is.False);
            Assert.That(strict.ErrorCount,Is.EqualTo(2));Assert.That(strict.ReadyForSimulation,Is.False);Assert.That(strict.Snapshot.Fingerprint,Is.EqualTo(draft.Snapshot.Fingerprint));
        }
        [Test]
        public void ClosedDirectedLoopPassesReadinessAndIsTraversableAcrossAllRoads()
        {
            var points=new[]{new WorldPoint(0,0,0),new WorldPoint(90,0,0),new WorldPoint(90,0,90),new WorldPoint(0,0,90),new WorldPoint(0,0,0)};var previous=Array.Empty<Road>();
            for(int n=2;n<=points.Length;n++)previous=RoadAuthoring.CurveThrough(points.Take(n).ToArray(),previous,EntityId.New(),RoadProfiles.Create(1).Instantiate().Lanes);
            var result=NetworkCompiler.Compile(Map(previous),new NetworkCompileOptions(true));Assert.That(result.ErrorCount,Is.Zero);Assert.That(result.ReadyForSimulation,Is.True);
            var lanes=previous.Select(r=>r.Lanes.Single(l=>l.IsMotorLane).Id).ToArray();foreach(var a in lanes)foreach(var b in lanes)Assert.That(result.Snapshot.CanReach(a,b),Is.True);
        }
        [Test]
        public void SpatiallyBrokenReferencesAndDuplicateSocketsCannotProduceAUsableSnapshot()
        {
            var a=Road(1);var b=Road(1,120,220);var c=new LaneConnection(EntityId.New(),new LaneEndpoint(a.Id,a.Lanes.Single(l=>l.IsMotorLane).Id,RoadEnd.End),new LaneEndpoint(b.Id,b.Lanes.Single(l=>l.IsMotorLane).Id,RoadEnd.Start));
            var map=new MapDocument(EntityId.New(),"Bad",new MapCoordinates(),new MapEntity[]{a,b,c});var bad=NetworkCompiler.Compile(map);
            Assert.That(bad.Snapshot,Is.Null);Assert.That(bad.Issues.Any(i=>i.Code=="ConnectionGeometry"),Is.True);
            b=b.With(alignment:new ReferenceAlignment(new[]{AlignmentSegment.Line(new WorldPoint(100,0,0),new WorldPoint(200,0,0))}));
            var duplicate=new LaneConnection(EntityId.New(),c.From,c.To);bad=NetworkCompiler.Compile(map.WithEntities(new MapEntity[]{a,b,c,duplicate},0));
            Assert.That(bad.Snapshot,Is.Null);Assert.That(bad.Issues.Any(i=>i.Code=="OccupiedSocket"),Is.True);
        }
        [Test]
        public void CurvedLaneAndManoeuvreLengthsUseCurvedGeometry()
        {
            var p=RoadProfiles.Create(2);var road=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Curve",AlignmentSegment.Bezier(new WorldPoint(0,0,0),new WorldPoint(0,0,100),new WorldPoint(100,0,100),new WorldPoint(100,0,0)),p.Lanes,0,0));
            var s=NetworkCompiler.Compile(Map(new[]{road})).Snapshot;Assert.That(s.Lanes.All(l=>l.LengthMetres>180),Is.True);
            Assert.That(s.Edges.Where(e=>e.Kind==NetworkEdgeKind.LaneChange).Any(e=>e.LengthMetres>Vector3d.Between(s.Nodes[e.From].Point,s.Nodes[e.To].Point).Length+0.001),Is.True);
        }
    }
}
