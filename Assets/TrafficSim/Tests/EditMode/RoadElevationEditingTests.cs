using System.Linq;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class RoadElevationEditingTests
    {
        private static WorldPoint P(double x, double z = 0, double y = 0) => new WorldPoint(x, y, z);
        private static Road Line(WorldPoint a, WorldPoint b, double width = 3.5) => RoadAuthoring.Segment(EntityId.New(), "Height test",
            AlignmentSegment.Line(P(a.X, a.Z), P(b.X, b.Z)), RoadAuthoring.TwoWayLanes(width), a.Y, b.Y);
        private static double Height(Road road, double parameter) => AlignmentTable.Build(road.Alignment, road.Elevation).PointAt(parameter).Y;
        private static string Content(MapDocument map) => MapJson.Serialize(map.WithEntities(map.Entities.Values, 0));

        [Test]
        public void RaisingMiddleRoadLevelsItAndCreatesTwoConnectedApproachesAsOneUndoStep()
        {
            var a = Line(P(-100), P(0)); var b = Line(P(0), P(100)); var c = Line(P(100), P(200));
            var bridge = Line(P(0, y: 8), P(100, y: 8));
            var map = new MapDocument(EntityId.New(), "A B C", new MapCoordinates(), new[] { a, b, c, bridge });
            var updates = RoadElevationEditing.SetLevel(map, b, 8).ToDictionary(r => r.Id);
            Assert.That(updates.Keys, Is.EquivalentTo(new[] { a.Id, b.Id, c.Id }));
            Assert.That(Height(updates[b.Id], 0), Is.EqualTo(8)); Assert.That(Height(updates[b.Id], 1), Is.EqualTo(8));
            Assert.That(Height(updates[a.Id], 0), Is.EqualTo(0)); Assert.That(Height(updates[a.Id], 1), Is.EqualTo(8));
            Assert.That(Height(updates[c.Id], 0), Is.EqualTo(8)); Assert.That(Height(updates[c.Id], 1), Is.EqualTo(0));
            Assert.That(updates[b.Id].Lanes[0].Id, Is.EqualTo(b.Lanes[0].Id));
            foreach (var road in updates.Values) Assert.DoesNotThrow(() => RoadGeometry.Build(road));
            var history = new EditHistory(map);
            history.Execute("Raise connected road", updates.Values.Select(EntityEdit.Update), 0);
            string raised = Content(history.Document);
            Assert.That(history.Document.Entities[bridge.Id], Is.SameAs(bridge));
            Assert.That(Content(MapJson.Deserialize(MapJson.Serialize(history.Document))), Is.EqualTo(raised));
            history.Undo(); Assert.That(Content(history.Document), Is.EqualTo(Content(map)));
            history.Redo(); Assert.That(Content(history.Document), Is.EqualTo(raised));
        }
        [Test]
        public void UnchangedInteriorKnotsKeepTheirAttachedBranchesAtTheirOriginalLevel()
        {
            var a = Line(P(-100), P(0)); a = RoadAuthoring.InsertAnchor(a, 0.5);
            var b = Line(P(0), P(100)); var branch = Line(P(-50), P(-50, 100));
            var map = new MapDocument(EntityId.New(), "Branch", new MapCoordinates(), new[] { a, b, branch });
            var updates = RoadElevationEditing.SetLevel(map, b, 8).ToDictionary(r => r.Id);
            Assert.That(updates.ContainsKey(branch.Id), Is.False);
            Assert.That(Height(updates[a.Id], 1), Is.EqualTo(0));
            Assert.That(Height(updates[a.Id], 2), Is.EqualTo(8));
            Assert.That(Height(branch, 0), Is.EqualTo(0));
        }
        [Test]
        public void LanePortConnectionsStayJoinedEvenWhenRoadAxesAreOffset()
        {
            var a = Line(P(-100), P(0), 3.5); var b = Line(P(0, 0.5), P(100, 0.5), 4.5);
            var map = new MapDocument(EntityId.New(), "Port connection", new MapCoordinates(), new[] { a, b });
            var updates = RoadElevationEditing.SetLevel(map, b, 8).ToDictionary(r => r.Id);
            Assert.That(updates.Count, Is.EqualTo(2));
            Assert.That(Height(updates[a.Id], 1), Is.EqualTo(8));
            Assert.That(Height(updates[b.Id], 0), Is.EqualTo(8));
            Assert.That(updates[a.Id].Lanes.Sum(l => l.WidthMetres.Value.Value), Is.EqualTo(7));
            Assert.That(updates[b.Id].Lanes.Sum(l => l.WidthMetres.Value.Value), Is.EqualTo(9));
        }
        [Test]
        public void LevelEditFlattensLegacyAxisHeightsToTheRequestedAbsoluteLevel()
        {
            var b = new Road(EntityId.New(), "Legacy", new ReferenceAlignment(new[] { AlignmentSegment.Line(P(0, y: 2), P(100, y: 3)) }),
                RoadAuthoring.TwoWayLanes(3.5), ElevationProfile.Constant(4));
            var a = Line(P(-100), P(0, y: 6)); var c = Line(P(100, y: 7), P(200));
            var map = new MapDocument(EntityId.New(), "Legacy heights", new MapCoordinates(), new[] { a, b, c });
            var updates = RoadElevationEditing.SetLevel(map, b, 8).ToDictionary(r => r.Id);
            Assert.That(Height(updates[b.Id], 0), Is.EqualTo(8)); Assert.That(Height(updates[b.Id], 0.5), Is.EqualTo(8)); Assert.That(Height(updates[b.Id], 1), Is.EqualTo(8));
            Assert.That(Height(updates[a.Id], 1), Is.EqualTo(8)); Assert.That(Height(updates[c.Id], 0), Is.EqualTo(8));
        }
    }
}
