using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;

namespace TrafficSim.Tests
{
    public sealed class LaneConnectionEditingTests
    {
        private static WorldPoint P(double x,double z=0)=>new WorldPoint(x,0,z);
        private static Road Make(int type,WorldPoint a,WorldPoint b,bool cubic=false)
        {
            var p=RoadProfiles.Create(type).Instantiate();var segment=cubic?AlignmentSegment.Bezier(a,CurveMath.Lerp(a,b,1.0/3),CurveMath.Lerp(a,b,2.0/3),b):AlignmentSegment.Line(a,b);
            var r=RoadAuthoring.Segment(EntityId.New(),"Connection regression",segment,p.Lanes,0,0);
            return RoadProfiles.RepairRelations(p,Vector3d.Between(a,b).HorizontalLength).Apply(r);
        }
        private static MapDocument Map(params Road[] roads)
        {
            var graph=new RoadPorts(roads);var links=graph.Connections(Array.Empty<LaneConnection>(),new HashSet<EntityId>(roads.Select(r=>r.Id)));
            return new MapDocument(EntityId.New(),"Connections",new MapCoordinates(),roads.Cast<MapEntity>().Concat(links));
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        [TestCase(6)][TestCase(7)][TestCase(8)][TestCase(9)][TestCase(10)][TestCase(11)]
        public void EveryDefaultTemplateHasTwoShouldersWithoutMovingItsDrivingLanes(int type)
        {
            var full=RoadProfiles.Create(type);var core=RoadProfiles.Create(type,withShoulders:false);
            Assert.That(full.Lanes.First().Kind,Is.EqualTo(LaneKind.Shoulder));Assert.That(full.Lanes.Last().Kind,Is.EqualTo(LaneKind.Shoulder));
            Road Apply(RoadProfileDefinition p)=>p.Apply(RoadAuthoring.Segment(EntityId.New(),"Template",AlignmentSegment.Line(P(0),P(100)),p.Lanes,0,0));
            var a=Apply(core);var b=Apply(full);
            foreach(double station in new[]{0.0,50,100})
            {
                var first=RoadCrossSection.At(a,station,100);var second=RoadCrossSection.At(b,station,100);
                for(int i=0;i<core.Lanes.Count;i++)Assert.That(second.Centre(i+1),Is.EqualTo(first.Centre(i)).Within(1e-8));
            }
            Assert.DoesNotThrow(()=>RoadGeometry.Build(b));
        }
        [TestCase(false)][TestCase(true)]
        public void TwoLaneBridgeBetweenOffsetRoadsKeepsBothLanesAtBothEnds(bool curve)
        {
            var a=Make(0,P(-150),P(-50));var c=Make(0,P(50,30),P(150,30));var map=Map(a,c);
            var own=RoadProfiles.Create(0).Instantiate();var startLane=a.Lanes.Single(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);var endLane=c.Lanes.Single(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);
            var first=new BuildAttachment(P(-50),a.Id,1,new Vector3d(1,0,0),startLane.Id,P(-50));var last=new BuildAttachment(P(50,30),c.Id,0,new Vector3d(1,0,0),endLane.Id,P(50,30));
            var proposal=RoadBuildProposal.Evaluate(map,ct=>RoadBuildProposal.Stroke(map,new[]{P(-50)},Array.Empty<EntityId>(),EntityId.New(),own.Lanes.ToArray(),P(50,30),curve,first,last,null,ct,own),default);
            Assert.That(proposal.Valid,Is.True,proposal.Error);
            var all=new[]{a,c}.Concat(proposal.Roads.Select(r=>r.road)).GroupBy(r=>r.Id).Select(g=>g.Last()).ToArray();var ports=new RoadPorts(all);
            Assert.That(ports.Ports.Count(p=>p.State==PortState.Connected),Is.EqualTo(8));
            Assert.That(ports.Ports.Any(p=>p.State!=PortState.Connected&&p.State!=PortState.Open),Is.False);
        }
        [TestCase(false,false)][TestCase(false,true)][TestCase(true,false)][TestCase(true,true)]
        public void PickedPairAlignsAllFourPortsForEveryEndOrientation(bool sourceStart,bool targetStart)
        {
            var target=Make(4,P(0),P(100));var te=targetStart?RoadEnd.Start:RoadEnd.End;var se=sourceStart?RoadEnd.Start:RoadEnd.End;
            double joint=targetStart?0:100,side=targetStart?-1:1;
            var source=Make(4,sourceStart?P(joint+side*20):P(joint+side*100),sourceStart?P(joint+side*100):P(joint+side*20));
            var own=source.Lanes.First(l=>l.IsMotorLane);bool exit=(own.Direction==LaneDirection.AlongAlignment)==(se==RoadEnd.End);
            var ownFrame=new RoadEndpointEditing.EndFrame(source,se);var targetFrame=new RoadEndpointEditing.EndFrame(target,te);
            double wanted=ownFrame.Section.Centre(ownFrame.Index(own.Id))*(se==te?-1:1);
            var other=target.Lanes.Where(l=>l.IsMotorLane&&((l.Direction==LaneDirection.AlongAlignment)==(te==RoadEnd.End))!=exit)
                .OrderBy(l=>Math.Abs(targetFrame.Section.Centre(targetFrame.Index(l.Id))-wanted)).First();
            var attached=RoadEndpointEditing.Attach(source,se,own.Id,target,te,other.Id);Assert.DoesNotThrow(()=>RoadGeometry.Build(attached));
            Assert.That(new RoadPorts(new[]{attached,target}).Ports.Count(p=>p.State==PortState.Connected),Is.EqualTo(8));
        }
        [TestCase(0,1,2)][TestCase(1,0,1)]
        public void DifferentLaneCountsUseThePickedPivotWithoutCrossingOrFanOut(int ownIndex,int targetIndex,int matches)
        {
            var source=Make(2,P(120),P(220));var target=Make(3,P(0),P(100));
            var own=source.Lanes.Where(l=>l.IsMotorLane).ToArray();var other=target.Lanes.Where(l=>l.IsMotorLane).ToArray();
            var attached=RoadEndpointEditing.Attach(source,RoadEnd.Start,own[ownIndex].Id,target,RoadEnd.End,other[targetIndex].Id);
            var ports=new RoadPorts(new[]{target,attached});Assert.That(ports.Ports.Count(p=>p.State==PortState.Connected),Is.EqualTo(matches*2));
            Assert.That(ports.Ports.Where(p=>p.Peer!=null).Select(p=>p.Endpoint.RoadId+":"+p.Endpoint.LaneId+":"+p.Endpoint.End).Distinct().Count(),Is.EqualTo(matches*2));
        }
        [TestCase(ControlKind.Control1)][TestCase(ControlKind.Control2)]
        public void EditingCurveTangentMaintainsAllJoinedLanesAndFarEnds(ControlKind kind)
        {
            var a=Make(0,P(-100),P(0));var b=Make(0,P(0),P(100),true);var c=Make(0,P(100),P(200));var map=Map(a,b,c);
            var point=kind==ControlKind.Control1?P(30,8):P(70,8);
            var changed=RoadEndpointEditing.Move(map,b,0,kind,point,TangentMode.Aligned).ToDictionary(r=>r.Id);
            var roads=new[]{a,b,c}.Select(r=>changed.TryGetValue(r.Id,out var n)?n:r).ToArray();foreach(var r in roads)Assert.DoesNotThrow(()=>RoadGeometry.Build(r));
            Assert.That(new RoadPorts(roads).Ports.Count(p=>p.State==PortState.Connected),Is.EqualTo(8));
            Assert.That(new RoadEndpointEditing.EndFrame(roads[0],RoadEnd.Start).Point,Is.EqualTo(P(-100)));
            Assert.That(new RoadEndpointEditing.EndFrame(roads[2],RoadEnd.End).Point,Is.EqualTo(P(200)));
            Assert.That(map.Entities[b.Id],Is.SameAs(b));
        }
        [Test]
        public void ShiftMovesTheExistingJointWhereasAnOrdinaryEndMoveDetachesIt()
        {
            var a=Make(0,P(-100),P(0));var b=Make(0,P(0),P(100),true);var map=Map(a,b);
            var shared=RoadEndpointEditing.Move(map,b,0,ControlKind.Start,P(0,10),TangentMode.Aligned,true).ToDictionary(r=>r.Id);
            Assert.That(new RoadPorts(new[]{shared[a.Id],shared[b.Id]}).Ports.Count(p=>p.State==PortState.Connected),Is.EqualTo(4));
            var separate=RoadEndpointEditing.Move(map,b,0,ControlKind.Start,P(0,10),TangentMode.Aligned);
            Assert.That(separate.Length,Is.EqualTo(1));Assert.That(new RoadPorts(new[]{a,separate[0]}).Ports.All(p=>p.State==PortState.Open),Is.True);
        }
        [Test]
        public void OccupiedSocketIsRejectedInsteadOfStealingAnotherConnection()
        {
            var a=Make(0,P(-100),P(0));var b=Make(0,P(0),P(100));var map=Map(a,b);var lane=a.Lanes.First(l=>l.IsMotorLane);
            Assert.Throws<ArgumentException>(()=>RoadEndpointEditing.CheckAvailable(map,EntityId.New(),RoadEnd.Start,new LaneEndpoint(a.Id,lane.Id,RoadEnd.End)));
            Assert.DoesNotThrow(()=>RoadEndpointEditing.CheckAvailable(map,b.Id,RoadEnd.Start,new LaneEndpoint(a.Id,lane.Id,RoadEnd.End)));
        }
        [Test]
        public void AFreePivotCannotStealAnOccupiedAdjacentLaneOfTheSameGroup()
        {
            var target=Make(3,P(0),P(100));var old=Make(1,P(120),P(220));var candidate=Make(2,P(150,30),P(250,30));
            var targetLanes=target.Lanes.Where(l=>l.IsMotorLane).ToArray();var oldLane=old.Lanes.Single(l=>l.IsMotorLane);
            old=RoadEndpointEditing.Attach(old,RoadEnd.Start,oldLane.Id,target,RoadEnd.End,targetLanes[0].Id);
            var map=Map(target,old,candidate);var own=candidate.Lanes.Where(l=>l.IsMotorLane).ToArray();
            var socket=new LaneEndpoint(candidate.Id,own[1].Id,RoadEnd.Start);var to=new LaneEndpoint(target.Id,targetLanes[1].Id,RoadEnd.End);
            Assert.DoesNotThrow(()=>RoadEndpointEditing.CheckAvailable(map,candidate.Id,RoadEnd.Start,to));
            Assert.Throws<ArgumentException>(()=>RoadEndpointEditing.Move(map,candidate,0,ControlKind.Start,P(100),TangentMode.Aligned,socket:socket,target:to));
            var placed=RoadEndpointEditing.Attach(candidate,RoadEnd.Start,own[1].Id,target,RoadEnd.End,targetLanes[1].Id);
            var existing=map.Entities.Values.OfType<LaneConnection>().ToArray();var graph=new RoadPorts(new[]{target,old,placed},preferred:existing);
            var oldPort=graph.Ports.Single(p=>p.Endpoint.RoadId==old.Id&&p.Endpoint.End==RoadEnd.Start);
            Assert.That(oldPort.Peer.Endpoint.RoadId,Is.EqualTo(target.Id));Assert.That(oldPort.Peer.Endpoint.LaneId,Is.EqualTo(targetLanes[0].Id));
            Assert.That(graph.Ports.Any(p=>p.Endpoint.RoadId==placed.Id&&p.State==PortState.Occupied),Is.True);
        }
        [Test]
        public void InvalidProposalStillContainsItsCurrentSurfaceButCannotCommit()
        {
            var original=Make(0,P(0),P(100),true);var tight=original.With(alignment:AlignmentEditing.Move(original.Alignment,0,ControlKind.Control1,P(-20,1)));
            var map=Map(original);var result=RoadBuildProposal.Evaluate(map,_=>new[]{tight},default);
            Assert.That(result.Valid,Is.False);Assert.That(result.Roads.Count,Is.EqualTo(1));Assert.That(result.Roads[0].road,Is.SameAs(tight));
            Assert.That(result.Roads[0].geometry.SurfaceTriangles.Count,Is.GreaterThan(0));Assert.That(map.Entities[original.Id],Is.SameAs(original));
        }
        [Test]
        public void TangentEditingAlsoMaintainsTheClosingConnectionOfACurvedLoop()
        {
            var profile=RoadProfiles.Create(0);var points=new[]{P(0),P(90),P(90,90),P(0,90),P(0)};
            var previous=Array.Empty<Road>();
            for(int count=2;count<=points.Length;count++)previous=RoadAuthoring.CurveThrough(points.Take(count).ToArray(),previous,EntityId.New(),profile.Instantiate().Lanes);
            var map=Map(previous);var first=previous[0];var control=first.Alignment.Segments[0].Control1;
            var changed=RoadEndpointEditing.Move(map,first,0,ControlKind.Control1,new WorldPoint(control.X,control.Y,control.Z+3),TangentMode.Aligned).ToDictionary(r=>r.Id);
            var roads=previous.Select(r=>changed.TryGetValue(r.Id,out var n)?n:r).ToArray();
            foreach(var road in roads)Assert.DoesNotThrow(()=>RoadGeometry.Build(road));
            Assert.That(new RoadPorts(roads).Ports.All(p=>p.State==PortState.Connected),Is.True);
        }
        [TestCase(0,false)][TestCase(1,false)][TestCase(2,false)][TestCase(1,true)]
        public void ForkJointPropagatesFromAnyBranchThroughTheFourLaneRoad(int root,bool shift)
        {
            var a=Make(4,P(0),P(100),true);var b=Make(2,P(120),P(200),true);var c=Make(2,P(200),P(120),true);
            var outgoing=a.Lanes.Last(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);var incoming=a.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);
            b=RoadEndpointEditing.Attach(b,RoadEnd.Start,b.Lanes.Last(l=>l.IsMotorLane).Id,a,RoadEnd.End,outgoing.Id);
            c=RoadEndpointEditing.Attach(c,RoadEnd.End,c.Lanes.Last(l=>l.IsMotorLane).Id,a,RoadEnd.End,incoming.Id);
            var roads=new[]{a,b,c};var map=Map(roads);Assert.That(map.Entities.Values.OfType<LaneConnection>().Count(),Is.EqualTo(4));
            var source=roads[root];var kind=shift?ControlKind.Start:root==1?ControlKind.Control1:ControlKind.Control2;
            var control=kind==ControlKind.Start?source.Alignment.Segments[0].Start:kind==ControlKind.Control1?source.Alignment.Segments[0].Control1:source.Alignment.Segments[0].Control2;
            var changes=RoadEndpointEditing.Move(map,source,0,kind,new WorldPoint(control.X,control.Y,control.Z+4),TangentMode.Aligned,shift).ToDictionary(r=>r.Id);
            Assert.That(changes.Keys,Is.EquivalentTo(roads.Select(r=>r.Id)));
            var edited=roads.Select(r=>changes[r.Id]).ToArray();foreach(var road in edited)Assert.DoesNotThrow(()=>RoadGeometry.Build(road));
            Assert.That(new RoadPorts(edited).Ports.Count(p=>p.State==PortState.Connected),Is.EqualTo(8));
            foreach(var road in roads)
            {
                var far=road.Id==b.Id?RoadEnd.End:RoadEnd.Start;
                Assert.That(new RoadEndpointEditing.EndFrame(changes[road.Id],far).Point,Is.EqualTo(new RoadEndpointEditing.EndFrame(road,far).Point));
            }
            var history=new TrafficSim.Commands.EditHistory(map);history.Execute("Fork joint",changes.Values.Select(TrafficSim.Commands.EntityEdit.Update),map.Revision);
            history.Undo();history.Redo();Assert.That(new RoadPorts(history.Document.Entities.Values.OfType<Road>()).Ports.Count(p=>p.State==PortState.Connected),Is.EqualTo(8));
        }
        [TestCase(false,false)][TestCase(false,true)][TestCase(true,false)][TestCase(true,true)]
        public void OneWayProfileHasExactlyOneCompatibleDirectionAtEachTwoWayEnd(bool targetStart,bool newStart)
        {
            foreach(var direction in new[]{LaneDirection.AlongAlignment,LaneDirection.AgainstAlignment})
            {
                var own=new[]{new Lane(EntityId.New(),direction,new MeasuredValue(3.5,DataStatus.Manual))};
                var target=RoadProfiles.Create(0).Lanes.Where(l=>l.IsMotorLane).ToArray();
                Assert.That(target.Count(l=>LanePortPlacement.CanMatch(l.Direction,targetStart,own,newStart)),Is.EqualTo(1));
                var compatible=target.Single(l=>LanePortPlacement.CanMatch(l.Direction,targetStart,own,newStart));
                Assert.DoesNotThrow(()=>LanePortPlacement.AxisForPort(P(0),new Vector3d(1,0,0),targetStart,compatible.Direction,own,newStart));
            }
        }
        [Test]
        public void DetachingAnEndResetsItsTangentButKeepsTheOppositeTangentAndSocketUnderTheCursor()
        {
            var profile=RoadProfiles.Create(0);var alignment=AlignmentSegment.Bezier(P(0),P(25),P(100,40),P(100,60));
            var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Bent",alignment,profile.Lanes,0,0));var map=Map(road);
            var end=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);var lane=road.Lanes.First(l=>l.IsMotorLane);var socket=new LaneEndpoint(road.Id,lane.Id,RoadEnd.End);var destination=P(140,20);
            var updated=RoadEndpointEditing.Move(map,road,0,ControlKind.End,P(140,20),TangentMode.Aligned,socket:socket,portDestination:destination).Single();
            var curve=updated.Alignment.Segments[0];var chord=Vector3d.Between(curve.Start,curve.End).Normalized;
            Assert.That(Vector3d.Dot(CurveMath.Derivative(curve,1).Normalized,chord),Is.EqualTo(1).Within(1e-7));
            Assert.That(curve.Control1,Is.EqualTo(alignment.Control1));
            Assert.That(Vector3d.Between(new RoadEndpointEditing.EndFrame(updated,RoadEnd.End).Port(lane.Id),destination).Length,Is.LessThan(0.00001));
            Assert.DoesNotThrow(()=>RoadGeometry.Build(updated));
        }
    }
}
