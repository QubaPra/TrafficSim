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
    public sealed class MultiLaneRoundaboutTests
    {
        private static MapDocument Create(out Junction junction,int count=2,double radius=8)
        {
            var map=MapDocument.Create("Multi-lane");var settings=JunctionTemplates.Create(3);var r=settings.Roundabout.With(lanes:count,radius:radius);settings=settings.WithRoundabout(r).WithApproaches(settings.Approaches.Select(a=>a.With(incoming:count,outgoing:count,distance:r.OuterRadius+12)));
            var p=JunctionGenerator.Create(map,default,settings);Assert.That(p.Valid,Is.True,p.Error);junction=p.Junction;return map.WithEntities(p.Roads.Cast<MapEntity>().Append(junction).Concat(RoundaboutGenerator.Continuations(junction,p.Roads.ToDictionary(r=>r.Id))),1);
        }
        [TestCase(2)][TestCase(3)]
        public void EachLaneHasItsOwnContinuousCounterClockwiseRing(int count)
        {
            var map=Create(out var j,count);var result=NetworkCompiler.Compile(map);Assert.That(result.ErrorCount,Is.Zero,result.Summary);var graph=result.Snapshot;Assert.That(graph.Roundabouts.Single().LaneCount,Is.EqualTo(count));Assert.That(graph.Roundabouts.Single().CirculatingLanes.Count,Is.EqualTo(8*count));
            foreach(var section in j.Roundabout.Sections)
            {
                var road=(Road)map.Entities[section.RoadId];Assert.That(road.Lanes.Count,Is.EqualTo(count));var laneLengths=road.Lanes.Select(l=>graph.Lanes[graph.LaneIndices[l.Id]].LengthMetres).ToArray();
                for(int i=1;i<count;i++)Assert.That(laneLengths[i],Is.GreaterThan(laneLengths[i-1]));
                foreach(var connection in map.Entities.Values.OfType<LaneConnection>().Where(c=>c.From.RoadId==road.Id))
                {var target=(Road)map.Entities[connection.To.RoadId];Assert.That(road.Lanes.ToList().FindIndex(l=>l.Id==connection.From.LaneId),Is.EqualTo(target.Lanes.ToList().FindIndex(l=>l.Id==connection.To.LaneId)));}
            }
            foreach(var from in j.Arms)foreach(var to in j.Arms.Where(id=>id!=from))
            {
                var entry=((Road)map.Entities[from]).Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);var exits=((Road)map.Entities[to]).Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);
                foreach(var exit in exits)Assert.That(graph.CanReach(entry.Id,exit.Id),Is.True);
            }
        }
        [Test]
        public void LaneChangeBlocksRemoveEdgesAndSurviveRegenerationAndHistory()
        {
            var map=Create(out var j,radius:20);var rule=j.Roundabout.LaneChanges.First(c=>c.Available(AlignmentTable.Build(((Road)map.Entities[c.Road]).Alignment).Length));var before=NetworkCompiler.Compile(map);
            Assert.That(before.Snapshot.Edges.Any(e=>e.Source==rule.Id&&e.Kind==NetworkEdgeKind.LaneChange),Is.True);
            var change=JunctionEditing.SetRoundaboutLaneChange(map,j,rule.Id,false);var next=change.Apply(map,2);Assert.That(NetworkCompiler.Compile(next).Snapshot.Edges.Any(e=>e.Source==rule.Id),Is.False);var updated=JunctionEditing.Rebuild(next,change.Junction,change.Junction.Settings.WithGlobal(yaw:7));
            Assert.That(updated.Junction.Roundabout.LaneChanges.Single(c=>c.Id==rule.Id).Enabled,Is.False);string json=MapJson.Serialize(updated.Apply(next,3));Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));
            var history=new EditHistory(map);history.Execute("Block",change.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);history.Undo();Assert.That(NetworkCompiler.Compile(history.Document).Snapshot.Fingerprint,Is.EqualTo(before.Snapshot.Fingerprint));history.Redo();Assert.That(NetworkCompiler.Compile(history.Document).Snapshot.Edges.Any(e=>e.Source==rule.Id),Is.False);
        }
        [Test]
        public void ShortRingSectionsNeverCreateInstantaneousLateralLaneChanges()
        {
            var map=Create(out var j);var compiled=NetworkCompiler.Compile(map);int count=0;
            foreach(var rule in j.Roundabout.LaneChanges)
            {
                var road=(Road)map.Entities[rule.Road];double length=AlignmentTable.Build(road.Alignment).Length;
                if(!rule.Available(length)){Assert.That(road.LaneRelations.Any(r=>r.Id==rule.Id),Is.False);Assert.That(compiled.Snapshot.Edges.Any(e=>e.Source==rule.Id),Is.False);count++;}
            }
            Assert.That(count,Is.GreaterThan(0));
        }
        [Test]
        public void AsymmetricApproachesAndDifferentLaneWidthsCompileWithoutChangingFarEnds()
        {
            var map=Create(out var j);var settings=j.Settings.WithApproach(1,j.Settings.Approaches[1].With(incoming:2,outgoing:1,width:3));var plan=JunctionEditing.Rebuild(map,j,settings);var next=plan.Apply(map,2);var arm=(Road)next.Entities[j.Arms[1]];
            Assert.That(arm.Lanes.Count(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment),Is.EqualTo(1));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var profile=RoadProfiles.Continuation(arm,false,0.25).Instantiate();var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var end=(frame.Tangent*100).AddTo(frame.Point);var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"External",AlignmentSegment.Line(frame.Point,end),profile.Lanes,0,0));var old=next.Entities.Values.OfType<LaneConnection>().ToArray();var links=new RoadPorts(next.Entities.Values.OfType<Road>().Append(road),preferred:old,junctions:new[]{plan.Junction}).Connections(old,new[]{road.Id}.ToHashSet());
            next=next.WithEntities(next.Entities.Values.Append(road).Concat(links.Where(c=>!next.Entities.ContainsKey(c.Id))),3);var moved=JunctionEditing.Rebuild(next,plan.Junction,plan.Junction.Settings.WithApproach(1,plan.Junction.Settings.Approaches[1].With(angle:5)));var last=(Road)moved.Apply(next,4).Entities[road.Id];Assert.That(Vector3d.Between(new RoadEndpointEditing.EndFrame(last,RoadEnd.End).Point,end).Length,Is.LessThan(1e-7));Assert.That(NetworkCompiler.Compile(moved.Apply(next,4)).ErrorCount,Is.Zero);
        }
        [TestCase(1)][TestCase(2)][TestCase(3)]
        public void DedicatedBypassAvoidsTheCirculationRingAndKeepsOtherEntriesUsable(int count)
        {
            var map=Create(out var j,count);var plan=JunctionEditing.SetRoundaboutBypass(map,j,j.Arms[1]);var next=plan.Apply(map,2);var bypass=plan.Junction.Roundabout.Bypasses.Single();var movement=plan.Junction.Movements.Single(m=>m.Id==bypass.Id);var result=NetworkCompiler.Compile(next);Assert.That(result.ErrorCount,Is.Zero,result.Summary);
            Assert.That(result.Snapshot.JunctionMovements[movement.Id].Role,Is.EqualTo(JunctionMovementRole.RoundaboutBypass));var a=AlignmentTable.Build(movement.Path);
            Assert.That(a.Samples.All(s=>Vector3d.Between(j.Centre,s.Point).HorizontalLength>plan.Junction.Settings.Roundabout.OuterRadius),Is.True);
            Assert.That(plan.Junction.Movements.Where(m=>m.Id!=bypass.Id&&m.From.LaneId==movement.From.LaneId).All(m=>!m.Enabled),Is.True);
            Assert.That(plan.Junction.Movements.Any(m=>m.Enabled&&m.From.RoadId==movement.From.RoadId&&m.Id!=bypass.Id),Is.True);
            string json=MapJson.Serialize(next);Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(json)).Snapshot.Fingerprint,Is.EqualTo(result.Snapshot.Fingerprint));
            var removed=JunctionEditing.SetRoundaboutBypass(next,plan.Junction,bypass.FromApproach,true);Assert.That(removed.Junction.Roundabout.Bypasses,Is.Empty);Assert.That(NetworkCompiler.Compile(removed.Apply(next,3)).ErrorCount,Is.Zero);
        }
        [Test]
        public void ManualRingLaneAssignmentKeepsItsIdentityAfterPoseChanges()
        {
            var map=Create(out var j);var settings=j.Settings.WithApproaches(j.Settings.Approaches.Select(a=>a.With(incoming:1,outgoing:1)));var prepare=JunctionEditing.Rebuild(map,j,settings);map=prepare.Apply(map,2);j=prepare.Junction;
            var entry=j.Movements.First(m=>j.Arms.Contains(m.From.RoadId));var edit=JunctionEditing.SetRoundaboutRingLane(map,j,entry.Id,0);map=edit.Apply(map,3);j=edit.Junction;Assert.That(j.Movements.Single(m=>m.Id==entry.Id).ManualConnection,Is.True);var changed=JunctionEditing.Rebuild(map,j,j.Settings.WithGlobal(yaw:3));var current=changed.Junction.Movements.Single(m=>m.Id==entry.Id);var road=(Road)changed.Apply(map,4).Entities[current.To.RoadId];Assert.That(current.To.LaneId,Is.EqualTo(road.Lanes[0].Id));Assert.That(NetworkCompiler.Compile(changed.Apply(map,4)).ErrorCount,Is.Zero);
        }
        [Test]
        public void V9SingleLaneMapMigratesWithoutRebuildingRoadsOrCurves()
        {
            var text=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v9.json"));var map=MapJson.Deserialize(text);var j=map.Entities.Values.OfType<Junction>().Single();Assert.That(j.Settings.Roundabout.LaneCount,Is.EqualTo(1));Assert.That(j.Roundabout.LaneChanges,Is.Empty);Assert.That(j.Roundabout.Bypasses,Is.Empty);
            foreach(var road in map.Entities.Values.OfType<Road>())Assert.That(text,Does.Contain(road.Id.ToString()));string json=MapJson.Serialize(map);Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
        }
        [Test]
        public void ContinuationCannotSilentlySwitchBetweenRingLanes()
        {
            var map=Create(out var j);var link=map.Entities.Values.OfType<LaneConnection>().First();var target=(Road)map.Entities[link.To.RoadId];var other=target.Lanes.First(l=>l.Id!=link.To.LaneId);var bad=new LaneConnection(link.Id,link.From,new LaneEndpoint(target.Id,other.Id,RoadEnd.Start));
            Assert.Throws<ArgumentException>(()=>map.WithEntities(map.Entities.Values.Where(e=>e.Id!=link.Id).Append(bad),2));
        }
        [Test]
        public void DuplicateContinuationCannotReplaceAnotherLanesConnection()
        {
            var map=Create(out var j);var links=map.Entities.Values.OfType<LaneConnection>().ToArray();var first=links.First();var other=links.First(c=>c.From.RoadId==first.From.RoadId&&c.Id!=first.Id);var duplicate=new LaneConnection(other.Id,first.From,first.To);
            Assert.Throws<ArgumentException>(()=>map.WithEntities(map.Entities.Values.Where(e=>e.Id!=other.Id).Append(duplicate),2));
        }
    }
}
