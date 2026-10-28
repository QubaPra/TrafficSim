using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>Level a selected road and adapt touching anchors on its neighbours, from the original snapshot.</summary>
    public static class RoadElevationEditing
    {
        private readonly struct Anchor
        {
            public readonly double Parameter, Station;
            public readonly WorldPoint Point;
            public readonly WorldPoint[] Ports;
            public Anchor(double parameter, double station, WorldPoint point, WorldPoint[] ports)
            { Parameter = parameter; Station = station; Point = point; Ports = ports; }
        }
        public static Road[] SetLevel(MapDocument document, Road selected, double height, double? laneWidth = null, double tolerance = 0.01)
            =>SetLevels(document,new[]{selected},height,laneWidth,tolerance);
        public static Road[] SetLevels(MapDocument document,IEnumerable<Road> roadsToLevel,double height,double? laneWidth=null,double tolerance=0.01)
        {
            if (Math.Abs(Measurements.Finite(height, nameof(height))) > 10000) throw new ArgumentOutOfRangeException(nameof(height));
            Measurements.Positive(tolerance, nameof(tolerance));
            var selection=roadsToLevel.Distinct().ToArray();var ids=new HashSet<EntityId>(selection.Select(r=>r.Id));
            foreach(var selected in selection)if (!document.Entities.TryGetValue(selected.Id, out var stored) || !ReferenceEquals(stored, selected)) throw new ArgumentException("Nieaktualna droga do edycji.");
            if (laneWidth.HasValue) RoadAuthoring.ValidateParameters(laneWidth.Value, height);
            var sourceAnchors = selection.SelectMany(r=>Anchors(r,AlignmentTable.Build(r.Alignment,r.Elevation))).ToArray();
            var result=new List<Road>();
            foreach(var selected in selection)
            {
            var flat = new ReferenceAlignment(selected.Alignment.Segments.Select(s => s.Kind == SegmentKind.Line ?
                AlignmentSegment.Line(Flat(s.Start), Flat(s.End)) : AlignmentSegment.Bezier(Flat(s.Start), Flat(s.Control1), Flat(s.Control2), Flat(s.End))));
            var lanes = laneWidth.HasValue ? selected.Lanes.Select(l => l.IsMotorLane?l.WithWidth(laneWidth.Value):l) : selected.Lanes;
            result.Add(selected.With(alignment: flat,lanes: lanes,elevation: ElevationProfile.Constant(height)));
            }
            foreach (var road in document.Entities.Values.OfType<Road>())
            {
                if (ids.Contains(road.Id)) continue;
                var axis = AlignmentTable.Build(road.Alignment, road.Elevation);
                var anchors = Anchors(road, axis);
                var touching = anchors.Where(a => sourceAnchors.Any(b => Near(a.Point, b.Point) || a.Ports.Any(p => b.Ports.Any(q => Near(p, q))))).ToArray();
                if (touching.Length == 0) continue;
                var keys = new SortedDictionary<double, double>();
                foreach (var key in road.Elevation.Keys) keys[key.Station] = key.Height;
                // Unchanged geometric knots are boundary conditions: attached branches there must not move.
                foreach (var anchor in anchors) Put(anchor.Station, road.Elevation.HeightAt(anchor.Station));
                foreach (var anchor in touching) Put(anchor.Station, height - axis.AxisPoint(anchor.Parameter).Y);
                result.Add(road.With(elevation: new ElevationProfile(keys.Select(k =>
                {
                    bool changed=touching.Any(a=>Math.Abs(a.Station-k.Key)<1e-7);var d=axis.AxisDerivative(axis.ParameterAtStation(k.Key));double? slope=road.Elevation.Interpolation==ElevationInterpolation.Smooth?(double?)(changed?-d.Y/d.HorizontalLength:road.Elevation.SlopeAtSide(k.Key,true)):null;
                    return new ElevationKey(k.Key,k.Value,slope,road.Elevation.Interpolation==ElevationInterpolation.Smooth?(double?)(changed?-d.Y/d.HorizontalLength:road.Elevation.SlopeAtSide(k.Key,false)):null);
                }),road.Elevation.Interpolation)));
                void Put(double station, double value)
                {
                    foreach (var near in keys.Keys.Where(k => Math.Abs(k - station) < 1e-7).ToArray()) keys.Remove(near);
                    keys[station] = value;
                }
            }
            return result.ToArray();
            bool Near(WorldPoint a, WorldPoint b) => Vector3d.Between(a, b).Length <= tolerance;
        }
        private static WorldPoint Flat(WorldPoint point) => new WorldPoint(point.X, 0, point.Z);
        private static Anchor[] Anchors(Road road, AlignmentTable axis)
        {
            var result = new Anchor[road.Alignment.Segments.Count + 1];
            bool widthsKnown = road.Lanes.All(l => l.WidthMetres.Value.HasValue);
            for (int i = 0; i < result.Length; i++)
            {
                var point = axis.PointAt(i); var ports = Array.Empty<WorldPoint>();
                if (widthsKnown && (i == 0 || i == result.Length - 1))
                {
                    var tangent = axis.AxisDerivative(i); var right = new Vector3d(tangent.Z, 0, -tangent.X).Normalized;
                    var section=RoadCrossSection.At(road,axis.StationAtParameter(i),axis.Length);
                    var activePorts=new List<WorldPoint>();
                    for (int lane = 0; lane < road.Lanes.Count; lane++)
                    {
                        if(road.Lanes[lane].IsTrafficLane && section.Widths[lane]>0.05)activePorts.Add((right * section.Centre(lane)).AddTo(point));
                    }
                    ports=activePorts.ToArray();
                }
                result[i] = new Anchor(i, axis.StationAtParameter(i), point, ports);
            }
            return result;
        }
    }
}
