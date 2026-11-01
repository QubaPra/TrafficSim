using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Commands;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class AutomaticJunctionTests
    {
        private static Road Road(double x,double z,double endX,double endZ,double height=0,int profile=0)
        {
            var p=RoadProfiles.Create(profile).Instantiate();return p.Apply(RoadAuthoring.Segment(EntityId.New(),"Source",AlignmentSegment.Line(new WorldPoint(x,0,z),new WorldPoint(endX,0,endZ)),p.Lanes,height,height));
        }
        [TestCase(false,0)][TestCase(true,0)][TestCase(false,4)][TestCase(true,1)]
        public void CrossingAndEndpointCreateEditableConnectedJunctions(bool endpoint,int profile)
        {
            var map=MapDocument.Create("Automatic");var main=Road(-130,0,130,0,profile:profile);map=map.WithEntities(new[]{main},1);var added=Road(0,-130,0,endpoint?0:130);
            var proposal=RoadBuildProposal.Evaluate(map,_=>new[]{added},default,automaticJunctions:true);Assert.That(proposal.Valid,Is.True,proposal.Error);var plan=proposal.Junctions;Assert.That(plan,Is.Not.Null);
            var next=plan.Apply(map,2);var j=plan.Junction;Assert.That(j.Arms.Count,Is.EqualTo(endpoint?3:4));Assert.That(next.Entities.ContainsKey(main.Id),Is.True);Assert.That(next.Entities.ContainsKey(added.Id),Is.True);
            var compiled=NetworkCompiler.Compile(next);Assert.That(compiled.ErrorCount,Is.Zero,compiled.Summary);
            foreach(var m in j.Movements)Assert.That(compiled.Snapshot.CanReach(m.From.LaneId,m.To.LaneId),Is.True);
            var changed=JunctionEditing.Rebuild(next,j,j.Settings.WithGlobal(yaw:2));Assert.That(NetworkCompiler.Compile(changed.Apply(next,3)).ErrorCount,Is.Zero);
        }
        [Test]
        public void MultipleCrossingsAreOneReversiblePersistentTransaction()
        {
            var map=MapDocument.Create("Multiple");var a=Road(-90,-140,-90,140);var b=Road(90,-140,90,140);map=map.WithEntities(new[]{a,b},1);var proposed=Road(-200,0,200,0);string original=MapJson.Serialize(map);
            var plan=AutomaticJunctions.Propose(map,new[]{proposed});var next=plan.Apply(map,2);Assert.That(next.Entities.Values.OfType<Junction>().Count(),Is.EqualTo(2));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var edits=plan.Deletes.Select(EntityEdit.Delete).Concat(plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)));var history=new EditHistory(map);history.Execute("Crossings",edits,map.Revision);
            history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(original));history.Redo();
            string json=MapJson.Serialize(history.Document);Assert.That(MapJson.Serialize(MapJson.Deserialize(json)),Is.EqualTo(json));Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(json)).ErrorCount,Is.Zero);
        }
        [Test]
        public void DifferentLevelsDoNotCreateAnIntersection()
        {
            var map=MapDocument.Create("Bridge");var a=Road(-100,0,100,0);map=map.WithEntities(new[]{a},1);var b=Road(0,-100,0,100,8);
            Assert.That(AutomaticJunctions.Propose(map,new[]{b}),Is.Null);var proposal=RoadBuildProposal.Evaluate(map,_=>new[]{b},default,automaticJunctions:true);Assert.That(proposal.Valid,Is.True,proposal.Error);Assert.That(proposal.Junctions,Is.Null);
        }
        [Test]
        public void AHeightBumpInsideTheCutIsNotSilentlyFlattened()
        {
            var map=MapDocument.Create("Bump");var main=Road(-130,0,130,0).With(elevation:new ElevationProfile(new[]{new ElevationKey(0,0),new ElevationKey(110,0),new ElevationKey(120,3),new ElevationKey(130,0),new ElevationKey(140,0),new ElevationKey(260,0)}));map=map.WithEntities(new[]{main},1);string before=MapJson.Serialize(map);
            Assert.Throws<ArgumentException>(()=>AutomaticJunctions.Propose(map,new[]{Road(0,-130,0,130)}));Assert.That(MapJson.Serialize(map),Is.EqualTo(before));
        }
        [Test]
        public void ObliqueAndCurvedRoadsKeepTheirOriginalFarEnds()
        {
            var map=MapDocument.Create("Curved");var a=Road(-150,0,150,0);var segment=AlignmentSegment.Bezier(new WorldPoint(-65,0,-150),new WorldPoint(-40,0,-55),new WorldPoint(40,0,55),new WorldPoint(65,0,150));var p=RoadProfiles.Create(0).Instantiate();var b=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Curve",segment,p.Lanes,0,0));map=map.WithEntities(new[]{a},1);
            var plan=AutomaticJunctions.Propose(map,new[]{b});var next=plan.Apply(map,2);Assert.That(plan.Junction.Arms.Count,Is.EqualTo(4));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var retained=next.Entities.Values.OfType<Road>().Where(r=>!plan.Junction.Arms.Contains(r.Id)).ToArray();foreach(var point in new[]{segment.Start,segment.End})Assert.That(retained.Any(r=>r.Alignment.Segments.First().Start.Equals(point)||r.Alignment.Segments.Last().End.Equals(point)),Is.True);
        }
        [Test]
        public void EndpointOnAnUnsampledCurvePointStillCreatesAThreeWayJunction()
        {
            var map=MapDocument.Create("Curve T");var p=RoadProfiles.Create(0).Instantiate();var curve=AlignmentSegment.Bezier(new WorldPoint(-160,0,0),new WorldPoint(-60,0,30),new WorldPoint(60,0,-30),new WorldPoint(160,0,0));
            var main=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Curve",curve,p.Lanes,0,0));map=map.WithEntities(new[]{main},1);var at=CurveMath.Evaluate(curve,0.371);
            var plan=AutomaticJunctions.Propose(map,new[]{Road(at.X,at.Z-120,at.X,at.Z)});Assert.That(plan,Is.Not.Null);Assert.That(plan.Junction.Arms.Count,Is.EqualTo(3));Assert.That(NetworkCompiler.Compile(plan.Apply(map,2)).ErrorCount,Is.Zero);
        }
        [Test]
        public void RuleAndFarConnectionAreRemappedWithoutLosingTheirIdentity()
        {
            var map=MapDocument.Create("Rules");var a=Road(-150,0,150,0);var b=Road(150,0,230,0);var lane=a.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);var other=b.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);
            var rule=new SpeedLimit(EntityId.New(),a.Id,lane.Id,250,new MeasuredValue(12,DataStatus.Imported,"survey"));var link=new LaneConnection(EntityId.New(),new LaneEndpoint(a.Id,lane.Id,RoadEnd.End),new LaneEndpoint(b.Id,other.Id,RoadEnd.Start));map=map.WithEntities(new MapEntity[]{a,b,rule,link},1);
            var plan=AutomaticJunctions.Propose(map,new[]{Road(0,-150,0,150)});var next=plan.Apply(map,2);var mapped=(SpeedLimit)next.Entities[rule.Id];var mappedRoad=(Road)next.Entities[mapped.RoadId];var at=AlignmentTable.Build(mappedRoad.Alignment,mappedRoad.Elevation);
            Assert.That(mapped.MetresPerSecond,Is.SameAs(rule.MetresPerSecond));Assert.That(at.PointAt(at.ParameterAtStation(mapped.StationMetres)).X,Is.EqualTo(100).Within(1e-6));Assert.That(next.Entities[link.Id],Is.TypeOf<LaneConnection>());Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var remap=plan.Remapping.Single(r=>r.SourceRoad==a.Id&&r.From<250&&r.To>250);Assert.That(remap.TargetRoad,Is.EqualTo(mapped.RoadId));Assert.That(remap.MapStation(250),Is.EqualTo(mapped.StationMetres).Within(1e-7));Assert.That(remap.Lanes[lane.Id],Is.EqualTo(mapped.LaneId));
        }
        [Test]
        public void EndingInsideAnExistingPatchAddsAnApproachToTheSameJunction()
        {
            var map=MapDocument.Create("Extend node");var p=JunctionGenerator.Create(map,default,new JunctionSettings(radius:35));Assert.That(p.Valid,Is.True,p.Error);map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);
            var plan=AutomaticJunctions.Propose(map,new[]{Road(0,150,0,0)});var next=plan.Apply(map,2);var j=(Junction)next.Entities[p.Junction.Id];Assert.That(j.Arms.Count,Is.EqualTo(4));Assert.That(j.Arms.Take(3),Is.EqualTo(p.Junction.Arms));Assert.That(next.Entities.Values.OfType<Junction>().Count(),Is.EqualTo(1));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void ImpossibleMultipleCrossingsAndCentralRulesDoNotPartiallyChangeTheMap()
        {
            var map=MapDocument.Create("Reject");var a=Road(-3,-100,-3,100);var b=Road(3,-100,3,100);map=map.WithEntities(new[]{a,b},1);string original=MapJson.Serialize(map);
            Assert.Throws<ArgumentException>(()=>AutomaticJunctions.Propose(map,new[]{Road(-150,0,150,0)}));Assert.That(MapJson.Serialize(map),Is.EqualTo(original));
            var rule=new SpeedLimit(EntityId.New(),a.Id,null,100,new MeasuredValue(12,DataStatus.Default));map=map.WithEntities(new MapEntity[]{a,rule},2);original=MapJson.Serialize(map);
            Assert.Throws<ArgumentException>(()=>AutomaticJunctions.Propose(map,new[]{Road(-150,0,150,0)}));Assert.That(MapJson.Serialize(map),Is.EqualTo(original));
            using(var token=new CancellationTokenSource()){token.Cancel();Assert.Throws<OperationCanceledException>(()=>AutomaticJunctions.Propose(map,new[]{Road(-150,0,150,0)},token.Token));}
        }
    }
}
