using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class RoundaboutSettings
    {
        public double IslandRadius { get; }
        public double LaneWidth { get; }
        public double ApronWidth { get; }
        public double ApronHeight { get; }
        public double Shoulder { get; }
        public VehicleAccess ApronAccess { get; }
        public double LaneRadius=>IslandRadius+ApronWidth+LaneWidth/2;
        public double OuterRadius=>IslandRadius+ApronWidth+LaneWidth;
        public RoundaboutSettings(double islandRadius=8,double laneWidth=3.5,double apronWidth=1.5,double apronHeight=0.04,double shoulder=0.75,VehicleAccess apronAccess=VehicleAccess.Emergency|VehicleAccess.Heavy)
        {
            foreach(double value in new[]{islandRadius,laneWidth,apronWidth,apronHeight,shoulder})Measurements.Finite(value,"roundabout");
            if(islandRadius<0.5||islandRadius>100||laneWidth<3||laneWidth>5||apronWidth<0||apronWidth>5||apronHeight<0.02||apronHeight>0.15||shoulder<0||shoulder>3||(apronAccess&~VehicleAccess.All)!=0)throw new ArgumentException("Rondo: wyspa o promieniu 0,5–100 m, pas 3–5 m, pierścień 0–5 m, wysokość 0,02–0,15 m, pobocze 0–3 m.");
            if(islandRadius+apronWidth+laneWidth/2<6.5)throw new ArgumentException("Za ciasna obwiednia. Przy małej wyspie zwiększ przejezdny pierścień, aby zachować bezpieczny promień toru.");
            IslandRadius=islandRadius;LaneWidth=laneWidth;ApronWidth=apronWidth;ApronHeight=apronHeight;Shoulder=shoulder;ApronAccess=apronAccess;
        }
        public RoundaboutSettings With(double? radius=null,double? width=null,double? apron=null,double? height=null,double? shoulder=null,VehicleAccess? access=null)
        {
            double r=radius??IslandRadius,w=width??LaneWidth,a=apron??ApronWidth;
            if(!apron.HasValue&&(radius.HasValue||width.HasValue))a=Math.Max(a,6.5-r-w/2);
            return new RoundaboutSettings(r,w,a,height??ApronHeight,shoulder??Shoulder,access??ApronAccess);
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
        public RoundaboutLayout(EntityId central,EntityId apron,IEnumerable<RoundaboutSection> sections)
        {
            CentralIsland=central;Apron=apron;Sections=Array.AsReadOnly(sections.ToArray());
            if(central.IsEmpty||apron.IsEmpty||central==apron||Sections.Any(s=>s==null)||Sections.Select(s=>s.RoadId).Distinct().Count()!=Sections.Count||Sections.Select(s=>(s.ApproachId,s.Entry)).Distinct().Count()!=Sections.Count)throw new ArgumentException("Niepoprawny układ obwiedni ronda.");
        }
    }
    public static class RoundaboutGenerator
    {
        public static IReadOnlyList<LaneConnection> Continuations(Junction junction,IReadOnlyDictionary<EntityId,Road> roads,IEnumerable<LaneConnection> previous=null)
        {
            var old=(previous??Array.Empty<LaneConnection>()).ToArray();var sections=junction.Roundabout.Sections;var links=new List<LaneConnection>();
            for(int i=0;i<sections.Count;i++)
            {
                var a=roads[sections[i].RoadId];var b=roads[sections[(i+1)%sections.Count].RoadId];var from=new LaneEndpoint(a.Id,a.Lanes.Single().Id,RoadEnd.End);var to=new LaneEndpoint(b.Id,b.Lanes.Single().Id,RoadEnd.Start);
                links.Add(old.FirstOrDefault(c=>RoadPorts.Same(c.From,from)&&RoadPorts.Same(c.To,to))??new LaneConnection(EntityId.New(),from,to));
            }
            return links.AsReadOnly();
        }
        internal static IReadOnlyList<Point2d> Circle(double radius)
        {int count=Math.Max(64,Math.Min(256,(int)Math.Ceiling(2*Math.PI*radius/0.3)));return Array.AsReadOnly(Enumerable.Range(0,count).Select(i=>new Point2d(radius*Math.Cos(i*2*Math.PI/count),radius*Math.Sin(i*2*Math.PI/count))).ToArray());}
        private static ReferenceAlignment Arc(WorldPoint centre,double radius,double from,double to)
        {
            int count=Math.Max(1,(int)Math.Ceiling((to-from)/(Math.PI/4)));var segments=new List<AlignmentSegment>();
            WorldPoint P(double a)=>new WorldPoint(centre.X+radius*Math.Cos(a),0,centre.Z+radius*Math.Sin(a));
            for(int i=0;i<count;i++){double a=from+(to-from)*i/count,b=from+(to-from)*(i+1)/count,k=4.0/3*Math.Tan((b-a)/4)*radius;var p=P(a);var q=P(b);segments.Add(AlignmentSegment.Bezier(p,new WorldPoint(p.X-k*Math.Sin(a),0,p.Z+k*Math.Cos(a)),new WorldPoint(q.X+k*Math.Sin(b),0,q.Z-k*Math.Cos(b)),q));}
            return new ReferenceAlignment(segments);
        }
        public const double ConnectorMinimumRadius=3.5;
        internal static ReferenceAlignment Connector(WorldPoint start,WorldPoint end,Vector3d incoming,Vector3d outgoing,Junction junction,IReadOnlyList<JunctionIslandGeometry> obstacles,bool entry)
        {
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
        public static JunctionProposal Create(MapDocument source,WorldPoint centre,JunctionSettings settings,Junction previous,EntityId? id,IReadOnlyList<EntityId> armIds,bool deferPlacement,bool resolveIslandConflicts)
        {
            if(previous!=null&&previous.Roundabout==null)throw new ArgumentException("Konwersja istniejącego skrzyżowania w rondo należy do osobnej operacji.");
            var at=new WorldPoint(centre.X,settings.Height,centre.Z);var ids=armIds?.ToArray()??previous?.Arms.ToArray()??settings.Approaches.Select(_=>EntityId.New()).ToArray();
            if(ids.Length!=settings.Approaches.Count||ids.Distinct().Count()!=ids.Length)throw new ArgumentException("Niepoprawne wloty ronda.");
            var parameters=settings.Roundabout;var roads=new List<Road>();var moves=new List<JunctionMovement>();
            var centralId=previous?.Roundabout.CentralIsland??EntityId.New();var apronId=previous?.Roundabout.Apron??EntityId.New();var islands=previous?.Islands.ToList()??new List<JunctionIsland>();
            var central=islands.SingleOrDefault(i=>i.Id==centralId);
            if(central==null){if(previous!=null)throw new ArgumentException("Rondo wymaga wyspy centralnej; nie można jej usunąć.");central=JunctionIsland.Create(JunctionIslandKind.Raised,JunctionIslandShape.Circle,parameters.IslandRadius*2);central=new JunctionIsland(centralId,central.Kind,central.Contour,0.15);islands.Add(central);}
            else if(Math.Abs(previous.Settings.Roundabout.IslandRadius-parameters.IslandRadius)>1e-9){double ratio=parameters.IslandRadius/previous.Settings.Roundabout.IslandRadius;central=central.With(contour:central.Contour.Select(p=>new Point2d(p.X*ratio,p.Y*ratio)));islands[islands.FindIndex(i=>i.Id==centralId)]=central;}
            var angles=settings.Approaches.Select((a,i)=>{var p=settings.Start(at,i);return(angle:(Math.Atan2(p.Z-at.Z,p.X-at.X)*180/Math.PI+360)%360,index:i);}).OrderBy(a=>a.angle).ToArray();var events=new List<(double angle,EntityId arm,bool entry)>();
            for(int n=0;n<angles.Length;n++)
            {
                int i=angles[n].index;var a=settings.Approaches[i];if(a.Incoming>1||a.Outgoing>1)throw new ArgumentException("Pierwszy etap ronda obsługuje jeden pas wjazdowy i jeden wyjazdowy na wlot.");
                double before=(angles[n].angle-angles[(n+angles.Length-1)%angles.Length].angle+360)%360,after=(angles[(n+1)%angles.Length].angle-angles[n].angle+360)%360;
                if(Math.Min(before,after)<10)throw new ArgumentException("Wloty ronda są zbyt blisko kątowo.");double delta=Math.Min(36,Math.Min(before,after)*0.47);
                events.Add((((angles[n].angle-delta+360)%360)*Math.PI/180,ids[i],false));events.Add((((angles[n].angle+delta)%360)*Math.PI/180,ids[i],true));
                var start=settings.Start(at,i);if(Vector3d.Between(at,start).HorizontalLength<parameters.OuterRadius+6)throw new ArgumentException("Odsuń przekrój wlotu co najmniej 6 m od zewnętrznej krawędzi ronda.");
                var profile=a.Profile();profile=source.Entities.TryGetValue(ids[i],out var old)&&old is Road oldRoad?RoadProfiles.MatchToRoad(profile,oldRoad):profile.Instantiate();var p=new WorldPoint(start.X,0,start.Z);var q=(settings.Outward(i)*a.Length).AddTo(p);
                roads.Add(profile.Apply(RoadAuthoring.Segment(ids[i],"Wlot ronda "+(i+1),AlignmentSegment.Line(p,q),profile.Lanes,settings.Height,settings.Height)));
            }
            events=events.OrderBy(e=>e.angle).ToList();var sections=new List<RoundaboutSection>();
            for(int i=0;i<events.Count;i++)
            {
                var e=events[i];var old=previous?.Roundabout.Sections.SingleOrDefault(s=>s.ApproachId==e.arm&&s.Entry==e.entry);var roadId=old?.RoadId??EntityId.New();var profile=RoadProfiles.Create(1,parameters.LaneWidth,false);profile=source.Entities.TryGetValue(roadId,out var entity)&&entity is Road road?RoadProfiles.MatchToRoad(profile,road):profile.Instantiate();
                double end=i+1==events.Count?events[0].angle+2*Math.PI:events[i+1].angle;var alignment=Arc(at,parameters.LaneRadius,e.angle,end);roads.Add(new Road(roadId,"Jezdnia obwiedniowa",alignment,profile.Lanes,ElevationProfile.Constant(settings.Height),leftMarking:BoundaryMarking.Solid));sections.Add(new RoundaboutSection(roadId,e.arm,e.entry));
            }
            var layout=new RoundaboutLayout(centralId,apronId,sections);var seed=new Junction(previous?.Id??id??EntityId.New(),at,settings,ids,Array.Empty<JunctionMovement>(),islands:islands,roundabout:layout);var obstacles=RoundaboutGeometry.Islands(seed);
            for(int i=0;i<events.Count;i++)
            {
                var e=events[i];var arm=roads.Single(r=>r.Id==e.arm);var ring=roads.Single(r=>r.Id==sections[e.entry?i:(i+events.Count-1)%events.Count].RoadId);var lane=arm.Lanes.FirstOrDefault(l=>l.IsMotorLane&&l.Direction==(e.entry?LaneDirection.AgainstAlignment:LaneDirection.AlongAlignment));if(lane==null)continue;
                var ringLane=ring.Lanes.Single();var af=new RoadEndpointEditing.EndFrame(arm,RoadEnd.Start);var rf=new RoadEndpointEditing.EndFrame(ring,e.entry?RoadEnd.Start:RoadEnd.End);
                var from=e.entry?new LaneEndpoint(arm.Id,lane.Id,RoadEnd.Start):new LaneEndpoint(ring.Id,ringLane.Id,RoadEnd.End);var to=e.entry?new LaneEndpoint(ring.Id,ringLane.Id,RoadEnd.Start):new LaneEndpoint(arm.Id,lane.Id,RoadEnd.Start);
                var start=e.entry?af.Port(lane.Id):rf.Port(ringLane.Id);var end=e.entry?rf.Port(ringLane.Id):af.Port(lane.Id);var incoming=e.entry?af.Tangent*-1:rf.Tangent;var outgoing=e.entry?rf.Tangent:af.Tangent;
                var old=previous?.Movements.SingleOrDefault(m=>e.entry?m.From.RoadId==arm.Id:m.To.RoadId==arm.Id);ReferenceAlignment path;
                if(old?.ManualPath==true)path=JunctionPathEditing.Retarget(old.Path,start,end,incoming,outgoing,previous,at,settings);else path=Connector(start,end,incoming,outgoing,seed,obstacles,e.entry);
                var move=new JunctionMovement(old?.Id??EntityId.New(),from,to,JunctionTurn.Right,path,old?.Enabled??true,false,old?.ManualPath??false);
                if(resolveIslandConflicts&&move.Enabled&&JunctionIslandRules.PathAccess(seed,AlignmentTable.Build(path),obstacles,VehicleAccess.All)==VehicleAccess.None)move=move.WithEnabled(false);moves.Add(move);
            }
            var junction=new Junction(seed.Id,at,settings,ids,moves,islands:islands,roundabout:layout);for(int i=0;i<ids.Length;i++)roads[i]=JunctionGenerator.Arrows(roads[i],moves);
            var geometry=JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id));string error=null;
            try
            {
                foreach(var road in roads){var g=RoadGeometry.Build(road);if(!source.Area.Contains(g.Bounds.Min)||!source.Area.Contains(g.Bounds.Max))throw new ArgumentException("Rondo wychodzi poza mapę.");}
                if(!source.Area.Contains(geometry.Bounds.Min)||!source.Area.Contains(geometry.Bounds.Max))throw new ArgumentException("Powierzchnia ronda wychodzi poza mapę.");
                if(!deferPlacement)JunctionRules.ValidatePlacement(source,junction,roads,geometry,previous,preserveAttachments:true);
            }
            catch(ArgumentException e){error=e.Message;}
            return new JunctionProposal(source,junction,roads.ToArray(),geometry,error,"Rondo jednopasmowe · obwiednia, lokalne wjazdy i wyjazdy. Ctrl+Z cofa całość.");
        }
        internal static void ValidateConnections(Junction junction,IEnumerable<LaneConnection> connections)
        {
            var sections=junction.Roundabout.Sections;var ids=sections.Select(s=>s.RoadId).ToHashSet();var links=connections.ToArray();
            for(int i=0;i<sections.Count;i++)
                if(links.Count(c=>c.From.RoadId==sections[i].RoadId&&c.From.End==RoadEnd.End&&c.To.RoadId==sections[(i+1)%sections.Count].RoadId&&c.To.End==RoadEnd.Start)!=1)throw new ArgumentException("Każdy odcinek obwiedni wymaga dokładnie jednego połączenia z następnym.");
            foreach(var link in links.Where(c=>ids.Contains(c.From.RoadId)||ids.Contains(c.To.RoadId)))
            {
                int index=sections.ToList().FindIndex(s=>s.RoadId==link.From.RoadId);
                if(index<0||link.From.End!=RoadEnd.End||link.To.End!=RoadEnd.Start||link.To.RoadId!=sections[(index+1)%sections.Count].RoadId)throw new ArgumentException("Obwiednia może łączyć się bezpośrednio tylko ze swoim kolejnym odcinkiem; wjazdy i wyjazdy używają lokalnych torów.");
            }
        }
        internal static void ValidateReferences(Junction junction,IReadOnlyDictionary<EntityId,Road> roads)
        {
            var layout=junction.Roundabout;if(layout.Sections.Count!=junction.Arms.Count*2||junction.OwnedRoads.Distinct().Count()!=junction.OwnedRoads.Count()||layout.Sections.Any(s=>!junction.Arms.Contains(s.ApproachId)||!roads.ContainsKey(s.RoadId)))throw new ArgumentException("Niekompletna obwiednia ronda.");
            for(int i=0;i<layout.Sections.Count;i++)
            {
                var a=new RoadEndpointEditing.EndFrame(roads[layout.Sections[i].RoadId],RoadEnd.End);var b=new RoadEndpointEditing.EndFrame(roads[layout.Sections[(i+1)%layout.Sections.Count].RoadId],RoadEnd.Start);
                if(Vector3d.Between(a.Point,b.Point).Length>0.001||Vector3d.Dot(a.Tangent,b.Tangent)<0.999)throw new ArgumentException("Odcinki obwiedni ronda muszą tworzyć ciągły zamknięty pierścień.");
            }
            if(!junction.Islands.Any(i=>i.Id==layout.CentralIsland&&i.Kind==JunctionIslandKind.Raised))throw new ArgumentException("Rondo wymaga wyniesionej wyspy centralnej.");
            foreach(var section in layout.Sections){var road=roads[section.RoadId];if(road.Lanes.Count!=1||!road.Lanes[0].IsMotorLane||road.Lanes[0].Direction!=LaneDirection.AlongAlignment||Math.Abs(road.Lanes[0].WidthMetres.Value.Value-junction.Settings.Roundabout.LaneWidth)>0.001)throw new ArgumentException("Obwiednia ronda wymaga jednego skierowanego pasa.");}
            var pairs=new HashSet<(EntityId,EntityId)>();foreach(var m in junction.Movements)
            {
                bool entry=junction.Arms.Contains(m.From.RoadId)&&layout.Sections.Any(s=>s.RoadId==m.To.RoadId&&s.Entry&&s.ApproachId==m.From.RoadId)&&m.From.End==RoadEnd.Start&&m.To.End==RoadEnd.Start;
                int ringIndex=layout.Sections.ToList().FindIndex(s=>s.RoadId==m.From.RoadId);var after=ringIndex<0?null:layout.Sections[(ringIndex+1)%layout.Sections.Count];
                bool exit=junction.Arms.Contains(m.To.RoadId)&&m.From.End==RoadEnd.End&&m.To.End==RoadEnd.Start&&after!=null&&!after.Entry&&after.ApproachId==m.To.RoadId;
                if(!entry&&!exit||!pairs.Add((m.From.LaneId,m.To.LaneId)))throw new ArgumentException("Rondo dopuszcza lokalny wjazd/wyjazd, bez skrótów między wlotami.");
                var from=roads[m.From.RoadId].Lanes.Single(l=>l.Id==m.From.LaneId);var to=roads[m.To.RoadId].Lanes.Single(l=>l.Id==m.To.LaneId);
                if((from.Direction==LaneDirection.AlongAlignment)!=(m.From.End==RoadEnd.End)||(to.Direction==LaneDirection.AlongAlignment)==(m.To.End==RoadEnd.End))throw new ArgumentException("Niezgodny kierunek przejazdu ronda.");
            }
        }
    }
}
