using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class RoadAuthoringTests
    {
        private static WorldPoint P(double x, double z, double y = 0) => new WorldPoint(x, y, z);
        private static Road Line(WorldPoint a, WorldPoint b) => RoadAuthoring.Segment(EntityId.New(), "Test",
            AlignmentSegment.Line(P(a.X, a.Z), P(b.X, b.Z)), RoadAuthoring.TwoWayLanes(3.5), a.Y, b.Y);

        [Test]
        public void ClickedCurvePointsInterpolateBothTurnDirectionsAndPreserveExistingIds()
        {
            var first = RoadAuthoring.CurveThrough(new[] { P(0, 0), P(100, 0) }, Array.Empty<Road>(), EntityId.New(), RoadAuthoring.TwoWayLanes(3.5));
            var lanes = RoadAuthoring.TwoWayLanes(4);
            var left = RoadAuthoring.CurveThrough(new[] { P(0, 0), P(100, 0), P(180, 80) }, first, EntityId.New(), lanes);
            var right = RoadAuthoring.CurveThrough(new[] { P(0, 0), P(100, 0), P(180, -80) }, first, EntityId.New(), lanes);
            Assert.That(left.Length, Is.EqualTo(2));
            Assert.That(left[0].Id, Is.EqualTo(first[0].Id));
            Assert.That(left[0].Lanes[0].Id, Is.EqualTo(first[0].Lanes[0].Id));
            Assert.That(left[1].Lanes[0].Id, Is.EqualTo(lanes[0].Id));
            Assert.That(left[0].Alignment.Segments[0].End, Is.EqualTo(P(100, 0)));
            Assert.That(left[1].Alignment.Segments[0].End, Is.EqualTo(P(180, 80)));
            for (int i = 0; i < 2; i++)
            {
                var l = left[i].Alignment.Segments[0]; var r = right[i].Alignment.Segments[0];
                for (int j = 0; j <= 10; j++)
                    Assert.That(CurveMath.Evaluate(l, j / 10.0).Z, Is.EqualTo(-CurveMath.Evaluate(r, j / 10.0).Z).Within(1e-8));
                Assert.DoesNotThrow(() => RoadGeometry.Build(left[i]));
                Assert.DoesNotThrow(() => RoadGeometry.Build(right[i]));
            }
            var incoming = CurveMath.Derivative(left[0].Alignment.Segments[0], 1).Normalized;
            var outgoing = CurveMath.Derivative(left[1].Alignment.Segments[0], 0).Normalized;
            Assert.That(Vector3d.Dot(incoming, outgoing), Is.EqualTo(1).Within(1e-10));
        }

        [Test]
        public void ReturningToFirstPointClosesCurveWithoutCollapsingJointTangents()
        {
            var points = new[] { P(0, 0), P(150, 0), P(75, 140), P(0, 0) };
            var previous = RoadAuthoring.CurveThrough(points.Take(3).ToArray(), new[] { Line(points[0], points[1]) }, EntityId.New(), RoadAuthoring.TwoWayLanes(3.5));
            var closed = RoadAuthoring.CurveThrough(points, previous, EntityId.New(), RoadAuthoring.TwoWayLanes(3.5));
            Assert.That(closed[2].Alignment.Segments[0].End, Is.EqualTo(closed[0].Alignment.Segments[0].Start));
            var a = CurveMath.Derivative(closed[2].Alignment.Segments[0], 1).Normalized;
            var b = CurveMath.Derivative(closed[0].Alignment.Segments[0], 0).Normalized;
            Assert.That(Vector3d.Dot(a, b), Is.EqualTo(1).Within(1e-10));
            foreach (var road in closed) Assert.DoesNotThrow(() => RoadGeometry.Build(road));
        }

        [Test]
        public void ParameterEditChangesExistingWidthAndEndHeightPreservingIdentityAndUndo()
        {
            var original = Line(P(0, 0), P(120, 0));
            var map = new MapDocument(EntityId.New(), "Parameters", new MapCoordinates(), new[] { original });
            var changed = RoadAuthoring.WithParameters(original, 4.5, 8);
            Assert.That(changed.Lanes.Sum(l => l.WidthMetres.Value.Value), Is.EqualTo(9));
            Assert.That(changed.Lanes[0].Id, Is.EqualTo(original.Lanes[0].Id));
            var geometry = RoadGeometry.Build(changed);
            Assert.That(geometry.Axis.PointAt(1).Y, Is.EqualTo(8).Within(1e-8));
            Assert.That(geometry.Axis.PointAt(0).Y, Is.EqualTo(0));
            Assert.That(geometry.Bounds.Max.Z - geometry.Bounds.Min.Z, Is.EqualTo(9).Within(1e-8));
            Assert.That(original.Lanes[0].WidthMetres.Value, Is.EqualTo(3.5));
            var history = new EditHistory(map);
            history.Execute("Parameters", new[] { EntityEdit.Update(changed) }, map.Revision);
            history.Undo(); Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values, 0)), Is.EqualTo(MapJson.Serialize(map)));
            history.Redo(); Assert.That(((Road)history.Document.Entities[changed.Id]).Elevation.HeightAt(120), Is.EqualTo(8));
        }

        [Test]
        public void SharedAnchorMovesEveryTouchingRoadAndInteriorKnotButLeavesBridgeUntouched()
        {
            var west = Line(P(-100, 0), P(0, 0));
            var east = Line(P(0, 0), P(100, 0));
            var northSouth = Line(P(0, -100), P(0, 100));
            northSouth = RoadAuthoring.InsertAnchor(northSouth, 0.5);
            var bridge = Line(P(0, 0, 8), P(100, 0, 8));
            var map = new MapDocument(EntityId.New(), "Shared", new MapCoordinates(), new[] { west, east, northSouth, bridge });
            var updates = RoadAuthoring.MoveSharedAnchor(map, west, 0, ControlKind.End, P(20, 10));
            Assert.That(updates.Select(r => r.Id), Is.EquivalentTo(new[] { west.Id, east.Id, northSouth.Id }));
            Assert.That(updates.First(r => r.Id == west.Id).Alignment.Segments[0].End, Is.EqualTo(P(20, 10)));
            Assert.That(updates.First(r => r.Id == east.Id).Alignment.Segments[0].Start, Is.EqualTo(P(20, 10)));
            var middle = updates.First(r => r.Id == northSouth.Id);
            Assert.That(middle.Alignment.Segments[0].End, Is.EqualTo(P(20, 10)));
            Assert.That(middle.Alignment.Segments[1].Start, Is.EqualTo(P(20, 10)));
            foreach (var road in updates) Assert.DoesNotThrow(() => RoadGeometry.Build(road));
            var history = new EditHistory(map);
            history.Execute("Shared move", updates.Select(EntityEdit.Update), 0);
            Assert.That(history.Document.Entities[bridge.Id], Is.SameAs(bridge));
            history.Undo();
            Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values, 0)), Is.EqualTo(MapJson.Serialize(map)));
            history.Redo(); Assert.That(((Road)history.Document.Entities[west.Id]).Alignment.Segments[0].End, Is.EqualTo(P(20, 10)));
        }

        [Test]
        public void InteriorAttachmentPreservesTheCurveBeforeMovingItsNewAnchor()
        {
            var segment = AlignmentSegment.Bezier(P(0, 0), P(40, 50), P(80, -50), P(120, 0));
            var road = new Road(EntityId.New(), "Attach", new ReferenceAlignment(new[] { segment }), RoadAuthoring.TwoWayLanes(3.5));
            var inserted = RoadAuthoring.InsertAnchor(road, 0.4);
            Assert.That(inserted.Id, Is.EqualTo(road.Id));
            Assert.That(inserted.Alignment.Segments.Count, Is.EqualTo(2));
            for (int i = 0; i <= 20; i++)
            {
                double t = i / 20.0;
                var actual = t <= 0.4 ? CurveMath.Evaluate(inserted.Alignment.Segments[0], t / 0.4) : CurveMath.Evaluate(inserted.Alignment.Segments[1], (t - 0.4) / 0.6);
                Assert.That(Vector3d.Between(actual, CurveMath.Evaluate(segment, t)).Length, Is.LessThan(1e-8));
            }
            Assert.That(RoadAuthoring.InsertAnchor(inserted, 1), Is.SameAs(inserted));
        }
    }
}
