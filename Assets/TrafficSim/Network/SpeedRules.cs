using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Network
{
    public readonly struct CompiledSpeedSection
    {
        public readonly int Lane;
        public readonly double From,To;
        public readonly EntityId? RuleId;
        public readonly MeasuredValue MetresPerSecond;
        public readonly bool IsReset;
        internal CompiledSpeedSection(int lane,double from,double to,SpeedLimit rule)
        {Lane=lane;From=from;To=to;RuleId=rule?.Id;IsReset=rule?.Kind==SpeedRuleKind.End;MetresPerSecond=rule==null||IsReset?null:rule.MetresPerSecond;}
    }
    public static class SpeedRules
    {
        public static bool Applies(SpeedLimit rule,Lane lane)=>lane.IsTrafficLane&&(!rule.LaneId.HasValue||rule.LaneId.Value==lane.Id)&&(!rule.Direction.HasValue||rule.Direction.Value==lane.Direction);
        public static IReadOnlyList<CompiledSpeedSection> Compile(MapDocument map,IReadOnlyList<CompiledLane> lanes,IReadOnlyList<CompiledSpeedLimit> anchors,ICollection<NetworkIssue> issues)
        {
            var rules=map.Entities.Values.OfType<SpeedLimit>().ToDictionary(r=>r.Id);var owners=map.Entities.Values.OfType<Junction>().SelectMany(j=>j.OwnedRoads).ToHashSet();var laneIndex=lanes.Select((lane,index)=>(lane,index)).ToDictionary(p=>p.lane.LaneId,p=>p.index);
            var byLane=anchors.GroupBy(a=>a.Lane).ToDictionary(g=>g.Key,g=>g.Select(a=>rules[a.Id]).ToArray());var events=new List<SpeedLimit>[lanes.Count];var lengths=new double[lanes.Count];double Travel(int i,double station)=>lanes[i].Direction==LaneDirection.AlongAlignment?station:lengths[i]-station;
            for(int i=0;i<lanes.Count;i++)
            {
                lengths[i]=lanes[i].Stations.Max();int lane=i;events[i]=new List<SpeedLimit>();
                foreach(var group in (byLane.TryGetValue(lane,out var selected)?selected:Array.Empty<SpeedLimit>()).GroupBy(r=>Math.Max(0,Math.Min(lengths[lane],r.StationMetres))).OrderBy(g=>Travel(lane,g.Key)))
                {
                    int priority=group.Max(r=>r.LaneId.HasValue?1:0);var best=group.Where(r=>(r.LaneId.HasValue?1:0)==priority).OrderBy(r=>r.Id).ToArray();var first=best[0];
                    if(best.Skip(1).Any(r=>r.Kind!=first.Kind||r.MetresPerSecond.Value!=first.MetresPerSecond.Value))issues.Add(new NetworkIssue(NetworkSeverity.Error,"ConflictingSpeedRules",first.Id,"Różne reguły prędkości w tej samej stacji i zakresie pasa.",lanes[i].LaneId));
                    else if(best.Length>1)issues.Add(new NetworkIssue(NetworkSeverity.Warning,"DuplicateSpeedRule",first.Id,"Powtórzona reguła prędkości w tej samej stacji.",lanes[i].LaneId));
                    events[i].Add(first);
                }
            }
            var incoming=new Dictionary<int,int>();foreach(var link in map.Entities.Values.OfType<LaneConnection>())if(laneIndex.TryGetValue(link.From.LaneId,out int a)&&laneIndex.TryGetValue(link.To.LaneId,out int b))incoming[b]=a;
            // Memoized backwards traversal gives cycle-safe inheritance through ordinary continuation ports only.
            var resolved=new Dictionary<int,SpeedLimit>();
            SpeedLimit Enter(int lane)
            {
                var seen=new HashSet<int>();var path=new List<int>();int current=lane;SpeedLimit value=null;
                while(!owners.Contains(lanes[current].RoadId)&&incoming.TryGetValue(current,out int previous)&&!owners.Contains(lanes[previous].RoadId))
                {
                    if(events[previous].Count>0){value=events[previous].Last();break;}if(resolved.TryGetValue(previous,out value))break;if(!seen.Add(previous))break;path.Add(previous);current=previous;
                }
                foreach(int p in path)resolved[p]=value;resolved[lane]=value;return value;
            }
            var result=new List<CompiledSpeedSection>();
            for(int i=0;i<lanes.Count;i++)
            {
                var state=Enter(i);double from=0;
                void Add(double end){if(end-from<1e-8)return;double a=lanes[i].Direction==LaneDirection.AlongAlignment?from:lengths[i]-end,b=lanes[i].Direction==LaneDirection.AlongAlignment?end:lengths[i]-from;result.Add(new CompiledSpeedSection(i,a,b,state));}
                foreach(var rule in events[i]){double to=Math.Max(0,Math.Min(lengths[i],Travel(i,rule.StationMetres)));Add(to);from=to;state=rule;}Add(lengths[i]);
            }
            return Array.AsReadOnly(result.OrderBy(s=>s.Lane).ThenBy(s=>s.From).ToArray());
        }
    }
}
