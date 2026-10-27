using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>Conservative road authoring bounds. A candidate is not a precise road hit.</summary>
    public sealed class RoadSpatialIndex
    {
        private MapDocument document;
        private readonly Dictionary<EntityId, Road> roads = new Dictionary<EntityId, Road>();
        public SpatialIndex<EntityId> Index { get; } = new SpatialIndex<EntityId>();
        public void Synchronize(MapDocument current)
        {
            if (ReferenceEquals(current, document)) return;
            foreach (var id in roads.Keys.Where(id => !current.Entities.TryGetValue(id, out var entity) || !(entity is Road)).ToArray()) { roads.Remove(id); Index.Remove(id); }
            foreach (var road in current.Entities.Values.OfType<Road>())
            {
                if (roads.TryGetValue(road.Id, out var previous) && ReferenceEquals(previous, road)) continue;
                var points = road.Alignment.Segments.SelectMany(s => new[] { s.Start, s.Control1, s.Control2, s.End }).ToArray();
                // Widths may still be unknown in a draft. This is a broad-phase fallback, not inferred authoring data.
                double margin = Math.Abs(road.LateralOffset)+road.Lanes.Sum(l => l.WidthProfile?.Keys.Max(k=>k.Width) ?? l.WidthMetres.Value ?? 3.5);
                Index.Upsert(road.Id, new Bounds3(new WorldPoint(points.Min(p => p.X) - margin, points.Min(p => p.Y) + road.Elevation.Keys.Min(k => k.Height), points.Min(p => p.Z) - margin),
                    new WorldPoint(points.Max(p => p.X) + margin, points.Max(p => p.Y) + road.Elevation.Keys.Max(k => k.Height), points.Max(p => p.Z) + margin)));
                roads[road.Id] = road;
            }
            document = current;
        }
    }
}
