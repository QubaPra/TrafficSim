using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum SignalKind { Vehicle, Pedestrian }
    public enum SignalAspect { Off, Red, RedYellow, Yellow, Green }
    public sealed class SignalGroup : MapEntity
    {
        public string Name { get; }
        public SignalKind Kind { get; }
        public SignalAspect Aspect { get; }
        public SignalGroup(EntityId id,string name,SignalKind kind,SignalAspect aspect=SignalAspect.Red):base(id)
        {TrafficSignals.Check(kind,aspect);if(string.IsNullOrWhiteSpace(name)||name.Length>80)throw new ArgumentException("Nazwa grupy: 1–80 znaków.");Name=name.Trim();Kind=kind;Aspect=aspect;}
        public SignalGroup With(SignalAspect aspect)=>new SignalGroup(Id,Name,Kind,aspect);
    }
    public sealed class SignalHead : MapEntity
    {
        public SignalKind Kind { get; }
        public EntityId Target { get; }
        public int Stage { get; }
        public EntityId? Group { get; }
        public SignalAspect Aspect { get; }
        public bool RightArrowPresent {get;}
        public bool RightArrowOn {get;}
        public SignalHead(EntityId id,SignalKind kind,EntityId target,int stage=0,EntityId? group=null,SignalAspect aspect=SignalAspect.Red,bool rightArrowPresent=false,bool rightArrowOn=false):base(id)
        {TrafficSignals.Check(kind,aspect);if(target.IsEmpty||stage<0||stage>1||kind==SignalKind.Vehicle&&stage!=0||group.HasValue&&group.Value.IsEmpty)throw new ArgumentException("Niepoprawna kotwica sygnalizatora.");Kind=kind;Target=target;Stage=stage;Group=group;Aspect=aspect;if(kind==SignalKind.Pedestrian&&(rightArrowPresent||rightArrowOn)||rightArrowOn&&!rightArrowPresent)throw new ArgumentException("Strzałka S-2 wymaga samochodowego sygnalizatora i obecności strzałki.");RightArrowPresent=rightArrowPresent;RightArrowOn=rightArrowOn;}
        public SignalHead With(EntityId? group,SignalAspect aspect)=>new SignalHead(Id,Kind,Target,Stage,group,aspect,RightArrowPresent,RightArrowOn);
    }
    public sealed class CompiledSignal
    {
        public SignalHead Head { get; }
        public SignalAspect Aspect { get; }
        public EntityId Owner { get; }
        public IReadOnlyList<WorldPoint> Boards { get; }
        public IReadOnlyList<EntityId> Movements { get; }
        public IReadOnlyList<EntityId> CrossedLanes { get; }
        public IReadOnlyList<WorldPoint> PedestrianPath { get; }
        public IReadOnlyList<CompiledJunctionControl> Stops { get; }
        internal CompiledSignal(SignalHead head,SignalAspect aspect,EntityId owner,IEnumerable<WorldPoint> boards,IEnumerable<EntityId> movements,IEnumerable<EntityId> lanes,IEnumerable<WorldPoint> path,IEnumerable<CompiledJunctionControl> stops)
        {Head=head;Aspect=aspect;Owner=owner;Boards=Array.AsReadOnly(boards.ToArray());Movements=Array.AsReadOnly(movements.ToArray());CrossedLanes=Array.AsReadOnly(lanes.ToArray());PedestrianPath=Array.AsReadOnly(path.ToArray());Stops=Array.AsReadOnly(stops.ToArray());}
    }
    public static class TrafficSignals
    {
        internal static void Check(SignalKind kind,SignalAspect aspect)
        {if(!Enum.IsDefined(typeof(SignalKind),kind)||!Enum.IsDefined(typeof(SignalAspect),aspect)||kind==SignalKind.Pedestrian&&(aspect==SignalAspect.RedYellow||aspect==SignalAspect.Yellow))throw new ArgumentException("Piesi: czerwone, zielone lub wyłączone; pojazdy: także żółte i czerwone z żółtym.");}
        internal static void Validate(IReadOnlyDictionary<EntityId,MapEntity> entities)
        {
            var duplicates=new HashSet<(SignalKind,EntityId,int)>();var arms=entities.Values.OfType<Junction>().SelectMany(j=>j.Arms).ToHashSet();
            foreach(var head in entities.Values.OfType<SignalHead>())
            {
                if(!duplicates.Add((head.Kind,head.Target,head.Stage)))throw new ArgumentException("Ten wlot lub etap przejścia ma już sygnalizator.");
                if(head.Group.HasValue&&(!entities.TryGetValue(head.Group.Value,out var group)||!(group is SignalGroup g)||g.Kind!=head.Kind))throw new ArgumentException("Brak zgodnej grupy świateł.");
                if(head.Kind==SignalKind.Vehicle){if(!arms.Contains(head.Target)||!entities.TryGetValue(head.Target,out var e)||!(e is Road r)||!r.Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment))throw new ArgumentException("Światło wymaga istniejącego wlotu z pasem wjazdowym.");}
                else if(!entities.TryGetValue(head.Target,out var e)||!(e is PedestrianCrossing c)||head.Stage>0&&!c.Refuge)throw new ArgumentException("Brak przejścia lub etapu azylu. Najpierw usuń jego światła.");
            }
        }
        public static IReadOnlyList<EntityId> DependentDeletes(MapDocument map,IEnumerable<EntityId> removed)
        {
            var ids=removed.ToHashSet();foreach(var sign in map.Entities.Values.OfType<RoadSign>().Where(s=>ids.Contains(s.RoadId)))ids.Add(sign.Id);foreach(var c in map.Entities.Values.OfType<PedestrianCrossing>().Where(c=>ids.Contains(c.RoadId)))ids.Add(c.Id);
            foreach(var h in map.Entities.Values.OfType<SignalHead>().Where(h=>ids.Contains(h.Target)))ids.Add(h.Id);return Array.AsReadOnly(ids.OrderBy(id=>id).ToArray());
        }
        public static IReadOnlyList<CompiledSignal> Resolve(MapDocument map,IReadOnlyList<CrossingGeometry> crossings=null,IReadOnlyList<CompiledJunctionControl> controls=null,ICollection<NetworkIssue> issues=null)
        {
            var heads=map.Entities.Values.OfType<SignalHead>().OrderBy(h=>h.Id).ToArray();if(heads.Length==0)return Array.Empty<CompiledSignal>();
            crossings=crossings??(heads.Any(h=>h.Kind==SignalKind.Pedestrian)?PedestrianCrossings.Analyze(map,issues??new List<NetworkIssue>()):Array.Empty<CrossingGeometry>());controls=controls??(heads.Any(h=>h.Kind==SignalKind.Vehicle)?JunctionTraffic.Resolve(map):Array.Empty<CompiledJunctionControl>());var nodes=map.Entities.Values.OfType<Junction>().SelectMany(j=>j.Arms.Select(a=>(a,j))).ToDictionary(p=>p.a,p=>p.j);var incoming=map.Entities.Values.OfType<LaneConnection>().GroupBy(c=>(c.To.RoadId,c.To.LaneId)).ToDictionary(g=>g.Key,g=>g.ToArray());var axes=new Dictionary<EntityId,AlignmentTable>();
            AlignmentTable Axis(Road road){if(!axes.TryGetValue(road.Id,out var a))axes[road.Id]=a=AlignmentTable.Build(road.Alignment,road.Elevation);return a;}
            CompiledJunctionControl Stop(CompiledJunctionControl original)
            {
                if(original.HasLine)return original;var road=(Road)map.Entities[original.Approach];var lane=road.Lanes.Single(l=>l.Id==original.Lane);double remaining=1,station=0;var seen=new HashSet<EntityId>();
                for(int i=0;i<128;i++){var axis=Axis(road);bool along=lane.Direction==LaneDirection.AlongAlignment;station=along?axis.Length:0;if(remaining<=axis.Length){station=along?axis.Length-remaining:remaining;break;}if(!seen.Add(lane.Id)||!incoming.TryGetValue((road.Id,lane.Id),out var links)||links.Length!=1)break;var next=(Road)map.Entities[links[0].From.RoadId];if(JunctionRules.Owner(map,next.Id) is Junction owner&&owner.Id!=original.Junction)break;remaining-=axis.Length;road=next;lane=road.Lanes.Single(l=>l.Id==links[0].From.LaneId);}
                return new CompiledJunctionControl(original.Junction,original.Approach,original.Lane,null,road,lane,Axis(road),station);
            }
            var result=new List<CompiledSignal>();foreach(var h in heads)
            {
                var aspect=h.Aspect;
                if(h.Kind==SignalKind.Vehicle)
                {
                    var node=nodes[h.Target];var stops=controls.Where(c=>c.Junction==node.Id&&c.Approach==h.Target).Select(Stop).ToArray();var boards=stops.Select(s=>(Vector3d.Between(s.Point,s.SignPoint).Normalized*2).AddTo(s.SignPoint)).Distinct().ToArray();
                    result.Add(new CompiledSignal(h,aspect,node.Id,boards,node.Movements.Where(m=>m.Enabled&&m.From.RoadId==h.Target).Select(m=>m.Id),Array.Empty<EntityId>(),Array.Empty<WorldPoint>(),stops));
                    foreach(var stop in stops)if(map.Entities.Values.OfType<PedestrianCrossing>().Any(c=>c.RoadId==stop.StopRoad&&Math.Abs(c.Station-stop.StopStation)<c.Width/2+0.25))issues?.Add(new NetworkIssue(NetworkSeverity.Warning,"SignalLineOnCrossing",h.Id,"Linia sygnalizatora wypada na przejściu; popraw linię w panelu pierwszeństwa lub przesuń przejście."));
                }
                else
                {
                    var g=crossings.SingleOrDefault(c=>c.Crossing.Id==h.Target);if(g==null){issues?.Add(new NetworkIssue(NetworkSeverity.Warning,"InvalidSignalCrossing",h.Id,"Przejście sygnalizatora ma niepoprawną geometrię."));continue;}var stage=g.Stages[h.Stage];var t=g.Axis.AxisDerivative(g.Axis.ParameterAtStation(g.Crossing.Station));var offset=new Vector3d(t.X,0,t.Z).Normalized*(g.Crossing.Width/2+0.7);var boards=new[]{(offset*-1).AddTo(stage.Path.First()),offset.AddTo(stage.Path.Last())};result.Add(new CompiledSignal(h,aspect,g.Road.Id,boards,Array.Empty<EntityId>(),stage.CrossedLanes,stage.Path,Array.Empty<CompiledJunctionControl>()));
                }
            }
            return result.AsReadOnly();
        }
        public static void DiagnoseGreens(IReadOnlyList<CompiledSignal> signals,IReadOnlyList<JunctionConflict> conflicts,ICollection<NetworkIssue> issues)
        {
            var green=signals.Where(s=>s.Head.Kind==SignalKind.Vehicle&&s.Aspect==SignalAspect.Green).ToArray();for(int a=0;a<green.Length;a++)for(int b=a+1;b<green.Length;b++)if(conflicts.Any(c=>green[a].Movements.Contains(c.First)&&green[b].Movements.Contains(c.Second)||green[b].Movements.Contains(c.First)&&green[a].Movements.Contains(c.Second)))issues.Add(new NetworkIssue(NetworkSeverity.Warning,"ConflictingManualGreens",green[a].Head.Id,"Ręcznie ustawiono zielone dla kolidujących ruchów. Podgląd nie jest programem sterowania ruchem."));
        }
    }
}
