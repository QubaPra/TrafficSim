using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum JunctionPriority { Unspecified, RightHand, Priority, Yield, Stop }
    public sealed class JunctionControl
    {
        public EntityId Id { get; }
        public EntityId Approach { get; }
        public EntityId? Lane { get; }
        public JunctionPriority Priority { get; }
        public double? StopSetback { get; }
        public double SignOffset { get; }
        public JunctionControl(EntityId id,EntityId approach,EntityId? lane,JunctionPriority priority,double? stopSetback=null,double signOffset=0)
        {
            if(id.IsEmpty||approach.IsEmpty||lane.HasValue&&lane.Value.IsEmpty||!Enum.IsDefined(typeof(JunctionPriority),priority))throw new ArgumentException("Niepoprawna reguła pierwszeństwa.");
            if(stopSetback.HasValue&&(Measurements.Finite(stopSetback.Value,nameof(stopSetback))<0||stopSetback>50)||Measurements.Finite(signOffset,nameof(signOffset))<0||signOffset>50)throw new ArgumentException("Odległość linii i odsunięcie znaku: 0–50 m.");
            Id=id;Approach=approach;Lane=lane;Priority=priority;StopSetback=stopSetback;SignOffset=signOffset;
        }
    }
    public sealed class CompiledJunctionControl
    {
        public EntityId Junction { get; }
        public EntityId Approach { get; }
        public EntityId Lane { get; }
        public JunctionControl Rule { get; }
        public JunctionPriority Priority=>Rule?.Priority??JunctionPriority.Unspecified;
        public EntityId StopRoad { get; }
        public EntityId StopLane { get; }
        public double StopStation { get; }
        public WorldPoint Point { get; }
        public WorldPoint Left { get; }
        public WorldPoint Right { get; }
        public WorldPoint SignPoint { get; }
        public bool HasLine=>Priority==JunctionPriority.Yield||Priority==JunctionPriority.Stop;
        internal CompiledJunctionControl(EntityId junction,EntityId approach,EntityId lane,JunctionControl rule,Road road,Lane stopLane,AlignmentTable axis,double station)
        {
            Junction=junction;Approach=approach;Lane=lane;Rule=rule;StopRoad=road.Id;StopLane=stopLane.Id;StopStation=station;double parameter=axis.ParameterAtStation(station);var p=axis.PointAt(parameter);var t=axis.AxisDerivative(parameter);var right=new Vector3d(t.Z,0,-t.X).Normalized;var section=RoadCrossSection.At(road,station,axis.Length);int i=road.Lanes.ToList().FindIndex(l=>l.Id==stopLane.Id);double a=section.Boundaries[i],b=section.Boundaries[i+1];
            Point=(right*((a+b)/2)).AddTo(p);Left=(right*(a+0.12)).AddTo(p);Right=(right*(b-0.12)).AddTo(p);double side=stopLane.Direction==LaneDirection.AlongAlignment?section.Boundaries.Last()+1.1+(rule?.SignOffset??0):section.Boundaries[0]-1.1-(rule?.SignOffset??0);SignPoint=(right*side).AddTo(p);
        }
    }
    public readonly struct JunctionPrecedence
    {
        public readonly EntityId Yielding,Priority;
        public readonly string Reason;
        public readonly bool PriorityIsLane;
        public JunctionPrecedence(EntityId yielding,EntityId priority,string reason,bool priorityIsLane=false){Yielding=yielding;Priority=priority;Reason=reason;PriorityIsLane=priorityIsLane;}
    }
    public static class JunctionTraffic
    {
        public static IEnumerable<JunctionControl> RoundaboutDefaults(Junction previous,IReadOnlyList<EntityId> arms,IReadOnlyList<Road> roads)
        {
            var rules=(previous?.Controls??Array.Empty<JunctionControl>()).Where(c=>arms.Contains(c.Approach)).ToList();
            foreach(var arm in arms)if(!rules.Any(c=>c.Approach==arm&&!c.Lane.HasValue)&&roads.First(r=>r.Id==arm).Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment))rules.Add(new JunctionControl(EntityId.New(),arm,null,JunctionPriority.Yield));return rules;
        }
        public static IReadOnlyList<CompiledJunctionControl> Resolve(MapDocument map,ICollection<NetworkIssue> issues=null,bool readiness=false,IReadOnlyDictionary<EntityId,RoadGeometry> geometry=null)
        {
            var roads=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);var axes=new Dictionary<EntityId,AlignmentTable>();AlignmentTable Axis(Road r){if(!axes.TryGetValue(r.Id,out var a))axes[r.Id]=a=geometry!=null&&geometry.TryGetValue(r.Id,out var g)?g.Axis:AlignmentTable.Build(r.Alignment,r.Elevation);return a;}
            var incoming=map.Entities.Values.OfType<LaneConnection>().GroupBy(c=>(c.To.RoadId,c.To.LaneId)).ToDictionary(g=>g.Key,g=>g.ToArray());var result=new List<CompiledJunctionControl>();var owners=map.Entities.Values.OfType<Junction>().SelectMany(j=>j.OwnedRoads.Select(id=>(id,j.Id))).ToDictionary(p=>p.id,p=>p.Id);
            foreach(var j in map.Entities.Values.OfType<Junction>().OrderBy(j=>j.Id))foreach(var id in j.Arms)
            {
                var road=roads[id];foreach(var lane in road.Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment))
                {
                    var rule=j.Controls.SingleOrDefault(c=>c.Approach==id&&c.Lane==lane.Id)??j.Controls.SingleOrDefault(c=>c.Approach==id&&!c.Lane.HasValue);
                    void Issue(string code,string text)=>issues?.Add(new NetworkIssue(readiness?NetworkSeverity.Error:NetworkSeverity.Warning,code,j.Id,text,lane.Id));
                    bool active=j.Movements.Any(m=>m.Enabled&&m.From.LaneId==lane.Id);if((rule==null||rule.Priority==JunctionPriority.Unspecified)&&active)Issue("UnconfiguredPriority","Nie ustalono pierwszeństwa pasa wlotowego. Wybierz równorzędne, pierwszeństwo, ustąp lub STOP.");
                    if(j.Roundabout!=null&&rule?.Priority==JunctionPriority.Priority&&active)Issue("RoundaboutEntryPriority","Wlot ronda ma pierwszeństwo przed obwiednią. Zmień regułę lub traktuj ten układ jako niegotowy do symulacji.");
                    var current=road;var currentLane=lane;double station=0;bool Locate(double distance)
                    {
                        var seen=new HashSet<EntityId>();current=road;currentLane=lane;station=0;
                        for(int hop=0;hop<4096;hop++)
                        {
                            var axis=Axis(current);bool along=currentLane.Direction==LaneDirection.AlongAlignment;station=along?axis.Length:0;
                            if(distance<=axis.Length+1e-8){station=Math.Max(0,Math.Min(axis.Length,along?axis.Length-distance:distance));return currentLane.WidthAt(station,axis.Length)>0.1;}
                            distance-=axis.Length;if(!seen.Add(currentLane.Id)||!incoming.TryGetValue((current.Id,currentLane.Id),out var links)||links.Length!=1)return false;var link=links[0];current=roads[link.From.RoadId];currentLane=current.Lanes.Single(l=>l.Id==link.From.LaneId);
                            if(owners.TryGetValue(current.Id,out var owner)&&owner!=j.Id)return false;
                        }
                        return false;
                    }
                    bool line=rule?.Priority==JunctionPriority.Yield||rule?.Priority==JunctionPriority.Stop;double setback=line?(rule.StopSetback??1):0;
                    if(!Locate(setback)){if(line&&rule.StopSetback.HasValue)Issue("StopLineOutsideApproach","Linia zatrzymania nie mieści się na ciągu wlotu i dojazdu. Zmniejsz odległość lub podłącz dojazd.");Locate(0);}
                    if(line&&map.Entities.Values.OfType<PedestrianCrossing>().Any(c=>c.RoadId==current.Id&&Math.Abs(c.Station-station)<c.Width/2+0.25))Issue("StopLineOnCrossing","Linia zatrzymania wypada na przejściu. Przesuń ręczną linię albo przejście.");
                    result.Add(new CompiledJunctionControl(j.Id,id,lane.Id,rule,current,currentLane,Axis(current),station));
                }
            }
            return Array.AsReadOnly(result.ToArray());
        }
        public static IReadOnlyList<JunctionPrecedence> Precedence(MapDocument map,IReadOnlyList<CompiledJunctionControl> controls,IReadOnlyList<JunctionConflict> conflicts,ICollection<NetworkIssue> issues=null,bool readiness=false)
        {
            var nodes=map.Entities.Values.OfType<Junction>().ToDictionary(j=>j.Id);var byLane=controls.ToDictionary(c=>(c.Junction,c.Lane));var result=new List<JunctionPrecedence>();
            foreach(var j in nodes.Values.Where(j=>j.Roundabout!=null))foreach(var entry in new CompiledRoundabout(map,j).Entries)foreach(var lane in entry.CrossedLanes)result.Add(new JunctionPrecedence(entry.EntryMovement,lane,"CirculatingLane",true));

            foreach(var group in conflicts.GroupBy(c=>c.Junction))
            {
                var j=nodes[group.Key];var moves=j.Movements.ToDictionary(m=>m.Id);
                foreach(var c in group)
                {
                    if(c.Kind==JunctionConflictKind.SharedEntry)continue;var a=moves[c.First];var b=moves[c.Second];if(a.From.RoadId==b.From.RoadId)continue;
                    bool ar=j.Roundabout!=null&&!j.Arms.Contains(a.From.RoadId),br=j.Roundabout!=null&&!j.Arms.Contains(b.From.RoadId);
                    var ac=byLane.TryGetValue((j.Id,a.From.LaneId),out var x)?x:null;var bc=byLane.TryGetValue((j.Id,b.From.LaneId),out var y)?y:null;
                    if(ar!=br){result.Add(new JunctionPrecedence(ar?b.Id:a.Id,ar?a.Id:b.Id,"RingCirculation"));continue;}
                    if(ac==null||bc==null||ac.Priority==JunctionPriority.Unspecified||bc.Priority==JunctionPriority.Unspecified)continue;
                    int Rank(JunctionPriority p)=>p==JunctionPriority.Priority?2:p==JunctionPriority.RightHand?1:0;int ra=Rank(ac.Priority),rb=Rank(bc.Priority);
                    if(ra!=rb){result.Add(new JunctionPrecedence(ra<rb?a.Id:b.Id,ra<rb?b.Id:a.Id,"Signs"));continue;}
                    var ap=j.Settings.Outward(j.Arms.ToList().IndexOf(a.From.RoadId));var bp=j.Settings.Outward(j.Arms.ToList().IndexOf(b.From.RoadId));double dot=Vector3d.Dot(ap,bp);
                    if(dot< -0.85)
                    {if(a.Turn==JunctionTurn.Left&&b.Turn!=JunctionTurn.Left)result.Add(new JunctionPrecedence(a.Id,b.Id,"OpposingLeftTurn"));else if(b.Turn==JunctionTurn.Left&&a.Turn!=JunctionTurn.Left)result.Add(new JunctionPrecedence(b.Id,a.Id,"OpposingLeftTurn"));}
                    else{double cross=ap.X*bp.Z-ap.Z*bp.X;if(Math.Abs(cross)>0.1)result.Add(cross>0?new JunctionPrecedence(a.Id,b.Id,"RightHand"):new JunctionPrecedence(b.Id,a.Id,"RightHand"));}
                }
            }
            return Array.AsReadOnly(result.Distinct().OrderBy(r=>r.Yielding).ThenBy(r=>r.Priority).ToArray());
        }
    }
}
