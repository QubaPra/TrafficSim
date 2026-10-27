using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Commands;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class CrossSectionTests
    {
        private static Road Make(int profile,double length=100)
        {
            var definition=RoadProfiles.Create(profile,withShoulders:false).Instantiate();
            return definition.Apply(RoadAuthoring.Segment(EntityId.New(),"Profile",AlignmentSegment.Line(new WorldPoint(0,0,0),new WorldPoint(length,0,0)),definition.Lanes,0,0));
        }
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        [TestCase(6)][TestCase(7)][TestCase(8)][TestCase(9)][TestCase(10)][TestCase(11)]
        public void BuiltInProfilesRenderAndRoundTripWithoutIdentityLoss(int index)
        {
            var road=Make(index); var geometry=RoadGeometry.Build(road);
            Assert.That(geometry.SurfaceTriangles.Count,Is.GreaterThan(0));
            var map=new MapDocument(EntityId.New(),"Profile",new MapCoordinates(),new[]{road});
            string json=MapJson.Serialize(map);
            Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));
        }
        [Test]
        public void WideningKeepsThroughLaneFixedAndUsesAPositiveSplitRange()
        {
            var road=Make(7);var start=RoadCrossSection.At(road,0,100);var end=RoadCrossSection.At(road,100,100);
            Assert.That(start.Width,Is.EqualTo(3.5));Assert.That(end.Width,Is.EqualTo(7));
            Assert.That(start.Centre(0),Is.EqualTo(end.Centre(0)));
            Assert.That(start.Widths[1],Is.Zero);Assert.That(end.Widths[1],Is.EqualTo(3.5));
            Assert.That(road.LaneRelations.Single().Kind,Is.EqualTo(LaneRelationKind.Split));
            Assert.That(road.LaneRelations.Single().End-road.LaneRelations.Single().Start,Is.GreaterThan(0));
        }
        [Test]
        public void EndingLaneHasNoEndPortAndItsMergeIsDistinctFromLaneChange()
        {
            var road=Make(8);var end=RoadCrossSection.At(road,100,100);
            Assert.That(end.Width,Is.EqualTo(7));Assert.That(end.Widths[2],Is.Zero);
            Assert.That(road.LaneRelations.Count(r=>r.Kind==LaneRelationKind.Merge),Is.EqualTo(1));
            Assert.That(road.LaneRelations.Count(r=>r.Kind==LaneRelationKind.LaneChange),Is.EqualTo(2));
            var other=Make(1);var connection=new LaneConnection(EntityId.New(),new LaneEndpoint(road.Id,road.Lanes[2].Id,RoadEnd.End),new LaneEndpoint(other.Id,other.Lanes[0].Id,RoadEnd.Start));
            Assert.Throws<ArgumentException>(()=>new MapDocument(EntityId.New(),"Inactive port",new MapCoordinates(),new MapEntity[]{road,other,connection}));
            var rule=new SpeedLimit(EntityId.New(),road.Id,road.Lanes[2].Id,99,new MeasuredValue(10,DataStatus.Manual));
            var draft=new MapDocument(EntityId.New(),"Inactive rule",new MapCoordinates(),new MapEntity[]{road,rule});
            Assert.That(new RoadProfileEdit(draft,road,RoadProfileDefinition.FromRoad(road)).DeleteIds.Contains(rule.Id),Is.True);
        }
        [Test]
        public void ReversingOrDeletingLaneReportsAndRepairsReferencesAtomically()
        {
            var road=Make(0);var other=Make(1);var lane=road.Lanes[1];
            var connection=new LaneConnection(EntityId.New(),new LaneEndpoint(road.Id,lane.Id,RoadEnd.End),new LaneEndpoint(other.Id,other.Lanes[0].Id,RoadEnd.Start));
            var rule=new SpeedLimit(EntityId.New(),road.Id,lane.Id,5,new MeasuredValue(10,DataStatus.Manual));
            var map=new MapDocument(EntityId.New(),"References",new MapCoordinates(),new MapEntity[]{road,other,connection,rule});
            var flipped=new Lane(lane.Id,LaneDirection.AgainstAlignment,lane.WidthMetres);
            var reverse=new RoadProfileEdit(map,road,new RoadProfileDefinition("Reverse",new[]{road.Lanes[0],flipped}));
            Assert.That(reverse.DeleteIds.Contains(connection.Id),Is.True);Assert.That(reverse.DeleteIds.Contains(rule.Id),Is.False);
            var removed=new RoadProfileEdit(map,road,new RoadProfileDefinition("Remove",new[]{road.Lanes[0]}));
            Assert.That(removed.DeleteIds,Is.EquivalentTo(new[]{connection.Id,rule.Id}));
            var history=new EditHistory(map);string before=MapJson.Serialize(map);
            history.Execute("Profile repair",removed.DeleteIds.Select(EntityEdit.Delete).Concat(new[]{EntityEdit.Update(removed.Updated)}),0);
            history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,0)),Is.EqualTo(before));
            history.Redo();Assert.That(history.Document.Entities.ContainsKey(connection.Id),Is.False);
        }
        [Test]
        public void GeometryAndElevationEditingPreserveLaneProfilesRelationsAndOffsets()
        {
            var road=Make(7);var split=RoadAuthoring.InsertAnchor(road,0.5);
            Assert.That(split.LaneRelations[0].Id,Is.EqualTo(road.LaneRelations[0].Id));
            Assert.That(split.Anchor,Is.EqualTo(CrossSectionAnchor.LeftEdge));
            Assert.That(split.Lanes[1].WidthProfile,Is.SameAs(road.Lanes[1].WidthProfile));
            var map=new MapDocument(EntityId.New(),"Preserve",new MapCoordinates(),new[]{split});
            var raised=RoadElevationEditing.SetLevel(map,split,8).Single();
            Assert.That(raised.LaneRelations[0].Id,Is.EqualTo(road.LaneRelations[0].Id));
            Assert.That(raised.LateralOffset,Is.EqualTo(road.LateralOffset));Assert.DoesNotThrow(()=>RoadGeometry.Build(raised));
        }
        [Test]
        public void AbsoluteWidthStationsRemainAbsoluteAndFractionsScaleWithRoadLength()
        {
            var keys=new[]{new LaneWidthKey(0,3.5),new LaneWidthKey(50,3.5),new LaneWidthKey(100,0)};
            var absolute=new LaneWidthProfile(keys,WidthCoordinate.ReferenceMetres);
            Assert.That(absolute.At(75,120),Is.EqualTo(1.75));Assert.That(absolute.At(75,240),Is.EqualTo(1.75));
            var fraction=RoadProfiles.Taper(3.5,false);
            Assert.That(fraction.At(50,100),Is.EqualTo(fraction.At(100,200)).Within(1e-10));
        }
        [Test]
        public void UniformTrafficWidthDoesNotWidenTheMedian()
        {
            var original=Make(6);var updated=RoadAuthoring.WithParameters(original,4,0);
            Assert.That(updated.Lanes.Single(l=>l.Kind==LaneKind.Median).WidthMetres.Value,Is.EqualTo(2));
            Assert.That(RoadCrossSection.At(updated,50,100).Width,Is.EqualTo(18));
        }
        [Test]
        public void SolidBoundaryRemovesLaneChangeAvailability()
        {
            var road=Make(2);var a=road.Lanes[0];
            var solid=new Lane(a.Id,a.Direction,a.WidthMetres,a.Kind,a.Access,BoundaryMarking.Solid,a.Turns,a.WidthProfile,a.Carriageway);
            var repaired=RoadProfiles.RepairRelations(new RoadProfileDefinition("Solid",new[]{solid,road.Lanes[1]},road.LaneRelations),100);
            Assert.That(repaired.Relations,Is.Empty);
            Assert.DoesNotThrow(()=>RoadGeometry.Build(repaired.Apply(road)));
        }
        [Test]
        public void ContinuationCopiesTheActiveEndCrossSectionWithNewIds()
        {
            var road=Make(8);var next=RoadProfiles.Continuation(road,false,100);
            Assert.That(next.Lanes.Count,Is.EqualTo(2));Assert.That(next.Lanes.Any(l=>road.Lanes.Any(old=>old.Id==l.Id)),Is.False);
            var opposite=RoadProfiles.Continuation(Make(0),true,100);
            Assert.That(opposite.Lanes[0].Direction,Is.EqualTo(LaneDirection.AgainstAlignment));
        }
        [Test]
        public void V3FixtureMigratesToExplicitLaneMetadataAndKeepsReferences()
        {
            var text=File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v3.json"));
            var map=MapJson.Deserialize(text);Assert.That(map.Entities.Values.OfType<LaneConnection>().Count(),Is.EqualTo(2));
            Assert.That(map.Entities.Values.OfType<Road>().All(r=>r.Anchor==CrossSectionAnchor.Centre && r.LaneRelations.Count==0),Is.True);
            Assert.That(MapJson.Serialize(MapJson.Deserialize(MapJson.Serialize(map))),Is.EqualTo(MapJson.Serialize(map)));
            Assert.Throws<ArgumentException>(()=>new LaneRelation(EntityId.New(),EntityId.New(),EntityId.New(),LaneRelationKind.Merge,0.5,0.5));
        }
    }
}
