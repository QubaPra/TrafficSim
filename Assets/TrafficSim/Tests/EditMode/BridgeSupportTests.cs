using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;
using TrafficSim.UnityAdapters;
using UnityEngine;
using EntityId=TrafficSim.Core.EntityId;

namespace TrafficSim.Tests
{
    public sealed class BridgeSupportTests
    {
        private static Road Bridge(double x=0,double z=0,double y=8)=>RoadAuthoring.Segment(EntityId.New(),"Bridge",AlignmentSegment.Line(new WorldPoint(x,0,z),new WorldPoint(x+96,0,z)),RoadAuthoring.TwoWayLanes(3.5),y,y);
        private static Road Under(double x=12,double z=0,double y=0)=>RoadAuthoring.Segment(EntityId.New(),"Under",AlignmentSegment.Line(new WorldPoint(x,0,z-50),new WorldPoint(x,0,z+50)),RoadAuthoring.TwoWayLanes(3.5),y,y);
        private static MapDocument Map(params Road[] roads)=>MapDocument.Create("Supports").WithEntities(roads,1);
        [Test]
        public void FlatRoadHasNoSupportsAndRaisedRoadHasDeterministicGroundedBents()
        {
            Assert.That(new RoadSupports(Map(Bridge(y:0))).Rows,Is.Empty);var road=Bridge();var map=Map(road);string before=MapJson.Serialize(map);var a=new RoadSupports(map);var b=new RoadSupports(map);
            Assert.That(a.Rows.Select(r=>r.Station),Is.EqualTo(new[]{12.0,36,60,84}));Assert.That(a.Rows.SelectMany(r=>r.Solids),Is.EqualTo(b.Rows.SelectMany(r=>r.Solids)));Assert.That(a.Rows.SelectMany(r=>r.Solids).Where(s=>s.Column).All(s=>s.Bottom==0&&s.Top>7),Is.True);Assert.That(a.Rows.SelectMany(r=>r.Solids).Max(s=>s.Top),Is.EqualTo(7.55).Within(1e-8));Assert.That(MapJson.Serialize(map),Is.EqualTo(before));
        }
        [TestCase(0)]
        [TestCase(2.9)]
        public void CrossingShiftsBentsOutsideFullLowerSurfaceAndRequiredSpace(double lowerHeight)
        {
            var bridge=Bridge();var world=new RoadSupports(Map(bridge,Under(y:lowerHeight)));var rows=world.Rows.Where(r=>r.Owner==bridge.Id).ToArray();Assert.That(rows.Length,Is.EqualTo(4));Assert.That(rows[0].Station,Is.Not.EqualTo(12));
            foreach(var solid in rows.SelectMany(r=>r.Solids))
            {if(solid.Bottom>=lowerHeight+4.5-0.001)continue;double margin=solid.Column?0.25:0;Assert.That(Math.Abs(solid.Centre.X-12),Is.GreaterThanOrEqualTo(3.5+solid.HalfLength+margin-0.001));}
        }
        [Test]
        public void ParallelLowerRoadLeavesNoSafeColumnAndReportsOmission()
        {
            var upper=Bridge();var lower=Bridge(y:0);var world=new RoadSupports(Map(upper,lower));Assert.That(world.Rows,Is.Empty);Assert.That(world.Skipped,Is.EqualTo(4));
        }
        [Test]
        public void EditingOnlyLowerRoadReplansAnUnchangedBridge()
        {
            var bridge=Bridge();var before=new RoadSupports(Map(bridge,Under()));var after=new RoadSupports(Map(bridge,Under(48)));Assert.That(before.Rows.First(r=>r.Owner==bridge.Id).Station,Is.Not.EqualTo(12));Assert.That(after.Rows.First(r=>r.Owner==bridge.Id).Station,Is.EqualTo(12));
        }
        [Test]
        public void GroundAdapterControlsColumnFeetAndActualHeightThreshold()
        {
            var bridge=Bridge(y:18);var world=new RoadSupports(Map(bridge),ground:new FlatGroundSurface(10));Assert.That(world.Rows.Count,Is.EqualTo(4));Assert.That(world.Rows.SelectMany(r=>r.Solids).Where(s=>s.Column).All(s=>s.Bottom==10),Is.True);Assert.That(new RoadSupports(Map(Bridge()),ground:new FlatGroundSurface(10)).Rows,Is.Empty);
        }
        [Test]
        public void SectionShowsExactCrossingStationsAndPhysicalEnvelope()
        {
            var bridge=Bridge();var world=new RoadSupports(Map(bridge,Under()));var spans=world.Section(bridge.Id);Assert.That(spans.Min(s=>s.From),Is.EqualTo(8.5).Within(1e-7));Assert.That(spans.Max(s=>s.To),Is.EqualTo(15.5).Within(1e-7));Assert.That(spans.All(s=>Math.Abs(s.FromHeight)<1e-9&&Math.Abs(s.ToHeight)<1e-9&&s.Clearance==4.5&&s.Thickness==0.45),Is.True);
        }
        [Test]
        public void LargeDocumentCoordinatesPreserveSupportDecisions()
        {
            var a=Bridge();var b=Bridge(10000000,-20000000);var first=new RoadSupports(Map(a,Under()));var moved=new RoadSupports(Map(b,Under(10000012,-20000000)));Assert.That(moved.Rows.Where(r=>r.Owner==b.Id).Select(r=>r.Station),Is.EqualTo(first.Rows.Where(r=>r.Owner==a.Id).Select(r=>r.Station)));
        }
        [Test]
        public void ElevatedJunctionUsesItsPlateInsteadOfTinyApproachSupports()
        {
            var map=MapDocument.Create("Node");var plan=JunctionGenerator.Create(map,new WorldPoint(0,8,0),new JunctionSettings(height:8));Assert.That(plan.Valid,Is.True,plan.Error);map=map.WithEntities(plan.Roads.Cast<MapEntity>().Append(plan.Junction),1);var world=new RoadSupports(map);Assert.That(world.Rows.Count,Is.GreaterThan(0));Assert.That(world.Rows.All(r=>r.Owner==plan.Junction.Id),Is.True);
        }
        [Test]
        public void HeightFilteredPickingReachesLowerRoadWhileDefaultStaysOnTop()
        {
            var picker=new WorldPicker();var low=EntityId.New();var high=EntityId.New();var frame=new WorldFrame();picker.Register(low,low,null,PickKind.Road,Bounds3.Around(default,1),_=>default(WorldPoint));picker.Register(high,high,null,PickKind.Road,Bounds3.Around(new WorldPoint(0,8,0),1),_=>new WorldPoint(0,8,0));var ray=new Ray(new Vector3(0,100,0),Vector3.down);var bounds=Bounds3.Around(default,200);
            Assert.That(picker.TryPick(ray,frame,bounds,0,1.5,false,out var top),Is.True);Assert.That(top.OwnerId,Is.EqualTo(high));Assert.That(picker.TryPick(ray,frame,bounds,0,1.5,true,out var bottom),Is.True);Assert.That(bottom.OwnerId,Is.EqualTo(low));
        }
        [Test]
        public void InclinedRampCapsStayBelowItsSampledDeck()
        {
            var road=RoadAuthoring.Segment(EntityId.New(),"Ramp",AlignmentSegment.Line(default,new WorldPoint(120,0,0)),RoadAuthoring.TwoWayLanes(3.5),0,8).With(elevation:RoadVerticalEditing.Ramp(120,0,120,0,8));var world=new RoadSupports(Map(road));Assert.That(world.Rows.Count,Is.GreaterThan(0));
            foreach(var solid in world.Rows.SelectMany(r=>r.Solids).Where(s=>!s.Column))foreach(var p in solid.Footprint())Assert.That(solid.Top,Is.LessThanOrEqualTo(road.Elevation.HeightAt(p.X)-road.Physical.DeckThickness+0.031));
        }
    }
}
