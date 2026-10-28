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
        public IReadOnlyList<EntityId> CrossedLanes { get; }
        internal RoundaboutMerge(EntityId entry,EntityId circulating,EntityId target,IEnumerable<EntityId> crossed){EntryMovement=entry;CirculatingLane=circulating;TargetLane=target;CrossedLanes=System.Array.AsReadOnly(crossed.ToArray());}
    }
    public sealed class RoundaboutExit
    {
        public EntityId Movement { get; }
        public IReadOnlyList<EntityId> CrossedLanes { get; }
        internal RoundaboutExit(EntityId movement,IEnumerable<EntityId> crossed){Movement=movement;CrossedLanes=System.Array.AsReadOnly(crossed.ToArray());}
    }
    public sealed class CompiledRoundabout
    {
        public EntityId Id { get; }
        public WorldPoint Centre { get; }
        public IReadOnlyList<EntityId> CirculatingLanes { get; }
        public IReadOnlyList<RoundaboutMerge> Entries { get; }
        public IReadOnlyList<RoundaboutExit> Exits { get; }
        public int LaneCount { get; }
        public IReadOnlyList<RoundaboutLaneChange> LaneChanges { get; }
        public IReadOnlyList<EntityId> Bypasses { get; }
        internal CompiledRoundabout(MapDocument map,Junction junction)
        {
            Id=junction.Id;Centre=junction.Centre;var sections=junction.Roundabout.Sections;LaneCount=junction.Settings.Roundabout.LaneCount;LaneChanges=junction.Roundabout.LaneChanges;Bypasses=System.Array.AsReadOnly(junction.Roundabout.Bypasses.Where(b=>junction.Movements.Single(m=>m.Id==b.Id).Enabled).Select(b=>b.Id).ToArray());
            CirculatingLanes=System.Array.AsReadOnly(sections.SelectMany(s=>((Road)map.Entities[s.RoadId]).Lanes.Select(l=>l.Id)).ToArray());
            Entries=System.Array.AsReadOnly(junction.Movements.Where(m=>m.Enabled&&junction.Arms.Contains(m.From.RoadId)&&!Bypasses.Contains(m.Id)).Select(m=>
            {int index=sections.ToList().FindIndex(s=>s.RoadId==m.To.RoadId);var target=(Road)map.Entities[m.To.RoadId];int lane=target.Lanes.ToList().FindIndex(l=>l.Id==m.To.LaneId);var before=(Road)map.Entities[sections[(index+sections.Count-1)%sections.Count].RoadId];return new RoundaboutMerge(m.Id,before.Lanes[lane].Id,m.To.LaneId,before.Lanes.Skip(lane).Select(l=>l.Id));}).ToArray());
            Exits=System.Array.AsReadOnly(junction.Movements.Where(m=>m.Enabled&&sections.Any(s=>s.RoadId==m.From.RoadId)).Select(m=>{var road=(Road)map.Entities[m.From.RoadId];int index=road.Lanes.ToList().FindIndex(l=>l.Id==m.From.LaneId);return new RoundaboutExit(m.Id,road.Lanes.Skip(index+1).Select(l=>l.Id));}).ToArray());
        }
    }
}
