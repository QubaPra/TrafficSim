using System;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>Dock a free junction or align one unattached approach while retaining the other connections.</summary>
    public static class JunctionDocking
    {
        public static JunctionProposal RejectedMove(MapDocument map,Junction junction,string error)
        {
            var roads=junction.OwnedRoads.Select(id=>(Road)map.Entities[id]).ToArray();
            return new JunctionProposal(map,junction,roads,JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id)),error);
        }
        private static bool HasAttachments(MapDocument map,Junction junction)=>map.Entities.Values.Any(e=>
            e is LaneConnection c&&(junction.Arms.Contains(c.From.RoadId)||junction.Arms.Contains(c.To.RoadId))||e is SpeedLimit r&&junction.Arms.Contains(r.RoadId));
        public static JunctionProposal Move(MapDocument map,Junction junction,LaneEndpoint socket,WorldPoint destination,LaneEndpoint target=null,RoadSpatialIndex spatial=null)
        {
            if(socket.End!=RoadEnd.End||!junction.Arms.Contains(socket.RoadId))throw new ArgumentException("Przeciągnij zewnętrzny zaczep wlotu.");
            var source=(Road)map.Entities[socket.RoadId];var frame=new RoadEndpointEditing.EndFrame(source,RoadEnd.End);var picked=frame.Port(socket.LaneId);
            if(map.Entities.Values.OfType<LaneConnection>().Any(c=>c.From.RoadId==source.Id||c.To.RoadId==source.Id))throw new ArgumentException("Ten wlot jest już podłączony. Wybierz wolny wlot.");
            var settings=junction.Settings;var centre=junction.Centre;int index=junction.Arms.ToList().IndexOf(source.Id);bool attached=HasAttachments(map,junction);
            if(target!=null)
            {
                if(junction.Arms.Contains(target.RoadId))throw new ArgumentException("Nie łącz wlotu z tym samym skrzyżowaniem.");
                RoadEndpointEditing.CheckAvailable(map,source.Id,RoadEnd.End,target);
                var road=(Road)map.Entities[target.RoadId];var tf=new RoadEndpointEditing.EndFrame(road,target.End);destination=tf.Port(target.LaneId);
                var own=source.Lanes[frame.Index(socket.LaneId)];var other=road.Lanes[tf.Index(target.LaneId)];
                bool exit=own.Direction==LaneDirection.AlongAlignment,otherExit=(other.Direction==LaneDirection.AlongAlignment)==(target.End==RoadEnd.End);
                if(exit==otherExit||(own.Access&other.Access)==VehicleAccess.None)throw new ArgumentException("Połącz wyjście z wejściem o zgodnym dostępie.");
                var desired=tf.Tangent*(target.End==RoadEnd.End?-1:1);var delta=Vector3d.Between(picked,destination);
                double along=Vector3d.Dot(delta,frame.Tangent),side=Vector3d.Dot(delta,frame.Right);double length=settings.Approaches[index].Length+along;
                if(!settings.BoundaryDriven&&Vector3d.Dot(frame.Tangent,desired)>1-1e-10&&Math.Abs(side)<0.001&&Math.Abs(delta.Y)<0.001&&length>=JunctionApproach.SocketLength&&length<=500)
                    settings=settings.WithApproach(index,settings.Approaches[index].With(length:length));
                else
                {
                    if(attached)
                    {
                        var right=new Vector3d(desired.Z,0,-desired.X);var end=(right*-frame.Section.Centre(frame.Index(socket.LaneId))).AddTo(destination);var start=(desired*-settings.Approaches[index].Length).AddTo(end);
                        double yaw=settings.YawDegrees*Math.PI/180,angle=Math.Atan2(desired.Z,desired.X)-yaw;var deltaStart=Vector3d.Between(centre,settings.BoundaryDriven?end:start);double x=Math.Cos(yaw)*deltaStart.X+Math.Sin(yaw)*deltaStart.Z,z=-Math.Sin(yaw)*deltaStart.X+Math.Cos(yaw)*deltaStart.Z;var a=settings.Approaches[index];
                        if(Math.Abs(start.Y-settings.Height)>0.001)throw new ArgumentException("Podłączenie na innej wysokości wymaga drogi najazdowej.");
                        double distance=Math.Max(8,Math.Min(200,Vector3d.Dot(deltaStart,desired)));
                        settings=settings.WithApproach(index,a.With(angle:angle*180/Math.PI,distance:distance,offsetX:x-Math.Cos(angle)*distance,offsetZ:z-Math.Sin(angle)*distance));
                    }
                    else
                    {
                        double rotation=Math.Atan2(frame.Tangent.X*desired.Z-frame.Tangent.Z*desired.X,Vector3d.Dot(frame.Tangent,desired));
                        var offset=Vector3d.Between(centre,picked);double x=Math.Cos(rotation)*offset.X-Math.Sin(rotation)*offset.Z,z=Math.Sin(rotation)*offset.X+Math.Cos(rotation)*offset.Z;
                        centre=new WorldPoint(destination.X-x,destination.Y,destination.Z-z);settings=settings.WithGlobal(yaw:settings.YawDegrees+rotation*180/Math.PI,height:destination.Y);
                    }
                }
            }
            else
            {
                var delta=Vector3d.Between(picked,destination);
                if(attached)
                {
                    if(Math.Abs(Vector3d.Dot(delta,frame.Right))>0.001||Math.Abs(delta.Y)>0.001)throw new ArgumentException("Wolny wlot podłączonego węzła prowadź wzdłuż jego osi.");
                    settings=settings.WithApproach(index,settings.Approaches[index].With(length:settings.Approaches[index].Length+Vector3d.Dot(delta,frame.Tangent)));
                }
                else centre=delta.AddTo(centre);
            }
            var proposal=JunctionGenerator.Create(map,centre,settings,junction,spatial:spatial,preserveAttachments:true);
            if(!proposal.Valid)return proposal;
            if(target!=null)
            {
                var updated=proposal.Roads.Single(r=>r.Id==source.Id);var next=new RoadEndpointEditing.EndFrame(updated,RoadEnd.End);var targetFrame=new RoadEndpointEditing.EndFrame((Road)map.Entities[target.RoadId],target.End);
                if(Vector3d.Between(next.Port(socket.LaneId),targetFrame.Port(target.LaneId)).Length>0.001)throw new ArgumentException("Zaczepy nie pokrywają się po dopasowaniu.");
                RoadEndpointEditing.CheckGroupAvailable(map,updated,RoadEnd.End,(Road)map.Entities[target.RoadId],target.End);
            }
            return proposal;
        }
    }
}
