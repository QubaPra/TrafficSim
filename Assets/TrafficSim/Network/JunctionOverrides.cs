using System;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>Control offsets relative to automatically fitted corners, in the unrotated junction frame.</summary>
    public sealed class JunctionCorner
    {
        public EntityId FromArm { get; }
        public EntityId ToArm { get; }
        public Point2d First { get; }
        public Point2d Second { get; }
        public JunctionCorner(EntityId from,EntityId to,Point2d first,Point2d second)
        {
            if(from.IsEmpty||to.IsEmpty||from==to)throw new ArgumentException("Niepoprawne ramiona narożnika.");
            foreach(double v in new[]{first.X,first.Y,second.X,second.Y})if(Math.Abs(Measurements.Finite(v,"corner"))>100)throw new ArgumentException("Przesunięcie uchwytu narożnika: maksymalnie 100 m.");
            FromArm=from;ToArm=to;First=first;Second=second;
        }
    }
    public static class JunctionPathEditing
    {
        public static ReferenceAlignment Retarget(ReferenceAlignment path,WorldPoint start,WorldPoint end,Vector3d incoming,Vector3d outgoing,Junction previous,WorldPoint centre,JunctionSettings settings)
        {
            double rotation=(settings.YawDegrees-previous.Settings.YawDegrees)*Math.PI/180;
            WorldPoint Transform(WorldPoint point)
            {var d=Vector3d.Between(previous.Centre,point);return new WorldPoint(centre.X+Math.Cos(rotation)*d.X-Math.Sin(rotation)*d.Z,centre.Y+d.Y,centre.Z+Math.Sin(rotation)*d.X+Math.Cos(rotation)*d.Z);}
            var segments=new System.Collections.Generic.List<AlignmentSegment>();
            foreach(var s in path.Segments)segments.Add(s.Kind==SegmentKind.Line?AlignmentSegment.Line(Transform(s.Start),Transform(s.End)):AlignmentSegment.Bezier(Transform(s.Start),Transform(s.Control1),Transform(s.Control2),Transform(s.End)));
            var alignment=RoadEndpointEditing.PromoteEnds(new ReferenceAlignment(segments));var first=alignment.Segments[0];var last=alignment.Segments[alignment.Segments.Count-1];
            double a=Vector3d.Between(first.Start,first.Control1).Length,b=Vector3d.Between(last.Control2,last.End).Length;
            alignment=AlignmentEditing.Move(alignment,0,ControlKind.Start,start);alignment=AlignmentEditing.Move(alignment,alignment.Segments.Count-1,ControlKind.End,end);
            alignment=AlignmentEditing.Move(alignment,0,ControlKind.Control1,(incoming*a).AddTo(start),TangentMode.Free);
            return AlignmentEditing.Move(alignment,alignment.Segments.Count-1,ControlKind.Control2,(outgoing*-b).AddTo(end),TangentMode.Free);
        }
    }
}
