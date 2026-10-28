using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public static class RoundaboutGeometry
    {
        internal static IReadOnlyList<JunctionIslandGeometry> Islands(Junction junction)
        {
            var result=junction.Islands.Select(i=>new JunctionIslandGeometry(i,junction.Settings)).ToList();var central=result.Single(i=>i.Island.Id==junction.Roundabout.CentralIsland);var r=junction.Settings.Roundabout;
            var apronShape=JunctionIsland.Create(JunctionIslandKind.Traversable,JunctionIslandShape.Circle,2*(r.IslandRadius+r.ApronWidth));var outside=apronShape.LocalContour(junction.Settings);
            if(PolygonBackend.Combine(new[]{central.Contour},new[]{outside},PolygonOperation.Difference).Sum(p=>Math.Abs(PlanarPolygons.Area(p)))>0.00001)throw new ArgumentException("Wyspa centralna musi zmieścić się wewnątrz pierścienia ronda.");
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
            var coreParts=new List<IReadOnlyList<Point2d>>{RoundaboutGenerator.Circle(r.OuterRadius)};var outerParts=new List<IReadOnlyList<Point2d>>{RoundaboutGenerator.Circle(r.OuterRadius+r.Shoulder)};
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
                masks[movement.Id]=JunctionIslandRules.PathAccess(junction,table,islands,common[movement.Id]);
                if(bypass&&table.Samples.Any(s=>Vector3d.Between(origin,s.Point).HorizontalLength<r.OuterRadius+Math.Max(approach.LaneWidth,junction.Settings.Approaches[junction.Arms.ToList().IndexOf(movement.To.RoadId)].LaneWidth)/2+0.1))throw new ArgumentException("Pas omijający musi pozostać poza całą obwiednią, także po ręcznej edycji.");
                if(validatePaths)
                {
                    if(Vector3d.Between(table.PointAt(0),from.Port(movement.From.LaneId)).Length>0.001||Vector3d.Between(table.PointAt(movement.Path.Segments.Count),to.Port(movement.To.LaneId)).Length>0.001||Vector3d.Dot(table.AxisDerivative(0).Normalized,from.Tangent*(movement.From.End==RoadEnd.End?1:-1))<0.999||Vector3d.Dot(table.AxisDerivative(movement.Path.Segments.Count).Normalized,to.Tangent*(movement.To.End==RoadEnd.Start?1:-1))<0.999)throw new ArgumentException("Łącznik ronda nie pasuje do zaczepów i stycznych.");
                    if(movement.Enabled&&masks[movement.Id]==VehicleAccess.None)throw new ArgumentException("Łącznik ronda przecina wyspę. Popraw jego tor albo go wyłącz.");
                }
                foreach(var sample in table.Samples)
                {
                    int index=Math.Min((int)sample.Parameter,movement.Path.Segments.Count-1);double t=sample.Parameter-index;var d=CurveMath.Derivative(movement.Path.Segments[index],t);var dd=CurveMath.SecondDerivative(movement.Path.Segments[index],t);double speed=d.HorizontalLength;
                    if(Math.Abs(sample.Point.Y-origin.Y)>0.001||speed<0.01||Math.Abs(d.X*dd.Z-d.Z*dd.X)/(speed*speed*speed)>1.0/RoundaboutGenerator.ConnectorMinimumRadius)throw new ArgumentException("Łącznik ronda wymaga płaskiego przebiegu i promienia co najmniej 3,5 m dla niskoprędkościowego łącznika.");
                }
                bool reserved=!movement.Enabled&&!bypass&&junction.Roundabout.Bypasses.Any(b=>entry?b.FromApproach==movement.From.RoadId&&from.Road.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Id==movement.From.LaneId:b.ToApproach==movement.To.RoadId&&to.Road.Lanes.Last(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Id==movement.To.LaneId);
                if(reserved)continue;
                for(int i=1;i<table.Samples.Count;i++)
                {
                    var a=table.Samples[i-1];var b=table.Samples[i];
                    void Add(List<IReadOnlyList<Point2d>> list,double extra)
                    {
                        double wa=approach.LaneWidth/2,wb=bypass?junction.Settings.Approaches[junction.Arms.ToList().IndexOf(movement.To.RoadId)].LaneWidth/2:r.LaneWidth/2;double x=table.Length>0?a.Station/table.Length:0,y=table.Length>0?b.Station/table.Length:1;
                        double leftA=entry?wa+(wb-wa)*x:wb+(wa-wb)*x,leftB=entry?wa+(wb-wa)*y:wb+(wa-wb)*y;
                        var ra=new Vector3d(a.Tangent.Z,0,-a.Tangent.X);var rb=new Vector3d(b.Tangent.Z,0,-b.Tangent.X);
                        var polygon=new[]{Local((ra*-leftA).AddTo(a.Point)),Local((ra*(leftA+extra)).AddTo(a.Point)),Local((rb*(leftB+extra)).AddTo(b.Point)),Local((rb*-leftB).AddTo(b.Point))};if(PlanarPolygons.Area(polygon)<0)Array.Reverse(polygon);list.Add(polygon);
                    }
                    Add(coreParts,0);Add(outerParts,entry?approach.LeftShoulder:approach.RightShoulder);
                }
            }
            var axes=junction.Movements.Where(m=>m.Enabled).Select(m=>paths[m.Id]).ToArray();
            for(int a=0;a<axes.Length;a++)for(int b=a+1;b<axes.Length;b++)
            for(int i=1;i<axes[a].Samples.Count;i++)for(int j=1;j<axes[b].Samples.Count;j++)
            {
                var p=axes[a].Samples[i-1].Point;var q=axes[a].Samples[i].Point;var u=axes[b].Samples[j-1].Point;var v=axes[b].Samples[j].Point;
                if(Math.Max(p.X,q.X)<Math.Min(u.X,v.X)||Math.Max(u.X,v.X)<Math.Min(p.X,q.X)||Math.Max(p.Z,q.Z)<Math.Min(u.Z,v.Z)||Math.Max(u.Z,v.Z)<Math.Min(p.Z,q.Z))continue;
                double dx=q.X-p.X,dz=q.Z-p.Z,ex=v.X-u.X,ez=v.Z-u.Z,den=dx*ez-dz*ex;if(Math.Abs(den)<1e-12)continue;
                double t=((u.X-p.X)*ez-(u.Z-p.Z)*ex)/den,s=((u.X-p.X)*dz-(u.Z-p.Z)*dx)/den;
                if(t>1e-6&&t<1-1e-6&&s>1e-6&&s<1-1e-6&&Vector3d.Between(origin,CurveMath.Lerp(p,q,t)).HorizontalLength>r.OuterRadius+0.01)throw new ArgumentException("Wjazdy/wyjazdy krzyżują się poza obwiednią. Rozsuń wloty kątowo lub powiększ rondo.");
            }
            var core=PolygonBackend.Combine(coreParts,null,PolygonOperation.Union);var outer=PolygonBackend.Combine(outerParts,null,PolygonOperation.Union);
            if(core.Count==0||outer.Count==0||core.Count(c=>PlanarPolygons.Area(c)>0)!=1||outer.Count(c=>PlanarPolygons.Area(c)>0)!=1)throw new ArgumentException("Wloty ronda nie łączą się z obwiednią w jeden obszar.");
            foreach(var island in islands)if(PolygonBackend.Combine(island.Contours,core,PolygonOperation.Difference).Sum(p=>Math.Abs(PlanarPolygons.Area(p)))>0.00001)throw new ArgumentException("Wyspa leży poza nawierzchnią ronda.");
            var circulation=new Dictionary<EntityId,AlignmentTable>();
            foreach(var section in junction.Roundabout.Sections)
            {
                var road=roads[section.RoadId];var table=AlignmentTable.Build(road.Alignment,road.Elevation,tolerance:new GeometryToleranceProfile(0.02,0.5));
                foreach(var sample in table.Samples)
                {
                    double distance=Vector3d.Between(origin,sample.Point).HorizontalLength;var tangent=sample.Tangent;var radial=Vector3d.Between(origin,sample.Point).Normalized;
                    if(Math.Abs(distance-r.LaneRadius)>0.01||Math.Abs(sample.Point.Y-origin.Y)>0.001||radial.X*tangent.Z-radial.Z*tangent.X<0.99)throw new ArgumentException("Obwiednia musi być ciągłym pasem przeciwnie do ruchu wskazówek zegara.");
                }
                double start=Math.Atan2(table.Samples[0].Point.Z-origin.Z,table.Samples[0].Point.X-origin.X);double end=Math.Atan2(table.Samples.Last().Point.Z-origin.Z,table.Samples.Last().Point.X-origin.X);while(end<=start)end+=2*Math.PI;
                for(int lane=0;lane<r.LaneCount;lane++)
                {
                    var laneAxis=AlignmentTable.Build(RoundaboutGenerator.Arc(origin,r.RadiusAt(lane),start,end),ElevationProfile.Constant(origin.Y),new GeometryToleranceProfile(0.02,0.5));circulation.Add(road.Lanes[lane].Id,laneAxis);
                    if(JunctionIslandRules.PathAccess(junction,laneAxis,islands,VehicleAccess.All)!=VehicleAccess.All)throw new ArgumentException("Wyspa przerywa pas obwiedniowy. Przesuń lub zmniejsz jej kontur.");
                }
            }
            var lines=new List<List<Point2d>>();var outline=core[0];var frames=junction.Arms.Select(id=>new RoadEndpointEditing.EndFrame(roads[id],RoadEnd.Start)).ToArray();
            for(int i=0;i<outline.Count;i++)
            {
                var a=outline[i];var b=outline[(i+1)%outline.Count];bool opening=false;
                foreach(var frame in frames)
                {
                    var p=Local(frame.Point);
                    if(Math.Abs((a.X-p.X)*frame.Tangent.X+(a.Y-p.Y)*frame.Tangent.Z)<0.002&&Math.Abs((b.X-p.X)*frame.Tangent.X+(b.Y-p.Y)*frame.Tangent.Z)<0.002){opening=true;break;}
                }
                if(!opening)lines.Add(new List<Point2d>{a,b});
            }
            for(int lane=1;lane<r.LaneCount;lane++)
            {
                double radius=r.IslandRadius+r.ApronWidth+lane*r.LaneWidth;
                for(double s=0;s<2*Math.PI*radius;s+=6){double span=Math.Min(3,2*Math.PI*radius-s);int count=Math.Max(2,(int)Math.Ceiling(span/0.3));lines.Add(Enumerable.Range(0,count+1).Select(k=>new Point2d(radius*Math.Cos((s+span*k/count)/radius),radius*Math.Sin((s+span*k/count)/radius))).ToList());}
            }
            return new JunctionGeometry(origin,outer[0].ToArray(),lines,outer,core,paths,new List<JunctionCornerShape>(),islands,masks,common,core[0].ToArray(),circulation);
        }
    }
}
