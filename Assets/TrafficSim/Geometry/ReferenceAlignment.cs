using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public enum SegmentKind { Line, CubicBezier }

    /// <summary>Immutable authoring data; evaluation and tolerances live in the geometry services.</summary>
    public sealed class AlignmentSegment
    {
        public SegmentKind Kind { get; }
        public WorldPoint Start { get; }
        public WorldPoint Control1 { get; }
        public WorldPoint Control2 { get; }
        public WorldPoint End { get; }
        private AlignmentSegment(SegmentKind kind, WorldPoint start, WorldPoint control1, WorldPoint control2, WorldPoint end)
        {
            if (start.Equals(end) && (kind == SegmentKind.Line || (start.Equals(control1) && start.Equals(control2))))
                throw new ArgumentException("A segment cannot collapse to one point.");
            Kind = kind; Start = start; Control1 = control1; Control2 = control2; End = end;
        }
        public static AlignmentSegment Line(WorldPoint start, WorldPoint end) => new AlignmentSegment(SegmentKind.Line, start, start, end, end);
        public static AlignmentSegment Bezier(WorldPoint start, WorldPoint control1, WorldPoint control2, WorldPoint end) =>
            new AlignmentSegment(SegmentKind.CubicBezier, start, control1, control2, end);
    }

    public sealed class ReferenceAlignment
    {
        public IReadOnlyList<AlignmentSegment> Segments { get; }
        public ReferenceAlignment(IEnumerable<AlignmentSegment> segments)
        {
            var copy = (segments ?? throw new ArgumentNullException(nameof(segments))).ToArray();
            if (copy.Length == 0 || copy.Any(s => s == null)) throw new ArgumentException("An alignment needs segments.");
            // Shared authoring endpoints are exact. UI snapping tolerance is a separate concern.
            for (int i = 1; i < copy.Length; i++)
                if (!copy[i - 1].End.Equals(copy[i].Start)) throw new ArgumentException("Alignment segments must share endpoints.");
            Segments = Array.AsReadOnly(copy);
        }
    }
}
