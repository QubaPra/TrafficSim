using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class SmoothElevationTests
    {
        private static Road Line(double from,double to,double height=0)=>RoadAuthoring.Segment(EntityId.New(),"Road",AlignmentSegment.Line(new WorldPoint(from,0,0),new WorldPoint(to,0,0)),RoadAuthoring.TwoWayLanes(3.5),height,height);
        private static MapDocument Connect(params Road[] roads)
        {var graph=new RoadPorts(roads);return MapDocument.Create("Profile").WithEntities(roads.Cast<MapEntity>().Concat(graph.Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet())),1);}
        [Test]
        public void SmoothRampHasAnalyticHeightsContinuousSlopesAndActualPeakGradient()
        {
            var p=RoadVerticalEditing.Ramp(100,0,100,0,8);Assert.That(p.HeightAt(25),Is.EqualTo(1.25).Within(1e-9));Assert.That(p.HeightAt(75),Is.EqualTo(6.75).Within(1e-9));Assert.That(p.SlopeAt(0),Is.Zero);Assert.That(p.SlopeAt(100),Is.Zero);Assert.That(p.MaximumSlope,Is.EqualTo(0.12).Within(1e-10));Assert.That(p.HeightRange.min,Is.Zero);Assert.That(p.HeightRange.max,Is.EqualTo(8));
        }
        [Test]
        public void AutomaticSmoothTangentsDoNotOvershootMonotoneHeights()
        {
            var p=new ElevationProfile(new[]{new ElevationKey(0,0),new ElevationKey(30,2),new ElevationKey(100,8)},ElevationInterpolation.Smooth);var heights=Enumerable.Range(0,1001).Select(i=>p.HeightAt(i/10.0)).ToArray();Assert.That(heights.Zip(heights.Skip(1),(a,b)=>b>=a-1e-10).All(v=>v),Is.True);Assert.That(p.SlopeAtSide(30,true),Is.EqualTo(p.SlopeAtSide(30,false)).Within(1e-10));
        }
        [Test]
        public void ExplicitTangentsHaveExactExtremaAndGeometrySamplesThem()
        {
            var p=new ElevationProfile(new[]{new ElevationKey(0,0,0.4,0.4),new ElevationKey(100,0,-0.4,-0.4)},ElevationInterpolation.Smooth);Assert.That(p.HeightRange.max,Is.EqualTo(10).Within(1e-9));var table=AlignmentTable.Build(Line(0,100).Alignment,p,new GeometryToleranceProfile(0.005,50));Assert.That(table.Samples.Any(s=>Math.Abs(s.Station-50)<1e-9),Is.True);Assert.That(table.Samples.Max(s=>s.Point.Y),Is.EqualTo(10).Within(1e-8));Assert.That(table.SpatialLength,Is.GreaterThan(100));
        }
        [Test]
        public void HorizontalStationsAreIndependentOfElevationAndFurtherRefinement()
        {
            var alignment=new ReferenceAlignment(new[]{AlignmentSegment.Bezier(new WorldPoint(0,0,0),new WorldPoint(20,0,50),new WorldPoint(90,0,-30),new WorldPoint(130,0,0))});var flat=AlignmentTable.Build(alignment);var p=RoadVerticalEditing.Ramp(flat.Length,0,flat.Length,0,8);var a=AlignmentTable.Build(alignment,p);var b=a.RefineAtStations(new[]{a.Length*0.123,a.Length*0.876});Assert.That(a.Length,Is.EqualTo(flat.Length).Within(1e-9));Assert.That(b.Length,Is.EqualTo(a.Length).Within(1e-9));
        }
        [Test]
        public void RetimingPreservesRelativeShapeAndRescalesGradients()
        {var p=RoadVerticalEditing.Ramp(100,0,100,0,8);var next=p.Stretch(100,200);for(int i=0;i<=100;i++)Assert.That(next.HeightAt(i*2),Is.EqualTo(p.HeightAt(i)).Within(1e-9));Assert.That(next.MaximumSlope,Is.EqualTo(0.06).Within(1e-9));}
        [Test]
        public void InsertingAKnotAndAddingALinearHeightOffsetPreserveTheCubicShape()
        {
            var p=RoadVerticalEditing.Ramp(100,0,100,0,8);var inserted=RoadVerticalEditing.Insert(p,37,100);var shifted=p.AddLinear(2,7,100);for(int i=0;i<=100;i++){Assert.That(inserted.HeightAt(i),Is.EqualTo(p.HeightAt(i)).Within(1e-8));Assert.That(shifted.HeightAt(i),Is.EqualTo(p.HeightAt(i)+2+0.05*i).Within(1e-8));}
        }
        [Test]
        public void ConnectedEndRetargetsNeighbourAndKeepsFarEndRulesAndUndo()
        {
            var a=Line(-100,0);var b=Line(0,100);var c=Line(100,200);var map=Connect(a,b,c);var rule=new SpeedLimit(EntityId.New(),c.Id,c.Lanes[0].Id,35,new MeasuredValue(10,DataStatus.Imported,"survey"));map=map.WithEntities(map.Entities.Values.Append(rule),2);string original=MapJson.Serialize(map);var plan=RoadVerticalEditing.CreateRamp(map,b,0,100,0,8);var next=plan.Apply(map,3);var moved=(Road)next.Entities[c.Id];var axis=AlignmentTable.Build(moved.Alignment,moved.Elevation);Assert.That(axis.PointAt(0).Y,Is.EqualTo(8));Assert.That(axis.PointAt(1).Y,Is.Zero);Assert.That(axis.GradeAt(0),Is.Zero.Within(1e-8));Assert.That(axis.GradeAt(1,true),Is.Zero.Within(1e-8));Assert.That(((SpeedLimit)next.Entities[rule.Id]).MetresPerSecond,Is.SameAs(rule.MetresPerSecond));Assert.That(next.Entities.Values.OfType<LaneConnection>().Select(l=>l.Id),Is.EquivalentTo(map.Entities.Values.OfType<LaneConnection>().Select(l=>l.Id)));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var history=new EditHistory(map);history.Execute("Ramp",plan.Upserts.Select(EntityEdit.Update),map.Revision);history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(original));history.Redo();Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(history.Document))).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(history.Document).Snapshot.Fingerprint));
        }
        [Test]
        public void TooShortRootOrNeighbourRejectsTheWholeOperation()
        {
            var road=Line(0,50);var map=Connect(road);string json=MapJson.Serialize(map);Assert.Throws<ArgumentException>(()=>RoadVerticalEditing.CreateRamp(map,road,0,50,0,8));Assert.That(MapJson.Serialize(map),Is.EqualTo(json));var b=Line(0,100);var c=Line(100,120);map=Connect(b,c);Assert.Throws<ArgumentException>(()=>RoadVerticalEditing.CreateRamp(map,b,0,100,0,8));
        }
        [Test]
        public void SplitMergeAndReverseMergePreserveSmoothHeightAndGradient()
        {
            var road=Line(0,200).With(elevation:new ElevationProfile(new[]{new ElevationKey(0,0,0,0),new ElevationKey(100,8,0,0),new ElevationKey(200,8,0,0)},ElevationInterpolation.Smooth));var map=Connect(road);var split=RoadTopologyEditing.Split(map,road.Id,37).Apply(map,2);var pieces=split.Entities.Values.OfType<Road>().OrderBy(r=>r.Alignment.Segments[0].Start.X).ToArray();for(int i=0;i<=100;i++){double s=200.0*i/100;var p=s<=37?pieces[0]:pieces[1];Assert.That(p.Elevation.HeightAt(s<=37?s:s-37),Is.EqualTo(road.Elevation.HeightAt(s)).Within(1e-7));}
            foreach(bool reverse in new[]{false,true}){var merged=RoadTopologyEditing.Merge(split,pieces[reverse?1:0].Id,pieces[reverse?0:1].Id).Apply(split,3).Entities.Values.OfType<Road>().Single();for(int i=0;i<=100;i++)Assert.That(merged.Elevation.HeightAt(i*2),Is.EqualTo(road.Elevation.HeightAt(reverse?200-i*2:i*2)).Within(1e-7));}
        }
        [Test]
        public void MixedLinearAndSmoothMergeKeepsTheOriginalIntervals()
        {
            var a=Line(0,100).With(elevation:new ElevationProfile(new[]{new ElevationKey(0,0),new ElevationKey(50,2),new ElevationKey(100,8)}));var b=Line(100,200,8).With(elevation:RoadVerticalEditing.Ramp(100,0,100,8,10));var map=Connect(a,b);var merged=RoadTopologyEditing.Merge(map,a.Id,b.Id).Apply(map,2).Entities.Values.OfType<Road>().Single();for(int s=0;s<=200;s++)Assert.That(merged.Elevation.HeightAt(s),Is.EqualTo(s<=100?a.Elevation.HeightAt(s):b.Elevation.HeightAt(s-100)).Within(1e-8));
        }
        [Test]
        public void ClearanceBroadPhaseIncludesACubicDipBetweenHighKeys()
        {
            var lower=Line(-60,60);var p=new ElevationProfile(new[]{new ElevationKey(0,5,-0.2,-0.2),new ElevationKey(100,5,0.2,0.2)},ElevationInterpolation.Smooth);var upper=new Road(EntityId.New(),"Dip",new ReferenceAlignment(new[]{AlignmentSegment.Line(new WorldPoint(0,0,-50),new WorldPoint(0,0,50))}),RoadAuthoring.TwoWayLanes(3.5),p);var map=Connect(lower,upper);Assert.That(RoadClearance.Analyze(map),Is.Not.Empty);
        }
        [Test]
        public void OldV12MapStaysLinearAndKeepsItsIdsOnMigration()
        {
            var text=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v12.json"));var map=MapJson.Deserialize(text);Assert.That(map.Entities.Values.OfType<Road>().All(r=>r.Elevation.Interpolation==ElevationInterpolation.Linear),Is.True);foreach(var r in map.Entities.Values.OfType<Road>())Assert.That(text,Does.Contain(r.Id.ToString()));Assert.That(MapJson.Serialize(MapJson.Deserialize(MapJson.Serialize(map))),Is.EqualTo(MapJson.Serialize(map)));
        }
        [Test]
        public void NewStrokeMatchesAttachedGradeAndAppendingAKnotKeepsItsPreviousVerticalShape()
        {
            var peer=RoadAuthoring.Segment(EntityId.New(),"Peer",AlignmentSegment.Line(new WorldPoint(-100,0,0),new WorldPoint(0,0,0)),RoadAuthoring.TwoWayLanes(3.5),0,8).With(elevation:new ElevationProfile(new[]{new ElevationKey(0,0,0.08,0.08),new ElevationKey(100,8,0.08,0.08)},ElevationInterpolation.Smooth));var map=Connect(peer);var frame=new RoadEndpointEditing.EndFrame(peer,RoadEnd.End);var lane=peer.Lanes.First(l=>l.Direction==LaneDirection.AlongAlignment);var attachment=new BuildAttachment(frame.Point,peer.Id,1,frame.Tangent,lane.Id);var start=new WorldPoint(0,8,0);var end=new WorldPoint(100,8,0);var id=EntityId.New();var first=RoadBuildProposal.Stroke(map,new[]{start},Array.Empty<EntityId>(),id,RoadAuthoring.TwoWayLanes(3.5),end,true,attachment,null,frame.Tangent,CancellationToken.None,smoothElevation:true).Single(r=>r.Id==id);
            Assert.That(first.Elevation.Interpolation,Is.EqualTo(ElevationInterpolation.Smooth));Assert.That(first.Elevation.SlopeAtSide(0,false),Is.EqualTo(0.08).Within(1e-8));map=Connect(peer,first);var next=RoadBuildProposal.Stroke(map,new[]{start,end},new[]{id},EntityId.New(),RoadAuthoring.TwoWayLanes(3.5),new WorldPoint(200,16,0),true,attachment,null,frame.Tangent,CancellationToken.None,smoothElevation:true).ToArray();var retained=next.Single(r=>r.Id==id);Assert.That(retained.Elevation.HeightAt(50),Is.EqualTo(first.Elevation.HeightAt(50)).Within(1e-7));Assert.DoesNotThrow(()=>RoadVerticalEditing.ValidateJoins(map,next));
        }
        [Test]
        public void ProfileCannotLiftAPartOfAFlatJunctionThroughItsExternalPort()
        {
            var map=MapDocument.Create("Node");var p=JunctionGenerator.Create(map,default,new JunctionSettings());Assert.That(p.Valid,Is.True,p.Error);var arm=p.Roads[1];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Access",AlignmentSegment.Line(frame.Point,new WorldPoint(frame.Point.X+120,0,0)),profile.Lanes,0,0));var roads=p.Roads.Append(road).ToArray();var ports=new RoadPorts(roads,junctions:new[]{p.Junction});map=map.WithEntities(roads.Cast<MapEntity>().Append(p.Junction).Concat(ports.Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet())),1);
            Assert.Throws<ArgumentException>(()=>RoadVerticalEditing.CreateRamp(map,road,0,120,8,0));Assert.DoesNotThrow(()=>RoadVerticalEditing.CreateRamp(map,road,0,120,0,8));
        }
        [TestCase(ElevationInterpolation.Linear)]
        [TestCase(ElevationInterpolation.Smooth)]
        public void StraightContinuationDoesNotRequirePreviousRoadInRebuild(ElevationInterpolation mode)
        {
            var tail=Line(0,100).With(elevation:new ElevationProfile(new[]{new ElevationKey(0,0,0.08,0.08),new ElevationKey(100,8,0.08,0.08)},mode));var map=Connect(tail);var id=EntityId.New();
            var roads=RoadBuildProposal.Stroke(map,new[]{new WorldPoint(0,0,0),new WorldPoint(100,8,0)},new[]{tail.Id},id,RoadAuthoring.TwoWayLanes(3.5),new WorldPoint(200,8,0),false,null,null,null,CancellationToken.None,smoothElevation:true).ToArray();
            Assert.That(roads.Select(r=>r.Id),Is.EqualTo(new[]{id}));Assert.That(roads[0].Elevation.SlopeAt(0),Is.EqualTo(mode==ElevationInterpolation.Smooth?0.08:0).Within(1e-9));Assert.That(map.Entities[tail.Id],Is.SameAs(tail));
        }
        [Test]
        public void SwitchingRampToLinearDoesNotSinkOrHumpFlatNeighbours()
        {
            Road Flat(double a,double b,double y)=>Line(a,b,y).With(elevation:RoadVerticalEditing.Ramp(b-a,0,b-a,y,y));
            var a=Flat(-100,0,0);var b=Line(0,100).With(elevation:RoadVerticalEditing.Ramp(100,0,100,0,8));var c=Flat(100,200,8);var map=Connect(a,b,c);
            var plan=RoadVerticalEditing.CreateRamp(map,b,0,100,0,8,interpolation:ElevationInterpolation.Linear);Assert.That(plan.Upserts.OfType<Road>().Select(r=>r.Id),Is.EqualTo(new[]{b.Id}));var next=plan.Apply(map,2);
            Assert.That(next.Entities[a.Id],Is.SameAs(a));Assert.That(next.Entities[c.Id],Is.SameAs(c));Assert.That(((Road)next.Entities[b.Id]).Elevation.HeightAt(25),Is.EqualTo(2).Within(1e-9));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var history=new EditHistory(map);history.Execute("Preset",plan.Upserts.Select(EntityEdit.Update),map.Revision);history.Undo();Assert.That(history.Document.Entities[b.Id],Is.SameAs(b));history.Redo();Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(history.Document))).ErrorCount,Is.Zero);
        }
        [TestCase(ElevationInterpolation.Linear)]
        [TestCase(ElevationInterpolation.Smooth)]
        public void LinearRampLiftsNeighbourEndpointWithoutOvershoot(ElevationInterpolation mode)
        {
            var b=Line(0,100);var c=Line(100,200).With(elevation:RoadVerticalEditing.Ramp(100,0,100,0,0,mode));var map=Connect(b,c);var next=RoadVerticalEditing.CreateRamp(map,b,0,100,0,8,interpolation:ElevationInterpolation.Linear).Apply(map,2);var peer=(Road)next.Entities[c.Id];
            Assert.That(peer.Elevation.Interpolation,Is.EqualTo(mode));Assert.That(peer.Elevation.HeightRange.min,Is.EqualTo(0).Within(1e-8));Assert.That(peer.Elevation.HeightRange.max,Is.EqualTo(8).Within(1e-8));Assert.That(peer.Elevation.HeightAt(100),Is.Zero.Within(1e-8));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void SmoothFlatExtensionOfLinearRampDoesNotInheritItsGrade()
        {
            var peer=RoadAuthoring.Segment(EntityId.New(),"Linear",AlignmentSegment.Line(new WorldPoint(-100,0,0),new WorldPoint(0,0,0)),RoadAuthoring.TwoWayLanes(3.5),0,8);var map=Connect(peer);var frame=new RoadEndpointEditing.EndFrame(peer,RoadEnd.End);var lane=peer.Lanes.First(l=>l.Direction==LaneDirection.AlongAlignment);var at=new BuildAttachment(frame.Point,peer.Id,1,frame.Tangent,lane.Id);
            var road=RoadBuildProposal.Stroke(map,new[]{new WorldPoint(0,8,0)},Array.Empty<EntityId>(),EntityId.New(),RoadAuthoring.TwoWayLanes(3.5),new WorldPoint(100,8,0),false,at,null,null,CancellationToken.None,smoothElevation:true).Single();Assert.That(road.Elevation.HeightRange.min,Is.EqualTo(8).Within(1e-8));Assert.That(road.Elevation.HeightRange.max,Is.EqualTo(8).Within(1e-8));
            var attached=RoadEndpointEditing.Attach(road,RoadEnd.Start,road.Lanes.First(l=>l.Direction==LaneDirection.AlongAlignment).Id,peer,RoadEnd.End,lane.Id);Assert.That(attached.Elevation.HeightRange.min,Is.EqualTo(8).Within(1e-8));Assert.That(attached.Elevation.HeightRange.max,Is.EqualTo(8).Within(1e-8));
        }
    }
}
