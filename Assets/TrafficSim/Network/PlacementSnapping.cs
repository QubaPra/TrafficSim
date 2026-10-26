using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum SnapKind { LanePort, RoadEnd, Axis, StrokePoint, Grid }
    public readonly struct SnapKey : IEquatable<SnapKey>
    {
        public readonly SnapKind Kind;
        public readonly EntityId Road, Lane;
        public readonly int Index;
        public SnapKey(SnapKind kind, EntityId road = default, EntityId lane = default, int index = 0)
        { Kind = kind; Road = road; Lane = lane; Index = index; }
        public bool Equals(SnapKey other) => Kind == other.Kind && Road == other.Road && Lane == other.Lane && Index == other.Index;
        public override bool Equals(object obj) => obj is SnapKey other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Kind, Road, Lane, Index);
    }
    public readonly struct PlacementSnap
    {
        public readonly SnapKey Key;
        public readonly WorldPoint Point, AxisPoint;
        public readonly Vector3d Tangent;
        public readonly double Parameter, PixelDistance;
        public int Priority => Key.Kind == SnapKind.LanePort ? 0 : Key.Kind == SnapKind.RoadEnd || Key.Kind == SnapKind.StrokePoint ? 1 : Key.Kind == SnapKind.Axis ? 2 : 3;
        public bool IsRoad => !Key.Road.IsEmpty;
        public PlacementSnap(SnapKey key, WorldPoint point, WorldPoint axisPoint, Vector3d tangent, double parameter, double pixelDistance)
        { Key = key; Point = point; AxisPoint = axisPoint; Tangent = tangent; Parameter = parameter; PixelDistance = pixelDistance; }
    }
    /// <summary>Pixel-space acquisition/release with persistent manual cycling and deterministic ties.</summary>
    public sealed class SnapSelector
    {
        private SnapKey? selected;
        private bool manual;
        public int CandidateCount { get; private set; }
        public void Reset() { selected = null; manual = false; CandidateCount = 0; }
        public PlacementSnap? Choose(IEnumerable<PlacementSnap> candidates, double radius, bool cycle)
        {
            var all = candidates.OrderBy(c => c.Priority).ThenBy(c => c.PixelDistance).ThenBy(c => c.Key.Road).ThenBy(c => c.Key.Lane).ThenBy(c => c.Key.Index).ToList();
            var acquired = all.Where(c => c.Key.Kind == SnapKind.Grid || c.PixelDistance <= radius).ToList();
            CandidateCount = acquired.Count;
            if (cycle && acquired.Count > 0)
            {
                int current = selected.HasValue ? acquired.FindIndex(c => c.Key.Equals(selected.Value)) : -1;
                var next = acquired[(current + 1) % acquired.Count]; selected = next.Key; manual = true; return next;
            }
            if (selected.HasValue)
            {
                int old = all.FindIndex(c => c.Key.Equals(selected.Value) && (c.Key.Kind == SnapKind.Grid || c.PixelDistance <= radius * 1.45));
                if (old >= 0 && (manual || acquired.Count == 0 || all[old].Priority <= acquired[0].Priority)) return all[old];
            }
            manual = false;
            if (acquired.Count == 0) { selected = null; return null; }
            selected = acquired[0].Key; return acquired[0];
        }
    }
    public readonly struct PlacementConstraints
    {
        public readonly double? AngleRadians, LengthMetres;
        public readonly bool StepAngle;
        public PlacementConstraints(double? angleRadians, double? lengthMetres, bool stepAngle)
        {
            if (angleRadians.HasValue) Measurements.Finite(angleRadians.Value, nameof(angleRadians));
            if (lengthMetres.HasValue) Measurements.Positive(lengthMetres.Value, nameof(lengthMetres));
            AngleRadians = angleRadians; LengthMetres = lengthMetres; StepAngle = stepAngle;
        }
        public WorldPoint Apply(WorldPoint start, WorldPoint point)
        {
            double x = point.X - start.X, z = point.Z - start.Z;
            double length = LengthMetres ?? Math.Sqrt(x * x + z * z);
            double angle = AngleRadians ?? Math.Atan2(z, x);
            if (!AngleRadians.HasValue && StepAngle) angle = Math.Round(angle / (Math.PI / 12)) * (Math.PI / 12);
            return new WorldPoint(start.X + Math.Cos(angle) * length, point.Y, start.Z + Math.Sin(angle) * length);
        }
        public bool Allows(WorldPoint start, WorldPoint point) => Vector3d.Between(Apply(start, point), point).HorizontalLength <= 0.01;
    }
    public static class LanePortPlacement
    {
        public static Vector3d Direction(Vector3d targetTangent, bool targetAtStart, bool newAtStart)
        {
            var horizontal = new Vector3d(targetTangent.X, 0, targetTangent.Z).Normalized;
            return horizontal * (newAtStart ? (targetAtStart ? -1 : 1) : (targetAtStart ? 1 : -1));
        }
        public static WorldPoint AxisForPort(WorldPoint port, Vector3d targetTangent, bool targetAtStart, LaneDirection targetDirection, IReadOnlyList<Lane> newLanes, bool newAtStart)
        {
            bool targetExit = (targetDirection == LaneDirection.AlongAlignment) != targetAtStart;
            double offset = -newLanes.Sum(l => l.WidthMetres.Value ?? throw new ArgumentException("Określ szerokości pasów.")) / 2;
            var tangent = Direction(targetTangent, targetAtStart, newAtStart);
            var right = new Vector3d(tangent.Z, 0, -tangent.X);
            foreach (var lane in newLanes)
            {
                double width = lane.WidthMetres.Value.Value;
                bool exit = (lane.Direction == LaneDirection.AlongAlignment) != newAtStart;
                if (exit != targetExit) return (right * -(offset + width / 2)).AddTo(port);
                offset += width;
            }
            throw new ArgumentException("Brak pasa o kierunku pasującym do wybranego portu.");
        }
    }
}
