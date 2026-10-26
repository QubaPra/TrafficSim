using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public readonly struct BuildAttachment
    {
        public readonly WorldPoint Point, AnchorPoint;
        public readonly EntityId? RoadId, LaneId;
        public readonly double Parameter;
        public readonly Vector3d? Tangent;
        public BuildAttachment(WorldPoint point, EntityId? roadId, double parameter, Vector3d? tangent = null, EntityId? laneId = null, WorldPoint? anchorPoint = null)
        { Point = point; AnchorPoint = anchorPoint ?? point; RoadId = roadId; LaneId = laneId; Parameter = parameter; Tangent = tangent; }
    }
    public sealed class RoadBuildProposal
    {
        public MapDocument Source { get; }
        public IReadOnlyList<(Road road, RoadGeometry geometry)> Roads { get; }
        public string Error { get; }
        public string Warning { get; }
        public bool Valid => Error == null;
        private RoadBuildProposal(MapDocument source, List<(Road, RoadGeometry)> roads, string error, string warning)
        { Source = source; Roads = roads.AsReadOnly(); Error = error; Warning = warning; }
        public static RoadBuildProposal Evaluate(MapDocument source, Func<CancellationToken, IEnumerable<Road>> create, CancellationToken cancellation, string warning = null)
        {
            var results = new List<(Road road, RoadGeometry geometry)>();
            try
            {
                cancellation.ThrowIfCancellationRequested();
                foreach (var road in create(cancellation))
                {
                    cancellation.ThrowIfCancellationRequested();
                    var geometry = RoadGeometry.Build(road, cancellation: cancellation);
                    if (!source.Area.Contains(geometry.Bounds.Min) || !source.Area.Contains(geometry.Bounds.Max)) throw new ArgumentException("Nawierzchnia wychodzi poza granice mapy.");
                    results.Add((road, geometry));
                }
                if (results.Count == 0) throw new ArgumentException("Brak zmian do zatwierdzenia.");
                return new RoadBuildProposal(source, results, null, warning);
            }
            catch (ArgumentException e) { return new RoadBuildProposal(source, new List<(Road, RoadGeometry)>(), e.Message, warning); }
        }
        public static IEnumerable<Road> Stroke(MapDocument document, WorldPoint[] knots, EntityId[] previousIds, EntityId nextId, Lane[] lanes,
            WorldPoint point, bool curve, BuildAttachment? first, BuildAttachment? target, Vector3d? initialTangent, CancellationToken cancellation)
        {
            var result = new Dictionary<EntityId, Road>(); var a = knots[knots.Length - 1];
            var start = new WorldPoint(a.X, 0, a.Z); var end = new WorldPoint(point.X, 0, point.Z);
            if (!curve)
            {
                var road = RoadAuthoring.Segment(nextId, "Droga", AlignmentSegment.Line(start, end), lanes, a.Y, point.Y, cancellation); result.Add(road.Id, road);
            }
            else
            {
                var previous = previousIds.Select(id => (Road)document.Entities[id]).ToArray();
                bool ownInterior = target?.RoadId != null && previousIds.Contains(target.Value.RoadId.Value) && Math.Abs(target.Value.Parameter - Math.Round(target.Value.Parameter)) > 0.001;
                if (ownInterior)
                {
                    var last = previous[previous.Length - 1];
                    var tangent = CurveMath.Derivative(last.Alignment.Segments[last.Alignment.Segments.Count - 1], 1).Normalized;
                    double arm = Vector3d.Between(start, end).Length / 3;
                    var segment = AlignmentSegment.Bezier(start, (tangent * arm).AddTo(start), CurveMath.Lerp(start, end, 2.0 / 3), end);
                    var road = RoadAuthoring.Segment(nextId, "Droga", segment, lanes, a.Y, point.Y, cancellation); result.Add(road.Id, road);
                }
                else
                    foreach (var road in RoadAuthoring.CurveThrough(knots.Concat(new[] { point }).ToArray(), previous, nextId, lanes,
                        initialTangent ?? first?.Tangent, target?.Tangent, cancellation)) result.Add(road.Id, road);
            }
            Attach(first); Attach(target); return result.Values;
            void Attach(BuildAttachment? attachment)
            {
                if (!attachment.HasValue || !attachment.Value.RoadId.HasValue) return;
                cancellation.ThrowIfCancellationRequested();
                var id = attachment.Value.RoadId.Value;
                var road = result.TryGetValue(id, out var changed) ? changed : (Road)document.Entities[id];
                var axis = AlignmentTable.Build(road.Alignment, road.Elevation, cancellation: cancellation);
                var updated = RoadAuthoring.InsertAnchor(road, axis.NearestParameter(attachment.Value.AnchorPoint));
                if (!ReferenceEquals(updated, road)) result[id] = updated;
            }
        }
    }
}
