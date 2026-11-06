using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum RoundaboutShapeKind { Circle, Oval, RoundedSquare, TurboStar }

    public sealed class RoundaboutShape
    {
        public double AxisX { get; }
        public double AxisZ { get; }
        public double Rotation { get; }
        public double Squareness { get; }
        public int TurboArms { get; }
        public double TurboStep { get; }
        public IReadOnlyList<double> Radii { get; }
        public RoundaboutShapeKind Kind => TurboArms > 0 ? RoundaboutShapeKind.TurboStar : Squareness > 1e-6 ? RoundaboutShapeKind.RoundedSquare : AxisX == 1 && AxisZ == 1 && Radii.All(r => r == 1) ? RoundaboutShapeKind.Circle : RoundaboutShapeKind.Oval;
        public bool IsCircle => AxisX == 1 && AxisZ == 1 && Squareness == 0 && TurboArms == 0 && Radii.All(r => r == 1);
        public double MaximumScale => Math.Max(AxisX, AxisZ) * Radii.Max() * Math.Pow(1 - 0.36 * Squareness, -0.25);
        public RoundaboutShape(double axisX=1,double axisZ=1,double rotation=0,IEnumerable<double> radii=null,double squareness=0,int turboArms=0,double turboStep=0)
        {
            var values=(radii??Enumerable.Repeat(1.0,8)).ToArray();
            if(Measurements.Finite(axisX,"axisX")<0.5||axisX>3||Measurements.Finite(axisZ,"axisZ")<0.5||axisZ>3||values.Length!=8||values.Any(r=>Measurements.Finite(r,"radius")<0.5||r>2))throw new ArgumentException("Kształt ronda: skala osi 0,5–3; osiem wag promienia 0,5–2.");
            if(Measurements.Finite(squareness,"squareness")<0||squareness>1)throw new ArgumentException("Zaokrąglony kwadrat wymaga współczynnika 0–1.");
            if(turboArms!=0&&turboArms!=2&&turboArms!=4)throw new ArgumentException("Wyspa turbinowa obsługuje 0, 2 lub 4 ramiona.");
            double step=turboArms==0?0:turboStep==0?0.28:Measurements.Finite(turboStep,"turboStep");
            if(turboArms>0&&(step<0.05||step>0.45))throw new ArgumentException("Uskok wyspy turbinowej musi mieścić się w zakresie 0,05–0,45.");
            AxisX=axisX;AxisZ=axisZ;Rotation=(Measurements.Finite(rotation,"rotation")%360+360)%360;Squareness=squareness;TurboArms=turboArms;TurboStep=step;Radii=Array.AsReadOnly(values);
        }
        public static RoundaboutShape Circle()=>new RoundaboutShape();
        public static RoundaboutShape Oval(double axisX=1.35,double axisZ=1,double rotation=0,IEnumerable<double> radii=null)=>new RoundaboutShape(axisX,axisZ,rotation,radii);
        public static RoundaboutShape RoundedSquare(double squareness=0.85,double rotation=0,double axisX=1,double axisZ=1)=>new RoundaboutShape(axisX,axisZ,rotation,squareness:squareness);
        public static RoundaboutShape TurboStar(int arms=2,double step=0.28,double rotation=0,double axisX=1,double axisZ=1)=>new RoundaboutShape(axisX,axisZ,rotation,turboArms:arms,turboStep:step);
        public RoundaboutShape With(double? x=null,double? z=null,double? rotation=null,double? squareness=null,int? turboArms=null,double? turboStep=null)=>new RoundaboutShape(x??AxisX,z??AxisZ,rotation??Rotation,Radii,squareness??Squareness,turboArms??TurboArms,turboStep??TurboStep);
        public RoundaboutShape WithPoint(int index,double value)
        {if(index<0||index>=8)throw new ArgumentOutOfRangeException(nameof(index));return new RoundaboutShape(AxisX,AxisZ,Rotation,Radii.Select((v,i)=>i==index?value:v),Squareness,TurboArms,TurboStep);}
        public double IslandFactor(double theta)
        {
            if(TurboArms==0)return 1;
            double u=((theta*TurboArms/(2*Math.PI))%1+1)%1;
            if(u<=0.82)return 1-TurboStep*(1-u/0.82);
            double w=(u-0.82)/0.18;return 1-TurboStep*w*w*(3-2*w);
        }
        public (double r,double d,double dd) Radial(double theta)
        {
            double u=theta*4/Math.PI;int index=(int)Math.Floor(u);double t=u-index,q=1-t;double A=Radii[(index%8+15)%8],B=Radii[(index%8+8)%8],C=Radii[(index%8+9)%8],D=Radii[(index%8+10)%8],f=4/Math.PI;
            double b=(A*q*q*q+B*(3*t*t*t-6*t*t+4)+C*(-3*t*t*t+3*t*t+3*t+1)+D*t*t*t)/6;
            double db=(-A*q*q/2+B*(1.5*t*t-2*t)+C*(-1.5*t*t+t+0.5)+D*t*t/2)*f;
            double ddb=(A*q+B*(3*t-2)+C*(1-3*t)+D*t)*f*f;
            if(Squareness<=1e-9)return(b,db,ddb);
            double k=0.36*Squareness,c4=Math.Cos(4*theta),s4=Math.Sin(4*theta),g=1-0.5*k*(1-c4),dg=-2*k*s4,ddg=-8*k*c4;
            double s=Math.Pow(g,-0.25),ds=-0.25*s/g*dg,dds=(0.3125*dg*dg/(g*g)-0.25*ddg/g)*s;
            return(b*s,db*s+b*ds,ddb*s+2*db*ds+b*dds);
        }
        internal Point2d Rebase(Point2d point,double oldRadius,RoundaboutShape target,double newRadius)
        {
            double a=Rotation*Math.PI/180,x=(Math.Cos(a)*point.X+Math.Sin(a)*point.Y)/AxisX,z=(-Math.Sin(a)*point.X+Math.Cos(a)*point.Y)/AxisZ;
            double theta=Math.Atan2(z,x),fraction=Math.Sqrt(x*x+z*z)/(oldRadius*Radial(theta).r*IslandFactor(theta));var next=new RoundaboutCurve(newRadius,target).At(theta,0).point;
            double scale=fraction*target.IslandFactor(theta);return new Point2d(next.X*scale,next.Y*scale);
        }
    }

    /// <summary>Convex C2 radial spline, affine ellipse, and metric parallel curves. No rendering dependencies.</summary>
    public sealed class RoundaboutCurve
    {
        private readonly double radius,rotation;private readonly RoundaboutShape shape;
        public RoundaboutCurve(double radius,RoundaboutShape shape,double yaw=0){this.radius=radius;this.shape=shape;rotation=(shape.Rotation+yaw)*Math.PI/180;}
        public RoundaboutCurve(JunctionSettings settings):this(settings.Roundabout.IslandRadius,settings.Roundabout.Shape,settings.YawDegrees){}
        public (Point2d point,Vector3d derivative,double curvature) At(double theta,double offset)
        {
            var v=shape.Radial(theta);double r=radius*v.r,d=radius*v.d,dd=radius*v.dd,c=Math.Cos(theta),s=Math.Sin(theta);
            double x=shape.AxisX*r*c,z=shape.AxisZ*r*s,dx=shape.AxisX*(d*c-r*s),dz=shape.AxisZ*(d*s+r*c),ddx=shape.AxisX*(dd*c-2*d*s-r*c),ddz=shape.AxisZ*(dd*s+2*d*c-r*s),speed=Math.Sqrt(dx*dx+dz*dz);
            double curvature=(dx*ddz-dz*ddx)/(speed*speed*speed);x+=offset*dz/speed;z-=offset*dx/speed;double factor=1+offset*curvature,ca=Math.Cos(rotation),sa=Math.Sin(rotation);
            return (new Point2d(ca*x-sa*z,sa*x+ca*z),new Vector3d((ca*dx-sa*dz)*factor,0,(sa*dx+ca*dz)*factor),curvature/factor);
        }
        public double ParameterAtAngle(double angle,double offset)
        {
            double target=angle-rotation;if(shape.IsCircle)return target;double low=target-Math.PI,high=target+Math.PI;
            for(int i=0;i<38;i++)
            {
                double mid=(low+high)/2;var p=At(mid,offset).point;double a=Math.Atan2(p.Y,p.X)-rotation;while(a-mid>Math.PI)a-=2*Math.PI;while(a-mid< -Math.PI)a+=2*Math.PI;
                if(a<target)low=mid;else high=mid;
            }
            return (low+high)/2;
        }
        public double ParameterAtNormal(double angle)
        {
            double target=angle-rotation,low=target-Math.PI,high=target+Math.PI;
            for(int i=0;i<38;i++)
            {
                double mid=(low+high)/2;var tangent=At(mid,0).derivative;double a=Math.Atan2(-tangent.X,tangent.Z)-rotation;
                while(a-mid>Math.PI)a-=2*Math.PI;while(a-mid< -Math.PI)a+=2*Math.PI;
                if(a<target)low=mid;else high=mid;
            }
            return(low+high)/2;
        }
        public (Point2d point,Vector3d normal) Mouth(double normalAngle,double width,double offset)
        {
            double middle=ParameterAtNormal(normalAngle),lo=0,hi=Math.PI/2;
            double Span(double d){var a=At(middle-d,offset).point;var b=At(middle+d,offset).point;return Math.Sqrt((b.X-a.X)*(b.X-a.X)+(b.Y-a.Y)*(b.Y-a.Y));}
            if(Span(hi)<width-.001)throw new ArgumentException("Przekrój wlotu nie mieści się na obwodzie.");
            for(int i=0;i<36;i++){double d=(lo+hi)/2;if(Span(d)<width)lo=d;else hi=d;}
            var left=At(middle-(lo+hi)/2,offset).point;var right=At(middle+(lo+hi)/2,offset).point;
            var normal=new Vector3d(right.Y-left.Y,0,left.X-right.X).Normalized;var expected=At(middle,offset).derivative;
            if(Vector3d.Dot(normal,new Vector3d(expected.Z,0,-expected.X))<0)normal=normal*-1;
            return(new Point2d((left.X+right.X)/2,(left.Y+right.Y)/2),normal);
        }
        public bool Contains(Point2d point,double offset)
        {double a=Math.Atan2(point.Y,point.X);var p=At(ParameterAtAngle(a,offset),offset).point;return point.X*point.X+point.Y*point.Y<p.X*p.X+p.Y*p.Y;}
        public ReferenceAlignment Alignment(WorldPoint centre,double offset,double from,double to)
        {
            if(shape.IsCircle)return RoundaboutGenerator.Arc(centre,radius+offset,from+rotation,to+rotation);
            var parts=new List<AlignmentSegment>();
            WorldPoint Point(Point2d p)=>new WorldPoint(centre.X+p.X,0,centre.Z+p.Y);
            void Add(double a,double b,int depth)
            {
                var x=At(a,offset);var y=At(b,offset);double h=(b-a)/3;var start=Point(x.point);var end=Point(y.point);
                var segment=AlignmentSegment.Bezier(start,(x.derivative*h).AddTo(start),(y.derivative*-h).AddTo(end),end);bool fits=true;
                foreach(double t in new[]{0.25,0.5,0.75})if(Vector3d.Between(CurveMath.Evaluate(segment,t),Point(At(a+(b-a)*t,offset).point)).HorizontalLength>0.0005){fits=false;break;}
                if(!fits){if(depth>=8)throw new ArgumentException("Kształt ronda przekracza dokładność krzywej.");Add(a,(a+b)/2,depth+1);Add((a+b)/2,b,depth+1);}else parts.Add(segment);
            }
            double at=from;
            while(at<to-1e-10){double next=Math.Min(to,Math.Min(at+Math.PI/24,(Math.Floor(at/(Math.PI/4)+1e-9)+1)*Math.PI/4));Add(at,next,0);at=next;}
            return new ReferenceAlignment(parts);
        }
        public IReadOnlyList<Point2d> Contour(double offset)
        {
            if(shape.IsCircle)return RoundaboutGenerator.Circle(radius+offset);
            var table=AlignmentTable.Build(Alignment(default,offset,0,2*Math.PI),tolerance:new GeometryToleranceProfile(0.001,0.4));return Array.AsReadOnly(table.Samples.Take(table.Samples.Count-1).Select(s=>new Point2d(s.Point.X,s.Point.Z)).ToArray());
        }
        internal IReadOnlyList<Point2d> IslandContour(double offset)=>Array.AsReadOnly(Enumerable.Range(0,128).Select(i=>
        {
            double theta=i*2*Math.PI/128;var p=At(theta,offset).point;
            if(offset>1e-6||shape.TurboArms==0)return p;
            double factor=shape.IslandFactor(theta);return new Point2d(p.X*factor,p.Y*factor);
        }).ToArray());
        internal void Validate(double innermostOffset,double minimumRadius=6.5)
        {
            if(shape.IsCircle)return;
            for(int i=0;i<512;i++)
            {
                var sample=At(i*2*Math.PI/512,0);double length=Math.Sqrt(sample.point.X*sample.point.X+sample.point.Y*sample.point.Y);
                if(length<0.5||sample.curvature<=0.000001)throw new ArgumentException("Obwiednia wymaga gładkiego wypukłego kształtu bez wcięć; wyspa ma co najmniej 1 m szerokości.");
                if(1/sample.curvature+innermostOffset<minimumRadius+.01)throw new ArgumentException("Za ciasny kształt obwiedni: promień najciaśniejszego pasa musi wynosić co najmniej 6,5 m. Powiększ wyspę lub pierścień, albo złagodź kształt.");
            }
        }
        internal void ValidateAxis(ReferenceAlignment actual,WorldPoint centre,double offset)
        {
            var first=actual.Segments[0].Start;var last=actual.Segments.Last().End;double a=ParameterAtAngle(Math.Atan2(first.Z-centre.Z,first.X-centre.X),offset),b=ParameterAtAngle(Math.Atan2(last.Z-centre.Z,last.X-centre.X),offset);while(b<=a)b+=2*Math.PI;
            var expected=Alignment(centre,offset,a,b);if(expected.Segments.Count!=actual.Segments.Count)throw new ArgumentException("Zmieniono oś obwiedni poza modelem kształtu ronda.");
            for(int i=0;i<actual.Segments.Count;i++)
            {var x=actual.Segments[i];var y=expected.Segments[i];if(new[]{Vector3d.Between(x.Start,y.Start).Length,Vector3d.Between(x.End,y.End).Length,Vector3d.Between(x.Control1,y.Control1).Length,Vector3d.Between(x.Control2,y.Control2).Length}.Max()>0.002)throw new ArgumentException("Oś obwiedni nie pasuje do kształtu ronda.");}
        }
    }
}
