using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class RoadStationRemap
    {
        public EntityId SourceRoad { get; }
        public EntityId TargetRoad { get; }
        public double From { get; }
        public double To { get; }
        public IReadOnlyDictionary<EntityId,EntityId> Lanes { get; }
        private readonly Func<double,double> station;
        internal RoadStationRemap(EntityId source,EntityId target,double from,double to,IDictionary<EntityId,EntityId> lanes,Func<double,double> station)
        {SourceRoad=source;TargetRoad=target;From=from;To=to;Lanes=new ReadOnlyDictionary<EntityId,EntityId>(new Dictionary<EntityId,EntityId>(lanes));this.station=station;}
        public double MapStation(double value){if(value<From-1e-7||value>To+1e-7)throw new ArgumentOutOfRangeException(nameof(value));return station(Math.Max(From,Math.Min(To,value)));}
    }
    /// <summary>Complete immutable transaction proposal, including references and a reusable map for future anchored entities.</summary>
    public sealed class RoadTopologyChange
    {
        private readonly MapDocument source;
        public IReadOnlyList<MapEntity> Upserts { get; }
        public IReadOnlyList<EntityId> Deletes { get; }
        public IReadOnlyList<RoadStationRemap> Remapping { get; }
        public IReadOnlyList<EntityId> Selection { get; }
        internal RoadTopologyChange(MapDocument source,IEnumerable<MapEntity> upserts,IEnumerable<EntityId> deletes,IEnumerable<RoadStationRemap> remapping,IEnumerable<EntityId> selection)
        {this.source=source;Remapping=Array.AsReadOnly(remapping.ToArray());var values=upserts.ToList();foreach(var crossing in PedestrianCrossings.Remap(source,Remapping,values.OfType<PedestrianCrossing>().Select(c=>c.Id).ToHashSet()))if(!values.Any(e=>e.Id==crossing.Id))values.Add(crossing);foreach(var boundary in TrafficBoundaries.Remap(source,Remapping,values))values.Add(boundary);values.AddRange(RoadSign.Remap(source,Remapping,values));Upserts=Array.AsReadOnly(values.OrderBy(e=>e.Id).ToArray());Deletes=TrafficBoundaries.DependentDeletes(source,deletes,values);Selection=Array.AsReadOnly(selection.ToArray());}
        public bool IsCurrent(MapDocument document)=>ReferenceEquals(source,document);
        public MapDocument Apply(MapDocument source,long revision)
        {if(!IsCurrent(source))throw new InvalidOperationException("Plan dotyczy nieaktualnej mapy.");return source.WithEntities(source.Entities.Values.Where(e=>!Deletes.Contains(e.Id)&&!Upserts.Any(u=>u.Id==e.Id)).Concat(Upserts),revision);}
    }
    public static class RoadTopologyEditing
    {
        internal sealed class Slice
        {
            public Road Road;
            public AlignmentTable Axis;
            public Func<double,double> Station;
            public Dictionary<EntityId,EntityId> Lanes;
        }
        public static RoadTopologyChange Split(MapDocument map,EntityId roadId,double station)
        {
            var source=Get(map,roadId);var axis=AlignmentTable.Build(source.Alignment,source.Elevation);
            if(JunctionRules.Owner(map,roadId)!=null)throw new ArgumentException("Wlot T jest częścią skrzyżowania. Podziel drogę podłączoną do jego zewnętrznego końca.");
            if(station<1||station>axis.Length-1)throw new ArgumentException("Podział wymaga co najmniej 1 m po obu stronach.");
            if(source.Lanes.Any(l=>l.IsTrafficLane&&l.WidthAt(station,axis.Length)>1e-6&&l.WidthAt(station,axis.Length)<0.1))throw new ArgumentException("Podziel poza samym czubkiem zwężającego się pasa.");
            foreach(var r in map.Entities.Values.OfType<SpeedLimit>().Where(r=>r.RoadId==roadId))if(r.StationMetres>axis.Length+1e-7)throw new ArgumentException("Najpierw popraw regułę leżącą poza drogą.");
            var anchors=map.Entities.Values.OfType<SpeedLimit>().Where(r=>r.RoadId==roadId).Select(r=>r.StationMetres).Concat(map.Entities.Values.OfType<PedestrianCrossing>().Where(c=>c.RoadId==roadId).SelectMany(PedestrianCrossings.Anchors)).ToArray();
            double parameter=axis.ParameterAtStation(station);var left=Restrict(source,axis,0,parameter,source.Id,false,anchors);var right=Restrict(source,axis,parameter,source.Alignment.Segments.Count,EntityId.New(),true,anchors);
            var relationIds=new HashSet<EntityId>();
            left.Road=left.Road.With(laneRelations:SliceRelations(source,left,0,station,axis.Length,relationIds));
            right.Road=right.Road.With(laneRelations:SliceRelations(source,right,station,axis.Length,axis.Length,relationIds));
            var upserts=new List<MapEntity>{left.Road,right.Road};
            LaneEndpoint End(LaneEndpoint e)
            {if(e.RoadId!=roadId)return e;var part=e.End==RoadEnd.Start?left:right;return new LaneEndpoint(part.Road.Id,part.Lanes[e.LaneId],e.End);}
            foreach(var c in map.Entities.Values.OfType<LaneConnection>().Where(c=>c.From.RoadId==roadId||c.To.RoadId==roadId))upserts.Add(new LaneConnection(c.Id,End(c.From),End(c.To)));
            foreach(var lane in source.Lanes.Where(l=>l.IsTrafficLane&&l.WidthAt(station,axis.Length)>0.05))
            {
                var a=new LaneEndpoint(left.Road.Id,left.Lanes[lane.Id],RoadEnd.End);var b=new LaneEndpoint(right.Road.Id,right.Lanes[lane.Id],RoadEnd.Start);
                upserts.Add(new LaneConnection(EntityId.New(),lane.Direction==LaneDirection.AlongAlignment?a:b,lane.Direction==LaneDirection.AlongAlignment?b:a));
            }
            foreach(var r in map.Entities.Values.OfType<SpeedLimit>().Where(r=>r.RoadId==roadId))
            {var part=r.StationMetres<station?left:right;upserts.Add(r.WithAnchor(part.Road.Id,r.LaneId.HasValue?(EntityId?)part.Lanes[r.LaneId.Value]:null,part.Station(r.StationMetres)));}
            var plan=new RoadTopologyChange(map,upserts,Array.Empty<EntityId>(),new[]{new RoadStationRemap(roadId,left.Road.Id,0,station,left.Lanes,left.Station),new RoadStationRemap(roadId,right.Road.Id,station,axis.Length,right.Lanes,right.Station)},new[]{left.Road.Id,right.Road.Id});
            Validate(map,plan);return plan;
        }
        internal static Slice Restrict(Road source,AlignmentTable old,double from,double to,EntityId id,bool newLanes,IEnumerable<double> anchors)
        {
            var segments=new List<AlignmentSegment>();var spans=new List<(int original,double from,double to)>();
            for(int i=0;i<source.Alignment.Segments.Count;i++)
            {double a=Math.Max(0,from-i),b=Math.Min(1,to-i);if(b-a<1e-10)continue;segments.Add(CurveMath.Restrict(source.Alignment.Segments[i],a,b));spans.Add((i,a,b));}
            var alignment=new ReferenceAlignment(segments);var axis=AlignmentTable.Build(alignment);
            double start=old.StationAtParameter(from),end=old.StationAtParameter(to);
            double Map(double s)
            {
                double p=old.ParameterAtStation(Math.Max(start,Math.Min(end,s)));
                for(int i=0;i<spans.Count;i++)if(p<=spans[i].original+spans[i].to+1e-9)
                    return axis.StationAtParameter(i+Math.Max(0,Math.Min(1,(p-spans[i].original-spans[i].from)/(spans[i].to-spans[i].from))));
                return axis.Length;
            }
            var ids=source.Lanes.ToDictionary(l=>l.Id,l=>newLanes?EntityId.New():l.Id);
            var lanes=source.Lanes.Select(l=>new Lane(ids[l.Id],l.Direction,l.WidthMetres,l.Kind,l.Access,l.RightMarking,l.Turns,
                Width(l,start,end,old.Length,Map),l.Carriageway)).ToArray();
            var elevation=source.Elevation.Remap(start,end,Map,anchors);
            return new Slice{Road=new Road(id,source.Name,alignment,lanes,elevation,source.Anchor,source.LateralOffset,source.LeftMarking,physical:source.Physical),Axis=axis,Station=Map,Lanes=ids};
        }
        private static LaneWidthProfile Width(Lane lane,double from,double to,double length,Func<double,double> map)
        {
            if(lane.WidthProfile==null)return null;
            var stations=new[]{from,to}.Concat(lane.WidthProfile.Stations(length).Where(s=>s>from&&s<to)).Distinct().OrderBy(s=>s);
            var keys=stations.Select(s=>new LaneWidthKey(map(s),lane.WidthAt(s,length))).ToArray();
            return new LaneWidthProfile(keys,WidthCoordinate.ReferenceMetres);
        }
        internal static IEnumerable<LaneRelation> SliceRelations(Road source,Slice part,double from,double to,double length,HashSet<EntityId> used)
        {
            foreach(var r in source.LaneRelations)
            {
                double a=Math.Max(from,r.Start*length),b=Math.Min(to,r.End*length);
                if(b-a<0.001)continue;
                if(r.Kind==LaneRelationKind.Merge&&b<r.End*length-1e-7||r.Kind==LaneRelationKind.Split&&a>r.Start*length+1e-7)continue;
                double x=part.Station(a)/part.Axis.Length,y=part.Station(b)/part.Axis.Length;if(y-x<0.001)continue;
                yield return new LaneRelation(used.Add(r.Id)?r.Id:EntityId.New(),part.Lanes[r.From],part.Lanes[r.To],r.Kind,x,y);
            }
        }
        public static RoadTopologyChange Merge(MapDocument map,EntityId firstId,EntityId secondId)
        {
            if(firstId==secondId)throw new ArgumentException("Wybierz dwa różne odcinki.");
            if(JunctionRules.Owner(map,firstId)!=null||JunctionRules.Owner(map,secondId)!=null)throw new ArgumentException("Wlot T należy zachować jako część skrzyżowania.");
            var first=Get(map,firstId);var second=Get(map,secondId);if(!first.Physical.Equals(second.Physical))throw new ArgumentException("Scalane drogi muszą mieć jednakową grubość pomostu i wymaganą wolną wysokość.");var candidates=new List<(RoadEnd a,RoadEnd b,double distance)>();
            foreach(var rule in map.Entities.Values.OfType<SpeedLimit>().Where(r=>r.RoadId==firstId||r.RoadId==secondId))
                if(rule.StationMetres>AlignmentTable.Build(Get(map,rule.RoadId).Alignment,Get(map,rule.RoadId).Elevation).Length+1e-7)throw new ArgumentException("Najpierw popraw regułę leżącą poza drogą.");
            foreach(var a in new[]{RoadEnd.End,RoadEnd.Start})foreach(var b in new[]{RoadEnd.Start,RoadEnd.End})
            {
                var fa=new RoadEndpointEditing.EndFrame(first,a);var fb=new RoadEndpointEditing.EndFrame(second,b);
                double d=Vector3d.Between(fa.Point,fb.Point).Length;
                if(d<0.0001&&Vector3d.Dot(fa.Tangent,fb.Tangent)*(a==b?-1:1)>Math.Cos(Math.PI/180))candidates.Add((a,b,d));
            }
            if(candidates.Count==0)throw new ArgumentException("Scalanie wymaga zgodnych, stykających się końców osi. Najpierw dopasuj zaczepy.");
            if(candidates.Count>1)throw new ArgumentException("Te odcinki mają więcej niż jeden wspólny koniec. Wybierz jednoznaczny łańcuch.");
            var joint=candidates[0];bool reverseA=joint.a==RoadEnd.Start,reverseB=joint.b==RoadEnd.End;
            var aRoad=reverseA?Reverse(first):first;var bRoad=reverseB?Reverse(second):second;
            var aa=AlignmentTable.Build(aRoad.Alignment,aRoad.Elevation);var bb=AlignmentTable.Build(bRoad.Alignment,bRoad.Elevation);
            if(aRoad.Lanes.Count!=bRoad.Lanes.Count||aRoad.Anchor!=bRoad.Anchor||Math.Abs(aRoad.LateralOffset-bRoad.LateralOffset)>1e-7||aRoad.LeftMarking!=bRoad.LeftMarking)throw new ArgumentException("Scalanie wymaga zgodnego przekroju i odniesienia osi.");
            var bIds=new Dictionary<EntityId,EntityId>();
            for(int i=0;i<aRoad.Lanes.Count;i++)
            {
                var a=aRoad.Lanes[i];var b=bRoad.Lanes[i];
                if(a.IsTrafficLane&&a.Direction!=b.Direction||a.Kind!=b.Kind||a.Access!=b.Access||a.Turns!=b.Turns||a.Carriageway!=b.Carriageway||a.RightMarking!=b.RightMarking||
                    a.WidthMetres.Value!=b.WidthMetres.Value||Math.Abs(a.WidthAt(aa.Length,aa.Length)-b.WidthAt(0,bb.Length))>0.0001)
                    throw new ArgumentException("Ujednolić typy, kierunki, oznakowanie i parametry pasów przed scaleniem.");
                bIds.Add(b.Id,a.Id);
            }
            var external=map.Entities.Values.OfType<LaneConnection>().Where(c=>c.From.RoadId==firstId||c.From.RoadId==secondId||c.To.RoadId==firstId||c.To.RoadId==secondId).ToArray();
            bool Internal(LaneConnection c)=>c.From.RoadId==firstId&&c.From.End==joint.a&&c.To.RoadId==secondId&&c.To.End==joint.b||c.To.RoadId==firstId&&c.To.End==joint.a&&c.From.RoadId==secondId&&c.From.End==joint.b;
            foreach(var c in external)if(!Internal(c)&&((c.From.RoadId==firstId&&c.From.End==joint.a)||(c.To.RoadId==firstId&&c.To.End==joint.a)||(c.From.RoadId==secondId&&c.From.End==joint.b)||(c.To.RoadId==secondId&&c.To.End==joint.b)))throw new ArgumentException("Wspólny koniec ma odgałęzienie. Nie można usunąć go przez scalanie.");
            foreach(var l in aRoad.Lanes.Where(l=>l.IsTrafficLane&&l.WidthAt(aa.Length,aa.Length)>0.05))
                if(!external.Any(c=>Internal(c)&&(c.From.RoadId==firstId?c.From.LaneId:c.To.LaneId)==l.Id&&bIds[(c.From.RoadId==secondId?c.From.LaneId:c.To.LaneId)]==l.Id))throw new ArgumentException("Najpierw połącz wszystkie czynne pary pasów wspólnego końca.");
            var endPoint=aRoad.Alignment.Segments.Last().End;var startPoint=bRoad.Alignment.Segments[0].Start;var delta=Vector3d.Between(startPoint,endPoint);
            AlignmentSegment Translate(AlignmentSegment s)=>s.Kind==SegmentKind.Line?AlignmentSegment.Line(delta.AddTo(s.Start),delta.AddTo(s.End)):AlignmentSegment.Bezier(delta.AddTo(s.Start),delta.AddTo(s.Control1),delta.AddTo(s.Control2),delta.AddTo(s.End));
            var alignment=new ReferenceAlignment(aRoad.Alignment.Segments.Concat(bRoad.Alignment.Segments.Select(Translate)));var combined=AlignmentTable.Build(alignment);
            double MapA(double s)=>combined.StationAtParameter(aa.ParameterAtStation(s));
            double MapB(double s)=>combined.StationAtParameter(aRoad.Alignment.Segments.Count+bb.ParameterAtStation(s));
            var laneList=new List<Lane>();
            for(int i=0;i<aRoad.Lanes.Count;i++)
            {
                var a=aRoad.Lanes[i];var b=bRoad.Lanes[i];
                var keys=new[]{0.0,aa.Length}.Concat(a.WidthProfile?.Stations(aa.Length).Where(s=>s>0&&s<aa.Length)??Array.Empty<double>()).Select(s=>new LaneWidthKey(MapA(s),a.WidthAt(s,aa.Length)))
                    .Concat(new[]{0.0,bb.Length}.Concat(b.WidthProfile?.Stations(bb.Length).Where(s=>s>0&&s<bb.Length)??Array.Empty<double>()).Select(s=>new LaneWidthKey(MapB(s),b.WidthAt(s,bb.Length)))).GroupBy(k=>k.Position).Select(g=>g.First()).OrderBy(k=>k.Position).ToArray();
                var profile=keys.All(k=>Math.Abs(k.Width-(a.WidthMetres.Value??-1))<1e-10)?null:new LaneWidthProfile(keys,WidthCoordinate.ReferenceMetres);
                var measured=a.WidthMetres;
                if(measured.Status!=b.WidthMetres.Status||measured.Source!=b.WidthMetres.Source)
                {
                    string Origin(MeasuredValue value)=>((int)value.Status)+":"+(value.Source==null?"-1:":value.Source.Length+":"+value.Source);
                    measured=new MeasuredValue(measured.Value,DataStatus.Inferred,"merged-width-v1|"+Origin(a.WidthMetres)+"|"+Origin(b.WidthMetres));
                }
                laneList.Add(new Lane(a.Id,a.Direction,measured,a.Kind,a.Access,a.RightMarking,a.Turns,profile,a.Carriageway));
            }
            var heights=new[]{0.0,aa.Length}.Concat(aRoad.Elevation.Keys.Select(k=>k.Station).Where(s=>s>0&&s<aa.Length)).Select(s=>new ElevationKey(MapA(s),aRoad.Elevation.HeightAt(s)))
                .Concat(new[]{0.0,bb.Length}.Concat(bRoad.Elevation.Keys.Select(k=>k.Station).Where(s=>s>0&&s<bb.Length)).Select(s=>new ElevationKey(MapB(s),bRoad.Elevation.HeightAt(s)-delta.Y))).GroupBy(k=>k.Station).Select(g=>g.First()).OrderBy(k=>k.Station);
            var elevation=new ElevationProfile(heights);
            if(aRoad.Elevation.Interpolation==ElevationInterpolation.Smooth||bRoad.Elevation.Interpolation==ElevationInterpolation.Smooth)
            {
                var ap=aRoad.Elevation.Remap(0,aa.Length,MapA);var bp=bRoad.Elevation.Remap(0,bb.Length,MapB);double join=MapA(aa.Length);var keys=ap.Keys.Select((k,i)=>new ElevationKey(k.Station,k.Height,ap.IncomingSlope(i),ap.OutgoingSlope(i))).ToList();var last=keys.Last();keys[keys.Count-1]=new ElevationKey(last.Station,last.Height,last.IncomingSlope,bp.OutgoingSlope(0));
                keys.AddRange(bp.Keys.Skip(1).Select((k,i)=>new ElevationKey(join+k.Station,k.Height-delta.Y,bp.IncomingSlope(i+1),bp.OutgoingSlope(i+1))));elevation=new ElevationProfile(keys,ElevationInterpolation.Smooth);
            }
            LaneRelation Relation(LaneRelation r,bool second)=>new LaneRelation(r.Id,second?bIds[r.From]:r.From,second?bIds[r.To]:r.To,r.Kind,
                (second?MapB(r.Start*bb.Length):MapA(r.Start*aa.Length))/combined.Length,(second?MapB(r.End*bb.Length):MapA(r.End*aa.Length))/combined.Length);
            var merged=new Road(firstId,first.Name,alignment,laneList,elevation,aRoad.Anchor,aRoad.LateralOffset,aRoad.LeftMarking,aRoad.LaneRelations.Select(r=>Relation(r,false)).Concat(bRoad.LaneRelations.Select(r=>Relation(r,true))),first.Physical);
            var upserts=new List<MapEntity>{merged};
            LaneEndpoint Endpoint(LaneEndpoint e)
            {
                if(e.RoadId!=firstId&&e.RoadId!=secondId)return e;
                bool second=e.RoadId==secondId,reverse=second?reverseB:reverseA;var end=reverse?(e.End==RoadEnd.Start?RoadEnd.End:RoadEnd.Start):e.End;
                return new LaneEndpoint(firstId,second?bIds[e.LaneId]:e.LaneId,end);
            }
            foreach(var c in external.Where(c=>!Internal(c)))upserts.Add(new LaneConnection(c.Id,Endpoint(c.From),Endpoint(c.To)));
            double Station(Road original,double s,bool second)
            {
                var old=AlignmentTable.Build(original.Alignment,original.Elevation);double p=old.ParameterAtStation(s);bool reverse=second?reverseB:reverseA;
                if(reverse)p=original.Alignment.Segments.Count-p;
                return combined.StationAtParameter((second?aRoad.Alignment.Segments.Count:0)+p);
            }
            foreach(var r in map.Entities.Values.OfType<SpeedLimit>().Where(r=>r.RoadId==firstId||r.RoadId==secondId))
            {var original=r.RoadId==firstId?first:second;upserts.Add(r.WithAnchor(firstId,r.LaneId.HasValue?(EntityId?)(r.RoadId==secondId?bIds[r.LaneId.Value]:r.LaneId.Value):null,Station(original,r.StationMetres,r.RoadId==secondId),r.RoadId==secondId?reverseB:reverseA));}
            var identity=first.Lanes.ToDictionary(l=>l.Id,l=>l.Id);var mappings=new[]{new RoadStationRemap(firstId,firstId,0,aa.Length,identity,s=>Station(first,s,false)),new RoadStationRemap(secondId,firstId,0,bb.Length,bIds,s=>Station(second,s,true))};
            var plan=new RoadTopologyChange(map,upserts,external.Where(Internal).Select(c=>c.Id).Concat(new[]{secondId}),mappings,new[]{firstId});Validate(map,plan);return plan;
        }
        private static Road Reverse(Road road)
        {
            var axis=AlignmentTable.Build(road.Alignment,road.Elevation);double length=axis.Length;
            var alignment=new ReferenceAlignment(road.Alignment.Segments.Reverse().Select(s=>s.Kind==SegmentKind.Line?AlignmentSegment.Line(s.End,s.Start):AlignmentSegment.Bezier(s.End,s.Control2,s.Control1,s.Start)));
            var lanes=road.Lanes.Reverse().Select((l,i)=>
            {
                var stations=new[]{0.0,length}.Concat(l.WidthProfile?.Stations(length).Where(s=>s>0&&s<length).Select(s=>length-s)??Array.Empty<double>()).Distinct().OrderBy(s=>s);
                var profile=l.WidthProfile==null?null:new LaneWidthProfile(stations.Select(s=>new LaneWidthKey(s,l.WidthAt(length-s,length))),WidthCoordinate.ReferenceMetres);
                int old=road.Lanes.Count-1-i;var marking=old==0?road.LeftMarking:road.Lanes[old-1].RightMarking;
                return new Lane(l.Id,l.Direction==LaneDirection.AlongAlignment?LaneDirection.AgainstAlignment:LaneDirection.AlongAlignment,l.WidthMetres,l.Kind,l.Access,marking,l.Turns,profile,l.Carriageway);
            });
            var elevations=new[]{0.0,length}.Concat(road.Elevation.Keys.Select(k=>k.Station).Where(s=>s>0&&s<length).Select(s=>length-s)).Distinct().OrderBy(s=>s).Select(s=>new ElevationKey(s,road.Elevation.HeightAt(length-s),road.Elevation.Interpolation==ElevationInterpolation.Smooth?(double?)-road.Elevation.SlopeAtSide(length-s,false):null,road.Elevation.Interpolation==ElevationInterpolation.Smooth?(double?)-road.Elevation.SlopeAtSide(length-s,true):null));
            var relations=road.LaneRelations.Select(r=>new LaneRelation(r.Id,r.Kind==LaneRelationKind.LaneChange?r.From:r.To,r.Kind==LaneRelationKind.LaneChange?r.To:r.From,
                r.Kind==LaneRelationKind.Merge?LaneRelationKind.Split:r.Kind==LaneRelationKind.Split?LaneRelationKind.Merge:r.Kind,1-r.End,1-r.Start));
            return new Road(road.Id,road.Name,alignment,lanes,new ElevationProfile(elevations,road.Elevation.Interpolation),road.Anchor==CrossSectionAnchor.LeftEdge?CrossSectionAnchor.RightEdge:road.Anchor==CrossSectionAnchor.RightEdge?CrossSectionAnchor.LeftEdge:road.Anchor,-road.LateralOffset,road.Lanes.Last().RightMarking,relations,road.Physical);
        }
        private static Road Get(MapDocument map,EntityId id)=>map.Entities.TryGetValue(id,out var entity)&&entity is Road road?road:throw new ArgumentException("Nie znaleziono drogi.");
        private static void Validate(MapDocument source,RoadTopologyChange plan)
        {
            foreach(var road in plan.Upserts.OfType<Road>()){var g=RoadGeometry.Build(road);if(!source.Area.Contains(g.Bounds.Min)||!source.Area.Contains(g.Bounds.Max))throw new ArgumentException("Nawierzchnia wychodzi poza mapę.");}
            var next=plan.Apply(source,source.Revision);PedestrianCrossings.Analyze(next,scope:plan.Upserts.OfType<Road>().Select(r=>r.Id).ToHashSet());
        }
    }
}
