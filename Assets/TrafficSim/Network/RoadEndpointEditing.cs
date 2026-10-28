using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>One physical end frame for all lanes. A picked lane pair determines the whole cross-section.</summary>
    public static class RoadEndpointEditing
    {
        public sealed class EndFrame
        {
            public readonly Road Road;
            public readonly RoadEnd End;
            public readonly AlignmentTable Axis;
            public readonly WorldPoint Point;
            public readonly Vector3d Tangent,Right;
            public readonly CrossSectionSample Section;
            public EndFrame(Road road,RoadEnd end)
            {
                Road=road;End=end;Axis=AlignmentTable.Build(road.Alignment,road.Elevation);
                double parameter=end==RoadEnd.Start?0:road.Alignment.Segments.Count;
                Point=Axis.PointAt(parameter);Tangent=new Vector3d(Axis.AxisDerivative(parameter).X,0,Axis.AxisDerivative(parameter).Z).Normalized;
                Right=new Vector3d(Tangent.Z,0,-Tangent.X);Section=RoadCrossSection.At(road,end==RoadEnd.Start?0:Axis.Length,Axis.Length);
            }
            public int Index(EntityId lane)=>Road.Lanes.ToList().FindIndex(l=>l.Id==lane);
            public WorldPoint Port(EntityId lane)
            {int i=Index(lane);if(i<0||!Road.Lanes[i].IsTrafficLane||Section.Widths[i]<0.05)throw new ArgumentException("Wybrany zaczep pasa nie jest czynny.");return (Right*Section.Centre(i)).AddTo(Point);}
        }
        public static Road WithAlignment(Road source,ReferenceAlignment alignment)
        {
            var oldAxis=AlignmentTable.Build(source.Alignment,source.Elevation);double length=AlignmentTable.Build(alignment).Length;
            var elevation=source.Elevation.Stretch(oldAxis.Length,length);
            var road=source.With(alignment:alignment,elevation:elevation);
            return road.With(laneRelations:RoadProfiles.RepairRelations(RoadProfileDefinition.FromRoad(road),length).Relations);
        }
        public static ReferenceAlignment PromoteEnds(ReferenceAlignment alignment)
        {
            var segments=alignment.Segments.ToArray();
            foreach(int i in new[]{0,segments.Length-1}.Distinct())
            {var s=segments[i];if(s.Kind==SegmentKind.Line)segments[i]=AlignmentSegment.Bezier(s.Start,CurveMath.Lerp(s.Start,s.End,1.0/3),CurveMath.Lerp(s.Start,s.End,2.0/3),s.End);}
            return new ReferenceAlignment(segments);
        }
        public static Road SetFrame(Road road,RoadEnd end,WorldPoint worldAxis,Vector3d tangent)
        {
            var alignment=PromoteEnds(road.Alignment);int index=end==RoadEnd.Start?0:alignment.Segments.Count-1;
            var s=alignment.Segments[index];var oldPoint=end==RoadEnd.Start?s.Start:s.End;var control=end==RoadEnd.Start?s.Control1:s.Control2;
            double arm=Math.Max(0.05,Vector3d.Between(oldPoint,control).HorizontalLength);
            var point=new WorldPoint(worldAxis.X,oldPoint.Y,worldAxis.Z);
            alignment=AlignmentEditing.Move(alignment,index,end==RoadEnd.Start?ControlKind.Start:ControlKind.End,point);
            var direction=new Vector3d(tangent.X,0,tangent.Z).Normalized;
            if(direction.HorizontalLength<0.5)throw new ArgumentException("Połączenie wymaga niezerowej stycznej.");
            var newControl=(direction*(end==RoadEnd.Start?arm:-arm)).AddTo(point);
            alignment=AlignmentEditing.Move(alignment,index,end==RoadEnd.Start?ControlKind.Control1:ControlKind.Control2,newControl,TangentMode.Free);
            var updated=WithAlignment(road,alignment);var axis=AlignmentTable.Build(updated.Alignment,updated.Elevation);
            if(road.Elevation.Interpolation==ElevationInterpolation.Smooth)
            {
                var before=new EndFrame(road,end);double far=end==RoadEnd.Start?road.Alignment.Segments.Count:0;var old=before.Axis;updated=RoadVerticalEditing.RetargetEnd(updated,end,worldAxis.Y,tangent.Y/tangent.HorizontalLength);
                return RoadVerticalEditing.RetargetEnd(updated,end==RoadEnd.Start?RoadEnd.End:RoadEnd.Start,old.PointAt(far).Y,old.GradeAt(far,end==RoadEnd.Start));
            }
            double current=axis.PointAt(end==RoadEnd.Start?0:alignment.Segments.Count).Y,delta=worldAxis.Y-current;
            if(Math.Abs(delta)>1e-8)
            {
                updated=updated.With(elevation:updated.Elevation.AddLinear(end==RoadEnd.Start?delta:0,end==RoadEnd.End?delta:0,axis.Length));
            }
            return updated;
        }
        public static Road Attach(Road source,RoadEnd end,EntityId laneId,Road target,RoadEnd targetEnd,EntityId targetLane)
        {
            var a=new EndFrame(source,end);var b=new EndFrame(target,targetEnd);
            int own=a.Index(laneId),other=b.Index(targetLane);a.Port(laneId);var port=b.Port(targetLane);
            bool exit=(source.Lanes[own].Direction==LaneDirection.AlongAlignment)==(end==RoadEnd.End);
            bool targetExit=(target.Lanes[other].Direction==LaneDirection.AlongAlignment)==(targetEnd==RoadEnd.End);
            if(exit==targetExit)throw new ArgumentException("Te zaczepy prowadzą ruch w przeciwną stronę: połącz wyjście z wejściem.");
            if((source.Lanes[own].Access&target.Lanes[other].Access)==VehicleAccess.None)throw new ArgumentException("Wybrane pasy nie mają wspólnej klasy pojazdów.");
            var planar=b.Tangent*(end==targetEnd?-1:1);double grade=target.Elevation.Interpolation==ElevationInterpolation.Linear?0:b.Axis.GradeAt(targetEnd==RoadEnd.Start?0:target.Alignment.Segments.Count,targetEnd==RoadEnd.End)*(end==targetEnd?-1:1);var tangent=new Vector3d(planar.X,grade*planar.HorizontalLength,planar.Z);var right=new Vector3d(planar.Z,0,-planar.X);
            var result=source;
            for(int i=0;i<4;i++)
            {
                a=new EndFrame(result,end);var point=(right*-a.Section.Centre(a.Index(laneId))).AddTo(port);
                result=SetFrame(result,end,point,tangent);
                if(Vector3d.Between(new EndFrame(result,end).Port(laneId),port).Length<1e-6)return result;
            }
            throw new ArgumentException("Nie można dopasować zmiennego przekroju w tym miejscu. Wybierz czynny koniec pasa.");
        }
        public static EntityId ChooseLane(Road source,RoadEnd end,Road target,RoadEnd targetEnd,EntityId targetLane)
        {
            var a=new EndFrame(source,end);var b=new EndFrame(target,targetEnd);int index=b.Index(targetLane);var port=b.Port(targetLane);
            bool exit=(target.Lanes[index].Direction==LaneDirection.AlongAlignment)==(targetEnd==RoadEnd.End);
            var tangent=b.Tangent*(end==targetEnd?-1:1);var right=new Vector3d(tangent.Z,0,-tangent.X);
            double desired=Vector3d.Dot(Vector3d.Between(b.Point,port),right);
            var lane=source.Lanes.Select((l,i)=>(lane:l,index:i)).Where(p=>p.lane.IsTrafficLane&&a.Section.Widths[p.index]>0.05&&
                ((p.lane.Direction==LaneDirection.AlongAlignment)==(end==RoadEnd.End))!=exit&&(p.lane.Access&target.Lanes[index].Access)!=VehicleAccess.None)
                .OrderBy(p=>Math.Abs(a.Section.Centre(p.index)-desired)).ThenBy(p=>p.index).Select(p=>p.lane).FirstOrDefault();
            return lane?.Id??throw new ArgumentException("Brak czynnego pasa o zgodnym kierunku i dostępie.");
        }
        public static void CheckAvailable(MapDocument document,EntityId own,RoadEnd ownEnd,LaneEndpoint target)
        {
            var owner=JunctionRules.Owner(document,target.RoadId);
            if(owner!=null&&(target.End==RoadEnd.Start||owner.Roundabout?.Sections.Any(s=>s.RoadId==target.RoadId)==true))throw new ArgumentException("Wewnętrzne zaczepy węzła i obwiedni nie służą do dokowania. Użyj zewnętrznego końca wlotu.");
            var graph=new RoadPorts(document.Entities.Values.OfType<Road>(),preferred:document.Entities.Values.OfType<LaneConnection>(),junctions:document.Entities.Values.OfType<Junction>());
            var port=graph.Ports.FirstOrDefault(p=>RoadPorts.Same(p.Endpoint,target));
            if(port?.Peer!=null && (port.Peer.Endpoint.RoadId!=own||port.Peer.Endpoint.End!=ownEnd))
                throw new ArgumentException("Zaczep jest już połączony. Wybierz wolny zaczep albo odłącz istniejący koniec drogi.");
        }
        public static void CheckGroupAvailable(MapDocument document,Road source,RoadEnd end,Road target,RoadEnd targetEnd)
        {
            var owner=JunctionRules.Owner(document,target.Id);if(owner!=null&&(targetEnd==RoadEnd.Start||owner.Roundabout?.Sections.Any(s=>s.RoadId==target.Id)==true))throw new ArgumentException("Wybierz zewnętrzny zaczep wlotu; obwiednia ma własne kontynuacje.");
            var old=new RoadPorts(document.Entities.Values.OfType<Road>(),preferred:document.Entities.Values.OfType<LaneConnection>(),junctions:document.Entities.Values.OfType<Junction>());
            var a=new EndFrame(source,end);var b=new EndFrame(target,targetEnd);
            foreach(var port in old.Ports.Where(p=>p.Endpoint.RoadId==target.Id&&p.Endpoint.End==targetEnd&&p.Peer!=null&&
                (p.Peer.Endpoint.RoadId!=source.Id||p.Peer.Endpoint.End!=end)))
                for(int i=0;i<source.Lanes.Count;i++)
                {
                    var lane=source.Lanes[i];if(!lane.IsTrafficLane||a.Section.Widths[i]<0.05)continue;
                    bool exit=(lane.Direction==LaneDirection.AlongAlignment)==(end==RoadEnd.End);
                    if(exit!=port.Exit&&(lane.Access&port.Access)!=VehicleAccess.None&&Vector3d.Between(a.Port(lane.Id),b.Port(port.Endpoint.LaneId)).Length<=0.2)
                        throw new ArgumentException("Sąsiedni pas tej grupy ma już połączenie. Wybierz inne dopasowanie; istniejące połączenie pozostaje zachowane.");
                }
        }
        private static ReferenceAlignment ResetEndTangent(ReferenceAlignment alignment,RoadEnd end)
        {
            int index=end==RoadEnd.Start?0:alignment.Segments.Count-1;var segment=alignment.Segments[index];
            var chord=Vector3d.Between(segment.Start,segment.End);double arm=chord.HorizontalLength/3;
            if(arm<0.01)throw new ArgumentException("Koniec drogi jest zbyt blisko sąsiedniej kotwicy.");
            var control=end==RoadEnd.Start?(chord.Normalized*arm).AddTo(segment.Start):(chord.Normalized*-arm).AddTo(segment.End);
            return AlignmentEditing.Move(alignment,index,end==RoadEnd.Start?ControlKind.Control1:ControlKind.Control2,control,TangentMode.Free);
        }
        public static Road[] Move(MapDocument document,Road source,int segment,ControlKind kind,WorldPoint point,TangentMode mode,bool shared=false,
            LaneEndpoint socket=null,LaneEndpoint target=null,CancellationToken cancellation=default,WorldPoint? portDestination=null)
        {
            cancellation.ThrowIfCancellationRequested();
            RoadEnd? moved=kind==ControlKind.Start&&segment==0?RoadEnd.Start:kind==ControlKind.End&&segment==source.Alignment.Segments.Count-1?RoadEnd.End:(RoadEnd?)null;
            var alignment=PromoteEnds(source.Alignment);
            alignment=AlignmentEditing.Move(alignment,segment,kind,point,mode);
            if(moved.HasValue&&!shared)alignment=ResetEndTangent(alignment,moved.Value);
            var edited=WithAlignment(source,alignment);
            if(socket!=null&&target==null&&portDestination.HasValue&&!shared)
            {
                // A free socket follows the cursor while its end tangent is recomputed from the new chord.
                for(int i=0;i<10;i++)
                {
                    var frame=new EndFrame(edited,socket.End);var delta=Vector3d.Between(frame.Port(socket.LaneId),portDestination.Value);
                    if(delta.HorizontalLength<1e-6)break;
                    var axisPoint=socket.End==RoadEnd.Start?edited.Alignment.Segments[0].Start:edited.Alignment.Segments.Last().End;
                    var corrected=new WorldPoint(axisPoint.X+delta.X,axisPoint.Y,axisPoint.Z+delta.Z);
                    var movedAlignment=AlignmentEditing.Move(edited.Alignment,socket.End==RoadEnd.Start?0:edited.Alignment.Segments.Count-1,
                        socket.End==RoadEnd.Start?ControlKind.Start:ControlKind.End,corrected);
                    edited=WithAlignment(edited,ResetEndTangent(movedAlignment,socket.End));
                }
                if(Vector3d.Between(new EndFrame(edited,socket.End).Port(socket.LaneId),portDestination.Value).HorizontalLength>0.01)
                    throw new ArgumentException("Koniec jest zbyt blisko sąsiedniej kotwicy, aby dopasować zaczep.");
            }
            if(socket!=null && target!=null)
            {
                CheckAvailable(document,source.Id,socket.End,target);
                edited=Attach(edited,socket.End,socket.LaneId,(Road)document.Entities[target.RoadId],target.End,target.LaneId);
                CheckGroupAvailable(document,edited,socket.End,(Road)document.Entities[target.RoadId],target.End);
            }
            var result=new Dictionary<EntityId,Road>{{source.Id,edited}};
            var links=document.Entities.Values.OfType<LaneConnection>().ToList();
            var ports=new RoadPorts(document.Entities.Values.OfType<Road>(),preferred:links);
            var known=new HashSet<(EntityId,EntityId,RoadEnd,EntityId,EntityId,RoadEnd)>(links.Select(c=>(c.From.RoadId,c.From.LaneId,c.From.End,c.To.RoadId,c.To.LaneId,c.To.End)));
            foreach(var port in ports.Ports.Where(p=>p.Exit&&p.Peer!=null))
                if(known.Add((port.Endpoint.RoadId,port.Endpoint.LaneId,port.Endpoint.End,port.Peer.Endpoint.RoadId,port.Peer.Endpoint.LaneId,port.Peer.Endpoint.End)))
                    links.Add(new LaneConnection(EntityId.New(),port.Endpoint,port.Peer.Endpoint));
            bool Detached(LaneEndpoint endpoint)=>moved.HasValue&&!shared&&endpoint.RoadId==source.Id&&endpoint.End==moved;
            var adjacency=new Dictionary<(EntityId,RoadEnd),List<(LaneEndpoint own,LaneEndpoint other)>>();
            foreach(var link in links.Where(c=>!Detached(c.From)&&!Detached(c.To)))
            {
                Add(link.From,link.To);Add(link.To,link.From);
            }
            void Add(LaneEndpoint own,LaneEndpoint other)
            {var key=(own.RoadId,own.End);if(!adjacency.TryGetValue(key,out var list))adjacency.Add(key,list=new List<(LaneEndpoint,LaneEndpoint)>());list.Add((own,other));}
            var assigned=new HashSet<(EntityId,RoadEnd)>();var queue=new Queue<(EntityId road,RoadEnd end)>();
            bool Changed(Road before,Road after,RoadEnd end)
            {
                var a=new EndFrame(before,end);var b=new EndFrame(after,end);
                return Vector3d.Between(a.Point,b.Point).Length>1e-8||Vector3d.Dot(a.Tangent,b.Tangent)<1-1e-10||
                    before.Lanes.Where(l=>l.IsTrafficLane&&a.Section.Widths[a.Index(l.Id)]>0.05).Any(l=>Vector3d.Between(a.Port(l.Id),b.Port(l.Id)).Length>1e-8);
            }
            void Enqueue(EntityId id,RoadEnd end)
            {if(adjacency.ContainsKey((id,end))&&assigned.Add((id,end)))queue.Enqueue((id,end));}
            foreach(var end in new[]{RoadEnd.Start,RoadEnd.End})if(Changed(source,edited,end))Enqueue(source.Id,end);
            while(queue.Count>0)
            {
                cancellation.ThrowIfCancellationRequested();var current=queue.Dequeue();
                foreach(var edge in adjacency[(current.road,current.end)])
                {
                    var other=edge.other;if(assigned.Contains((other.RoadId,other.End)))continue;
                    var before=result.TryGetValue(other.RoadId,out var previous)?previous:(Road)document.Entities[other.RoadId];
                    var after=Attach(before,other.End,other.LaneId,result[current.road],edge.own.End,edge.own.LaneId);
                    result[other.RoadId]=after;Enqueue(other.RoadId,other.End);
                    var far=other.End==RoadEnd.Start?RoadEnd.End:RoadEnd.Start;
                    if(Changed(before,after,far))Enqueue(other.RoadId,far);
                }
            }
            // Every preserved lane of a joint must agree, not only the initially picked pivot lane.
            foreach(var link in links.Where(c=>!Detached(c.From)&&!Detached(c.To)&&(assigned.Contains((c.From.RoadId,c.From.End))||assigned.Contains((c.To.RoadId,c.To.End)))))
            {
                var a=new EndFrame(result.TryGetValue(link.From.RoadId,out var from)?from:(Road)document.Entities[link.From.RoadId],link.From.End);
                var b=new EndFrame(result.TryGetValue(link.To.RoadId,out var to)?to:(Road)document.Entities[link.To.RoadId],link.To.End);
                if(Vector3d.Between(a.Port(link.From.LaneId),b.Port(link.To.LaneId)).Length>0.01||Vector3d.Dot(a.Tangent,b.Tangent)*(link.From.End==link.To.End?-1:1)<1-1e-7)
                    throw new ArgumentException("Zmiana rozsuwa pasy wspólnego połączenia. Dopasuj przekroje lub zmień profil przejścia.");
            }
            return result.Values.ToArray();
        }
    }
}
