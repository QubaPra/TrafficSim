using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public readonly struct RoadVertex
    {
        public readonly WorldPoint Position;
        public readonly Vector3d Normal;
        public readonly double U, V;
        public readonly bool Yellow, Separator;
        public readonly LaneKind? Roadside;
        public RoadVertex(WorldPoint position, Vector3d normal, double u, double v, bool yellow = false, bool separator = false,LaneKind? roadside=null)
        { Position=position; Normal=normal; U=u; V=v; Yellow=yellow; Separator=separator; Roadside=roadside; }
    }
    public sealed class RoadGeometry
    {
        public AlignmentTable Axis { get; }
        public IReadOnlyList<RoadVertex> Vertices { get; }
        public IReadOnlyList<int> SurfaceTriangles { get; }
        public IReadOnlyList<int> MarkingTriangles { get; }
        public Bounds3 Bounds { get; }
        private RoadGeometry(AlignmentTable axis,List<RoadVertex> vertices,List<int> surface,List<int> markings)
        {
            Axis=axis; Vertices=vertices.AsReadOnly(); SurfaceTriangles=surface.AsReadOnly(); MarkingTriangles=markings.AsReadOnly();
            Bounds=new Bounds3(new WorldPoint(vertices.Min(v=>v.Position.X),vertices.Min(v=>v.Position.Y),vertices.Min(v=>v.Position.Z)),
                new WorldPoint(vertices.Max(v=>v.Position.X),vertices.Max(v=>v.Position.Y),vertices.Max(v=>v.Position.Z)));
        }
        public static RoadGeometry Build(Road road,GeometryToleranceProfile tolerance=null,CancellationToken cancellation=default,bool validateGeometry=true)
        {
            cancellation.ThrowIfCancellationRequested();
            if(road.Lanes.Count>64 || road.Lanes.Sum(l=>l.WidthProfile?.Keys.Count??0)>4096) throw new ArgumentException("Przekrój przekracza limit złożoności renderowania.");
            if(road.Lanes.Any(l=>!l.WidthMetres.Value.HasValue)) throw new ArgumentException("Określ szerokości wszystkich pasów przed generowaniem nawierzchni.");
            var axis=AlignmentTable.Build(road.Alignment,road.Elevation,tolerance,cancellation);
            axis=axis.RefineAtStations(RoadCrossSection.Breakpoints(road,axis.Length),cancellation);
            if((long)axis.Samples.Count*(8L*road.Lanes.Count+10)>1000000) throw new ArgumentException("Przekroczono budżet geometrii odcinka. Podziel długą drogę.");
            if(validateGeometry)RoadCrossSection.ValidateRelations(road,axis.Length);
            for(int i=1;validateGeometry && i<road.Alignment.Segments.Count;i++)
                if(Vector3d.Dot(CurveMath.Derivative(road.Alignment.Segments[i-1],1).Normalized,CurveMath.Derivative(road.Alignment.Segments[i],0).Normalized)<Math.Cos(Math.PI/180))
                    throw new ArgumentException("Odcinki osi wymagają zgodnych kierunków stycznych. Wygładź węzeł.");
            var sections=axis.Samples.Select(s=>RoadCrossSection.At(road,s.Station,axis.Length)).ToArray();
            var left=new List<WorldPoint>(); var right=new List<WorldPoint>(); var rights=new List<Vector3d>(); var normals=new List<Vector3d>();
            for(int row=0;row<axis.Samples.Count;row++)
            {
                cancellation.ThrowIfCancellationRequested();
                var sample=axis.Samples[row]; var section=sections[row];
                if(section.Width<0.5 || section.Width>200) throw new ArgumentException("Przekrój musi zachować co najmniej 0,5 m czynnej szerokości i nie przekraczać 200 m.");
                var lateral=new Vector3d(sample.Tangent.Z,0,-sample.Tangent.X).Normalized;
                var normal=Vector3d.Cross(sample.Tangent,lateral).Normalized; rights.Add(lateral); normals.Add(normal);
                left.Add((lateral*section.Boundaries[0]).AddTo(sample.Point)); right.Add((lateral*section.Boundaries[section.Boundaries.Length-1]).AddTo(sample.Point));
                int i=Math.Min((int)sample.Parameter,road.Alignment.Segments.Count-1); double t=sample.Parameter-i;
                var d=CurveMath.Derivative(road.Alignment.Segments[i],t); var dd=CurveMath.SecondDerivative(road.Alignment.Segments[i],t);
                double speed=d.HorizontalLength; double curvature=Math.Abs(d.X*dd.Z-d.Z*dd.X)/(speed*speed*speed);
                if(validateGeometry && curvature*Math.Max(Math.Abs(section.Boundaries[0]),Math.Abs(section.Boundaries[section.Boundaries.Length-1]))>=0.85)
                    throw new ArgumentException("Łuk jest zbyt ciasny dla tego przekroju drogi.");
            }
            var outline=left.Concat(right.AsEnumerable().Reverse()).Concat(new[]{left[0]}).ToArray();
            if(validateGeometry && (PolylineIntersections.HasSelfIntersection(axis.Samples.Select(s=>s.Point).ToArray(),false,cancellation:cancellation) ||
                PolylineIntersections.HasSelfIntersection(outline,true,cancellation:cancellation))) throw new ArgumentException("Nawierzchnia przecina samą siebie. Zmień przebieg osi.");
            var vertices=new List<RoadVertex>(); var surface=new List<int>(); var markings=new List<int>();
            AddRibbon(i=>sections[i].Boundaries[0],i=>sections[i].Boundaries[sections[i].Boundaries.Length-1],false,false,false,surface,null);
            Boundary(0,road.Lanes[0].Kind==LaneKind.Shoulder?BoundaryMarking.None:BoundaryMarking.Solid,true,null);
            for(int lane=0;lane<road.Lanes.Count;lane++)
            {
                int index=lane;
                Boundary(index+1,index==road.Lanes.Count-1?(road.Lanes[index].Kind==LaneKind.Shoulder?BoundaryMarking.None:BoundaryMarking.Solid):road.Lanes[index].RightMarking,index==road.Lanes.Count-1,i=>sections[i].Widths[index]>0.01);
                if(road.Lanes[index].Kind==LaneKind.Median)
                    AddRibbon(i=>sections[i].Boundaries[index]+0.03,i=>sections[i].Boundaries[index+1]-0.03,false,false,true,markings,i=>sections[i].Widths[index]>0.1);
                if(road.Lanes[index].IsRoadside)
                    AddRibbon(i=>sections[i].Boundaries[index]+0.03,i=>sections[i].Boundaries[index+1]-0.03,false,false,false,markings,i=>sections[i].Widths[index]>0.1,road.Lanes[index].Kind);
            }
            for(double s=18;s<axis.Length-6;s+=36)
            {
                int row=0; while(row+1<axis.Samples.Count && axis.Samples[row+1].Station<s) row++;
                for(int lane=0;lane<road.Lanes.Count;lane++)
                {
                    var definition=road.Lanes[lane]; var section=RoadCrossSection.At(road,s,axis.Length);
                    if(!definition.IsMotorLane || section.Widths[lane]<1.5) continue;
                    var point=axis.PointAt(axis.ParameterAtStation(s));
                    var tangent=axis.Samples[row].Tangent; var lateral=rights[row]; var normal=normals[row];
                    var centre=(lateral*section.Centre(lane)+normal*0.018).AddTo(point);
                    var forward=tangent*(definition.Direction==LaneDirection.AlongAlignment?1:-1);
                    var travelRight=Vector3d.Cross(normal,forward).Normalized; double scale=Math.Min(1,section.Widths[lane]/3.5);
                    WorldPoint Glyph(double r,double f)=>(travelRight*(r*scale)+forward*(f*scale)).AddTo(centre);
                    void Tri(WorldPoint a,WorldPoint b,WorldPoint c)
                    {
                        int start=vertices.Count;
                        vertices.Add(new RoadVertex(a,normal,1,s)); vertices.Add(new RoadVertex(b,normal,1,s)); vertices.Add(new RoadVertex(c,normal,1,s));
                        bool reverse=Vector3d.Dot(Vector3d.Cross(Vector3d.Between(a,b),Vector3d.Between(a,c)),normal)<0;
                        markings.Add(start); markings.Add(start+(reverse?2:1)); markings.Add(start+(reverse?1:2));
                    }
                    void Stroke(double r0,double f0,double r1,double f1)
                    {
                        double dr=r1-r0, df=f1-f0, length=Math.Sqrt(dr*dr+df*df); if(length<1e-6)return;
                        double wr=-df/length*0.09,wf=dr/length*0.09;
                        var a=Glyph(r0+wr,f0+wf);var b=Glyph(r0-wr,f0-wf);var c=Glyph(r1-wr,f1-wf);var d=Glyph(r1+wr,f1+wf);
                        Tri(a,b,c);Tri(a,c,d);
                    }
                    var merge=road.LaneRelations.FirstOrDefault(r=>r.Kind==LaneRelationKind.Merge && r.From==definition.Id && s<r.End*axis.Length);
                    if(merge!=null)
                    {
                        int target=road.Lanes.ToList().FindIndex(l=>l.Id==merge.To);
                        int sign=(target<lane?-1:1)*(definition.Direction==LaneDirection.AlongAlignment?1:-1);
                        // Straight diagonal P-9 shaft, with a lateral component larger than the forward one.
                        double dr=sign*0.8,df=0.6;
                        Stroke(-dr*1.6,-df*1.6,dr*0.5,df*0.5);
                        Tri(Glyph(dr*1.6,df*1.6),Glyph(dr*0.5-df*0.55,df*0.5+dr*0.55),Glyph(dr*0.5+df*0.55,df*0.5-dr*0.55));
                        continue;
                    }
                    if(definition.Turns!=LaneTurns.None) Stroke(0,-1.4,0,0.5);
                    if((definition.Turns&LaneTurns.Straight)!=0) Tri(Glyph(0,1.7),Glyph(-0.5,0.5),Glyph(0.5,0.5));
                    foreach(int sign in new[]{-1,1})
                        if((definition.Turns&(sign<0?LaneTurns.Left:LaneTurns.Right))!=0)
                        { Stroke(0,0.3,sign*1.0,0.3);Tri(Glyph(sign*1.65,0.3),Glyph(sign*0.7,-0.2),Glyph(sign*0.7,0.8)); }
                    if((definition.Turns&LaneTurns.UTurn)!=0)
                    { Stroke(0,0.5,-1,0.5);Stroke(-1,0.5,-1,-0.5);Tri(Glyph(-1,-1.2),Glyph(-1.45,-0.2),Glyph(-0.55,-0.2)); }
                }
            }
            return new RoadGeometry(axis,vertices,surface,markings);
            void Boundary(int index,BoundaryMarking style,bool outer,Func<int,bool> active,bool yellow=false)
            {
                if(style==BoundaryMarking.None)return;
                double inset=outer?(index==0?0.16:-0.16):0;
                foreach(double shift in style==BoundaryMarking.DoubleSolid?new[]{-0.11,0.11}:new[]{0.0})
                    AddRibbon(i=>sections[i].Boundaries[index]+inset+shift-0.055,i=>sections[i].Boundaries[index]+inset+shift+0.055,
                        style==BoundaryMarking.Dashed,yellow,false,markings,active);
            }
            void AddRibbon(Func<int,double> low,Func<int,double> high,bool dashed,bool yellow,bool separator,List<int> triangles,Func<int,bool> active,LaneKind? roadside=null)
            {
                int start=vertices.Count; bool marking=ReferenceEquals(triangles,markings);
                for(int i=0;i<axis.Samples.Count;i++)
                {
                    cancellation.ThrowIfCancellationRequested();var p=axis.Samples[i].Point;if(marking)p=(normals[i]*(roadside.HasValue||separator?0.001:0.003)).AddTo(p);
                    vertices.Add(new RoadVertex((rights[i]*low(i)).AddTo(p),normals[i],marking?(dashed?0:1):0,axis.Samples[i].Station,yellow,separator,roadside));
                    vertices.Add(new RoadVertex((rights[i]*high(i)).AddTo(p),normals[i],marking?(dashed?0:1):1,axis.Samples[i].Station,yellow,separator,roadside));
                    if(i==0 || (active!=null && !active(i) && !active(i-1)))continue;
                    int a=start+(i-1)*2,b=a+1,c=a+2,d=a+3;
                    triangles.AddRange(new[]{a,c,b,b,c,d});
                }
            }
        }
    }
}
