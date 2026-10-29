using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>Evaluates references against the final group, never against partly updated neighbours.</summary>
    public sealed class RoadProfileBatchEdit
    {
        public IReadOnlyList<Road> Updated { get; }
        public IReadOnlyList<EntityId> DeleteIds { get; }
        public string Summary { get; }
        public RoadProfileBatchEdit(MapDocument document,IReadOnlyDictionary<EntityId,RoadProfileDefinition> profiles)
        {
            var updates=new Dictionary<EntityId,Road>();var lengths=new Dictionary<EntityId,double>();
            foreach(var pair in profiles)
            {
                if(!document.Entities.TryGetValue(pair.Key,out var entity)||!(entity is Road road))throw new ArgumentException("Zaznaczona droga już nie istnieje.");
                updates.Add(pair.Key,RoadProfiles.PreserveEndpointPositions(road,new RoadProfileEdit(document,road,pair.Value).Updated));
            }
            JunctionRules.ValidateOwnedEdits(document,updates.Values);
            var deleted=new HashSet<EntityId>();int connections=0,rules=0;
            foreach(var entity in document.Entities.Values)
            {
                if(entity is LaneConnection c && (updates.ContainsKey(c.From.RoadId)||updates.ContainsKey(c.To.RoadId)))
                {
                    var from=Resolve(c.From);var to=Resolve(c.To);
                    if(Invalid(c.From,from,true)||Invalid(c.To,to,false)||from!=null&&to!=null&&(from.Access&to.Access)==VehicleAccess.None)
                    {deleted.Add(c.Id);connections++;}
                }
                if(entity is SpeedLimit r && updates.TryGetValue(r.RoadId,out var road) && r.LaneId.HasValue)
                {
                    var lane=road.Lanes.FirstOrDefault(l=>l.Id==r.LaneId.Value);
                    if(lane==null||!lane.IsTrafficLane||lane.WidthMetres.Value.HasValue&&lane.WidthAt(r.StationMetres,Length(road))<0.05){deleted.Add(r.Id);rules++;}
                }
            }
            PedestrianCrossings.ValidateChanges(document,updates.Values);
            Updated=Array.AsReadOnly(updates.Values.OrderBy(r=>r.Id).ToArray());DeleteIds=Array.AsReadOnly(deleted.OrderBy(id=>id).ToArray());
            Summary=$"Zmieniono {updates.Count} odc. Usunięto {connections} nieaktualnych połączeń i {rules} reguł. Ctrl+Z cofa całą zmianę.";
            Road Road(EntityId id)=>updates.TryGetValue(id,out var changed)?changed:(Road)document.Entities[id];
            Lane Resolve(LaneEndpoint endpoint)=>Road(endpoint.RoadId).Lanes.FirstOrDefault(l=>l.Id==endpoint.LaneId);
            double Length(Road road){if(!lengths.TryGetValue(road.Id,out double length))lengths.Add(road.Id,length=AlignmentTable.Build(road.Alignment,road.Elevation).Length);return length;}
            bool Invalid(LaneEndpoint endpoint,Lane lane,bool exit)
            {
                if(lane==null||!lane.IsTrafficLane)return true;
                if(((lane.Direction==LaneDirection.AlongAlignment)==(endpoint.End==RoadEnd.End))!=exit)return true;
                return lane.WidthMetres.Value.HasValue && lane.WidthAt(endpoint.End==RoadEnd.Start?0:Length(Road(endpoint.RoadId)),Length(Road(endpoint.RoadId)))<0.05;
            }
        }
    }
}
