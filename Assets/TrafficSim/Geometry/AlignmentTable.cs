using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public sealed class GeometryToleranceProfile
    {
        public double SamplingMetres { get; }
        public double MaxChordMetres { get; }
        public double JoinMetres => 0.01;
        public double IntersectionMetres => 0.01;
        public double CompilationMetres => 0.005;
        public int MaxSamples { get; }
        public GeometryToleranceProfile(double samplingMetres = 0.03, double maxChordMetres = 5, int maxSamples = 32768)
        {
            SamplingMetres = Measurements.Positive(samplingMetres, nameof(samplingMetres)); MaxChordMetres = Measurements.Positive(maxChordMetres, nameof(maxChordMetres));
            if (maxSamples < 2 || maxSamples > 1000000) throw new ArgumentOutOfRangeException(nameof(maxSamples));
            MaxSamples = maxSamples;
        }
    }
    public readonly struct AlignmentSample
    {
        public readonly double Parameter, Station, SpatialDistance;
        public readonly WorldPoint Point;
        public readonly Vector3d Tangent;
        public AlignmentSample(double parameter, double station, double spatialDistance, WorldPoint point, Vector3d tangent)
        { Parameter = parameter; Station = station; SpatialDistance = spatialDistance; Point = point; Tangent = tangent; }
    }
    public sealed class AlignmentTable
    {
        public ReferenceAlignment Alignment { get; }
        public ElevationProfile Elevation { get; }
        public IReadOnlyList<AlignmentSample> Samples { get; }
        public double Length => Samples[Samples.Count - 1].Station;
        public double SpatialLength => Samples[Samples.Count - 1].SpatialDistance;
        private readonly double[] planParameters;
        private readonly double sampling;
        private readonly int maxSamples;
        private AlignmentTable(ReferenceAlignment alignment, ElevationProfile elevation, List<double> parameters, CancellationToken cancellation, IEnumerable<double> extraStations = null,double sampling=0.03,int maxSamples=32768)
        {
            Alignment = alignment; Elevation = elevation;
            this.sampling=sampling;this.maxSamples=maxSamples;
            var stations = new List<double> { 0 };
            var previous = AxisPoint(parameters[0]);
            for (int i = 1; i < parameters.Count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                var next = AxisPoint(parameters[i]); stations.Add(stations[i - 1] + Vector3d.Between(previous, next).HorizontalLength); previous = next;
            }
            if (stations[stations.Count - 1] < 0.01) throw new ArgumentException("Droga jest zbyt krótka lub pionowa.");
            planParameters=parameters.ToArray();
            // Insert exact profile breakpoints in the approximate horizontal arc-length table.
            foreach (double keyStation in elevation.Keys.Select(k => k.Station).Concat(elevation.Interpolation==ElevationInterpolation.Smooth?elevation.RefinementStations(sampling,maxSamples):Array.Empty<double>()).Concat(extraStations ?? Array.Empty<double>()).Distinct().OrderBy(s => s))
            {
                cancellation.ThrowIfCancellationRequested();
                if (keyStation <= 0 || keyStation >= stations[stations.Count - 1]) continue;
                int index = Lower(stations, keyStation);
                if (Math.Abs(stations[index] - keyStation) < 1e-9 || index>0&&Math.Abs(stations[index-1]-keyStation)<1e-9) continue;
                if(parameters.Count>=maxSamples)throw new ArgumentException("Profil wysokości przekracza limit próbek geometrii.");
                double t = (keyStation - stations[index - 1]) / (stations[index] - stations[index - 1]);
                parameters.Insert(index, parameters[index - 1] + (parameters[index] - parameters[index - 1]) * t); stations.Insert(index, keyStation);
            }
            var samples = new List<AlignmentSample>(); double spatial = 0;
            for (int i = 0; i < parameters.Count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                double parameter = parameters[i], station = stations[i]; var axis = AxisPoint(parameter);
                var point = new WorldPoint(axis.X, axis.Y + elevation.HeightAt(station), axis.Z);
                var derivative = AxisDerivative(parameter);
                derivative += new Vector3d(0, elevation.SlopeAt(i == parameters.Count - 1 ? Math.Max(0, station - 1e-8) : station) * derivative.HorizontalLength, 0);
                if (derivative.HorizontalLength < 1e-9) throw new ArgumentException("Krzywa ma osobliwą lub pionową styczną.");
                if (i > 0) spatial += Vector3d.Between(samples[i - 1].Point, point).Length;
                samples.Add(new AlignmentSample(parameter, station, spatial, point, derivative.Normalized));
            }
            Samples = samples.AsReadOnly();
        }
        public static AlignmentTable Build(ReferenceAlignment alignment, ElevationProfile elevation = null, GeometryToleranceProfile tolerance = null, CancellationToken cancellation = default)
        {
            if (alignment == null) throw new ArgumentNullException(nameof(alignment));
            tolerance ??= new GeometryToleranceProfile();
            var parameters = new List<double> { 0 };
            for (int i = 0; i < alignment.Segments.Count; i++) Subdivide(alignment.Segments[i], i, i + 1, 0);
            return new AlignmentTable(alignment, elevation ?? ElevationProfile.Constant(0), parameters, cancellation,sampling:tolerance.SamplingMetres,maxSamples:tolerance.MaxSamples);
            void Subdivide(AlignmentSegment s, double a, double b, int depth)
            {
                cancellation.ThrowIfCancellationRequested();
                if (parameters.Count >= tolerance.MaxSamples) throw new ArgumentException("Przekroczono limit próbek geometrii. Podziel długą drogę.");
                var chord = Vector3d.Between(s.Start, s.End); double length = chord.Length;
                double error = Math.Max(DistanceToChord(s.Control1), DistanceToChord(s.Control2));
                var d0 = CurveMath.Derivative(s, 0).Normalized; var d1 = CurveMath.Derivative(s, 1).Normalized;
                bool accept = length <= tolerance.MaxChordMetres && error <= tolerance.SamplingMetres && Vector3d.Dot(d0, d1) >= Math.Cos(Math.PI / 36);
                if (s.Kind == SegmentKind.Line && length <= tolerance.MaxChordMetres) accept = true;
                if (accept) { parameters.Add(b); return; }
                if (depth >= 24) throw new ArgumentException("Nie można osiągnąć tolerancji krzywej (osobliwość lub zbyt mała tolerancja).");
                var split = CurveMath.Split(s, 0.5); double mid = (a + b) * 0.5;
                Subdivide(split.left, a, mid, depth + 1); Subdivide(split.right, mid, b, depth + 1);
                double DistanceToChord(WorldPoint p)
                {
                    if (length < 1e-12) return Vector3d.Between(s.Start, p).Length;
                    double t = Math.Max(0, Math.Min(1, Vector3d.Dot(Vector3d.Between(s.Start, p), chord) / (length * length)));
                    return Vector3d.Between(CurveMath.Lerp(s.Start, s.End, t), p).Length;
                }
            }
        }
        public WorldPoint AxisPoint(double parameter) { Location(parameter, out int i, out double t); return CurveMath.Evaluate(Alignment.Segments[i], t); }
        public AlignmentTable RefineAtStations(IEnumerable<double> stations, CancellationToken cancellation = default) => new AlignmentTable(Alignment, Elevation, planParameters.ToList(), cancellation, Samples.Select(s=>s.Station).Concat(stations),sampling,maxSamples);
        public double GradeAt(double parameter,bool incoming=false)
        {var d=AxisDerivative(parameter);return d.Y/d.HorizontalLength+Elevation.SlopeAtSide(StationAtParameter(parameter),incoming);}
        public Vector3d AxisDerivative(double parameter) { Location(parameter, out int i, out double t); return CurveMath.Derivative(Alignment.Segments[i], t); }
        private void Location(double parameter, out int i, out double t)
        {
            parameter = Math.Max(0, Math.Min(Alignment.Segments.Count, Measurements.Finite(parameter, nameof(parameter))));
            i = Math.Min((int)parameter, Alignment.Segments.Count - 1); t = parameter - i;
        }
        public double ParameterAtStation(double station) => Interpolate(station, true);
        public double StationAtParameter(double parameter) => Interpolate(parameter, false);
        private double Interpolate(double value, bool fromStation)
        {
            Measurements.Finite(value, nameof(value));
            double Key(int i) => fromStation ? Samples[i].Station : Samples[i].Parameter;
            double Result(int i) => fromStation ? Samples[i].Parameter : Samples[i].Station;
            if (value <= Key(0)) return Result(0);
            if (value >= Key(Samples.Count - 1)) return Result(Samples.Count - 1);
            int lo = 0, hi = Samples.Count - 1;
            while (lo + 1 < hi) { int mid = (lo + hi) / 2; if (Key(mid) < value) lo = mid; else hi = mid; }
            return Result(lo) + (Result(hi) - Result(lo)) * ((value - Key(lo)) / (Key(hi) - Key(lo)));
        }
        public WorldPoint PointAt(double parameter)
        { var p = AxisPoint(parameter); return new WorldPoint(p.X, p.Y + Elevation.HeightAt(StationAtParameter(parameter)), p.Z); }
        public double NearestParameter(WorldPoint point)
        {
            double best = double.PositiveInfinity, parameter = 0; int interval = 1;
            for (int i = 1; i < Samples.Count; i++)
            {
                var a = Samples[i - 1].Point; var delta = Vector3d.Between(a, Samples[i].Point);
                double length2 = Vector3d.Dot(delta, delta);
                double t = length2 < 1e-20 ? 0 : Math.Max(0, Math.Min(1, Vector3d.Dot(Vector3d.Between(a, point), delta) / length2));
                double distance = Vector3d.Between(delta.AddScaledTo(a, t), point).Length;
                if (distance < best) { best = distance; parameter = Samples[i - 1].Parameter + (Samples[i].Parameter - Samples[i - 1].Parameter) * t; interval = i; }
            }
            double lo = Samples[interval - 1].Parameter, hi = Samples[interval].Parameter;
            for (int i = 0; i < 32; i++)
            {
                double a = lo + (hi - lo) / 3, b = hi - (hi - lo) / 3;
                if (Vector3d.Between(PointAt(a), point).Length < Vector3d.Between(PointAt(b), point).Length) hi = b; else lo = a;
            }
            double refined = (lo + hi) * 0.5;
            return Vector3d.Between(PointAt(refined), point).Length < best ? refined : parameter;
        }
        private static int Lower(List<double> values, double value)
        { int lo = 0, hi = values.Count - 1; while (lo < hi) { int mid = (lo + hi) / 2; if (values[mid] < value) lo = mid + 1; else hi = mid; } return lo; }
    }
}
