using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;
namespace TrafficSim.Tests
{
    public sealed class AutomaticRoundaboutTests
    {
        private static MapDocument Create(int count,int lanes,out Junction junction)
        {
            var s=JunctionTemplates.CreateBoundary(lanes==1?3:4);s=s.WithRoundabout(s.Roundabout.With(lanes:lanes)).WithApproaches(Enumerable.Range(0,count).Select(i=>new JunctionApproach(i*360d/count,incoming:lanes,outgoing:lanes)));
            s=JunctionTemplates.RoundBoundary(s);var map=MapDocument.Create("Automatic roundabout");var p=JunctionGenerator.Create(map,default,s);Assert.That(p.Valid,Is.True,p.Error);junction=p.Junction;
            return map.WithEntities(p.Roads.Cast<MapEntity>().Append(junction).Concat(RoundaboutGenerator.Continuations(junction,p.Roads.ToDictionary(r=>r.Id))),1);
        }
        [TestCase(3,1)][TestCase(4,1)][TestCase(5,1)][TestCase(6,1)][TestCase(3,2)][TestCase(4,2)][TestCase(5,2)][TestCase(6,2)][TestCase(3,3)][TestCase(4,3)]
        public void SizeAndIslandAreDerivedFromApproachesAndCirculationLanes(int count,int lanes)
        {
            var map=Create(count,lanes,out var j);Assert.That(j.Settings.Roundabout.AutomaticShape,Is.True);Assert.That(j.Controls,Is.Empty);Assert.That(j.Islands.Count,Is.EqualTo(1));
            if(count==3)Assert.That(j.Settings.Approaches.Select(a=>Math.Round(a.AngleDegrees,6)).OrderBy(a=>a),Is.EqualTo(new[]{0d,180,270}));
            var geometry=JunctionGeometry.Build(j,j.OwnedRoads.ToDictionary(id=>id,id=>(Road)map.Entities[id]));Assert.That(geometry.Surfaces.First(s=>s.Kind==JunctionSurfaceKind.Carriageway).Contours.Count(c=>PlanarPolygons.Area(c)<-.001),Is.EqualTo(1),"Only the central opening remains, no implicit splitter holes.");
            var result=NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(map)));Assert.That(result.Snapshot,Is.Not.Null,result.Summary);Assert.That(result.Snapshot.Roundabouts.Single().LaneCount,Is.EqualTo(lanes));
        }
        [TestCase(1,5d)][TestCase(1,12d)][TestCase(2,5d)][TestCase(2,12d)]
        public void PullingRightMouthBuildsAnEggAndKeepsTheSelectedMouthAnchored(int lanes,double extension)
        {
            var map=Create(3,lanes,out var j);int index=j.Settings.Approaches.ToList().FindIndex(a=>Math.Abs(a.AngleDegrees)<.001);var ports=Enumerable.Range(0,3).Select(i=>j.Settings.Portal(j.Centre,i)).ToArray();var point=new WorldPoint(ports[index].X+extension,0,ports[index].Z);
            var plan=JunctionEditing.MoveApproach(map,j,index,point,false);var next=plan.Apply(map,2);var node=plan.Junction;
            Assert.That(node.Settings.Roundabout.Shape.Radii.Any(v=>Math.Abs(v-1)>.00001),Is.True);var curve=new RoundaboutCurve(node.Settings.Roundabout.IslandRadius,node.Settings.Roundabout.Shape);Assert.That(curve.At(0,0).curvature,Is.GreaterThan(curve.At(Math.PI,0).curvature));Assert.That(Vector3d.Between(node.Settings.Portal(node.Centre,index),point).Length,Is.LessThan(.001));
            Assert.That(node.Settings.Roundabout.FlushPorts,Is.True);
            Assert.That(node.Movements.Select(m=>m.Id),Is.EquivalentTo(j.Movements.Select(m=>m.Id)));Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(next))).Snapshot,Is.Not.Null);
        }
        [TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)]
        public void ChangingApproachCountBuildsRoundLayoutsIncludingT(int count)
        {
            var map=Create(4,1,out var j);var approaches=j.Settings.Approaches.Take(count).Concat(Enumerable.Range(0,Math.Max(0,count-4)).Select(i=>new JunctionApproach(45+i*90))).ToArray();var settings=j.Settings.WithApproaches(approaches);var arms=j.Arms.Take(count).Concat(Enumerable.Range(0,Math.Max(0,count-4)).Select(i=>EntityId.New())).ToArray();
            var plan=JunctionEditing.ReconfigureRoundabout(map,j,settings,arms);var next=plan.Apply(map,2);Assert.That(plan.Junction.Arms.Count,Is.EqualTo(count));Assert.That(NetworkCompiler.Compile(next).Snapshot,Is.Not.Null);if(count==3)Assert.That(plan.Junction.Settings.Approaches.Select(a=>Math.Round(a.AngleDegrees)).OrderBy(v=>v),Is.EqualTo(new[]{0d,180,270}));
        }
        [TestCase(5)][TestCase(6)]
        public void PullingOtherLayoutsPreservesAValidCirculation(int count)
        {
            var map=Create(count,1,out var j);var p=j.Settings.Portal(j.Centre,0);var target=(j.Settings.Outward(0)*5).AddTo(p);var plan=JunctionEditing.MoveApproach(map,j,0,target,false);Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).Snapshot,Is.Not.Null);
        }
        [TestCase(1,false)][TestCase(2,false)][TestCase(3,false)][TestCase(1,true)][TestCase(2,true)]
        public void NoNeckSurfaceStaysInsideItsMasterOvalAndHasFullWidthMouths(int lanes,bool deform)
        {
            var map=Create(4,lanes,out var j);if(deform){int index=Enumerable.Range(0,4).OrderByDescending(i=>j.Settings.Portal(j.Centre,i).X).First();var target=new WorldPoint(j.Settings.Portal(j.Centre,index).X+8,0,0);var plan=JunctionEditing.MoveApproach(map,j,index,target,false);map=plan.Apply(map,2);j=plan.Junction;}var r=j.Settings.Roundabout;var curve=new RoundaboutCurve(j.Settings);var g=JunctionGeometry.Build(j,j.OwnedRoads.ToDictionary(id=>id,id=>(Road)map.Entities[id]));Assert.That(r.FlushPorts,Is.True);
            foreach(var path in g.Paths.Values)foreach(var sample in path.Samples)Assert.That(curve.Contains(new Point2d(sample.Point.X-j.Centre.X,sample.Point.Z-j.Centre.Z),r.ApronWidth+r.LaneWidth*r.LaneCount+r.Shoulder+.002),Is.True,"Movement paths must remain on the roundabout itself.");
            foreach(var p in g.Outline)Assert.That(curve.Contains(new Point2d(p.X-j.Centre.X,p.Z-j.Centre.Z),r.ApronWidth+r.LaneWidth*r.LaneCount+r.Shoulder+.002),Is.True,"No inlet surface protrudes beyond the oval.");
            var contours=g.Surfaces.Single(s=>s.Kind==JunctionSurfaceKind.Carriageway).Contours.Where(c=>PlanarPolygons.Area(c)>0).ToArray();
            foreach(var id in j.Arms)
            {
                var frame=new RoadEndpointEditing.EndFrame((Road)map.Entities[id],RoadEnd.End);int first=frame.Road.Lanes.ToList().FindIndex(l=>l.IsMotorLane),last=frame.Road.Lanes.ToList().FindLastIndex(l=>l.IsMotorLane);double a=frame.Section.Boundaries[first],b=frame.Section.Boundaries[last+1];
                for(int k=0;k<=12;k++){var p=(frame.Right*(a+(b-a)*k/12)).AddTo(frame.Point);Assert.That(contours.Any(c=>PlanarPolygons.ContainsOrNear(c,new Point2d(p.X-j.Centre.X,p.Z-j.Centre.Z),.002)),Is.True,"The whole carriageway width must remain paved.");}
            }
        }
        [TestCase(false,false)][TestCase(true,false)][TestCase(false,true)][TestCase(true,true)]
        public void BothDrawingDirectionsCanDockAtTheNewMouth(bool reverse,bool curved)
        {
            var map=Create(4,2,out var j);var arm=(Road)map.Entities[j.Arms[1]];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,reverse,frame.Axis.Length).Instantiate();var far=(frame.Tangent*40).AddTo(frame.Point);
            if(curved)far=(frame.Right*20).AddTo(far);
            var segment=curved?(reverse?AlignmentSegment.Bezier(far,(frame.Tangent*-15).AddTo(far),(frame.Tangent*15).AddTo(frame.Point),frame.Point):AlignmentSegment.Bezier(frame.Point,(frame.Tangent*15).AddTo(frame.Point),(frame.Tangent*-15).AddTo(far),far)):AlignmentSegment.Line(reverse?far:frame.Point,reverse?frame.Point:far);
            var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Access",segment,profile.Lanes,0,0));var proposal=RoadBuildProposal.Evaluate(map,_=>new[]{road},default,automaticJunctions:true);Assert.That(proposal.Valid,Is.True,proposal.Error);
            var roads=map.Entities.Values.OfType<Road>().Append(road).ToArray();var links=new RoadPorts(roads,junctions:new[]{j}).Connections(map.Entities.Values.OfType<LaneConnection>(),new[]{road.Id}.ToHashSet());var next=map.WithEntities(map.Entities.Values.Append(road).Concat(links.Where(l=>!map.Entities.ContainsKey(l.Id))),2);Assert.That(NetworkCompiler.Compile(next).Issues.Any(i=>i.Code=="SurfaceCollision"),Is.False);
        }
        [Test]
        public void UnrelatedCrossingThroughTheRoundaboutRemainsInvalid()
        {
            var map=Create(4,1,out var j);var profile=RoadProfiles.Create(0).Instantiate();var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Cross",AlignmentSegment.Line(new WorldPoint(-40,0,0),new WorldPoint(40,0,0)),profile.Lanes,0,0));Assert.That(RoadBuildProposal.Evaluate(map,_=>new[]{road},default,automaticJunctions:true).Valid,Is.False);
        }
        [Test]
        public void FirstEditConvertsLegacyNecksWithoutChangingTheMasterIsland()
        {
            var map=MapDocument.Create("Legacy mouth");var p=JunctionGenerator.Create(map,default,JunctionTemplates.Create(3));Assert.That(p.Valid,Is.True,p.Error);var j=p.Junction;map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(j).Concat(RoundaboutGenerator.Continuations(j,p.Roads.ToDictionary(r=>r.Id))),1);
            var old=new RoadEndpointEditing.EndFrame((Road)map.Entities[j.Arms[1]],RoadEnd.End).Point;var plan=JunctionEditing.MoveApproach(map,j,1,new WorldPoint(old.X+1,0,old.Z),false);var next=plan.Apply(map,2);Assert.That(plan.Junction.Settings.Roundabout.FlushPorts,Is.True);Assert.That(plan.Junction.Settings.Roundabout.IslandRadius,Is.EqualTo(j.Settings.Roundabout.IslandRadius));Assert.That(new RoadEndpointEditing.EndFrame((Road)next.Entities[j.Arms[1]],RoadEnd.End).Point.X,Is.LessThan(old.X));Assert.That(NetworkCompiler.Compile(next).Snapshot,Is.Not.Null);
        }
        [Test]
        public void OneWayRoadCanDockToOneLaneOfTheWideMouth()
        {
            var map=Create(4,2,out var j);var arm=(Road)map.Entities[j.Arms[1]];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var lane=arm.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);var start=frame.Port(lane.Id);var p=RoadProfiles.Create(1).Instantiate();var road=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Partial access",AlignmentSegment.Line(start,(frame.Tangent*30).AddTo(start)),p.Lanes,0,0));var proposal=RoadBuildProposal.Evaluate(map,_=>new[]{road},default,automaticJunctions:true);Assert.That(proposal.Valid,Is.True,proposal.Error);
        }
        [Test]
        public void DockingWindowDoesNotSuppressHeightConflicts()
        {
            var map=Create(4,1,out var j);var arm=(Road)map.Entities[j.Arms[1]];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var p=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();var road=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Rising access",AlignmentSegment.Line(frame.Point,(frame.Tangent*40).AddTo(frame.Point)),p.Lanes,0,2));Assert.That(RoadBuildProposal.Evaluate(map,_=>new[]{road},default,automaticJunctions:true).Valid,Is.False);
        }
        [Test]
        public void CirculationLaneCountCanGrowAndShrinkWithoutManualIslandEditing()
        {
            var map=Create(3,1,out var j);var original=j.Settings.Roundabout.IslandRadius;
            foreach(int count in new[]{2,3,2,1})
            {
                var settings=j.Settings.WithRoundabout(j.Settings.Roundabout.With(lanes:count));var plan=JunctionEditing.ReconfigureRoundabout(map,j,settings,j.Arms);map=plan.Apply(map,map.Revision+1);j=plan.Junction;
                Assert.That(NetworkCompiler.Compile(map).Snapshot,Is.Not.Null);Assert.That(j.Settings.Roundabout.IslandRadius,Is.EqualTo(original).Within(.01));
            }
        }
    }
}
