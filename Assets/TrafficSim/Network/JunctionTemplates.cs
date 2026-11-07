using System;
using System.Linq;

namespace TrafficSim.Network
{
    /// <summary>Initial values for the same editable junction model, never separate node types.</summary>
    public static class JunctionTemplates
    {
        public static readonly string[] Names={
            "T · trzy wloty",
            "X · cztery wloty",
            "Wjazd lokalny",
            "Rondo · jeden pas",
            "Rondo · dwa pasy",
            "Rondo · mini",
            "Rondo · owalne",
            "Rondo · zaokrąglony kwadrat",
            "Rondo · turbinowe (2 kierunki)",
            "Rondo · turbinowe gwiazdka (4 kierunki)",
            "Rondo · rozbudowane (3 pasy)"
        };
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
            if(old.SplitterIslands)
            {
                settings=settings.WithApproaches(settings.Approaches.Select(a=>
                    a.Incoming>0&&a.Outgoing>0&&a.SplitterWidth<=0.1
                        ? a.With(splitterWidth:old.SplitterWidth,splitterLength:old.SplitterLength,splitterKind:old.SplitterKind,deflection:a.DeflectionDegrees!=0?a.DeflectionDegrees:old.ApproachDeflection)
                        : a));
            }
            var angles=count==3?new[]{180d,0,270}:count==4?new[]{180d,0,270,90}:Enumerable.Range(0,count).Select(i=>(180+i*360d/count)%360).ToArray();
            double apron=old.LaneWidth*.2,radius=Math.Max(.5,settings.HalfWidth*.75),offset=apron+old.LaneWidth*old.LaneCount;
            double half=settings.Approaches.Max(a=>((a.Incoming+a.Outgoing)*a.LaneWidth+(a.HasSplitterIsland?a.SplitterWidth:0))/2);
            double minFactor=old.SplitterIslands||settings.Approaches.Any(a=>a.HasSplitterIsland)?0.62:1.0;
            radius=Math.Max(old.IslandRadius,Math.Max(radius,half/Math.Sin(Math.PI/(count==3?4:count)*minFactor)+.25-offset));
            var round=new RoundaboutSettings(radius,old.LaneWidth,apron,.04,old.Shoulder,VehicleAccess.All,old.LaneCount,old.Shape,automaticShape:true,flushPorts:true,transitCorridor:old.TransitCorridor,splitterIslands:old.SplitterIslands,splitterWidth:old.SplitterWidth,splitterLength:old.SplitterLength,splitterKind:old.SplitterKind,approachDeflection:old.ApproachDeflection,turbineSeparators:old.TurbineSeparators,turbineSeparatorKind:old.TurbineSeparatorKind,controlMode:old.ControlMode);
            double reach=Math.Sqrt((radius+offset)*(radius+offset)-half*half);
            var available=angles.ToList();var approaches=settings.Approaches.Select(a=>{double angle=available.OrderBy(v=>Math.Abs((v-a.AngleDegrees+540)%360-180)).First();available.Remove(angle);return a.With(angle:angle,distance:reach,offsetX:0,offsetZ:0,length:JunctionApproach.SocketLength);}).ToArray();
            return FlushRoundabout(new JunctionSettings(settings.Radius,settings.ApproachLength,settings.LaneWidth,settings.LanesPerDirection,settings.YawDegrees,settings.Height,approaches,round,true),default);
        }
        public static JunctionSettings FlushRoundabout(JunctionSettings settings,TrafficSim.Core.WorldPoint centre)
        {
            var r=settings.Roundabout.With(automatic:true,flush:true);var curve=new RoundaboutCurve(r.IslandRadius,r.Shape,settings.YawDegrees);double yaw=settings.YawDegrees*Math.PI/180,c=Math.Cos(yaw),s=Math.Sin(yaw);
            var approaches=settings.Approaches.Select(a=>
            {
                double width=(a.Incoming+a.Outgoing)*a.LaneWidth+(a.HasSplitterIsland?a.SplitterWidth:0);
                var mouth=curve.Mouth((a.AngleDegrees+settings.YawDegrees)*Math.PI/180,width,r.ApronWidth+r.LaneWidth*r.LaneCount);
                double normalAngle=Math.Atan2(mouth.normal.Z,mouth.normal.X)-yaw,angle=normalAngle-(a.DeflectionDegrees*Math.PI/180),x=c*mouth.point.X+s*mouth.point.Y,z=-s*mouth.point.X+c*mouth.point.Y;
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
            var angles=index==1||index>=3?new[]{180.0,0,270,90}:new[]{180.0,0,270};
            RoundaboutSettings round=null;
            if(index==3||index==4)round=(basis.Roundabout??new RoundaboutSettings()).With(lanes:index==4?2:1);
            else if(index==5)round=new RoundaboutSettings(islandRadius:1.5,apronWidth:3.5,apronAccess:VehicleAccess.All,laneCount:1,shape:RoundaboutShape.Circle());
            else if(index==6)round=new RoundaboutSettings(islandRadius:10,laneCount:1,shape:RoundaboutShape.Oval(1.35,1));
            else if(index==7)round=new RoundaboutSettings(islandRadius:10,laneCount:1,shape:RoundaboutShape.RoundedSquare(0.85));
            else if(index==8)round=new RoundaboutSettings(islandRadius:14,laneCount:2,shape:RoundaboutShape.TurboStar(2,0.28),turbineSeparators:true);
            else if(index==9)round=new RoundaboutSettings(islandRadius:14,laneCount:2,shape:RoundaboutShape.TurboStar(4,0.28),turbineSeparators:true);
            else if(index==10)round=new RoundaboutSettings(islandRadius:18,laneCount:3,shape:RoundaboutShape.RoundedSquare(0.55));
            return basis.WithRoundabout(round).WithApproaches(angles.Select((angle,i)=>
            {
                int lanes=index==4||index==8||index==9?2:index==10?3:1;
                double dist=round==null?13:index<=4?round.OuterRadius+2:round.OuterRadius+4.5;
                return new JunctionApproach(angle,distance:dist,incoming:lanes,outgoing:lanes,laneWidth:index==2&&i==2?2.75:3.5);
            }));
        }
    }
}
