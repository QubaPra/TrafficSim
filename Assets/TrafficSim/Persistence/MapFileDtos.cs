using System.Runtime.Serialization;

namespace TrafficSim.Persistence
{
    // File-only contracts. No Unity types, domain object graphs or CLR type names in the format.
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
        [DataMember(Name = "area", Order = 9)] public AreaDto Area;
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
        [DataMember(Name = "anchor")] public string Anchor;
        [DataMember(Name = "lateralOffset")] public double LateralOffset;
        [DataMember(Name = "leftMarking")] public string LeftMarking;
        [DataMember(Name = "laneRelations")] public LaneRelationDto[] LaneRelations;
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
    }
}
