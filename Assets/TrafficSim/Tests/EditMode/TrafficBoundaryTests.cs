using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Commands;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class TrafficBoundaryTests
    {
        private static Road Road(int kind=0,double start=0,double end=100,double z=0)
        {var p=RoadProfiles.Create(kind).Instantiate();return p.Apply(RoadAuthoring.Segment(EntityId.New(),"Road",AlignmentSegment.Line(new WorldPoint(start,0,z),new WorldPoint(end,0,z)),p.Lanes,0,0));}
        private static TrafficBoundary Cap(Road road,RoadEnd end,double source=1,double destination=1,string name="Point")=>new TrafficBoundary(EntityId.New(),road.Id,end,name,source,destination);
        private static MapDocument Map(params MapEntity[] values)=>MapDocument.Create("Boundary test").WithEntities(values,1);
        private static MapDocument With(MapDocument map,params MapEntity[] values)=>map.WithEntities(map.Entities.Values.Where(e=>!values.Any(v=>v.Id==e.Id)).Concat(values),map.Revision+1);
        private static MapDocument Node(out Junction node,out Road[] access,out TrafficBoundary[] caps)
        {
            var map=MapDocument.Create("OD");var p=JunctionGenerator.Create(map,default,new JunctionSettings());node=p.Junction.WithControls(p.Junction.Arms.Select(a=>new JunctionControl(EntityId.New(),a,null,JunctionPriority.RightHand)));access=p.Roads.Select(arm=>{var f=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,false,f.Axis.Length).Instantiate();return profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Access",AlignmentSegment.Line(f.Point,(f.Tangent*80).AddTo(f.Point)),profile.Lanes,0,0));}).ToArray();var roads=p.Roads.Concat(access).ToArray();caps=access.Select((r,i)=>Cap(r,RoadEnd.End,i==0?10:0,i==0?0:i==1?3:1,"Point "+i)).ToArray();var links=new RoadPorts(roads,junctions:new[]{node}).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());return map.WithEntities(roads.Cast<MapEntity>().Append(node).Concat(caps).Concat(links),1);
        }
        [TestCase(double.NaN)][TestCase(double.PositiveInfinity)][TestCase(-1)][TestCase(1000001)]
        public void InvalidWeightsAreRejected(double value)
        {var road=Road();Assert.Catch<ArgumentException>(()=>Cap(road,RoadEnd.Start,value,1));Assert.Catch<ArgumentException>(()=>Cap(road,RoadEnd.Start,1,value));}
        [TestCase(RoadEnd.Start)][TestCase(RoadEnd.End)]
        public void SingleEditorWeightSupportsAllLanesOfAOneWayEnd(RoadEnd end)
        {
            var road=Road(2);var map=Map(road);var cap=TrafficBoundaries.WithWeight(map,road.Id,end,7);
            Assert.That(cap.SourceWeight,Is.EqualTo(end==RoadEnd.Start?7:0));Assert.That(cap.DestinationWeight,Is.EqualTo(end==RoadEnd.End?7:0));
            map=With(map,cap);var g=TrafficBoundaries.Describe(map,cap);Assert.That(g.Valid,Is.True);Assert.That(g.Sources.Count+g.Destinations.Count,Is.EqualTo(2));
            var changed=TrafficBoundaries.WithWeight(map,road.Id,end,3,cap.Id,cap.Name);Assert.That(changed.Id,Is.EqualTo(cap.Id));
            var snapshot=NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(With(map,changed)))).Snapshot;
            var exported=snapshot.TrafficBoundaries.Single();Assert.That(exported.SourceLanes.Count+exported.DestinationLanes.Count,Is.EqualTo(2));Assert.That(exported.SourceWeight+exported.DestinationWeight,Is.EqualTo(3));
        }
        [Test]
        public void DestinationIsTheWholeMultiLanePointEvenWhenOnlyTheSecondLaneIsReachable()
        {
            Road FirstLaneBuses(Road road){var first=road.Lanes.First(l=>l.IsMotorLane).Id;return road.With(lanes:road.Lanes.Select(l=>l.Id==first?new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,VehicleAccess.Buses,l.RightMarking,l.Turns,l.WidthProfile,l.Carriageway):l));}
            var a=FirstLaneBuses(Road(2,0,40));var b=FirstLaneBuses(Road(2,40,80));var start=TrafficBoundaries.WithWeight(Map(a,b),a.Id,RoadEnd.Start,4);var goal=TrafficBoundaries.WithWeight(Map(a,b),b.Id,RoadEnd.End,6);
            var from=a.Lanes.Where(l=>l.IsMotorLane).Last();var to=b.Lanes.Where(l=>l.IsMotorLane).Last();
            var link=new LaneConnection(EntityId.New(),new LaneEndpoint(a.Id,from.Id,RoadEnd.End),new LaneEndpoint(b.Id,to.Id,RoadEnd.Start));
            var snapshot=NetworkCompiler.Compile(Map(a,b,start,goal,link)).Snapshot;
            var choices=snapshot.ReachableTrafficDestinations(start.Id);Assert.That(choices.Count,Is.EqualTo(1));Assert.That(choices[0].Weight,Is.EqualTo(6));Assert.That(choices[0].Probability,Is.EqualTo(1));
            var path=snapshot.FindTrafficPath(start.Id,goal.Id);Assert.That(path,Is.Not.Empty);Assert.That(snapshot.Lanes[snapshot.Nodes[path[0]].Lane].LaneId,Is.EqualTo(from.Id));Assert.That(snapshot.Lanes[snapshot.Nodes[path.Last()].Lane].LaneId,Is.EqualTo(to.Id));
        }
        [Test]
        public void FreeOuterJunctionSocketsSupportOneSharedBoundaryAndRebuildRemapping()
        {
            var empty=MapDocument.Create("Outer boundary");var proposal=JunctionGenerator.Create(empty,default,JunctionTemplates.Create(0));Assert.That(proposal.Valid,Is.True,proposal.Error);
            var map=empty.WithEntities(proposal.Roads.Cast<MapEntity>().Append(proposal.Junction),1);var arm=proposal.Junction.Arms[0];
            var cap=TrafficBoundaries.WithWeight(map,arm,RoadEnd.End,5);map=With(map,cap);Assert.That(TrafficBoundaries.Describe(map,cap).Valid,Is.True);
            Assert.That(NetworkCompiler.Compile(map).Snapshot.TrafficBoundaries.Single().Id,Is.EqualTo(cap.Id));
            Assert.Throws<ArgumentException>(()=>TrafficBoundaries.WithWeight(map,arm,RoadEnd.Start,5));
            var plan=JunctionEditing.Rebuild(map,proposal.Junction,proposal.Junction.Settings.WithGlobal(yaw:5));var next=plan.Apply(map,2);var moved=(TrafficBoundary)next.Entities[cap.Id];Assert.That(moved.SourceWeight,Is.EqualTo(5));Assert.That(moved.DestinationWeight,Is.EqualTo(5));Assert.That(TrafficBoundaries.Describe(next,moved).Valid,Is.True);
        }
        [TestCase(RoadEnd.Start,1,0)][TestCase(RoadEnd.End,0,1)]
        public void OneWayEndsExportOnlyTheCorrectRole(RoadEnd end,double source,double destination)
        {var road=Road(2);var cap=Cap(road,end,source,destination);var map=Map(road,cap);var g=TrafficBoundaries.Analyze(map).Single();Assert.That(g.Sources.Count,Is.EqualTo(source>0?2:0));Assert.That(g.Destinations.Count,Is.EqualTo(destination>0?2:0));var invalid=Cap(road,end,1,1);Assert.Throws<ArgumentException>(()=>TrafficBoundaries.Analyze(Map(road,invalid)));}
        [Test]
        public void DeclaredEndsCloseOpenPortsAndProvideAnActualRoute()
        {var road=Road();var a=Cap(road,RoadEnd.Start,name:"A");var b=Cap(road,RoadEnd.End,name:"B");var result=NetworkCompiler.Compile(Map(road,a,b),new NetworkCompileOptions(true));Assert.That(result.ErrorCount,Is.Zero,result.Summary);Assert.That(result.ReadyForSimulation,Is.True);Assert.That(result.Issues.Any(i=>i.Code=="OpenPort"),Is.False);var s=result.Snapshot;var path=s.FindTrafficPath(a.Id,b.Id);Assert.That(path.Count,Is.GreaterThan(1));Assert.That(s.Nodes[path[0]].Station,Is.Zero);Assert.That(s.Nodes[path.Last()].Station,Is.EqualTo(100));Assert.That(s.ReachableTrafficDestinations(a.Id).Single().Boundary,Is.EqualTo(b.Id));Assert.That(s.FindTrafficPath(a.Id,a.Id),Is.Empty);}
        [Test]
        public void SourceWeightsArePerPointAndNotMultipliedByLaneCount()
        {var one=Road(1);var three=Road(3,z:30);var a=Cap(one,RoadEnd.Start,1,0);var b=Cap(three,RoadEnd.Start,9,0);var s=NetworkCompiler.Compile(Map(one,three,a,b)).Snapshot;var weights=s.TrafficSources();Assert.That(weights.Count,Is.EqualTo(2));Assert.That(weights.Single(c=>c.Boundary==a.Id).Probability,Is.EqualTo(0.1).Within(1e-12));Assert.That(weights.Single(c=>c.Boundary==b.Id).Probability,Is.EqualTo(0.9).Within(1e-12));}
        [Test]
        public void DestinationWeightsNormalizeOnlyAcrossReachableEnabledPoints()
        {var map=Node(out var node,out var access,out var caps);var s=NetworkCompiler.Compile(map).Snapshot;var choices=s.ReachableTrafficDestinations(caps[0].Id);Assert.That(choices.Count,Is.EqualTo(2));Assert.That(choices.Single(c=>c.Boundary==caps[1].Id).Probability,Is.EqualTo(0.75).Within(1e-12));Assert.That(s.FindTrafficPath(caps[0].Id,caps[2].Id).Count,Is.GreaterThan(2));var disabled=new TrafficBoundary(caps[2].Id,caps[2].RoadId,caps[2].End,"Disabled",0,0);var next=NetworkCompiler.Compile(With(map,disabled)).Snapshot.ReachableTrafficDestinations(caps[0].Id);Assert.That(next.Single().Boundary,Is.EqualTo(caps[1].Id));Assert.That(next.Single().Probability,Is.EqualTo(1));}
        [Test]
        public void AccessCannotChangeVehicleClassHalfwayThroughARoute()
        {
            Road Restrict(Road r,VehicleAccess access)=>r.With(lanes:r.Lanes.Select(l=>l.IsTrafficLane?new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,access,l.RightMarking,l.Turns,l.WidthProfile,l.Carriageway):l));
            var a=Restrict(Road(1,0,30),VehicleAccess.Cars);var b=Restrict(Road(1,30,60),VehicleAccess.Cars|VehicleAccess.Buses);var c=Restrict(Road(1,60,90),VehicleAccess.Buses);var roads=new[]{a,b,c};var links=new RoadPorts(roads).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());var start=Cap(a,RoadEnd.Start,1,0);var end=Cap(c,RoadEnd.End,0,1);var map=Map(roads.Cast<MapEntity>().Concat(links).Append(start).Append(end).ToArray());var result=NetworkCompiler.Compile(map);Assert.That(result.ErrorCount,Is.Zero);Assert.That(result.Snapshot.ReachableTrafficDestinations(start.Id,VehicleAccess.All),Is.Empty);Assert.That(result.Snapshot.FindTrafficPath(start.Id,end.Id),Is.Empty);Assert.That(result.Issues.Any(i=>i.Code=="UnreachableTrafficDestination"),Is.True);
        }
        [Test]
        public void DisconnectedDestinationDoesNotReceiveAnyWeight()
        {var road=Road();var other=Road(z:40);var a=Cap(road,RoadEnd.Start,1,0);var b=Cap(other,RoadEnd.End,0,10);var result=NetworkCompiler.Compile(Map(road,other,a,b),new NetworkCompileOptions(true));Assert.That(result.Snapshot,Is.Not.Null);Assert.That(result.Snapshot.ReachableTrafficDestinations(a.Id),Is.Empty);Assert.That(result.Issues.Any(i=>i.Code=="UnreachableTrafficDestination"&&i.Severity==NetworkSeverity.Error),Is.True);}
        [Test]
        public void SplitKeepsBothOuterPointsAndUndoRedoPreservesIdsAndWeights()
        {var road=Road();var a=Cap(road,RoadEnd.Start,7,2);var b=Cap(road,RoadEnd.End,4,9);var map=Map(road,a,b);var plan=RoadTopologyEditing.Split(map,road.Id,40);var history=new EditHistory(map);history.Execute("Split",plan.Deletes.Select(EntityEdit.Delete).Concat(plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e))),1);var moved=(TrafficBoundary)history.Document.Entities[b.Id];Assert.That(moved.RoadId,Is.Not.EqualTo(road.Id));Assert.That(moved.End,Is.EqualTo(RoadEnd.End));Assert.That(moved.SourceWeight,Is.EqualTo(4));Assert.That(TrafficBoundaries.Describe(history.Document,moved).Frame.Point.X,Is.EqualTo(100).Within(1e-6));Assert.That(((TrafficBoundary)history.Document.Entities[a.Id]).RoadId,Is.EqualTo(road.Id));history.Undo();Assert.That(history.Document.Entities[b.Id],Is.SameAs(b));history.Redo();Assert.That(((TrafficBoundary)history.Document.Entities[b.Id]).RoadId,Is.EqualTo(moved.RoadId));}
        [TestCase(false)][TestCase(true)]
        public void MergeIncludingReversePreservesFarPointAndWeights(bool reverse)
        {var a=Road(0,0,50);var b=Road(0,reverse?100:50,reverse?50:100);var boundary=Cap(b,reverse?RoadEnd.Start:RoadEnd.End,7,3);var roads=new[]{a,b};var links=new RoadPorts(roads).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());var map=Map(roads.Cast<MapEntity>().Concat(links).Append(boundary).ToArray());var plan=RoadTopologyEditing.Merge(map,a.Id,b.Id);var next=plan.Apply(map,2);var moved=(TrafficBoundary)next.Entities[boundary.Id];Assert.That(TrafficBoundaries.Describe(next,moved).Frame.Point.X,Is.EqualTo(100).Within(1e-6));Assert.That(moved.SourceWeight,Is.EqualTo(7));Assert.That(moved.DestinationWeight,Is.EqualTo(3));}
        [Test]
        public void MergeCannotSilentlyMoveAPointIntoTheMiddleOfARoad()
        {var a=Road(0,0,50);var b=Road(0,50,100);var boundary=Cap(a,RoadEnd.End);var roads=new[]{a,b};var links=new RoadPorts(roads).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());var map=Map(roads.Cast<MapEntity>().Concat(links).Append(boundary).ToArray());var before=MapJson.Serialize(map);var error=Assert.Throws<ArgumentException>(()=>RoadTopologyEditing.Merge(map,a.Id,b.Id));Assert.That(error.Message,Does.Contain("Punkt ruchu"));Assert.That(MapJson.Serialize(map),Is.EqualTo(before));}
        [Test]
        public void ConnectingAllLanesRemovesBoundaryInTheSameUndoStep()
        {
            var a=Road(2,0,50);var b=Road(2,50,100);var cap=TrafficBoundaries.WithWeight(Map(a,b),a.Id,RoadEnd.End,5);var map=Map(a,b,cap);
            var links=new RoadPorts(new[]{a,b}).Connections(Array.Empty<LaneConnection>(),new[]{a.Id,b.Id}.ToHashSet()).ToArray();Assert.That(links.Length,Is.EqualTo(2));
            var history=new EditHistory(map);history.Execute("First lane",new[]{EntityEdit.Create(links[0])},history.Document.Revision);Assert.That(history.Document.Entities.ContainsKey(cap.Id),Is.True);Assert.That(TrafficBoundaries.Describe(history.Document,(TrafficBoundary)history.Document.Entities[cap.Id]).Destinations.Count,Is.EqualTo(1));
            history.Execute("Last lane",new[]{EntityEdit.Create(links[1])},history.Document.Revision);Assert.That(history.Document.Entities.ContainsKey(cap.Id),Is.False);
            history.Undo();Assert.That(history.Document.Entities[cap.Id],Is.SameAs(cap));history.Redo();Assert.That(history.Document.Entities.ContainsKey(cap.Id),Is.False);
        }
        [Test]
        public void ConnectedPointRemainsDraftDataButIsNotAValidTrafficBoundary()
        {var a=Road(0,0,50);var b=Road(0,50,100);var boundary=Cap(a,RoadEnd.End);var roads=new[]{a,b};var links=new RoadPorts(roads).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());var map=Map(roads.Cast<MapEntity>().Concat(links).Append(boundary).ToArray());var result=NetworkCompiler.Compile(map);Assert.That(result.Snapshot,Is.Not.Null);Assert.That(result.Snapshot.TrafficBoundaries,Is.Empty);Assert.That(result.Issues.Any(i=>i.Code=="InvalidTrafficBoundary"),Is.True);Assert.That(MapJson.Deserialize(MapJson.Serialize(map)).Entities.ContainsKey(boundary.Id),Is.True);}
        [TestCase(true)][TestCase(false)]
        public void ConnectingOneDirectionKeepsTheOtherBoundaryRoleAndWeights(bool connectDestination)
        {
            var road=Road();var branch=Road(1,connectDestination?100:150,connectDestination?150:100);var boundary=Cap(road,RoadEnd.End,7,3);var map=Map(road,branch,boundary);
            var lane=road.Lanes.Single(l=>l.IsTrafficLane&&((l.Direction==LaneDirection.AlongAlignment)==connectDestination));var other=branch.Lanes.Single(l=>l.IsMotorLane);
            branch=RoadEndpointEditing.Attach(branch,connectDestination?RoadEnd.Start:RoadEnd.End,other.Id,road,RoadEnd.End,lane.Id);map=Map(road,branch,boundary);
            var a=new LaneEndpoint(road.Id,lane.Id,RoadEnd.End);var b=new LaneEndpoint(branch.Id,other.Id,connectDestination?RoadEnd.Start:RoadEnd.End);var link=new LaneConnection(EntityId.New(),connectDestination?a:b,connectDestination?b:a);
            var history=new EditHistory(map);history.Execute("Connect one lane",new[]{EntityEdit.Create(link)},map.Revision);
            void Check(MapDocument document)
            {
                var point=(TrafficBoundary)document.Entities[boundary.Id];var g=TrafficBoundaries.Describe(document,point);Assert.That(g.Valid,Is.True,g.Error);Assert.That(g.Sources.Count+g.Destinations.Count,Is.EqualTo(1));Assert.That(g.Sources.Concat(g.Destinations).Single().LaneId,Is.Not.EqualTo(lane.Id));
                Assert.That(point.SourceWeight,Is.EqualTo(7));Assert.That(point.DestinationWeight,Is.EqualTo(3));
                var result=NetworkCompiler.Compile(document);Assert.That(result.Issues.Any(i=>i.Code=="InvalidTrafficBoundary"),Is.False);Assert.That(result.Snapshot,Is.Not.Null,result.Summary+" | "+string.Join("; ",result.Issues.Select(i=>i.Message)));var compiled=result.Snapshot.TrafficBoundaries.Single();Assert.That(compiled.Id,Is.EqualTo(boundary.Id));Assert.That(compiled.SourceWeight,Is.EqualTo(connectDestination?7:0));Assert.That(compiled.DestinationWeight,Is.EqualTo(connectDestination?0:3));
            }
            Check(history.Document);Check(MapJson.Deserialize(MapJson.Serialize(history.Document)));history.Undo();var restored=TrafficBoundaries.Describe(history.Document,(TrafficBoundary)history.Document.Entities[boundary.Id]);Assert.That(restored.Valid,Is.True);Assert.That(restored.Sources.Count,Is.EqualTo(1));Assert.That(restored.Destinations.Count,Is.EqualTo(1));history.Redo();Check(history.Document);
        }
        [Test]
        public void PartlyConnectedEndUsesOnlyItsRemainingFreeLane()
        {var a=Road(2,0,50);var b=Road(1,50,100);var from=a.Lanes.First(l=>l.IsMotorLane);var to=b.Lanes.First(l=>l.IsMotorLane);var link=new LaneConnection(EntityId.New(),new LaneEndpoint(a.Id,from.Id,RoadEnd.End),new LaneEndpoint(b.Id,to.Id,RoadEnd.Start));var boundary=Cap(a,RoadEnd.End,0,1);var g=TrafficBoundaries.Describe(Map(a,b,link,boundary),boundary);Assert.That(g.Valid,Is.True);Assert.That(g.Destinations.Count,Is.EqualTo(1));Assert.That(g.Destinations[0].LaneId,Is.Not.EqualTo(from.Id));}
        [Test]
        public void ZeroWeightsKeepTheDeclaredCapButDisableDemand()
        {var road=Road();var a=Cap(road,RoadEnd.Start,0,0);var b=Cap(road,RoadEnd.End,0,0);var result=NetworkCompiler.Compile(Map(road,a,b),new NetworkCompileOptions(true));Assert.That(result.Snapshot.TrafficBoundaries.Count,Is.EqualTo(2));Assert.That(result.Issues.Any(i=>i.Code=="OpenPort"),Is.False);Assert.That(result.Issues.Any(i=>i.Code=="NoTrafficSource"),Is.True);Assert.That(result.Issues.Any(i=>i.Code=="NoTrafficDestination"),Is.True);Assert.That(result.Snapshot.TrafficSources(),Is.Empty);}
        [Test]
        public void DeletingRoadDeletesItsPointsAndUndoRestoresThem()
        {var r=Road();var p=Cap(r,RoadEnd.Start);var map=Map(r,p);var ids=TrafficBoundaries.DependentDeletes(map,new[]{r.Id});var h=new EditHistory(map);h.Execute("Delete",ids.Select(EntityEdit.Delete),1);Assert.That(h.Document.Entities,Is.Empty);h.Undo();Assert.That(h.Document.Entities[p.Id],Is.SameAs(p));}
        [Test]
        public void DuplicatesAndMissingRoadsAreRejected()
        {var r=Road();var p=Cap(r,RoadEnd.Start);Assert.Throws<ArgumentException>(()=>Map(r,p,Cap(r,RoadEnd.Start)));Assert.Throws<ArgumentException>(()=>Map(p));}
        [Test]
        public void AttachedJunctionRebuildKeepsTheFarPointIdentityAndWeights()
        {var map=Node(out var j,out var access,out var caps);var before=TrafficBoundaries.Describe(map,caps[0]).Frame.Point;var plan=JunctionEditing.Rebuild(map,j,j.Settings.WithGlobal(yaw:5));var next=plan.Apply(map,2);var point=(TrafficBoundary)next.Entities[caps[0].Id];Assert.That(Vector3d.Between(before,TrafficBoundaries.Describe(next,point).Frame.Point).Length,Is.LessThan(1e-6));Assert.That(point.SourceWeight,Is.EqualTo(10));Assert.That(TrafficBoundaries.Analyze(next).Count,Is.EqualTo(3));}
        [Test]
        public void AutomaticJunctionRetainsBothOriginalOuterBoundaries()
        {var r=Road(0,0,200);var a=Cap(r,RoadEnd.Start);var b=Cap(r,RoadEnd.End);var map=Map(r,a,b);var p=RoadProfiles.Create(0).Instantiate();var crossing=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Crossing",AlignmentSegment.Line(new WorldPoint(100,0,-80),new WorldPoint(100,0,80)),p.Lanes,0,0));var plan=AutomaticJunctions.Propose(map,new[]{crossing});Assert.That(plan,Is.Not.Null);var next=plan.Apply(map,2);foreach(var id in new[]{a.Id,b.Id})Assert.That(TrafficBoundaries.Describe(next,(TrafficBoundary)next.Entities[id]).Valid,Is.True);Assert.That(TrafficBoundaries.Describe(next,(TrafficBoundary)next.Entities[b.Id]).Frame.Point.X,Is.EqualTo(200).Within(1e-5));}
        [Test]
        public void V17MigrationAndV18RoundtripKeepBoundarySemanticsAndHash()
        {var old=MapJson.Deserialize(System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v17.json")));Assert.That(old.Entities.Values.OfType<TrafficBoundary>(),Is.Empty);var road=Road();var a=Cap(road,RoadEnd.Start,3,1,"A");var b=Cap(road,RoadEnd.End,1,8,"B");var map=Map(road,a,b);var next=MapJson.Deserialize(MapJson.Serialize(map));Assert.That(((TrafficBoundary)next.Entities[a.Id]).SourceWeight,Is.EqualTo(3));Assert.That(NetworkCompiler.Compile(next).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(map).Snapshot.Fingerprint));var renamed=With(map,new TrafficBoundary(a.Id,a.RoadId,a.End,"Renamed",3,1));Assert.That(NetworkCompiler.Compile(renamed).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(map).Snapshot.Fingerprint));var changed=With(map,new TrafficBoundary(a.Id,a.RoadId,a.End,"A",4,1));Assert.That(NetworkCompiler.Compile(changed).Snapshot.Fingerprint,Is.Not.EqualTo(NetworkCompiler.Compile(map).Snapshot.Fingerprint));}
        [TestCase(0)][TestCase(2)]
        public void EveryLaneCirclePicksTheSameSharedBoundary(int profile)
        {
            var road=Road(profile);var source=Map(road);var cap=TrafficBoundaries.WithWeight(source,road.Id,RoadEnd.Start,4);var map=With(source,cap);
            var parent=new UnityEngine.GameObject("Boundary picking");var cameraObject=new UnityEngine.GameObject("Camera");var camera=cameraObject.AddComponent<UnityEngine.Camera>();camera.orthographic=true;camera.transform.rotation=UnityEngine.Quaternion.Euler(90,0,0);
            var material=new UnityEngine.Material(UnityEngine.Shader.Find("TrafficSim/Road"));var frame=new TrafficSim.UnityAdapters.WorldFrame();var picker=new TrafficSim.UnityAdapters.WorldPicker();TrafficSim.Rendering.RoadRenderWorld world=null;
            try
            {
                world=new TrafficSim.Rendering.RoadRenderWorld(parent.transform,frame,picker,camera,material,material,material);world.SpeedSignsSelectable=true;world.Synchronize(map,null);world.Update();
                var geometry=TrafficBoundaries.Describe(map,cap);var ports=geometry.Sources.Concat(geometry.Destinations).ToArray();Assert.That(ports.Length,Is.EqualTo(2));
                foreach(var port in ports)
                {
                    var point=geometry.Frame.Port(port.LaneId);var ray=new UnityEngine.Ray(frame.ToLocal(point)+UnityEngine.Vector3.up*10,UnityEngine.Vector3.down);
                    Assert.That(picker.TryPick(ray,frame,Bounds3.Around(point,20),0,10,false,out var hit),Is.True);Assert.That(hit.Kind,Is.EqualTo(TrafficSim.UnityAdapters.PickKind.Boundary));Assert.That(hit.TargetId,Is.EqualTo(cap.Id));Assert.That(hit.LaneId,Is.Null);
                }
                Assert.That(map.Entities.Values.OfType<TrafficBoundary>().Count(),Is.EqualTo(1));
            }
            finally{world?.Dispose();UnityEngine.Object.DestroyImmediate(parent);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(material);}
        }
        [Test]
        public void RenderingDisposesSafelyAfterParentWasDestroyed()
        {var r=Road();var map=Map(r,Cap(r,RoadEnd.Start));var root=new UnityEngine.GameObject("Boundary lifecycle");var cameraObject=new UnityEngine.GameObject("Boundary camera");var camera=cameraObject.AddComponent<UnityEngine.Camera>();camera.orthographic=true;var material=new UnityEngine.Material(UnityEngine.Shader.Find("TrafficSim/Road"));var frame=new TrafficSim.UnityAdapters.WorldFrame();TrafficSim.Rendering.RoadRenderWorld world=null;try{world=new TrafficSim.Rendering.RoadRenderWorld(root.transform,frame,new TrafficSim.UnityAdapters.WorldPicker(),camera,material,material,material);world.Synchronize(map,r.Id);world.Update();var marker=root.GetComponentsInChildren<UnityEngine.Transform>().Single(t=>t.name=="Spawn and destination marker");var point=frame.ToDocument(marker.position);frame.SetOrigin(new WorldPoint(512,512,512));Assert.That(Vector3d.Between(point,frame.ToDocument(marker.position)).Length,Is.LessThan(1e-4));UnityEngine.Object.DestroyImmediate(root);Assert.DoesNotThrow(()=>world.Dispose());Assert.DoesNotThrow(()=>world.Dispose());}finally{world?.Dispose();if(root)UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(material);}}
    }
}
