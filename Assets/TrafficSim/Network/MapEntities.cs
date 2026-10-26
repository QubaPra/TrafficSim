using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public abstract class MapEntity
    {
        public EntityId Id { get; }
        protected MapEntity(EntityId id)
        {
            if (id.IsEmpty) throw new ArgumentException("An entity needs an identity.", nameof(id));
            Id = id;
        }
    }

    public enum LaneDirection { AlongAlignment, AgainstAlignment }
    public enum RoadEnd { Start, End }

    public sealed class Lane
    {
        public EntityId Id { get; }
        public LaneDirection Direction { get; }
        public MeasuredValue WidthMetres { get; }
        public Lane(EntityId id, LaneDirection direction, MeasuredValue widthMetres)
        {
            if (id.IsEmpty) throw new ArgumentException("A lane needs an identity.");
            if (!Enum.IsDefined(typeof(LaneDirection), direction)) throw new ArgumentOutOfRangeException(nameof(direction));
            WidthMetres = widthMetres ?? throw new ArgumentNullException(nameof(widthMetres));
            if (widthMetres.Value.HasValue) Measurements.Positive(widthMetres.Value.Value, nameof(widthMetres));
            Id = id; Direction = direction;
        }
    }

    /// <summary>E1 supports a constant cross-section. Station-based sections arrive in E5 via a schema migration.</summary>
    public sealed class Road : MapEntity
    {
        public string Name { get; }
        public ReferenceAlignment Alignment { get; }
        public IReadOnlyList<Lane> Lanes { get; }
        public ElevationProfile Elevation { get; }
        public Road(EntityId id, string name, ReferenceAlignment alignment, IEnumerable<Lane> lanes, ElevationProfile elevation = null) : base(id)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Alignment = alignment ?? throw new ArgumentNullException(nameof(alignment));
            Elevation = elevation ?? ElevationProfile.Constant(0);
            var copy = (lanes ?? throw new ArgumentNullException(nameof(lanes))).ToArray();
            if (copy.Length == 0 || copy.Any(l => l == null)) throw new ArgumentException("A road needs lanes.");
            Lanes = Array.AsReadOnly(copy);
        }
    }

    public sealed class LaneEndpoint
    {
        public EntityId RoadId { get; }
        public EntityId LaneId { get; }
        public RoadEnd End { get; }
        public LaneEndpoint(EntityId roadId, EntityId laneId, RoadEnd end)
        {
            if (roadId.IsEmpty || laneId.IsEmpty) throw new ArgumentException("Endpoint references cannot be empty.");
            if (!Enum.IsDefined(typeof(RoadEnd), end)) throw new ArgumentOutOfRangeException(nameof(end));
            RoadId = roadId; LaneId = laneId; End = end;
        }
    }

    /// <summary>Explicit directed reference; junction geometry/validation is a later stage.</summary>
    public sealed class LaneConnection : MapEntity
    {
        public LaneEndpoint From { get; }
        public LaneEndpoint To { get; }
        public LaneConnection(EntityId id, LaneEndpoint from, LaneEndpoint to) : base(id)
        {
            From = from ?? throw new ArgumentNullException(nameof(from));
            To = to ?? throw new ArgumentNullException(nameof(to));
        }
    }

    /// <summary>Speed rule anchor along horizontal reference distance s, independent of a visual sign.</summary>
    public sealed class SpeedLimit : MapEntity
    {
        public EntityId RoadId { get; }
        public EntityId? LaneId { get; }
        public double StationMetres { get; }
        public MeasuredValue MetresPerSecond { get; }
        public SpeedLimit(EntityId id, EntityId roadId, EntityId? laneId, double stationMetres, MeasuredValue metresPerSecond) : base(id)
        {
            if (roadId.IsEmpty || (laneId.HasValue && laneId.Value.IsEmpty)) throw new ArgumentException("Invalid rule reference.");
            if (Measurements.Finite(stationMetres, nameof(stationMetres)) < 0) throw new ArgumentOutOfRangeException(nameof(stationMetres));
            MetresPerSecond = metresPerSecond ?? throw new ArgumentNullException(nameof(metresPerSecond));
            if (metresPerSecond.Value.HasValue) Measurements.Positive(metresPerSecond.Value.Value, nameof(metresPerSecond));
            RoadId = roadId; LaneId = laneId; StationMetres = stationMetres;
        }
    }
}
