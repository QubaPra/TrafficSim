using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class PedestrianCrossingTests
    {
        private static Road Road(int profile=0,double a=0,double b=100)
        {var p=RoadProfiles.Create(profile).Instantiate();return p.Apply(RoadAuthoring.Segment(EntityId.New(),"Road",AlignmentSegment.Line(new WorldPoint(a,0,0),new WorldPoint(b,0,0)),p.Lanes,0,0));}
        private static MapDocument Map(params MapEntity[] values)=>MapDocument.Create("Crossing").WithEntities(values,1);
        private static PedestrianCrossing Cross(Road road,double station=50,bool refuge=false)=>new PedestrianCrossing(EntityId.New(),road.Id,station,4,refuge);
        [TestCase(.2)][TestCase(.5)][TestCase(.8)]
        public void CrossingPlacementNormalizesCurvedSeamsAtomically(double fraction)
        {
            var profile=RoadProfiles.Create(0).Instantiate();
            var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Curved seam",AlignmentSegment.Bezier(default,new WorldPoint(25,0,0),new WorldPoint(50,0,40),new WorldPoint(50,0,65)),profile.Lanes,0,0));
            var source=Map(road);var axis=AlignmentTable.Build(road.Alignment,road.Elevation);double station=axis.Length*fraction;
            var split=RoadTopologyEditing.Split(source,road.Id,station);var map=split.Apply(source,2);
            var left=split.Remapping.Single(r=>r.From==0);var right=split.Remapping.Single(r=>r.From>0);
            var selected=(Road)map.Entities[left.TargetRoad];double end=AlignmentTable.Build(selected.Alignment,selected.Elevation).Length;
            var placement=PedestrianCrossings.Place(map,selected.Id,end,4);var crossing=placement.Crossing;
            var next=placement.Map.WithEntities(placement.Map.Entities.Values.Append(crossing),3);
            Assert.That(map.Entities.Values.OfType<Road>().Count(),Is.EqualTo(2),"Planning leaves source untouched.");
            Assert.That(next.Entities.Values.OfType<Road>().Count(),Is.EqualTo(1));
            Assert.That(PedestrianCrossings.Analyze(next).Single().Crossing.Id,Is.EqualTo(crossing.Id));
            Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(next))).ErrorCount,Is.Zero);
            var history=new EditHistory(map);history.Execute("Cross curved seam",map.Entities.Keys.Where(id=>!next.Entities.ContainsKey(id)).Select(EntityEdit.Delete).Concat(next.Entities.Values.Where(e=>!map.Entities.TryGetValue(e.Id,out var old)||!ReferenceEquals(old,e)).Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e))),map.Revision);
            history.Undo();Assert.That(history.Document.Entities.Values.OfType<Road>().Count(),Is.EqualTo(2));Assert.That(history.Document.Entities.Values.OfType<PedestrianCrossing>(),Is.Empty);
            history.Redo();Assert.That(history.Document.Entities.Values.OfType<PedestrianCrossing>().Single().Id,Is.EqualTo(crossing.Id));
            var fromRight=PedestrianCrossings.Place(map,right.TargetRoad,0,4);Assert.That(PedestrianCrossings.Analyze(fromRight.Map.WithEntities(fromRight.Map.Entities.Values.Append(fromRight.Crossing),3)).Count,Is.EqualTo(1));
        }
        [TestCase(0)][TestCase(1)][TestCase(4)]
        public void CrossingExportsActualTrafficLanesStagesAndVehicleWaitStations(int profile)
        {var road=Road(profile);var crossing=Cross(road);var map=Map(road,crossing);var g=PedestrianCrossings.Analyze(map).Single();Assert.That(g.Lanes.Count,Is.EqualTo(road.Lanes.Count(l=>l.IsTrafficLane)));Assert.That(g.Stages.Count,Is.EqualTo(1));Assert.That(g.Stages[0].CrossedLanes,Is.EquivalentTo(road.Lanes.Where(l=>l.IsTrafficLane).Select(l=>l.Id)));var c=NetworkCompiler.Compile(map);Assert.That(c.ErrorCount,Is.Zero,c.Summary);Assert.That(c.Snapshot.PedestrianCrossings.Single().Crossing.Id,Is.EqualTo(crossing.Id));Assert.That(c.Snapshot.Nodes.Any(n=>Math.Abs(n.Station-47)<1e-8),Is.True);Assert.That(c.Snapshot.Nodes.Any(n=>Math.Abs(n.Station-53)<1e-8),Is.True);}
        [Test]
        public void ExistingMedianProducesTwoStagesAndAContainedRefuge()
        {var road=Road(6);var crossing=Cross(road,refuge:true);var g=PedestrianCrossings.Analyze(Map(road,crossing)).Single();Assert.That(g.Stages.Count,Is.EqualTo(2));Assert.That(g.Refuge.Count,Is.GreaterThanOrEqualTo(4));Assert.That(g.Stages[0].Path.Last(),Is.EqualTo(g.Stages[1].Path.First()));Assert.That(g.Stages.SelectMany(s=>s.CrossedLanes),Is.EquivalentTo(road.Lanes.Where(l=>l.IsTrafficLane).Select(l=>l.Id)));Assert.That(g.Refuge.Max(p=>p.Z)-g.Refuge.Min(p=>p.Z),Is.LessThan(2.01));}
        [Test]
        public void UnfittingWindowsUnprotectedMediansAndMissingRefugesAreRejected()
        {var road=Road();Assert.Throws<ArgumentException>(()=>PedestrianCrossings.Analyze(Map(road,Cross(road,1))));Assert.Throws<ArgumentException>(()=>PedestrianCrossings.Analyze(Map(road,Cross(road,refuge:true))));var divided=Road(6);Assert.Throws<ArgumentException>(()=>PedestrianCrossings.Analyze(Map(divided,Cross(divided))));var narrow=divided.With(lanes:divided.Lanes.Select(l=>l.Kind==LaneKind.Median?l.WithWidth(1):l));Assert.Throws<ArgumentException>(()=>PedestrianCrossings.Analyze(Map(narrow,Cross(narrow,refuge:true))));}
        [Test]
        public void OverlapFailsButDraftLoadingReportsInsteadOfDroppingData()
        {var road=Road();var a=Cross(road);var b=Cross(road,51);var map=Map(road,a,b);Assert.Throws<ArgumentException>(()=>PedestrianCrossings.Analyze(map));var loaded=MapJson.Deserialize(MapJson.Serialize(map));Assert.That(loaded.Entities.Values.OfType<PedestrianCrossing>().Count(),Is.EqualTo(2));var c=NetworkCompiler.Compile(loaded);Assert.That(c.ErrorCount,Is.Zero);Assert.That(c.Issues.Any(i=>i.Code=="InvalidCrossing"),Is.True);Assert.That(NetworkCompiler.Compile(loaded,new NetworkCompileOptions(true)).Issues.Any(i=>i.Code=="InvalidCrossing"&&i.Severity==NetworkSeverity.Error),Is.True);}
        [Test]
        public void SplittingOutsideTheFootprintRemapsIdAndSupportsUndoRedo()
        {var road=Road();var cross=Cross(road,70);var map=Map(road,cross);var plan=RoadTopologyEditing.Split(map,road.Id,40);var next=plan.Apply(map,2);var moved=(PedestrianCrossing)next.Entities[cross.Id];Assert.That(moved.RoadId,Is.Not.EqualTo(road.Id));Assert.That(moved.Station,Is.EqualTo(30).Within(1e-7));Assert.That(moved.Width,Is.EqualTo(4));Assert.That(PedestrianCrossings.Analyze(next).Count,Is.EqualTo(1));var h=new EditHistory(map);h.Execute("Split",plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);h.Undo();Assert.That(h.Document.Entities[cross.Id],Is.SameAs(cross));h.Redo();Assert.That(((PedestrianCrossing)h.Document.Entities[cross.Id]).RoadId,Is.EqualTo(moved.RoadId));}
        [Test]
        public void CuttingThroughTheCrossingRejectsTheEntireTopologyChange()
        {var road=Road();var crossing=Cross(road);var map=Map(road,crossing);string before=MapJson.Serialize(map);Assert.Throws<ArgumentException>(()=>RoadTopologyEditing.Split(map,road.Id,50));Assert.That(MapJson.Serialize(map),Is.EqualTo(before));}
        [TestCase(false)][TestCase(true)]
        public void MergeIncludingReverseKeepsTheCrossingAndItsPhysicalPosition(bool reverse)
        {var a=Road(a:reverse?100:0,b:reverse?0:100);var b=Road(a:100,b:200);var crossing=Cross(a,20);var links=new RoadPorts(new[]{a,b}).Connections(Array.Empty<LaneConnection>(),new[]{a.Id,b.Id}.ToHashSet());var map=Map(new MapEntity[]{a,b,crossing}.Concat(links).ToArray());var next=RoadTopologyEditing.Merge(map,a.Id,b.Id).Apply(map,2);var c=(PedestrianCrossing)next.Entities[crossing.Id];Assert.That(c.RoadId,Is.EqualTo(a.Id));Assert.That(c.Station,Is.EqualTo(reverse?80:20).Within(1e-7));Assert.That(PedestrianCrossings.Analyze(next).Count,Is.EqualTo(1));}
        [Test]
        public void AutomaticJunctionRetainsOutsideCrossingButRejectsAContainedOne()
        {var road=Road(a:-130,b:130);var crossing=Cross(road,30);var p=RoadProfiles.Create(0).Instantiate();var crossRoad=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Cross",AlignmentSegment.Line(new WorldPoint(0,0,-130),new WorldPoint(0,0,130)),p.Lanes,0,0));var map=Map(road,crossing);var plan=AutomaticJunctions.Propose(map,new[]{crossRoad});var next=plan.Apply(map,2);Assert.That(((PedestrianCrossing)next.Entities[crossing.Id]).Station,Is.EqualTo(30).Within(1e-5));Assert.That(PedestrianCrossings.Analyze(next).Count,Is.EqualTo(1));var centre=Cross(road,130);Assert.Throws<ArgumentException>(()=>AutomaticJunctions.Propose(Map(road,centre),new[]{crossRoad}));}
        [Test]
        public void CrossingsCannotOccupyJunctionOwnedRoadsOrTheCentralPlate()
        {var map=MapDocument.Create("Node");var p=JunctionGenerator.Create(map,default,new JunctionSettings());var arm=p.Roads[0];var invalid=Cross(arm,0.1);map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction).Append(invalid),1);Assert.Throws<ArgumentException>(()=>PedestrianCrossings.Analyze(map));var road=Road(a:-80,b:80);var middle=Cross(road,80);map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction).Append(road).Append(middle),2);Assert.Throws<ArgumentException>(()=>PedestrianCrossings.Analyze(map));}
        [Test]
        public void ElevationRebuildRemapsCrossingAndSamplingFollowsTheDeck()
        {var road=Road();var crossing=Cross(road);var map=Map(road,crossing);var next=RoadVerticalEditing.CreateRamp(map,road,0,100,0,8).Apply(map,2);var g=PedestrianCrossings.Analyze(next).Single();Assert.That(g.Crossing.Id,Is.EqualTo(crossing.Id));Assert.That(g.LeftLanding.Y,Is.EqualTo(4).Within(1e-8));Assert.That(g.RightLanding.Y,Is.EqualTo(4).Within(1e-8));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);}
        [Test]
        public void RemovingMedianDoesNotSilentlyDestroyARefuge()
        {var road=Road(6);var crossing=Cross(road,refuge:true);var map=Map(road,crossing);Assert.Throws<ArgumentException>(()=>new RoadProfileEdit(map,road,RoadProfiles.Create(4).Instantiate()));Assert.That(map.Entities[crossing.Id],Is.SameAs(crossing));}
        [Test]
        public void V15MigrationAndV16RoundtripPreserveInfrastructure()
        {var text=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v15.json"));var old=MapJson.Deserialize(text);Assert.That(old.Entities.Values.OfType<PedestrianCrossing>(),Is.Empty);var road=Road(6);var cross=Cross(road,refuge:true);var map=Map(road,cross);var next=MapJson.Deserialize(MapJson.Serialize(map));Assert.That(((PedestrianCrossing)next.Entities[cross.Id]).Refuge,Is.True);Assert.That(NetworkCompiler.Compile(next).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(map).Snapshot.Fingerprint));}
        [Test]
        public void LegacyRoundaboutGetsDeterministicYieldDefaultsWithoutRebuildingRoads()
        {var map=MapDocument.Create("Legacy circle");var p=JunctionGenerator.Create(map,default,JunctionTemplates.Create(3));var j=p.Junction.WithControls(Array.Empty<JunctionControl>());map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(j).Concat(RoundaboutGenerator.Continuations(j,p.Roads.ToDictionary(r=>r.Id))),1);var text=MapJson.Serialize(map).Replace("\"schemaVersion\":"+MapJson.CurrentSchemaVersion,"\"schemaVersion\":15").Replace(",\"crossings\":[]",string.Empty).Replace(",\"signalGroups\":[]",string.Empty).Replace(",\"signalHeads\":[]",string.Empty).Replace(",\"trafficBoundaries\":[]",string.Empty).Replace(",\"roadSigns\":[]",string.Empty);var a=MapJson.Deserialize(text);var b=MapJson.Deserialize(text);Assert.That(((Junction)a.Entities[j.Id]).Controls.All(c=>c.Priority==JunctionPriority.Yield),Is.True);Assert.That(((Junction)a.Entities[j.Id]).Controls.Select(c=>c.Id),Is.EquivalentTo(((Junction)b.Entities[j.Id]).Controls.Select(c=>c.Id)));Assert.That(NetworkCompiler.Compile(a).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(b).Snapshot.Fingerprint));}
        [Test]
        public void CrossingRenderingDisposesAfterParentWasDestroyed()
        {var road=Road(6);var map=Map(road,Cross(road,refuge:true));var root=new UnityEngine.GameObject("Crossing lifecycle");var cameraObject=new UnityEngine.GameObject("Crossing camera");var camera=cameraObject.AddComponent<UnityEngine.Camera>();camera.orthographic=true;var material=new UnityEngine.Material(UnityEngine.Shader.Find("TrafficSim/Road"));TrafficSim.Rendering.RoadRenderWorld world=null;try{world=new TrafficSim.Rendering.RoadRenderWorld(root.transform,new TrafficSim.UnityAdapters.WorldFrame(),new TrafficSim.UnityAdapters.WorldPicker(),camera,material,material,material);world.Synchronize(map,road.Id);UnityEngine.Object.DestroyImmediate(root);Assert.DoesNotThrow(()=>world.Dispose());Assert.DoesNotThrow(()=>world.Dispose());}finally{world?.Dispose();if(root)UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(material);}}
        [Test]
        public void AttachedJunctionRebuildRemapsCrossingWithItsExternalRoad()
        {var map=MapDocument.Create("Node access");var p=JunctionGenerator.Create(map,default,new JunctionSettings());var arm=p.Roads[0];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Access",AlignmentSegment.Line(frame.Point,(frame.Tangent*100).AddTo(frame.Point)),profile.Lanes,0,0));var crossing=Cross(road);var roads=p.Roads.Append(road).ToArray();var links=new RoadPorts(roads,junctions:new[]{p.Junction}).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());map=map.WithEntities(roads.Cast<MapEntity>().Append(p.Junction).Append(crossing).Concat(links),1);var plan=JunctionEditing.Rebuild(map,p.Junction,p.Junction.Settings.WithGlobal(yaw:5));var next=plan.Apply(map,2);var c=(PedestrianCrossing)next.Entities[crossing.Id];var changed=(Road)next.Entities[road.Id];var axis=AlignmentTable.Build(changed.Alignment,changed.Elevation);Assert.That(axis.ParameterAtStation(c.Station),Is.EqualTo(0.5).Within(1e-5));Assert.That(PedestrianCrossings.Analyze(next).Count,Is.EqualTo(1));Assert.That(c.Id,Is.EqualTo(crossing.Id));}
    }
}
