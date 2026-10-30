using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
namespace TrafficSim.Network
{
    public enum RoadSignKind { BuiltUp, Expressway, Motorway }
    /// <summary>Visual road board; deliberately has no speed-rule semantics yet.</summary>
    public sealed class RoadSign : MapEntity
    {
        public EntityId RoadId {get;}
        public double Station {get;}
        public LaneDirection Direction {get;}
        public RoadSignKind Kind {get;}
        public bool End {get;}
        public RoadSign(EntityId id,EntityId road,double station,LaneDirection direction,RoadSignKind kind,bool end=false):base(id)
        {if(road.IsEmpty||Measurements.Finite(station,nameof(station))<0||!Enum.IsDefined(typeof(LaneDirection),direction)||!Enum.IsDefined(typeof(RoadSignKind),kind))throw new ArgumentException("Niepoprawna kotwica znaku obszarowego.");RoadId=road;Station=station;Direction=direction;Kind=kind;End=end;}
        public RoadSign WithAnchor(EntityId road,double station,bool reverse=false)=>new RoadSign(Id,road,station,reverse?(Direction==LaneDirection.AlongAlignment?LaneDirection.AgainstAlignment:LaneDirection.AlongAlignment):Direction,Kind,End);
        public string Code=>Kind==RoadSignKind.BuiltUp?(End?"D-43":"D-42"):Kind==RoadSignKind.Expressway?(End?"D-8":"D-7"):(End?"D-10":"D-9");
        public static IEnumerable<RoadSign> Remap(MapDocument map,IEnumerable<RoadStationRemap> remapping,IEnumerable<MapEntity> supplied)
        {
            var skip=supplied.Select(e=>e.Id).ToHashSet();var parts=remapping.GroupBy(r=>r.SourceRoad).ToDictionary(g=>g.Key,g=>g.ToArray());
            foreach(var sign in map.Entities.Values.OfType<RoadSign>().Where(s=>!skip.Contains(s.Id)))if(parts.TryGetValue(sign.RoadId,out var choices))
            {var part=choices.FirstOrDefault(p=>sign.Station>=p.From-1e-7&&sign.Station<=p.To+1e-7);if(part==null)throw new ArgumentException("Cięcie usunęłoby znak obszarowy; przesuń go wcześniej.");yield return sign.WithAnchor(part.TargetRoad,part.MapStation(sign.Station),part.MapStation(part.To)<part.MapStation(part.From));}
        }
    }
}
