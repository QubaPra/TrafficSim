using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TrafficSim.App;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;

namespace TrafficSim.Tests
{
    public sealed class PlacementTests
    {
        private static WorldPoint P(double x, double z) => new WorldPoint(x, 0, z);
        private static PlacementSnap Snap(SnapKey key, double pixels) => new PlacementSnap(key, P(0, 0), P(0, 0), default, 0, pixels);
        private static Road Road(double x = 0) => RoadAuthoring.Segment(EntityId.New(), "Preview", AlignmentSegment.Line(P(x, 0), P(x + 100, 0)), RoadAuthoring.TwoWayLanes(3.5), 0, 0);

        [Test]
        public void EndpointAcquisitionIsStableUntilItLeavesTheReleaseRadius()
        {
            var a = new SnapKey(SnapKind.RoadEnd, EntityId.New()); var b = new SnapKey(SnapKind.RoadEnd, EntityId.New());
            var chooser = new SnapSelector();
            Assert.That(chooser.Choose(new[] { Snap(a, 5), Snap(b, 8) }, 12, false).Value.Key, Is.EqualTo(a));
            Assert.That(chooser.Choose(new[] { Snap(a, 16), Snap(b, 2) }, 12, false).Value.Key, Is.EqualTo(a));
            Assert.That(chooser.Choose(new[] { Snap(a, 18), Snap(b, 2) }, 12, false).Value.Key, Is.EqualTo(b));
        }
        [Test]
        public void ExplicitPortsWinAndTabCanChooseTheOtherNearbyTarget()
        {
            var end = new SnapKey(SnapKind.RoadEnd, EntityId.New()); var port = new SnapKey(SnapKind.LanePort, EntityId.New(), EntityId.New());
            var choices = new[] { Snap(end, 2), Snap(port, 9) }; var chooser = new SnapSelector();
            Assert.That(chooser.Choose(choices, 12, false).Value.Key, Is.EqualTo(port));
            Assert.That(chooser.Choose(choices, 12, true).Value.Key, Is.EqualTo(end));
            Assert.That(chooser.Choose(choices, 12, false).Value.Key, Is.EqualTo(end));
        }
        [Test]
        public void AngleAndLengthConstraintsRemainExactAndRejectIncompatibleTargets()
        {
            var fixedValues = new PlacementConstraints(Math.PI / 4, 100, false);
            var p = fixedValues.Apply(P(10, 20), P(90, 50));
            Assert.That(Vector3d.Between(P(10, 20), p).HorizontalLength, Is.EqualTo(100).Within(1e-9));
            Assert.That(p.X - 10, Is.EqualTo(p.Z - 20).Within(1e-9));
            Assert.That(fixedValues.Allows(P(10, 20), P(90, 50)), Is.False);
            var step = new PlacementConstraints(null, null, true).Apply(P(0, 0), P(100, 10));
            Assert.That(step.Z, Is.EqualTo(0).Within(1e-9));
        }
        [Test]
        public void MatchingLaneCentresAlignForEitherEndAndEitherTrafficDirection()
        {
            var oldLanes = RoadAuthoring.TwoWayLanes(3.5); var own = RoadAuthoring.TwoWayLanes(4.5);
            foreach (bool oldStart in new[] { false, true }) foreach (bool newStart in new[] { false, true }) foreach (var old in oldLanes)
            {
                double oldOffset = old.Direction == LaneDirection.AlongAlignment ? 1.75 : -1.75;
                var port = new WorldPoint(100, 0, -oldOffset);
                var axis = LanePortPlacement.AxisForPort(port, new Vector3d(1, 0, 0), oldStart, old.Direction, own, newStart);
                bool targetExit = (old.Direction == LaneDirection.AlongAlignment) != oldStart;
                int index = Array.FindIndex(own, l => ((l.Direction == LaneDirection.AlongAlignment) != newStart) != targetExit);
                double ownOffset = index == 0 ? -2.25 : 2.25;
                var direction = LanePortPlacement.Direction(new Vector3d(1, 0, 0), oldStart, newStart);
                var right = new Vector3d(direction.Z, 0, -direction.X);
                Assert.That(Vector3d.Between((right * ownOffset).AddTo(axis), port).Length, Is.LessThan(1e-9));
            }
        }
        [Test]
        public void ContinuationPreservesTheSourceEndpointAndItsTangent()
        {
            var source = Road(); var axis = AlignmentTable.Build(source.Alignment, source.Elevation);
            var points = new[] { axis.PointAt(1), P(200, 80) };
            var roads = RoadAuthoring.CurveThrough(points, Array.Empty<Road>(), EntityId.New(), RoadAuthoring.TwoWayLanes(3.5), new Vector3d(1,0,0));
            Assert.That(roads[0].Alignment.Segments[0].Start, Is.EqualTo(source.Alignment.Segments[0].End));
            Assert.That(CurveMath.Derivative(roads[0].Alignment.Segments[0], 0).Z, Is.EqualTo(0).Within(1e-10));
            Assert.DoesNotThrow(() => RoadGeometry.Build(roads[0]));
        }
        [Test]
        public void PendingAndCanceledRequestsCannotBecomePermissionToCommit()
        {
            var doc = MapDocument.Create("Pending"); int calls = 0;
            using (var validator = new RoadPreviewValidator())
            {
                validator.Request(doc, ct => { Interlocked.Increment(ref calls); return RoadBuildProposal.Evaluate(doc, _ => new[] { Road() }, ct); }, 0);
                validator.Tick(0.03, doc);
                Assert.That(validator.State, Is.EqualTo(RoadPreviewState.Pending)); Assert.That(validator.CanCommit(doc), Is.False);
                validator.Cancel(); validator.Tick(10, doc);
                Assert.That(calls, Is.LessThanOrEqualTo(1)); Assert.That(validator.CanCommit(doc), Is.False);
            }
        }
        [Test]
        public void SmallPreviewIsValidatedWithoutWaitingForPointerToStop()
        {
            var doc = MapDocument.Create("Continuous motion");
            using (var validator = new RoadPreviewValidator())
            {
                for (int i = 0; i < 8; i++)
                {
                    var road = Road(i * 10);
                    validator.Request(doc, ct => RoadBuildProposal.Evaluate(doc, _ => new[] { road }, ct), 1, immediate: true);
                    Assert.That(validator.State, Is.EqualTo(RoadPreviewState.Valid));
                    Assert.That(validator.CanCommit(doc), Is.True);
                    Assert.That(validator.Result.Roads.Single().road.Id, Is.EqualTo(road.Id));
                }
                validator.Request(doc, ct => RoadBuildProposal.Evaluate(doc, _ => new[] { Road(1000) }, ct), 1, immediate: true);
                Assert.That(validator.State, Is.EqualTo(RoadPreviewState.Invalid));
                Assert.That(validator.CanCommit(doc), Is.False);
                validator.Cancel(); Assert.That(validator.CanCommit(doc), Is.False);
            }
        }
        [Test]
        public void LateWorkerResultCannotReplaceLatestRequestOrAnotherRevision()
        {
            var doc = MapDocument.Create("Generations"); var old = RoadBuildProposal.Evaluate(doc, _ => new[] { Road() }, default);
            var latest = RoadBuildProposal.Evaluate(doc, _ => new[] { Road(200) }, default);
            using (var started = new ManualResetEventSlim()) using (var release = new ManualResetEventSlim()) using (var validator = new RoadPreviewValidator())
            {
                validator.Request(doc, ct => { started.Set(); release.Wait(); return old; }, 0); validator.Tick(1, doc);
                Assert.That(started.Wait(2000), Is.True);
                validator.Request(doc, ct => latest, 2); release.Set();
                Assert.That(SpinWait.SpinUntil(() => { validator.Tick(5, doc); return validator.CanCommit(doc); }, 2000), Is.True);
                Assert.That(validator.Result, Is.SameAs(latest));
                var changed = doc.WithArea(new MapArea(-500,-500,500,500), 1);
                validator.Tick(6, changed); Assert.That(validator.CanCommit(changed), Is.False); Assert.That(validator.Result, Is.Null);
            }
        }
        [Test]
        public void ValidationRejectsOutsideMapAndHonoursCancellation()
        {
            var doc = MapDocument.Create("Bounds");
            var result = RoadBuildProposal.Evaluate(doc, _ => new[] { Road(1000) }, default);
            Assert.That(result.Valid, Is.False); Assert.That(result.Error, Does.Contain("granice"));
            using (var cancel = new CancellationTokenSource())
            { cancel.Cancel(); Assert.Throws<OperationCanceledException>(() => RoadGeometry.Build(Road(), cancellation: cancel.Token)); }
            Assert.That(doc.Entities, Is.Empty);
        }
    }
}
