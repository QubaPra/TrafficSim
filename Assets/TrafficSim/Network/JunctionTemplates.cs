using System;
using System.Linq;

namespace TrafficSim.Network
{
    /// <summary>Initial values for the same editable junction model, never separate node types.</summary>
    public static class JunctionTemplates
    {
        public static readonly string[] Names={"T · trzy wloty","X · cztery wloty","Wjazd lokalny"};
        public static JunctionSettings Create(int index,JunctionSettings basis=null)
        {
            if(index<0||index>=Names.Length)throw new ArgumentOutOfRangeException(nameof(index));basis??=new JunctionSettings();
            var angles=index==1?new[]{180.0,0,270,90}:new[]{180.0,0,270};
            return basis.WithApproaches(angles.Select((angle,i)=>new JunctionApproach(angle,distance:18,incoming:1,outgoing:1,laneWidth:index==2&&i==2?2.75:3.5)));
        }
    }
}
