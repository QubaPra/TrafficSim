using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class RoundaboutCompositionTests
    {
        private static MapDocument Apply(MapDocument map,JunctionProposal p)
        {
            Assert.That(p.Valid,Is.True,p.Error);var changes=p.Roads.Cast<MapEntity>().Append(p.Junction).ToDictionary(e=>e.Id);var affected=p.Roads.Select(r=>r.Id).ToHashSet();var roads=map.Entities.Values.OfType<Road>().Where(r=>!affected.Contains(r.Id)).Concat(p.Roads).ToArray();var junctions=map.Entities.Values.OfType<Junction>().Where(j=>j.Id!=p.Junction.Id).Append(p.Junction).ToArray();var old=map.Entities.Values.OfType<LaneConnection>().ToArray();
            var links=new RoadPorts(roads,preferred:old,junctions:junctions).Connections(old,affected).ToArray();return map.WithEntities(map.Entities.Values.Where(e=>!changes.ContainsKey(e.Id)&&!(e is LaneConnection c&&(affected.Contains(c.From.RoadId)||affected.Contains(c.To.RoadId)))).Concat(changes.Values).Concat(links),map.Revision+1);
        }
        private static JunctionProposal Node(MapDocument map,double x,bool round,int lanes=1)
        {
            var settings=JunctionTemplates.Create(round?3:1);if(round)settings=settings.WithRoundabout(new RoundaboutSettings(laneCount:lanes));settings=settings.WithApproaches(settings.Approaches.Select(a=>a.With(distance:30,incoming:lanes,outgoing:lanes)));return JunctionGenerator.Create(map,new WorldPoint(x,0,0),settings);
        }
        private static LaneEndpoint Socket(MapDocument map,Junction j,int arm,LaneDirection direction)
        {var road=(Road)map.Entities[j.Arms[arm]];var lanes=road.Lanes.Where(l=>l.IsMotorLane&&l.Direction==direction);var lane=direction==LaneDirection.AgainstAlignment?lanes.Last():lanes.First();return new LaneEndpoint(road.Id,lane.Id,RoadEnd.End);}
        private static MapDocument Irregular(out Junction j,bool skew=false)
        {
            var map=MapDocument.Create("Irregular");var angles=skew?new[]{0.0,90,180,270}:new[]{0.0,40,180,270};var settings=new JunctionSettings(approaches:angles.Select((a,i)=>new JunctionApproach(a,distance:45,offsetX:skew&&i==0?10:0,offsetZ:skew&&i==0?20:0)));var p=JunctionGenerator.Create(map,default,settings);map=Apply(map,p);j=p.Junction;return map;
        }
        [TestCase(false)][TestCase(true)]
        public void AssistedConversionFitsIrregularFourArmNodesWithoutGrowingTheIsland(bool skew)
        {
            var map=Irregular(out var j,skew);string original=MapJson.Serialize(map);var settings=new RoundaboutSettings();Assert.Throws<ArgumentException>(()=>RoundaboutConversion.Plan(map,j,settings));var p=RoundaboutConversion.Plan(map,j,settings,true);var result=p.Apply(map,2);
            Assert.That(MapJson.Serialize(map),Is.EqualTo(original));Assert.That(p.Junction.Settings.Roundabout,Is.SameAs(settings));Assert.That(p.Junction.Arms,Is.EqualTo(j.Arms));Assert.That(p.Deletes,Is.Empty);Assert.That(NetworkCompiler.Compile(result).ErrorCount,Is.Zero);Assert.That(p.Junction.Settings.Approaches.Select(a=>a.AngleDegrees),Is.Not.EqualTo(j.Settings.Approaches.Select(a=>a.AngleDegrees)));
        }
        [Test]
        public void AssistedConversionRetainsCurvedApproachRoadFarEndsRulesAndHistory()
        {
            var map=Irregular(out var j);var additions=new System.Collections.Generic.List<MapEntity>();
            foreach(var id in j.Arms)
            {
                var road=(Road)map.Entities[id];var frame=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);var p=RoadProfiles.Continuation(road,false,frame.Axis.Length).Instantiate();var far=(frame.Tangent*110).AddTo(frame.Point);var curve=AlignmentSegment.Bezier(frame.Point,(frame.Tangent*35).AddTo(frame.Point),(frame.Tangent*-35).AddTo(far),far);additions.Add(p.Apply(RoadAuthoring.Segment(EntityId.New(),"Existing curve",curve,p.Lanes,0,0)));
            }
            var graph=new RoadPorts(map.Entities.Values.OfType<Road>().Concat(additions.OfType<Road>()),junctions:new[]{j});additions.AddRange(graph.Connections(Array.Empty<LaneConnection>(),additions.Select(e=>e.Id).ToHashSet()));map=map.WithEntities(map.Entities.Values.Concat(additions),2);var external=additions.OfType<Road>().First();var rule=new SpeedLimit(EntityId.New(),external.Id,external.Lanes.First(l=>l.IsMotorLane).Id,35,new MeasuredValue(10,DataStatus.Imported,"survey"));map=map.WithEntities(map.Entities.Values.Append(rule),3);string original=MapJson.Serialize(map);
            var plan=RoundaboutConversion.Plan(map,j,new RoundaboutSettings(),true);var next=plan.Apply(map,4);Assert.That(plan.Deletes,Is.Empty);foreach(var road in additions.OfType<Road>()){var a=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);var b=new RoadEndpointEditing.EndFrame((Road)next.Entities[road.Id],RoadEnd.End);Assert.That(Vector3d.Between(a.Point,b.Point).Length,Is.LessThan(1e-7));Assert.That(Vector3d.Dot(a.Tangent,b.Tangent),Is.GreaterThan(0.999999));}
            Assert.That(((SpeedLimit)next.Entities[rule.Id]).MetresPerSecond,Is.SameAs(rule.MetresPerSecond));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);var history=new EditHistory(map);history.Execute("Convert",plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(original));history.Redo();Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(history.Document))).ErrorCount,Is.Zero);
        }
        [Test]
        public void AssistanceDoesNotDiscardAuthoredBansOrIgnoreCancellation()
        {
            var map=Irregular(out var j);j=j.SetMovement(j.Movements[0].Id,false);map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=j.Id).Append(j),2);string original=MapJson.Serialize(map);Assert.Throws<ArgumentException>(()=>RoundaboutConversion.Plan(map,j,new RoundaboutSettings(),true));Assert.That(MapJson.Serialize(map),Is.EqualTo(original));Assert.Throws<OperationCanceledException>(()=>RoundaboutConversion.Plan(map,j,new RoundaboutSettings(),true,new CancellationToken(true)));
        }
        [TestCase(1)][TestCase(2)]
        public void TwoRoundaboutsAndAJunctionComposeWithoutIntermediateRoads(int lanes)
        {
            var map=MapDocument.Create("Composition");var a=Node(map,0,true,lanes);map=Apply(map,a);var b=Node(map,180,true,lanes);map=Apply(map,b);var c=Node(map,360,false,lanes);map=Apply(map,c);
            map=Apply(map,JunctionDocking.Move(map,a.Junction,Socket(map,a.Junction,1,LaneDirection.AlongAlignment),default,Socket(map,b.Junction,0,LaneDirection.AgainstAlignment)));var middle=(Junction)map.Entities[b.Junction.Id];var ids=map.Entities.Values.OfType<LaneConnection>().Select(x=>x.Id).ToArray();map=Apply(map,JunctionDocking.Move(map,middle,Socket(map,middle,1,LaneDirection.AlongAlignment),default,Socket(map,c.Junction,0,LaneDirection.AgainstAlignment)));
            Assert.That(ids.All(map.Entities.ContainsKey),Is.True);var result=NetworkCompiler.Compile(map);Assert.That(result.ErrorCount,Is.Zero,result.Summary);Assert.That(result.Snapshot.Roundabouts.Count,Is.EqualTo(2));var from=Socket(map,(Junction)map.Entities[a.Junction.Id],0,LaneDirection.AgainstAlignment);var to=Socket(map,c.Junction,1,LaneDirection.AlongAlignment);Assert.That(result.Snapshot.CanReach(from.LaneId,to.LaneId),Is.True);Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(map))).Snapshot.Fingerprint,Is.EqualTo(result.Snapshot.Fingerprint));
        }
        [TestCase(false,1)][TestCase(true,1)][TestCase(true,2)]
        public void AFreeApproachOfAnAttachedNodeCanDockToAnOffsetExistingCurve(bool round,int lanes)
        {
            var map=MapDocument.Create("Local docking");var a=Node(map,0,round,lanes);map=Apply(map,a);var b=Node(map,-180,false,lanes);map=Apply(map,b);map=Apply(map,JunctionDocking.Move(map,a.Junction,Socket(map,a.Junction,0,LaneDirection.AlongAlignment),default,Socket(map,b.Junction,1,LaneDirection.AgainstAlignment)));var source=(Junction)map.Entities[a.Junction.Id];var retained=(Road)map.Entities[source.Arms[0]];var previous=map.Entities.Values.OfType<LaneConnection>().Select(c=>c.Id).ToArray();
            var profile=RoadProfiles.Create(lanes==1?0:4).Instantiate();var start=new WorldPoint(150,0,8);var end=new WorldPoint(240,0,25);var tangent=Vector3d.Between(source.Centre,start).Normalized;var curve=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Existing curve",AlignmentSegment.Bezier(start,(tangent*30).AddTo(start),new WorldPoint(210,0,25),end),profile.Lanes,0,0));map=map.WithEntities(map.Entities.Values.Append(curve),map.Revision+1);var target=new LaneEndpoint(curve.Id,curve.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Id,RoadEnd.Start);
            var plan=JunctionDocking.Move(map,source,Socket(map,source,1,LaneDirection.AlongAlignment),default,target);var next=Apply(map,plan);Assert.That(plan.Junction.Centre,Is.EqualTo(source.Centre));Assert.That(plan.Roads.Single(r=>r.Id==retained.Id).Alignment.Segments[0].End,Is.EqualTo(retained.Alignment.Segments[0].End));Assert.That(previous.All(next.Entities.ContainsKey),Is.True);Assert.That(next.Entities[curve.Id],Is.SameAs(curve));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [TestCase(false)][TestCase(true)]
        public void RegenerationPreservesMeasuredWidthsAccessAndAuthoredLaneRelations(bool round)
        {
            var map=MapDocument.Create("Metadata");var p=Node(map,0,round,2);map=Apply(map,p);var j=p.Junction;var road=(Road)map.Entities[j.Arms[1]];var measured=new MeasuredValue(3.5,DataStatus.Imported,"survey");var lane=road.Lanes.First(l=>l.IsMotorLane);var keep=road.LaneRelations.Take(1).ToArray();var edited=new Road(road.Id,"Authored name",road.Alignment,road.Lanes.Select(l=>l.Id==lane.Id?new Lane(l.Id,l.Direction,measured,l.Kind,VehicleAccess.Cars|VehicleAccess.Buses,l.RightMarking,l.Turns):l),road.Elevation,road.Anchor,road.LateralOffset,road.LeftMarking,keep);map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=road.Id).Append(edited),2);
            var plan=JunctionEditing.Rebuild(map,j,j.Settings.WithApproach(1,j.Settings.Approaches[1].With(distance:35)));var next=plan.Apply(map,3);var result=(Road)next.Entities[road.Id];Assert.That(result.Name,Is.EqualTo(edited.Name));Assert.That(result.Lanes.Single(l=>l.Id==lane.Id).WidthMetres,Is.SameAs(measured));Assert.That(result.Lanes.Single(l=>l.Id==lane.Id).Access,Is.EqualTo(VehicleAccess.Cars|VehicleAccess.Buses));Assert.That(result.LaneRelations.Select(r=>r.Id),Is.EqualTo(keep.Select(r=>r.Id)));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var wider=JunctionEditing.Rebuild(next,plan.Junction,plan.Junction.Settings.WithApproach(1,plan.Junction.Settings.Approaches[1].With(width:4)));Assert.That(((Road)wider.Apply(next,4).Entities[road.Id]).Lanes.Single(l=>l.Id==lane.Id).WidthMetres.Status,Is.EqualTo(DataStatus.Manual));
        }
        [Test]
        public void CoincidentExternalPortsCannotStealAContinuationFromTheRing()
        {
            var map=MapDocument.Create("Ports");var p=Node(map,0,true,2);map=Apply(map,p);var ring=(Road)map.Entities[p.Junction.Roundabout.Sections[0].RoadId];var end=new RoadEndpointEditing.EndFrame(ring,RoadEnd.End);var profile=RoadProfiles.Continuation(ring,false,end.Axis.Length).Instantiate();var fake=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Unowned",AlignmentSegment.Line(end.Point,(end.Tangent*30).AddTo(end.Point)),profile.Lanes,0,0));var ports=new RoadPorts(map.Entities.Values.OfType<Road>().Append(fake),junctions:new[]{p.Junction});Assert.That(ports.Ports.Where(x=>x.Endpoint.RoadId==fake.Id).All(x=>x.Peer==null),Is.True);Assert.That(ports.Connections(Array.Empty<LaneConnection>(),p.Junction.OwnedRoads.ToHashSet()).Count(),Is.EqualTo(16));
            foreach(var side in new[]{RoadEnd.Start,RoadEnd.End})Assert.Throws<ArgumentException>(()=>RoadEndpointEditing.CheckAvailable(map,fake.Id,RoadEnd.End,new LaneEndpoint(ring.Id,ring.Lanes[0].Id,side)));
        }
        [Test]
        public void LocalDockingCannotConnectDecksAtDifferentHeights()
        {
            var map=MapDocument.Create("Decks");var a=Node(map,0,true);map=Apply(map,a);var b=Node(map,-180,false);map=Apply(map,b);map=Apply(map,JunctionDocking.Move(map,a.Junction,Socket(map,a.Junction,0,LaneDirection.AlongAlignment),default,Socket(map,b.Junction,1,LaneDirection.AgainstAlignment)));var root=(Junction)map.Entities[a.Junction.Id];var p=RoadProfiles.Create(0).Instantiate();var road=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Raised",AlignmentSegment.Line(new WorldPoint(150,0,8),new WorldPoint(240,0,8)),p.Lanes,8,8));map=map.WithEntities(map.Entities.Values.Append(road),map.Revision+1);string before=MapJson.Serialize(map);var target=new LaneEndpoint(road.Id,road.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Id,RoadEnd.Start);
            Assert.Throws<ArgumentException>(()=>JunctionDocking.Move(map,root,Socket(map,root,1,LaneDirection.AlongAlignment),default,target));Assert.That(MapJson.Serialize(map),Is.EqualTo(before));
        }
    }
}
