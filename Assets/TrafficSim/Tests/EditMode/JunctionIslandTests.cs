using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;
using TrafficSim.Commands;

namespace TrafficSim.Tests
{
    public sealed class JunctionIslandTests
    {
        private static MapDocument Create(out Junction junction,double radius=35,double length=JunctionApproach.SocketLength)
        {
            var map=MapDocument.Create("Islands");var p=JunctionGenerator.Create(map,default,new JunctionSettings(radius:radius,approachLength:length));Assert.That(p.Valid,Is.True,p.Error);junction=p.Junction;return map.WithEntities(p.Roads.Cast<MapEntity>().Append(junction),1);
        }
        private static JunctionIsland Rectangle(JunctionIslandKind kind,double x=0,double z=0,double width=4,double length=5)=>new JunctionIsland(EntityId.New(),kind,new[]{new Point2d(x-width/2,z-length/2),new Point2d(x+width/2,z-length/2),new Point2d(x+width/2,z+length/2),new Point2d(x-width/2,z+length/2)});
        private static double Area(JunctionSurface surface)
        {
            double area=0;for(int i=0;i<surface.Triangles.Count;i+=3){var a=surface.Vertices[surface.Triangles[i]];var b=surface.Vertices[surface.Triangles[i+1]];var c=surface.Vertices[surface.Triangles[i+2]];area+=Vector3d.Cross(Vector3d.Between(a,b),Vector3d.Between(a,c)).Length/2;}return area;
        }
        [TestCase(JunctionIslandKind.Raised)][TestCase(JunctionIslandKind.Painted)]
        public void PhysicalOrPaintedIslandCutsTheCarriagewayAndDisablesUnsafeMovements(JunctionIslandKind kind)
        {
            var map=Create(out var j);var roads=j.Arms.ToDictionary(id=>id,id=>(Road)map.Entities[id]);double before=Area(JunctionGeometry.Build(j,roads).Surfaces.Single(s=>s.Kind==JunctionSurfaceKind.Carriageway));
            var island=Rectangle(kind);var plan=JunctionEditing.SetIsland(map,j,island);var next=plan.Apply(map,2);var geometry=plan.Geometries[j.Id];
            Assert.That(before-Area(geometry.Surfaces.Single(s=>s.Kind==JunctionSurfaceKind.Carriageway)),Is.EqualTo(20).Within(0.01));Assert.That(plan.Junction.Movements.Count(m=>!m.Enabled),Is.GreaterThan(0));
            Assert.That(plan.Junction.Movements.Select(m=>m.Id),Is.EquivalentTo(j.Movements.Select(m=>m.Id)));Assert.That(plan.Summary,Does.Contain("zablokowała"));
            foreach(var movement in plan.Junction.Movements.Where(m=>m.Enabled))Assert.That(geometry.IslandAccess(plan.Junction,movement),Is.Not.EqualTo(VehicleAccess.None));
            var compiled=NetworkCompiler.Compile(next);Assert.That(compiled.ErrorCount,Is.Zero,compiled.Summary);foreach(var blocked in plan.Junction.Movements.Where(m=>!m.Enabled))Assert.That(compiled.Snapshot.Edges.Any(e=>e.Source==blocked.Id&&e.Kind==NetworkEdgeKind.Junction),Is.False);
            Assert.That(compiled.Snapshot.JunctionIslands.Single().Id,Is.EqualTo(island.Id));Assert.That(compiled.Snapshot.JunctionIslands.Single().Kind,Is.EqualTo(kind));
            var removed=JunctionEditing.SetIsland(next,plan.Junction,null,island.Id);Assert.That(removed.Junction.Islands,Is.Empty);Assert.That(removed.Junction.Movements.Count(m=>!m.Enabled),Is.EqualTo(plan.Junction.Movements.Count(m=>!m.Enabled)));
        }
        [Test]
        public void TraversableIslandRestrictsTheCompiledEdgeToAllowedVehicleClasses()
        {
            var map=Create(out var j);var plan=JunctionEditing.SetIsland(map,j,Rectangle(JunctionIslandKind.Traversable));var next=plan.Apply(map,2);var geometry=plan.Geometries[j.Id];var affected=plan.Junction.Movements.Where(m=>geometry.MovementAccess[m.Id]==VehicleAccess.Emergency).ToArray();Assert.That(affected,Is.Not.Empty);
            var result=NetworkCompiler.Compile(next);Assert.That(result.ErrorCount,Is.Zero,result.Summary);foreach(var move in affected){Assert.That(move.Enabled,Is.True);Assert.That(result.Snapshot.Edges.Single(e=>e.Kind==NetworkEdgeKind.Junction&&e.Source==move.Id).Access,Is.EqualTo(VehicleAccess.Emergency));}
            Assert.That(geometry.Surfaces.Single(s=>s.Kind==JunctionSurfaceKind.TraversableIsland).Vertices.All(p=>Math.Abs(p.Y-0.15)<1e-9),Is.True);
            var changed=JunctionEditing.SetIsland(next,plan.Junction,plan.Junction.Islands.Single().With(height:0.25));Assert.That(NetworkCompiler.Compile(changed.Apply(next,3)).Snapshot.Fingerprint,Is.Not.EqualTo(result.Snapshot.Fingerprint));
        }
        [Test]
        public void FootprintCollidesEvenWhenTheCentreLineClearsTheIsland()
        {
            var map=Create(out var j);var move=j.Movements.First(m=>m.Turn==JunctionTurn.Straight);double z=move.Path.Segments[0].Start.Z;
            var island=Rectangle(JunctionIslandKind.Raised,z:z+0.8,width:1,length:0.2);var plan=JunctionEditing.SetIsland(map,j,island);
            Assert.That(plan.Junction.Movements.Single(m=>m.Id==move.Id).Enabled,Is.False,"The centre line misses this island, but a 1.8 m vehicle does not.");
            Assert.That(island.Contour.All(p=>p.Y>z),Is.True);
        }
        [Test]
        public void IslandEditIsAtomicAndReversibleAndKeepsManualCurveGeometry()
        {
            var map=Create(out var j);var move=j.Movements.First(m=>m.Turn==JunctionTurn.Straight);var manual=JunctionEditing.InsertPathKnot(map,j,move.Id);map=manual.Apply(map,2);j=manual.Junction;var curve=j.Movements.Single(m=>m.Id==move.Id).Path;string before=MapJson.Serialize(map);
            var plan=JunctionEditing.SetIsland(map,j,Rectangle(JunctionIslandKind.Raised));var authored=plan.Junction.Movements.Single(m=>m.Id==move.Id);Assert.That(authored.ManualPath,Is.True);Assert.That(authored.Path.Segments.Select(s=>s.Control1),Is.EqualTo(curve.Segments.Select(s=>s.Control1)));
            var history=new EditHistory(map);history.Execute("Island",plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(before));history.Redo();Assert.That(NetworkCompiler.Compile(history.Document).ErrorCount,Is.Zero);
            var current=(Junction)history.Document.Entities[j.Id];var rotated=JunctionEditing.Rebuild(history.Document,current,current.Settings.WithGlobal(yaw:15));Assert.That(rotated.Junction.Islands.Single().Id,Is.EqualTo(plan.Junction.Islands.Single().Id));
            string json=MapJson.Serialize(rotated.Apply(history.Document,4));Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(json)).ErrorCount,Is.Zero);
        }
        [Test]
        public void InvalidContoursOutsideAndOverlappingIslandsLeaveTheDocumentUnchanged()
        {
            var map=Create(out var j);string original=MapJson.Serialize(map);
            Assert.Throws<ArgumentException>(()=>new JunctionIsland(EntityId.New(),JunctionIslandKind.Raised,new[]{new Point2d(-2,-2),new Point2d(2,2),new Point2d(2,-2),new Point2d(-2,2)}));
            Assert.Throws<ArgumentException>(()=>JunctionEditing.SetIsland(map,j,Rectangle(JunctionIslandKind.Raised,x:200)));Assert.That(MapJson.Serialize(map),Is.EqualTo(original));
            var plan=JunctionEditing.SetIsland(map,j,Rectangle(JunctionIslandKind.Raised));var next=plan.Apply(map,2);string before=MapJson.Serialize(next);Assert.Throws<ArgumentException>(()=>JunctionEditing.SetIsland(next,plan.Junction,Rectangle(JunctionIslandKind.Painted,x:0.5)));Assert.That(MapJson.Serialize(next),Is.EqualTo(before));
        }
        [Test]
        public void CompactSocketsAllowShortExternalRoadsAndOlderMapsKeepTheirLengths()
        {
            var map=Create(out var j,radius:18);Assert.That(j.Settings.Approaches.All(a=>a.Length==JunctionApproach.SocketLength),Is.True);Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
            var profile=RoadProfiles.Create(0).Instantiate();Road Road(WorldPoint a,WorldPoint b){var p=profile.Instantiate();return p.Apply(RoadAuthoring.Segment(EntityId.New(),"Short",AlignmentSegment.Line(a,b),p.Lanes,0,0));}
            var horizontal=Road(new WorldPoint(-24,0,0),new WorldPoint(24,0,0));var empty=MapDocument.Create("Compact X").WithEntities(new[]{horizontal},1);var vertical=Road(new WorldPoint(0,0,-24),new WorldPoint(0,0,24));var plan=AutomaticJunctions.Propose(empty,new[]{vertical});Assert.That(plan,Is.Not.Null);Assert.That(NetworkCompiler.Compile(plan.Apply(empty,2)).ErrorCount,Is.Zero);
            var legacy=MapJson.Deserialize(File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v7.json")));var old=legacy.Entities.Values.OfType<Junction>().Single();Assert.That(old.Islands,Is.Empty);Assert.That(old.Settings.Approaches.Any(a=>a.Length>=10),Is.True);
            var compact=JunctionEditing.Rebuild(legacy,old,old.Settings.WithApproaches(old.Settings.Approaches.Select(a=>a.With(length:JunctionApproach.SocketLength))));Assert.That(compact.Junction.Arms,Is.EqualTo(old.Arms));Assert.That(NetworkCompiler.Compile(compact.Apply(legacy,legacy.Revision+1)).ErrorCount,Is.Zero);
        }
        [Test]
        public void ABlockedStraightMovementCanBeRoutedAroundTheCentralIsland()
        {
            var map=Create(out var j);var added=JunctionEditing.SetIsland(map,j,Rectangle(JunctionIslandKind.Raised));map=added.Apply(map,2);j=added.Junction;var movement=j.Movements.First(m=>m.Turn==JunctionTurn.Straight&&!m.Enabled);
            var plan=JunctionEditing.RouteAroundIslands(map,j,movement.Id);var routed=plan.Junction.Movements.Single(m=>m.Id==movement.Id);Assert.That(routed.Enabled&&routed.ManualPath,Is.True);Assert.That(routed.Path.Segments.Count,Is.EqualTo(2));
            Assert.That(plan.Geometries[j.Id].IslandAccess(plan.Junction,routed),Is.EqualTo(VehicleAccess.All));Assert.That(NetworkCompiler.Compile(plan.Apply(map,3)).Snapshot.CanReach(routed.From.LaneId,routed.To.LaneId),Is.True);
        }
        [Test]
        public void EnabledBlockedRouteIsRejectedUntilItsGeometryIsChanged()
        {
            var map=Create(out var j);var plan=JunctionEditing.SetIsland(map,j,Rectangle(JunctionIslandKind.Raised));var next=plan.Apply(map,2);var blocked=plan.Junction.Movements.First(m=>!m.Enabled);
            Assert.Throws<ArgumentException>(()=>JunctionGenerator.SetMovement(next,plan.Junction,blocked.Id,true));
            var island=plan.Junction.Islands.Single();var moved=JunctionEditing.MoveIslandVertex(next,plan.Junction,island.Id,0,new WorldPoint(island.Contour[0].X-0.5,0,island.Contour[0].Y));Assert.That(moved.Junction.Islands.Single().Contour.Count,Is.EqualTo(4));
        }
    }
}
