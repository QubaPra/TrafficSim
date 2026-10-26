using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public readonly struct RoadVertex
    {
        public readonly WorldPoint Position;
        public readonly Vector3d Normal;
        public readonly double U, V;
        public readonly bool Yellow;
        public RoadVertex(WorldPoint position, Vector3d normal, double u, double v, bool yellow = false) { Position = position; Normal = normal; U = u; V = v; Yellow = yellow; }
    }
    public sealed class RoadGeometry
    {
        public AlignmentTable Axis { get; }
        public IReadOnlyList<RoadVertex> Vertices { get; }
        public IReadOnlyList<int> SurfaceTriangles { get; }
        public IReadOnlyList<int> MarkingTriangles { get; }
        public Bounds3 Bounds { get; }
        private RoadGeometry(AlignmentTable axis, List<RoadVertex> vertices, List<int> surface, List<int> markings)
        {
            Axis = axis; Vertices = vertices.AsReadOnly(); SurfaceTriangles = surface.AsReadOnly(); MarkingTriangles = markings.AsReadOnly();
            Bounds = new Bounds3(new WorldPoint(vertices.Min(v => v.Position.X), vertices.Min(v => v.Position.Y), vertices.Min(v => v.Position.Z)),
                new WorldPoint(vertices.Max(v => v.Position.X), vertices.Max(v => v.Position.Y), vertices.Max(v => v.Position.Z)));
        }
        public static RoadGeometry Build(Road road, GeometryToleranceProfile tolerance = null, CancellationToken cancellation = default)
        {
            cancellation.ThrowIfCancellationRequested();
            if (road.Lanes.Any(l => !l.WidthMetres.Value.HasValue)) throw new ArgumentException("Określ szerokości wszystkich pasów przed generowaniem nawierzchni.");
            double width = road.Lanes.Sum(l => l.WidthMetres.Value.Value);
            if (width < 0.5 || width > 200) throw new ArgumentException("Obsługiwany przekrój ma szerokość od 0,5 do 200 m.");
            var axis = AlignmentTable.Build(road.Alignment, road.Elevation, tolerance, cancellation);
            for (int i = 1; i < road.Alignment.Segments.Count; i++)
                if (Vector3d.Dot(CurveMath.Derivative(road.Alignment.Segments[i - 1], 1).Normalized, CurveMath.Derivative(road.Alignment.Segments[i], 0).Normalized) < Math.Cos(Math.PI / 180))
                    throw new ArgumentException("Odcinki osi wymagają zgodnych kierunków stycznych. Wygładź węzeł.");
            var left = new List<WorldPoint>(); var right = new List<WorldPoint>(); var rights = new List<Vector3d>(); var normals = new List<Vector3d>();
            foreach (var sample in axis.Samples)
            {
                cancellation.ThrowIfCancellationRequested();
                var tangent = sample.Tangent;
                var lateral = new Vector3d(tangent.Z, 0, -tangent.X).Normalized;
                var normal = Vector3d.Cross(tangent, lateral).Normalized;
                rights.Add(lateral); normals.Add(normal);
                left.Add((lateral * (-width * 0.5)).AddTo(sample.Point)); right.Add((lateral * (width * 0.5)).AddTo(sample.Point));
                int i = Math.Min((int)sample.Parameter, road.Alignment.Segments.Count - 1); double t = sample.Parameter - i;
                var derivative = CurveMath.Derivative(road.Alignment.Segments[i], t); var second = CurveMath.SecondDerivative(road.Alignment.Segments[i], t);
                double speed = derivative.HorizontalLength;
                double curvature = Math.Abs(derivative.X * second.Z - derivative.Z * second.X) / (speed * speed * speed);
                if (curvature * width * 0.5 >= 0.85) throw new ArgumentException("Łuk jest zbyt ciasny dla tej szerokości drogi.");
            }
            var outline = left.Concat(right.AsEnumerable().Reverse()).Concat(new[] { left[0] }).ToArray();
            if (PolylineIntersections.HasSelfIntersection(axis.Samples.Select(s => s.Point).ToArray(), false, cancellation: cancellation) || PolylineIntersections.HasSelfIntersection(outline, true, cancellation: cancellation))
                throw new ArgumentException("Nawierzchnia przecina samą siebie. Zmień przebieg osi.");
            var vertices = new List<RoadVertex>(); var surface = new List<int>(); var markings = new List<int>();
            AddRibbon(-width * 0.5, width * 0.5, false, false, surface);
            double offset = -width * 0.5;
            for (int boundary = 0; boundary <= road.Lanes.Count; boundary++)
            {
                bool outer = boundary == 0 || boundary == road.Lanes.Count;
                bool yellow = !outer && road.Lanes[boundary - 1].Direction != road.Lanes[boundary].Direction;
                double centre = outer ? offset + (boundary == 0 ? 0.16 : -0.16) : offset;
                AddRibbon(centre - 0.06, centre + 0.06, !outer, yellow, markings);
                if (boundary < road.Lanes.Count) offset += road.Lanes[boundary].WidthMetres.Value.Value;
            }
            return new RoadGeometry(axis, vertices, surface, markings);
            void AddRibbon(double low, double high, bool dashed, bool yellow, List<int> triangles)
            {
                int start = vertices.Count;
                for (int i = 0; i < axis.Samples.Count; i++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var p = axis.Samples[i].Point;
                    bool marking = ReferenceEquals(triangles, markings);
                    if (marking) p = (normals[i] * 0.015).AddTo(p);
                    vertices.Add(new RoadVertex((rights[i] * low).AddTo(p), normals[i], marking ? (dashed ? 0 : 1) : 0, axis.Samples[i].Station, yellow));
                    vertices.Add(new RoadVertex((rights[i] * high).AddTo(p), normals[i], marking ? (dashed ? 0 : 1) : 1, axis.Samples[i].Station, yellow));
                    if (i == 0) continue;
                    int a = start + (i - 1) * 2, b = a + 1, c = a + 2, d = a + 3;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b); triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            }
        }
    }
}
