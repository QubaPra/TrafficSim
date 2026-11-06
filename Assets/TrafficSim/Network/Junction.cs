using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum JunctionTurn { Straight, Left, Right }
    public sealed class JunctionApproach
    {
        public double AngleDegrees { get; }
        public double Distance { get; }
        public double Length { get; }
        public double OffsetX { get; }
        public double OffsetZ { get; }
        public int Incoming { get; }
        public int Outgoing { get; }
        public double LaneWidth { get; }
        public double LeftShoulder { get; }
        public double RightShoulder { get; }
        public double DeflectionDegrees { get; }
        public double SplitterWidth { get; }
        public double SplitterLength { get; }
        public JunctionIslandKind SplitterKind { get; }
        public bool HasSplitterIsland => (SplitterWidth > 0.1 && SplitterLength > 0.1) && Incoming > 0 && Outgoing > 0;
        public const double SocketLength=0.25;
        public JunctionApproach(double angleDegrees,double distance=18,double length=SocketLength,int incoming=1,int outgoing=1,double laneWidth=3.5,double leftShoulder=0.75,double rightShoulder=0.75,double offsetX=0,double offsetZ=0,double deflectionDegrees=0,double splitterWidth=0,double splitterLength=0,JunctionIslandKind splitterKind=JunctionIslandKind.Raised)
        {
            foreach(double v in new[]{angleDegrees,distance,length,laneWidth,leftShoulder,rightShoulder,offsetX,offsetZ,deflectionDegrees,splitterWidth,splitterLength})Measurements.Finite(v,"approach");
            if(incoming<0||outgoing<0||incoming+outgoing<1||incoming>8||outgoing>8||laneWidth<2||laneWidth>5||leftShoulder<0||leftShoulder>5||rightShoulder<0||rightShoulder>5||distance<1||distance>200||length<SocketLength||length>500||Math.Abs(offsetX)>100||Math.Abs(offsetZ)>100||splitterWidth<0||splitterWidth>12||splitterLength<0||splitterLength>60||Math.Abs(deflectionDegrees)>60)
                throw new ArgumentException("Wlot: 0–8 pasów w kierunku, co najmniej jeden pas, szerokość 2–5 m, pobocze 0–5 m, odległość 1–200 m, przekrój przyłączeniowy 0,25–500 m, wysepka 0–12 m szer., 0–60 m dł., odgięcie ±60°.");
            AngleDegrees=(angleDegrees%360+360)%360;Distance=distance;Length=length;Incoming=incoming;Outgoing=outgoing;LaneWidth=laneWidth;LeftShoulder=leftShoulder;RightShoulder=rightShoulder;OffsetX=offsetX;OffsetZ=offsetZ;
            DeflectionDegrees=deflectionDegrees;SplitterWidth=splitterWidth;SplitterLength=splitterLength;SplitterKind=splitterKind;
            if(AngleDegrees>360-1e-9||AngleDegrees<1e-9)AngleDegrees=0;
        }
        public JunctionApproach With(double? angle=null,double? distance=null,double? length=null,int? incoming=null,int? outgoing=null,double? width=null,double? left=null,double? right=null,double? offsetX=null,double? offsetZ=null,double? deflection=null,double? splitterWidth=null,double? splitterLength=null,JunctionIslandKind? splitterKind=null)=>
            new JunctionApproach(angle??AngleDegrees,distance??Distance,length??Length,incoming??Incoming,outgoing??Outgoing,width??LaneWidth,left??LeftShoulder,right??RightShoulder,offsetX??OffsetX,offsetZ??OffsetZ,deflection??DeflectionDegrees,splitterWidth??SplitterWidth,splitterLength??SplitterLength,splitterKind??SplitterKind);
        public JunctionApproach WithDeflection(double deflection)
        {
            double angleRad=AngleDegrees*Math.PI/180;
            double px=Math.Cos(angleRad)*Distance+OffsetX,pz=Math.Sin(angleRad)*Distance+OffsetZ;
            double radial=Math.Atan2(pz,px)*180/Math.PI;
            double newAngle=((radial-deflection)%360+360)%360;
            double newAngleRad=newAngle*Math.PI/180;
            double newOffX=px-Math.Cos(newAngleRad)*Distance,newOffZ=pz-Math.Sin(newAngleRad)*Distance;
            return With(angle:newAngle,offsetX:newOffX,offsetZ:newOffZ,deflection:deflection);
        }
        public RoadProfileDefinition Profile()
        {
            var lanes=new List<Lane>();
            void Add(LaneDirection direction,LaneKind kind,double width,BoundaryMarking marking)=>lanes.Add(new Lane(EntityId.New(),direction,new MeasuredValue(width,DataStatus.Default),kind,kind==LaneKind.Shoulder||kind==LaneKind.Median?VehicleAccess.None:VehicleAccess.All,marking,kind==LaneKind.Shoulder||kind==LaneKind.Median?LaneTurns.None:LaneTurns.Straight));
            if(LeftShoulder>0)Add(LaneDirection.AgainstAlignment,LaneKind.Shoulder,LeftShoulder,BoundaryMarking.Solid);
            for(int i=0;i<Incoming;i++)Add(LaneDirection.AgainstAlignment,LaneKind.Driving,LaneWidth,i==Incoming-1?(HasSplitterIsland?BoundaryMarking.Solid:(Outgoing>0?BoundaryMarking.DoubleSolid:BoundaryMarking.Solid)):BoundaryMarking.Dashed);
            if(HasSplitterIsland)Add(LaneDirection.AlongAlignment,LaneKind.Median,SplitterWidth,BoundaryMarking.Solid);
            for(int i=0;i<Outgoing;i++)Add(LaneDirection.AlongAlignment,LaneKind.Driving,LaneWidth,i==Outgoing-1?BoundaryMarking.Solid:BoundaryMarking.Dashed);
            if(RightShoulder>0)Add(LaneDirection.AlongAlignment,LaneKind.Shoulder,RightShoulder,BoundaryMarking.Solid);
            return new RoadProfileDefinition("Wlot",lanes,RoadProfiles.DefaultChanges(lanes),CrossSectionAnchor.Centre,(RightShoulder-LeftShoulder)/2);
        }
    }
    public sealed class JunctionSettings
    {
        // Template defaults remain for existing controls; actual geometry is defined by Approaches.
        public double Radius { get; }
        public double ApproachLength { get; }
        public double LaneWidth { get; }
        public int LanesPerDirection { get; }
        public double YawDegrees { get; }
        public double Height { get; }
        public IReadOnlyList<JunctionApproach> Approaches { get; }
        public RoundaboutSettings Roundabout { get; }
        public JunctionSettings(double radius=18,double approachLength=JunctionApproach.SocketLength,double laneWidth=3.5,int lanesPerDirection=1,double yawDegrees=0,double height=0,IEnumerable<JunctionApproach> approaches=null,RoundaboutSettings roundabout=null,bool boundaryDriven=false)
        {
            foreach(double v in new[]{radius,approachLength,laneWidth,yawDegrees,height})Measurements.Finite(v,"junction");
            if(lanesPerDirection<1||lanesPerDirection>2||laneWidth<2||laneWidth>5||radius<1||radius>100||approachLength<JunctionApproach.SocketLength||approachLength>200||Math.Abs(height)>10000)throw new ArgumentException("Niepoprawne parametry bazowe skrzyżowania.");
            Radius=radius;ApproachLength=approachLength;LaneWidth=laneWidth;LanesPerDirection=lanesPerDirection;YawDegrees=(yawDegrees%360+360)%360;Height=height;
            if(YawDegrees>360-1e-9||YawDegrees<1e-9)YawDegrees=0;
            var list=(approaches??new[]{180.0,0,270}.Select(a=>new JunctionApproach(a,radius,approachLength,lanesPerDirection,lanesPerDirection,laneWidth))).ToArray();
            if(list.Length<(boundaryDriven?3:2)||list.Length>16||list.Any(a=>a==null))throw new ArgumentException(boundaryDriven?"Skrzyżowanie wymaga 3–16 niezależnych wlotów.":"Skrzyżowanie wymaga 2–16 niezależnych wlotów.");
            if(boundaryDriven)list=list.Select(a=>a.With(length:JunctionApproach.SocketLength)).ToArray();
            Approaches=Array.AsReadOnly(list);

            Roundabout=boundaryDriven?roundabout?.With(automatic:true):roundabout;BoundaryDriven=boundaryDriven;
        }
        public bool BoundaryDriven { get; }
        public double HalfWidth=>Approaches.Max(a=>(a.Incoming+a.Outgoing)*a.LaneWidth/2+Math.Max(a.LeftShoulder,a.RightShoulder));
        public JunctionSettings WithApproach(int index,JunctionApproach approach)
        {if(index<0||index>=Approaches.Count)throw new ArgumentOutOfRangeException(nameof(index));return new JunctionSettings(Radius,ApproachLength,LaneWidth,LanesPerDirection,YawDegrees,Height,Approaches.Select((a,i)=>i==index?approach:a),Roundabout,BoundaryDriven);}
        public JunctionSettings WithGlobal(double? yaw=null,double? height=null)=>new JunctionSettings(Radius,ApproachLength,LaneWidth,LanesPerDirection,yaw??YawDegrees,height??Height,Approaches,Roundabout,BoundaryDriven);
        public JunctionSettings WithApproaches(IEnumerable<JunctionApproach> approaches)=>new JunctionSettings(Radius,ApproachLength,LaneWidth,LanesPerDirection,YawDegrees,Height,approaches,Roundabout,BoundaryDriven);
        public JunctionSettings WithRoundabout(RoundaboutSettings value)=>new JunctionSettings(Radius,ApproachLength,LaneWidth,LanesPerDirection,YawDegrees,Height,Approaches,value,BoundaryDriven);
        public Vector3d Outward(int arm)
        {double angle=(YawDegrees+Approaches[arm].AngleDegrees)*Math.PI/180;return new Vector3d(Math.Cos(angle),0,Math.Sin(angle));}
        public WorldPoint Portal(WorldPoint centre,int arm)
        {var a=Approaches[arm];return Transform(centre,Math.Cos(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetX,Math.Sin(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetZ);}
        public WorldPoint Start(WorldPoint centre,int arm)=>BoundaryDriven?(Outward(arm)*-JunctionApproach.SocketLength).AddTo(Portal(centre,arm)):Portal(centre,arm);
        public JunctionSettings WithBoundaryDriven()
        {
            if(BoundaryDriven)return this;
            var approaches=Approaches.Select(a=>a.With(offsetX:a.OffsetX+Math.Cos(a.AngleDegrees*Math.PI/180)*a.Length,offsetZ:a.OffsetZ+Math.Sin(a.AngleDegrees*Math.PI/180)*a.Length,length:JunctionApproach.SocketLength));
            return new JunctionSettings(Radius,ApproachLength,LaneWidth,LanesPerDirection,YawDegrees,Height,approaches,Roundabout,true);
        }
        public WorldPoint Transform(WorldPoint centre,double x,double z)
        {double a=YawDegrees*Math.PI/180;return new WorldPoint(centre.X+Math.Cos(a)*x-Math.Sin(a)*z,Height,centre.Z+Math.Sin(a)*x+Math.Cos(a)*z);}
    }
    public sealed class JunctionMovement
    {
        public EntityId Id { get; }
        public LaneEndpoint From { get; }
        public LaneEndpoint To { get; }
        public JunctionTurn Turn { get; }
        public ReferenceAlignment Path { get; }
        public bool Enabled { get; }
        public bool ManualConnection { get; }
        public bool ManualPath { get; }
        public JunctionMovement(EntityId id,LaneEndpoint from,LaneEndpoint to,JunctionTurn turn,ReferenceAlignment path,bool enabled=true,bool manualConnection=false,bool manualPath=false)
        {if(id.IsEmpty||!Enum.IsDefined(typeof(JunctionTurn),turn))throw new ArgumentException("Niepoprawny ruch skrzyżowania.");Id=id;From=from??throw new ArgumentNullException(nameof(from));To=to??throw new ArgumentNullException(nameof(to));Path=path??throw new ArgumentNullException(nameof(path));Turn=turn;Enabled=enabled;ManualConnection=manualConnection;ManualPath=manualPath;}
        public JunctionMovement WithEnabled(bool enabled)=>new JunctionMovement(Id,From,To,Turn,Path,enabled,ManualConnection,ManualPath);
        public JunctionMovement WithPath(ReferenceAlignment path,bool manual=true)=>new JunctionMovement(Id,From,To,Turn,path,Enabled,ManualConnection,manual);
    }
    public sealed class Junction : MapEntity
    {
        public WorldPoint Centre { get; }
        public JunctionSettings Settings { get; }
        public IReadOnlyList<EntityId> Arms { get; }
        public IReadOnlyList<JunctionMovement> Movements { get; }
        public IReadOnlyList<JunctionCorner> Corners { get; }
        public IReadOnlyList<JunctionIsland> Islands { get; }
        public RoundaboutLayout Roundabout { get; }
        public IReadOnlyList<JunctionControl> Controls { get; }
        public IEnumerable<EntityId> OwnedRoads=>Arms.Concat(Roundabout?.Sections.Select(s=>s.RoadId)??Array.Empty<EntityId>());
        public Junction(EntityId id,WorldPoint centre,JunctionSettings settings,IEnumerable<EntityId> arms,IEnumerable<JunctionMovement> movements,IEnumerable<JunctionCorner> corners=null,IEnumerable<JunctionIsland> islands=null,RoundaboutLayout roundabout=null,IEnumerable<JunctionControl> controls=null):base(id)
        {
            Settings=settings??throw new ArgumentNullException(nameof(settings));Centre=new WorldPoint(centre.X,settings.Height,centre.Z);
            var a=arms?.ToArray()??throw new ArgumentNullException(nameof(arms));var m=movements?.ToArray()??throw new ArgumentNullException(nameof(movements));
            if(a.Length!=settings.Approaches.Count||a.Distinct().Count()!=a.Length||a.Any(x=>x.IsEmpty)||m.Any(x=>x==null))throw new ArgumentException("Liczba wlotów nie pasuje do ustawień skrzyżowania.");
            Arms=Array.AsReadOnly(a);Movements=Array.AsReadOnly(m);Corners=Array.AsReadOnly((corners??Array.Empty<JunctionCorner>()).ToArray());
            if(Corners.Any(c=>c==null||!a.Contains(c.FromArm)||!a.Contains(c.ToArm))||Corners.Select(c=>(c.FromArm,c.ToArm)).Distinct().Count()!=Corners.Count)throw new ArgumentException("Niepoprawne narożniki skrzyżowania.");
            Islands=Array.AsReadOnly((islands??Array.Empty<JunctionIsland>()).ToArray());if(Islands.Count>32||Islands.Any(i=>i==null)||Islands.Select(i=>i.Id).Distinct().Count()!=Islands.Count)throw new ArgumentException("Skrzyżowanie obsługuje do 32 różnych wysp.");
            Controls=Array.AsReadOnly((controls??Array.Empty<JunctionControl>()).ToArray());if(Controls.Count>256||Controls.Any(c=>c==null||!a.Contains(c.Approach))||Controls.Select(c=>(c.Approach,c.Lane)).Distinct().Count()!=Controls.Count||Controls.Select(c=>c.Id).Distinct().Count()!=Controls.Count)throw new ArgumentException("Niepoprawne lub powtórzone reguły wlotów.");
            Roundabout=roundabout;if((settings.Roundabout==null)!=(roundabout==null))throw new ArgumentException("Niekompletne dane ronda.");
        }
        public Junction WithControls(IEnumerable<JunctionControl> controls)=>new Junction(Id,Centre,Settings,Arms,Movements,Corners,Islands,Roundabout,controls);
        public Junction SetMovement(EntityId id,bool enabled)
        {if(!Movements.Any(m=>m.Id==id))throw new ArgumentException("Nie znaleziono ruchu.");return new Junction(Id,Centre,Settings,Arms,Movements.Select(m=>m.Id==id?m.WithEnabled(enabled):m),Corners,Islands,Roundabout,Controls);}
    }
    public sealed class JunctionProposal
    {
        public MapDocument Source { get; }
        public Junction Junction { get; }
        public IReadOnlyList<Road> Roads { get; }
        public JunctionGeometry Geometry { get; }
        public string Error { get; }
        public string ChangeSummary { get; }
        public bool Valid=>Error==null;
        internal JunctionProposal(MapDocument source,Junction junction,Road[] roads,JunctionGeometry geometry,string error,string changeSummary=null)
        {Source=source;Junction=junction;Roads=Array.AsReadOnly(roads);Geometry=geometry;Error=error;ChangeSummary=changeSummary;}
    }
    public static class JunctionGenerator
    {
        public static JunctionProposal SetMovement(MapDocument map,Junction source,EntityId id,bool enabled)
        {
            var junction=source.SetMovement(id,enabled);var roads=junction.OwnedRoads.Select(a=>Arrows((Road)map.Entities[a],junction.Movements)).ToArray();
            return new JunctionProposal(map,junction,roads,JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id)),null);
        }
        internal static Road Arrows(Road road,IReadOnlyList<JunctionMovement> movements)=>road.With(lanes:road.Lanes.Select(l=>
        {
            if(!l.IsMotorLane||l.Direction!=LaneDirection.AgainstAlignment)return l;
            LaneTurns turns=LaneTurns.None;foreach(var m in movements.Where(m=>m.From.LaneId==l.Id&&m.Enabled))turns|=m.Turn==JunctionTurn.Straight?LaneTurns.Straight:m.Turn==JunctionTurn.Left?LaneTurns.Left:LaneTurns.Right;
            return new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,l.Access,l.RightMarking,turns,l.WidthProfile,l.Carriageway);
        }));
        internal static Road PreserveOwnedMetadata(MapDocument map,Road road,bool preserveRelations=true)
        {
            if(!map.Entities.TryGetValue(road.Id,out var saved)||!(saved is Road before))return road;
            var previous=before.Lanes.ToDictionary(l=>l.Id);var ids=road.Lanes.Select(l=>l.Id).ToHashSet();
            var lanes=road.Lanes.Select(l=>
            {
                if(!previous.TryGetValue(l.Id,out var old))return l;
                if(old.WidthProfile!=null)throw new ArgumentException("Wlot lub obwiednia ma niestandardowy profil szerokości. Użyj osobnej drogi przejściowej przed przebudową węzła.");
                bool sameWidth=old.WidthMetres.Value.HasValue&&l.WidthMetres.Value.HasValue?Math.Abs(old.WidthMetres.Value.Value-l.WidthMetres.Value.Value)<1e-9:old.WidthMetres.Value==l.WidthMetres.Value;
                var width=sameWidth?old.WidthMetres:new MeasuredValue(l.WidthMetres.Value,DataStatus.Manual);
                return new Lane(l.Id,l.Direction,width,l.Kind,old.Access,l.RightMarking,l.Turns,carriageway:old.Carriageway);
            });
            var relations=preserveRelations?before.LaneRelations.Where(r=>ids.Contains(r.From)&&ids.Contains(r.To)).Concat(road.LaneRelations.Where(r=>!previous.ContainsKey(r.From)||!previous.ContainsKey(r.To))):road.LaneRelations;
            return new Road(road.Id,before.Name,road.Alignment,lanes,road.Elevation,road.Anchor,road.LateralOffset,road.LeftMarking,relations,before.Physical);
        }
        internal static RoadPhysicalProfile InheritedPhysical(MapDocument map,Junction previous)=>previous==null?RoadPhysicalProfile.Default:RoadPhysicalProfile.Envelope(previous.OwnedRoads.Where(map.Entities.ContainsKey).Select(id=>((Road)map.Entities[id]).Physical));
        public static JunctionProposal Create(MapDocument source,WorldPoint centre,JunctionSettings settings,Junction previous=null,EntityId? id=null,RoadSpatialIndex spatial=null,bool preserveAttachments=false,IReadOnlyList<EntityId> armIds=null,bool deferPlacement=false,bool resolveIslandConflicts=false)
        {
            if(settings.Roundabout!=null)
            {
                try{return RoundaboutGenerator.Create(source,centre,settings,previous,id,armIds,deferPlacement,resolveIslandConflicts);}
                catch(ArgumentException e){var old=previous!=null&&source.Entities.TryGetValue(previous.Id,out var saved)?saved as Junction:null;var owned=old?.OwnedRoads.Select(r=>(Road)source.Entities[r]).ToArray()??Array.Empty<Road>();return new JunctionProposal(source,old,owned,old==null?null:JunctionGeometry.Build(old,owned.ToDictionary(r=>r.Id)),e.Message);}
            }
            if(previous?.Roundabout!=null)throw new ArgumentException("Przekształcanie ronda w zwykły węzeł wymaga osobnej operacji.");
            int count=settings.Approaches.Count;
            if(armIds==null&&previous!=null&&previous.Arms.Count!=count)throw new ArgumentException("Podaj mapowanie zmienionych wlotów.");
            var roads=new Road[count];var ids=armIds?.ToArray()??previous?.Arms.ToArray()??Enumerable.Range(0,count).Select(_=>EntityId.New()).ToArray();
            if(ids.Length!=count||ids.Distinct().Count()!=count)throw new ArgumentException("Niepoprawna lista identyfikatorów wlotów.");
            var movements=new List<JunctionMovement>();var at=new WorldPoint(centre.X,settings.Height,centre.Z);var physical=InheritedPhysical(source,previous);
            for(int arm=0;arm<count;arm++)
            {
                var direction=settings.Outward(arm);var approach=settings.Approaches[arm];var p=approach.Profile();
                if(source.Entities.TryGetValue(ids[arm],out var existing)&&existing is Road oldRoad)p=RoadProfiles.MatchToRoad(p,oldRoad);else p=p.Instantiate();
                var start=settings.Start(at,arm);var a=new WorldPoint(start.X,0,start.Z);var b=(direction*approach.Length).AddTo(a);
                roads[arm]=PreserveOwnedMetadata(source,p.Apply(RoadAuthoring.Segment(ids[arm],"Wlot "+(arm+1),AlignmentSegment.Line(a,b),p.Lanes,settings.Height,settings.Height)).With(physical:physical));
            }
            for(int from=0;from<count;from++)for(int to=0;to<count;to++)
            {
                if(from==to)continue;var incoming=settings.Outward(from)*-1;var outgoing=settings.Outward(to);
                double cross=incoming.X*outgoing.Z-incoming.Z*outgoing.X;var turn=Vector3d.Dot(incoming,outgoing)>Math.Cos(Math.PI/6)?JunctionTurn.Straight:cross>0?JunctionTurn.Left:JunctionTurn.Right;
                var a=roads[from].Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Reverse().ToArray();
                var b=roads[to].Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).ToArray();
                if(b.Length==0)continue;
                for(int lane=0;lane<a.Length;lane++)
                {
                    if(turn==JunctionTurn.Left&&lane!=0||turn==JunctionTurn.Right&&lane!=a.Length-1)continue;
                    int target=turn==JunctionTurn.Left?0:turn==JunctionTurn.Right?b.Length-1:Math.Min(lane,b.Length-1);
                    var start=new RoadEndpointEditing.EndFrame(roads[from],RoadEnd.Start).Port(a[lane].Id);var end=new RoadEndpointEditing.EndFrame(roads[to],RoadEnd.Start).Port(b[target].Id);
                    double angle=Math.Acos(Math.Max(-1,Math.Min(1,Vector3d.Dot(incoming,outgoing))));
                    double factor=angle<1e-5?1.0/3:(2.0/3)*Math.Tan(angle/4)/Math.Sin(angle/2);
                    double armLength=Vector3d.Between(start,end).HorizontalLength*factor;
                    var path=new ReferenceAlignment(new[]{AlignmentSegment.Bezier(start,(incoming*armLength).AddTo(start),(outgoing*-armLength).AddTo(end),end)});
                    var old=previous?.Movements.FirstOrDefault(m=>m.From.LaneId==a[lane].Id&&m.To.LaneId==b[target].Id);
                    bool compatible=false;
                    if(old!=null)
                    {
                        var first=old.Path.Segments[0];var last=old.Path.Segments.Last();
                        compatible=Vector3d.Between(first.Start,start).Length<1e-6&&Vector3d.Between(last.End,end).Length<1e-6&&Vector3d.Dot(CurveMath.Derivative(first,0).Normalized,incoming)>1-1e-10&&Vector3d.Dot(CurveMath.Derivative(last,1).Normalized,outgoing)>1-1e-10;
                    }
                    if(old?.ManualPath==true&&!compatible)path=JunctionPathEditing.Retarget(old.Path,start,end,incoming,outgoing,previous,at,settings);
                    movements.Add(new JunctionMovement(old?.Id??EntityId.New(),new LaneEndpoint(roads[from].Id,a[lane].Id,RoadEnd.Start),new LaneEndpoint(roads[to].Id,b[target].Id,RoadEnd.Start),turn,compatible?old.Path:path,old?.Enabled??true,old?.ManualConnection??false,old?.ManualPath??false));
                }
            }
            if(previous!=null)foreach(var old in previous.Movements.Where(m=>m.ManualConnection&&!movements.Any(n=>n.From.LaneId==m.From.LaneId&&n.To.LaneId==m.To.LaneId)))
            {
                var a=roads.FirstOrDefault(r=>r.Id==old.From.RoadId);var b=roads.FirstOrDefault(r=>r.Id==old.To.RoadId);
                if(a==null||b==null||!a.Lanes.Any(l=>l.Id==old.From.LaneId)||!b.Lanes.Any(l=>l.Id==old.To.LaneId))continue;
                var incoming=new RoadEndpointEditing.EndFrame(a,RoadEnd.Start);var outgoing=new RoadEndpointEditing.EndFrame(b,RoadEnd.Start);
                var turn=Vector3d.Dot(incoming.Tangent*-1,outgoing.Tangent)>Math.Cos(Math.PI/6)?JunctionTurn.Straight:incoming.Tangent.X*-outgoing.Tangent.Z+incoming.Tangent.Z*outgoing.Tangent.X>0?JunctionTurn.Left:JunctionTurn.Right;
                var path=JunctionPathEditing.Retarget(old.Path,incoming.Port(old.From.LaneId),outgoing.Port(old.To.LaneId),incoming.Tangent*-1,outgoing.Tangent,previous,at,settings);
                movements.Add(new JunctionMovement(old.Id,old.From,old.To,turn,path,old.Enabled,true,old.ManualPath));
            }
            for(int arm=0;arm<count;arm++)roads[arm]=Arrows(roads[arm],movements);
            var junction=new Junction(previous?.Id??id??EntityId.New(),at,settings,ids,movements,previous?.Corners.Where(c=>ids.Contains(c.FromArm)&&ids.Contains(c.ToArm)),previous?.Islands,controls:previous?.Controls.Where(c=>ids.Contains(c.Approach)));JunctionGeometry geometry=null;string error=null;
            try
            {
                if(previous!=null&&previous.Movements.Any(old=>(!old.Enabled||old.ManualConnection||old.ManualPath)&&ids.Contains(old.From.RoadId)&&ids.Contains(old.To.RoadId)&&!movements.Any(m=>m.Id==old.Id)))throw new ArgumentException("Zmiana usunęłaby ręczny lub wyłączony przejazd. Najpierw usuń jego nadpisanie albo zachowaj pasy.");
                var shape=JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id),false);
                for(int i=0;i<movements.Count;i++)
                {
                    var movement=movements[i];if(!movement.Enabled||movement.ManualPath||shape.PathFits(junction,movement))continue;
                    var s=movement.Path.Segments[0];if(movement.Path.Segments.Count!=1)continue;
                    foreach(double scale in new[]{0.8,0.9,1.1,1.2,1.35,1.5,0.65,0.5,0.35,0.2,0.1,0.05})
                    {
                        var path=new ReferenceAlignment(new[]{AlignmentSegment.Bezier(s.Start,(Vector3d.Between(s.Start,s.Control1)*scale).AddTo(s.Start),(Vector3d.Between(s.End,s.Control2)*scale).AddTo(s.End),s.End)});
                        var candidate=movement.WithPath(path,false);if(shape.PathFits(junction,candidate)){movements[i]=candidate;break;}
                    }
                    if(!shape.PathFits(junction,movements[i])&&settings.BoundaryDriven)
                    {
                        var first=movement.Path.Segments[0];var last=movement.Path.Segments.Last();var begin=first.Start;var finish=last.End;
                        var enter=CurveMath.Derivative(first,0).Normalized;var leave=CurveMath.Derivative(last,1).Normalized;var through=Vector3d.Between(begin,finish).Normalized;
                        double left=Vector3d.Between(begin,at).HorizontalLength,right=Vector3d.Between(at,finish).HorizontalLength;
                        var routed=new ReferenceAlignment(new[]{AlignmentSegment.Bezier(begin,(enter*(left*.45)).AddTo(begin),(through*(-left*.2)).AddTo(at),at),AlignmentSegment.Bezier(at,(through*(right*.2)).AddTo(at),(leave*(-right*.45)).AddTo(finish),finish)});
                        var candidate=movement.WithPath(routed,false);if(shape.PathFits(junction,candidate))movements[i]=candidate;
                    }
                }
                if(resolveIslandConflicts)for(int i=0;i<movements.Count;i++)if(movements[i].Enabled&&shape.IslandAccess(junction,movements[i])==VehicleAccess.None)movements[i]=movements[i].WithEnabled(false);
                for(int arm=0;arm<count;arm++)roads[arm]=Arrows(roads[arm],movements);
                junction=new Junction(junction.Id,at,settings,ids,movements,junction.Corners,junction.Islands,controls:junction.Controls);
                geometry=JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id));
                foreach(var road in roads){var g=RoadGeometry.Build(road);if(!source.Area.Contains(g.Bounds.Min)||!source.Area.Contains(g.Bounds.Max))throw new ArgumentException("Skrzyżowanie wychodzi poza mapę.");}
                if(!source.Area.Contains(geometry.Bounds.Min)||!source.Area.Contains(geometry.Bounds.Max))throw new ArgumentException("Skrzyżowanie wychodzi poza mapę.");
                if(!deferPlacement)JunctionRules.ValidatePlacement(source,junction,roads,geometry,previous,spatial,preserveAttachments);
                if(!deferPlacement)RoadClearance.ValidateChanges(source,roads,new[]{junction});
            }
            catch(ArgumentException e){error=e.Message;}
            string summary=null;
            if(previous!=null)
            {
                int removed=previous.Movements.Count(old=>!movements.Any(m=>m.Id==old.Id));int changed=movements.Count(m=>previous.Movements.Any(old=>old.Id==m.Id&&!ReferenceEquals(old.Path,m.Path)));
                summary=$"Przebudowano tory: {changed}; usunięto automatyczne przejazdy: {removed}. Zachowane pary utrzymują ID i blokady.";
            }
            return new JunctionProposal(source,junction,roads,geometry,error,summary);
        }
    }
}
