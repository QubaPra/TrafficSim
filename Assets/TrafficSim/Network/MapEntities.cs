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
        public LaneKind Kind { get; }
        public VehicleAccess Access { get; }
        public BoundaryMarking RightMarking { get; }
        public LaneTurns Turns { get; }
        public LaneWidthProfile WidthProfile { get; }
        public int Carriageway { get; }
        public bool IsTrafficLane => Kind != LaneKind.Median && Kind != LaneKind.Sidewalk && Kind != LaneKind.SharedPath && Kind != LaneKind.Shoulder && Kind != LaneKind.EmergencyLane && Access != VehicleAccess.None;
        public bool IsMotorLane => IsTrafficLane && Kind != LaneKind.Cycleway;
        public bool IsRoadside => Kind == LaneKind.Sidewalk || Kind == LaneKind.Cycleway || Kind == LaneKind.SharedPath || Kind == LaneKind.Shoulder || Kind == LaneKind.EmergencyLane;
        public Lane(EntityId id, LaneDirection direction, MeasuredValue widthMetres, LaneKind kind = LaneKind.Driving,
            VehicleAccess access = VehicleAccess.All, BoundaryMarking rightMarking = BoundaryMarking.Solid,
            LaneTurns turns = LaneTurns.Straight, LaneWidthProfile widthProfile = null, int carriageway = 0)
        {
            if (id.IsEmpty) throw new ArgumentException("A lane needs an identity.");
            if (!Enum.IsDefined(typeof(LaneDirection), direction)) throw new ArgumentOutOfRangeException(nameof(direction));
            WidthMetres = widthMetres ?? throw new ArgumentNullException(nameof(widthMetres));
            if (widthMetres.Value.HasValue) Measurements.Positive(widthMetres.Value.Value, nameof(widthMetres));
            Id = id; Direction = direction;
            if (!Enum.IsDefined(typeof(LaneKind), kind) || !Enum.IsDefined(typeof(BoundaryMarking), rightMarking) || ((int)access & ~31) != 0 || ((int)turns & ~15) != 0 || carriageway < 0) throw new ArgumentException("Niepoprawne ustawienia pasa.");
            if (kind == LaneKind.Median && access != VehicleAccess.None) throw new ArgumentException("Separator nie jest pasem ruchu.");
            Kind = kind; Access = access; RightMarking = rightMarking; Turns = turns; WidthProfile = widthProfile; Carriageway = carriageway;
        }
        public double WidthAt(double station, double length) => WidthProfile?.At(station, length) ?? WidthMetres.Value ?? throw new ArgumentException("Nieznana szerokość pasa.");
        public Lane WithWidth(double width) => new Lane(Id, Direction, new MeasuredValue(width, DataStatus.Manual), Kind, Access, RightMarking, Turns,
            WidthProfile == null ? null : WidthProfile.Scale(width / (WidthMetres.Value ?? width)), Carriageway);
    }

    /// <summary>Immutable authoring road with stable lane identities and a station-evaluated cross-section.</summary>
    public sealed class Road : MapEntity
    {
        public string Name { get; }
        public ReferenceAlignment Alignment { get; }
        public IReadOnlyList<Lane> Lanes { get; }
        public ElevationProfile Elevation { get; }
        public CrossSectionAnchor Anchor { get; }
        public double LateralOffset { get; }
        public BoundaryMarking LeftMarking { get; }
        public IReadOnlyList<LaneRelation> LaneRelations { get; }
        public RoadPhysicalProfile Physical { get; }
        public Road(EntityId id, string name, ReferenceAlignment alignment, IEnumerable<Lane> lanes, ElevationProfile elevation = null,
            CrossSectionAnchor anchor = CrossSectionAnchor.Centre, double lateralOffset = 0, BoundaryMarking leftMarking = BoundaryMarking.Solid, IEnumerable<LaneRelation> laneRelations = null,RoadPhysicalProfile physical=null) : base(id)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Alignment = alignment ?? throw new ArgumentNullException(nameof(alignment));
            Elevation = elevation ?? ElevationProfile.Constant(0);
            var copy = (lanes ?? throw new ArgumentNullException(nameof(lanes))).ToArray();
            if (copy.Length == 0 || copy.Any(l => l == null)) throw new ArgumentException("A road needs lanes.");
            Lanes = Array.AsReadOnly(copy);
            if (!Enum.IsDefined(typeof(CrossSectionAnchor), anchor) || !Enum.IsDefined(typeof(BoundaryMarking), leftMarking)) throw new ArgumentException("Niepoprawny przekrój.");
            Anchor = anchor; LateralOffset = Measurements.Finite(lateralOffset, nameof(lateralOffset)); LeftMarking = leftMarking;
            var relations = (laneRelations ?? Array.Empty<LaneRelation>()).ToArray();
            if (relations.Any(r => r == null)) throw new ArgumentException("Pusta relacja pasa.");
            LaneRelations = Array.AsReadOnly(relations);
            Physical=physical??RoadPhysicalProfile.Default;
        }
        public Road With(ReferenceAlignment alignment = null, IEnumerable<Lane> lanes = null, ElevationProfile elevation = null,
            CrossSectionAnchor? anchor = null, double? lateralOffset = null, BoundaryMarking? leftMarking = null, IEnumerable<LaneRelation> laneRelations = null,RoadPhysicalProfile physical=null) =>
            new Road(Id, Name, alignment ?? Alignment, lanes ?? Lanes, elevation ?? Elevation, anchor ?? Anchor, lateralOffset ?? LateralOffset, leftMarking ?? LeftMarking, laneRelations ?? LaneRelations,physical??Physical);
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
    public enum SpeedRuleKind { Limit, End }
    public sealed class SpeedLimit : MapEntity
    {
        public EntityId RoadId { get; }
        public EntityId? LaneId { get; }
        public double StationMetres { get; }
        public MeasuredValue MetresPerSecond { get; }
        public SpeedRuleKind Kind { get; }
        public LaneDirection? Direction { get; }
        public double VisualAlong { get; }
        public double VisualSide { get; }
        public bool ShowNumber { get; }
        public SpeedLimit WithAnchor(EntityId road,EntityId? lane,double station,bool reverse=false)=>new SpeedLimit(Id,road,lane,station,MetresPerSecond,Kind,reverse&&Direction.HasValue?(Direction==LaneDirection.AlongAlignment?LaneDirection.AgainstAlignment:LaneDirection.AlongAlignment):Direction,VisualAlong,VisualSide,ShowNumber);
        public SpeedLimit(EntityId id, EntityId roadId, EntityId? laneId, double stationMetres, MeasuredValue metresPerSecond,SpeedRuleKind kind=SpeedRuleKind.Limit,LaneDirection? direction=null,double visualAlong=0,double visualSide=0,bool showNumber=true) : base(id)
        {
            if (roadId.IsEmpty || (laneId.HasValue && laneId.Value.IsEmpty)) throw new ArgumentException("Invalid rule reference.");
            if (Measurements.Finite(stationMetres, nameof(stationMetres)) < 0) throw new ArgumentOutOfRangeException(nameof(stationMetres));
            MetresPerSecond = metresPerSecond ?? throw new ArgumentNullException(nameof(metresPerSecond));
            if (metresPerSecond.Value.HasValue) Measurements.Positive(metresPerSecond.Value.Value, nameof(metresPerSecond));
            if(!Enum.IsDefined(typeof(SpeedRuleKind),kind)||direction.HasValue&&!Enum.IsDefined(typeof(LaneDirection),direction.Value))throw new ArgumentException("Unsupported speed rule.");
            if(Math.Abs(Measurements.Finite(visualAlong,nameof(visualAlong)))>1000||Measurements.Finite(visualSide,nameof(visualSide))<0||visualSide>1000)throw new ArgumentException("Przesunięcie grafiki: wzdłuż ±1000 m, na bok 0–1000 m.");
            Kind=kind;ShowNumber=showNumber;Direction=direction;VisualAlong=visualAlong;VisualSide=visualSide;
            RoadId = roadId; LaneId = laneId; StationMetres = stationMetres;
        }
    }
}
