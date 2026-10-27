using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum JunctionTurn { Straight, Left, Right }
    public sealed class TJunctionSettings
    {
        public double Radius { get; }
        public double ApproachLength { get; }
        public double LaneWidth { get; }
        public int LanesPerDirection { get; }
        public double YawDegrees { get; }
        public double Height { get; }
        public TJunctionSettings(double radius=18,double approachLength=30,double laneWidth=3.5,int lanesPerDirection=1,double yawDegrees=0,double height=0)
        {
            Measurements.Finite(radius,nameof(radius));Measurements.Finite(approachLength,nameof(approachLength));Measurements.Finite(laneWidth,nameof(laneWidth));Measurements.Finite(yawDegrees,nameof(yawDegrees));Measurements.Finite(height,nameof(height));
            if(lanesPerDirection<1||lanesPerDirection>2||laneWidth<2||laneWidth>5||radius<lanesPerDirection*laneWidth+7||radius>100||approachLength<20||approachLength>200||Math.Abs(height)>10000)
                throw new ArgumentException("T: 1+1 lub 2+2, pas 2–5 m, wlot 20–200 m; promień co najmniej liczba pasów × szerokość + 7 m i najwyżej 100 m.");
            Radius=radius;ApproachLength=approachLength;LaneWidth=laneWidth;LanesPerDirection=lanesPerDirection;YawDegrees=(yawDegrees%360+360)%360;Height=height;
        }
        public double HalfWidth=>LanesPerDirection*LaneWidth+0.75;
        public Vector3d Outward(int arm)
        {double angle=(YawDegrees+(arm==0?180:arm==1?0:270))*Math.PI/180;return new Vector3d(Math.Cos(angle),0,Math.Sin(angle));}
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
    public sealed class TJunction : MapEntity
    {
        public WorldPoint Centre { get; }
        public TJunctionSettings Settings { get; }
        public IReadOnlyList<EntityId> Arms { get; }
        public IReadOnlyList<JunctionMovement> Movements { get; }
        public TJunction(EntityId id,WorldPoint centre,TJunctionSettings settings,IEnumerable<EntityId> arms,IEnumerable<JunctionMovement> movements):base(id)
        {
            Settings=settings??throw new ArgumentNullException(nameof(settings));Centre=new WorldPoint(centre.X,settings.Height,centre.Z);
            var a=arms?.ToArray()??throw new ArgumentNullException(nameof(arms));var m=movements?.ToArray()??throw new ArgumentNullException(nameof(movements));
            if(a.Length!=3||a.Distinct().Count()!=3||a.Any(x=>x.IsEmpty)||m.Any(x=>x==null))throw new ArgumentException("T wymaga trzech własnych wlotów.");
            Arms=Array.AsReadOnly(a);Movements=Array.AsReadOnly(m);
        }
        public TJunction SetMovement(EntityId id,bool enabled)
        {if(!Movements.Any(m=>m.Id==id))throw new ArgumentException("Nie znaleziono ruchu.");return new TJunction(Id,Centre,Settings,Arms,Movements.Select(m=>m.Id==id?m.WithEnabled(enabled):m));}
    }
    public sealed class TJunctionProposal
    {
        public MapDocument Source { get; }
        public TJunction Junction { get; }
        public IReadOnlyList<Road> Roads { get; }
        public JunctionGeometry Geometry { get; }
        public string Error { get; }
        public bool Valid=>Error==null;
        internal TJunctionProposal(MapDocument source,TJunction junction,Road[] roads,JunctionGeometry geometry,string error)
        {Source=source;Junction=junction;Roads=Array.AsReadOnly(roads);Geometry=geometry;Error=error;}
    }
    public static class TJunctionGenerator
    {
        public static TJunctionProposal SetMovement(MapDocument map,TJunction source,EntityId id,bool enabled)
        {
            var junction=source.SetMovement(id,enabled);var roads=junction.Arms.Select(a=>Arrows((Road)map.Entities[a],junction.Movements)).ToArray();
            return new TJunctionProposal(map,junction,roads,JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id)),null);
        }
        private static Road Arrows(Road road,IReadOnlyList<JunctionMovement> movements)=>road.With(lanes:road.Lanes.Select(l=>
        {
            if(!l.IsMotorLane||l.Direction!=LaneDirection.AgainstAlignment)return l;
            LaneTurns turns=LaneTurns.None;foreach(var m in movements.Where(m=>m.From.LaneId==l.Id&&m.Enabled))turns|=m.Turn==JunctionTurn.Straight?LaneTurns.Straight:m.Turn==JunctionTurn.Left?LaneTurns.Left:LaneTurns.Right;
            return new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,l.Access,l.RightMarking,turns,l.WidthProfile,l.Carriageway);
        }));
        public static TJunctionProposal Create(MapDocument source,WorldPoint centre,TJunctionSettings settings,TJunction previous=null,EntityId? id=null,RoadSpatialIndex spatial=null)
        {
            var roads=new Road[3];var ids=previous?.Arms.ToArray()??new[]{EntityId.New(),EntityId.New(),EntityId.New()};
            var movements=new List<JunctionMovement>();var at=new WorldPoint(centre.X,settings.Height,centre.Z);
            for(int arm=0;arm<3;arm++)
            {
                var direction=settings.Outward(arm);var p=RoadProfiles.Create(settings.LanesPerDirection==1?0:4,settings.LaneWidth);
                if(previous!=null)p=RoadProfiles.MatchToRoad(p,(Road)source.Entities[ids[arm]]);else p=p.Instantiate();
                var a=(direction*settings.Radius).AddTo(new WorldPoint(at.X,0,at.Z));var b=(direction*(settings.Radius+settings.ApproachLength)).AddTo(new WorldPoint(at.X,0,at.Z));
                roads[arm]=p.Apply(RoadAuthoring.Segment(ids[arm],"Wlot T "+(arm+1),AlignmentSegment.Line(a,b),p.Lanes,settings.Height,settings.Height));
            }
            for(int from=0;from<3;from++)for(int to=0;to<3;to++)
            {
                if(from==to)continue;var incoming=settings.Outward(from)*-1;var outgoing=settings.Outward(to);
                double cross=incoming.X*outgoing.Z-incoming.Z*outgoing.X;var turn=Vector3d.Dot(incoming,outgoing)>0.99?JunctionTurn.Straight:cross>0?JunctionTurn.Left:JunctionTurn.Right;
                var a=roads[from].Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Reverse().ToArray();
                var b=roads[to].Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).ToArray();
                for(int lane=0;lane<a.Length;lane++)
                {
                    if(turn==JunctionTurn.Left&&lane!=0||turn==JunctionTurn.Right&&lane!=a.Length-1)continue;
                    int target=turn==JunctionTurn.Left?0:turn==JunctionTurn.Right?b.Length-1:lane;
                    var start=new RoadEndpointEditing.EndFrame(roads[from],RoadEnd.Start).Port(a[lane].Id);var end=new RoadEndpointEditing.EndFrame(roads[to],RoadEnd.Start).Port(b[target].Id);
                    double armLength=Vector3d.Between(start,end).HorizontalLength*(turn==JunctionTurn.Straight?1.0/3:0.39052429175127);
                    var path=new ReferenceAlignment(new[]{AlignmentSegment.Bezier(start,(incoming*armLength).AddTo(start),(outgoing*-armLength).AddTo(end),end)});
                    var old=previous?.Movements.FirstOrDefault(m=>m.From.LaneId==a[lane].Id&&m.To.LaneId==b[target].Id&&m.Turn==turn);
                    movements.Add(new JunctionMovement(old?.Id??EntityId.New(),new LaneEndpoint(roads[from].Id,a[lane].Id,RoadEnd.Start),new LaneEndpoint(roads[to].Id,b[target].Id,RoadEnd.Start),turn,path,old?.Enabled??true));
                }
            }
            for(int arm=0;arm<3;arm++)roads[arm]=Arrows(roads[arm],movements);
            var junction=new TJunction(previous?.Id??id??EntityId.New(),at,settings,ids,movements);JunctionGeometry geometry=null;string error=null;
            try
            {
                geometry=JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id));
                foreach(var road in roads){var g=RoadGeometry.Build(road);if(!source.Area.Contains(g.Bounds.Min)||!source.Area.Contains(g.Bounds.Max))throw new ArgumentException("Skrzyżowanie wychodzi poza mapę.");}
                if(!source.Area.Contains(geometry.Bounds.Min)||!source.Area.Contains(geometry.Bounds.Max))throw new ArgumentException("Skrzyżowanie wychodzi poza mapę.");
                JunctionRules.ValidatePlacement(source,junction,roads,geometry,previous,spatial);
            }
            catch(ArgumentException e){error=e.Message;}
            return new TJunctionProposal(source,junction,roads,geometry,error);
        }
    }
}
