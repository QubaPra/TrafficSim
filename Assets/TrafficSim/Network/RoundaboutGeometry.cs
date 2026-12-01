using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public static class RoundaboutGeometry
    {
        private static IReadOnlyList<Point2d> Rectangle(RoadEndpointEditing.EndFrame frame,double left,double right,double length,WorldPoint origin)
        {
            Point2d P(double side,double along){var at=(frame.Right*side+frame.Tangent*along).AddTo(frame.Point);return new Point2d(at.X-origin.X,at.Z-origin.Z);}
            var polygon=new[]{P(left,-.001),P(right,-.001),P(right,length),P(left,length)};if(PlanarPolygons.Area(polygon)<0)Array.Reverse(polygon);return polygon;
        }
        internal static IReadOnlyList<IReadOnlyList<Point2d>> DockingAreas(Junction junction,IReadOnlyDictionary<EntityId,Road> roads,Road road)
        {
            var result=new List<IReadOnlyList<Point2d>>();if(junction.Roundabout==null||junction.OwnedRoads.Contains(road.Id))return result;
            var curve=new RoundaboutCurve(junction.Settings);var r=junction.Settings.Roundabout;
            IReadOnlyList<Point2d> outerRing=null;
            foreach(var end in new[]{RoadEnd.Start,RoadEnd.End})
            {
                var own=new RoadEndpointEditing.EndFrame(road,end);
                for(int armIndex=0;armIndex<junction.Arms.Count;armIndex++)
                {
                    var id=junction.Arms[armIndex];
                    var peer=new RoadEndpointEditing.EndFrame(roads[id],RoadEnd.End);
                    if(Vector3d.Dot(own.Tangent,peer.Tangent)*(end==RoadEnd.Start?1:-1)<.999)continue;
                    bool match=road.Lanes.Where(l=>l.IsTrafficLane&&own.Section.Widths[own.Index(l.Id)]>.1).Any(l=>peer.Road.Lanes.Where(p=>p.IsTrafficLane&&peer.Section.Widths[peer.Index(p.Id)]>.1).Any(p=>((l.Direction==LaneDirection.AlongAlignment)==(end==RoadEnd.End))!=(p.Direction==LaneDirection.AlongAlignment)&&(l.Access&p.Access)!=VehicleAccess.None&&Vector3d.Between(own.Port(l.Id),peer.Port(p.Id)).Length<.001));
                    if(!match)continue;
                    var right=own.Right;double lo=own.Section.Boundaries[0],hi=own.Section.Boundaries.Last();
                    double minSide=Math.Min(lo,hi)-.05,maxSide=Math.Max(lo,hi)+.05,depth=0;
                    if(r.FlushPorts)
                    {
                        var support=curve.At(curve.ParameterAtNormal(Math.Atan2(peer.Tangent.Z,peer.Tangent.X)),r.ApronWidth+r.LaneWidth*r.LaneCount+r.Shoulder).point;
                        var world=new WorldPoint(junction.Centre.X+support.X,junction.Centre.Y,junction.Centre.Z+support.Y);
                        depth=Math.Max(depth,Vector3d.Dot(Vector3d.Between(own.Point,world),peer.Tangent)+.02);
                        outerRing??=curve.Contour(r.ApronWidth+r.LaneWidth*r.LaneCount+r.Shoulder);
                        foreach(var pt in outerRing)
                        {
                            var d=Vector3d.Between(own.Point,new WorldPoint(junction.Centre.X+pt.X,junction.Centre.Y,junction.Centre.Z+pt.Y));
                            double lat=Vector3d.Dot(d,right);
                            if(lat>=minSide-1.0&&lat<=maxSide+1.0)
                                depth=Math.Max(depth,Vector3d.Dot(d,peer.Tangent)+.02);
                        }
                    }
                    var app=junction.Settings.Approaches[armIndex];
                    if(app.HasSplitterIsland||(r.SplitterIslands&&app.Incoming>0&&app.Outgoing>0))
                    {
                        double sLen=app.SplitterLength>.1?app.SplitterLength:r.SplitterLength;
                        var startPt=junction.Settings.Start(junction.Centre,armIndex);
                        depth=Math.Max(depth,Vector3d.Dot(Vector3d.Between(own.Point,(peer.Tangent*sLen).AddTo(startPt)),peer.Tangent)+.05);
                    }
                    if(depth>0)
                    {
                        Point2d P(double side,double along){var p=(right*side+peer.Tangent*along).AddTo(own.Point);return new Point2d(p.X,p.Z);}
                        var polygon=new[]{P(minSide,-.02),P(maxSide,-.02),P(maxSide,Math.Max(.01,depth)),P(minSide,Math.Max(.01,depth))};if(PlanarPolygons.Area(polygon)<0)Array.Reverse(polygon);result.Add(polygon);
                    }
                }
            }
            return result;
        }
        internal static IReadOnlyList<JunctionIslandGeometry> Islands(Junction junction)
        {
            var result=junction.Islands.Select(i=>new JunctionIslandGeometry(i,junction.Settings)).ToList();var central=result.Single(i=>i.Island.Id==junction.Roundabout.CentralIsland);var r=junction.Settings.Roundabout;
            var apronShape=r.Shape.IsCircle?JunctionIsland.Create(JunctionIslandKind.Traversable,JunctionIslandShape.Circle,2*(r.IslandRadius+r.ApronWidth)):new JunctionIsland(junction.Roundabout.Apron,JunctionIslandKind.Traversable,new RoundaboutCurve(r.IslandRadius,r.Shape).IslandContour(r.ApronWidth),r.ApronHeight,r.ApronAccess);var curve=new RoundaboutCurve(junction.Settings);var outside=r.Shape.IsCircle?apronShape.LocalContour(junction.Settings):curve.Contour(r.ApronWidth);
            if(central.Contour.Any(p=>!curve.Contains(p,r.ApronWidth+0.001)))throw new ArgumentException("Wyspa centralna musi zmieścić się wewnątrz pierścienia ronda.");
            if(r.ApronWidth>0)
            {
                var data=new JunctionIsland(junction.Roundabout.Apron,JunctionIslandKind.Traversable,apronShape.Contour,r.ApronHeight,r.ApronAccess);
                result.Add(new JunctionIslandGeometry(data,outside,PolygonBackend.Combine(new[]{outside},new[]{central.Contour},PolygonOperation.Difference)));
            }
            for(int i=0;i<result.Count;i++)for(int j=0;j<i;j++)
                if(PolygonBackend.Combine(result[i].Contours,result[j].Contours,PolygonOperation.Intersection).Sum(p=>Math.Abs(PlanarPolygons.Area(p)))>0.00001)throw new ArgumentException("Wyspy ronda nie mogą się nakładać.");
            return result.AsReadOnly();
        }
        internal static JunctionGeometry Build(Junction junction,IReadOnlyDictionary<EntityId,Road> roads,bool validatePaths)
        {
            JunctionRules.ValidateReferences(junction,roads);var r=junction.Settings.Roundabout;var origin=junction.Centre;var islands=Islands(junction);
            var curve=new RoundaboutCurve(junction.Settings);double ringOffset=r.ApronWidth+r.LaneWidth*r.LaneCount;
            var coreParts=new List<IReadOnlyList<Point2d>>{curve.Contour(ringOffset)};var outerParts=new List<IReadOnlyList<Point2d>>{curve.Contour(ringOffset+r.Shoulder)};
            foreach(var isl in islands.Where(i=>i.Island.Id!=junction.Roundabout.CentralIsland&&i.Island.Id!=junction.Roundabout.Apron))
            {
                coreParts.Add(isl.Contour);outerParts.Add(isl.Contour);
            }
            var paths=new Dictionary<EntityId,AlignmentTable>();var masks=new Dictionary<EntityId,VehicleAccess>();var common=new Dictionary<EntityId,VehicleAccess>();
            Point2d Local(WorldPoint p)=>new Point2d(p.X-origin.X,p.Z-origin.Z);
            foreach(var movement in junction.Movements)
            {
                for(int i=1;i<movement.Path.Segments.Count;i++)if(Vector3d.Dot(CurveMath.Derivative(movement.Path.Segments[i-1],1).Normalized,CurveMath.Derivative(movement.Path.Segments[i],0).Normalized)<0.999)throw new ArgumentException("Wewnętrzne punkty łącznika ronda wymagają zgodnych stycznych.");
                var table=AlignmentTable.Build(movement.Path,tolerance:new GeometryToleranceProfile(0.02,0.5));paths.Add(movement.Id,table);
                if(PolylineIntersections.HasSelfIntersection(table.Samples.Select(s=>s.Point).ToArray(),false))throw new ArgumentException("Łącznik ronda tworzy pętlę. Zmień kąt lub odległość wlotu.");
                var from=new RoadEndpointEditing.EndFrame(roads[movement.From.RoadId],movement.From.End);var to=new RoadEndpointEditing.EndFrame(roads[movement.To.RoadId],movement.To.End);bool entry=junction.Arms.Contains(movement.From.RoadId);bool bypass=junction.Roundabout.Bypasses.Any(b=>b.Id==movement.Id);
                var approach=junction.Settings.Approaches[junction.Arms.ToList().IndexOf(entry?movement.From.RoadId:movement.To.RoadId)];
                common[movement.Id]=from.Road.Lanes.Single(l=>l.Id==movement.From.LaneId).Access&to.Road.Lanes.Single(l=>l.Id==movement.To.LaneId).Access;
                var movementObstacles=islands.Where(i=>!junction.Roundabout.SplitterIslands.Contains(i.Island.Id)&&!junction.Roundabout.TurbineSeparators.Contains(i.Island.Id)).ToArray();
                masks[movement.Id]=JunctionIslandRules.PathAccess(junction,table,movementObstacles,common[movement.Id]);
                if(bypass&&table.Samples.Any(s=>curve.Contains(Local(s.Point),ringOffset+Math.Max(approach.LaneWidth,junction.Settings.Approaches[junction.Arms.ToList().IndexOf(movement.To.RoadId)].LaneWidth)/2+0.1)))throw new ArgumentException("Pas omijający musi pozostać poza całą obwiednią, także po ręcznej edycji.");
                if(validatePaths)
                {
                    if(Vector3d.Between(table.PointAt(0),from.Port(movement.From.LaneId)).Length>0.001||Vector3d.Between(table.PointAt(movement.Path.Segments.Count),to.Port(movement.To.LaneId)).Length>0.001||Vector3d.Dot(table.AxisDerivative(0).Normalized,from.Tangent*(movement.From.End==RoadEnd.End?1:-1))<0.999||Vector3d.Dot(table.AxisDerivative(movement.Path.Segments.Count).Normalized,to.Tangent*(movement.To.End==RoadEnd.Start?1:-1))<0.999)throw new ArgumentException("Łącznik ronda nie pasuje do zaczepów i stycznych.");
                    if(movement.Enabled&&masks[movement.Id]==VehicleAccess.None)throw new ArgumentException("Łącznik ronda przecina wyspę. Popraw jego tor albo go wyłącz.");
                }
                foreach(var sample in table.Samples)
                {
                    int index=Math.Min((int)sample.Parameter,movement.Path.Segments.Count-1);double t=sample.Parameter-index;var d=CurveMath.Derivative(movement.Path.Segments[index],t);var dd=CurveMath.SecondDerivative(movement.Path.Segments[index],t);double speed=d.HorizontalLength;
                    if(Math.Abs(sample.Point.Y-origin.Y)>0.001||speed<0.00001||!junction.Settings.BoundaryDriven&&Math.Abs(d.X*dd.Z-d.Z*dd.X)/(speed*speed*speed)>1.0/RoundaboutGenerator.ConnectorMinimumRadius)throw new ArgumentException("Łącznik ronda wymaga płaskiego przebiegu i promienia co najmniej 3,5 m dla niskoprędkościowego łącznika.");
                }
                bool reserved=!movement.Enabled&&!bypass&&junction.Roundabout.Bypasses.Any(b=>entry?b.FromApproach==movement.From.RoadId&&from.Road.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Id==movement.From.LaneId:b.ToApproach==movement.To.RoadId&&to.Road.Lanes.Last(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Id==movement.To.LaneId);
                if(reserved)continue;
                void AddRibbon(List<IReadOnlyList<Point2d>> list,double extra)
                {
                    double wa=approach.LaneWidth/2,wb=bypass?junction.Settings.Approaches[junction.Arms.ToList().IndexOf(movement.To.RoadId)].LaneWidth/2:r.LaneWidth/2;
                    var left=new List<Point2d>();var right=new List<Point2d>();
                    foreach(var sample in table.Samples)
                    {
                        double t=sample.Station/table.Length,width=entry?wa+(wb-wa)*t:wb+(wa-wb)*t;var normal=new Vector3d(sample.Tangent.Z,0,-sample.Tangent.X);
                        left.Add(Local((normal*-width).AddTo(sample.Point)));right.Add(Local((normal*(width+extra)).AddTo(sample.Point)));
                    }
                    right.Reverse();var polygon=left.Concat(right).ToArray();if(PlanarPolygons.Area(polygon)<0)Array.Reverse(polygon);list.Add(polygon);
                }
                if(!r.FlushPorts){AddRibbon(coreParts,0);AddRibbon(outerParts,entry?approach.LeftShoulder:approach.RightShoulder);}
            }
            if(junction.Settings.BoundaryDriven&&!r.FlushPorts)
            {
                foreach(var id in junction.Arms)
                {
                    var road=roads[id];var a=new RoadEndpointEditing.EndFrame(road,RoadEnd.Start);var b=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);
                    IReadOnlyList<Point2d> Strip(double left,double right)=>new[]{Local((a.Right*left).AddTo(a.Point)),Local((b.Right*left).AddTo(b.Point)),Local((b.Right*right).AddTo(b.Point)),Local((a.Right*right).AddTo(a.Point))};
                    int first=road.Lanes.ToList().FindIndex(l=>l.IsMotorLane),last=road.Lanes.ToList().FindLastIndex(l=>l.IsMotorLane);
                    coreParts.Add(Strip(a.Section.Boundaries[first],a.Section.Boundaries[last+1]));outerParts.Add(Strip(a.Section.Boundaries[0],a.Section.Boundaries.Last()));
                }
            }
            var ringShoulder=curve.Contour(ringOffset+r.Shoulder);
            if(r.FlushPorts)for(int armIdx=0;armIdx<junction.Arms.Count;armIdx++)
            {
                var id=junction.Arms[armIdx];var app=junction.Settings.Approaches[armIdx];
                var road=roads[id];var frame=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);int first=road.Lanes.ToList().FindIndex(l=>l.IsMotorLane),last=road.Lanes.ToList().FindLastIndex(l=>l.IsMotorLane);
                if(Math.Abs(app.DeflectionDegrees)>1e-6)
                {
                    double span=Math.Abs(frame.Section.Boundaries.Last()-frame.Section.Boundaries[0]);
                    double throatDepth=Math.Min(r.IslandRadius+r.ApronWidth+r.LaneWidth*0.5,JunctionApproach.SocketLength+span*Math.Abs(Math.Sin(app.DeflectionDegrees*Math.PI/180))+r.Shoulder+0.5);
                    IReadOnlyList<Point2d> InwardRect(double l,double rt){Point2d P(double side,double along){var at=(frame.Right*side+frame.Tangent*along).AddTo(frame.Point);return new Point2d(at.X-origin.X,at.Z-origin.Z);}var poly=new[]{P(l,-throatDepth),P(rt,-throatDepth),P(rt,.001),P(l,.001)};if(PlanarPolygons.Area(poly)<0)Array.Reverse(poly);return poly;}
                    outerParts.Add(InwardRect(frame.Section.Boundaries[0],frame.Section.Boundaries.Last()));
                    coreParts.Add(InwardRect(frame.Section.Boundaries[first],frame.Section.Boundaries[last+1]));
                }
                var cap=Rectangle(frame,frame.Section.Boundaries[first],frame.Section.Boundaries[last+1],2*(r.OuterRadius+r.Shoulder+1),origin);
                coreParts.AddRange(PolygonBackend.Combine(new[]{cap},new[]{ringShoulder},PolygonOperation.Intersection));
            }
            var axes=junction.Movements.Where(m=>m.Enabled).Select(m=>paths[m.Id]).ToArray();
            for(int a=0;a<axes.Length;a++)for(int b=a+1;b<axes.Length;b++)
            for(int i=1;i<axes[a].Samples.Count;i++)for(int j=1;j<axes[b].Samples.Count;j++)
            {
                var p=axes[a].Samples[i-1].Point;var q=axes[a].Samples[i].Point;var u=axes[b].Samples[j-1].Point;var v=axes[b].Samples[j].Point;
                if(Math.Max(p.X,q.X)<Math.Min(u.X,v.X)||Math.Max(u.X,v.X)<Math.Min(p.X,q.X)||Math.Max(p.Z,q.Z)<Math.Min(u.Z,v.Z)||Math.Max(u.Z,v.Z)<Math.Min(p.Z,q.Z))continue;
                double dx=q.X-p.X,dz=q.Z-p.Z,ex=v.X-u.X,ez=v.Z-u.Z,den=dx*ez-dz*ex;if(Math.Abs(den)<1e-12)continue;
                double t=((u.X-p.X)*ez-(u.Z-p.Z)*ex)/den,s=((u.X-p.X)*dz-(u.Z-p.Z)*dx)/den;
                if(t>1e-6&&t<1-1e-6&&s>1e-6&&s<1-1e-6&&!curve.Contains(Local(CurveMath.Lerp(p,q,t)),ringOffset+0.01))throw new ArgumentException("Wjazdy/wyjazdy krzyżują się poza obwiednią. Rozsuń wloty kątowo lub powiększ rondo.");
            }
            var core=PolygonBackend.Combine(coreParts,null,PolygonOperation.Union);var outer=PolygonBackend.Combine(outerParts,null,PolygonOperation.Union);
            if(core.Count(c=>PlanarPolygons.Area(c)>0)>1)core=PolygonBackend.CloseGaps(core,0.001);
            if(outer.Count(c=>PlanarPolygons.Area(c)>0)>1)outer=PolygonBackend.CloseGaps(outer,0.001);
            if(junction.Settings.BoundaryDriven)
            {
                // Splitter islands are authored separately; derived connector gaps are paved over.
                core=core.Where(c=>PlanarPolygons.Area(c)>0).ToArray();outer=outer.Where(c=>PlanarPolygons.Area(c)>0).ToArray();
            }
            if(core.Count==0||outer.Count==0||core.Count(c=>PlanarPolygons.Area(c)>0)!=1||outer.Count(c=>PlanarPolygons.Area(c)>0)!=1)throw new ArgumentException("Wloty ronda nie łączą się z obwiednią w jeden obszar.");
            foreach(var island in islands)if(PolygonBackend.Combine(island.Contours,core,PolygonOperation.Difference).Sum(p=>Math.Abs(PlanarPolygons.Area(p)))>0.00001)throw new ArgumentException("Wyspa leży poza nawierzchnią ronda.");
            var circulation=new Dictionary<EntityId,AlignmentTable>();
            foreach(var section in junction.Roundabout.Sections)
            {
                var road=roads[section.RoadId];var table=AlignmentTable.Build(road.Alignment,road.Elevation,tolerance:new GeometryToleranceProfile(0.02,0.5));
                if(!r.Shape.IsCircle)curve.ValidateAxis(road.Alignment,origin,r.ApronWidth+r.LaneWidth*r.LaneCount/2);
                foreach(var sample in table.Samples)
                {
                    double distance=Vector3d.Between(origin,sample.Point).HorizontalLength;var tangent=sample.Tangent;var radial=Vector3d.Between(origin,sample.Point).Normalized;
                    if(r.Shape.IsCircle&&(Math.Abs(distance-r.LaneRadius)>0.01||radial.X*tangent.Z-radial.Z*tangent.X<0.99)||Math.Abs(sample.Point.Y-origin.Y)>0.001)throw new ArgumentException("Obwiednia musi być ciągłym pasem przeciwnie do ruchu wskazówek zegara.");
                }
                double start=curve.ParameterAtAngle(Math.Atan2(table.Samples[0].Point.Z-origin.Z,table.Samples[0].Point.X-origin.X),r.ApronWidth+r.LaneWidth*r.LaneCount/2),end=curve.ParameterAtAngle(Math.Atan2(table.Samples.Last().Point.Z-origin.Z,table.Samples.Last().Point.X-origin.X),r.ApronWidth+r.LaneWidth*r.LaneCount/2);while(end<=start)end+=2*Math.PI;
                for(int lane=0;lane<r.LaneCount;lane++)
                {
                    var alignment=curve.Alignment(origin,r.ApronWidth+r.LaneWidth*(lane+0.5),start,end);var laneAxis=AlignmentTable.Build(alignment,ElevationProfile.Constant(origin.Y),new GeometryToleranceProfile(0.02,0.5));circulation.Add(road.Lanes[lane].Id,laneAxis);
                    if(!r.Shape.IsCircle&&!junction.Settings.BoundaryDriven)foreach(var sample in laneAxis.Samples){int i=Math.Min((int)sample.Parameter,alignment.Segments.Count-1);var d=CurveMath.Derivative(alignment.Segments[i],sample.Parameter-i);var dd=CurveMath.SecondDerivative(alignment.Segments[i],sample.Parameter-i);if(Math.Abs(d.X*dd.Z-d.Z*dd.X)/Math.Pow(d.HorizontalLength,3)>1/6.5)throw new ArgumentException("Pas obwiedni ma promień mniejszy niż 6,5 m.");}
                    if(JunctionIslandRules.PathAccess(junction,laneAxis,islands.Where(i=>!junction.Roundabout.SplitterIslands.Contains(i.Island.Id)&&!junction.Roundabout.TurbineSeparators.Contains(i.Island.Id)).ToArray(),VehicleAccess.All)!=VehicleAccess.All)throw new ArgumentException("Wyspa przerywa pas obwiedniowy. Przesuń lub zmniejsz jej kontur.");
                }
            }
            var lines=new List<List<Point2d>>();var outline=core[0];var frames=junction.Arms.Select(id=>new RoadEndpointEditing.EndFrame(roads[id],junction.Settings.BoundaryDriven?RoadEnd.End:RoadEnd.Start)).ToArray();
            for(int i=0;i<outline.Count;i++)
            {
                var a=outline[i];var b=outline[(i+1)%outline.Count];bool opening=false;
                foreach(var frame in frames)
                {
                    var p=Local(frame.Point);
                    if(r.FlushPorts)
                    {
                        int first=frame.Road.Lanes.ToList().FindIndex(l=>l.IsMotorLane),last=frame.Road.Lanes.ToList().FindLastIndex(l=>l.IsMotorLane);double left=frame.Section.Boundaries[first],right=frame.Section.Boundaries[last+1];
                        double ax=(a.X-p.X)*frame.Right.X+(a.Y-p.Y)*frame.Right.Z,bx=(b.X-p.X)*frame.Right.X+(b.Y-p.Y)*frame.Right.Z;
                        bool side=Math.Abs(ax-left)<.002&&Math.Abs(bx-left)<.002||Math.Abs(ax-right)<.002&&Math.Abs(bx-right)<.002;
                        if(!side&&(a.X-p.X)*frame.Tangent.X+(a.Y-p.Y)*frame.Tangent.Z>=-.002&&(b.X-p.X)*frame.Tangent.X+(b.Y-p.Y)*frame.Tangent.Z>=-.002&&ax>=left-.002&&ax<=right+.002&&bx>=left-.002&&bx<=right+.002){opening=true;break;}
                    }
                    else if(Math.Abs((a.X-p.X)*frame.Tangent.X+(a.Y-p.Y)*frame.Tangent.Z)<0.002&&Math.Abs((b.X-p.X)*frame.Tangent.X+(b.Y-p.Y)*frame.Tangent.Z)<0.002){opening=true;break;}
                }
                if(!opening)lines.Add(new List<Point2d>{a,b});
            }
            for(int lane=1;lane<r.LaneCount;lane++)
            {
                if(r.Shape.TurboArms>0)
                {
                    int arms=r.Shape.TurboArms;double sector=2*Math.PI/arms;
                    for(int arm=0;arm<arms;arm++)
                    {
                        double start=arm*sector,span=sector*0.85;
                        if(r.TurbineSeparators)
                        {
                            lines.Add(Enumerable.Range(0,33).Select(k=>{double u=0.04+0.90*(k/32.0);return curve.At(start+span*u,r.ApronWidth+(lane-1+u)*r.LaneWidth).point;}).ToList());
                        }
                        else
                        {
                            lines.Add(Enumerable.Range(0,33).Select(k=>{double u=0.04+0.90*(k/32.0);return curve.At(start+span*u,r.ApronWidth+(lane-1+u)*r.LaneWidth-0.06).point;}).ToList());
                            lines.Add(Enumerable.Range(0,33).Select(k=>{double u=0.04+0.90*(k/32.0);return curve.At(start+span*u,r.ApronWidth+(lane-1+u)*r.LaneWidth+0.06).point;}).ToList());
                        }
                    }
                    continue;
                }
                if(!r.Shape.IsCircle)
                {
                    var axis=AlignmentTable.Build(curve.Alignment(default,r.ApronWidth+lane*r.LaneWidth,0,2*Math.PI),tolerance:new GeometryToleranceProfile(0.01,0.4));
                    for(double s=0;s<axis.Length;s+=6){double stop=Math.Min(s+3,axis.Length);int count=Math.Max(2,(int)Math.Ceiling((stop-s)/0.3));lines.Add(Enumerable.Range(0,count+1).Select(k=>{var p=axis.PointAt(axis.ParameterAtStation(s+(stop-s)*k/count));return new Point2d(p.X,p.Z);}).ToList());}continue;
                }
                double radius=r.IslandRadius+r.ApronWidth+lane*r.LaneWidth;
                for(double s=0;s<2*Math.PI*radius;s+=6){double span=Math.Min(3,2*Math.PI*radius-s);int count=Math.Max(2,(int)Math.Ceiling(span/0.3));lines.Add(Enumerable.Range(0,count+1).Select(k=>new Point2d(radius*Math.Cos((s+span*k/count)/radius),radius*Math.Sin((s+span*k/count)/radius))).ToList());}
            }
            return new JunctionGeometry(origin,outer[0].ToArray(),lines,outer,core,paths,new List<JunctionCornerShape>(),islands,masks,common,core[0].ToArray(),circulation);
        }
    }
}
