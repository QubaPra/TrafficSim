using System;
using System.Linq;

namespace TrafficSim.Network
{
    /// <summary>Initial values for the same editable junction model, never separate node types.</summary>
    public static class JunctionTemplates
    {
        public static readonly string[] Names={"T · trzy wloty","X · cztery wloty","Wjazd lokalny","Rondo · jeden pas","Rondo · dwa pasy"};
        public static JunctionSettings Create(int index,JunctionSettings basis=null)
        {
            if(index<0||index>=Names.Length)throw new ArgumentOutOfRangeException(nameof(index));basis??=new JunctionSettings();
            var angles=index==1||index>=3?new[]{180.0,0,270,90}:new[]{180.0,0,270};var round=index>=3?(basis.Roundabout??new RoundaboutSettings()).With(lanes:index==4?2:1):null;int lanes=index==4?2:1;
            return basis.WithRoundabout(round).WithApproaches(angles.Select((angle,i)=>new JunctionApproach(angle,distance:round==null?18:round.OuterRadius+12,incoming:lanes,outgoing:lanes,laneWidth:index==2&&i==2?2.75:3.5)));
        }
    }
}
