using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class BoundaryJunctionTests
    {
        private static MapDocument Create(int index,out Junction junction)
        {
            var map=MapDocument.Create("Boundary junction");var p=JunctionGenerator.Create(map,default,JunctionTemplates.CreateBoundary(index));Assert.That(p.Valid,Is.True,p.Error);junction=p.Junction;
            return map.WithEntities(p.Roads.Cast<MapEntity>().Append(junction).Concat(junction.Roundabout==null?Array.Empty<LaneConnection>():RoundaboutGenerator.Continuations(junction,p.Roads.ToDictionary(r=>r.Id))),1);
        }
        [TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)][TestCase(8)][TestCase(9)][TestCase(10)][TestCase(11)][TestCase(12)][TestCase(13)][TestCase(14)][TestCase(15)][TestCase(16)]
        public void MinimalManyArmJunctionIsARegularPolygonWithNormalPorts(int count)
        {
            var settings=JunctionTemplates.CreateBoundary(1);settings=settings.WithApproaches(Enumerable.Range(0,count).Select(i=>new JunctionApproach(i*360d/count)));
            settings=JunctionTemplates.RegularBoundary(settings);var map=MapDocument.Create("Polygon");var p=JunctionGenerator.Create(map,default,settings);Assert.That(p.Valid,Is.True,p.Error);var outline=p.Geometry.Outline;Assert.That(outline.Count,Is.EqualTo(count));
            var lengths=Enumerable.Range(0,count).Select(i=>Vector3d.Between(outline[i],outline[(i+1)%count]).Length).ToArray();Assert.That(lengths.Max()-lengths.Min(),Is.LessThan(.001));
            for(int i=0;i<count;i++){var portal=settings.Portal(p.Junction.Centre,i);var tangent=settings.Outward(i);Assert.That(Math.Abs(portal.X*tangent.Z-portal.Z*tangent.X),Is.LessThan(.0001));}
            var next=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);var target=(settings.Outward(0)*4).AddTo(settings.Portal(p.Junction.Centre,0));var plan=JunctionEditing.MoveApproach(next,p.Junction,0,target,false);Assert.That(plan.Geometries[p.Junction.Id].EdgeLines.Any(line=>line.Count>3),Is.True);
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)]
        public void BoundaryTemplatesHaveInternalSocketsAndPersistentPortalMode(int template)
        {
            var map=Create(template,out var j);var loaded=MapJson.Deserialize(MapJson.Serialize(map));j=(Junction)loaded.Entities[j.Id];Assert.That(j.Settings.BoundaryDriven,Is.True);
            var g=JunctionGeometry.Build(j,j.OwnedRoads.ToDictionary(id=>id,id=>(Road)loaded.Entities[id]));
            for(int i=0;i<j.Arms.Count;i++)
            {
                var road=(Road)loaded.Entities[j.Arms[i]];var a=new RoadEndpointEditing.EndFrame(road,RoadEnd.Start);var b=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);
                Assert.That(Vector3d.Between(b.Point,j.Settings.Portal(j.Centre,i)).Length,Is.LessThan(.00001));Assert.That(a.Axis.Length,Is.EqualTo(JunctionApproach.SocketLength).Within(.00001));
                Assert.That(b.Point.X>=g.Bounds.Min.X-.001&&b.Point.X<=g.Bounds.Max.X+.001&&b.Point.Z>=g.Bounds.Min.Z-.001&&b.Point.Z<=g.Bounds.Max.Z+.001,Is.True);
            }
            var result=NetworkCompiler.Compile(loaded);Assert.That(result.Snapshot,Is.Not.Null,result.Summary);
        }
        [Test]
        public void SmallestOrthogonalXHasFourSharpOuterCorners()
        {
            var map=Create(1,out var j);var g=JunctionGeometry.Build(j,j.OwnedRoads.ToDictionary(id=>id,id=>(Road)map.Entities[id]));Assert.That(g.Outline.Count,Is.EqualTo(4));Assert.That(g.EdgeLines.All(line=>line.Count==3),Is.True,"The marking corners must be sharp too.");
            Assert.That(g.Bounds.Max.X-g.Bounds.Min.X,Is.EqualTo(8.5).Within(.001));Assert.That(g.Bounds.Max.Z-g.Bounds.Min.Z,Is.EqualTo(8.5).Within(.001));
        }
        [TestCase(0)][TestCase(1)][TestCase(3)][TestCase(4)]
        public void MovingPortalChangesPlateAndPreservesOtherPortalPositions(int template)
        {
            var map=Create(template,out var j);var portals=Enumerable.Range(0,j.Arms.Count).Select(i=>j.Settings.Portal(j.Centre,i)).ToArray();var target=new WorldPoint(portals[1].X+8,0,portals[1].Z);
            var plan=JunctionEditing.MoveApproach(map,j,1,target,false);var next=plan.Apply(map,2);var n=plan.Junction;
            Assert.That(n.Movements.Select(m=>m.Id),Is.EquivalentTo(j.Movements.Select(m=>m.Id)));
            Assert.That(n.Arms,Is.EqualTo(j.Arms));
            Assert.That(Vector3d.Between(n.Settings.Portal(n.Centre,1),target).Length,Is.LessThan(.001));
            for(int i=0;i<portals.Length;i++)if(i!=1&&j.Roundabout==null)Assert.That(Vector3d.Between(n.Settings.Portal(n.Centre,i),portals[i]).Length,Is.LessThan(.001));
            if(j.Roundabout!=null)Assert.That(n.Settings.Roundabout.Shape.IsCircle,Is.False);
            Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(next))).Snapshot,Is.Not.Null);
        }
        [TestCase(1)][TestCase(3)]
        public void RotatingPortalDoesNotMoveItsConnectionPoint(int template)
        {
            var map=Create(template,out var j);var at=j.Settings.Portal(j.Centre,1);double angle=(j.Settings.Approaches[1].AngleDegrees+5)*Math.PI/180;
            var point=new WorldPoint(at.X+8*Math.Cos(angle),at.Y,at.Z+8*Math.Sin(angle));var edit=JunctionEditing.MoveApproach(map,j,1,point,true);
            Assert.That(Vector3d.Between(edit.Junction.Settings.Portal(edit.Junction.Centre,1),at).Length,Is.LessThan(.001));
        }
        [Test]
        public void AutomaticOrthogonalCrossingUsesSmallSharpBoundaryPlate()
        {
            Road Road(WorldPoint a,WorldPoint b){var profile=RoadProfiles.Create(0).Instantiate();return profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Source",AlignmentSegment.Line(a,b),profile.Lanes,0,0));}
            var main=Road(new WorldPoint(-100,0,0),new WorldPoint(100,0,0));var added=Road(new WorldPoint(0,0,-100),new WorldPoint(0,0,100));var map=MapDocument.Create("Automatic sharp X").WithEntities(new[]{main},1);
            var proposal=AutomaticJunctions.Propose(map,new[]{added});Assert.That(proposal,Is.Not.Null);var next=proposal.Apply(map,2);var j=proposal.Junction;Assert.That(j.Settings.BoundaryDriven,Is.True);
            var g=JunctionGeometry.Build(j,j.OwnedRoads.ToDictionary(id=>id,id=>(Road)next.Entities[id]));Assert.That(g.Outline.Count,Is.EqualTo(4));Assert.That(g.Bounds.Max.X-g.Bounds.Min.X,Is.EqualTo(8.5).Within(.002));Assert.That(g.Bounds.Max.Z-g.Bounds.Min.Z,Is.EqualTo(8.5).Within(.002));Assert.That(NetworkCompiler.Compile(next).Snapshot,Is.Not.Null);
        }
        [TestCase(1)][TestCase(3)]
        public void MovingBoundaryRetargetsAttachedRoadAndPreservesItsFarEnd(int template)
        {
            var map=Create(template,out var j);var arm=(Road)map.Entities[j.Arms[1]];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();
            var access=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Attached",AlignmentSegment.Line(frame.Point,(frame.Tangent*60).AddTo(frame.Point)),profile.Lanes,0,0));
            var roads=map.Entities.Values.OfType<Road>().Append(access).ToArray();var links=new RoadPorts(roads,junctions:new[]{j}).Connections(map.Entities.Values.OfType<LaneConnection>(),new[]{access.Id}.ToHashSet());
            map=map.WithEntities(map.Entities.Values.Append(access).Concat(links.Where(c=>!map.Entities.ContainsKey(c.Id))),2);
            var far=new RoadEndpointEditing.EndFrame(access,RoadEnd.End).Point;var target=(frame.Tangent*8).AddTo(frame.Point);var edit=JunctionEditing.MoveApproach(map,j,1,target,false);var next=edit.Apply(map,3);var moved=(Road)next.Entities[access.Id];
            Assert.That(Vector3d.Between(new RoadEndpointEditing.EndFrame(moved,RoadEnd.End).Point,far).Length,Is.LessThan(.001));Assert.That(Vector3d.Between(new RoadEndpointEditing.EndFrame(moved,RoadEnd.Start).Point,target).Length,Is.LessThan(.001));Assert.That(next.Entities.Values.OfType<LaneConnection>().Count(c=>c.From.RoadId==access.Id||c.To.RoadId==access.Id),Is.EqualTo(2));Assert.That(NetworkCompiler.Compile(next).Snapshot,Is.Not.Null);
        }
        [TestCase(1)][TestCase(3)]
        public void ImpossibleAttachedRoadIsDetachedTogetherWithMoveAndHistory(int template)
        {
            var map=MapDocument.Create("Detach");var settings=JunctionTemplates.CreateBoundary(template);if(template==1)settings=settings.WithApproaches(settings.Approaches.Select(a=>a.With(distance:10)));
            var proposal=JunctionGenerator.Create(map,default,settings);Assert.That(proposal.Valid,Is.True,proposal.Error);var j=proposal.Junction;
            map=map.WithEntities(proposal.Roads.Cast<MapEntity>().Append(j).Concat(j.Roundabout==null?Array.Empty<LaneConnection>():RoundaboutGenerator.Continuations(j,proposal.Roads.ToDictionary(r=>r.Id))),1);
            var arm=(Road)map.Entities[j.Arms[1]];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();
            var access=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Short",AlignmentSegment.Line(frame.Point,(frame.Tangent*1).AddTo(frame.Point)),profile.Lanes,0,0));var roads=map.Entities.Values.OfType<Road>().Append(access).ToArray();
            var links=new RoadPorts(roads,junctions:new[]{j}).Connections(map.Entities.Values.OfType<LaneConnection>(),new[]{access.Id}.ToHashSet()).ToArray();Assert.That(links.Length,Is.EqualTo(2));
            map=map.WithEntities(map.Entities.Values.Append(access).Concat(links),2);var before=MapJson.Serialize(map);var target=new WorldPoint(frame.Point.X-3,0,frame.Point.Z+4);
            var edit=JunctionEditing.MoveApproach(map,j,1,target,false);Assert.That(MapJson.Serialize(map),Is.EqualTo(before));Assert.That(links.All(l=>edit.Deletes.Contains(l.Id)),Is.True);
            var next=edit.Apply(map,3);Assert.That(next.Entities[access.Id],Is.SameAs(access));Assert.That(Vector3d.Between(edit.Junction.Settings.Portal(edit.Junction.Centre,1),target).Length,Is.LessThan(.001));Assert.That(NetworkCompiler.Compile(next).Snapshot,Is.Not.Null);
            var history=new TrafficSim.Commands.EditHistory(map);history.Execute("Move and detach",edit.Deletes.Select(TrafficSim.Commands.EntityEdit.Delete).Concat(edit.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?TrafficSim.Commands.EntityEdit.Update(e):TrafficSim.Commands.EntityEdit.Create(e))),map.Revision);
            history.Undo();Assert.That(history.Document.Entities[j.Id],Is.SameAs(j));Assert.That(links.All(l=>history.Document.Entities.ContainsKey(l.Id)),Is.True);history.Redo();Assert.That(links.Any(l=>history.Document.Entities.ContainsKey(l.Id)),Is.False);
        }
        [TestCase(-40d)][TestCase(-20d)][TestCase(20d)][TestCase(40d)]
        public void RotatingCrowdedSideMovesNeighboursAndKeepsRequestedPortal(double angle)
        {
            var map=Create(1,out var j);var before=MapJson.Serialize(map);var portal=j.Settings.Portal(j.Centre,1);double radians=angle*Math.PI/180;
            var target=new WorldPoint(portal.X+8*Math.Cos(radians),0,portal.Z+8*Math.Sin(radians));var plan=JunctionEditing.MoveApproach(map,j,1,target,true);var next=plan.Apply(map,2);var node=plan.Junction;
            Assert.That(Vector3d.Between(node.Settings.Portal(node.Centre,1),portal).Length,Is.LessThan(.001));Assert.That(node.Settings.Approaches[1].AngleDegrees,Is.EqualTo((angle+360)%360).Within(.001));
            var moved=Enumerable.Range(0,4).Where(i=>i!=1).Select(i=>Vector3d.Between(node.Settings.Portal(node.Centre,i),j.Settings.Portal(j.Centre,i)).Length).ToArray();Assert.That(moved.Any(d=>d>.001),Is.True);Assert.That(moved.Min(),Is.LessThan(.001),"Unnecessary neighbours stay still.");
            Assert.That(MapJson.Serialize(map),Is.EqualTo(before));Assert.That(NetworkCompiler.Compile(next).Snapshot,Is.Not.Null);
            var history=new TrafficSim.Commands.EditHistory(map);history.Execute("Rotate with neighbours",plan.Deletes.Select(TrafficSim.Commands.EntityEdit.Delete).Concat(plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?TrafficSim.Commands.EntityEdit.Update(e):TrafficSim.Commands.EntityEdit.Create(e))),map.Revision);history.Undo();Assert.That(history.Document.Entities[j.Id],Is.SameAs(j));history.Redo();Assert.That(((Junction)history.Document.Entities[j.Id]).Settings.Approaches[1].AngleDegrees,Is.EqualTo(node.Settings.Approaches[1].AngleDegrees));
        }
        [TestCase(-5d)][TestCase(5d)]
        public void SlidingSideExpandsOnlyTheNecessaryNeighbours(double shift)
        {
            var map=Create(1,out var j);var point=j.Settings.Portal(j.Centre,1);var target=new WorldPoint(point.X,point.Y,point.Z+shift);var plan=JunctionEditing.MoveApproach(map,j,1,target,false);var node=plan.Junction;
            Assert.That(Vector3d.Between(node.Settings.Portal(node.Centre,1),target).Length,Is.LessThan(.001));Assert.That(Enumerable.Range(0,4).Any(i=>i!=1&&Vector3d.Between(node.Settings.Portal(node.Centre,i),j.Settings.Portal(j.Centre,i)).Length>.001),Is.True);Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).Snapshot,Is.Not.Null);
        }
        [Test]
        public void AccommodationRetargetsTheNeighboursAttachedRoadWithoutMovingItsFarEnd()
        {
            var map=Create(1,out var j);var arm=(Road)map.Entities[j.Arms[3]];var end=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,false,end.Axis.Length).Instantiate();var far=(end.Tangent*60).AddTo(end.Point);
            var access=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Neighbour access",AlignmentSegment.Line(end.Point,far),profile.Lanes,0,0));var roads=map.Entities.Values.OfType<Road>().Append(access).ToArray();var links=new RoadPorts(roads,junctions:new[]{j}).Connections(Array.Empty<LaneConnection>(),new[]{access.Id}.ToHashSet());map=map.WithEntities(map.Entities.Values.Append(access).Concat(links),2);
            var at=j.Settings.Portal(j.Centre,1);double angle=30*Math.PI/180;var aim=new WorldPoint(at.X+8*Math.Cos(angle),0,at.Z+8*Math.Sin(angle));var plan=JunctionEditing.MoveApproach(map,j,1,aim,true);var next=plan.Apply(map,3);var road=(Road)next.Entities[access.Id];var moved=new RoadEndpointEditing.EndFrame(road,RoadEnd.Start).Point;
            Assert.That(Vector3d.Between(moved,end.Point).Length,Is.GreaterThan(.001));Assert.That(Vector3d.Between(moved,plan.Junction.Settings.Portal(plan.Junction.Centre,3)).Length,Is.LessThan(.001));Assert.That(Vector3d.Between(new RoadEndpointEditing.EndFrame(road,RoadEnd.End).Point,far).Length,Is.LessThan(.001));Assert.That(NetworkCompiler.Compile(next).Snapshot,Is.Not.Null);
        }
        [TestCase(0)][TestCase(1)]
        public void BuildingRoadAtBoundaryPortalDoesNotCreateAnotherApproach(int template)
        {
            var map=Create(template,out var j);var arm=(Road)map.Entities[j.Arms[1]];var at=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,false,at.Axis.Length).Instantiate();var access=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Continue",AlignmentSegment.Line(at.Point,(at.Tangent*40).AddTo(at.Point)),profile.Lanes,0,0));
            Assert.That(AutomaticJunctions.Propose(map,new[]{access}),Is.Null);
            var proposal=RoadBuildProposal.Evaluate(map,_=>new[]{access},default,automaticJunctions:true);Assert.That(proposal.Valid,Is.True,proposal.Error);Assert.That(proposal.Junctions,Is.Null);Assert.That(map.Entities[j.Id],Is.SameAs(j));
        }
        [Test]
        public void BoundaryJunctionCannotLoseItsThirdApproach()
        {var map=Create(0,out var j);Assert.Throws<ArgumentException>(()=>JunctionEditing.RemoveApproach(map,j,0));}
    }
}
