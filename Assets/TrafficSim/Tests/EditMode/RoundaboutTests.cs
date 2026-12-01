using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;
using TrafficSim.Commands;

namespace TrafficSim.Tests
{
    public sealed class RoundaboutTests
    {
        [TestCase(1)][TestCase(2)]
        public void CompactTwentyMetreIslandSupportsCatalogLaneCounts(int lanes)
        {
            var settings=JunctionTemplates.Create(lanes==1?3:4);var ring=settings.Roundabout.With(radius:10);
            settings=settings.WithRoundabout(ring).WithApproaches(settings.Approaches.Select(a=>a.With(distance:ring.OuterRadius+2)));
            var map=Create(out var j,settings);Assert.That(j.Settings.Roundabout.LaneCount,Is.EqualTo(lanes));Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
        }
        [Test]
        public void ReducingRingAndApproachCountsKeepsAValidEditableNode()
        {
            var map=Create(out var j,JunctionTemplates.Create(4));var settings=j.Settings.WithRoundabout(j.Settings.Roundabout.With(lanes:1)).WithApproaches(j.Settings.Approaches.Select(a=>a.With(incoming:1,outgoing:1)));
            var plan=JunctionEditing.Rebuild(map,j,settings);var smaller=plan.Apply(map,2);Assert.That(plan.Junction.Arms,Is.EqualTo(j.Arms));Assert.That(NetworkCompiler.Compile(smaller).ErrorCount,Is.Zero);
            var removed=JunctionEditing.RemoveApproach(smaller,plan.Junction,3);var result=removed.Apply(smaller,3);Assert.That(removed.Junction.Arms.Count,Is.EqualTo(3));Assert.That(NetworkCompiler.Compile(result).ErrorCount,Is.Zero);
        }
        [TestCase(1)][TestCase(2)]
        public void LargeRoundaboutRestoresFourthApproachAfterRemovingIt(int lanes)
        {
            var s=JunctionTemplates.Create(lanes==1?3:4);var r=s.Roundabout.With(radius:20);
            s=s.WithRoundabout(r).WithApproaches(s.Approaches.Select(a=>a.With(distance:r.OuterRadius+2)));
            var map=Create(out var j,s);var remove=JunctionEditing.RemoveApproach(map,j,3);map=remove.Apply(map,2);j=remove.Junction;
            var restored=j.Settings.WithApproaches(j.Settings.Approaches.Append(new JunctionApproach(90,distance:j.Settings.Approaches.Average(a=>a.Distance),incoming:lanes,outgoing:lanes)).Select((a,i)=>a.With(angle:90*i)));
            var plan=JunctionEditing.Rebuild(map,j,restored,j.Arms.Append(EntityId.New()).ToArray());map=plan.Apply(map,3);
            Assert.That(plan.Junction.Arms.Count,Is.EqualTo(4));Assert.That(plan.Junction.Arms.Take(3),Is.EqualTo(j.Arms));Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
        }
        private static MapDocument Create(out Junction junction,JunctionSettings settings=null)
        {
            var map=MapDocument.Create("Roundabout");var proposal=JunctionGenerator.Create(map,default,settings??JunctionTemplates.Create(3));Assert.That(proposal.Valid,Is.True,proposal.Error);junction=proposal.Junction;
            var roads=proposal.Roads.ToDictionary(r=>r.Id);var links=RoundaboutGenerator.Continuations(junction,roads);return map.WithEntities(proposal.Roads.Cast<MapEntity>().Append(junction).Concat(links),1);
        }
        [TestCase(0.0,0.0)][TestCase(37.0,8.0)][TestCase(271.0,-4.0)]
        public void EveryApproachUsesTheRealCounterClockwiseRing(double yaw,double height)
        {
            var map=Create(out var j,JunctionTemplates.Create(3,new JunctionSettings(yawDegrees:yaw,height:height)));var result=NetworkCompiler.Compile(map);Assert.That(result.ErrorCount,Is.Zero,result.Summary);var graph=result.Snapshot;
            Assert.That(j.Roundabout.Sections.Count,Is.EqualTo(8));Assert.That(j.Movements.Count,Is.EqualTo(8));Assert.That(j.Movements.All(m=>j.Arms.Contains(m.From.RoadId)!=j.Arms.Contains(m.To.RoadId)),Is.True);
            Assert.That(graph.Roundabouts.Single().CirculatingLanes.Count,Is.EqualTo(8));Assert.That(graph.Roundabouts.Single().Entries.Count,Is.EqualTo(4));
            var ring=j.Roundabout.Sections.Select(s=>((Road)map.Entities[s.RoadId]).Lanes.Single().Id).ToHashSet();
            foreach(var a in j.Arms)foreach(var b in j.Arms.Where(id=>id!=a))
            {
                var from=((Road)map.Entities[a]).Lanes.Single(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);var to=((Road)map.Entities[b]).Lanes.Single(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);
                var path=graph.FindPath(graph.Lanes[graph.LaneIndices[from.Id]].EntryNode,graph.Lanes[graph.LaneIndices[to.Id]].ExitNode);
                Assert.That(path,Is.Not.Empty);Assert.That(path.Any(n=>ring.Contains(graph.Lanes[graph.Nodes[n].Lane].LaneId)),Is.True);
            }
            foreach(var section in j.Roundabout.Sections)
            {
                var road=(Road)map.Entities[section.RoadId];var axis=AlignmentTable.Build(road.Alignment,road.Elevation);
                foreach(var sample in axis.Samples){var d=Vector3d.Between(j.Centre,sample.Point);Assert.That(d.X*sample.Tangent.Z-d.Z*sample.Tangent.X,Is.GreaterThan(0));Assert.That(sample.Point.Y,Is.EqualTo(height).Within(1e-7));}
            }
        }
        [TestCase(0.0)][TestCase(1.5)]
        public void CentralIslandAndApronHaveDistinctSurfacesAndSnapshotPermissions(double apron)
        {
            var settings=JunctionTemplates.Create(3);settings=settings.WithRoundabout(settings.Roundabout.With(apron:apron));var map=Create(out var j,settings);var geometry=JunctionGeometry.Build(j,map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id));var compiled=NetworkCompiler.Compile(map);
            Assert.That(compiled.ErrorCount,Is.Zero,compiled.Summary);Assert.That(geometry.Surfaces.Any(s=>s.Kind==JunctionSurfaceKind.RaisedIsland),Is.True);
            var island=compiled.Snapshot.JunctionIslands.Single(i=>i.Id==j.Roundabout.CentralIsland);Assert.That(island.Access,Is.EqualTo(VehicleAccess.None));Assert.That(island.Height,Is.EqualTo(0.15));
            if(apron>0){var ring=compiled.Snapshot.JunctionIslands.Single(i=>i.Id==j.Roundabout.Apron);Assert.That(ring.Kind,Is.EqualTo(JunctionIslandKind.Traversable));Assert.That(ring.Contours.Count,Is.EqualTo(2));Assert.That(ring.Access,Is.EqualTo(VehicleAccess.Heavy|VehicleAccess.Emergency));Assert.That(ring.Height,Is.EqualTo(0.04));}
            else Assert.That(compiled.Snapshot.JunctionIslands.Count,Is.EqualTo(1));
        }
        [Test]
        public void RegenerationKeepsIdsConnectionsAndDisabledEntriesAndRoundtrips()
        {
            var map=Create(out var j);var entry=j.Movements.First(m=>j.Arms.Contains(m.From.RoadId));var disabled=JunctionGenerator.SetMovement(map,j,entry.Id,false);map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=j.Id&&!j.OwnedRoads.Contains(e.Id)).Concat(disabled.Roads).Append(disabled.Junction),2);j=disabled.Junction;
            var plan=JunctionEditing.Rebuild(map,j,j.Settings.WithGlobal(yaw:12));var next=plan.Apply(map,3);Assert.That(plan.Junction.Arms,Is.EqualTo(j.Arms));Assert.That(plan.Junction.Roundabout.Sections.Select(s=>s.RoadId),Is.EqualTo(j.Roundabout.Sections.Select(s=>s.RoadId)));
            Assert.That(plan.Junction.Movements.Single(m=>m.Id==entry.Id).Enabled,Is.False);Assert.That(next.Entities.Values.OfType<LaneConnection>().Select(c=>c.Id),Is.EquivalentTo(map.Entities.Values.OfType<LaneConnection>().Select(c=>c.Id)));
            string json=MapJson.Serialize(next);Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(json)).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(next).Snapshot.Fingerprint));
            var history=new EditHistory(map);history.Execute("Roundabout edit",plan.Deletes.Select(EntityEdit.Delete).Concat(plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e))),map.Revision);history.Undo();Assert.That(((Junction)history.Document.Entities[j.Id]).Settings.YawDegrees,Is.EqualTo(j.Settings.YawDegrees));history.Redo();Assert.That(NetworkCompiler.Compile(history.Document).ErrorCount,Is.Zero);
        }
        [Test]
        public void RadiusAndConnectedApproachUpdatesRetainTheExternalFarEndpoint()
        {
            var map=Create(out var j);var arm=(Road)map.Entities[j.Arms[1]];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var p=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();var end=(frame.Tangent*90).AddTo(frame.Point);var extra=p.Apply(RoadAuthoring.Segment(EntityId.New(),"External",AlignmentSegment.Line(frame.Point,end),p.Lanes,0,0));var old=map.Entities.Values.OfType<LaneConnection>().ToArray();
            var links=new RoadPorts(map.Entities.Values.OfType<Road>().Append(extra),junctions:new[]{j},preferred:old).Connections(old,new[]{extra.Id}.ToHashSet());map=map.WithEntities(map.Entities.Values.Append(extra).Concat(links.Where(c=>!map.Entities.ContainsKey(c.Id))),2);
            var settings=j.Settings.WithApproach(1,j.Settings.Approaches[1].With(angle:5));var plan=JunctionEditing.Rebuild(map,j,settings);var next=plan.Apply(map,3);var far=new RoadEndpointEditing.EndFrame((Road)next.Entities[extra.Id],RoadEnd.End);Assert.That(Vector3d.Between(far.Point,end).Length,Is.LessThan(1e-7));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var r=plan.Junction.Settings.Roundabout.With(radius:10);var bigger=JunctionEditing.Rebuild(next,plan.Junction,plan.Junction.Settings.WithRoundabout(r).WithApproaches(plan.Junction.Settings.Approaches.Select(a=>a.With(distance:Math.Max(a.Distance,r.OuterRadius+12)))));Assert.That(NetworkCompiler.Compile(bigger.Apply(next,4)).ErrorCount,Is.Zero);Assert.That(Vector3d.Between(new RoadEndpointEditing.EndFrame((Road)bigger.Apply(next,4).Entities[extra.Id],RoadEnd.End).Point,end).Length,Is.LessThan(1e-7));
        }
        [Test]
        public void IndependentApproachesAndCentralIslandContourRemainEditable()
        {
            var map=Create(out var j);var plan=JunctionEditing.Rebuild(map,j,j.Settings.WithApproach(2,j.Settings.Approaches[2].With(angle:265)));map=plan.Apply(map,2);j=plan.Junction;
            var island=j.Islands.Single(i=>i.Id==j.Roundabout.CentralIsland);var changed=island.With(contour:island.Contour.Select(p=>new Point2d(p.X*0.9,p.Y*0.8)));plan=JunctionEditing.SetIsland(map,j,changed);Assert.That(plan.Junction.Islands.Single().Id,Is.EqualTo(island.Id));Assert.That(NetworkCompiler.Compile(plan.Apply(map,3)).ErrorCount,Is.Zero);
            Assert.Throws<ArgumentException>(()=>JunctionEditing.SetIsland(map,j,null,island.Id));
        }
        [Test]
        public void ManualConnectorSurvivesPoseRegeneration()
        {
            var map=Create(out var j);var movement=j.Movements.First();var manual=JunctionEditing.InsertPathKnot(map,j,movement.Id);map=manual.Apply(map,2);j=manual.Junction;
            var rotated=JunctionEditing.Rebuild(map,j,j.Settings.WithGlobal(yaw:17));var changed=rotated.Junction.Movements.Single(m=>m.Id==movement.Id);
            Assert.That(changed.ManualPath,Is.True);Assert.That(changed.Path.Segments.Count,Is.GreaterThan(movement.Path.Segments.Count));Assert.That(NetworkCompiler.Compile(rotated.Apply(map,3)).ErrorCount,Is.Zero);
        }
        [Test]
        public void V8MigrationPreservesExistingJunctionsAndIslandContours()
        {
            var text=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v8.json"));var map=MapJson.Deserialize(text);var j=map.Entities.Values.OfType<Junction>().Single();Assert.That(j.Roundabout,Is.Null);Assert.That(j.Islands.Count,Is.EqualTo(3));
            string json=MapJson.Serialize(map);Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
        }
        [Test]
        public void ApproachCountChangesRegenerateTheRingAtomically()
        {
            var map=Create(out var j);var removed=JunctionEditing.RemoveApproach(map,j,2);map=removed.Apply(map,2);j=removed.Junction;Assert.That(j.Arms.Count,Is.EqualTo(3));Assert.That(j.Roundabout.Sections.Count,Is.EqualTo(6));Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
            var added=JunctionEditing.AddApproach(map,j,new JunctionApproach(270,distance:25));var next=added.Apply(map,3);Assert.That(added.Junction.Arms.Count,Is.EqualTo(4));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void BrokenOrRewiredRingConnectionsAreRejected()
        {
            var map=Create(out var j);var link=map.Entities.Values.OfType<LaneConnection>().First();Assert.Throws<ArgumentException>(()=>map.WithEntities(map.Entities.Values.Where(e=>e.Id!=link.Id),2));
            var road=(Road)map.Entities[j.Roundabout.Sections[3].RoadId];var invalid=new LaneConnection(link.Id,link.From,new LaneEndpoint(road.Id,road.Lanes.Single().Id,RoadEnd.Start));
            Assert.Throws<ArgumentException>(()=>map.WithEntities(map.Entities.Values.Where(e=>e.Id!=link.Id).Append(invalid),2));
        }
        [Test]
        public void GeometryReuseNeverHidesAnInvalidOwnedRoadEdit()
        {
            var map=Create(out var j);var roads=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);var first=JunctionGeometry.Build(j,roads);
            Assert.That(JunctionGeometry.Build(j,roads),Is.SameAs(first));
            var arm=roads[j.Arms[0]];roads[arm.Id]=arm.With(lanes:arm.Lanes.Select(l=>l.IsMotorLane?l.WithWidth(4):l));
            Assert.Throws<ArgumentException>(()=>JunctionGeometry.Build(j,roads));
        }
        [TestCase(5.0)][TestCase(10.0)][TestCase(20.0)][TestCase(25.0)][TestCase(-10.0)]
        public void DirectionHandleRotatesInPlaceAtTheBoundaryPortal(double angle)
        {
            var map=Create(out var j,JunctionTemplates.CreateBoundary(3));var start=new RoadEndpointEditing.EndFrame((Road)map.Entities[j.Arms[1]],RoadEnd.End).Point;double a=angle*Math.PI/180;var aim=new WorldPoint(start.X+8*Math.Cos(a),0,start.Z+8*Math.Sin(a));
            var plan=JunctionEditing.MoveApproach(map,j,1,aim,true);Assert.That(Vector3d.Between(plan.Junction.Settings.Portal(plan.Junction.Centre,1),start).Length,Is.LessThan(1e-7));Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).ErrorCount,Is.Zero);
        }
        [TestCase(0.5)][TestCase(1.0)]
        public void SmallCentralIslandsRetainAValidCirculationRadius(double radius)
        {
            var map=Create(out var j);var settings=j.Settings.WithRoundabout(j.Settings.Roundabout.With(radius:radius));var plan=JunctionEditing.Rebuild(map,j,settings);var island=plan.Junction.Islands.Single(i=>i.Id==j.Roundabout.CentralIsland);
            Assert.That(island.Contour.Max(p=>p.X)-island.Contour.Min(p=>p.X),Is.EqualTo(radius*2).Within(1e-8));Assert.That(settings.Roundabout.LaneRadius,Is.GreaterThanOrEqualTo(6.5));Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).ErrorCount,Is.Zero);
        }
        [Test]
        public void AssistedFifthApproachPreservesExistingMovementIdsAndBlockedExit()
        {
            var map=Create(out var j);var exit=j.Movements.Single(m=>m.To.RoadId==j.Arms[3]);var disabled=JunctionGenerator.SetMovement(map,j,exit.Id,false);map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=j.Id&&!j.OwnedRoads.Contains(e.Id)).Concat(disabled.Roads).Append(disabled.Junction),2);j=disabled.Junction;
            var plan=JunctionEditing.AddApproach(map,j,new JunctionApproach(45,distance:25),true);var next=plan.Apply(map,3);Assert.That(plan.Junction.Arms.Count,Is.EqualTo(5));Assert.That(j.Movements.All(m=>plan.Junction.Movements.Any(n=>n.Id==m.Id)),Is.True);Assert.That(plan.Junction.Movements.Single(m=>m.Id==exit.Id).Enabled,Is.False);
            Assert.That(plan.Junction.Settings.Roundabout.LaneRadius,Is.EqualTo(j.Settings.Roundabout.LaneRadius));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void LongTwoWayApproachKeepsTwoSeparateLanesInsteadOfPinching()
        {
            var settings=JunctionTemplates.Create(3);settings=settings.WithApproaches(settings.Approaches.Select(a=>a.With(distance:80)));var map=Create(out var j,settings);var road=(Road)map.Entities[j.Arms[1]];
            var incoming=j.Movements.Single(m=>m.From.RoadId==road.Id);var outgoing=j.Movements.Single(m=>m.To.RoadId==road.Id);var a=AlignmentTable.Build(incoming.Path);var b=AlignmentTable.Build(outgoing.Path);
            var inward=j.Settings.Outward(1)*-1;
            foreach(double x in new[]{75.0,65,55,45,35})
            {
                var point=(j.Settings.Outward(1)*x).AddTo(j.Centre);var pa=a.PointAt(a.NearestParameter(point));var pb=b.PointAt(b.NearestParameter(point));
                Assert.That(Vector3d.Between(pa,pb).Length,Is.EqualTo(j.Settings.Approaches[1].LaneWidth).Within(0.01));
            }
            Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
        }
        [Test]
        public void FiveRegularApproachesFitTheDefaultIslandAndClosePairedApproachesFitWithoutGrowth()
        {
            var settings=JunctionTemplates.Create(3);var regular=settings.WithApproaches(Enumerable.Range(0,5).Select(i=>new JunctionApproach(i*72,distance:25)));var map=Create(out var j,regular);
            Assert.That(j.Settings.Roundabout.IslandRadius,Is.EqualTo(8));Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
            var close=settings.WithApproaches(new[]{0.0,45,120,200,280}.Select(a=>new JunctionApproach(a,distance:25)));var other=Create(out var closeJunction,close);Assert.That(closeJunction.Settings.Roundabout.IslandRadius,Is.EqualTo(8));Assert.That(NetworkCompiler.Compile(other).ErrorCount,Is.Zero);
        }
        [Test]
        public void SmallIslandCanGainAFifthApproachByRedistributingWithoutEnlargingTheIsland()
        {
            var settings=JunctionTemplates.Create(3);settings=settings.WithRoundabout(settings.Roundabout.With(radius:0.5));var map=Create(out var j,settings);
            var plan=JunctionEditing.AddApproach(map,j,new JunctionApproach(45,distance:25),true);Assert.That(plan.Junction.Settings.Roundabout.IslandRadius,Is.EqualTo(0.5));Assert.That(plan.Junction.Arms.Count,Is.EqualTo(5));Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).ErrorCount,Is.Zero);
        }
        [Test]
        public void RingPortsAreInternalAndInvalidMultiLaneOrTightApproachesAreRejectedAtomically()
        {
            var map=Create(out var j);var ports=new RoadPorts(map.Entities.Values.OfType<Road>(),preferred:map.Entities.Values.OfType<LaneConnection>(),junctions:new[]{j});Assert.That(ports.Ports.Where(p=>j.Roundabout.Sections.Any(s=>s.RoadId==p.Endpoint.RoadId)).All(p=>p.IsInternal&&p.State==PortState.Connected),Is.True);
            string before=MapJson.Serialize(map);Assert.Throws<ArgumentException>(()=>JunctionEditing.Rebuild(map,j,j.Settings.WithApproach(0,j.Settings.Approaches[0].With(incoming:2))));Assert.Throws<ArgumentException>(()=>JunctionEditing.Rebuild(map,j,j.Settings.WithApproach(0,j.Settings.Approaches[0].With(distance:8))));Assert.That(MapJson.Serialize(map),Is.EqualTo(before));
        }
        [Test]
        public void SplitterIslandsGenerateValidContoursAndPunchHolesInCarriageway()
        {
            var baseSettings=JunctionTemplates.CreateBoundary(3);
            var round=baseSettings.Roundabout.With(splitterIslands:true,splitterWidth:2.5,splitterLength:14.0,deflection:15.0);
            var settings=JunctionTemplates.RoundBoundary(baseSettings.WithRoundabout(round));
            var map=Create(out var j,settings);
            Assert.That(j.Roundabout.SplitterIslands.Count,Is.EqualTo(settings.Approaches.Count));
            Assert.That(j.Islands.Count,Is.GreaterThanOrEqualTo(1+settings.Approaches.Count));
            var roads=j.OwnedRoads.ToDictionary(id=>id,id=>(Road)map.Entities[id]);
            var geometry=JunctionGeometry.Build(j,roads);
            Assert.That(geometry.Surfaces.Any(s=>s.Kind==JunctionSurfaceKind.RaisedIsland&&s.Contours.Count>0),Is.True);
            Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
        }
        [Test]
        public void SplitterIslandsInsertMedianAndSupportPedestrianRefuge()
        {
            var baseSettings=JunctionTemplates.CreateBoundary(3);
            var round=baseSettings.Roundabout.With(splitterIslands:true,splitterWidth:2.5,splitterLength:14.0,deflection:15.0);
            var settings=JunctionTemplates.RoundBoundary(baseSettings.WithRoundabout(round));
            var map=Create(out var j,settings);
            var arm=(Road)map.Entities[j.Arms[0]];
            Assert.That(arm.Lanes.Any(l=>l.Kind==LaneKind.Median&&l.WidthMetres.Value>=1.5),Is.True);
            var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);
            var profile=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();
            var accessRoad=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"AccessWithRefuge",AlignmentSegment.Line(frame.Point,(frame.Tangent*50).AddTo(frame.Point)),profile.Lanes,0,0));
            var crossing=new PedestrianCrossing(EntityId.New(),accessRoad.Id,25,4,true);
            var combined=map.WithEntities(new MapEntity[]{accessRoad,crossing},2);
            var analyzed=PedestrianCrossings.Analyze(combined);
            Assert.That(analyzed.Count,Is.EqualTo(1));
            Assert.That(analyzed[0].Crossing.Refuge,Is.True);
        }
        [Test]
        public void MoveSplitterApexResizesSplitterIslandGraphically()
        {
            var baseSettings=JunctionTemplates.CreateBoundary(3);
            var round=baseSettings.Roundabout.With(splitterIslands:true,splitterWidth:2.5,splitterLength:14.0,deflection:15.0);
            var settings=JunctionTemplates.RoundBoundary(baseSettings.WithRoundabout(round));
            var map=Create(out var j,settings);
            var p0=j.Settings.Portal(j.Centre,1);
            var u=j.Settings.Outward(1);
            var target=(u*22.0).AddTo(p0);
            var plan=JunctionEditing.MoveSplitter(map,j,1,target);
            var next=plan.Apply(map,2);
            var updated=plan.Junction;
            Assert.That(updated.Settings.Approaches[1].SplitterLength,Is.EqualTo(22.0).Within(0.5));
            Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void SerializationRoundtripPreservesSplitterIslandsAndDeflection()
        {
            var baseSettings=JunctionTemplates.CreateBoundary(3);
            var round=baseSettings.Roundabout.With(splitterIslands:true,splitterWidth:2.5,splitterLength:14.0,deflection:15.0);
            var settings=JunctionTemplates.RoundBoundary(baseSettings.WithRoundabout(round));
            var map=Create(out var j,settings);
            string json=MapJson.Serialize(map);
            var deserialized=MapJson.Deserialize(json);
            var deserializedRound=(Junction)deserialized.Entities[j.Id];
            Assert.That(deserializedRound.Settings.Roundabout.SplitterIslands,Is.True);
            Assert.That(deserializedRound.Settings.Roundabout.SplitterWidth,Is.EqualTo(2.5).Within(1e-5));
            Assert.That(deserializedRound.Settings.Roundabout.ApproachDeflection,Is.EqualTo(15.0).Within(1e-5));
            Assert.That(deserializedRound.Roundabout.SplitterIslands.Count,Is.EqualTo(settings.Approaches.Count));
            Assert.That(NetworkCompiler.Compile(deserialized).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(map).Snapshot.Fingerprint));
        }
        [TestCase(8, 2)]
        [TestCase(9, 4)]
        public void TurbinePresetsBuildValidLayoutWithDisabledCirculationLaneChanges(int presetIndex, int expectedArms)
        {
            var settings = JunctionTemplates.Create(presetIndex);
            var map = Create(out var j, settings);
            Assert.That(j.Settings.Roundabout.Shape.Kind, Is.EqualTo(RoundaboutShapeKind.TurboStar));
            Assert.That(j.Settings.Roundabout.Shape.TurboArms, Is.EqualTo(expectedArms));
            Assert.That(j.Roundabout.LaneChanges.All(c => !c.Enabled), Is.True, "Turbine circulation lanes must prohibit lane changes");
            Assert.That(NetworkCompiler.Compile(map).ErrorCount, Is.Zero);
        }
        [Test]
        public void TurbineSeparatorsGenerateCurbsAndAreExcludedFromObstacleChecks()
        {
            var settings = JunctionTemplates.Create(9);
            var map = Create(out var j, settings);
            Assert.That(j.Settings.Roundabout.TurbineSeparators, Is.True);
            Assert.That(j.Roundabout.TurbineSeparators.Count, Is.EqualTo(4 * (j.Settings.Roundabout.LaneCount - 1)));
            foreach (var sepId in j.Roundabout.TurbineSeparators)
            {
                var island = j.Islands.Single(i => i.Id == sepId);
                Assert.That(island.Kind, Is.EqualTo(JunctionIslandKind.Raised));
                Assert.That(island.Contour.Count, Is.GreaterThan(10));
            }
            var roads = map.Entities.Values.OfType<Road>().ToDictionary(r => r.Id);
            var geom = JunctionGeometry.Build(j, roads);
            Assert.That(geom, Is.Not.Null);
            Assert.That(NetworkCompiler.Compile(map).ErrorCount, Is.Zero);
        }
        [TestCase(45.0)]
        [TestCase(90.0)]
        [TestCase(135.0)]
        public void RotateTurbineRotatesTurbineOrientationAndRebuildsAtomically(double targetAngleDeg)
        {
            var settings = JunctionTemplates.Create(8);
            var map = Create(out var j, settings);
            double rad = targetAngleDeg * Math.PI / 180;
            var targetPoint = new WorldPoint(j.Centre.X + 20 * Math.Cos(rad), 0, j.Centre.Z + 20 * Math.Sin(rad));
            var plan = JunctionEditing.RotateTurbine(map, j, targetPoint);
            var next = plan.Apply(map, 2);
            var updated = plan.Junction;
            Assert.That(updated.Settings.Roundabout.Shape.Rotation, Is.EqualTo(targetAngleDeg).Within(0.5));
            Assert.That(NetworkCompiler.Compile(next).ErrorCount, Is.Zero);
        }
        [Test]
        public void SwitchingTurbineArmsBetweenTwoAndFourPreservesValidGeometry()
        {
            var settings = JunctionTemplates.Create(8);
            var map = Create(out var j, settings);
            Assert.That(j.Settings.Roundabout.Shape.TurboArms, Is.EqualTo(2));
            var plan4 = JunctionEditing.SetTurbineArms(map, j, 4);
            var map4 = plan4.Apply(map, 2);
            Assert.That(plan4.Junction.Settings.Roundabout.Shape.TurboArms, Is.EqualTo(4));
            Assert.That(NetworkCompiler.Compile(map4).ErrorCount, Is.Zero);

            var plan2 = JunctionEditing.SetTurbineArms(map4, plan4.Junction, 2);
            var map2 = plan2.Apply(map4, 3);
            Assert.That(plan2.Junction.Settings.Roundabout.Shape.TurboArms, Is.EqualTo(2));
            Assert.That(NetworkCompiler.Compile(map2).ErrorCount, Is.Zero);
        }
        [Test]
        public void SerializationRoundtripPreservesTurbineSettingsAndSeparators()
        {
            var settings = JunctionTemplates.Create(9);
            var map = Create(out var j, settings);
            string json = MapJson.Serialize(map);
            var deserialized = MapJson.Deserialize(json);
            var dj = (Junction)deserialized.Entities[j.Id];
            Assert.That(dj.Settings.Roundabout.Shape.Kind, Is.EqualTo(RoundaboutShapeKind.TurboStar));
            Assert.That(dj.Settings.Roundabout.Shape.TurboArms, Is.EqualTo(4));
            Assert.That(dj.Settings.Roundabout.Shape.TurboStep, Is.EqualTo(0.28).Within(1e-5));
            Assert.That(dj.Settings.Roundabout.TurbineSeparators, Is.True);
            Assert.That(dj.Settings.Roundabout.TurbineSeparatorKind, Is.EqualTo(JunctionIslandKind.Raised));
            Assert.That(dj.Roundabout.TurbineSeparators.Count, Is.EqualTo(j.Roundabout.TurbineSeparators.Count));
            Assert.That(NetworkCompiler.Compile(deserialized).Snapshot.Fingerprint, Is.EqualTo(NetworkCompiler.Compile(map).Snapshot.Fingerprint));
        }
        [Test]
        public void ApproachLanesOnRoundaboutHaveRealisticPolishDirectionalArrows()
        {
            var settings = JunctionTemplates.Create(8); // Turbine with 2 lanes
            var map = Create(out var j, settings);
            var armRoad = (Road)map.Entities[j.Arms[0]];
            var incoming = armRoad.Lanes.Where(l => l.IsMotorLane && l.Direction == LaneDirection.AgainstAlignment).ToList();
            Assert.That(incoming.Count, Is.EqualTo(2));
            // Rank 0 is outer/right: Straight | Right. Rank 1 is inner/left: Straight | Left
            Assert.That(incoming[0].Turns, Is.EqualTo(LaneTurns.Straight | LaneTurns.Right));
            Assert.That(incoming[1].Turns, Is.EqualTo(LaneTurns.Straight | LaneTurns.Left));
        }
        [Test]
        public void SwitchingControlModeToSignalsCreatesSharedSignalGroupAndHeads()
        {
            var settings = JunctionTemplates.Create(7); // 2-lane roundabout
            var map = Create(out var j, settings);
            var plan = JunctionEditing.SetRoundaboutControlMode(map, j, RoundaboutControlMode.Signals);
            var next = plan.Apply(map, 2);
            var updated = plan.Junction;

            Assert.That(updated.Settings.Roundabout.ControlMode, Is.EqualTo(RoundaboutControlMode.Signals));
            var groups = next.Entities.Values.OfType<SignalGroup>().Where(g => g.Kind == SignalKind.Vehicle).ToList();
            Assert.That(groups.Count, Is.EqualTo(1));
            Assert.That(groups[0].Name, Does.StartWith("Sygnalizacja ronda"));

            var heads = next.Entities.Values.OfType<SignalHead>().Where(h => h.Kind == SignalKind.Vehicle).ToList();
            Assert.That(heads.Count, Is.EqualTo(updated.Arms.Count));
            foreach (var head in heads)
            {
                Assert.That(head.Group, Is.EqualTo(groups[0].Id));
                Assert.That(updated.Arms.Contains(head.Target), Is.True);
            }

            var compiledSignals = TrafficSignals.Resolve(next);
            Assert.That(compiledSignals.Count, Is.EqualTo(heads.Count));
            foreach (var sig in compiledSignals)
            {
                Assert.That(sig.Stops.Count, Is.GreaterThan(0));
            }
            Assert.That(NetworkCompiler.Compile(next).ErrorCount, Is.Zero);
        }
        [Test]
        public void SwitchingControlModeToSignsRemovesSignalsAndRestoresYieldControls()
        {
            var settings = JunctionTemplates.Create(7);
            var map = Create(out var j, settings);
            var signalPlan = JunctionEditing.SetRoundaboutControlMode(map, j, RoundaboutControlMode.Signals);
            var signalMap = signalPlan.Apply(map, 2);
            Assert.That(signalMap.Entities.Values.OfType<SignalHead>().Any(), Is.True);

            var signsPlan = JunctionEditing.SetRoundaboutControlMode(signalMap, signalPlan.Junction, RoundaboutControlMode.Signs);
            var signsMap = signsPlan.Apply(signalMap, 3);
            var restored = signsPlan.Junction;

            Assert.That(restored.Settings.Roundabout.ControlMode, Is.EqualTo(RoundaboutControlMode.Signs));
            Assert.That(signsMap.Entities.Values.OfType<SignalHead>().Any(h => h.Kind == SignalKind.Vehicle && restored.Arms.Contains(h.Target)), Is.False);
            Assert.That(signsMap.Entities.Values.OfType<SignalGroup>().Any(g => g.Name.StartsWith("Sygnalizacja ronda")), Is.False);
            Assert.That(restored.Controls.Count, Is.EqualTo(restored.Arms.Count));
            Assert.That(restored.Controls.All(c => c.Priority == JunctionPriority.Yield), Is.True);
            Assert.That(NetworkCompiler.Compile(signsMap).ErrorCount, Is.Zero);
        }
        [TestCase(8,2)][TestCase(9,4)]
        public void BoundaryTemplatesKeepTurbineSeparatorsAndControlMode(int index,int arms)
        {
            var settings = JunctionTemplates.CreateBoundary(index);
            Assert.That(settings.Roundabout.Shape.TurboArms, Is.EqualTo(arms));
            Assert.That(settings.Roundabout.TurbineSeparators, Is.True);
            Assert.That(settings.Roundabout.ControlMode, Is.EqualTo(RoundaboutControlMode.Signs));
        }
        [Test]
        public void SerializationRoundtripPreservesRoundaboutControlMode()
        {
            var settings = JunctionTemplates.Create(7);
            var map = Create(out var j, settings);
            var plan = JunctionEditing.SetRoundaboutControlMode(map, j, RoundaboutControlMode.Signals);
            var next = plan.Apply(map, 2);

            string json = MapJson.Serialize(next);
            var deserialized = MapJson.Deserialize(json);
            var dj = (Junction)deserialized.Entities[j.Id];
            Assert.That(dj.Settings.Roundabout.ControlMode, Is.EqualTo(RoundaboutControlMode.Signals));
            Assert.That(deserialized.Entities.Values.OfType<SignalGroup>().Count(), Is.EqualTo(1));
            Assert.That(deserialized.Entities.Values.OfType<SignalHead>().Count(), Is.EqualTo(dj.Arms.Count));
            Assert.That(NetworkCompiler.Compile(deserialized).Snapshot.Fingerprint, Is.EqualTo(NetworkCompiler.Compile(next).Snapshot.Fingerprint));
        }
        [Test]
        public void SplitterRoundaboutAllowsDockedExtensionAndRefugeCrossing()
        {
            var round = new RoundaboutSettings(islandRadius: 12, laneWidth: 4.2, apronWidth: 1.5, laneCount: 1, automaticShape: true, flushPorts: true, splitterIslands: true, splitterWidth: 2.5, splitterLength: 14, splitterKind: JunctionIslandKind.Raised, approachDeflection: 10);
            var approaches = new[] { 0.0, 90.0, 180.0, 270.0 }.Select(a => new JunctionApproach(a, round.OuterRadius + 3, JunctionApproach.SocketLength, 1, 1, 3.5, deflectionDegrees: 10, splitterWidth: 2.5, splitterLength: 14)).ToArray();
            var settings = JunctionTemplates.FlushRoundabout(new JunctionSettings(18, JunctionApproach.SocketLength, 3.5, 1, 0, 0, approaches, round, true), default);
            var map = Create(out var j, settings);

            var arm = (Road)map.Entities[j.Arms[0]];
            var frame = new RoadEndpointEditing.EndFrame(arm, RoadEnd.End);
            var extProfile = RoadProfiles.Continuation(arm, false, 50);
            var ext = extProfile.Apply(RoadAuthoring.Segment(EntityId.New(), "Dojazd", AlignmentSegment.Line(frame.Point, (frame.Tangent * 50).AddTo(frame.Point)), extProfile.Lanes, 0, 0));

            Assert.DoesNotThrow(() => JunctionRules.ValidateRoadEdits(map, new[] { ext }));
            Assert.DoesNotThrow(() => RoadClearance.ValidateChanges(map, new[] { ext }, Array.Empty<Junction>()));

            var pairPorts = new RoadPorts(new[] { arm, ext }, junctions: new[] { j });
            var links = pairPorts.Connections(Array.Empty<LaneConnection>(), new System.Collections.Generic.HashSet<EntityId> { arm.Id, ext.Id });
            map = map.WithEntities(map.Entities.Values.Append(ext).Concat(links), 2);

            var placed = PedestrianCrossings.Place(map, ext.Id, 6.5, 4.0, refuge: true);
            map = placed.Map.WithEntities(placed.Map.Entities.Values.Append(placed.Crossing), 3);
            var compiled = NetworkCompiler.Compile(map);
            Assert.That(compiled.ErrorCount, Is.Zero);
            Assert.That(compiled.Issues.Any(i => i.Code == "InvalidCrossing"), Is.False);
            Assert.Throws<ArgumentException>(() => PedestrianCrossings.Place(map, ext.Id, 1.5, 3.0, refuge: true));
        }
        [Test]
        public void RoundaboutBypassAndLaneChangePreserveSplitterAndTurbineIslands()
        {
            var round = new RoundaboutSettings(islandRadius: 18, laneWidth: 4.0, apronWidth: 1.5, laneCount: 2, splitterIslands: true, splitterWidth: 2.5, splitterLength: 14, splitterKind: JunctionIslandKind.Raised, approachDeflection: 6);
            var approaches = new[] { 0.0, 90.0, 180.0, 270.0 }.Select(a => new JunctionApproach(a, round.OuterRadius + 7, 14, 2, 2, 3.5, deflectionDegrees: 6, splitterWidth: 2.5, splitterLength: 14)).ToArray();
            var map = Create(out var j, new JunctionSettings(18, 14, 3.5, 2, 0, 0, approaches, round, false));
            Assert.That(j.Roundabout.SplitterIslands.Count, Is.EqualTo(4));

            var bypassPlan = JunctionEditing.SetRoundaboutBypass(map, j, j.Arms[0]);
            var afterBypass = bypassPlan.Apply(map, 2);
            Assert.That(bypassPlan.Junction.Roundabout.SplitterIslands.Count, Is.EqualTo(4));
            Assert.That(bypassPlan.Junction.Roundabout.Bypasses.Count, Is.EqualTo(1));
            Assert.That(NetworkCompiler.Compile(afterBypass).ErrorCount, Is.Zero);

            var turboMap = Create(out var tj, JunctionTemplates.CreateBoundary(8));
            Assert.That(tj.Roundabout.TurbineSeparators.Count, Is.GreaterThan(0));
            var lc = tj.Roundabout.LaneChanges[0];
            var lcPlan = JunctionEditing.SetRoundaboutLaneChange(turboMap, tj, lc.Id, true);
            var afterLc = lcPlan.Apply(turboMap, 2);
            Assert.That(lcPlan.Junction.Roundabout.TurbineSeparators.Count, Is.EqualTo(tj.Roundabout.TurbineSeparators.Count));
            Assert.That(NetworkCompiler.Compile(afterLc).ErrorCount, Is.Zero);
        }
        [Test]
        public void WideThreeLaneDeflectedFlushRoundaboutBuildsCleanly()
        {
            var round = new RoundaboutSettings(
                islandRadius: 24,
                laneWidth: 3.65,
                apronWidth: 1.2,
                laneCount: 3,
                shape: RoundaboutShape.RoundedSquare(0.45, 15),
                automaticShape: true,
                flushPorts: true,
                transitCorridor: new RoundaboutTransitCorridor(true, 15, 8.5),
                splitterIslands: true,
                splitterWidth: 4.0,
                splitterLength: 18.0,
                splitterKind: JunctionIslandKind.Raised,
                approachDeflection: 8.0,
                controlMode: RoundaboutControlMode.Signals);
            var approaches = new[] { 15.0, 105.0, 195.0, 285.0 }.Select(a => new JunctionApproach(a, round.OuterRadius + 4, JunctionApproach.SocketLength, 3, 3, 3.5, deflectionDegrees: 8.0, splitterWidth: 4.0, splitterLength: 18.0)).ToArray();
            var flushed = JunctionTemplates.FlushRoundabout(new JunctionSettings(18, JunctionApproach.SocketLength, 3.5, 1, 0, 0, approaches, round, true), default);
            var map = Create(out var j, flushed);
            Assert.That(j.Settings.Roundabout.LaneCount, Is.EqualTo(3));
            Assert.That(j.Roundabout.SplitterIslands.Count, Is.EqualTo(4));
            Assert.That(NetworkCompiler.Compile(map).ErrorCount, Is.Zero);
        }
    }
}
