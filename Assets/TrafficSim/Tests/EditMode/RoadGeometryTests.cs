using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class RoadGeometryTests
    {
        private static WorldPoint P(double x, double z, double y = 0) => new WorldPoint(x, y, z);
        private static Road Road(AlignmentSegment segment, ElevationProfile elevation = null) => new Road(EntityId.New(), "Test", new ReferenceAlignment(new[] { segment }), new[]
        {
            new Lane(EntityId.New(), LaneDirection.AgainstAlignment, new MeasuredValue(3.5, DataStatus.Manual)),
            new Lane(EntityId.New(), LaneDirection.AlongAlignment, new MeasuredValue(3.5, DataStatus.Manual))
        }, elevation);

        [Test]
        public void StraightRampHasSeparateHorizontalAndSpatialLengthAndUpwardTriangles()
        {
            var road = Road(AlignmentSegment.Line(P(0, 0), P(100, 0)), new ElevationProfile(new[] { new ElevationKey(0, 0), new ElevationKey(100, 10) }));
            var geometry = Network.RoadGeometry.Build(road);
            Assert.That(geometry.Axis.Length, Is.EqualTo(100).Within(1e-10));
            Assert.That(geometry.Axis.SpatialLength, Is.EqualTo(Math.Sqrt(10100)).Within(1e-8));
            Assert.That(geometry.Axis.PointAt(0.5).Y, Is.EqualTo(5).Within(1e-10));
            Assert.That(geometry.Bounds.Min.Z, Is.EqualTo(-3.5).Within(1e-8));
            var triangles = geometry.SurfaceTriangles;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                var a = geometry.Vertices[triangles[i]].Position;
                var cross = Vector3d.Cross(Vector3d.Between(a, geometry.Vertices[triangles[i + 1]].Position), Vector3d.Between(a, geometry.Vertices[triangles[i + 2]].Position));
                Assert.That(cross.Y, Is.GreaterThan(0));
            }
            Assert.That(geometry.Vertices.All(v => v.Normal.Y > 0.9), Is.True);
            Assert.That(geometry.Vertices.Max(v => v.V), Is.EqualTo(100));
        }

        [Test]
        public void CurveLengthConvergesToAnalyticParabolaAndStationConversionIsInvertible()
        {
            var curve = new ReferenceAlignment(new[] { AlignmentSegment.Bezier(P(0, 0), P(1.0 / 3, 0), P(2.0 / 3, 1.0 / 3), P(1, 1)) });
            double exact = Math.Sqrt(5) / 2 + Math.Log(2 + Math.Sqrt(5)) / 4;
            var coarse = AlignmentTable.Build(curve);
            var fine = AlignmentTable.Build(curve, tolerance: new GeometryToleranceProfile(0.000001));
            Assert.That(Math.Abs(fine.Length - exact), Is.LessThan(Math.Abs(coarse.Length - exact)));
            Assert.That(fine.Length, Is.EqualTo(exact).Within(0.000005));
            foreach (double parameter in new[] { 0, 0.13, 0.5, 0.89, 1 })
                Assert.That(fine.ParameterAtStation(fine.StationAtParameter(parameter)), Is.EqualTo(parameter).Within(1e-10));
        }

        [Test]
        public void DeCasteljauSplitAndRestrictionPreserveOriginalCurve()
        {
            var s = AlignmentSegment.Bezier(P(-50, 0), P(-20, 60), P(20, -60), P(50, 0));
            var split = CurveMath.Split(s, 0.37); var restricted = CurveMath.Restrict(s, 0.2, 0.8);
            for (int i = 0; i <= 20; i++)
            {
                double t = i / 20.0;
                var actual = t <= 0.37 ? CurveMath.Evaluate(split.left, t / 0.37) : CurveMath.Evaluate(split.right, (t - 0.37) / 0.63);
                Assert.That(Vector3d.Between(CurveMath.Evaluate(s, t), actual).Length, Is.LessThan(1e-10));
                Assert.That(Vector3d.Between(CurveMath.Evaluate(s, 0.2 + t * 0.6), CurveMath.Evaluate(restricted, t)).Length, Is.LessThan(1e-10));
            }
        }

        [Test]
        public void NearestPointAndExactBoundsDoNotUseControlHullAsRoadShape()
        {
            var s = AlignmentSegment.Bezier(P(0, 0), P(30, 80), P(70, 80), P(100, 0));
            var table = AlignmentTable.Build(new ReferenceAlignment(new[] { s }));
            Assert.That(table.NearestParameter(P(50, 60)), Is.EqualTo(0.5).Within(0.0001));
            var bounds = CurveMath.Bounds(s);
            Assert.That(bounds.Max.Z, Is.EqualTo(60).Within(1e-10));
            Assert.That(bounds.Min.X, Is.EqualTo(0)); Assert.That(bounds.Max.X, Is.EqualTo(100));
        }

        [Test]
        public void MovingJoinedControlPreservesContinuityAndLeavesOriginalImmutable()
        {
            var initial = new ReferenceAlignment(new[] { AlignmentSegment.Bezier(P(-50, 0), P(-20, 30), P(20, -30), P(50, 0)) });
            var split = AlignmentEditing.Insert(initial, 0.5);
            var moved = AlignmentEditing.Move(split, 1, ControlKind.Control1, P(20, 20), TangentMode.Mirrored);
            var left = CurveMath.Derivative(moved.Segments[0], 1); var right = CurveMath.Derivative(moved.Segments[1], 0);
            Assert.That(Vector3d.Dot(left.Normalized, right.Normalized), Is.EqualTo(1).Within(1e-10));
            Assert.That(left.Length, Is.EqualTo(right.Length).Within(1e-10));
            Assert.That(initial.Segments.Count, Is.EqualTo(1));
            Assert.That(split.Segments[1].Control1.Equals(moved.Segments[1].Control1), Is.False);
            var removed = AlignmentEditing.RemoveJoin(moved, 1);
            Assert.That(removed.Segments.Count, Is.EqualTo(1));
        }

        [Test]
        public void InvalidCurvesAreBoundedAndReportErrorsInsteadOfProducingMeshes()
        {
            var tight = Road(AlignmentSegment.Bezier(P(0, 0), P(0, 1), P(1, 1), P(1, 0)));
            Assert.Throws<ArgumentException>(() => Network.RoadGeometry.Build(tight));
            var singular = new ReferenceAlignment(new[] { AlignmentSegment.Bezier(P(0, 0), P(0, 0), P(10, 0), P(20, 0)) });
            Assert.Throws<ArgumentException>(() => AlignmentTable.Build(singular));
            var longLine = new ReferenceAlignment(new[] { AlignmentSegment.Line(P(0, 0), P(100000, 0)) });
            Assert.Throws<ArgumentException>(() => AlignmentTable.Build(longLine, tolerance: new GeometryToleranceProfile(maxSamples: 16)));
            Assert.That(PolylineIntersections.HasSelfIntersection(new[] { P(-10, -10), P(10, 10), P(-10, 10), P(10, -10) }, false), Is.True);
            Assert.That(PolylineIntersections.HasSelfIntersection(new[] { P(-10, -10), P(10, 10), P(-10, 10, 10), P(10, -10, 10) }, false), Is.False);
        }

        [Test]
        public void ElevationBreakpointsAndProfileSurviveSerializationWithoutChangingIdentity()
        {
            var elevation = new ElevationProfile(new[] { new ElevationKey(0, 2), new ElevationKey(33, 8), new ElevationKey(100, 8) });
            var road = Road(AlignmentSegment.Line(P(0, 0), P(100, 0)), elevation);
            var map = new MapDocument(EntityId.New(), "Height", new MapCoordinates(), new[] { road });
            var loaded = (Road)MapJson.Deserialize(MapJson.Serialize(map)).Entities[road.Id];
            Assert.That(loaded.Elevation.HeightAt(33), Is.EqualTo(8));
            Assert.That(loaded.Lanes[0].Id, Is.EqualTo(road.Lanes[0].Id));
            var table = AlignmentTable.Build(loaded.Alignment, loaded.Elevation);
            Assert.That(table.Samples.Any(s => s.Station == 33 && s.Point.Y == 8), Is.True);
            Assert.That(table.PointAt(1).Y, Is.EqualTo(8));
        }
    }
}
