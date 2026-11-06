using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;

namespace TrafficSim.Persistence
{
    public static class MapJson
    {
        public const int CurrentSchemaVersion = 22;
        public const string Format = "TrafficSim.Map";

        private static DataContractJsonSerializer Serializer() => new DataContractJsonSerializer(typeof(MapFileDto),
            new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = int.MaxValue });

        public static string Serialize(MapDocument document)
        {
            if (document == null) throw new ArgumentNullException(nameof(document));
            using (var stream = new MemoryStream())
            {
                Serializer().WriteObject(stream, ToDto(document));
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        public static MapDocument Deserialize(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    var dto = (MapFileDto)Serializer().ReadObject(stream);
                    return FromDto(MapSchema.Upgrade(dto));
                }
            }
            catch (Exception exception) when (exception is SerializationException || exception is ArgumentException || exception is FormatException || exception is InvalidOperationException || exception is OverflowException)
            {
                throw new InvalidDataException("The map is malformed or contains invalid references or values.", exception);
            }
        }

        /// <summary>Write beside the target, then replace it. A failed serialization never truncates the old map.</summary>
        public static void Save(string path, MapDocument document)
        {
            string json = Serialize(document);
            string fullPath = Path.GetFullPath(path);
            string temporaryPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(json);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(fullPath)) File.Replace(temporaryPath, fullPath, null);
                else File.Move(temporaryPath, fullPath);
            }
            finally
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
        }
        public static MapDocument Load(string path) => Deserialize(File.ReadAllText(path, Encoding.UTF8));

        private static MapFileDto ToDto(MapDocument map) => new MapFileDto
        {
            Format = Format, SchemaVersion = CurrentSchemaVersion, Id = map.Id.ToString(), Name = map.Name, Revision = map.Revision,
            Area = new AreaDto { MinX = map.Area.MinX, MinZ = map.Area.MinZ, MaxX = map.Area.MaxX, MaxZ = map.Area.MaxZ },
            Coordinates = new CoordinatesDto
            {
                Units = "metres-seconds-radians", Axes = "X-right,Y-up,Z-forward",
                ProjectedCrs = map.Coordinates.ProjectedCrs, ProjectedOriginMetres = ToDto(map.Coordinates.ProjectedOriginMetres),
                VerticalDatum = map.Coordinates.VerticalDatum
            },
            Roads = map.Entities.Values.OfType<Road>().OrderBy(r => r.Id).Select(r => new RoadDto
            {
                Id = r.Id.ToString(), Name = r.Name, Physical=new PhysicalDto{Thickness=r.Physical.DeckThickness,Clearance=r.Physical.RequiredClearance},
                Anchor=r.Anchor.ToString(), LateralOffset=r.LateralOffset, LeftMarking=r.LeftMarking.ToString(),
                LaneRelations=r.LaneRelations.Select(x=>new LaneRelationDto { Id=x.Id.ToString(),From=x.From.ToString(),To=x.To.ToString(),Kind=x.Kind.ToString(),Start=x.Start,End=x.End }).ToArray(),
                ElevationInterpolation=r.Elevation.Interpolation.ToString(), Elevation = r.Elevation.Keys.Select(k => new ElevationDto { Station = k.Station, Height = k.Height, IncomingSlope=k.IncomingSlope,OutgoingSlope=k.OutgoingSlope }).ToArray(),
                Segments = r.Alignment.Segments.Select(s => new SegmentDto
                {
                    Kind = s.Kind.ToString(), Start = ToDto(s.Start), Control1 = ToDto(s.Control1), Control2 = ToDto(s.Control2), End = ToDto(s.End)
                }).ToArray(),
                Lanes = r.Lanes.Select(l => new LaneDto { Id = l.Id.ToString(), Direction = l.Direction.ToString(), WidthMetres = ToDto(l.WidthMetres),
                    Kind=l.Kind.ToString(), Access=(int)l.Access, RightMarking=l.RightMarking.ToString(), Turns=(int)l.Turns, Carriageway=l.Carriageway,
                    WidthProfile=l.WidthProfile==null?null:new WidthProfileDto { Coordinate=l.WidthProfile.Coordinate.ToString(),Keys=l.WidthProfile.Keys.Select(k=>new WidthKeyDto {Position=k.Position,Width=k.Width}).ToArray() }
                }).ToArray()
            }).ToArray(),
            Connections = map.Entities.Values.OfType<LaneConnection>().OrderBy(c => c.Id).Select(c => new ConnectionDto
            { Id = c.Id.ToString(), From = ToDto(c.From), To = ToDto(c.To) }).ToArray(),
            Junctions=map.Entities.Values.OfType<Junction>().OrderBy(j=>j.Id).Select(j=>new JunctionDto
            {
                Id=j.Id.ToString(),Controls=j.Controls.OrderBy(c=>c.Id).Select(c=>new JunctionControlDto{Id=c.Id.ToString(),Approach=c.Approach.ToString(),Lane=c.Lane?.ToString(),Priority=c.Priority.ToString(),StopSetback=c.StopSetback,SignOffset=c.SignOffset}).ToArray(),Centre=ToDto(j.Centre),BoundaryDriven=j.Settings.BoundaryDriven,Radius=j.Settings.Radius,ApproachLength=j.Settings.ApproachLength,LaneWidth=j.Settings.LaneWidth,LanesPerDirection=j.Settings.LanesPerDirection,YawDegrees=j.Settings.YawDegrees,
                Approaches=j.Settings.Approaches.Select(a=>new ApproachDto{Angle=a.AngleDegrees,Distance=a.Distance,Length=a.Length,Incoming=a.Incoming,Outgoing=a.Outgoing,Width=a.LaneWidth,Left=a.LeftShoulder,Right=a.RightShoulder,OffsetX=a.OffsetX,OffsetZ=a.OffsetZ,Deflection=a.DeflectionDegrees,SplitterWidth=a.SplitterWidth,SplitterLength=a.SplitterLength,SplitterKind=a.SplitterKind.ToString()}).ToArray(),
                Corners=j.Corners.Select(c=>new CornerDto{From=c.FromArm.ToString(),To=c.ToArm.ToString(),FirstX=c.First.X,FirstZ=c.First.Y,SecondX=c.Second.X,SecondZ=c.Second.Y}).ToArray(),
                Islands=j.Islands.Select(i=>new IslandDto{Id=i.Id.ToString(),Kind=i.Kind.ToString(),Height=i.Height,Access=(int)i.Access,Contour=i.Contour.Select(p=>ToDto(new WorldPoint(p.X,0,p.Y))).ToArray()}).ToArray(),
                Roundabout=j.Roundabout==null?null:new RoundaboutDto{FlushPorts=j.Settings.Roundabout.FlushPorts,IslandRadius=j.Settings.Roundabout.IslandRadius,LaneWidth=j.Settings.Roundabout.LaneWidth,ApronWidth=j.Settings.Roundabout.ApronWidth,ApronHeight=j.Settings.Roundabout.ApronHeight,Shoulder=j.Settings.Roundabout.Shoulder,Access=(int)j.Settings.Roundabout.ApronAccess,LaneCount=j.Settings.Roundabout.LaneCount,Shape=new RoundShapeDto{X=j.Settings.Roundabout.Shape.AxisX,Z=j.Settings.Roundabout.Shape.AxisZ,Rotation=j.Settings.Roundabout.Shape.Rotation,Radii=j.Settings.Roundabout.Shape.Radii.ToArray(),Squareness=j.Settings.Roundabout.Shape.Squareness,TurboArms=j.Settings.Roundabout.Shape.TurboArms,TurboStep=j.Settings.Roundabout.Shape.TurboStep},Transit=!j.Settings.Roundabout.TransitCorridor.Enabled&&j.Settings.Roundabout.TransitCorridor.AngleDegrees==0&&Math.Abs(j.Settings.Roundabout.TransitCorridor.WidthMetres-7)<1e-9?null:new RoundTransitDto{Enabled=j.Settings.Roundabout.TransitCorridor.Enabled,Angle=j.Settings.Roundabout.TransitCorridor.AngleDegrees,Width=j.Settings.Roundabout.TransitCorridor.WidthMetres},SplitterIslands=j.Settings.Roundabout.SplitterIslands,SplitterWidth=j.Settings.Roundabout.SplitterWidth,SplitterLength=j.Settings.Roundabout.SplitterLength,SplitterKind=j.Settings.Roundabout.SplitterKind.ToString(),ApproachDeflection=j.Settings.Roundabout.ApproachDeflection,SplitterIslandsList=j.Roundabout.SplitterIslands.Select(s=>s.ToString()).ToArray(),TurbineSeparators=j.Settings.Roundabout.TurbineSeparators,TurbineSeparatorKind=j.Settings.Roundabout.TurbineSeparatorKind.ToString(),TurbineSeparatorIds=j.Roundabout.TurbineSeparators.Select(s=>s.ToString()).ToArray(),ControlMode=j.Settings.Roundabout.ControlMode.ToString(),Changes=j.Roundabout.LaneChanges.Select(c=>new RoundLaneChangeDto{Id=c.Id.ToString(),Road=c.Road.ToString(),From=c.From.ToString(),To=c.To.ToString(),Enabled=c.Enabled,Start=c.Start,End=c.End}).ToArray(),Bypasses=j.Roundabout.Bypasses.Select(b=>new RoundBypassDto{Id=b.Id.ToString(),From=b.FromApproach.ToString(),To=b.ToApproach.ToString()}).ToArray(),Central=j.Roundabout.CentralIsland.ToString(),Apron=j.Roundabout.Apron.ToString(),Sections=j.Roundabout.Sections.Select(s=>new RingSectionDto{Road=s.RoadId.ToString(),Approach=s.ApproachId.ToString(),Entry=s.Entry}).ToArray()},
                Arms=j.Arms.Select(a=>a.ToString()).ToArray(),Movements=j.Movements.Select(m=>new MovementDto{Id=m.Id.ToString(),From=ToDto(m.From),To=ToDto(m.To),Turn=m.Turn.ToString(),Enabled=m.Enabled,
                    ManualConnection=m.ManualConnection,ManualPath=m.ManualPath,
                    Path=m.Path.Segments.Select(s=>new SegmentDto{Kind=s.Kind.ToString(),Start=ToDto(s.Start),Control1=ToDto(s.Control1),Control2=ToDto(s.Control2),End=ToDto(s.End)}).ToArray()}).ToArray()
            }).ToArray(),
            TrafficBoundaries=map.Entities.Values.OfType<TrafficBoundary>().OrderBy(b=>b.Id).Select(b=>new TrafficBoundaryDto{Id=b.Id.ToString(),Road=b.RoadId.ToString(),End=b.End.ToString(),Name=b.Name,SourceWeight=b.SourceWeight,DestinationWeight=b.DestinationWeight}).ToArray(),
            SignalGroups=map.Entities.Values.OfType<SignalGroup>().OrderBy(g=>g.Id).Select(g=>new SignalGroupDto{Id=g.Id.ToString(),Name=g.Name,Kind=g.Kind.ToString(),Aspect=g.Aspect.ToString()}).ToArray(),
            RoadSigns=map.Entities.Values.OfType<RoadSign>().OrderBy(s=>s.Id).Select(s=>new RoadSignDto{Id=s.Id.ToString(),Road=s.RoadId.ToString(),Station=s.Station,Direction=s.Direction.ToString(),Kind=s.Kind.ToString(),End=s.End}).ToArray(),
            SignalHeads=map.Entities.Values.OfType<SignalHead>().OrderBy(h=>h.Id).Select(h=>new SignalHeadDto{Id=h.Id.ToString(),Kind=h.Kind.ToString(),Target=h.Target.ToString(),Stage=h.Stage,Group=h.Group?.ToString(),Aspect=h.Aspect.ToString(),RightArrowPresent=h.RightArrowPresent,RightArrowOn=h.RightArrowOn}).ToArray(),
            Crossings=map.Entities.Values.OfType<PedestrianCrossing>().OrderBy(c=>c.Id).Select(c=>new CrossingDto{Id=c.Id.ToString(),Road=c.RoadId.ToString(),Station=c.Station,Width=c.Width,Refuge=c.Refuge}).ToArray(),
            SpeedLimits = map.Entities.Values.OfType<SpeedLimit>().OrderBy(r => r.Id).Select(r => new SpeedLimitDto
            {
                Id = r.Id.ToString(), RoadId = r.RoadId.ToString(), LaneId = r.LaneId?.ToString(),
                StationMetres = r.StationMetres, MetresPerSecond = ToDto(r.MetresPerSecond),Kind=r.Kind.ToString(),Direction=r.Direction?.ToString(),VisualAlong=r.VisualAlong,VisualSide=r.VisualSide,ShowNumber=r.ShowNumber
            }).ToArray()
        };

        private static PointDto ToDto(WorldPoint p) => new PointDto { X = p.X, Y = p.Y, Z = p.Z };
        private static ValueDto ToDto(MeasuredValue v) => new ValueDto { Value = v.Value, Status = v.Status.ToString(), Source = v.Source };
        private static EndpointDto ToDto(LaneEndpoint e) => new EndpointDto { RoadId = e.RoadId.ToString(), LaneId = e.LaneId.ToString(), End = e.End.ToString() };
        private static T Required<T>(T value) where T : class => value ?? throw new InvalidDataException("Missing map field: " + typeof(T).Name);
        private static WorldPoint FromDto(PointDto p) { Required(p); return new WorldPoint(p.X, p.Y, p.Z); }
        private static MeasuredValue FromDto(ValueDto v) { Required(v); return new MeasuredValue(v.Value, ParseEnum<DataStatus>(v.Status), v.Source); }
        private static LaneEndpoint FromDto(EndpointDto e) { Required(e); return new LaneEndpoint(EntityId.Parse(e.RoadId), EntityId.Parse(e.LaneId), ParseEnum<RoadEnd>(e.End)); }
        private static AlignmentSegment FromDto(SegmentDto s)
        {
            Required(s);var a=FromDto(s.Start);var b=FromDto(s.End);var c=FromDto(s.Control1);var d=FromDto(s.Control2);
            if(ParseEnum<SegmentKind>(s.Kind)==SegmentKind.CubicBezier)return AlignmentSegment.Bezier(a,c,d,b);
            if(!a.Equals(c)||!b.Equals(d))throw new InvalidDataException("A line has noncanonical controls.");return AlignmentSegment.Line(a,b);
        }
        private static T ParseEnum<T>(string text) where T : struct, Enum
        {
            // Do not accept numeric enum spellings: the on-disk vocabulary is explicit.
            if (text == null || !Enum.GetNames(typeof(T)).Contains(text)) throw new InvalidDataException("Unknown " + typeof(T).Name + ": " + text);
            return (T)Enum.Parse(typeof(T), text);
        }
        private static MapDocument FromDto(MapFileDto dto)
        {
            var coordinates = Required(dto.Coordinates);
            if (coordinates.Units != "metres-seconds-radians" || coordinates.Axes != "X-right,Y-up,Z-forward")
                throw new InvalidDataException("Unsupported map units or axes. An explicit conversion is required.");
            var entities = new List<MapEntity>();
            foreach (var r in Required(dto.Roads))
            {
                Required(r);
                var segments = Required(r.Segments).Select(s =>
                {
                    Required(s);
                    var start = FromDto(s.Start); var end = FromDto(s.End);
                    var control1 = FromDto(s.Control1); var control2 = FromDto(s.Control2);
                    switch (ParseEnum<SegmentKind>(s.Kind))
                    {
                        case SegmentKind.Line:
                            if (!control1.Equals(start) || !control2.Equals(end)) throw new InvalidDataException("A line has noncanonical controls.");
                            return AlignmentSegment.Line(start, end);
                        case SegmentKind.CubicBezier: return AlignmentSegment.Bezier(start, control1, control2, end);
                        default: throw new InvalidDataException("Unsupported alignment.");
                    }
                });
                var lanes = Required(r.Lanes).Select(l =>
                { Required(l); return new Lane(EntityId.Parse(l.Id), ParseEnum<LaneDirection>(l.Direction), FromDto(l.WidthMetres), ParseEnum<LaneKind>(l.Kind),
                    (VehicleAccess)l.Access,ParseEnum<BoundaryMarking>(l.RightMarking),(LaneTurns)l.Turns,
                    l.WidthProfile==null?null:new LaneWidthProfile(Required(l.WidthProfile.Keys).Select(k=>{Required(k);return new LaneWidthKey(k.Position,k.Width);}),ParseEnum<WidthCoordinate>(l.WidthProfile.Coordinate)),l.Carriageway); });
                entities.Add(new Road(EntityId.Parse(r.Id), r.Name, new ReferenceAlignment(segments), lanes,
                    new ElevationProfile(Required(r.Elevation).Select(k => { Required(k); return new ElevationKey(k.Station, k.Height,k.IncomingSlope,k.OutgoingSlope); }),ParseEnum<ElevationInterpolation>(r.ElevationInterpolation)),
                    ParseEnum<CrossSectionAnchor>(r.Anchor),r.LateralOffset,ParseEnum<BoundaryMarking>(r.LeftMarking),
                    Required(r.LaneRelations).Select(x=>{Required(x);return new LaneRelation(EntityId.Parse(x.Id),EntityId.Parse(x.From),EntityId.Parse(x.To),ParseEnum<LaneRelationKind>(x.Kind),x.Start,x.End);}),new RoadPhysicalProfile(Required(r.Physical).Thickness,r.Physical.Clearance)));
            }
            foreach (var c in Required(dto.Connections))
            { Required(c); entities.Add(new LaneConnection(EntityId.Parse(c.Id), FromDto(c.From), FromDto(c.To))); }
            foreach(var b in Required(dto.TrafficBoundaries)){Required(b);entities.Add(new TrafficBoundary(EntityId.Parse(b.Id),EntityId.Parse(b.Road),ParseEnum<RoadEnd>(b.End),b.Name,b.SourceWeight,b.DestinationWeight));}
            foreach(var g in Required(dto.SignalGroups)){Required(g);entities.Add(new SignalGroup(EntityId.Parse(g.Id),g.Name,ParseEnum<SignalKind>(g.Kind),ParseEnum<SignalAspect>(g.Aspect)));}
            foreach(var h in Required(dto.SignalHeads)){Required(h);entities.Add(new SignalHead(EntityId.Parse(h.Id),ParseEnum<SignalKind>(h.Kind),EntityId.Parse(h.Target),h.Stage,h.Group==null?(EntityId?)null:EntityId.Parse(h.Group),ParseEnum<SignalAspect>(h.Aspect),h.RightArrowPresent,h.RightArrowOn));}
            foreach(var s in Required(dto.RoadSigns)){Required(s);entities.Add(new RoadSign(EntityId.Parse(s.Id),EntityId.Parse(s.Road),s.Station,ParseEnum<LaneDirection>(s.Direction),ParseEnum<RoadSignKind>(s.Kind),s.End));}
            foreach(var c in Required(dto.Crossings)){Required(c);entities.Add(new PedestrianCrossing(EntityId.Parse(c.Id),EntityId.Parse(c.Road),c.Station,c.Width,c.Refuge));}
            foreach (var r in Required(dto.SpeedLimits))
            {
                Required(r);
                entities.Add(new SpeedLimit(EntityId.Parse(r.Id), EntityId.Parse(r.RoadId), r.LaneId == null ? (EntityId?)null : EntityId.Parse(r.LaneId),
                    r.StationMetres, FromDto(r.MetresPerSecond),ParseEnum<SpeedRuleKind>(r.Kind),r.Direction==null?(LaneDirection?)null:ParseEnum<LaneDirection>(r.Direction),r.VisualAlong,r.VisualSide,r.ShowNumber??true));
            }
            foreach(var j in Required(dto.Junctions))
            {
                Required(j);var centre=FromDto(j.Centre);var settings=new JunctionSettings(j.Radius,j.ApproachLength,j.LaneWidth,j.LanesPerDirection,j.YawDegrees,centre.Y,
                    Required(j.Approaches).Select(a=>{Required(a);var kind=string.IsNullOrEmpty(a.SplitterKind)?JunctionIslandKind.Raised:ParseEnum<JunctionIslandKind>(a.SplitterKind);return new JunctionApproach(a.Angle,a.Distance,a.Length,a.Incoming,a.Outgoing,a.Width,a.Left,a.Right,a.OffsetX,a.OffsetZ,a.Deflection,a.SplitterWidth,a.SplitterLength,kind);}),
                    j.Roundabout==null?null:new RoundaboutSettings(j.Roundabout.IslandRadius,j.Roundabout.LaneWidth,j.Roundabout.ApronWidth,j.Roundabout.ApronHeight,j.Roundabout.Shoulder,(VehicleAccess)j.Roundabout.Access,j.Roundabout.LaneCount,new RoundaboutShape(Required(j.Roundabout.Shape).X,j.Roundabout.Shape.Z,j.Roundabout.Shape.Rotation,Required(j.Roundabout.Shape.Radii),j.Roundabout.Shape.Squareness,j.Roundabout.Shape.TurboArms,j.Roundabout.Shape.TurboStep),j.BoundaryDriven,j.Roundabout.FlushPorts,j.Roundabout.Transit==null?null:new RoundaboutTransitCorridor(j.Roundabout.Transit.Enabled,j.Roundabout.Transit.Angle,j.Roundabout.Transit.Width),j.Roundabout.SplitterIslands,j.Roundabout.SplitterWidth>0.01?j.Roundabout.SplitterWidth:2.5,j.Roundabout.SplitterLength>0.01?j.Roundabout.SplitterLength:14.0,string.IsNullOrEmpty(j.Roundabout.SplitterKind)?JunctionIslandKind.Raised:ParseEnum<JunctionIslandKind>(j.Roundabout.SplitterKind),j.Roundabout.ApproachDeflection,j.Roundabout.TurbineSeparators,string.IsNullOrEmpty(j.Roundabout.TurbineSeparatorKind)?JunctionIslandKind.Raised:ParseEnum<JunctionIslandKind>(j.Roundabout.TurbineSeparatorKind),string.IsNullOrEmpty(j.Roundabout.ControlMode)?RoundaboutControlMode.Signs:ParseEnum<RoundaboutControlMode>(j.Roundabout.ControlMode)),j.BoundaryDriven);
                entities.Add(new Junction(EntityId.Parse(j.Id),centre,settings,Required(j.Arms).Select(EntityId.Parse),Required(j.Movements).Select(m=>
                {Required(m);return new JunctionMovement(EntityId.Parse(m.Id),FromDto(m.From),FromDto(m.To),ParseEnum<JunctionTurn>(m.Turn),new ReferenceAlignment(Required(m.Path).Select(FromDto)),m.Enabled,m.ManualConnection,m.ManualPath);}),
                    Required(j.Corners).Select(c=>{Required(c);return new JunctionCorner(EntityId.Parse(c.From),EntityId.Parse(c.To),new Point2d(c.FirstX,c.FirstZ),new Point2d(c.SecondX,c.SecondZ));}),
                    Required(j.Islands).Select(i=>{Required(i);return new JunctionIsland(EntityId.Parse(i.Id),ParseEnum<JunctionIslandKind>(i.Kind),Required(i.Contour).Select(p=>{var v=FromDto(p);if(v.Y!=0)throw new InvalidDataException("Island contour must be local X/Z.");return new Point2d(v.X,v.Z);}),i.Height,(VehicleAccess)i.Access);}),
                    j.Roundabout==null?null:new RoundaboutLayout(EntityId.Parse(j.Roundabout.Central),EntityId.Parse(j.Roundabout.Apron),Required(j.Roundabout.Sections).Select(s=>{Required(s);return new RoundaboutSection(EntityId.Parse(s.Road),EntityId.Parse(s.Approach),s.Entry);}),Required(j.Roundabout.Changes).Select(c=>{Required(c);return new RoundaboutLaneChange(EntityId.Parse(c.Id),EntityId.Parse(c.Road),EntityId.Parse(c.From),EntityId.Parse(c.To),c.Enabled,c.Start,c.End);}),Required(j.Roundabout.Bypasses).Select(b=>{Required(b);return new RoundaboutBypass(EntityId.Parse(b.Id),EntityId.Parse(b.From),EntityId.Parse(b.To));}),j.Roundabout.SplitterIslandsList?.Select(EntityId.Parse),j.Roundabout.TurbineSeparatorIds?.Select(EntityId.Parse)),Required(j.Controls).Select(c=>{Required(c);return new JunctionControl(EntityId.Parse(c.Id),EntityId.Parse(c.Approach),c.Lane==null?(EntityId?)null:EntityId.Parse(c.Lane),ParseEnum<JunctionPriority>(c.Priority),c.StopSetback,c.SignOffset);})));
            }
            return new MapDocument(EntityId.Parse(dto.Id), dto.Name,
                new MapCoordinates(coordinates.ProjectedCrs, FromDto(coordinates.ProjectedOriginMetres), coordinates.VerticalDatum), entities, dto.Revision,
                new MapArea(Required(dto.Area).MinX, dto.Area.MinZ, dto.Area.MaxX, dto.Area.MaxZ));
        }
    }

    internal static class MapSchema
    {
        // Add explicit vN -> vN+1 transforms here when the format actually changes.
        // V1 had an implicit 2048 x 2048 metre area. V2 persists it explicitly.
        public static MapFileDto Upgrade(MapFileDto dto)
        {
            if (dto == null || dto.Format != MapJson.Format) throw new InvalidDataException("This is not a TrafficSim map.");
            if (dto.SchemaVersion == 1)
            {
                if (dto.Area != null) throw new InvalidDataException("V1 cannot declare V2 area metadata.");
                var area = MapArea.Default;
                dto.Area = new AreaDto { MinX = area.MinX, MinZ = area.MinZ, MaxX = area.MaxX, MaxZ = area.MaxZ };
                dto.SchemaVersion = 2;
            }
            if (dto.SchemaVersion == 2)
            {
                if (dto.Roads == null) throw new InvalidDataException("Missing roads.");
                foreach (var road in dto.Roads)
                {
                    if (road == null || road.Elevation != null) throw new InvalidDataException("V2 cannot declare V3 elevation metadata.");
                    // Preserve legacy XYZ exactly. New profiles are additive; newly drawn axes use Y=0.
                    road.Elevation = new[] { new ElevationDto { Station = 0, Height = 0 } };
                }
                dto.SchemaVersion = 3;
            }
            if(dto.SchemaVersion==3)
            {
                foreach(var road in dto.Roads ?? throw new InvalidDataException("Missing roads."))
                {
                    if(road==null || road.Anchor!=null || road.LaneRelations!=null) throw new InvalidDataException("V3 cannot declare V4 cross-sections.");
                    road.Anchor="Centre"; road.LeftMarking="Solid"; road.LateralOffset=0; road.LaneRelations=Array.Empty<LaneRelationDto>();
                    var lanes=road.Lanes ?? throw new InvalidDataException("Missing lanes.");
                    for(int i=0;i<lanes.Length;i++)
                    {
                        var lane=lanes[i] ?? throw new InvalidDataException("Missing lane.");
                        if(lane.Kind!=null || lane.WidthProfile!=null) throw new InvalidDataException("V3 cannot declare V4 lanes.");
                        lane.Kind="Driving"; lane.Access=(int)VehicleAccess.All; lane.RightMarking=i==lanes.Length-1?"Solid":"Dashed"; lane.Turns=(int)LaneTurns.Straight;
                    }
                }
                dto.SchemaVersion=4;
            }
            if(dto.SchemaVersion==4)
            {
                if(dto.Junctions!=null)throw new InvalidDataException("V4 cannot declare V5 junctions.");
                dto.Junctions=Array.Empty<JunctionDto>();dto.SchemaVersion=5;
            }
            if(dto.SchemaVersion==5)
            {
                foreach(var j in dto.Junctions??throw new InvalidDataException("Missing junctions."))
                {
                    if(j==null||j.Approaches!=null)throw new InvalidDataException("V5 cannot declare V6 approaches.");
                    j.Approaches=new[]{180.0,0,270}.Select(angle=>new ApproachDto{Angle=angle,Distance=j.Radius,Length=j.ApproachLength,Incoming=j.LanesPerDirection,Outgoing=j.LanesPerDirection,Width=j.LaneWidth,Left=0.75,Right=0.75}).ToArray();
                }
                dto.SchemaVersion=6;
            }
            if(dto.SchemaVersion==6)
            {
                foreach(var j in dto.Junctions??throw new InvalidDataException("Missing junctions."))
                {if(j.Corners!=null)throw new InvalidDataException("V6 cannot declare V7 corners.");j.Corners=Array.Empty<CornerDto>();}
                dto.SchemaVersion=7;
            }
            if(dto.SchemaVersion==7)
            {
                foreach(var j in dto.Junctions??throw new InvalidDataException("Missing junctions."))
                {if(j.Islands!=null)throw new InvalidDataException("V7 cannot declare V8 islands.");j.Islands=Array.Empty<IslandDto>();}
                dto.SchemaVersion=8;
            }
            if(dto.SchemaVersion==8)
            {foreach(var j in dto.Junctions??throw new InvalidDataException("Missing junctions."))if(j.Roundabout!=null)throw new InvalidDataException("V8 cannot declare V9 roundabouts.");dto.SchemaVersion=9;}
            if(dto.SchemaVersion==9)
            {
                foreach(var j in dto.Junctions??throw new InvalidDataException("Missing junctions."))if(j.Roundabout!=null)
                {if(j.Roundabout.LaneCount!=0||j.Roundabout.Changes!=null||j.Roundabout.Bypasses!=null)throw new InvalidDataException("V9 cannot declare V10 roundabout relations.");j.Roundabout.LaneCount=1;j.Roundabout.Changes=Array.Empty<RoundLaneChangeDto>();j.Roundabout.Bypasses=Array.Empty<RoundBypassDto>();}
                dto.SchemaVersion=10;
            }
            if(dto.SchemaVersion==10)
            {
                foreach(var j in dto.Junctions??throw new InvalidDataException("Missing junctions."))if(j.Roundabout!=null)
                {if(j.Roundabout.Shape!=null)throw new InvalidDataException("V10 cannot declare V11 roundabout shapes.");j.Roundabout.Shape=new RoundShapeDto{X=1,Z=1,Rotation=0,Radii=Enumerable.Repeat(1.0,8).ToArray()};}
                dto.SchemaVersion=11;
            }
            if(dto.SchemaVersion==11)
            {
                foreach(var road in dto.Roads??throw new InvalidDataException("Missing roads."))
                {if(road.Physical!=null)throw new InvalidDataException("V11 cannot declare V12 physical profiles.");road.Physical=new PhysicalDto{Thickness=0.45,Clearance=4.5};}
                dto.SchemaVersion=12;
            }
            if(dto.SchemaVersion==12)
            {
                foreach(var road in dto.Roads??throw new InvalidDataException("Missing roads."))
                {if(road.ElevationInterpolation!=null||(road.Elevation??throw new InvalidDataException("Missing elevation.")).Any(k=>k.IncomingSlope.HasValue||k.OutgoingSlope.HasValue))throw new InvalidDataException("V12 cannot declare V13 elevation tangents.");road.ElevationInterpolation="Linear";}
                dto.SchemaVersion=13;
            }
            if(dto.SchemaVersion==13)
            {
                foreach(var rule in dto.SpeedLimits??throw new InvalidDataException("Missing speed limits."))
                {if(rule.Kind!=null||rule.Direction!=null||rule.VisualAlong!=0||rule.VisualSide!=0||rule.ShowNumber.HasValue)throw new InvalidDataException("V13 cannot declare V14 speed rules.");rule.Kind="Limit";}
                dto.SchemaVersion=14;
            }
            if(dto.SchemaVersion==14)
            {
                foreach(var junction in dto.Junctions??throw new InvalidDataException("Missing junctions.")){if(junction.Controls!=null)throw new InvalidDataException("V14 cannot declare V15 junction controls.");junction.Controls=Array.Empty<JunctionControlDto>();}
                dto.SchemaVersion=15;
            }
            if(dto.SchemaVersion==15)
            {
                if(dto.Crossings!=null)throw new InvalidDataException("V15 cannot declare V16 pedestrian crossings.");dto.Crossings=Array.Empty<CrossingDto>();
                foreach(var j in dto.Junctions??throw new InvalidDataException("Missing junctions."))
                {
                    if(j==null)throw new InvalidDataException("Null junction.");if(j.Roundabout==null)continue;var rules=(j.Controls??Array.Empty<JunctionControlDto>()).ToList();if(rules.Any(c=>c==null))throw new InvalidDataException("Null junction control.");
                    foreach(var id in (j.Arms??throw new InvalidDataException("Missing arms.")).Where(id=>!rules.Any(c=>c.Approach==id&&c.Lane==null)))
                    {
                        var road=(dto.Roads??throw new InvalidDataException("Missing roads.")).SingleOrDefault(r=>r!=null&&r.Id==id)??throw new InvalidDataException("Missing roundabout approach.");if(!road.Lanes.Any(l=>l.Direction=="AgainstAlignment"&&l.Kind!="Shoulder"))continue;
                        using(var hash=System.Security.Cryptography.SHA256.Create()){var bytes=hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes("TrafficSim/roundabout-yield/"+j.Id+"/"+id));rules.Add(new JunctionControlDto{Id=new Guid(bytes.Take(16).ToArray()).ToString("D"),Approach=id,Priority="Yield"});}
                    }
                    j.Controls=rules.ToArray();
                }
                dto.SchemaVersion=16;
            }
            if(dto.SchemaVersion==16)
            {if(dto.SignalGroups!=null||dto.SignalHeads!=null)throw new InvalidDataException("V16 cannot declare V17 signals.");dto.SignalGroups=Array.Empty<SignalGroupDto>();dto.SignalHeads=Array.Empty<SignalHeadDto>();dto.SchemaVersion=17;}
            if(dto.SchemaVersion==17){if(dto.TrafficBoundaries!=null)throw new InvalidDataException("V17 cannot declare V18 traffic boundaries.");dto.TrafficBoundaries=Array.Empty<TrafficBoundaryDto>();dto.SchemaVersion=18;}
            if(dto.SchemaVersion==18)
            {
                var colors=(dto.SignalGroups??Array.Empty<SignalGroupDto>()).ToDictionary(g=>g.Id,g=>g.Aspect);
                foreach(var h in dto.SignalHeads??Array.Empty<SignalHeadDto>())if(h.Group!=null && colors.TryGetValue(h.Group,out var aspect))h.Aspect=aspect;
                dto.SchemaVersion=19;
            }
            if(dto.SchemaVersion==19){if(dto.RoadSigns!=null)throw new InvalidDataException("V19 cannot declare V20 road signs.");dto.RoadSigns=Array.Empty<RoadSignDto>();dto.SchemaVersion=20;}
            switch (dto.SchemaVersion)
            {
                case 20: case 21: dto.SchemaVersion=22; return dto;
                case MapJson.CurrentSchemaVersion: return dto;
                default: throw new NotSupportedException("Unsupported TrafficSim map schema: " + dto.SchemaVersion);
            }
        }
    }
}
