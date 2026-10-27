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
        public JunctionApproach(double angleDegrees,double distance=18,double length=30,int incoming=1,int outgoing=1,double laneWidth=3.5,double leftShoulder=0.75,double rightShoulder=0.75,double offsetX=0,double offsetZ=0)
        {
            foreach(double v in new[]{angleDegrees,distance,length,laneWidth,leftShoulder,rightShoulder,offsetX,offsetZ})Measurements.Finite(v,"approach");
            if(incoming<0||outgoing<0||incoming+outgoing<1||incoming>8||outgoing>8||laneWidth<2||laneWidth>5||leftShoulder<0||leftShoulder>5||rightShoulder<0||rightShoulder>5||distance<8||distance>200||length<10||length>500||Math.Abs(offsetX)>100||Math.Abs(offsetZ)>100)
                throw new ArgumentException("Wlot: 0–8 pasów w kierunku, co najmniej jeden pas, szerokość 2–5 m, pobocze 0–5 m, odległość 8–200 m, długość 10–500 m.");
            AngleDegrees=(angleDegrees%360+360)%360;Distance=distance;Length=length;Incoming=incoming;Outgoing=outgoing;LaneWidth=laneWidth;LeftShoulder=leftShoulder;RightShoulder=rightShoulder;OffsetX=offsetX;OffsetZ=offsetZ;
        }
        public JunctionApproach With(double? angle=null,double? distance=null,double? length=null,int? incoming=null,int? outgoing=null,double? width=null,double? left=null,double? right=null,double? offsetX=null,double? offsetZ=null)=>
            new JunctionApproach(angle??AngleDegrees,distance??Distance,length??Length,incoming??Incoming,outgoing??Outgoing,width??LaneWidth,left??LeftShoulder,right??RightShoulder,offsetX??OffsetX,offsetZ??OffsetZ);
        public RoadProfileDefinition Profile()
        {
            var lanes=new List<Lane>();
            void Add(LaneDirection direction,LaneKind kind,double width,BoundaryMarking marking)=>lanes.Add(new Lane(EntityId.New(),direction,new MeasuredValue(width,DataStatus.Default),kind,kind==LaneKind.Shoulder?VehicleAccess.None:VehicleAccess.All,marking,kind==LaneKind.Shoulder?LaneTurns.None:LaneTurns.Straight));
            if(LeftShoulder>0)Add(LaneDirection.AgainstAlignment,LaneKind.Shoulder,LeftShoulder,BoundaryMarking.Solid);
            for(int i=0;i<Incoming;i++)Add(LaneDirection.AgainstAlignment,LaneKind.Driving,LaneWidth,i==Incoming-1?(Outgoing>0?BoundaryMarking.DoubleSolid:BoundaryMarking.Solid):BoundaryMarking.Dashed);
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
        public JunctionSettings(double radius=18,double approachLength=30,double laneWidth=3.5,int lanesPerDirection=1,double yawDegrees=0,double height=0,IEnumerable<JunctionApproach> approaches=null)
        {
            foreach(double v in new[]{radius,approachLength,laneWidth,yawDegrees,height})Measurements.Finite(v,"junction");
            if(lanesPerDirection<1||lanesPerDirection>2||laneWidth<2||laneWidth>5||radius<lanesPerDirection*laneWidth+7||radius>100||approachLength<20||approachLength>200||Math.Abs(height)>10000)throw new ArgumentException("Niepoprawne parametry bazowe skrzyżowania.");
            Radius=radius;ApproachLength=approachLength;LaneWidth=laneWidth;LanesPerDirection=lanesPerDirection;YawDegrees=(yawDegrees%360+360)%360;Height=height;
            var list=(approaches??new[]{180.0,0,270}.Select(a=>new JunctionApproach(a,radius,approachLength,lanesPerDirection,lanesPerDirection,laneWidth))).ToArray();
            if(list.Length<2||list.Length>16||list.Any(a=>a==null))throw new ArgumentException("Skrzyżowanie wymaga 2–16 niezależnych wlotów.");
            Approaches=Array.AsReadOnly(list);
        }
        public double HalfWidth=>Approaches.Max(a=>(a.Incoming+a.Outgoing)*a.LaneWidth/2+Math.Max(a.LeftShoulder,a.RightShoulder));
        public JunctionSettings WithApproach(int index,JunctionApproach approach)
        {if(index<0||index>=Approaches.Count)throw new ArgumentOutOfRangeException(nameof(index));return new JunctionSettings(Radius,ApproachLength,LaneWidth,LanesPerDirection,YawDegrees,Height,Approaches.Select((a,i)=>i==index?approach:a));}
        public JunctionSettings WithGlobal(double? yaw=null,double? height=null)=>new JunctionSettings(Radius,ApproachLength,LaneWidth,LanesPerDirection,yaw??YawDegrees,height??Height,Approaches);
        public Vector3d Outward(int arm)
        {double angle=(YawDegrees+Approaches[arm].AngleDegrees)*Math.PI/180;return new Vector3d(Math.Cos(angle),0,Math.Sin(angle));}
        public WorldPoint Start(WorldPoint centre,int arm)
        {var a=Approaches[arm];return Transform(centre,Math.Cos(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetX,Math.Sin(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetZ);}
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
        public JunctionMovement(EntityId id,LaneEndpoint from,LaneEndpoint to,JunctionTurn turn,ReferenceAlignment path,bool enabled=true)
        {if(id.IsEmpty||!Enum.IsDefined(typeof(JunctionTurn),turn))throw new ArgumentException("Niepoprawny ruch skrzyżowania.");Id=id;From=from??throw new ArgumentNullException(nameof(from));To=to??throw new ArgumentNullException(nameof(to));Path=path??throw new ArgumentNullException(nameof(path));Turn=turn;Enabled=enabled;}
        public JunctionMovement WithEnabled(bool enabled)=>new JunctionMovement(Id,From,To,Turn,Path,enabled);
    }
    public sealed class Junction : MapEntity
    {
        public WorldPoint Centre { get; }
        public JunctionSettings Settings { get; }
        public IReadOnlyList<EntityId> Arms { get; }
        public IReadOnlyList<JunctionMovement> Movements { get; }
        public Junction(EntityId id,WorldPoint centre,JunctionSettings settings,IEnumerable<EntityId> arms,IEnumerable<JunctionMovement> movements):base(id)
        {
            Settings=settings??throw new ArgumentNullException(nameof(settings));Centre=new WorldPoint(centre.X,settings.Height,centre.Z);
            var a=arms?.ToArray()??throw new ArgumentNullException(nameof(arms));var m=movements?.ToArray()??throw new ArgumentNullException(nameof(movements));
            if(a.Length!=settings.Approaches.Count||a.Distinct().Count()!=a.Length||a.Any(x=>x.IsEmpty)||m.Any(x=>x==null))throw new ArgumentException("Liczba wlotów nie pasuje do ustawień skrzyżowania.");
            Arms=Array.AsReadOnly(a);Movements=Array.AsReadOnly(m);
        }
        public Junction SetMovement(EntityId id,bool enabled)
        {if(!Movements.Any(m=>m.Id==id))throw new ArgumentException("Nie znaleziono ruchu.");return new Junction(Id,Centre,Settings,Arms,Movements.Select(m=>m.Id==id?m.WithEnabled(enabled):m));}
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
            var junction=source.SetMovement(id,enabled);var roads=junction.Arms.Select(a=>Arrows((Road)map.Entities[a],junction.Movements)).ToArray();
            return new JunctionProposal(map,junction,roads,JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id)),null);
        }
        private static Road Arrows(Road road,IReadOnlyList<JunctionMovement> movements)=>road.With(lanes:road.Lanes.Select(l=>
        {
            if(!l.IsMotorLane||l.Direction!=LaneDirection.AgainstAlignment)return l;
            LaneTurns turns=LaneTurns.None;foreach(var m in movements.Where(m=>m.From.LaneId==l.Id&&m.Enabled))turns|=m.Turn==JunctionTurn.Straight?LaneTurns.Straight:m.Turn==JunctionTurn.Left?LaneTurns.Left:LaneTurns.Right;
            return new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,l.Access,l.RightMarking,turns,l.WidthProfile,l.Carriageway);
        }));
        public static JunctionProposal Create(MapDocument source,WorldPoint centre,JunctionSettings settings,Junction previous=null,EntityId? id=null,RoadSpatialIndex spatial=null,bool preserveAttachments=false)
        {
            int count=settings.Approaches.Count;
            if(previous!=null&&previous.Arms.Count!=count)throw new ArgumentException("Zmiana liczby wlotów jest zakresem następnego kroku edytora.");
            var roads=new Road[count];var ids=previous?.Arms.ToArray()??Enumerable.Range(0,count).Select(_=>EntityId.New()).ToArray();
            var movements=new List<JunctionMovement>();var at=new WorldPoint(centre.X,settings.Height,centre.Z);
            for(int arm=0;arm<count;arm++)
            {
                var direction=settings.Outward(arm);var approach=settings.Approaches[arm];var p=approach.Profile();
                if(previous!=null)p=RoadProfiles.MatchToRoad(p,(Road)source.Entities[ids[arm]]);else p=p.Instantiate();
                var start=settings.Start(at,arm);var a=new WorldPoint(start.X,0,start.Z);var b=(direction*approach.Length).AddTo(a);
                roads[arm]=p.Apply(RoadAuthoring.Segment(ids[arm],"Wlot "+(arm+1),AlignmentSegment.Line(a,b),p.Lanes,settings.Height,settings.Height));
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
                    movements.Add(new JunctionMovement(old?.Id??EntityId.New(),new LaneEndpoint(roads[from].Id,a[lane].Id,RoadEnd.Start),new LaneEndpoint(roads[to].Id,b[target].Id,RoadEnd.Start),turn,compatible?old.Path:path,old?.Enabled??true));
                }
            }
            for(int arm=0;arm<count;arm++)roads[arm]=Arrows(roads[arm],movements);
            var junction=new Junction(previous?.Id??id??EntityId.New(),at,settings,ids,movements);JunctionGeometry geometry=null;string error=null;
            try
            {
                if(previous!=null&&previous.Movements.Any(old=>!old.Enabled&&!movements.Any(m=>m.Id==old.Id)))throw new ArgumentException("Zmiana usunęłaby ręcznie wyłączony przejazd. Najpierw przywróć ten przejazd albo zachowaj jego pasy.");
                geometry=JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id));
                foreach(var road in roads){var g=RoadGeometry.Build(road);if(!source.Area.Contains(g.Bounds.Min)||!source.Area.Contains(g.Bounds.Max))throw new ArgumentException("Skrzyżowanie wychodzi poza mapę.");}
                if(!source.Area.Contains(geometry.Bounds.Min)||!source.Area.Contains(geometry.Bounds.Max))throw new ArgumentException("Skrzyżowanie wychodzi poza mapę.");
                JunctionRules.ValidatePlacement(source,junction,roads,geometry,previous,spatial,preserveAttachments);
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
