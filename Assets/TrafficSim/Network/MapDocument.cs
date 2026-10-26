using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Network
{
    /// <summary>A synthetic local frame needs no invented geolocation. CRS identifies a future projected metre-based frame.</summary>
    public sealed class MapCoordinates
    {
        public string ProjectedCrs { get; }
        public WorldPoint ProjectedOriginMetres { get; }
        public string VerticalDatum { get; }
        public MapCoordinates(string projectedCrs = null, WorldPoint projectedOriginMetres = default, string verticalDatum = null)
        {
            ProjectedCrs = projectedCrs;
            ProjectedOriginMetres = projectedOriginMetres;
            VerticalDatum = verticalDatum;
        }
    }

    /// <summary>Immutable authoring snapshot. Revisions increase on every published edit, including undo/redo.</summary>
    public sealed class MapDocument
    {
        public EntityId Id { get; }
        public string Name { get; }
        public long Revision { get; }
        public MapCoordinates Coordinates { get; }
        public MapArea Area { get; }
        public IReadOnlyDictionary<EntityId, MapEntity> Entities { get; }

        public MapDocument(EntityId id, string name, MapCoordinates coordinates, IEnumerable<MapEntity> entities, long revision = 0, MapArea area = null)
        {
            if (id.IsEmpty) throw new ArgumentException("A map needs an identity.");
            if (revision < 0) throw new ArgumentOutOfRangeException(nameof(revision));
            Id = id; Name = name ?? throw new ArgumentNullException(nameof(name));
            Coordinates = coordinates ?? throw new ArgumentNullException(nameof(coordinates));
            Area = area ?? MapArea.Default;
            Revision = revision;
            var copy = new Dictionary<EntityId, MapEntity>();
            foreach (var entity in entities ?? throw new ArgumentNullException(nameof(entities)))
            {
                if (entity == null) throw new ArgumentException("Null map entity.");
                copy.Add(entity.Id, entity);
            }
            Validate(copy, id);
            Entities = new ReadOnlyDictionary<EntityId, MapEntity>(copy);
        }

        public static MapDocument Create(string name) => new MapDocument(EntityId.New(), name, new MapCoordinates(), Array.Empty<MapEntity>());
        public MapDocument WithEntities(IEnumerable<MapEntity> entities, long revision) => new MapDocument(Id, Name, Coordinates, entities, revision, Area);
        public MapDocument WithArea(MapArea area, long revision) => new MapDocument(Id, Name, Coordinates, Entities.Values, revision, area ?? throw new ArgumentNullException(nameof(area)));

        private static void Validate(Dictionary<EntityId, MapEntity> entities, EntityId mapId)
        {
            var ids = new HashSet<EntityId> { mapId };
            foreach (var entity in entities.Values)
            {
                if (!ids.Add(entity.Id)) throw new ArgumentException("Duplicate identity: " + entity.Id);
                if (entity is Road road)
                    foreach (var lane in road.Lanes)
                        if (!ids.Add(lane.Id)) throw new ArgumentException("Duplicate lane identity: " + lane.Id);
                if (!(entity is Road) && !(entity is LaneConnection) && !(entity is SpeedLimit))
                    throw new ArgumentException("Unsupported map entity: " + entity.GetType().Name);
            }
            foreach (var entity in entities.Values)
            {
                if (entity is LaneConnection connection)
                {
                    var from = ResolveLane(entities, connection.From.RoadId, connection.From.LaneId);
                    var to = ResolveLane(entities, connection.To.RoadId, connection.To.LaneId);
                    bool fromExit = (from.Direction == LaneDirection.AlongAlignment) == (connection.From.End == RoadEnd.End);
                    bool toExit = (to.Direction == LaneDirection.AlongAlignment) == (connection.To.End == RoadEnd.End);
                    if (!fromExit || toExit) throw new ArgumentException("A connection must run from a lane exit to a lane entry.");
                }
                if (entity is SpeedLimit rule)
                {
                    ResolveRoad(entities, rule.RoadId);
                    if (rule.LaneId.HasValue) ResolveLane(entities, rule.RoadId, rule.LaneId.Value);
                }
            }
        }
        private static Road ResolveRoad(Dictionary<EntityId, MapEntity> entities, EntityId id)
        {
            if (!entities.TryGetValue(id, out var entity) || !(entity is Road road))
                throw new ArgumentException("Missing referenced road: " + id);
            return road;
        }
        private static Lane ResolveLane(Dictionary<EntityId, MapEntity> entities, EntityId roadId, EntityId laneId) =>
            ResolveRoad(entities, roadId).Lanes.FirstOrDefault(l => l.Id == laneId)
            ?? throw new ArgumentException("Missing lane on referenced road: " + laneId);
    }
}
