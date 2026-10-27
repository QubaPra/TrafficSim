using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class JunctionStabilizationTests
    {
        private static Road Road(AlignmentSegment segment)
        {var p=RoadProfiles.Create(0).Instantiate();return p.Apply(RoadAuthoring.Segment(EntityId.New(),"Curve section",segment,p.Lanes,0,0));}
        private static Road Line(double from,double to)=>Road(AlignmentSegment.Line(new WorldPoint(from,0,0),new WorldPoint(to,0,0)));
        private static MapDocument Chain(params Road[] roads)
        {var links=new RoadPorts(roads).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());return MapDocument.Create("Seam").WithEntities(roads.Cast<MapEntity>().Concat(links),1);}
        [TestCase(JunctionIslandShape.Rectangle)][TestCase(JunctionIslandShape.Triangle)][TestCase(JunctionIslandShape.Circle)][TestCase(JunctionIslandShape.Ellipse)]
        public void IslandTemplatesAreValidContoursAndKeepCircleOrEllipseDimensions(JunctionIslandShape shape)
        {
            var island=JunctionIsland.Create(JunctionIslandKind.Raised,shape,4,8);var c=island.Contour;Assert.That(PlanarPolygons.Area(c),Is.GreaterThan(0));
            Assert.That(c.Max(p=>p.X)-c.Min(p=>p.X),Is.EqualTo(4).Within(1e-9));Assert.That(c.Max(p=>p.Y)-c.Min(p=>p.Y),Is.EqualTo(shape==JunctionIslandShape.Circle?4:8).Within(1e-9));
            if(shape==JunctionIslandShape.Circle||shape==JunctionIslandShape.Ellipse)
            {Assert.That(c.Count,Is.InRange(24,128));double ry=shape==JunctionIslandShape.Circle?2:4;Assert.That(c.All(p=>Math.Abs(p.X*p.X/4+p.Y*p.Y/(ry*ry)-1)<1e-9),Is.True);}
            var map=MapDocument.Create("Shape");var p=JunctionGenerator.Create(map,default,JunctionTemplates.Create(1));map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);var plan=JunctionEditing.SetIsland(map,p.Junction,island);Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).ErrorCount,Is.Zero);
        }
        [TestCase(0,0.0,0.0)][TestCase(1,37.0,8.0)][TestCase(2,90.0,0.0)]
        public void JunctionPresetsUseTheSameEditableModelWithStablePersistence(int index,double yaw,double height)
        {
            var map=MapDocument.Create("Preset");var settings=JunctionTemplates.Create(index,new JunctionSettings(yawDegrees:yaw,height:height));var p=JunctionGenerator.Create(map,default,settings);
            Assert.That(p.Valid,Is.True,p.Error);Assert.That(p.Junction.Arms.Count,Is.EqualTo(index==1?4:3));map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);
            var move=p.Junction.Movements.First();var disabled=JunctionGenerator.SetMovement(map,p.Junction,move.Id,false);map=map.WithEntities(disabled.Roads.Cast<MapEntity>().Append(disabled.Junction),2);
            var changed=JunctionEditing.Rebuild(map,disabled.Junction,settings.WithApproach(0,settings.Approaches[0].With(angle:175,width:3.3)));var next=changed.Apply(map,3);
            Assert.That(changed.Junction.Arms,Is.EqualTo(p.Junction.Arms));Assert.That(changed.Junction.Movements.Single(m=>m.Id==move.Id).Enabled,Is.False);Assert.That(changed.Junction.Settings.YawDegrees,Is.EqualTo(yaw));
            string json=MapJson.Serialize(next);Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(next).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(MapJson.Deserialize(json)).Snapshot.Fingerprint));
        }
        [Test]
        public void EndpointAtTheSeamOfTwoCubicRoadsCreatesOneJunctionAndRemapsBothSources()
        {
            var a=Road(AlignmentSegment.Bezier(new WorldPoint(-90,0,-15),new WorldPoint(-60,0,-10),new WorldPoint(-25,0,0),default));
            var b=Road(AlignmentSegment.Bezier(default,new WorldPoint(25,0,0),new WorldPoint(60,0,10),new WorldPoint(90,0,15)));var map=Chain(a,b);
            var value=new MeasuredValue(13,DataStatus.Imported,"survey");var rule=new SpeedLimit(EntityId.New(),b.Id,b.Lanes.First(l=>l.IsMotorLane).Id,50,value);map=map.WithEntities(map.Entities.Values.Append(rule),2);
            var profile=RoadProfiles.Create(0).Instantiate();var id=EntityId.New();var target=new BuildAttachment(default,a.Id,a.Alignment.Segments.Count);
            var roads=RoadBuildProposal.Stroke(map,new[]{new WorldPoint(0,0,-90)},Array.Empty<EntityId>(),id,profile.Lanes.ToArray(),default,true,null,target,null,default,profile).ToArray();
            var proposal=RoadBuildProposal.Evaluate(map,_=>roads,default,automaticJunctions:true);Assert.That(proposal.Valid,Is.True,proposal.Error);var plan=proposal.Junctions;Assert.That(plan,Is.Not.Null);var next=plan.Apply(map,3);Assert.That(plan.Junction.Arms.Count,Is.EqualTo(3));
            var remapped=(SpeedLimit)next.Entities[rule.Id];Assert.That(remapped.MetresPerSecond,Is.SameAs(value));Assert.That(plan.Remapping.Any(m=>m.SourceRoad==a.Id),Is.True);var mapping=plan.Remapping.Single(m=>m.SourceRoad==b.Id&&m.From<50&&m.To>50);Assert.That(mapping.TargetRoad,Is.EqualTo(remapped.RoadId));Assert.That(mapping.MapStation(50),Is.EqualTo(remapped.StationMetres).Within(1e-6));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void ShortTechnicalSectionsDoNotPreventACutAcrossTheirNeighbouringChain()
        {
            var a=Line(-90,-6);var b=Line(-6,0);var c=Line(0,6);var d=Line(6,90);var map=Chain(a,b,c,d);string before=MapJson.Serialize(map);var added=Road(AlignmentSegment.Line(new WorldPoint(0,0,-90),default));
            var plan=AutomaticJunctions.Propose(map,new[]{added});Assert.That(plan,Is.Not.Null);var next=plan.Apply(map,2);Assert.That(plan.Junction.Arms.Count,Is.EqualTo(3));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);Assert.That(MapJson.Serialize(map),Is.EqualTo(before));
            foreach(var point in new[]{new WorldPoint(-90,0,0),new WorldPoint(90,0,0)})Assert.That(next.Entities.Values.OfType<Road>().Any(r=>r.Alignment.Segments.First().Start.Equals(point)||r.Alignment.Segments.Last().End.Equals(point)),Is.True);
        }
        [Test]
        public void GeoreferencedIrregularJunctionCompilesAndRetainsItsCoordinateContract()
        {
            var path=System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-georeferenced-junction.json");var map=MapJson.Deserialize(System.IO.File.ReadAllText(path));var junction=map.Entities.Values.OfType<Junction>().Single();
            Assert.That(junction.Arms.Count,Is.EqualTo(5));Assert.That(map.Coordinates.ProjectedCrs,Is.EqualTo("EPSG:2180"));Assert.That(map.Coordinates.VerticalDatum,Is.EqualTo("PL-EVRF2007-NH"));
            var before=NetworkCompiler.Compile(map);Assert.That(before.ErrorCount,Is.Zero,before.Summary);Assert.That(before.Snapshot.Coordinates.ProjectedOriginMetres,Is.EqualTo(new WorldPoint(500000,100,400000)));
            var edited=JunctionEditing.Rebuild(map,junction,junction.Settings.WithApproach(0,junction.Settings.Approaches[0].With(width:3.3)));var next=edited.Apply(map,map.Revision+1);var loaded=MapJson.Deserialize(MapJson.Serialize(next));var compiled=NetworkCompiler.Compile(loaded);
            Assert.That(compiled.ErrorCount,Is.Zero,compiled.Summary);Assert.That(compiled.Snapshot.Coordinates.ProjectedCrs,Is.EqualTo(map.Coordinates.ProjectedCrs));Assert.That(compiled.Snapshot.Coordinates.ProjectedOriginMetres,Is.EqualTo(map.Coordinates.ProjectedOriginMetres));Assert.That(((Junction)loaded.Entities[junction.Id]).Arms,Is.EqualTo(junction.Arms));
        }
        [Test]
        public void JointSnapHasPriorityWithoutPretendingToBeAnAvailableLanePort()
        {
            var selector=new SnapSelector();var joint=new SnapKey(SnapKind.RoadJoint,EntityId.New());var port=new SnapKey(SnapKind.LanePort,EntityId.New(),EntityId.New());
            var selected=selector.Choose(new[]{new PlacementSnap(port,default,default,default,0,1),new PlacementSnap(joint,default,default,default,1,2)},12,false);Assert.That(selected.Value.Key,Is.EqualTo(joint));Assert.That(selector.Choose(new[]{new PlacementSnap(port,default,default,default,0,1),new PlacementSnap(joint,default,default,default,1,2)},12,true).Value.Key,Is.EqualTo(port));
        }
    }
}
