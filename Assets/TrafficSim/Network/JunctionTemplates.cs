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
        public static JunctionSettings CreateBoundary(int index,JunctionSettings basis=null)
        {
            var settings=Create(index,basis);var round=settings.Roundabout;
            var approaches=settings.Approaches.Select(a=>a.With(distance:round==null?settings.HalfWidth:round.OuterRadius+2.25,offsetX:0,offsetZ:0,length:JunctionApproach.SocketLength));
            return new JunctionSettings(settings.Radius,settings.ApproachLength,settings.LaneWidth,settings.LanesPerDirection,settings.YawDegrees,settings.Height,approaches,round,true);
        }
        public static JunctionSettings Create(int index,JunctionSettings basis=null)
        {
            if(index<0||index>=Names.Length)throw new ArgumentOutOfRangeException(nameof(index));basis??=new JunctionSettings();
            var angles=index==1||index>=3?new[]{180.0,0,270,90}:new[]{180.0,0,270};var round=index>=3?(basis.Roundabout??new RoundaboutSettings()).With(lanes:index==4?2:1):null;int lanes=index==4?2:1;
            return basis.WithRoundabout(round).WithApproaches(angles.Select((angle,i)=>new JunctionApproach(angle,distance:round==null?13:round.OuterRadius+2,incoming:lanes,outgoing:lanes,laneWidth:index==2&&i==2?2.75:3.5)));
        }
    }
}
