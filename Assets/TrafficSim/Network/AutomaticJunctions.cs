using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>Local crossing discovery and an atomic cut/replace/remap proposal. No scene dependencies.</summary>
    public static class AutomaticJunctions
    {
        private sealed class Crossing
        {
            public WorldPoint Point;
            public Junction Existing;
            public readonly Dictionary<EntityId,double> Stations=new Dictionary<EntityId,double>();
        }
        private sealed class Branch
        {
            public Crossing Crossing;
            public Road Road;
            public AlignmentTable Axis;
            public bool Before;
            public double Cut;
            public JunctionApproach Approach;
            public EntityId Arm;
        }
        private sealed class Piece
        {
            public RoadTopologyEditing.Slice Slice;
            public double From,To;
        }
        public static JunctionEditPlan Propose(MapDocument source,IReadOnlyList<Road> changed,CancellationToken cancellation=default,bool normalizeSeams=true)
        {
            var roads=source.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);foreach(var road in changed)roads[road.Id]=road;
            var axes=new Dictionary<EntityId,AlignmentTable>();AlignmentTable Axis(EntityId id)
            {if(!axes.TryGetValue(id,out var axis)){axis=AlignmentTable.Build(roads[id].Alignment,roads[id].Elevation,cancellation:cancellation);axes.Add(id,axis);}return axis;}
            var owners=source.Entities.Values.OfType<Junction>().SelectMany(j=>j.OwnedRoads.Select(id=>(id,j))).ToDictionary(p=>p.id,p=>p.j);
            var working=source.WithEntities(source.Entities.Values.Where(e=>!roads.ContainsKey(e.Id)).Concat(roads.Values),source.Revision);
            var spatial=new RoadSpatialIndex();spatial.Synchronize(working);var nearby=new HashSet<EntityId>();var checkedPairs=new HashSet<(EntityId,EntityId)>();var crossings=new List<Crossing>();
            void Add(WorldPoint point,EntityId a,double sa,EntityId b,double sb)
            {
                var crossing=crossings.FirstOrDefault(c=>c.Existing==null&&Vector3d.Between(c.Point,point).Length<0.1);
                if(crossing==null){crossing=new Crossing{Point=point};crossings.Add(crossing);}
                foreach(var pair in new[]{(a,sa),(b,sb)})
                {if(crossing.Stations.TryGetValue(pair.Item1,out double old)&&Math.Abs(old-pair.Item2)>0.2)throw new ArgumentException("Droga wielokrotnie przecina ten sam węzeł. Rozdziel tę operację.");crossing.Stations[pair.Item1]=pair.Item2;}
            }
            foreach(var road in changed.OrderBy(r=>r.Id))
            {
                cancellation.ThrowIfCancellationRequested();if(owners.ContainsKey(road.Id))continue;var a=Axis(road.Id);
                var p=a.Samples.Select(s=>s.Point).ToArray();spatial.Index.Query(new Bounds3(new WorldPoint(p.Min(v=>v.X)-0.01,p.Min(v=>v.Y)-0.11,p.Min(v=>v.Z)-0.01),new WorldPoint(p.Max(v=>v.X)+0.01,p.Max(v=>v.Y)+0.11,p.Max(v=>v.Z)+0.01)),nearby);
                foreach(var id in nearby.OrderBy(id=>id))
                {
                    if(id==road.Id||owners.ContainsKey(id))continue;var pair=road.Id.CompareTo(id)<0?(road.Id,id):(id,road.Id);if(!checkedPairs.Add(pair))continue;var b=Axis(id);
                    for(int i=1;i<a.Samples.Count;i++)for(int j=1;j<b.Samples.Count;j++)
                    {
                        cancellation.ThrowIfCancellationRequested();var x=a.Samples[i-1];var y=a.Samples[i];var u=b.Samples[j-1];var v=b.Samples[j];
                        if(!Hit(x.Point,y.Point,u.Point,v.Point,out double t,out double q))continue;
                        double pa=x.Parameter+(y.Parameter-x.Parameter)*t,pb=u.Parameter+(v.Parameter-u.Parameter)*q;
                        Refine(a,b,ref pa,ref pb);var ap=a.PointAt(pa);var bp=b.PointAt(pb);
                        if(Vector3d.Between(ap,bp).HorizontalLength>0.005||Math.Abs(ap.Y-bp.Y)>0.1)continue;
                        Add(new WorldPoint((ap.X+bp.X)/2,(ap.Y+bp.Y)/2,(ap.Z+bp.Z)/2),road.Id,a.StationAtParameter(pa),id,b.StationAtParameter(pb));
                    }
                    // A real curve can bulge past its sampling chord. An endpoint
                    // exactly on that curve must still create a T, even when the
                    // two sampled polylines fall a few millimetres short of meeting.
                    void EndpointOn(AlignmentTable from,EntityId fromId,AlignmentTable to,EntityId toId,double parameter)
                    {
                        var end=from.PointAt(parameter);double target=to.NearestParameter(end);var point=to.PointAt(target);
                        if(Vector3d.Between(end,point).HorizontalLength<=0.005&&Math.Abs(end.Y-point.Y)<=0.1)
                            Add(new WorldPoint((end.X+point.X)/2,(end.Y+point.Y)/2,(end.Z+point.Z)/2),fromId,from.StationAtParameter(parameter),toId,to.StationAtParameter(target));
                    }
                    EndpointOn(a,road.Id,b,id,0);EndpointOn(a,road.Id,b,id,road.Alignment.Segments.Count);EndpointOn(b,id,a,road.Id,0);EndpointOn(b,id,a,road.Id,roads[id].Alignment.Segments.Count);
                }
                foreach(var junction in source.Entities.Values.OfType<Junction>())
                {
                    if(Math.Abs(junction.Centre.Y-a.PointAt(0).Y)>0.1&&Math.Abs(junction.Centre.Y-a.PointAt(road.Alignment.Segments.Count).Y)>0.1)continue;
                    // Only endpoints inside the actual patch request a new approach. Crossing
                    // an existing patch with two outside endpoints is rejected by placement validation.
                    double radius=junction.Settings.Approaches.Max(s=>s.Distance+Math.Abs(s.OffsetX)+Math.Abs(s.OffsetZ))+junction.Settings.HalfWidth;
                    foreach(double s in new[]{0.0,a.Length})
                    {
                        var end=a.PointAt(a.ParameterAtStation(s));if(Vector3d.Between(end,junction.Centre).Length>radius||Math.Abs(end.Y-junction.Centre.Y)>0.1)continue;
                        var ownEnd=s==0?RoadEnd.Start:RoadEnd.End;var ownFrame=new RoadEndpointEditing.EndFrame(road,ownEnd);
                        bool docking=junction.Arms.Any(arm=>
                        {
                            var peer=roads[arm];var port=new RoadEndpointEditing.EndFrame(peer,RoadEnd.End);
                            if(Vector3d.Dot(ownFrame.Tangent,port.Tangent)*(ownEnd==RoadEnd.End?-1:1)<.999)return false;
                            return road.Lanes.Where(l=>l.IsTrafficLane&&ownFrame.Section.Widths[ownFrame.Index(l.Id)]>.1).Any(l=>peer.Lanes.Where(other=>other.IsTrafficLane&&port.Section.Widths[port.Index(other.Id)]>.1).Any(other=>
                                ((l.Direction==LaneDirection.AlongAlignment)==(ownEnd==RoadEnd.End))!=(other.Direction==LaneDirection.AlongAlignment)&&
                                (l.Access&other.Access)!=VehicleAccess.None&&Vector3d.Between(ownFrame.Port(l.Id),port.Port(other.Id)).Length<.01));
                        });
                        if(docking)continue;
                        var geometry=JunctionGeometry.Build(junction,roads);var local=geometry.Outline.Select(v=>new Point2d(v.X-junction.Centre.X,v.Z-junction.Centre.Z)).ToArray();
                        if(!LassoGeometry.Contains(local,new Point2d(end.X-junction.Centre.X,end.Z-junction.Centre.Z)))continue;
                        if(junction.Roundabout!=null)throw new ArgumentException("Dołącz drogę do wolnego zewnętrznego zaczepu ronda. Automatyczne wpinanie w pierścień wymaga osobnej przebudowy.");var crossing=crossings.FirstOrDefault(c=>c.Existing?.Id==junction.Id);if(crossing==null){crossing=new Crossing{Point=junction.Centre,Existing=junction};crossings.Add(crossing);}
                        if(crossing.Stations.ContainsKey(road.Id))throw new ArgumentException("Oba końce drogi są wewnątrz jednego skrzyżowania.");crossing.Stations.Add(road.Id,s);
                    }
                }
            }
            crossings.RemoveAll(c=>c.Existing==null&&c.Stations.Sum(s=>(s.Value>0.01?1:0)+(s.Value<Axis(s.Key).Length-0.01?1:0))<3);
            if(crossings.Count==0)return null;
            crossings=crossings.OrderBy(c=>c.Point.X).ThenBy(c=>c.Point.Z).ToList();
            if(normalizeSeams)
            {
                var normalized=NormalizeSeams(source,working,changed,crossings,cancellation);if(normalized!=null)return normalized;
            }
            ArgumentException failure=null;
            foreach(double radius in new[]{0.0,10,12,14,18,24,32,44,60,80,100})
            {
                cancellation.ThrowIfCancellationRequested();try{return Build(source,roads,Axis,crossings,radius,cancellation);}catch(ArgumentException e){failure=e;}
            }
            throw new ArgumentException("Nie można utworzyć całego układu skrzyżowań. "+failure.Message,failure);
        }
        // A stroke is stored as several roads. A harmless C1 seam must not act as
        // a hard boundary for junction clipping, nor leave a tiny orphan segment.
        private static JunctionEditPlan NormalizeSeams(MapDocument source,MapDocument working,IReadOnlyList<Road> changed,List<Crossing> crossings,CancellationToken cancellation)
        {
            var current=working;var involved=crossings.Where(c=>c.Existing==null).SelectMany(c=>c.Stations.Keys).ToHashSet();var changedIds=changed.Select(r=>r.Id).ToHashSet();
            var mappings=new List<RoadStationRemap>();bool joined=false;
            for(int iteration=0;iteration<64;iteration++)
            {
                cancellation.ThrowIfCancellationRequested();RoadTopologyChange merge=null;EntityId first=default,second=default;
                var owned=current.Entities.Values.OfType<Junction>().SelectMany(j=>j.OwnedRoads).ToHashSet();var tried=new HashSet<(EntityId,EntityId)>();
                foreach(var link in current.Entities.Values.OfType<LaneConnection>().OrderBy(c=>c.Id))
                {
                    var a=link.From.RoadId;var b=link.To.RoadId;if(a==b||owned.Contains(a)||owned.Contains(b)||!involved.Contains(a)&&!involved.Contains(b))continue;
                    var key=a.CompareTo(b)<0?(a,b):(b,a);if(!tried.Add(key))continue;var road=(Road)current.Entities[a];var frame=new RoadEndpointEditing.EndFrame(road,link.From.End);
                    if(!crossings.Any(c=>c.Existing==null&&Vector3d.Between(c.Point,frame.Point).Length<18))continue;
                    try{merge=RoadTopologyEditing.Merge(current,key.Item1,key.Item2);first=key.Item1;second=key.Item2;break;}catch(ArgumentException){/* Preserve branches and incompatible cross-sections. */}
                }
                if(merge==null)break;
                foreach(var id in new[]{first,second})if(!mappings.Any(m=>m.TargetRoad==id))
                {
                    var road=(Road)current.Entities[id];double length=AlignmentTable.Build(road.Alignment,road.Elevation).Length;
                    mappings.Add(new RoadStationRemap(id,id,0,length,road.Lanes.ToDictionary(l=>l.Id,l=>l.Id),s=>s));
                }
                mappings=mappings.Select(m=>
                {
                    var n=merge.Remapping.FirstOrDefault(r=>r.SourceRoad==m.TargetRoad);if(n==null)return m;
                    return new RoadStationRemap(m.SourceRoad,n.TargetRoad,m.From,m.To,m.Lanes.ToDictionary(p=>p.Key,p=>n.Lanes[p.Value]),s=>n.MapStation(m.MapStation(s)));
                }).ToList();
                current=merge.Apply(current,current.Revision);involved.Remove(first);involved.Remove(second);var idAfter=merge.Upserts.OfType<Road>().Single().Id;involved.Add(idAfter);
                changedIds.Remove(first);changedIds.Remove(second);changedIds.Add(idAfter);joined=true;
            }
            if(!joined)return null;
            var plan=Propose(current,changedIds.Where(current.Entities.ContainsKey).Select(id=>(Road)current.Entities[id]).ToArray(),cancellation,false);
            if(plan==null)throw new ArgumentException("Nie udało się zastąpić styku kompletnym skrzyżowaniem. Mapa pozostaje bez zmian.");
            var final=plan.Apply(current,current.Revision);var remaps=new List<RoadStationRemap>(plan.Remapping.Where(m=>!mappings.Any(n=>n.TargetRoad==m.SourceRoad)));
            foreach(var mapping in mappings)
            {
                var parts=plan.Remapping.Where(m=>m.SourceRoad==mapping.TargetRoad).ToArray();if(parts.Length==0){remaps.Add(mapping);continue;}
                double begin=mapping.MapStation(mapping.From),end=mapping.MapStation(mapping.To);
                foreach(var part in parts)
                {
                    double lo=Math.Max(Math.Min(begin,end),part.From),hi=Math.Min(Math.Max(begin,end),part.To);if(hi-lo<1e-7)continue;
                    double Inverse(double target)
                    {
                        double a=mapping.From,b=mapping.To;for(int i=0;i<56;i++){double mid=(a+b)/2;if((mapping.MapStation(mid)<target)==(end>begin))a=mid;else b=mid;}return (a+b)/2;
                    }
                    double x=Inverse(lo),y=Inverse(hi);
                    remaps.Add(new RoadStationRemap(mapping.SourceRoad,part.TargetRoad,Math.Min(x,y),Math.Max(x,y),mapping.Lanes.ToDictionary(p=>p.Key,p=>part.Lanes[p.Value]),s=>part.MapStation(mapping.MapStation(s))));
                }
            }
            return new JunctionEditPlan(source,plan.Junction,final.Entities.Values.Where(e=>!source.Entities.TryGetValue(e.Id,out var old)||!ReferenceEquals(e,old)),source.Entities.Keys.Where(id=>!final.Entities.ContainsKey(id)),plan.Summary+" Usunięto techniczne styki krzywej w obszarze cięcia.",plan.Geometries.ToDictionary(p=>p.Key,p=>p.Value),remaps);
        }
        private static bool Hit(WorldPoint a,WorldPoint b,WorldPoint c,WorldPoint d,out double t,out double u)
        {
            t=u=0;if(Math.Max(a.X,b.X)<Math.Min(c.X,d.X)-0.005||Math.Max(c.X,d.X)<Math.Min(a.X,b.X)-0.005||Math.Max(a.Z,b.Z)<Math.Min(c.Z,d.Z)-0.005||Math.Max(c.Z,d.Z)<Math.Min(a.Z,b.Z)-0.005)return false;
            double x=b.X-a.X,z=b.Z-a.Z,v=d.X-c.X,w=d.Z-c.Z,den=x*w-z*v;if(Math.Abs(den)<1e-10)return false;
            t=((c.X-a.X)*w-(c.Z-a.Z)*v)/den;u=((c.X-a.X)*z-(c.Z-a.Z)*x)/den;return t>=-1e-8&&t<=1+1e-8&&u>=-1e-8&&u<=1+1e-8;
        }
        private static void Refine(AlignmentTable a,AlignmentTable b,ref double pa,ref double pb)
        {
            for(int i=0;i<10;i++)
            {
                var p=a.PointAt(pa);var q=b.PointAt(pb);double x=q.X-p.X,z=q.Z-p.Z;if(x*x+z*z<1e-14)return;
                var da=a.AxisDerivative(pa);var db=b.AxisDerivative(pb);double den=da.X*db.Z-da.Z*db.X;if(Math.Abs(den)<1e-10)return;
                pa=Math.Max(0,Math.Min(a.Alignment.Segments.Count,pa+(x*db.Z-z*db.X)/den));pb=Math.Max(0,Math.Min(b.Alignment.Segments.Count,pb+(x*da.Z-z*da.X)/den));
            }
        }
        private static JunctionEditPlan Build(MapDocument source,Dictionary<EntityId,Road> roads,Func<EntityId,AlignmentTable> axis,List<Crossing> crossings,double radius,CancellationToken cancellation)
        {
            var branches=new List<Branch>();var junctions=new List<Junction>();var generated=new List<Road>();var geometries=new Dictionary<EntityId,JunctionGeometry>();
            foreach(var crossing in crossings)
            {
                cancellation.ThrowIfCancellationRequested();var approaches=new List<JunctionApproach>();var own=new List<Branch>();
                foreach(var hit in crossing.Stations.OrderBy(p=>p.Key))
                {
                    var road=roads[hit.Key];var table=axis(road.Id);double minimum=crossing.Stations.Max(p=>{var other=roads[p.Key];var a=axis(other.Id);var section=RoadCrossSection.At(other,p.Value,a.Length);return Math.Max(Math.Abs(section.Boundaries[0]),Math.Abs(section.Boundaries.Last()));});double distance=Math.Max(Math.Max(radius,minimum),crossing.Existing?.Settings.Approaches.Max(a=>a.Distance)??0);
                    foreach(bool before in new[]{true,false})
                    {
                        if(before?hit.Value<=0.01:hit.Value>=table.Length-0.01)continue;
                        double cut=hit.Value+(before?-distance:distance);if(cut<1||cut>table.Length-1)throw new ArgumentException("Za mało miejsca na wlot i co najmniej 1 m pozostałej drogi. Wydłuż odcinki lub rozsuń przecięcia.");
                        var parameter=table.ParameterAtStation(cut);var at=table.PointAt(parameter);var tangent=table.AxisDerivative(parameter).Normalized*(before?-1:1);
                        if(Math.Abs(at.Y-crossing.Point.Y)>0.001||Math.Abs(table.Elevation.SlopeAt(cut))>0.0001||Math.Abs(tangent.Y)>0.0001||table.Samples.Any(s=>s.Station>=Math.Min(hit.Value,cut)&&s.Station<=Math.Max(hit.Value,cut)&&Math.Abs(s.Point.Y-crossing.Point.Y)>0.001))throw new ArgumentException("Automatyczny węzeł wymaga płaskiego odcinka na wspólnym poziomie. Najazd pozostaw poza skrzyżowaniem.");
                        var section=RoadCrossSection.At(road,cut,table.Length);var ordered=(before?road.Lanes.Reverse():road.Lanes).ToArray();var motor=ordered.Where(l=>l.IsMotorLane).ToArray();
                        if(motor.Length==0||ordered.Any(l=>!l.IsMotorLane&&l.Kind!=LaneKind.Shoulder)||ordered[0].Kind!=LaneKind.Shoulder||ordered.Last().Kind!=LaneKind.Shoulder||ordered.Count(l=>l.Kind==LaneKind.Shoulder)!=2)throw new ArgumentException("Automatyczne skrzyżowania obsługują obecnie pasy ruchu z poboczami. Inny przekrój wymaga ręcznej korekty.");
                        double Width(Lane l)=>section.Widths[road.Lanes.ToList().FindIndex(n=>n.Id==l.Id)];double width=Width(motor[0]);
                        if(motor.Any(l=>Math.Abs(Width(l)-width)>0.001)||width<2||width>5)throw new ArgumentException("Ujednolić szerokości czynnych pasów przy automatycznym wlocie; zwężenia pozostaw poza węzłem.");
                        bool Incoming(Lane l)=>(l.Direction==LaneDirection.AgainstAlignment)!=before;int incoming=motor.Count(Incoming);
                        if(motor.Where((l,i)=>Incoming(l)!=(i<incoming)).Any())throw new ArgumentException("Uporządkuj kierunki pasów przed utworzeniem wlotu.");
                        // Align the generated carriageway axis to the actual motor-lane centre,
                        // including asymmetric shoulders and edge-anchored source roads.
                        int first=road.Lanes.ToList().FindIndex(l=>l.IsMotorLane),last=road.Lanes.ToList().FindLastIndex(l=>l.IsMotorLane);double shift=(section.Boundaries[first]+section.Boundaries[last+1])/2;
                        var right=new Vector3d(table.AxisDerivative(parameter).Normalized.Z,0,-table.AxisDerivative(parameter).Normalized.X);var outer=(right*shift).AddTo(at);var start=(tangent*-JunctionApproach.SocketLength).AddTo(outer);
                        double yaw=crossing.Existing?.Settings.YawDegrees??0,angle=Math.Atan2(tangent.Z,tangent.X)-yaw*Math.PI/180;var delta=Vector3d.Between(crossing.Point,crossing.Existing==null||crossing.Existing.Settings.BoundaryDriven?outer:start);double ca=Math.Cos(yaw*Math.PI/180),sa=Math.Sin(yaw*Math.PI/180);
                        var approach=new JunctionApproach(angle*180/Math.PI,Math.Max(1,radius),JunctionApproach.SocketLength,incoming,motor.Length-incoming,width,Width(ordered[0]),Width(ordered.Last()),ca*delta.X+sa*delta.Z-Math.Cos(angle)*Math.Max(1,radius),-sa*delta.X+ca*delta.Z-Math.Sin(angle)*Math.Max(1,radius));
                        var branch=new Branch{Crossing=crossing,Road=road,Axis=table,Before=before,Cut=cut,Approach=approach};own.Add(branch);approaches.Add(approach);
                    }
                }
                var previous=crossing.Existing;var settings=previous==null?new JunctionSettings(height:crossing.Point.Y,approaches:approaches,boundaryDriven:true):previous.Settings.WithApproaches(previous.Settings.Approaches.Concat(approaches));
                var armIds=(previous?.Arms??Array.Empty<EntityId>()).Concat(own.Select(_=>EntityId.New())).ToArray();var proposal=JunctionGenerator.Create(source,crossing.Point,settings,previous,armIds:armIds,deferPlacement:true);
                if(!proposal.Valid)throw new ArgumentException(proposal.Error);
                var arms=proposal.Roads.ToArray();for(int i=0;i<own.Count;i++)
                {
                    var branch=own[i];int n=(previous?.Arms.Count??0)+i;branch.Arm=arms[n].Id;var original=(branch.Before?branch.Road.Lanes.Reverse():branch.Road.Lanes).ToArray();
                    arms[n]=arms[n].With(physical:branch.Road.Physical,lanes:arms[n].Lanes.Select((l,k)=>new Lane(l.Id,l.Direction,Math.Abs((original[k].WidthMetres.Value??-1)-l.WidthMetres.Value.Value)<0.001?original[k].WidthMetres:l.WidthMetres,l.Kind,original[k].Access,l.RightMarking,l.Turns,null,original[k].Carriageway)));
                }
                var lookup=arms.ToDictionary(r=>r.Id);var junction=new Junction(proposal.Junction.Id,proposal.Junction.Centre,settings,armIds,proposal.Junction.Movements.Where(m=>(lookup[m.From.RoadId].Lanes.First(l=>l.Id==m.From.LaneId).Access&lookup[m.To.RoadId].Lanes.First(l=>l.Id==m.To.LaneId).Access)!=VehicleAccess.None),proposal.Junction.Corners,proposal.Junction.Islands,controls:proposal.Junction.Controls);
                JunctionRules.ValidateReferences(junction,lookup);junctions.Add(junction);generated.AddRange(arms);geometries.Add(junction.Id,proposal.Geometry);branches.AddRange(own);
            }
            var pieces=new Dictionary<EntityId,List<Piece>>();var remaps=new List<RoadStationRemap>();
            foreach(var group in branches.GroupBy(b=>b.Road.Id))
            {
                cancellation.ThrowIfCancellationRequested();var road=roads[group.Key];var table=axis(road.Id);var intervals=group.GroupBy(b=>b.Crossing).Select(g=>(from:g.Any(b=>b.Before)?g.Single(b=>b.Before).Cut:0,to:g.Any(b=>!b.Before)?g.Single(b=>!b.Before).Cut:table.Length)).OrderBy(s=>s.from).ToArray();
                var ranges=new List<(double from,double to)>();double cursor=0;
                foreach(var range in intervals){if(range.from<cursor-0.001)throw new ArgumentException("Wloty sąsiednich skrzyżowań nakładają się. Rozsuń przecięcia.");if(range.from-cursor>0.001)ranges.Add((cursor,range.from));cursor=range.to;}
                if(table.Length-cursor>0.001)ranges.Add((cursor,table.Length));var parts=new List<Piece>();var relationIds=new HashSet<EntityId>();
                foreach(var range in ranges)
                {
                    if(range.to-range.from<1)throw new ArgumentException("Między skrzyżowaniami pozostaje mniej niż 1 m drogi.");
                    var part=RoadTopologyEditing.Restrict(road,table,table.ParameterAtStation(range.from),table.ParameterAtStation(range.to),parts.Count==0?road.Id:EntityId.New(),parts.Count>0,source.Entities.Values.OfType<SpeedLimit>().Where(r=>r.RoadId==road.Id).Select(r=>r.StationMetres).Concat(source.Entities.Values.OfType<PedestrianCrossing>().Where(c=>c.RoadId==road.Id).SelectMany(PedestrianCrossings.Anchors)));
                    part.Road=part.Road.With(laneRelations:RoadTopologyEditing.SliceRelations(road,part,range.from,range.to,table.Length,relationIds));parts.Add(new Piece{Slice=part,From=range.from,To=range.to});
                    remaps.Add(new RoadStationRemap(road.Id,part.Road.Id,range.from,range.to,part.Lanes,part.Station));
                }
                pieces.Add(road.Id,parts);
            }
            var final=source.Entities.Values.ToDictionary(e=>e.Id);foreach(var road in roads.Values)final[road.Id]=road;
            foreach(var pair in pieces){final.Remove(pair.Key);foreach(var piece in pair.Value)final.Add(piece.Slice.Road.Id,piece.Slice.Road);}foreach(var road in generated)final[road.Id]=road;foreach(var j in junctions)final[j.Id]=j;
            LaneEndpoint End(LaneEndpoint e)
            {
                if(!pieces.TryGetValue(e.RoadId,out var parts))return e;double s=e.End==RoadEnd.Start?0:axis(e.RoadId).Length;var piece=parts.FirstOrDefault(p=>s>=p.From-0.001&&s<=p.To+0.001);
                return piece==null?null:new LaneEndpoint(piece.Slice.Road.Id,piece.Slice.Lanes[e.LaneId],e.End);
            }
            foreach(var connection in source.Entities.Values.OfType<LaneConnection>())
            {var a=End(connection.From);var b=End(connection.To);if(a==null||b==null)final.Remove(connection.Id);else if(a!=connection.From||b!=connection.To)final[connection.Id]=new LaneConnection(connection.Id,a,b);}
            foreach(var rule in source.Entities.Values.OfType<SpeedLimit>().Where(r=>pieces.ContainsKey(r.RoadId)))
            {
                var piece=pieces[rule.RoadId].FirstOrDefault(p=>rule.StationMetres>=p.From-1e-7&&rule.StationMetres<=p.To+1e-7);
                if(piece==null)throw new ArgumentException("Reguła ograniczenia prędkości leży wewnątrz wycinanego węzła. Przenieś ją poza skrzyżowanie przed przebudową.");
                final[rule.Id]=rule.WithAnchor(piece.Slice.Road.Id,rule.LaneId.HasValue?(EntityId?)piece.Slice.Lanes[rule.LaneId.Value]:null,piece.Slice.Station(rule.StationMetres));
            }
            var changedIds=generated.Select(r=>r.Id).Concat(pieces.Values.SelectMany(p=>p).Select(p=>p.Slice.Road.Id)).ToHashSet();var oldLinks=final.Values.OfType<LaneConnection>().ToArray();
            var links=new RoadPorts(final.Values.OfType<Road>(),preferred:oldLinks,junctions:final.Values.OfType<Junction>()).Connections(oldLinks,changedIds);foreach(var link in links)final[link.Id]=link;
            var document=source.WithEntities(final.Values,source.Revision);
            foreach(var id in changedIds){var g=RoadGeometry.Build((Road)final[id],cancellation:cancellation);if(!source.Area.Contains(g.Bounds.Min)||!source.Area.Contains(g.Bounds.Max))throw new ArgumentException("Przebudowana droga wychodzi poza mapę.");}
            foreach(var junction in junctions)
            {
                var own=junction.Arms.ToHashSet();var without=document.WithEntities(document.Entities.Values.Where(e=>e.Id!=junction.Id&&!own.Contains(e.Id)&&!(e is LaneConnection c&&(own.Contains(c.From.RoadId)||own.Contains(c.To.RoadId)))&&!(e is SpeedLimit r&&own.Contains(r.RoadId))&&!(e is SignalHead h&&h.Kind==SignalKind.Vehicle&&own.Contains(h.Target))&&!(e is TrafficBoundary b&&own.Contains(b.RoadId))),document.Revision);
                JunctionRules.ValidatePlacement(without,junction,junction.Arms.Select(id=>(Road)final[id]).ToArray(),geometries[junction.Id],null);
            }
            JunctionRules.ValidateRoadEdits(document,changedIds.Where(id=>!document.Entities.Values.OfType<Junction>().Any(j=>j.Arms.Contains(id))).Select(id=>(Road)final[id]).ToArray());
            var upserts=final.Values.Where(e=>!source.Entities.TryGetValue(e.Id,out var old)||!ReferenceEquals(e,old));var deletes=source.Entities.Keys.Where(id=>!final.ContainsKey(id));
            return new JunctionEditPlan(source,junctions[0],upserts,deletes,$"Utworzono/przebudowano skrzyżowania: {junctions.Count}. Cięcia i połączenia zapisano razem. Ctrl+Z cofa całość.",geometries,remaps);
        }
    }
}
