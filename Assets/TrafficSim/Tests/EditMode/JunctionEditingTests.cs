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
    public sealed class JunctionEditingTests
    {
        private static MapDocument Create(out Junction junction,int count=3)
        {
            var map=MapDocument.Create("Edit");var settings=count==3?new JunctionSettings(radius:35):new JunctionSettings(approaches:Enumerable.Range(0,count).Select(i=>new JunctionApproach(i*360.0/count,distance:45)));
            var p=JunctionGenerator.Create(map,default,settings);Assert.That(p.Valid,Is.True,p.Error);junction=p.Junction;return map.WithEntities(p.Roads.Cast<MapEntity>().Append(junction),1);
        }
        private static MapDocument Attach(MapDocument map,Junction junction,int arm,out Road extension)
        {
            var road=(Road)map.Entities[junction.Arms[arm]];var frame=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);var p=RoadProfiles.Continuation(road,false,frame.Axis.Length).Instantiate();
            var end=(frame.Tangent*100).AddTo(frame.Point);extension=p.Apply(RoadAuthoring.Segment(EntityId.New(),"External",AlignmentSegment.Line(new WorldPoint(frame.Point.X,0,frame.Point.Z),new WorldPoint(end.X,0,end.Z)),p.Lanes,frame.Point.Y,end.Y));
            var links=new RoadPorts(map.Entities.Values.OfType<Road>().Append(extension),junctions:map.Entities.Values.OfType<Junction>()).Connections(Array.Empty<LaneConnection>(),new[]{extension.Id}.ToHashSet());
            return map.WithEntities(map.Entities.Values.Append(extension).Concat(links),map.Revision+1);
        }
        [Test]
        public void AddAndRemoveApproachesKeepOtherIdsAndPreserveExternalRoadsAndUndo()
        {
            var map=Create(out var junction);map=Attach(map,junction,1,out var extension);var original=MapJson.Serialize(map);
            var added=JunctionEditing.AddApproach(map,junction,new JunctionApproach(90,distance:35));var four=added.Apply(map,3);var j=(Junction)four.Entities[junction.Id];
            Assert.That(j.Arms.Count,Is.EqualTo(4));Assert.That(j.Arms.Take(3),Is.EqualTo(junction.Arms));Assert.That(NetworkCompiler.Compile(four).ErrorCount,Is.Zero);
            var removed=JunctionEditing.RemoveApproach(four,j,1);var next=removed.Apply(four,4);Assert.That(next.Entities.ContainsKey(extension.Id),Is.True);Assert.That(next.Entities.ContainsKey(junction.Arms[1]),Is.False);Assert.That(next.Entities.Values.OfType<LaneConnection>(),Is.Empty);
            var history=new EditHistory(map);history.Execute("Add",added.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(original));history.Redo();Assert.That(NetworkCompiler.Compile(history.Document).ErrorCount,Is.Zero);
        }
        [TestCase(false,1)][TestCase(true,1)][TestCase(false,2)][TestCase(true,2)]
        public void ChangingConnectedApproachAdaptsTheNeighbourWithoutMovingItsFarEnd(bool width,int lanes)
        {
            var map=Create(out var junction);if(lanes==2){var wide=JunctionEditing.Rebuild(map,junction,junction.Settings.WithApproaches(junction.Settings.Approaches.Select(a=>a.With(incoming:2,outgoing:2))));map=wide.Apply(map,2);junction=wide.Junction;}
            map=Attach(map,junction,1,out var extension);var lane=extension.Lanes.First(l=>l.IsMotorLane);var rule=new SpeedLimit(EntityId.New(),extension.Id,lane.Id,40,new MeasuredValue(15,DataStatus.Imported,"measurement"));map=map.WithEntities(map.Entities.Values.Append(rule),3);
            var old=new RoadEndpointEditing.EndFrame(extension,RoadEnd.End);var a=junction.Settings.Approaches[1];var settings=junction.Settings.WithApproach(1,width?a.With(width:4):a.With(angle:8));
            var change=JunctionEditing.Rebuild(map,junction,settings);var next=change.Apply(map,4);var road=(Road)next.Entities[extension.Id];var far=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);
            Assert.That(Vector3d.Between(old.Point,far.Point).Length,Is.LessThan(1e-7));Assert.That(Vector3d.Dot(old.Tangent,far.Tangent),Is.EqualTo(1).Within(1e-7));
            Assert.That(next.Entities.Values.OfType<LaneConnection>().Select(c=>c.Id),Is.EquivalentTo(map.Entities.Values.OfType<LaneConnection>().Select(c=>c.Id)));
            Assert.That(((SpeedLimit)next.Entities[rule.Id]).MetresPerSecond,Is.SameAs(rule.MetresPerSecond));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            Assert.Throws<InvalidOperationException>(()=>change.Apply(map.WithEntities(map.Entities.Values,4),5));
        }
        [Test]
        public void DirectlyConnectedJunctionAdaptsItsApproachAndRetainsTheOtherArms()
        {
            var map=Create(out var a);var b=JunctionGenerator.Create(map,new WorldPoint(180,0,0),new JunctionSettings(radius:35));map=map.WithEntities(map.Entities.Values.Concat(b.Roads).Append(b.Junction),2);
            var ar=(Road)map.Entities[a.Arms[1]];var br=b.Roads[0];var own=new LaneEndpoint(ar.Id,ar.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Id,RoadEnd.End);var target=new LaneEndpoint(br.Id,br.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Id,RoadEnd.End);
            var dock=JunctionDocking.Move(map,a,own,default,target);var values=dock.Roads.Cast<MapEntity>().Append(dock.Junction).ToDictionary(e=>e.Id);map=map.WithEntities(map.Entities.Values.Where(e=>!values.ContainsKey(e.Id)).Concat(values.Values),3);
            var links=new RoadPorts(map.Entities.Values.OfType<Road>(),junctions:map.Entities.Values.OfType<Junction>()).Connections(Array.Empty<LaneConnection>(),a.Arms.ToHashSet());map=map.WithEntities(map.Entities.Values.Concat(links),4);a=(Junction)map.Entities[a.Id];
            var change=JunctionEditing.Rebuild(map,a,a.Settings.WithApproach(1,a.Settings.Approaches[1].With(angle:5)));var next=change.Apply(map,5);var moved=(Junction)next.Entities[b.Junction.Id];
            Assert.That(moved.Centre,Is.EqualTo(b.Junction.Centre));foreach(int i in new[]{1,2})Assert.That(((Road)next.Entities[moved.Arms[i]]).Alignment.Segments[0].End,Is.EqualTo(b.Roads[i].Alignment.Segments[0].End));
            Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void CustomCornerAndMovementControlPointRemainThroughRegenerationAndPersistence()
        {
            var map=Create(out var junction);var roads=junction.Arms.ToDictionary(id=>id,id=>(Road)map.Entities[id]);var corner=JunctionGeometry.Build(junction,roads).Corners.First();
            var plan=JunctionEditing.SetCorner(map,junction,corner.FromArm,corner.ToArm,new Point2d(0,0.2));map=plan.Apply(map,2);junction=(Junction)map.Entities[junction.Id];
            var move=junction.Movements.First(m=>m.Turn==JunctionTurn.Straight);plan=JunctionEditing.InsertPathKnot(map,junction,move.Id);map=plan.Apply(map,3);junction=(Junction)map.Entities[junction.Id];
            var point=junction.Movements.Single(m=>m.Id==move.Id).Path.Segments[0].End;plan=JunctionEditing.MovePathControl(map,junction,move.Id,0,ControlKind.End,new WorldPoint(point.X,point.Y,point.Z+0.3));map=plan.Apply(map,4);junction=(Junction)map.Entities[junction.Id];
            Assert.That(junction.Movements.Single(m=>m.Id==move.Id).ManualPath,Is.True);Assert.That(junction.Movements.Single(m=>m.Id==move.Id).Path.Segments.Count,Is.EqualTo(2));
            var changed=JunctionEditing.Rebuild(map,junction,junction.Settings.WithGlobal(yaw:10));var next=changed.Apply(map,5);var j=(Junction)next.Entities[junction.Id];Assert.That(j.Corners.Count,Is.EqualTo(1));Assert.That(j.Movements.Single(m=>m.Id==move.Id).ManualPath,Is.True);
            string json=MapJson.Serialize(next);Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(json)).ErrorCount,Is.Zero);
            var reset=JunctionEditing.SetPath(next,j,move.Id,null,true);Assert.That(reset.Junction.Movements.Single(m=>m.Id==move.Id).ManualPath,Is.False);Assert.That(reset.Junction.Movements.Single(m=>m.Id==move.Id).Path.Segments.Count,Is.EqualTo(1));
        }
        [Test]
        public void ExplicitLanePairOutsideAutomaticChoiceStaysAuthoredAndCanBeBlocked()
        {
            var map=Create(out var junction);var settings=junction.Settings.WithApproaches(junction.Settings.Approaches.Select(a=>a.With(incoming:2,outgoing:2)));var widened=JunctionEditing.Rebuild(map,junction,settings);map=widened.Apply(map,2);junction=(Junction)map.Entities[junction.Id];
            var from=((Road)map.Entities[junction.Arms[0]]).Lanes.Last(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);var to=((Road)map.Entities[junction.Arms[2]]).Lanes.Last(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);
            var plan=JunctionEditing.AddMovement(map,junction,from.Id,to.Id);map=plan.Apply(map,3);junction=(Junction)map.Entities[junction.Id];var movement=junction.Movements.Single(m=>m.From.LaneId==from.Id&&m.To.LaneId==to.Id);Assert.That(movement.ManualConnection,Is.True);
            var disabled=JunctionGenerator.SetMovement(map,junction,movement.Id,false);map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=junction.Id&&!junction.Arms.Contains(e.Id)).Concat(disabled.Roads).Append(disabled.Junction),4);junction=disabled.Junction;
            plan=JunctionEditing.Rebuild(map,junction,junction.Settings.WithGlobal(yaw:5));Assert.That(plan.Junction.Movements.Single(m=>m.Id==movement.Id).Enabled,Is.False);Assert.That(plan.Junction.Movements.Single(m=>m.Id==movement.Id).ManualConnection,Is.True);
        }
        [Test]
        public void NonUniformFiveApproachesCanBeEditedWithoutChangingTheirIdentities()
        {
            var map=Create(out var junction,5);var a=junction.Settings.Approaches[3].With(angle:junction.Settings.Approaches[3].AngleDegrees+3,width:3.2);var plan=JunctionEditing.Rebuild(map,junction,junction.Settings.WithApproach(3,a));
            Assert.That(plan.Junction.Arms,Is.EqualTo(junction.Arms));Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).ErrorCount,Is.Zero);
        }
        [Test]
        public void FifthApproachCanBeAddedToARegularFourWayJunction()
        {
            var map=Create(out var junction,4);var plan=JunctionEditing.AddApproach(map,junction,new JunctionApproach(45,distance:45));
            Assert.That(plan.Junction.Arms.Count,Is.EqualTo(5));Assert.That(plan.Junction.Arms.Take(4),Is.EqualTo(junction.Arms));Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).ErrorCount,Is.Zero);
        }
        [Test]
        public void AssistedFifthApproachPreservesExistingArmLayoutAndHistory()
        {
            var map=MapDocument.Create("Compact default");var initial=JunctionGenerator.Create(map,default,new JunctionSettings());Assert.That(initial.Valid,Is.True,initial.Error);
            map=map.WithEntities(initial.Roads.Cast<MapEntity>().Append(initial.Junction),1);
            var four=JunctionEditing.AddApproach(map,initial.Junction,new JunctionApproach(90,distance:35));map=four.Apply(map,2);var junction=four.Junction;
            Assert.That(JunctionEditing.AddApproach(map,junction,new JunctionApproach(45,distance:35)).Junction.Arms.Count,Is.EqualTo(5));
            string before=MapJson.Serialize(map);var plan=JunctionEditing.AddApproach(map,junction,new JunctionApproach(45,distance:35),true);var next=plan.Apply(map,3);
            Assert.That(plan.Junction.Arms.Count,Is.EqualTo(5));Assert.That(plan.Junction.Arms.Take(4),Is.EqualTo(junction.Arms));
            Assert.That(plan.Junction.Settings.Approaches.Take(4).Select(a=>a.AngleDegrees),Is.EqualTo(junction.Settings.Approaches.Select(a=>a.AngleDegrees)));
            Assert.That(plan.Junction.Settings.Approaches.Take(4).Select((a,i)=>a.Distance>=junction.Settings.Approaches[i].Distance).All(v=>v),Is.True);Assert.That(MapJson.Serialize(map),Is.EqualTo(before));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var history=new EditHistory(map);history.Execute("Expand",plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);
            history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(before));history.Redo();Assert.That(NetworkCompiler.Compile(history.Document).ErrorCount,Is.Zero);
            var geometry=plan.Geometries[plan.Junction.Id];Assert.That(geometry.Paths.Keys,Is.EquivalentTo(plan.Junction.Movements.Select(m=>m.Id)));
        }
        [Test]
        public void V6MigrationPreservesMovementPathsAndAddsEmptyAuthoringOverrides()
        {
            var text=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v6.json"));var map=MapJson.Deserialize(text);var j=map.Entities.Values.OfType<Junction>().Single();
            Assert.That(j.Corners,Is.Empty);Assert.That(j.Movements.All(m=>!m.ManualPath&&!m.ManualConnection),Is.True);
            foreach(var movement in j.Movements)Assert.That(text,Does.Contain(movement.Id.ToString()));
            string json=MapJson.Serialize(map);Assert.That(json,Does.Contain("\"schemaVersion\":"+MapJson.CurrentSchemaVersion));Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
        }
        [Test]
        public void ConflictingConstraintsAndInvalidControlMovesLeaveTheMapUnchanged()
        {
            var map=Create(out var junction);string before=MapJson.Serialize(map);var move=junction.Movements.First();
            Assert.Throws<ArgumentException>(()=>JunctionEditing.MovePathControl(map,junction,move.Id,0,ControlKind.Start,default));
            Assert.Throws<ArgumentException>(()=>JunctionEditing.Rebuild(map,junction,junction.Settings.WithApproach(2,junction.Settings.Approaches[2].With(angle:1))));
            Assert.That(MapJson.Serialize(map),Is.EqualTo(before));
        }
    }
}
