using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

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
                {
                    foreach (var lane in road.Lanes)
                        if (!ids.Add(lane.Id)) throw new ArgumentException("Duplicate lane identity: " + lane.Id);
                    foreach(var relation in road.LaneRelations)
                    {
                        if(!ids.Add(relation.Id)) throw new ArgumentException("Duplicate relation identity.");
                        if(!road.Lanes.Any(l=>l.Id==relation.From)||!road.Lanes.Any(l=>l.Id==relation.To)) throw new ArgumentException("Missing lane in lane relation.");
                        var a=road.Lanes.First(l=>l.Id==relation.From); var b=road.Lanes.First(l=>l.Id==relation.To);
                        if(!a.IsTrafficLane || !b.IsTrafficLane || a.Direction!=b.Direction) throw new ArgumentException("Invalid lane relation direction/access.");
                        if((a.Access&b.Access)==VehicleAccess.None) throw new ArgumentException("Lane relation has no common vehicle access.");
                    }
                }
                if(entity is Junction junction){foreach(var movement in junction.Movements)if(!ids.Add(movement.Id))throw new ArgumentException("Duplicate junction movement identity.");foreach(var control in junction.Controls)if(!ids.Add(control.Id))throw new ArgumentException("Duplicate junction control identity.");}
                if (!(entity is Road) && !(entity is LaneConnection) && !(entity is SpeedLimit) && !(entity is Junction) && !(entity is PedestrianCrossing) && !(entity is SignalHead) && !(entity is SignalGroup) && !(entity is TrafficBoundary) && !(entity is RoadSign))
                    throw new ArgumentException("Unsupported map entity: " + entity.GetType().Name);
            }
            var owned=new HashSet<EntityId>();var roads=entities.Values.OfType<Road>().ToDictionary(r=>r.Id);
            foreach(var junction in entities.Values.OfType<Junction>())
            {foreach(var arm in junction.OwnedRoads)if(!owned.Add(arm))throw new ArgumentException("Road belongs to two junctions.");JunctionRules.ValidateReferences(junction,roads);}
            var ends=new HashSet<(EntityId,RoadEnd)>();foreach(var boundary in entities.Values.OfType<TrafficBoundary>()){ResolveRoad(entities,boundary.RoadId);if(!ends.Add((boundary.RoadId,boundary.End)))throw new ArgumentException("Ten koniec ma już punkt ruchu.");}
            foreach(var sign in entities.Values.OfType<RoadSign>())ResolveRoad(entities,sign.RoadId);
            TrafficSignals.Validate(entities);
            var junctionArms=entities.Values.OfType<Junction>().SelectMany(j=>j.Arms).ToHashSet();
            foreach(var junction in entities.Values.OfType<Junction>().Where(j=>j.Roundabout!=null))RoundaboutGenerator.ValidateConnections(junction,entities.Values.OfType<LaneConnection>(),roads);
            foreach (var entity in entities.Values)
            {
                if (entity is LaneConnection connection)
                {
                    if(connection.From.End==RoadEnd.Start&&junctionArms.Contains(connection.From.RoadId)||connection.To.End==RoadEnd.Start&&junctionArms.Contains(connection.To.RoadId))throw new ArgumentException("Junction inner ports use explicit junction movements.");
                    var from = ResolveLane(entities, connection.From.RoadId, connection.From.LaneId);
                    var to = ResolveLane(entities, connection.To.RoadId, connection.To.LaneId);
                    bool fromExit = (from.Direction == LaneDirection.AlongAlignment) == (connection.From.End == RoadEnd.End);
                    bool toExit = (to.Direction == LaneDirection.AlongAlignment) == (connection.To.End == RoadEnd.End);
                    if (!fromExit || toExit) throw new ArgumentException("A connection must run from a lane exit to a lane entry.");
                    if(!from.IsTrafficLane || !to.IsTrafficLane) throw new ArgumentException("A connection references a non-traffic lane.");
                    if((from.Access & to.Access)==VehicleAccess.None) throw new ArgumentException("A connection has no common vehicle access.");
                    CheckActive(entities,connection.From,from); CheckActive(entities,connection.To,to);
                }
                if(entity is PedestrianCrossing crossing)ResolveRoad(entities,crossing.RoadId);
                if (entity is SpeedLimit rule)
                {
                    ResolveRoad(entities, rule.RoadId);
                    if (rule.LaneId.HasValue){var lane=ResolveLane(entities, rule.RoadId, rule.LaneId.Value);if(rule.Direction.HasValue&&lane.Direction!=rule.Direction.Value)throw new ArgumentException("Reguła i wybrany pas mają różne kierunki.");}
                }
            }
        }
        private static void CheckActive(Dictionary<EntityId,MapEntity> entities,LaneEndpoint endpoint,Lane lane)
        {
            if(!lane.WidthMetres.Value.HasValue) return;
            var road=ResolveRoad(entities,endpoint.RoadId);
            double length=lane.WidthProfile!=null && lane.WidthProfile.Coordinate!=WidthCoordinate.RoadFraction ? AlignmentTable.Build(road.Alignment,road.Elevation).Length : 1;
            if(lane.WidthAt(endpoint.End==RoadEnd.Start?0:length,length)<0.05) throw new ArgumentException("Connection references an inactive lane end.");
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
