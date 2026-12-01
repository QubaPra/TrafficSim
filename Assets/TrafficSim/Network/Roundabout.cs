using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public enum RoundaboutControlMode { Signs, Signals, None }
    public sealed class RoundaboutTransitCorridor
    {
        public bool Enabled { get; }
        public double AngleDegrees { get; }
        public double WidthMetres { get; }
        public RoundaboutTransitCorridor(bool enabled=false,double angleDegrees=0,double widthMetres=7)
        {
            if(Measurements.Finite(widthMetres,"transitWidth")<3||widthMetres>20)throw new ArgumentException("Korytarz tramwajowy wymaga szerokości 3–20 m.");
            Enabled=enabled;AngleDegrees=(Measurements.Finite(angleDegrees,"transitAngle")%360+360)%360;WidthMetres=widthMetres;
        }
        public RoundaboutTransitCorridor With(bool? enabled=null,double? angle=null,double? width=null)=>new RoundaboutTransitCorridor(enabled??Enabled,angle??AngleDegrees,width??WidthMetres);
    }
    public sealed class RoundaboutSettings
    {
        public double IslandRadius { get; }
        public double LaneWidth { get; }
        public double ApronWidth { get; }
        public double ApronHeight { get; }
        public double Shoulder { get; }
        public VehicleAccess ApronAccess { get; }
        public int LaneCount { get; }
        public RoundaboutShape Shape { get; }
        public bool AutomaticShape { get; }
        public bool FlushPorts { get; }
        public RoundaboutTransitCorridor TransitCorridor { get; }
        public bool SplitterIslands { get; }
        public double SplitterWidth { get; }
        public double SplitterLength { get; }
        public JunctionIslandKind SplitterKind { get; }
        public double ApproachDeflection { get; }
        public bool TurbineSeparators { get; }
        public JunctionIslandKind TurbineSeparatorKind { get; }
        public RoundaboutControlMode ControlMode { get; }
        public double LaneRadius=>IslandRadius+ApronWidth+LaneWidth*LaneCount/2;
        public double OuterRadius=>IslandRadius*Shape.MaximumScale+ApronWidth+LaneWidth*LaneCount;
        public double RadiusAt(int lane)=>IslandRadius+ApronWidth+LaneWidth*(lane+0.5);
        public RoundaboutSettings(double islandRadius=8,double laneWidth=3.5,double apronWidth=1.5,double apronHeight=0.04,double shoulder=0.75,VehicleAccess apronAccess=VehicleAccess.Emergency|VehicleAccess.Heavy,int laneCount=1,RoundaboutShape shape=null,bool automaticShape=false,bool flushPorts=false,RoundaboutTransitCorridor transitCorridor=null,bool splitterIslands=false,double splitterWidth=2.5,double splitterLength=14.0,JunctionIslandKind splitterKind=JunctionIslandKind.Raised,double approachDeflection=0,bool turbineSeparators=false,JunctionIslandKind turbineSeparatorKind=JunctionIslandKind.Raised,RoundaboutControlMode controlMode=RoundaboutControlMode.Signs)
        {
            foreach(double value in new[]{islandRadius,laneWidth,apronWidth,apronHeight,shoulder,splitterWidth,splitterLength,approachDeflection})Measurements.Finite(value,"roundabout");
            if(islandRadius<0.5||islandRadius>100||laneWidth<3||laneWidth>5||apronWidth<0||apronWidth>5||apronHeight<0.02||apronHeight>0.15||shoulder<0||shoulder>3||(apronAccess&~VehicleAccess.All)!=0||splitterWidth<0||splitterWidth>12||splitterLength<0||splitterLength>60||Math.Abs(approachDeflection)>60)throw new ArgumentException("Rondo: wyspa o promieniu 0,5–100 m, pas 3–5 m, pierścień 0–5 m, wysokość 0,02–0,15 m, pobocze 0–3 m, wysepki 0–12 m szer., 0–60 m dł., odgięcie ±60°.");
            if(!automaticShape&&islandRadius+apronWidth+laneWidth/2<6.5)throw new ArgumentException("Za ciasna obwiednia. Przy małej wyspie zwiększ przejezdny pierścień, aby zachować bezpieczny promień toru.");
            if(laneCount<1||laneCount>3)throw new ArgumentException("Obwiednia obsługuje 1–3 pasy.");
            IslandRadius=islandRadius;LaneWidth=laneWidth;ApronWidth=apronWidth;ApronHeight=apronHeight;Shoulder=shoulder;ApronAccess=apronAccess;LaneCount=laneCount;
            Shape=shape??new RoundaboutShape();AutomaticShape=automaticShape;FlushPorts=flushPorts;TransitCorridor=transitCorridor??new RoundaboutTransitCorridor();SplitterIslands=splitterIslands;SplitterWidth=splitterWidth;SplitterLength=splitterLength;SplitterKind=splitterKind;ApproachDeflection=approachDeflection;TurbineSeparators=turbineSeparators;TurbineSeparatorKind=turbineSeparatorKind;ControlMode=controlMode;new RoundaboutCurve(islandRadius,Shape).Validate(apronWidth+laneWidth/2,automaticShape?0:6.5);
        }
        public RoundaboutSettings With(double? radius=null,double? width=null,double? apron=null,double? height=null,double? shoulder=null,VehicleAccess? access=null,int? lanes=null,RoundaboutShape shape=null,bool? automatic=null,bool? flush=null,RoundaboutTransitCorridor transitCorridor=null,bool? splitterIslands=null,double? splitterWidth=null,double? splitterLength=null,JunctionIslandKind? splitterKind=null,double? deflection=null,bool? turbineSeparators=null,JunctionIslandKind? turbineSeparatorKind=null,RoundaboutControlMode? controlMode=null)
        {
            double r=radius??IslandRadius,w=width??LaneWidth,a=apron??ApronWidth;
            if(!(automatic??AutomaticShape)&&!apron.HasValue&&(radius.HasValue||width.HasValue))a=Math.Max(a,6.5-r-w/2);
            return new RoundaboutSettings(r,w,a,height??ApronHeight,shoulder??Shoulder,access??ApronAccess,lanes??LaneCount,shape??Shape,automatic??AutomaticShape,flush??FlushPorts,transitCorridor??TransitCorridor,splitterIslands??SplitterIslands,splitterWidth??SplitterWidth,splitterLength??SplitterLength,splitterKind??SplitterKind,deflection??ApproachDeflection,turbineSeparators??TurbineSeparators,turbineSeparatorKind??TurbineSeparatorKind,controlMode??ControlMode);
        }
    }
    public sealed class RoundaboutSection
    {
        public EntityId RoadId { get; }
        public EntityId ApproachId { get; }
        public bool Entry { get; }
        public RoundaboutSection(EntityId road,EntityId approach,bool entry)
        {if(road.IsEmpty||approach.IsEmpty)throw new ArgumentException("Niepoprawny odcinek obwiedni.");RoadId=road;ApproachId=approach;Entry=entry;}
    }
    public sealed class RoundaboutLayout
    {
        public EntityId CentralIsland { get; }
        public EntityId Apron { get; }
        public IReadOnlyList<RoundaboutSection> Sections { get; }
        public IReadOnlyList<RoundaboutLaneChange> LaneChanges { get; }
        public IReadOnlyList<RoundaboutBypass> Bypasses { get; }
        public IReadOnlyList<EntityId> SplitterIslands { get; }
        public IReadOnlyList<EntityId> TurbineSeparators { get; }
        public RoundaboutLayout(EntityId central,EntityId apron,IEnumerable<RoundaboutSection> sections,IEnumerable<RoundaboutLaneChange> laneChanges=null,IEnumerable<RoundaboutBypass> bypasses=null,IEnumerable<EntityId> splitterIslands=null,IEnumerable<EntityId> turbineSeparators=null)
        {
            CentralIsland=central;Apron=apron;Sections=Array.AsReadOnly(sections.ToArray());
            if(central.IsEmpty||apron.IsEmpty||central==apron||Sections.Any(s=>s==null)||Sections.Select(s=>s.RoadId).Distinct().Count()!=Sections.Count||Sections.Select(s=>(s.ApproachId,s.Entry)).Distinct().Count()!=Sections.Count)throw new ArgumentException("Niepoprawny układ obwiedni ronda.");
            LaneChanges=Array.AsReadOnly((laneChanges??Array.Empty<RoundaboutLaneChange>()).ToArray());Bypasses=Array.AsReadOnly((bypasses??Array.Empty<RoundaboutBypass>()).ToArray());
            SplitterIslands=Array.AsReadOnly((splitterIslands??Array.Empty<EntityId>()).ToArray());
            TurbineSeparators=Array.AsReadOnly((turbineSeparators??Array.Empty<EntityId>()).ToArray());
            if(LaneChanges.Any(c=>c==null)||LaneChanges.Select(c=>c.Id).Distinct().Count()!=LaneChanges.Count||LaneChanges.Select(c=>(c.Road,c.From,c.To)).Distinct().Count()!=LaneChanges.Count||Bypasses.Any(b=>b==null)||Bypasses.Select(b=>b.Id).Distinct().Count()!=Bypasses.Count||Bypasses.Select(b=>b.FromApproach).Distinct().Count()!=Bypasses.Count)throw new ArgumentException("Powtórzone lub niepoprawne relacje ronda.");
        }
    }
    public static class RoundaboutGenerator
    {
        public static IReadOnlyList<LaneConnection> Continuations(Junction junction,IReadOnlyDictionary<EntityId,Road> roads,IEnumerable<LaneConnection> previous=null)
        {
            var old=(previous??Array.Empty<LaneConnection>()).ToArray();var sections=junction.Roundabout.Sections;var links=new List<LaneConnection>();
            for(int i=0;i<sections.Count;i++)
            {
                var a=roads[sections[i].RoadId];var b=roads[sections[(i+1)%sections.Count].RoadId];
                for(int lane=0;lane<a.Lanes.Count;lane++)
                {
                    var from=new LaneEndpoint(a.Id,a.Lanes[lane].Id,RoadEnd.End);var to=new LaneEndpoint(b.Id,b.Lanes[lane].Id,RoadEnd.Start);
                    links.Add(old.FirstOrDefault(c=>RoadPorts.Same(c.From,from)&&RoadPorts.Same(c.To,to))??new LaneConnection(EntityId.New(),from,to));
                }
            }
            return links.AsReadOnly();
        }
        internal static IReadOnlyList<Point2d> Circle(double radius)
        {int count=Math.Max(64,Math.Min(256,(int)Math.Ceiling(2*Math.PI*radius/0.3)));return Array.AsReadOnly(Enumerable.Range(0,count).Select(i=>new Point2d(radius*Math.Cos(i*2*Math.PI/count),radius*Math.Sin(i*2*Math.PI/count))).ToArray());}
        internal static ReferenceAlignment Arc(WorldPoint centre,double radius,double from,double to)
        {
            int count=Math.Max(1,(int)Math.Ceiling((to-from)/(Math.PI/4)));var segments=new List<AlignmentSegment>();
            WorldPoint P(double a)=>new WorldPoint(centre.X+radius*Math.Cos(a),0,centre.Z+radius*Math.Sin(a));
            for(int i=0;i<count;i++){double a=from+(to-from)*i/count,b=from+(to-from)*(i+1)/count,k=4.0/3*Math.Tan((b-a)/4)*radius;var p=P(a);var q=P(b);segments.Add(AlignmentSegment.Bezier(p,new WorldPoint(p.X-k*Math.Sin(a),0,p.Z+k*Math.Cos(a)),new WorldPoint(q.X+k*Math.Sin(b),0,q.Z-k*Math.Cos(b)),q));}
            return new ReferenceAlignment(segments);
        }
        public const double ConnectorMinimumRadius=3.5;
        internal static ReferenceAlignment Connector(WorldPoint start,WorldPoint end,Vector3d incoming,Vector3d outgoing,Junction junction,IReadOnlyList<JunctionIslandGeometry> obstacles,bool entry,IReadOnlyList<Point2d> boundary=null)
        {
            if(junction.Settings.BoundaryDriven)
            {
                double distance=Vector3d.Between(start,end).HorizontalLength;
                if(distance<.001)throw new ArgumentException("Zaczepy łącznika ronda pokrywają się.");
                foreach(var tension in new[]{(.45,.45),(.2,.45),(.1,.45),(.45,.2),(.6,.6),(.2,.7),(.7,.2),(.1,.7),(.7,.1),(.05,.45),(.05,.3),(.05,.2),(.05,.1),(.02,.3),(.02,.2),(.02,.1),(.1,.2),(.1,.1)})
                {
                    var candidate=new ReferenceAlignment(new[]{AlignmentSegment.Bezier(start,(incoming*(distance*tension.Item1)).AddTo(start),(outgoing*(-distance*tension.Item2)).AddTo(end),end)});
                    var axis=AlignmentTable.Build(candidate,tolerance:new GeometryToleranceProfile(.02,.5));
                    if(JunctionIslandRules.PathAccess(junction,axis,obstacles,VehicleAccess.All)==VehicleAccess.All
                        &&(boundary==null||axis.Samples.All(s=>PlanarPolygons.ContainsOrNear(boundary,new Point2d(s.Point.X-junction.Centre.X,s.Point.Z-junction.Centre.Z),.002))))
                        return candidate;
                }
                throw new ArgumentException("Nie mieści się płynny wjazd poza wyspą. Rozsuń sąsiednie wloty.");
            }
            // Straight approach plus an analytic tangent circular fillet. Unlike a
            // single stretched cubic, the two directions keep their lane spacing.
            double Cross(Vector3d a,Vector3d b)=>a.X*b.Z-a.Z*b.X;
            var u=entry?incoming:outgoing;var ni=new Vector3d(incoming.Z,0,-incoming.X);var no=new Vector3d(outgoing.Z,0,-outgoing.X);var delta=Vector3d.Between(start,end);
            var normals=entry?no-ni:ni-no;double denominator=Cross(u,normals);
            double turn=Math.Atan2(Cross(incoming,outgoing),Vector3d.Dot(incoming,outgoing));
            if(Math.Abs(denominator)<1e-9||turn>=-0.001||turn<=-Math.PI+0.01)throw new ArgumentException("Wlot jest skierowany poza zakresem poprawnego wjazdu. Obróć go w stronę obwiedni.");
            double radius=(entry?-1:1)*Cross(u,delta)/denominator;
            var tangentPoint=entry?(normals*radius).AddTo(end):(normals*radius).AddTo(start);
            double straight=entry?Vector3d.Dot(Vector3d.Between(start,tangentPoint),incoming):Vector3d.Dot(Vector3d.Between(tangentPoint,end),outgoing);
            if(radius<ConnectorMinimumRadius+0.01||straight<0)throw new ArgumentException("Za mało miejsca na lokalny łuk wjazdu/wyjazdu. Rozsuń wloty kątowo lub odsuń je od obwiedni.");
            var arcStart=entry?tangentPoint:start;var arcEnd=entry?end:tangentPoint;double handle=4.0/3*Math.Tan(-turn/4)*radius;
            var arc=AlignmentSegment.Bezier(arcStart,(incoming*handle).AddTo(arcStart),(outgoing*-handle).AddTo(arcEnd),arcEnd);var segments=new List<AlignmentSegment>();
            if(entry&&straight>=0.01)segments.Add(AlignmentSegment.Line(start,tangentPoint));segments.Add(arc);if(!entry&&straight>=0.01)segments.Add(AlignmentSegment.Line(tangentPoint,end));
            var path=new ReferenceAlignment(segments);var table=AlignmentTable.Build(path,tolerance:new GeometryToleranceProfile(0.02,0.5));
            foreach(var sample in table.Samples)
            {
                int i=Math.Min((int)sample.Parameter,segments.Count-1);double t=sample.Parameter-i;var d=CurveMath.Derivative(segments[i],t);var dd=CurveMath.SecondDerivative(segments[i],t);double speed=d.HorizontalLength;
                if(speed<0.01||Math.Abs(d.X*dd.Z-d.Z*dd.X)/(speed*speed*speed)>1/ConnectorMinimumRadius)throw new ArgumentException("Łącznik ronda ma niepoprawny promień.");
            }
            if(JunctionIslandRules.PathAccess(junction,table,obstacles,VehicleAccess.All)!=VehicleAccess.All)throw new ArgumentException("Łuk wjazdu/wyjazdu przecina wyspę. Rozsuń wloty lub popraw obwiednię.");
            return path;
        }
        private static ReferenceAlignment BypassConnector(WorldPoint start,WorldPoint end,Vector3d incoming,Vector3d outgoing,Junction junction,IReadOnlyList<JunctionIslandGeometry> obstacles)
        {
            double Cross(Vector3d a,Vector3d b)=>a.X*b.Z-a.Z*b.X;var d=Vector3d.Between(start,end);double den=Cross(incoming,outgoing);double angle=-Math.Atan2(den,Vector3d.Dot(incoming,outgoing));
            if(den>=-0.01||angle<0.1||angle>Math.PI-0.1)throw new ArgumentException("Prawoskręt wymaga zgodnych kierunków sąsiednich wlotów.");
            double a=Cross(d,outgoing)/den,b=Cross(incoming,d)/den;if(a<=0||b<=0)throw new ArgumentException("Odsuń wloty, aby zmieścił się pas omijający.");var intersection=(incoming*a).AddTo(start);double max=Math.Min(a,b)/Math.Tan(angle/2);
            foreach(double scale in new[]{0.8,0.9,0.98,0.65})
            {
                double radius=max*scale;if(radius<ConnectorMinimumRadius+0.01)continue;double offset=radius*Math.Tan(angle/2),handle=4.0/3*Math.Tan(angle/4)*radius;var p=(incoming*-offset).AddTo(intersection);var q=(outgoing*offset).AddTo(intersection);var segments=new List<AlignmentSegment>();
                if(a-offset>=0.01)segments.Add(AlignmentSegment.Line(start,p));segments.Add(AlignmentSegment.Bezier(p,(incoming*handle).AddTo(p),(outgoing*-handle).AddTo(q),q));if(b-offset>=0.01)segments.Add(AlignmentSegment.Line(q,end));
                var path=new ReferenceAlignment(segments);var axis=AlignmentTable.Build(path,tolerance:new GeometryToleranceProfile(0.02,0.5));
                var r=junction.Settings.Roundabout;var curve=new RoundaboutCurve(junction.Settings);
                if(axis.Samples.Any(s=>curve.Contains(new Point2d(s.Point.X-junction.Centre.X,s.Point.Z-junction.Centre.Z),r.ApronWidth+r.LaneWidth*r.LaneCount+junction.Settings.Approaches.Max(a=>a.LaneWidth)/2+0.1)))continue;
                if(JunctionIslandRules.PathAccess(junction,axis,obstacles,VehicleAccess.All)==VehicleAccess.All)return path;
            }
            throw new ArgumentException("Pas omijający nie mieści się poza obwiednią. Odsuń jego wloty lub zmniejsz rozmiar ronda.");
        }
        public static JunctionProposal Create(MapDocument source,WorldPoint centre,JunctionSettings settings,Junction previous,EntityId? id,IReadOnlyList<EntityId> armIds,bool deferPlacement,bool resolveIslandConflicts)
        {
            ArgumentException failure=null;JunctionProposal last=null;
            id ??= previous?.Id ?? EntityId.New(); armIds ??= previous?.Arms ?? settings.Approaches.Select(_=>EntityId.New()).ToArray();
            double ringRadius=settings.Roundabout.RadiusAt(settings.Roundabout.LaneCount-1);
            double lateral=settings.Approaches.Max(a=>Math.Max(a.Incoming,a.Outgoing)*a.LaneWidth/2);
            double compactAngle=Math.Asin(Math.Min(.95,(lateral+ConnectorMinimumRadius+.1)/(ringRadius+ConnectorMinimumRadius+.1)))*180/Math.PI;
            var candidates=new[]{compactAngle+.25,compactAngle+1}.Concat(settings.Roundabout.LaneCount==1?new[]{20.0,22.0,28.0,36.0,18.0,32.0}:new[]{32.0,36.0,28.0,22.0,20.0,18.0});
            foreach(double angle in candidates)
            {
                try { var proposal=CreateCore(source,centre,settings,previous,id,armIds,deferPlacement,resolveIslandConflicts,angle); if(proposal.Valid)return proposal;last=proposal; }
                catch(ArgumentException error){failure=error;}
            }
            if(last!=null)return last;throw failure??new ArgumentException("Brak miejsca na wjazdy ronda.");
        }
        private static JunctionProposal CreateCore(MapDocument source,WorldPoint centre,JunctionSettings settings,Junction previous,EntityId? id,IReadOnlyList<EntityId> armIds,bool deferPlacement,bool resolveIslandConflicts,double connectorAngle)
        {
            if(previous!=null&&previous.Roundabout==null)throw new ArgumentException("Konwersja istniejącego skrzyżowania w rondo należy do osobnej operacji.");
            var at=new WorldPoint(centre.X,settings.Height,centre.Z);var ids=armIds?.ToArray()??previous?.Arms.ToArray()??settings.Approaches.Select(_=>EntityId.New()).ToArray();
            if(ids.Length!=settings.Approaches.Count||ids.Distinct().Count()!=ids.Length)throw new ArgumentException("Niepoprawne wloty ronda.");
            var parameters=settings.Roundabout;
            if(parameters.SplitterIslands)
            {
                var updatedApproaches=settings.Approaches.Select(a=>
                    a.Incoming>0&&a.Outgoing>0&&a.SplitterWidth<=0.1
                        ? a.With(splitterWidth:parameters.SplitterWidth,splitterLength:parameters.SplitterLength,splitterKind:parameters.SplitterKind,deflection:a.DeflectionDegrees!=0?a.DeflectionDegrees:parameters.ApproachDeflection)
                        : a).ToArray();
                settings=settings.WithApproaches(updatedApproaches);
            }
            var curve=new RoundaboutCurve(settings);var roads=new List<Road>();var moves=new List<JunctionMovement>();var physical=JunctionGenerator.InheritedPhysical(source,previous);
            var centralId=previous?.Roundabout.CentralIsland??EntityId.New();var apronId=previous?.Roundabout.Apron??EntityId.New();var islands=previous?.Islands.ToList()??new List<JunctionIsland>();
            var central=islands.SingleOrDefault(i=>i.Id==centralId);
            if(central==null){if(previous!=null)throw new ArgumentException("Rondo wymaga wyspy centralnej; nie można jej usunąć.");central=JunctionIsland.Create(JunctionIslandKind.Raised,JunctionIslandShape.Circle,parameters.IslandRadius*2);central=new JunctionIsland(centralId,central.Kind,parameters.Shape.IsCircle?central.Contour:new RoundaboutCurve(parameters.IslandRadius,parameters.Shape).IslandContour(0),0.15);islands.Add(central);}
            else if(Math.Abs(previous.Settings.Roundabout.IslandRadius-parameters.IslandRadius)>1e-9||!ReferenceEquals(previous.Settings.Roundabout.Shape,parameters.Shape))
            {
                var old=previous.Settings.Roundabout;
                var nextContour=old.Shape.TurboArms!=parameters.Shape.TurboArms||Math.Abs(old.Shape.Squareness-parameters.Shape.Squareness)>1e-9
                    ? (parameters.Shape.IsCircle?JunctionIsland.Create(JunctionIslandKind.Raised,JunctionIslandShape.Circle,parameters.IslandRadius*2).Contour:new RoundaboutCurve(parameters.IslandRadius,parameters.Shape).IslandContour(0))
                    : central.Contour.Select(p=>old.Shape.Rebase(p,old.IslandRadius,parameters.Shape,parameters.IslandRadius));
                central=central.With(contour:nextContour);islands[islands.FindIndex(i=>i.Id==centralId)]=central;
            }
            var splitterIslandIds=new List<EntityId>();
            if(previous?.Roundabout.SplitterIslands!=null)
            {
                var oldSet=previous.Roundabout.SplitterIslands.ToHashSet();
                islands.RemoveAll(isl=>oldSet.Contains(isl.Id));
            }
            for(int armIndex=0;armIndex<settings.Approaches.Count;armIndex++)
            {
                var app=settings.Approaches[armIndex];
                bool hasSplitter=app.HasSplitterIsland||(parameters.SplitterIslands&&app.Incoming>0&&app.Outgoing>0);
                if(!hasSplitter)continue;
                double sWidth=app.SplitterWidth>0.1?app.SplitterWidth:parameters.SplitterWidth;
                double sLength=app.SplitterLength>0.1?app.SplitterLength:parameters.SplitterLength;
                var sKind=app.SplitterWidth>0.1?app.SplitterKind:parameters.SplitterKind;
                var p0=settings.Start(at,armIndex);var u=settings.Outward(armIndex);var rVec=new Vector3d(u.Z,0,-u.X);
                var v0=(rVec*(-sWidth/2)).AddTo(p0);var v1=(u*sLength-rVec*0.2).AddTo(p0);var v2=(u*sLength+rVec*0.2).AddTo(p0);var v3=(rVec*(sWidth/2)).AddTo(p0);
                Point2d LocalUnrotated(WorldPoint wp){double dx=wp.X-at.X,dz=wp.Z-at.Z,yawRad=-settings.YawDegrees*Math.PI/180;return new Point2d(Math.Cos(yawRad)*dx-Math.Sin(yawRad)*dz,Math.Sin(yawRad)*dx+Math.Cos(yawRad)*dz);}
                var pts=new[]{LocalUnrotated(v0),LocalUnrotated(v1),LocalUnrotated(v2),LocalUnrotated(v3)};
                if(PlanarPolygons.Area(pts)<0)Array.Reverse(pts);
                var sId=previous?.Roundabout.SplitterIslands!=null&&splitterIslandIds.Count<previous.Roundabout.SplitterIslands.Count?previous.Roundabout.SplitterIslands[splitterIslandIds.Count]:EntityId.New();
                var splitter=new JunctionIsland(sId,sKind,pts,sKind==JunctionIslandKind.Painted?0.04:0.15);
                islands.Add(splitter);splitterIslandIds.Add(sId);
            }
            var turbineSeparatorIds=new List<EntityId>();
            if(previous?.Roundabout.TurbineSeparators!=null)
            {
                var oldSet=previous.Roundabout.TurbineSeparators.ToHashSet();
                islands.RemoveAll(isl=>oldSet.Contains(isl.Id));
            }
            if(parameters.Shape.TurboArms>0&&parameters.TurbineSeparators&&parameters.LaneCount>=2)
            {
                var curveUnrotated=new RoundaboutCurve(parameters.IslandRadius,parameters.Shape,0);
                int arms=parameters.Shape.TurboArms;double sector=2*Math.PI/arms;double span=sector*0.85;double w=0.35;
                for(int arm=0;arm<arms;arm++)
                {
                    double start=arm*sector;
                    for(int lane=1;lane<parameters.LaneCount;lane++)
                    {
                        var outerPts=new List<Point2d>();var innerPts=new List<Point2d>();int N=20;
                        for(int k=0;k<=N;k++)
                        {
                            double u=0.08+0.78*(k/(double)N);double theta=start+span*u;double rCenter=parameters.ApronWidth+(lane-1+u)*parameters.LaneWidth;
                            outerPts.Add(curveUnrotated.At(theta,rCenter+w/2).point);
                            innerPts.Add(curveUnrotated.At(theta,rCenter-w/2).point);
                        }
                        innerPts.Reverse();var poly=new List<Point2d>(outerPts);poly.AddRange(innerPts);
                        if(PlanarPolygons.Area(poly)<0)poly.Reverse();
                        var tId=previous?.Roundabout.TurbineSeparators!=null&&turbineSeparatorIds.Count<previous.Roundabout.TurbineSeparators.Count?previous.Roundabout.TurbineSeparators[turbineSeparatorIds.Count]:EntityId.New();
                        double height=parameters.TurbineSeparatorKind==JunctionIslandKind.Painted?0.04:parameters.TurbineSeparatorKind==JunctionIslandKind.Traversable?0.04:0.12;
                        islands.Add(new JunctionIsland(tId,parameters.TurbineSeparatorKind,poly,height));
                        turbineSeparatorIds.Add(tId);
                    }
                }
            }
            var bypasses=(previous?.Roundabout.Bypasses??Array.Empty<RoundaboutBypass>()).Where(b=>ids.Contains(b.FromApproach)&&ids.Contains(b.ToApproach)).ToArray();
            var angles=settings.Approaches.Select((a,i)=>{var p=settings.Start(at,i);return(angle:(Math.Atan2(p.Z-at.Z,p.X-at.X)*180/Math.PI+360)%360,index:i);}).OrderBy(a=>a.angle).ToArray();var events=new List<(double angle,EntityId arm,bool entry)>();
            double ringMiddle=parameters.ApronWidth+parameters.LaneWidth*parameters.LaneCount/2;
            var centres=angles.Select(v=>{var p=settings.Start(at,v.index);double value=curve.ParameterAtNormal(Math.Atan2(p.Z-at.Z,p.X-at.X));return(value%(2*Math.PI)+2*Math.PI)%(2*Math.PI);}).ToArray();
            double EventAngle(int n,bool entry)
            {
                double before=(centres[n]-centres[(n+centres.Length-1)%centres.Length]+2*Math.PI)%(2*Math.PI),after=(centres[(n+1)%centres.Length]-centres[n]+2*Math.PI)%(2*Math.PI);
                double maximum=Math.Min(before,after)*.47,lo=0,hi=maximum,distance=connectorAngle*Math.PI/180*parameters.LaneRadius;
                for(int k=0;k<16;k++)
                {
                    double delta=(lo+hi)/2,length=0;var p=curve.At(centres[n],ringMiddle).point;
                    for(int j=1;j<=12;j++){var q=curve.At(centres[n]+(entry?1:-1)*delta*j/12,ringMiddle).point;length+=Math.Sqrt((q.X-p.X)*(q.X-p.X)+(q.Y-p.Y)*(q.Y-p.Y));p=q;}
                    if(length<distance)lo=delta;else hi=delta;
                }
                var at=curve.At(centres[n]+(entry?1:-1)*(lo+hi)/2,ringMiddle).point;return(Math.Atan2(at.Y,at.X)+2*Math.PI)%(2*Math.PI);
            }
            for(int n=0;n<angles.Length;n++)
            {
                int i=angles[n].index;var a=settings.Approaches[i];int reservedIn=bypasses.Count(b=>b.FromApproach==ids[i]),reservedOut=bypasses.Count(b=>b.ToApproach==ids[i]);
                if(a.Incoming>parameters.LaneCount+reservedIn||a.Outgoing>parameters.LaneCount+reservedOut)throw new ArgumentException("Liczba pasów wjazdu/wyjazdu nie może przekraczać liczby pasów obwiedni i wydzielonego prawoskrętu.");
                if(reservedIn>0&&a.Incoming<2||reservedOut>0&&a.Outgoing<2)throw new ArgumentException("Wydzielony prawoskręt wymaga co najmniej dwóch pasów wjazdowych źródła i dwóch wyjazdowych celu.");
                double before=(angles[n].angle-angles[(n+angles.Length-1)%angles.Length].angle+360)%360,after=(angles[(n+1)%angles.Length].angle-angles[n].angle+360)%360;
                if(Math.Min(before,after)<(settings.BoundaryDriven?.01:10))throw new ArgumentException("Wloty ronda są zbyt blisko kątowo.");double delta=Math.Min(connectorAngle,Math.Min(before,after)*0.47);
                events.Add((settings.BoundaryDriven?EventAngle(n,false):((angles[n].angle-delta+360)%360)*Math.PI/180,ids[i],false));events.Add((settings.BoundaryDriven?EventAngle(n,true):((angles[n].angle+delta)%360)*Math.PI/180,ids[i],true));
                var start=settings.Start(at,i);if(!parameters.FlushPorts&&curve.Contains(new Point2d(start.X-at.X,start.Z-at.Z),parameters.ApronWidth+parameters.LaneWidth*parameters.LaneCount+(settings.BoundaryDriven?.01:1.5)))throw new ArgumentException("Odsuń przekrój wlotu co najmniej 1,5 m od zewnętrznej krawędzi ronda.");
                if(parameters.SplitterIslands&&a.Incoming>0&&a.Outgoing>0&&a.SplitterWidth<=0.1)a=a.With(splitterWidth:parameters.SplitterWidth,splitterLength:parameters.SplitterLength,splitterKind:parameters.SplitterKind);
                var profile=a.Profile();profile=source.Entities.TryGetValue(ids[i],out var old)&&old is Road oldRoad?RoadProfiles.MatchToRoad(profile,oldRoad):profile.Instantiate();var p=new WorldPoint(start.X,0,start.Z);var q=(settings.Outward(i)*a.Length).AddTo(p);
                roads.Add(JunctionGenerator.PreserveOwnedMetadata(source,profile.Apply(RoadAuthoring.Segment(ids[i],"Wlot ronda "+(i+1),AlignmentSegment.Line(p,q),profile.Lanes,settings.Height,settings.Height)).With(physical:physical)));
            }
            events=events.OrderBy(e=>e.angle).ToList();var sections=new List<RoundaboutSection>();var changes=new List<RoundaboutLaneChange>();
            for(int i=0;i<events.Count;i++)
            {
                var e=events[i];var old=previous?.Roundabout.Sections.SingleOrDefault(s=>s.ApproachId==e.arm&&s.Entry==e.entry);var roadId=old?.RoadId??EntityId.New();var profile=RoadProfiles.Create(parameters.LaneCount,parameters.LaneWidth,false);profile=source.Entities.TryGetValue(roadId,out var entity)&&entity is Road road?RoadProfiles.MatchToRoad(profile,road):profile.Instantiate();
                double end=i+1==events.Count?events[0].angle+2*Math.PI:events[i+1].angle,offset=parameters.ApronWidth+parameters.LaneWidth*parameters.LaneCount/2;
                double a=curve.ParameterAtAngle(e.angle,offset),b=curve.ParameterAtAngle(end,offset);while(b<=a)b+=2*Math.PI;var alignment=curve.Alignment(at,offset,a,b);double length=AlignmentTable.Build(alignment).Length;var relations=new List<LaneRelation>();
                for(int lane=0;lane+1<parameters.LaneCount;lane++)foreach(bool reverse in new[]{false,true})
                {
                    var from=profile.Lanes[reverse?lane+1:lane].Id;var to=profile.Lanes[reverse?lane:lane+1].Id;var rule=previous?.Roundabout.LaneChanges.SingleOrDefault(c=>c.Road==roadId&&c.From==from&&c.To==to)??new RoundaboutLaneChange(EntityId.New(),roadId,from,to,enabled:parameters.Shape.TurboArms==0);
                    changes.Add(rule);if(rule.Enabled&&rule.Available(length))relations.Add(new LaneRelation(rule.Id,from,to,LaneRelationKind.LaneChange,rule.Start,rule.End));
                }
                roads.Add(JunctionGenerator.PreserveOwnedMetadata(source,new Road(roadId,"Jezdnia obwiedniowa",alignment,profile.Lanes,ElevationProfile.Constant(settings.Height),leftMarking:BoundaryMarking.Solid,laneRelations:relations,physical:physical),false));sections.Add(new RoundaboutSection(roadId,e.arm,e.entry));
            }
            IReadOnlyList<Point2d> boundary=null;
            if(parameters.FlushPorts)
            {
                var baseBoundary=curve.Contour(parameters.ApronWidth+parameters.LaneWidth*parameters.LaneCount+parameters.Shoulder);
                if(settings.Approaches.Any(a=>Math.Abs(a.DeflectionDegrees)>1e-6))
                {
                    var bParts=new List<IReadOnlyList<Point2d>>{baseBoundary};
                    for(int armIdx=0;armIdx<ids.Length;armIdx++)
                    {
                        var app=settings.Approaches[armIdx];if(Math.Abs(app.DeflectionDegrees)<=1e-6)continue;
                        var frame=new RoadEndpointEditing.EndFrame(roads.Single(r=>r.Id==ids[armIdx]),RoadEnd.End);
                        double lo=frame.Section.Boundaries[0],hi=frame.Section.Boundaries.Last(),span=Math.Abs(hi-lo);
                        double throatDepth=Math.Min(parameters.IslandRadius+parameters.ApronWidth+parameters.LaneWidth*0.5,JunctionApproach.SocketLength+span*Math.Abs(Math.Sin(app.DeflectionDegrees*Math.PI/180))+parameters.Shoulder+0.5);
                        Point2d P(double side,double along){var pt=(frame.Right*side+frame.Tangent*along).AddTo(frame.Point);return new Point2d(pt.X-at.X,pt.Z-at.Z);}
                        var poly=new[]{P(lo,-throatDepth),P(hi,-throatDepth),P(hi,.001),P(lo,.001)};if(PlanarPolygons.Area(poly)<0)Array.Reverse(poly);
                        bParts.Add(poly);
                    }
                    var unioned=PolygonBackend.Combine(bParts,null,PolygonOperation.Union);
                    boundary=unioned.OrderByDescending(c=>PlanarPolygons.Area(c)).FirstOrDefault()??baseBoundary;
                }
                else boundary=baseBoundary;
            }
            var layout=new RoundaboutLayout(centralId,apronId,sections,changes,bypasses,splitterIslandIds,turbineSeparatorIds);var seed=new Junction(previous?.Id??id??EntityId.New(),at,settings,ids,Array.Empty<JunctionMovement>(),islands:islands,roundabout:layout,controls:JunctionTraffic.RoundaboutDefaults(previous,ids,roads));var obstacles=RoundaboutGeometry.Islands(seed);var connectorObstacles=obstacles.Where(obs=>!splitterIslandIds.Contains(obs.Island.Id)&&!turbineSeparatorIds.Contains(obs.Island.Id)).ToArray();
            for(int i=0;i<events.Count;i++)
            {
                var e=events[i];var arm=roads.Single(r=>r.Id==e.arm);var ring=roads.Single(r=>r.Id==sections[e.entry?i:(i+events.Count-1)%events.Count].RoadId);var lanes=arm.Lanes.Where(l=>l.IsMotorLane&&l.Direction==(e.entry?LaneDirection.AgainstAlignment:LaneDirection.AlongAlignment)).ToArray();if(lanes.Length==0)continue;
                bool reserved=bypasses.Any(b=>e.entry?b.FromApproach==arm.Id:b.ToApproach==arm.Id);int count=lanes.Length-(reserved?1:0);
                for(int k=0;k<lanes.Length;k++)
                {
                var lane=lanes[k];bool dedicated=reserved&&(e.entry?k==0:k==lanes.Length-1);int rank=e.entry?k-(reserved?1:0):k;
                int target=e.entry?parameters.LaneCount-1-Math.Max(0,rank):parameters.LaneCount-count+Math.Min(rank,count-1);target=Math.Max(0,Math.Min(parameters.LaneCount-1,target));
                var ringLane=ring.Lanes[target];var af=new RoadEndpointEditing.EndFrame(arm,RoadEnd.Start);var rf=new RoadEndpointEditing.EndFrame(ring,e.entry?RoadEnd.Start:RoadEnd.End);
                var from=e.entry?new LaneEndpoint(arm.Id,lane.Id,RoadEnd.Start):new LaneEndpoint(ring.Id,ringLane.Id,RoadEnd.End);var to=e.entry?new LaneEndpoint(ring.Id,ringLane.Id,RoadEnd.Start):new LaneEndpoint(arm.Id,lane.Id,RoadEnd.Start);
                var start=e.entry?af.Port(lane.Id):rf.Port(ringLane.Id);var end=e.entry?rf.Port(ringLane.Id):af.Port(lane.Id);var incoming=e.entry?af.Tangent*-1:rf.Tangent;var outgoing=e.entry?rf.Tangent:af.Tangent;
                var old=previous?.Movements.SingleOrDefault(m=>e.entry?m.From.LaneId==lane.Id&&previous.Roundabout.Sections.Any(s=>s.RoadId==m.To.RoadId):m.To.LaneId==lane.Id&&previous.Roundabout.Sections.Any(s=>s.RoadId==m.From.RoadId));ReferenceAlignment path;
                if(dedicated&&old==null)continue;
                if(old?.ManualConnection==true)
                {
                    var endpoint=e.entry?old.To:old.From;var original=(Road)source.Entities[endpoint.RoadId];int index=original.Lanes.ToList().FindIndex(l=>l.Id==endpoint.LaneId);
                    if(index<0||index>=ring.Lanes.Count)throw new ArgumentException("Zmiana usunęłaby ręcznie wybrane podpięcie pasa. Najpierw przywróć domyślne podpięcie.");
                    ringLane=ring.Lanes[index];from=e.entry?new LaneEndpoint(arm.Id,lane.Id,RoadEnd.Start):new LaneEndpoint(ring.Id,ringLane.Id,RoadEnd.End);to=e.entry?new LaneEndpoint(ring.Id,ringLane.Id,RoadEnd.Start):new LaneEndpoint(arm.Id,lane.Id,RoadEnd.Start);start=e.entry?af.Port(lane.Id):rf.Port(ringLane.Id);end=e.entry?rf.Port(ringLane.Id):af.Port(lane.Id);
                }
                if(old?.ManualPath==true)path=JunctionPathEditing.Retarget(old.Path,start,end,incoming,outgoing,previous,at,settings);else path=Connector(start,end,incoming,outgoing,seed,connectorObstacles,e.entry,boundary);
                var move=new JunctionMovement(old?.Id??EntityId.New(),from,to,JunctionTurn.Right,path,!dedicated&&(old?.Enabled??true),old?.ManualConnection??false,old?.ManualPath??false);
                if(resolveIslandConflicts&&move.Enabled&&JunctionIslandRules.PathAccess(seed,AlignmentTable.Build(path),connectorObstacles,VehicleAccess.All)==VehicleAccess.None)move=move.WithEnabled(false);moves.Add(move);
                }
            }
            foreach(var bypass in bypasses)
            {
                int index=Array.FindIndex(angles,a=>ids[a.index]==bypass.FromApproach);if(ids[angles[(index+1)%angles.Length].index]!=bypass.ToApproach)throw new ArgumentException("Pas omijający może prowadzić tylko do następnego wlotu przeciwnie do wskazówek zegara.");
                var a=roads.Single(r=>r.Id==bypass.FromApproach);var b=roads.Single(r=>r.Id==bypass.ToApproach);var fromLane=a.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);var toLane=b.Lanes.Last(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);
                var af=new RoadEndpointEditing.EndFrame(a,RoadEnd.Start);var bf=new RoadEndpointEditing.EndFrame(b,RoadEnd.Start);var old=previous?.Movements.SingleOrDefault(m=>m.Id==bypass.Id);
                var path=old?.ManualPath==true?JunctionPathEditing.Retarget(old.Path,af.Port(fromLane.Id),bf.Port(toLane.Id),af.Tangent*-1,bf.Tangent,previous,at,settings):BypassConnector(af.Port(fromLane.Id),bf.Port(toLane.Id),af.Tangent*-1,bf.Tangent,seed,connectorObstacles);
                moves.Add(new JunctionMovement(bypass.Id,new LaneEndpoint(a.Id,fromLane.Id,RoadEnd.Start),new LaneEndpoint(b.Id,toLane.Id,RoadEnd.Start),JunctionTurn.Right,path,old?.Enabled??true,true,old?.ManualPath??false));
            }
            var junction=new Junction(seed.Id,at,settings,ids,moves,islands:islands,roundabout:layout,controls:seed.Controls);for(int i=0;i<ids.Length;i++)roads[i]=RoundaboutArrows(roads[i],parameters,bypasses);
            var geometry=JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id));string error=null;
            try
            {
                foreach(var road in roads){var g=RoadGeometry.Build(road);if(!source.Area.Contains(g.Bounds.Min)||!source.Area.Contains(g.Bounds.Max))throw new ArgumentException("Rondo wychodzi poza mapę.");}
                if(!source.Area.Contains(geometry.Bounds.Min)||!source.Area.Contains(geometry.Bounds.Max))throw new ArgumentException("Powierzchnia ronda wychodzi poza mapę.");
                if(!deferPlacement)JunctionRules.ValidatePlacement(source,junction,roads,geometry,previous,preserveAttachments:true);
                if(!deferPlacement)RoadClearance.ValidateChanges(source,roads,new[]{junction});
            }
            catch(ArgumentException e){error=e.Message;}
            return new JunctionProposal(source,junction,roads.ToArray(),geometry,error,"Rondo · obwiednia, lokalne wjazdy i wyjazdy. Ctrl+Z cofa całość.");
        }
        internal static Road RoundaboutArrows(Road road,RoundaboutSettings settings,IReadOnlyList<RoundaboutBypass> bypasses)
        {
            var incomingLanes=road.Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).ToList();
            if(incomingLanes.Count==0)return road;
            bool hasBypass=bypasses!=null&&bypasses.Any(b=>b.FromApproach==road.Id);
            int count=incomingLanes.Count;
            return road.With(lanes:road.Lanes.Select(l=>
            {
                if(!l.IsMotorLane||l.Direction!=LaneDirection.AgainstAlignment)return l;
                int rank=incomingLanes.IndexOf(l);
                bool isBypass=hasBypass&&rank==0;
                LaneTurns turns;
                if(isBypass)
                {
                    turns=LaneTurns.Right;
                }
                else
                {
                    int motorIndex=hasBypass?rank-1:rank;
                    int motorCount=hasBypass?count-1:count;
                    if(motorCount<=1)
                    {
                        turns=LaneTurns.Straight|LaneTurns.Right;
                    }
                    else if(motorCount==2)
                    {
                        if(motorIndex==0)
                            turns=LaneTurns.Straight|LaneTurns.Right;
                        else
                            turns=LaneTurns.Straight|LaneTurns.Left;
                    }
                    else
                    {
                        if(motorIndex==0)
                            turns=LaneTurns.Right;
                        else if(motorIndex==motorCount-1)
                            turns=LaneTurns.Straight|LaneTurns.Left;
                        else
                            turns=LaneTurns.Straight;
                    }
                }
                return new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,l.Access,l.RightMarking,turns,l.WidthProfile,l.Carriageway);
            }));
        }
        internal static void ValidateConnections(Junction junction,IEnumerable<LaneConnection> connections,IReadOnlyDictionary<EntityId,Road> roads)
        {
            var sections=junction.Roundabout.Sections;var ids=sections.Select(s=>s.RoadId).ToHashSet();var links=connections.ToArray();
            for(int i=0;i<sections.Count;i++)
            {
                var next=links.Where(c=>c.From.RoadId==sections[i].RoadId&&c.From.End==RoadEnd.End&&c.To.RoadId==sections[(i+1)%sections.Count].RoadId&&c.To.End==RoadEnd.Start).ToArray();
                if(next.Length!=junction.Settings.Roundabout.LaneCount||next.Select(c=>c.From.LaneId).Distinct().Count()!=junction.Settings.Roundabout.LaneCount)throw new ArgumentException("Każdy pas obwiedni wymaga dokładnie jednego połączenia z następnym odcinkiem.");
            }
            foreach(var link in links.Where(c=>ids.Contains(c.From.RoadId)||ids.Contains(c.To.RoadId)))
            {
                int index=sections.ToList().FindIndex(s=>s.RoadId==link.From.RoadId);
                if(index<0||link.From.End!=RoadEnd.End||link.To.End!=RoadEnd.Start||link.To.RoadId!=sections[(index+1)%sections.Count].RoadId)throw new ArgumentException("Obwiednia może łączyć się bezpośrednio tylko ze swoim kolejnym odcinkiem; wjazdy i wyjazdy używają lokalnych torów.");
                int lane=roads[link.From.RoadId].Lanes.ToList().FindIndex(l=>l.Id==link.From.LaneId);
                if(lane<0||roads[link.To.RoadId].Lanes[lane].Id!=link.To.LaneId)throw new ArgumentException("Kontynuacja obwiedni musi zachować ten sam pas; przejście na inny pas wymaga jawnej relacji.");
            }
        }
        internal static void ValidateReferences(Junction junction,IReadOnlyDictionary<EntityId,Road> roads)
        {
            var layout=junction.Roundabout;if(layout.Sections.Count!=junction.Arms.Count*2||junction.OwnedRoads.Distinct().Count()!=junction.OwnedRoads.Count()||layout.Sections.Any(s=>!junction.Arms.Contains(s.ApproachId)||!roads.ContainsKey(s.RoadId)))throw new ArgumentException("Niekompletna obwiednia ronda.");
            if(layout.LaneChanges.Any(c=>!layout.Sections.Any(s=>s.RoadId==c.Road))||layout.LaneChanges.Count!=layout.Sections.Count*2*(junction.Settings.Roundabout.LaneCount-1))throw new ArgumentException("Niekompletny zestaw jawnych zmian pasów.");
            foreach(var bypass in layout.Bypasses)if(!junction.Arms.Contains(bypass.FromApproach)||!junction.Arms.Contains(bypass.ToApproach)||junction.Movements.Count(m=>m.Id==bypass.Id)!=1)throw new ArgumentException("Brakuje toru lub wlotu pasa omijającego.");
            for(int i=0;i<layout.Sections.Count;i++)
            {
                var a=new RoadEndpointEditing.EndFrame(roads[layout.Sections[i].RoadId],RoadEnd.End);var b=new RoadEndpointEditing.EndFrame(roads[layout.Sections[(i+1)%layout.Sections.Count].RoadId],RoadEnd.Start);
                if(Vector3d.Between(a.Point,b.Point).Length>0.001||Vector3d.Dot(a.Tangent,b.Tangent)<0.999)throw new ArgumentException("Odcinki obwiedni ronda muszą tworzyć ciągły zamknięty pierścień.");
            }
            if(!junction.Islands.Any(i=>i.Id==layout.CentralIsland&&i.Kind==JunctionIslandKind.Raised))throw new ArgumentException("Rondo wymaga wyniesionej wyspy centralnej.");
            foreach(var section in layout.Sections)
            {
                var road=roads[section.RoadId];if(road.Lanes.Count!=junction.Settings.Roundabout.LaneCount||road.Lanes.Any(l=>!l.IsMotorLane||l.Direction!=LaneDirection.AlongAlignment||Math.Abs(l.WidthMetres.Value.Value-junction.Settings.Roundabout.LaneWidth)>0.001))throw new ArgumentException("Liczba, kierunek lub szerokość pasów obwiedni nie pasują do parametrów.");
                foreach(var rule in layout.LaneChanges.Where(c=>c.Road==road.Id))
                {
                    int a=road.Lanes.ToList().FindIndex(l=>l.Id==rule.From),b=road.Lanes.ToList().FindIndex(l=>l.Id==rule.To);if(a<0||b<0||Math.Abs(a-b)!=1)throw new ArgumentException("Zmiana pasa musi dotyczyć sąsiednich pasów obwiedni.");
                    bool available=rule.Enabled&&rule.Available(AlignmentTable.Build(road.Alignment,road.Elevation).Length);
                    if(road.LaneRelations.Any(r=>r.Id==rule.Id)!=available)throw new ArgumentException("Relacja zmiany pasa nie odpowiada jawnej blokadzie lub długości okna.");
                }
                if(road.LaneRelations.Any(r=>r.Kind!=LaneRelationKind.LaneChange||!layout.LaneChanges.Any(c=>c.Id==r.Id&&c.Enabled)))throw new ArgumentException("Obwiednia zawiera niejawną relację pasów.");
            }
            var pairs=new HashSet<(EntityId,EntityId)>();foreach(var m in junction.Movements)
            {
                bool entry=junction.Arms.Contains(m.From.RoadId)&&layout.Sections.Any(s=>s.RoadId==m.To.RoadId&&s.Entry&&s.ApproachId==m.From.RoadId)&&m.From.End==RoadEnd.Start&&m.To.End==RoadEnd.Start;
                int ringIndex=layout.Sections.ToList().FindIndex(s=>s.RoadId==m.From.RoadId);var after=ringIndex<0?null:layout.Sections[(ringIndex+1)%layout.Sections.Count];
                bool exit=junction.Arms.Contains(m.To.RoadId)&&m.From.End==RoadEnd.End&&m.To.End==RoadEnd.Start&&after!=null&&!after.Entry&&after.ApproachId==m.To.RoadId;
                var bypass=layout.Bypasses.SingleOrDefault(b=>b.Id==m.Id);bool skip=bypass!=null&&bypass.FromApproach==m.From.RoadId&&bypass.ToApproach==m.To.RoadId&&m.From.End==RoadEnd.Start&&m.To.End==RoadEnd.Start;
                if(!entry&&!exit&&!skip||!pairs.Add((m.From.LaneId,m.To.LaneId)))throw new ArgumentException("Rondo dopuszcza lokalny wjazd/wyjazd i jawny pas omijający, bez innych skrótów.");
                if(skip&&(roads[m.From.RoadId].Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Id!=m.From.LaneId||roads[m.To.RoadId].Lanes.Last(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Id!=m.To.LaneId))throw new ArgumentException("Pas omijający wymaga skrajnych pasów wjazdu i wyjazdu.");
                if(m.Enabled&&!skip&&layout.Bypasses.Any(b=>entry?b.FromApproach==m.From.RoadId&&roads[m.From.RoadId].Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Id==m.From.LaneId:b.ToApproach==m.To.RoadId&&roads[m.To.RoadId].Lanes.Last(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Id==m.To.LaneId))throw new ArgumentException("Skrajny pas jest zarezerwowany dla prawoskrętu omijającego.");
                var from=roads[m.From.RoadId].Lanes.Single(l=>l.Id==m.From.LaneId);var to=roads[m.To.RoadId].Lanes.Single(l=>l.Id==m.To.LaneId);
                if((from.Direction==LaneDirection.AlongAlignment)!=(m.From.End==RoadEnd.End)||(to.Direction==LaneDirection.AlongAlignment)==(m.To.End==RoadEnd.End))throw new ArgumentException("Niezgodny kierunek przejazdu ronda.");
            }
        }
    }
}
