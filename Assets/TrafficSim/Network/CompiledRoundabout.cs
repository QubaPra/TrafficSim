using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Network
{
    public sealed class RoundaboutMerge
    {
        public EntityId EntryMovement { get; }
        public EntityId CirculatingLane { get; }
        public EntityId TargetLane { get; }
        internal RoundaboutMerge(EntityId entry,EntityId circulating,EntityId target){EntryMovement=entry;CirculatingLane=circulating;TargetLane=target;}
    }
    public sealed class CompiledRoundabout
    {
        public EntityId Id { get; }
        public WorldPoint Centre { get; }
        public IReadOnlyList<EntityId> CirculatingLanes { get; }
        public IReadOnlyList<RoundaboutMerge> Entries { get; }
        internal CompiledRoundabout(MapDocument map,Junction junction)
        {
            Id=junction.Id;Centre=junction.Centre;var sections=junction.Roundabout.Sections;
            CirculatingLanes=System.Array.AsReadOnly(sections.Select(s=>((Road)map.Entities[s.RoadId]).Lanes.Single().Id).ToArray());
            Entries=System.Array.AsReadOnly(junction.Movements.Where(m=>m.Enabled&&junction.Arms.Contains(m.From.RoadId)).Select(m=>
            {int index=sections.ToList().FindIndex(s=>s.RoadId==m.To.RoadId);return new RoundaboutMerge(m.Id,CirculatingLanes[(index+sections.Count-1)%sections.Count],CirculatingLanes[index]);}).ToArray());
        }
    }
}
