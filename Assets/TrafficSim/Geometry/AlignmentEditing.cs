using System;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public enum ControlKind { Start, Control1, Control2, End }
    public enum TangentMode { Free, Aligned, Mirrored }
    public static class AlignmentEditing
    {
        public static ReferenceAlignment Move(ReferenceAlignment alignment, int index, ControlKind kind, WorldPoint point, TangentMode mode = TangentMode.Aligned)
        {
            var segments = alignment.Segments.ToArray();
            // An inserted knot in a straight axis must be movable without introducing an abrupt corner.
            if (kind == ControlKind.Start && index > 0) { Promote(index - 1); Promote(index); }
            if (kind == ControlKind.End && index + 1 < segments.Length) { Promote(index); Promote(index + 1); }
            var s = segments[index];
            if (kind == ControlKind.Start)
            {
                var delta = Vector3d.Between(s.Start, point);
                segments[index] = Make(s, point, delta.AddTo(s.Control1), s.Control2, s.End);
                if (index > 0) { var previous = segments[index - 1]; segments[index - 1] = Make(previous, previous.Start, previous.Control1, delta.AddTo(previous.Control2), point); }
            }
            else if (kind == ControlKind.End)
            {
                var delta = Vector3d.Between(s.End, point);
                segments[index] = Make(s, s.Start, s.Control1, delta.AddTo(s.Control2), point);
                if (index + 1 < segments.Length) { var next = segments[index + 1]; segments[index + 1] = Make(next, point, delta.AddTo(next.Control1), next.Control2, next.End); }
            }
            else
            {
                if (s.Kind != SegmentKind.CubicBezier) throw new ArgumentException("Prosta nie ma uchwytów stycznych.");
                segments[index] = AlignmentSegment.Bezier(s.Start, kind == ControlKind.Control1 ? point : s.Control1, kind == ControlKind.Control2 ? point : s.Control2, s.End);
                if (mode != TangentMode.Free)
                {
                    int neighbour = kind == ControlKind.Control1 ? index - 1 : index + 1;
                    if (neighbour >= 0 && neighbour < segments.Length && segments[neighbour].Kind == SegmentKind.CubicBezier)
                    {
                        var n = segments[neighbour]; var anchor = kind == ControlKind.Control1 ? s.Start : s.End;
                        var opposite = kind == ControlKind.Control1 ? n.Control2 : n.Control1;
                        var direction = Vector3d.Between(point, anchor);
                        double length = mode == TangentMode.Mirrored ? direction.Length : Vector3d.Between(anchor, opposite).Length;
                        var adjusted = (direction.Normalized * length).AddTo(anchor);
                        segments[neighbour] = kind == ControlKind.Control1 ? Make(n, n.Start, n.Control1, adjusted, n.End) : Make(n, n.Start, adjusted, n.Control2, n.End);
                    }
                }
            }
            return new ReferenceAlignment(segments);
            void Promote(int i)
            {
                var line = segments[i];
                if (line.Kind == SegmentKind.Line)
                    segments[i] = AlignmentSegment.Bezier(line.Start, CurveMath.Lerp(line.Start, line.End, 1.0 / 3), CurveMath.Lerp(line.Start, line.End, 2.0 / 3), line.End);
            }
        }
        public static ReferenceAlignment Insert(ReferenceAlignment alignment, double parameter)
        {
            int index = Math.Min((int)parameter, alignment.Segments.Count - 1); double t = parameter - index;
            if (index < 0 || t < 0.001 || t > 0.999) throw new ArgumentException("Wskaż punkt wewnątrz odcinka, poza istniejącym węzłem.");
            var split = CurveMath.Split(alignment.Segments[index], t); var copy = alignment.Segments.ToList();
            copy[index] = split.left; copy.Insert(index + 1, split.right); return new ReferenceAlignment(copy);
        }
        public static ReferenceAlignment RemoveJoin(ReferenceAlignment alignment, int rightIndex)
        {
            if (rightIndex <= 0 || rightIndex >= alignment.Segments.Count) throw new ArgumentException("Można usunąć tylko wewnętrzny węzeł osi.");
            var a = alignment.Segments[rightIndex - 1]; var b = alignment.Segments[rightIndex];
            var merged = a.Kind == SegmentKind.Line && b.Kind == SegmentKind.Line ? AlignmentSegment.Line(a.Start, b.End) : AlignmentSegment.Bezier(a.Start, a.Control1, b.Control2, b.End);
            var copy = alignment.Segments.ToList(); copy[rightIndex - 1] = merged; copy.RemoveAt(rightIndex); return new ReferenceAlignment(copy);
        }
        private static AlignmentSegment Make(AlignmentSegment original, WorldPoint a, WorldPoint b, WorldPoint c, WorldPoint d) => original.Kind == SegmentKind.Line ? AlignmentSegment.Line(a, d) : AlignmentSegment.Bezier(a, b, c, d);
    }
}
