using System;
using System.Linq;

namespace TrafficSim.Network
{
    /// <summary>Initial values for the same editable junction model, never separate node types.</summary>
    public static class JunctionTemplates
    {
        public static readonly string[] Names={"T · trzy wloty","X · cztery wloty","Wjazd lokalny","Rondo · jeden pas","Rondo · dwa pasy"};
        public static JunctionSettings RegularBoundary(JunctionSettings settings)
        {
            if(settings.Roundabout!=null)throw new ArgumentException("Układ wielokąta dotyczy zwykłego skrzyżowania.");
            int count=settings.Approaches.Count;double half=settings.HalfWidth;
            double apothem=count==3?half:half/Math.Tan(Math.PI/count);
            var angles=count==3?new[]{180d,0,270}:count==4?new[]{180d,0,270,90}:Enumerable.Range(0,count).Select(i=>(180+i*360d/count)%360).ToArray();
            var available=angles.ToList();
            var approaches=settings.Approaches.Select(a=>
            {
                double bearing=Math.Atan2(Math.Sin(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetZ,Math.Cos(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetX)*180/Math.PI;
                double angle=available.OrderBy(v=>Math.Abs((v-bearing+540)%360-180)).First();available.Remove(angle);
                return a.With(angle:angle,distance:apothem,length:JunctionApproach.SocketLength,offsetX:0,offsetZ:0);
            }).ToArray();
            return new JunctionSettings(settings.Radius,settings.ApproachLength,settings.LaneWidth,settings.LanesPerDirection,settings.YawDegrees,settings.Height,approaches,null,true);
        }
        public static JunctionSettings RoundBoundary(JunctionSettings settings)
        {
            var old=settings.Roundabout??throw new ArgumentException("Brakuje obwiedni ronda.");int count=settings.Approaches.Count;
            var angles=count==3?new[]{180d,0,270}:count==4?new[]{180d,0,270,90}:Enumerable.Range(0,count).Select(i=>(180+i*360d/count)%360).ToArray();
            double apron=old.LaneWidth*.2,radius=Math.Max(.5,settings.HalfWidth*.75),offset=apron+old.LaneWidth*old.LaneCount;
            double half=settings.Approaches.Max(a=>(a.Incoming+a.Outgoing)*a.LaneWidth/2);radius=Math.Max(radius,half/Math.Sin(Math.PI/(count==3?4:count))+.25-offset);
            var round=new RoundaboutSettings(radius,old.LaneWidth,apron,.04,old.Shoulder,VehicleAccess.All,old.LaneCount,automaticShape:true,flushPorts:true);
            double reach=Math.Sqrt((radius+offset)*(radius+offset)-half*half);
            var available=angles.ToList();var approaches=settings.Approaches.Select(a=>{double angle=available.OrderBy(v=>Math.Abs((v-a.AngleDegrees+540)%360-180)).First();available.Remove(angle);return a.With(angle:angle,distance:reach,offsetX:0,offsetZ:0,length:JunctionApproach.SocketLength);}).ToArray();
            return FlushRoundabout(new JunctionSettings(settings.Radius,settings.ApproachLength,settings.LaneWidth,settings.LanesPerDirection,settings.YawDegrees,settings.Height,approaches,round,true),default);
        }
        public static JunctionSettings FlushRoundabout(JunctionSettings settings,TrafficSim.Core.WorldPoint centre)
        {
            var r=settings.Roundabout.With(automatic:true,flush:true);var curve=new RoundaboutCurve(r.IslandRadius,r.Shape,settings.YawDegrees);double yaw=settings.YawDegrees*Math.PI/180,c=Math.Cos(yaw),s=Math.Sin(yaw);
            var approaches=settings.Approaches.Select(a=>
            {
                var mouth=curve.Mouth((a.AngleDegrees+settings.YawDegrees)*Math.PI/180,(a.Incoming+a.Outgoing)*a.LaneWidth,r.ApronWidth+r.LaneWidth*r.LaneCount);
                double angle=Math.Atan2(mouth.normal.Z,mouth.normal.X)-yaw,x=c*mouth.point.X+s*mouth.point.Y,z=-s*mouth.point.X+c*mouth.point.Y;
                return a.With(angle:angle*180/Math.PI,offsetX:x-Math.Cos(angle)*a.Distance,offsetZ:z-Math.Sin(angle)*a.Distance);
            });
            return settings.WithRoundabout(r).WithApproaches(approaches);
        }
        public static JunctionSettings CreateBoundary(int index,JunctionSettings basis=null)
        {
            var settings=Create(index,basis);var round=settings.Roundabout;
            var approaches=settings.Approaches.Select(a=>a.With(distance:round==null?settings.HalfWidth:round.OuterRadius+2.25,offsetX:0,offsetZ:0,length:JunctionApproach.SocketLength));
            var result=new JunctionSettings(settings.Radius,settings.ApproachLength,settings.LaneWidth,settings.LanesPerDirection,settings.YawDegrees,settings.Height,approaches,round,true);return round==null?result:RoundBoundary(result);
        }
        public static JunctionSettings Create(int index,JunctionSettings basis=null)
        {
            if(index<0||index>=Names.Length)throw new ArgumentOutOfRangeException(nameof(index));basis??=new JunctionSettings();
            var angles=index==1||index>=3?new[]{180.0,0,270,90}:new[]{180.0,0,270};var round=index>=3?(basis.Roundabout??new RoundaboutSettings()).With(lanes:index==4?2:1):null;int lanes=index==4?2:1;
            return basis.WithRoundabout(round).WithApproaches(angles.Select((angle,i)=>new JunctionApproach(angle,distance:round==null?13:round.OuterRadius+2,incoming:lanes,outgoing:lanes,laneWidth:index==2&&i==2?2.75:3.5)));
        }
    }
}
