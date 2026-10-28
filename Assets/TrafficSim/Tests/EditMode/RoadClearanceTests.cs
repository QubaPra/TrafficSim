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
    public sealed class RoadClearanceTests
    {
        private static WorldPoint P(double x,double z)=>new WorldPoint(x,0,z);
        private static Road Line(WorldPoint a,WorldPoint b,double start=0,double? end=null,RoadPhysicalProfile physical=null)
        {var p=RoadProfiles.Create(0).Instantiate();return p.Apply(RoadAuthoring.Segment(EntityId.New(),"Road",AlignmentSegment.Line(a,b),p.Lanes,start,end??start)).With(physical:physical??RoadPhysicalProfile.Default);}
        private static MapDocument Cross(double height,out Road lower,out Road upper,double thickness=0.6)
        {lower=Line(P(-60,0),P(60,0));upper=Line(P(0,-60),P(0,60),height,physical:new RoadPhysicalProfile(thickness,4.5));return MapDocument.Create("Clearance").WithEntities(new MapEntity[]{lower,upper},1);}
        [TestCase(0,false)][TestCase(5,false)][TestCase(5.1,true)][TestCase(8,true)]
        public void FullSurfaceClearanceIncludesTheUpperDeckThickness(double height,bool valid)
        {
            var map=Cross(height,out var lower,out var upper);var conflicts=RoadClearance.Analyze(map);Assert.That(conflicts.Count==0,Is.EqualTo(valid));
            if(!valid){Assert.That(conflicts.Count,Is.EqualTo(1));if(height>0){Assert.That(conflicts[0].First,Is.EqualTo(upper.Id));Assert.That(conflicts[0].Available,Is.EqualTo(height-0.6).Within(1e-7));Assert.That(conflicts[0].Required,Is.EqualTo(4.5));}}
        }
        [Test]
        public void WorstClearanceCanBeAtTheCarriagewayEdgeRatherThanTheAxisCrossing()
        {
            var lower=Line(P(-50,0),P(50,0));var ramp=Line(P(0,-50),P(0,50),-14,26);var map=MapDocument.Create("Slope").WithEntities(new MapEntity[]{lower,ramp},1);var issue=RoadClearance.Analyze(map).Single();Assert.That(issue.Available,Is.EqualTo(3.85).Within(0.01));Assert.That(issue.Point.Z,Is.EqualTo(-4.25).Within(0.01));
        }
        [Test]
        public void ParallelAxesStillRequireClearanceWhereTheirWideSurfacesOverlap()
        {
            var lower=Line(P(-50,0),P(50,0));var upper=Line(P(-50,7),P(50,7),4.8);var map=MapDocument.Create("Edges").WithEntities(new MapEntity[]{lower,upper},1);Assert.That(RoadClearance.Analyze(map).Single().Available,Is.EqualTo(4.35).Within(1e-7));
        }
        [Test]
        public void PreviewRejectsALowBridgeAndKeepsItsRedCandidateGeometry()
        {
            var lower=Line(P(-60,0),P(60,0));var map=MapDocument.Create("Preview").WithEntities(new[]{lower},1);var upper=Line(P(0,-60),P(0,60),4);string original=MapJson.Serialize(map);var p=RoadBuildProposal.Evaluate(map,_=>new[]{upper},CancellationToken.None);Assert.That(p.Valid,Is.False);Assert.That(p.Roads.Count,Is.EqualTo(1));Assert.That(p.Error,Does.Contain("prześwit"));Assert.That(MapJson.Serialize(map),Is.EqualTo(original));
            Assert.That(RoadBuildProposal.Evaluate(map,_=>new[]{upper.With(elevation:ElevationProfile.Constant(8))},CancellationToken.None).Valid,Is.True);
        }
        [Test]
        public void AtGradeAutomaticJunctionIsNotMistakenForAnOverpassCollision()
        {
            var a=Line(P(-150,0),P(150,0));var b=Line(P(0,-150),P(0,150));var map=MapDocument.Create("Automatic").WithEntities(new[]{a},1);var proposal=RoadBuildProposal.Evaluate(map,_=>new[]{b},CancellationToken.None,automaticJunctions:true);Assert.That(proposal.Valid,Is.True,proposal.Error);Assert.That(proposal.Junctions,Is.Not.Null);Assert.That(RoadClearance.Analyze(proposal.Junctions.Apply(map,2)),Is.Empty);
        }
        [Test]
        public void DraftCanBeSavedButUnsafeClearanceBlocksReadiness()
        {
            var map=Cross(4,out _,out _);var draft=NetworkCompiler.Compile(map);Assert.That(draft.ErrorCount,Is.Zero);Assert.That(draft.Issues.Any(i=>i.Code=="RoadClearance"&&i.Severity==NetworkSeverity.Warning),Is.True);Assert.That(MapJson.Deserialize(MapJson.Serialize(map)).Entities.Count,Is.EqualTo(map.Entities.Count));var ready=NetworkCompiler.Compile(map,new NetworkCompileOptions(true));Assert.That(ready.ReadyForSimulation,Is.False);Assert.That(ready.Issues.Any(i=>i.Code=="RoadClearance"&&i.Severity==NetworkSeverity.Error),Is.True);
        }
        [Test]
        public void AnUnrelatedEditIsNotBlockedByAnExistingDraftConflict()
        {
            var map=Cross(4,out _,out _);var far=Line(P(300,300),P(400,300));Assert.DoesNotThrow(()=>RoadClearance.ValidateChanges(map,new[]{far}));
        }
        [Test]
        public void PhysicalEditsCanRepairClearanceAndSurviveHistoryAndSerialization()
        {
            var map=Cross(5,out var lower,out var upper);var changed=upper.With(physical:upper.Physical.With(thickness:0.2));Assert.DoesNotThrow(()=>RoadClearance.ValidateChanges(map,new[]{changed}));var history=new EditHistory(map);history.Execute("Deck",new[]{EntityEdit.Update(changed)},map.Revision);Assert.That(RoadClearance.Analyze(history.Document),Is.Empty);history.Undo();Assert.That(RoadClearance.Analyze(history.Document),Is.Not.Empty);history.Redo();var loaded=MapJson.Deserialize(MapJson.Serialize(history.Document));Assert.That(((Road)loaded.Entities[upper.Id]).Physical,Is.EqualTo(changed.Physical));Assert.That(NetworkCompiler.Compile(loaded).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(history.Document).Snapshot.Fingerprint));
        }
        [Test]
        public void ProfilesSurviveSplitReverseMergeAndIncompatibleProfilesCannotMerge()
        {
            var road=Line(P(0,0),P(160,0),8,physical:new RoadPhysicalProfile(1.2,4.8));var map=MapDocument.Create("Topology").WithEntities(new[]{road},1);var split=RoadTopologyEditing.Split(map,road.Id,70).Apply(map,2);var roads=split.Entities.Values.OfType<Road>().ToArray();Assert.That(roads.All(r=>r.Physical.Equals(road.Physical)),Is.True);var reversed=RoadTopologyEditing.Merge(split,roads[1].Id,roads[0].Id).Apply(split,3);Assert.That(reversed.Entities.Values.OfType<Road>().Single().Physical,Is.EqualTo(road.Physical));var merged=RoadTopologyEditing.Merge(split,roads[0].Id,roads[1].Id).Apply(split,3);Assert.That(merged.Entities.Values.OfType<Road>().Single().Physical,Is.EqualTo(road.Physical));
            var mismatch=split.WithEntities(split.Entities.Values.Select(e=>e.Id==roads[1].Id?roads[1].With(physical:new RoadPhysicalProfile(0.6,4.8)):e),3);Assert.Throws<ArgumentException>(()=>RoadTopologyEditing.Merge(mismatch,roads[0].Id,roads[1].Id));
        }
        [Test]
        public void RegeneratedRoundaboutAndItsNewApproachesInheritPhysicalData()
        {
            var map=MapDocument.Create("Round");var p=JunctionGenerator.Create(map,default,JunctionTemplates.Create(3));Assert.That(p.Valid,Is.True,p.Error);var physical=new RoadPhysicalProfile(1.1,4.8);var roads=p.Roads.Select(r=>r.With(physical:physical)).ToArray();map=map.WithEntities(roads.Cast<MapEntity>().Append(p.Junction).Concat(RoundaboutGenerator.Continuations(p.Junction,roads.ToDictionary(r=>r.Id))),1);var plan=JunctionEditing.AddApproach(map,p.Junction,new JunctionApproach(45,distance:55),true);var next=plan.Apply(map,2);Assert.That(plan.Junction.OwnedRoads.All(id=>((Road)next.Entities[id]).Physical.Equals(physical)),Is.True);Assert.That(NetworkCompiler.Compile(next).Snapshot.Lanes.All(l=>l.Physical.Equals(physical)),Is.True);
        }
        [TestCase(4,false)][TestCase(8,true)]
        public void AContinuousRoadCanCrossItselfOnlyWithEnoughVerticalSpace(double height,bool valid)
        {
            var lanes=RoadAuthoring.TwoWayLanes(3.5);var points=new[]{P(-80,-80),P(80,80),P(-80,80),P(80,-80)};var pieces=Array.Empty<Road>();for(int i=1;i<points.Length;i++)pieces=RoadAuthoring.CurveThrough(points.Take(i+1).ToArray(),pieces,EntityId.New(),lanes,null,null,CancellationToken.None).ToArray();var alignment=new ReferenceAlignment(pieces.SelectMany(r=>r.Alignment.Segments));var lengths=pieces.Select(r=>AlignmentTable.Build(r.Alignment).Length).ToArray();var elevation=new ElevationProfile(new[]{new ElevationKey(0,0),new ElevationKey(lengths[0],0),new ElevationKey(lengths[0]+lengths[1],height),new ElevationKey(lengths.Sum(),height)});var road=new Road(EntityId.New(),"Loop",alignment,lanes,elevation);var map=MapDocument.Create("Self").WithEntities(new[]{road},1);Assert.That(RoadClearance.Analyze(map).Count==0,Is.EqualTo(valid));
        }
        [Test]
        public void NonTrafficDeckProfileParticipatesInTheFingerprint()
        {
            var map=Cross(8,out _,out var upper);var sidewalk=upper.With(lanes:upper.Lanes.Select(l=>new Lane(l.Id,l.Direction,l.WidthMetres,LaneKind.Sidewalk,VehicleAccess.None)),physical:new RoadPhysicalProfile(0.5,2.2));map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=upper.Id).Append(sidewalk),2);var other=map.WithEntities(map.Entities.Values.Select(e=>e.Id==upper.Id?sidewalk.With(physical:sidewalk.Physical.With(thickness:1)):e),3);Assert.That(NetworkCompiler.Compile(map).Snapshot.Fingerprint,Is.Not.EqualTo(NetworkCompiler.Compile(other).Snapshot.Fingerprint));
        }
        [Test]
        public void V11MigrationPreservesGeometryAndAddsExplicitPhysicalDefaults()
        {
            var json=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v11.json"));var map=MapJson.Deserialize(json);Assert.That(map.Entities.Values.OfType<Road>().All(r=>r.Physical.Equals(RoadPhysicalProfile.Default)),Is.True);foreach(var road in map.Entities.Values.OfType<Road>())Assert.That(json,Does.Contain(road.Id.ToString()));Assert.That(MapJson.Serialize(MapJson.Deserialize(MapJson.Serialize(map))),Is.EqualTo(MapJson.Serialize(map)));
        }
        [Test]
        public void ElevatedJunctionPlateAndItsDeclaredDeckAreCheckedAgainstTheRoadBelow()
        {
            var lower=Line(P(-100,0),P(100,0));var map=MapDocument.Create("Plate").WithEntities(new[]{lower},1);var low=JunctionGenerator.Create(map,default,JunctionTemplates.Create(1).WithGlobal(height:4));Assert.That(low.Valid,Is.False);Assert.That(low.Error,Does.Contain("prześwit"));var high=JunctionGenerator.Create(map,default,JunctionTemplates.Create(1).WithGlobal(height:8));Assert.That(high.Valid,Is.True,high.Error);map=map.WithEntities(map.Entities.Values.Concat(high.Roads).Append(high.Junction),2);Assert.That(RoadClearance.Analyze(map),Is.Empty);
            var thick=high.Roads.Select(r=>r.With(physical:r.Physical.With(thickness:4))).ToArray();Assert.Throws<ArgumentException>(()=>RoadClearance.ValidateChanges(map,thick));
        }
        [Test]
        public void AutomaticJunctionKeepsPhysicalProfilesOfBothSourceRoads()
        {
            var a=Line(P(-150,0),P(150,0),8,physical:new RoadPhysicalProfile(1.3,4.8));var b=Line(P(0,-150),P(0,150),8,physical:new RoadPhysicalProfile(0.8,4.2));var map=MapDocument.Create("Profiles").WithEntities(new[]{a},1);var plan=RoadBuildProposal.Evaluate(map,_=>new[]{b},CancellationToken.None,automaticJunctions:true);Assert.That(plan.Valid,Is.True,plan.Error);var next=plan.Junctions.Apply(map,2);var profiles=plan.Junctions.Junction.OwnedRoads.Select(id=>((Road)next.Entities[id]).Physical).Distinct().ToArray();Assert.That(profiles,Does.Contain(a.Physical));Assert.That(profiles,Does.Contain(b.Physical));
        }
    }
}
