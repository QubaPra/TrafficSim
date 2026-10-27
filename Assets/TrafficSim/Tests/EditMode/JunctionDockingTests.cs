using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Commands;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class JunctionDockingTests
    {
        private static JunctionProposal Create(MapDocument map,double x,double z=0,double yaw=0,int lanes=1)=>JunctionGenerator.Create(map,new WorldPoint(x,0,z),new JunctionSettings(yawDegrees:yaw,lanesPerDirection:lanes));
        private static MapDocument Add(MapDocument map,JunctionProposal plan)
        {
            Assert.That(plan.Valid,Is.True,plan.Error);var changes=plan.Roads.Cast<MapEntity>().Append(plan.Junction).ToArray();
            return map.WithEntities(map.Entities.Values.Where(e=>!changes.Any(c=>c.Id==e.Id)).Concat(changes),map.Revision+1);
        }
        private static MapDocument Connect(MapDocument map,JunctionProposal plan)
        {
            var changed=Add(map,plan);var affected=plan.Junction.Arms.ToHashSet();var old=map.Entities.Values.OfType<LaneConnection>().ToArray();
            var links=new RoadPorts(changed.Entities.Values.OfType<Road>(),preferred:old,junctions:changed.Entities.Values.OfType<Junction>()).Connections(old,affected).ToArray();
            return changed.WithEntities(changed.Entities.Values.Where(e=>!(e is LaneConnection c)||!affected.Contains(c.From.RoadId)&&!affected.Contains(c.To.RoadId)).Concat(links),changed.Revision+1);
        }
        private static LaneEndpoint Socket(MapDocument map,Junction junction,int arm,LaneDirection direction)
        {var road=(Road)map.Entities[junction.Arms[arm]];var lanes=road.Lanes.Where(l=>l.IsMotorLane&&l.Direction==direction).ToArray();return new LaneEndpoint(road.Id,(direction==LaneDirection.AgainstAlignment?lanes.Last():lanes.First()).Id,RoadEnd.End);}
        [TestCase(1)][TestCase(2)]
        public void AlignedJunctionsConnectWithoutAnIntermediateRoadAndKeepAllMovements(int lanes)
        {
            var map=MapDocument.Create("Dock");var a=Create(map,0,lanes:lanes);map=Add(map,a);var b=Create(map,130,lanes:lanes);map=Add(map,b);
            var own=Socket(map,a.Junction,1,LaneDirection.AlongAlignment);var target=Socket(map,b.Junction,0,LaneDirection.AgainstAlignment);
            var plan=JunctionDocking.Move(map,a.Junction,own,default,target);var result=Connect(map,plan);
            Assert.That(result.Entities.Values.OfType<Road>().Count(),Is.EqualTo(6));Assert.That(result.Entities.Values.OfType<LaneConnection>().Count(),Is.EqualTo(lanes*2));
            double expected=b.Junction.Centre.X-a.Junction.Centre.X-a.Junction.Settings.Approaches[1].Distance-b.Junction.Settings.Approaches[0].Distance-b.Junction.Settings.Approaches[0].Length;
            Assert.That(plan.Junction.Centre,Is.EqualTo(a.Junction.Centre));Assert.That(plan.Junction.Settings.Approaches[1].Length,Is.EqualTo(expected).Within(1e-7));
            foreach(var movement in plan.Junction.Movements)Assert.That(movement.Path,Is.SameAs(a.Junction.Movements.Single(m=>m.Id==movement.Id).Path));
            var compiled=NetworkCompiler.Compile(result);Assert.That(compiled.ErrorCount,Is.Zero);Assert.That(compiled.Snapshot.CanReach(own.LaneId,target.LaneId),Is.True);
            string json=MapJson.Serialize(result);Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(json)).Snapshot.Fingerprint,Is.EqualTo(compiled.Snapshot.Fingerprint));
        }
        [Test]
        public void AFreeJunctionCanRotateAsOneObjectOntoAnotherJunction()
        {
            var map=MapDocument.Create("Rotate");var a=Create(map,-180,80,yaw:30);map=Add(map,a);var b=Create(map,100);map=Add(map,b);
            var own=Socket(map,a.Junction,1,LaneDirection.AlongAlignment);var target=Socket(map,b.Junction,0,LaneDirection.AgainstAlignment);
            var plan=JunctionDocking.Move(map,a.Junction,own,default,target);var result=Connect(map,plan);
            Assert.That(plan.Junction.Settings.YawDegrees,Is.EqualTo(0).Within(1e-7));Assert.That(plan.Junction.Id,Is.EqualTo(a.Junction.Id));Assert.That(plan.Junction.Arms,Is.EqualTo(a.Junction.Arms));
            Assert.That(result.Entities.Values.OfType<LaneConnection>().Count(),Is.EqualTo(2));Assert.That(NetworkCompiler.Compile(result).ErrorCount,Is.Zero);
        }
        [Test]
        public void ResizingAnotherFreeApproachDoesNotBreakAnAlreadyConnectedApproach()
        {
            var map=MapDocument.Create("Three");var a=Create(map,0);map=Add(map,a);var left=Create(map,-130);map=Add(map,left);var right=Create(map,130);map=Add(map,right);
            var own=Socket(map,a.Junction,0,LaneDirection.AlongAlignment);var target=Socket(map,left.Junction,1,LaneDirection.AgainstAlignment);
            map=Connect(map,JunctionDocking.Move(map,a.Junction,own,default,target));var centre=(Junction)map.Entities[a.Junction.Id];
            var previous=map.Entities.Values.OfType<LaneConnection>().Select(c=>c.Id).ToArray();
            var plan=JunctionDocking.Move(map,centre,Socket(map,centre,1,LaneDirection.AlongAlignment),default,Socket(map,right.Junction,0,LaneDirection.AgainstAlignment));
            var result=Connect(map,plan);Assert.That(result.Entities.Values.OfType<LaneConnection>().Count(),Is.EqualTo(4));
            Assert.That(previous.All(id=>result.Entities.ContainsKey(id)),Is.True);Assert.That(NetworkCompiler.Compile(result).ErrorCount,Is.Zero);
            var history=new EditHistory(map);var changed=result.Entities.Values.Where(e=>!map.Entities.TryGetValue(e.Id,out var old)||!ReferenceEquals(old,e)).Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e));
            history.Execute("Dock free approach",changed,map.Revision);history.Undo();Assert.That(history.Document.Entities.Values.OfType<LaneConnection>().Count(),Is.EqualTo(2));history.Redo();Assert.That(NetworkCompiler.Compile(history.Document).ErrorCount,Is.Zero);
        }
        [Test]
        public void WrongDirectionsOccupiedSourceAndSelfConnectionsAreRejectedWithoutChangingTheMap()
        {
            var map=MapDocument.Create("Reject");var a=Create(map,0);map=Add(map,a);var b=Create(map,130);map=Add(map,b);var own=Socket(map,a.Junction,1,LaneDirection.AlongAlignment);
            Assert.Throws<ArgumentException>(()=>JunctionDocking.Move(map,a.Junction,own,default,Socket(map,b.Junction,0,LaneDirection.AlongAlignment)));
            Assert.Throws<ArgumentException>(()=>JunctionDocking.Move(map,a.Junction,own,default,Socket(map,a.Junction,0,LaneDirection.AgainstAlignment)));
            var connected=Connect(map,JunctionDocking.Move(map,a.Junction,own,default,Socket(map,b.Junction,0,LaneDirection.AgainstAlignment)));var updated=(Junction)connected.Entities[a.Junction.Id];
            string before=MapJson.Serialize(connected);Assert.Throws<ArgumentException>(()=>JunctionDocking.Move(connected,updated,own,new WorldPoint(300,0,0)));
            Assert.That(MapJson.Serialize(connected),Is.EqualTo(before));
        }
    }
}
