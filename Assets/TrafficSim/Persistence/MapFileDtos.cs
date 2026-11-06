using System.Runtime.Serialization;

namespace TrafficSim.Persistence
{
    // File-only contracts. No Unity types, domain object graphs or CLR type names in the format.
    [DataContract]
    internal sealed class RoadSignDto
    {
        [DataMember(Name="id",Order=0)] public string Id;
        [DataMember(Name="road",Order=1)] public string Road;
        [DataMember(Name="station",Order=2)] public double Station;
        [DataMember(Name="direction",Order=3)] public string Direction;
        [DataMember(Name="kind",Order=4)] public string Kind;
        [DataMember(Name="end",Order=5)] public bool End;
    }
    [DataContract]
    internal sealed class MapFileDto
    {
        [DataMember(Name = "format", IsRequired = true, Order = 0)] public string Format;
        [DataMember(Name = "schemaVersion", IsRequired = true, Order = 1)] public int SchemaVersion;
        [DataMember(Name = "id", IsRequired = true, Order = 2)] public string Id;
        [DataMember(Name = "name", IsRequired = true, Order = 3)] public string Name;
        [DataMember(Name = "revision", IsRequired = true, Order = 4)] public long Revision;
        [DataMember(Name = "coordinates", IsRequired = true, Order = 5)] public CoordinatesDto Coordinates;
        [DataMember(Name = "roads", IsRequired = true, Order = 6)] public RoadDto[] Roads;
        [DataMember(Name = "connections", IsRequired = true, Order = 7)] public ConnectionDto[] Connections;
        [DataMember(Name = "speedLimits", IsRequired = true, Order = 8)] public SpeedLimitDto[] SpeedLimits;
        [DataMember(Name="crossings",Order=11)] public CrossingDto[] Crossings;
        [DataMember(Name="signalGroups",Order=12)] public SignalGroupDto[] SignalGroups;
        [DataMember(Name="signalHeads",Order=13)] public SignalHeadDto[] SignalHeads;
        [DataMember(Name="trafficBoundaries",Order=14)] public TrafficBoundaryDto[] TrafficBoundaries;
        [DataMember(Name="roadSigns",Order=15)] public RoadSignDto[] RoadSigns;
        [DataMember(Name = "area", Order = 9)] public AreaDto Area;
        [DataMember(Name = "junctions",Order=10)] public JunctionDto[] Junctions;
    }
    [DataContract]
    internal sealed class TrafficBoundaryDto
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="road",IsRequired=true)] public string Road;
        [DataMember(Name="end",IsRequired=true)] public string End;
        [DataMember(Name="name",IsRequired=true)] public string Name;
        [DataMember(Name="sourceWeight",IsRequired=true)] public double SourceWeight;
        [DataMember(Name="destinationWeight",IsRequired=true)] public double DestinationWeight;
    }
    [DataContract]
    internal sealed class SignalGroupDto
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="name",IsRequired=true)] public string Name;
        [DataMember(Name="kind",IsRequired=true)] public string Kind;
        [DataMember(Name="aspect",IsRequired=true)] public string Aspect;
    }
    [DataContract]
    internal sealed class SignalHeadDto
    {
        [DataMember(Name="rightArrowPresent",Order=8)] public bool RightArrowPresent;
        [DataMember(Name="rightArrowOn",Order=9)] public bool RightArrowOn;
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="kind",IsRequired=true)] public string Kind;
        [DataMember(Name="target",IsRequired=true)] public string Target;
        [DataMember(Name="stage",IsRequired=true)] public int Stage;
        [DataMember(Name="group")] public string Group;
        [DataMember(Name="aspect",IsRequired=true)] public string Aspect;
    }
    [DataContract]
    internal sealed class AreaDto
    {
        [DataMember(Name = "minX", IsRequired = true)] public double MinX;
        [DataMember(Name = "minZ", IsRequired = true)] public double MinZ;
        [DataMember(Name = "maxX", IsRequired = true)] public double MaxX;
        [DataMember(Name = "maxZ", IsRequired = true)] public double MaxZ;
    }
    [DataContract]
    internal sealed class CoordinatesDto
    {
        [DataMember(Name = "units", IsRequired = true)] public string Units;
        [DataMember(Name = "axes", IsRequired = true)] public string Axes;
        [DataMember(Name = "projectedCrs")] public string ProjectedCrs;
        [DataMember(Name = "projectedOriginMetres", IsRequired = true)] public PointDto ProjectedOriginMetres;
        [DataMember(Name = "verticalDatum")] public string VerticalDatum;
    }
    [DataContract]
    internal sealed class PointDto
    {
        [DataMember(Name = "x", IsRequired = true)] public double X;
        [DataMember(Name = "y", IsRequired = true)] public double Y;
        [DataMember(Name = "z", IsRequired = true)] public double Z;
    }
    [DataContract]
    internal sealed class ValueDto
    {
        [DataMember(Name = "value", IsRequired = true)] public double? Value;
        [DataMember(Name = "status", IsRequired = true)] public string Status;
        [DataMember(Name = "source")] public string Source;
    }
    [DataContract]
    internal sealed class SegmentDto
    {
        [DataMember(Name = "kind", IsRequired = true)] public string Kind;
        [DataMember(Name = "start", IsRequired = true)] public PointDto Start;
        [DataMember(Name = "control1", IsRequired = true)] public PointDto Control1;
        [DataMember(Name = "control2", IsRequired = true)] public PointDto Control2;
        [DataMember(Name = "end", IsRequired = true)] public PointDto End;
    }
    [DataContract]
    internal sealed class LaneDto
    {
        [DataMember(Name = "id", IsRequired = true)] public string Id;
        [DataMember(Name = "direction", IsRequired = true)] public string Direction;
        [DataMember(Name = "widthMetres", IsRequired = true)] public ValueDto WidthMetres;
        [DataMember(Name = "kind")] public string Kind;
        [DataMember(Name = "access")] public int Access;
        [DataMember(Name = "rightMarking")] public string RightMarking;
        [DataMember(Name = "turns")] public int Turns;
        [DataMember(Name = "carriageway")] public int Carriageway;
        [DataMember(Name = "widthProfile")] public WidthProfileDto WidthProfile;
    }
    [DataContract]
    internal sealed class RoadDto
    {
        [DataMember(Name = "id", IsRequired = true)] public string Id;
        [DataMember(Name = "name", IsRequired = true)] public string Name;
        [DataMember(Name = "segments", IsRequired = true)] public SegmentDto[] Segments;
        [DataMember(Name = "lanes", IsRequired = true)] public LaneDto[] Lanes;
        [DataMember(Name = "elevation")] public ElevationDto[] Elevation;
        [DataMember(Name = "elevationInterpolation")] public string ElevationInterpolation;
        [DataMember(Name = "anchor")] public string Anchor;
        [DataMember(Name = "lateralOffset")] public double LateralOffset;
        [DataMember(Name = "leftMarking")] public string LeftMarking;
        [DataMember(Name = "laneRelations")] public LaneRelationDto[] LaneRelations;
        [DataMember(Name = "physical")] public PhysicalDto Physical;
    }
    [DataContract]
    internal sealed class PhysicalDto
    {
        [DataMember(Name="deckThickness",IsRequired=true)] public double Thickness;
        [DataMember(Name="requiredClearance",IsRequired=true)] public double Clearance;
    }
    [DataContract]
    internal sealed class WidthProfileDto
    {
        [DataMember(Name="coordinate",IsRequired=true)] public string Coordinate;
        [DataMember(Name="keys",IsRequired=true)] public WidthKeyDto[] Keys;
    }
    [DataContract]
    internal sealed class WidthKeyDto
    {
        [DataMember(Name="position",IsRequired=true)] public double Position;
        [DataMember(Name="width",IsRequired=true)] public double Width;
    }
    [DataContract]
    internal sealed class LaneRelationDto
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="from",IsRequired=true)] public string From;
        [DataMember(Name="to",IsRequired=true)] public string To;
        [DataMember(Name="kind",IsRequired=true)] public string Kind;
        [DataMember(Name="start",IsRequired=true)] public double Start;
        [DataMember(Name="end",IsRequired=true)] public double End;
    }
    [DataContract]
    internal sealed class ElevationDto
    {
        [DataMember(Name = "station", IsRequired = true)] public double Station;
        [DataMember(Name = "height", IsRequired = true)] public double Height;
        [DataMember(Name="incomingSlope")] public double? IncomingSlope;
        [DataMember(Name="outgoingSlope")] public double? OutgoingSlope;
    }
    [DataContract]
    internal sealed class EndpointDto
    {
        [DataMember(Name = "roadId", IsRequired = true)] public string RoadId;
        [DataMember(Name = "laneId", IsRequired = true)] public string LaneId;
        [DataMember(Name = "end", IsRequired = true)] public string End;
    }
    [DataContract]
    internal sealed class ConnectionDto
    {
        [DataMember(Name = "id", IsRequired = true)] public string Id;
        [DataMember(Name = "from", IsRequired = true)] public EndpointDto From;
        [DataMember(Name = "to", IsRequired = true)] public EndpointDto To;
    }
    [DataContract]
    internal sealed class SpeedLimitDto
    {
        [DataMember(Name = "id", IsRequired = true)] public string Id;
        [DataMember(Name = "roadId", IsRequired = true)] public string RoadId;
        [DataMember(Name = "laneId")] public string LaneId;
        [DataMember(Name = "stationMetres", IsRequired = true)] public double StationMetres;
        [DataMember(Name = "metresPerSecond", IsRequired = true)] public ValueDto MetresPerSecond;
        [DataMember(Name="kind")] public string Kind;
        [DataMember(Name="direction")] public string Direction;
        [DataMember(Name="visualAlong")] public double VisualAlong;
        [DataMember(Name="visualSide")] public double VisualSide;
        [DataMember(Name="showNumber")] public bool? ShowNumber;
    }
    [DataContract]
    internal sealed class JunctionDto
    {
        [DataMember(Name="boundaryDriven",IsRequired=false)] public bool BoundaryDriven;
        [DataMember(Name="controls")] public JunctionControlDto[] Controls;
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="centre",IsRequired=true)] public PointDto Centre;
        [DataMember(Name="radius",IsRequired=true)] public double Radius;
        [DataMember(Name="approachLength",IsRequired=true)] public double ApproachLength;
        [DataMember(Name="laneWidth",IsRequired=true)] public double LaneWidth;
        [DataMember(Name="lanesPerDirection",IsRequired=true)] public int LanesPerDirection;
        [DataMember(Name="yawDegrees",IsRequired=true)] public double YawDegrees;
        [DataMember(Name="arms",IsRequired=true)] public string[] Arms;
        [DataMember(Name="movements",IsRequired=true)] public MovementDto[] Movements;
        [DataMember(Name="approaches")] public ApproachDto[] Approaches;
        [DataMember(Name="corners")] public CornerDto[] Corners;
        [DataMember(Name="islands")] public IslandDto[] Islands;
        [DataMember(Name="roundabout")] public RoundaboutDto Roundabout;
    }
    [DataContract]
    internal sealed class ApproachDto
    {
        [DataMember(Name="angleDegrees",IsRequired=true)] public double Angle;
        [DataMember(Name="distance",IsRequired=true)] public double Distance;
        [DataMember(Name="length",IsRequired=true)] public double Length;
        [DataMember(Name="incoming",IsRequired=true)] public int Incoming;
        [DataMember(Name="outgoing",IsRequired=true)] public int Outgoing;
        [DataMember(Name="laneWidth",IsRequired=true)] public double Width;
        [DataMember(Name="leftShoulder",IsRequired=true)] public double Left;
        [DataMember(Name="rightShoulder",IsRequired=true)] public double Right;
        [DataMember(Name="offsetX",IsRequired=true)] public double OffsetX;
        [DataMember(Name="offsetZ",IsRequired=true)] public double OffsetZ;
        [DataMember(Name="deflectionDegrees",EmitDefaultValue=false)] public double Deflection;
        [DataMember(Name="splitterWidth",EmitDefaultValue=false)] public double SplitterWidth;
        [DataMember(Name="splitterLength",EmitDefaultValue=false)] public double SplitterLength;
        [DataMember(Name="splitterKind",EmitDefaultValue=false)] public string SplitterKind;
    }
    [DataContract]
    internal sealed class MovementDto
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="from",IsRequired=true)] public EndpointDto From;
        [DataMember(Name="to",IsRequired=true)] public EndpointDto To;
        [DataMember(Name="turn",IsRequired=true)] public string Turn;
        [DataMember(Name="enabled",IsRequired=true)] public bool Enabled;
        [DataMember(Name="path",IsRequired=true)] public SegmentDto[] Path;
        [DataMember(Name="manualConnection")] public bool ManualConnection;
        [DataMember(Name="manualPath")] public bool ManualPath;
    }
    [DataContract]
    internal sealed class CornerDto
    {
        [DataMember(Name="fromArm",IsRequired=true)] public string From;
        [DataMember(Name="toArm",IsRequired=true)] public string To;
        [DataMember(Name="firstX",IsRequired=true)] public double FirstX;
        [DataMember(Name="firstZ",IsRequired=true)] public double FirstZ;
        [DataMember(Name="secondX",IsRequired=true)] public double SecondX;
        [DataMember(Name="secondZ",IsRequired=true)] public double SecondZ;
    }
    [DataContract]
    internal sealed class IslandDto
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="kind",IsRequired=true)] public string Kind;
        [DataMember(Name="height",IsRequired=true)] public double Height;
        [DataMember(Name="access",IsRequired=true)] public int Access;
        [DataMember(Name="contour",IsRequired=true)] public PointDto[] Contour;
    }
    [DataContract]
    internal sealed class RoundaboutDto
    {
        [DataMember(Name="flushPorts",IsRequired=false)] public bool FlushPorts;
        [DataMember(IsRequired=true)] public double IslandRadius;
        [DataMember(IsRequired=true)] public double LaneWidth;
        [DataMember(IsRequired=true)] public double ApronWidth;
        [DataMember(IsRequired=true)] public double ApronHeight;
        [DataMember(IsRequired=true)] public double Shoulder;
        [DataMember(IsRequired=true)] public int Access;
        [DataMember(IsRequired=true)] public string Central;
        [DataMember(IsRequired=true)] public string Apron;
        [DataMember(IsRequired=true)] public RingSectionDto[] Sections;
        [DataMember] public int LaneCount;
        [DataMember] public RoundLaneChangeDto[] Changes;
        [DataMember] public RoundBypassDto[] Bypasses;
        [DataMember] public RoundShapeDto Shape;
        [DataMember(Name="transit",EmitDefaultValue=false)] public RoundTransitDto Transit;
        [DataMember(Name="splitterIslands",EmitDefaultValue=false)] public bool SplitterIslands;
        [DataMember(Name="splitterWidth",EmitDefaultValue=false)] public double SplitterWidth;
        [DataMember(Name="splitterLength",EmitDefaultValue=false)] public double SplitterLength;
        [DataMember(Name="splitterKind",EmitDefaultValue=false)] public string SplitterKind;
        [DataMember(Name="approachDeflection",EmitDefaultValue=false)] public double ApproachDeflection;
        [DataMember(Name="splitterIslandIds",EmitDefaultValue=false)] public string[] SplitterIslandsList;
        [DataMember(Name="turbineSeparators",EmitDefaultValue=false)] public bool TurbineSeparators;
        [DataMember(Name="turbineSeparatorKind",EmitDefaultValue=false)] public string TurbineSeparatorKind;
        [DataMember(Name="turbineSeparatorIds",EmitDefaultValue=false)] public string[] TurbineSeparatorIds;
        [DataMember(Name="controlMode",EmitDefaultValue=false)] public string ControlMode;
    }
    [DataContract]
    internal sealed class RoundShapeDto
    {
        [DataMember(IsRequired=true)] public double X;
        [DataMember(IsRequired=true)] public double Z;
        [DataMember(IsRequired=true)] public double Rotation;
        [DataMember(IsRequired=true)] public double[] Radii;
        [DataMember(Name="squareness",EmitDefaultValue=false)] public double Squareness;
        [DataMember(Name="turboArms",EmitDefaultValue=false)] public int TurboArms;
        [DataMember(Name="turboStep",EmitDefaultValue=false)] public double TurboStep;
    }
    [DataContract]
    internal sealed class RoundTransitDto
    {
        [DataMember(Name="enabled",IsRequired=true)] public bool Enabled;
        [DataMember(Name="angle",IsRequired=true)] public double Angle;
        [DataMember(Name="width",IsRequired=true)] public double Width;
    }
    [DataContract]
    internal sealed class RingSectionDto
    {
        [DataMember(IsRequired=true)] public string Road;
        [DataMember(IsRequired=true)] public string Approach;
        [DataMember(IsRequired=true)] public bool Entry;
    }
    [DataContract]
    internal sealed class RoundLaneChangeDto
    {
        [DataMember(IsRequired=true)] public string Id;
        [DataMember(IsRequired=true)] public string Road;
        [DataMember(IsRequired=true)] public string From;
        [DataMember(IsRequired=true)] public string To;
        [DataMember(IsRequired=true)] public bool Enabled;
        [DataMember(IsRequired=true)] public double Start;
        [DataMember(IsRequired=true)] public double End;
    }
    [DataContract]
    internal sealed class RoundBypassDto
    {
        [DataMember(IsRequired=true)] public string Id;
        [DataMember(IsRequired=true)] public string From;
        [DataMember(IsRequired=true)] public string To;
    }
    [DataContract]
    internal sealed class JunctionControlDto
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="approach",IsRequired=true)] public string Approach;
        [DataMember(Name="lane")] public string Lane;
        [DataMember(Name="priority",IsRequired=true)] public string Priority;
        [DataMember(Name="stopSetback")] public double? StopSetback;
        [DataMember(Name="signOffset")] public double SignOffset;
    }
    [DataContract]
    internal sealed class CrossingDto
    {
        [DataMember(Name="id",IsRequired=true)] public string Id;
        [DataMember(Name="road",IsRequired=true)] public string Road;
        [DataMember(Name="station",IsRequired=true)] public double Station;
        [DataMember(Name="width",IsRequired=true)] public double Width;
        [DataMember(Name="refuge",IsRequired=true)] public bool Refuge;
    }
}
