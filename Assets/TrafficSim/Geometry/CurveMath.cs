using System;
using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public readonly struct Vector3d
    {
        public readonly double X, Y, Z;
        public Vector3d(double x, double y, double z) { X = x; Y = y; Z = z; }
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public double HorizontalLength => Math.Sqrt(X * X + Z * Z);
        public Vector3d Normalized => Length > 1e-12 ? this * (1 / Length) : default;
        public static Vector3d operator +(Vector3d a, Vector3d b) => new Vector3d(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vector3d operator -(Vector3d a, Vector3d b) => new Vector3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vector3d operator *(Vector3d a, double b) => new Vector3d(a.X * b, a.Y * b, a.Z * b);
        public static double Dot(Vector3d a, Vector3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vector3d Cross(Vector3d a, Vector3d b) => new Vector3d(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static Vector3d Between(WorldPoint a, WorldPoint b) => new Vector3d(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
        public WorldPoint AddTo(WorldPoint point) => new WorldPoint(point.X + X, point.Y + Y, point.Z + Z);
    }

    public static class CurveMath
    {
        public static WorldPoint Lerp(WorldPoint a, WorldPoint b, double t) => Vector3d.Between(a, b).AddScaledTo(a, t);
        public static WorldPoint AddScaledTo(this Vector3d v, WorldPoint point, double t) => (v * t).AddTo(point);
        public static WorldPoint Evaluate(AlignmentSegment segment, double t)
        {
            if (segment.Kind == SegmentKind.Line) return Lerp(segment.Start, segment.End, t);
            var a = Lerp(segment.Start, segment.Control1, t); var b = Lerp(segment.Control1, segment.Control2, t); var c = Lerp(segment.Control2, segment.End, t);
            return Lerp(Lerp(a, b, t), Lerp(b, c, t), t);
        }
        public static Vector3d Derivative(AlignmentSegment s, double t)
        {
            if (s.Kind == SegmentKind.Line) return Vector3d.Between(s.Start, s.End);
            double u = 1 - t;
            return Vector3d.Between(s.Start, s.Control1) * (3 * u * u) + Vector3d.Between(s.Control1, s.Control2) * (6 * u * t) + Vector3d.Between(s.Control2, s.End) * (3 * t * t);
        }
        public static Vector3d SecondDerivative(AlignmentSegment s, double t) => s.Kind == SegmentKind.Line ? default :
            (Vector3d.Between(s.Control1, s.Control2) - Vector3d.Between(s.Start, s.Control1)) * (6 * (1 - t)) +
            (Vector3d.Between(s.Control2, s.End) - Vector3d.Between(s.Control1, s.Control2)) * (6 * t);
        public static (AlignmentSegment left, AlignmentSegment right) Split(AlignmentSegment s, double t)
        {
            if (t <= 0 || t >= 1 || double.IsNaN(t)) throw new ArgumentOutOfRangeException(nameof(t));
            if (s.Kind == SegmentKind.Line)
            { var p = Evaluate(s, t); return (AlignmentSegment.Line(s.Start, p), AlignmentSegment.Line(p, s.End)); }
            var a = Lerp(s.Start, s.Control1, t); var b = Lerp(s.Control1, s.Control2, t); var c = Lerp(s.Control2, s.End, t);
            var d = Lerp(a, b, t); var e = Lerp(b, c, t); var mid = Lerp(d, e, t);
            return (AlignmentSegment.Bezier(s.Start, a, d, mid), AlignmentSegment.Bezier(mid, e, c, s.End));
        }
        public static AlignmentSegment Restrict(AlignmentSegment s, double from, double to)
        {
            if (from < 0 || to > 1 || from >= to || double.IsNaN(from) || double.IsNaN(to)) throw new ArgumentOutOfRangeException();
            if (to < 1) s = Split(s, to).left;
            return from > 0 ? Split(s, from / to).right : s;
        }
        public static Bounds3 Bounds(AlignmentSegment s)
        {
            double minX = Math.Min(s.Start.X, s.End.X), maxX = Math.Max(s.Start.X, s.End.X);
            double minY = Math.Min(s.Start.Y, s.End.Y), maxY = Math.Max(s.Start.Y, s.End.Y);
            double minZ = Math.Min(s.Start.Z, s.End.Z), maxZ = Math.Max(s.Start.Z, s.End.Z);
            if (s.Kind == SegmentKind.CubicBezier)
                for (int axis = 0; axis < 3; axis++)
                {
                    double p0 = Axis(s.Start, axis), p1 = Axis(s.Control1, axis), p2 = Axis(s.Control2, axis), p3 = Axis(s.End, axis);
                    double a = -p0 + 3 * p1 - 3 * p2 + p3, b = 2 * (p0 - 2 * p1 + p2), c = p1 - p0;
                    if (Math.Abs(a) < 1e-14) { if (Math.Abs(b) > 1e-14) Include(-c / b); }
                    else
                    {
                        double d = b * b - 4 * a * c;
                        if (d >= 0) { Include((-b - Math.Sqrt(d)) / (2 * a)); Include((-b + Math.Sqrt(d)) / (2 * a)); }
                    }
                    void Include(double t)
                    {
                        if (t <= 0 || t >= 1) return;
                        var p = Evaluate(s, t);
                        minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y); minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z);
                    }
                }
            return new Bounds3(new WorldPoint(minX, minY, minZ), new WorldPoint(maxX, maxY, maxZ));
        }
        private static double Axis(WorldPoint p, int axis) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;
    }
}
