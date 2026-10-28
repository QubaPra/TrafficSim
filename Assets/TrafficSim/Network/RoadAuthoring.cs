using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>Immutable authoring operations shared by interactive tools and their regression checks.</summary>
    public static class RoadAuthoring
    {
        public static Lane[] TwoWayLanes(double width)
        {
            ValidateParameters(width, 0);
            return new[]
            {
                new Lane(EntityId.New(), LaneDirection.AgainstAlignment, new MeasuredValue(width, DataStatus.Manual), rightMarking: BoundaryMarking.DoubleSolid),
                new Lane(EntityId.New(), LaneDirection.AlongAlignment, new MeasuredValue(width, DataStatus.Manual))
            };
        }
        public static void ValidateParameters(double width, double endHeight)
        {
            if (Measurements.Finite(width, nameof(width)) < 2 || width > 10) throw new ArgumentException("Szerokość pasa: 2–10 m.");
            if (Math.Abs(Measurements.Finite(endHeight, nameof(endHeight))) > 10000) throw new ArgumentException("Wysokość końca: ±10 000 m.");
        }
        public static Road Segment(EntityId id, string name, AlignmentSegment segment, IEnumerable<Lane> lanes, double startHeight, double endHeight, CancellationToken cancellation = default)
        {
            var alignment = new ReferenceAlignment(new[] { segment });
            double length = AlignmentTable.Build(alignment, cancellation: cancellation).Length;
            return new Road(id, name, alignment, lanes, new ElevationProfile(new[] { new ElevationKey(0, startHeight), new ElevationKey(length, endHeight) }));
        }
        public static Road WithParameters(Road road, double laneWidth, double endHeight)
        {
            ValidateParameters(laneWidth, endHeight);
            var axis = AlignmentTable.Build(road.Alignment, road.Elevation);
            double startHeight = axis.Samples[0].Point.Y;
            double axisStart = road.Alignment.Segments[0].Start.Y, axisEnd = road.Alignment.Segments[road.Alignment.Segments.Count - 1].End.Y;
            return road.With(lanes: road.Lanes.Select(l => l.IsMotorLane?l.WithWidth(laneWidth):l),
                elevation: road.Elevation.Interpolation==ElevationInterpolation.Smooth?road.Elevation.AddLinear(0,endHeight-axis.PointAt(road.Alignment.Segments.Count).Y,axis.Length):new ElevationProfile(new[] { new ElevationKey(0, startHeight - axisStart), new ElevationKey(axis.Length, endHeight - axisEnd) }));
        }
        /// <summary>Interpolating cubic pieces. Joint tangent direction is shared; endpoint order does not prescribe a turn side.</summary>
        public static Road[] CurveThrough(IReadOnlyList<WorldPoint> points, IReadOnlyList<Road> previous, EntityId newId, IReadOnlyList<Lane> newLanes, Vector3d? startTangent = null, Vector3d? endTangent = null, CancellationToken cancellation = default)
        {
            if (points.Count < 2 || previous.Count != points.Count - 2) throw new ArgumentException("Nieprawidłowa liczba punktów osi.");
            bool closed = points.Count > 3 && Vector3d.Between(points[0], points[points.Count - 1]).Length < 0.01;
            var directions = new Vector3d[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                var p = points[i];
                Vector3d incoming = i > 0 ? Horizontal(points[i - 1], p).Normalized : closed ? Horizontal(points[points.Count - 2], p).Normalized : default;
                Vector3d outgoing = i < points.Count - 1 ? Horizontal(p, points[i + 1]).Normalized : closed ? Horizontal(p, points[1]).Normalized : default;
                directions[i] = (incoming + outgoing).Normalized;
                if (directions[i].Length < 0.5) throw new ArgumentException("Nie można zawrócić w tym samym punkcie. Dodaj szerszy łuk.");
            }
            if (!closed && startTangent.HasValue) directions[0] = startTangent.Value.Normalized;
            if (!closed && endTangent.HasValue) directions[directions.Length - 1] = endTangent.Value.Normalized;
            var roads = new Road[points.Count - 1];
            for (int i = 0; i < roads.Length; i++)
            {
                var a = new WorldPoint(points[i].X, 0, points[i].Z); var b = new WorldPoint(points[i + 1].X, 0, points[i + 1].Z);
                double arm = Horizontal(a, b).Length / 3;
                var segment = AlignmentSegment.Bezier(a, (directions[i] * arm).AddTo(a), (directions[i + 1] * -arm).AddTo(b), b);
                Road old = i < previous.Count ? previous[i] : null;
                var generated = Segment(old?.Id ?? newId, old?.Name ?? "Droga", segment, old?.Lanes ?? newLanes, points[i].Y, points[i + 1].Y, cancellation);
                roads[i] = old == null ? generated : old.With(alignment: generated.Alignment,elevation: generated.Elevation);
            }
            return roads;
        }
        public static Road InsertAnchor(Road road, double parameter)
        {
            if (Math.Abs(parameter - Math.Round(parameter)) < 0.001) return road;
            return road.With(alignment: AlignmentEditing.Insert(road.Alignment, parameter));
        }
        /// <summary>Move all coincident geometric anchors, including inserted interior knots, in one candidate group.</summary>
        public static Road[] MoveSharedAnchor(MapDocument document, Road source, int segment, ControlKind kind, WorldPoint destination, double tolerance = 0.01, CancellationToken cancellation = default)
        {
            if (kind != ControlKind.Start && kind != ControlKind.End) throw new ArgumentException("Wspólne przesuwanie dotyczy kotwic osi.");
            var sourceAxis = AlignmentTable.Build(source.Alignment, source.Elevation, cancellation: cancellation);
            var from = sourceAxis.PointAt(segment + (kind == ControlKind.End ? 1 : 0));
            WorldPoint sourceControl = kind == ControlKind.Start ? source.Alignment.Segments[segment].Start : source.Alignment.Segments[segment].End;
            var delta = Vector3d.Between(sourceControl, destination);
            var result = new List<Road>();
            foreach (var road in document.Entities.Values.OfType<Road>())
            {
                cancellation.ThrowIfCancellationRequested();
                var axis = AlignmentTable.Build(road.Alignment, road.Elevation, cancellation: cancellation); var alignment = road.Alignment; bool changed = false;
                for (int i = 0; i <= road.Alignment.Segments.Count; i++)
                {
                    var point = axis.PointAt(i);
                    if (Vector3d.Between(point, from).Length > tolerance) continue;
                    int index = i == 0 ? 0 : i - 1; var controlKind = i == 0 ? ControlKind.Start : ControlKind.End;
                    var original = i == 0 ? road.Alignment.Segments[0].Start : road.Alignment.Segments[index].End;
                    alignment = AlignmentEditing.Move(alignment, index, controlKind, delta.AddTo(original)); changed = true;
                }
                if (changed) result.Add(road.With(alignment: alignment));
            }
            return result.ToArray();
        }
        private static Vector3d Horizontal(WorldPoint a, WorldPoint b) => new Vector3d(b.X - a.X, 0, b.Z - a.Z);
    }
}
