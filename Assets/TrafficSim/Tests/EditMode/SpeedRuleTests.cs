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
    public sealed class SpeedRuleTests
    {
        private static Road Road(double start=0,double end=100)=>RoadAuthoring.Segment(EntityId.New(),"Road",AlignmentSegment.Line(new WorldPoint(start,0,0),new WorldPoint(end,0,0)),RoadAuthoring.TwoWayLanes(3.5),0,0);
        private static SpeedLimit Rule(Road r,double station,double kmh=50,SpeedRuleKind kind=SpeedRuleKind.Limit,LaneDirection? dir=LaneDirection.AlongAlignment,EntityId? lane=null)=>new SpeedLimit(EntityId.New(),r.Id,lane,station,new MeasuredValue(kmh/3.6,DataStatus.Manual),kind,dir);
        private static MapDocument Map(params MapEntity[] entities)=>MapDocument.Create("Speed signs").WithEntities(entities,1);
        private static NetworkSnapshot Compile(MapDocument map){var c=NetworkCompiler.Compile(map);Assert.That(c.ErrorCount,Is.Zero,c.Summary);return c.Snapshot;}
        private static CompiledSpeedSection At(NetworkSnapshot s,EntityId lane,double station)=>s.SpeedSections.Single(v=>s.Lanes[v.Lane].LaneId==lane&&v.From<=station&&v.To>station);
        [Test]
        public void DirectionalLimitAndEndProduceExplicitSectionsWithoutInventingDefaultSpeed()
        {
            var r=Road();var limit=Rule(r,20);var end=Rule(r,70,50,SpeedRuleKind.End);var s=Compile(Map(r,limit,end));var forward=r.Lanes.Single(l=>l.Direction==LaneDirection.AlongAlignment);var reverse=r.Lanes.Single(l=>l.Direction==LaneDirection.AgainstAlignment);
            Assert.That(At(s,forward.Id,10).RuleId,Is.Null);Assert.That(At(s,forward.Id,40).MetresPerSecond.Value,Is.EqualTo(50/3.6));Assert.That(At(s,forward.Id,80).IsReset,Is.True);Assert.That(At(s,forward.Id,80).MetresPerSecond,Is.Null);Assert.That(At(s,reverse.Id,40).RuleId,Is.Null);
        }
        [Test]
        public void AgainstAlignmentOrdersSignsByTravelDirection()
        {
            var r=Road();var limit=Rule(r,80,30,dir:LaneDirection.AgainstAlignment);var end=Rule(r,25,30,SpeedRuleKind.End,LaneDirection.AgainstAlignment);var s=Compile(Map(r,limit,end));var lane=r.Lanes.Single(l=>l.Direction==LaneDirection.AgainstAlignment);
            Assert.That(At(s,lane.Id,90).RuleId,Is.Null);Assert.That(At(s,lane.Id,50).RuleId,Is.EqualTo(limit.Id));Assert.That(At(s,lane.Id,10).IsReset,Is.True);
        }
        [Test]
        public void LaterRuleReplacesPreviousAndSpecificLaneWinsAtTheSameStation()
        {
            var original=Road();var lanes=new[]{new Lane(EntityId.New(),LaneDirection.AlongAlignment,new MeasuredValue(3.5,DataStatus.Manual)),new Lane(EntityId.New(),LaneDirection.AlongAlignment,new MeasuredValue(3.5,DataStatus.Manual))};var r=original.With(lanes:lanes);
            var all=Rule(r,10,50);var specific=Rule(r,10,30,lane:lanes[0].Id);var later=Rule(r,60,70);var s=Compile(Map(r,all,specific,later));Assert.That(At(s,lanes[0].Id,20).MetresPerSecond.Value,Is.EqualTo(30/3.6));Assert.That(At(s,lanes[1].Id,20).MetresPerSecond.Value,Is.EqualTo(50/3.6));Assert.That(At(s,lanes[0].Id,80).MetresPerSecond.Value,Is.EqualTo(70/3.6));
        }
        [Test]
        public void ContradictoryEqualPriorityRulesReportAnError()
        {var r=Road();var c=NetworkCompiler.Compile(Map(r,Rule(r,20,30),Rule(r,20,50)));Assert.That(c.Issues.Any(i=>i.Code=="ConflictingSpeedRules"&&i.Severity==NetworkSeverity.Error),Is.True);Assert.That(c.Snapshot,Is.Null);}
        [Test]
        public void IdenticalDuplicateIsAWarningAndHasDeterministicResolution()
        {
            var r=Road();var a=Rule(r,20);var b=Rule(r,20);var map=Map(r,a,b);var c=NetworkCompiler.Compile(map);Assert.That(c.ErrorCount,Is.Zero);Assert.That(c.Issues.Any(i=>i.Code=="DuplicateSpeedRule"),Is.True);Assert.That(c.Snapshot.Fingerprint,Is.EqualTo(Compile(map.WithEntities(new MapEntity[]{b,a,r},map.Revision)).Fingerprint));
        }
        [Test]
        public void RuleContinuesAcrossSeveralOrdinaryConnectionsAndEndsAtNextSign()
        {
            var a=Road(0,100);var b=Road(100,200);var c=Road(200,300);var roads=new[]{a,b,c};var links=new RoadPorts(roads).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());var rule=Rule(a,20);var end=Rule(c,50,kind:SpeedRuleKind.End);var map=Map(roads.Cast<MapEntity>().Concat(links).Concat(new[]{rule,end}).ToArray());var s=Compile(map);var laneB=b.Lanes.Single(l=>l.Direction==LaneDirection.AlongAlignment);var laneC=c.Lanes.Single(l=>l.Direction==LaneDirection.AlongAlignment);
            Assert.That(At(s,laneB.Id,50).RuleId,Is.EqualTo(rule.Id));Assert.That(At(s,laneC.Id,20).RuleId,Is.EqualTo(rule.Id));Assert.That(At(s,laneC.Id,80).IsReset,Is.True);
        }
        [Test]
        public void MemoizedEmptyCycleHasNoPhantomRuleAndCycleWithRuleInheritsIt()
        {
            var r=Road();var lane=r.Lanes.Single(l=>l.Direction==LaneDirection.AlongAlignment);var s=Compile(Map(r));Assert.That(At(s,lane.Id,50).RuleId,Is.Null);
            MapDocument map;
            // Exercise resolver on a directed cycle directly; full geometry remains the compiler's responsibility.
            var peers=Enumerable.Range(0,3).Select(i=>Road(i*100,(i+1)*100)).ToArray();var lanes=peers.Select(p=>p.Lanes.Single(l=>l.Direction==LaneDirection.AlongAlignment)).ToArray();var links=Enumerable.Range(0,3).Select(i=>new LaneConnection(EntityId.New(),new LaneEndpoint(peers[i].Id,lanes[i].Id,RoadEnd.End),new LaneEndpoint(peers[(i+1)%3].Id,lanes[(i+1)%3].Id,RoadEnd.Start))).ToArray();var seed=Rule(peers[1],60,40);map=Map(peers.Cast<MapEntity>().Concat(links).Append(seed).ToArray());var compiled=peers.SelectMany(p=>Compile(Map(p)).Lanes).ToArray();int index=Array.FindIndex(compiled,l=>l.LaneId==lanes[1].Id);var anchors=new[]{new CompiledSpeedLimit(seed.Id,index,60,seed.MetresPerSecond)};var sections=SpeedRules.Compile(map,compiled,anchors,new System.Collections.Generic.List<NetworkIssue>());Assert.That(sections.Any(v=>compiled[v.Lane].LaneId==lanes[0].Id&&v.RuleId==seed.Id),Is.True);
        }
        [Test]
        public void SplitPreservesRuleMetadataAndInheritedExtentWithUndoRedo()
        {
            var road=Road();var rule=Rule(road,20,40);rule=new SpeedLimit(rule.Id,road.Id,null,20,rule.MetresPerSecond,SpeedRuleKind.Limit,LaneDirection.AlongAlignment,3,2);var map=Map(road,rule);var plan=RoadTopologyEditing.Split(map,road.Id,50);var next=plan.Apply(map,2);var r=(SpeedLimit)next.Entities[rule.Id];Assert.That(r.Direction,Is.EqualTo(rule.Direction));Assert.That(r.VisualAlong,Is.EqualTo(3));Assert.That(r.VisualSide,Is.EqualTo(2));var right=next.Entities.Values.OfType<Road>().Single(v=>v.Id!=road.Id);var lane=right.Lanes.Single(l=>l.Direction==LaneDirection.AlongAlignment);Assert.That(At(Compile(next),lane.Id,25).RuleId,Is.EqualTo(rule.Id));
            var h=new EditHistory(map);h.Execute("Split",plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);h.Undo();Assert.That(h.Document.Entities[rule.Id],Is.SameAs(rule));h.Redo();Assert.That(Compile(h.Document).Fingerprint,Is.EqualTo(Compile(MapJson.Deserialize(MapJson.Serialize(h.Document))).Fingerprint));
        }
        [Test]
        public void ReverseMergeFlipsDirectionalRuleWithoutLosingItsVisualOffsets()
        {
            var a=Road(100,0);var b=Road(100,200);var rule=Rule(a,20,kind:SpeedRuleKind.End);rule=new SpeedLimit(rule.Id,a.Id,a.Lanes.Single(l=>l.Direction==LaneDirection.AlongAlignment).Id,20,rule.MetresPerSecond,rule.Kind,rule.Direction,4,2);var links=new RoadPorts(new[]{a,b}).Connections(Array.Empty<LaneConnection>(),new[]{a.Id,b.Id}.ToHashSet());var map=Map(new MapEntity[]{a,b,rule}.Concat(links).ToArray());var merged=RoadTopologyEditing.Merge(map,a.Id,b.Id).Apply(map,2);var r=(SpeedLimit)merged.Entities[rule.Id];Assert.That(r.Direction,Is.EqualTo(LaneDirection.AgainstAlignment));Assert.That(r.Kind,Is.EqualTo(SpeedRuleKind.End));Assert.That(r.VisualAlong,Is.EqualTo(4));Assert.That(r.VisualSide,Is.EqualTo(2));Assert.That(Compile(merged).SpeedLimits.Any(v=>v.Id==rule.Id&&v.Kind==SpeedRuleKind.End),Is.True);
        }
        [Test]
        public void VerticalRebuildAndAutomaticCutsPreserveKindDirectionAndVisualOffsets()
        {
            var road=RoadProfiles.Create(0).Instantiate().Apply(Road(0,260));var rule=Rule(road,20,kind:SpeedRuleKind.End);rule=new SpeedLimit(rule.Id,road.Id,null,20,rule.MetresPerSecond,rule.Kind,LaneDirection.AgainstAlignment,5,2);var map=Map(road,rule);var ramp=RoadVerticalEditing.CreateRamp(map,road,0,260,0,8).Apply(map,2);var r=(SpeedLimit)ramp.Entities[rule.Id];Assert.That((r.Kind,r.Direction,r.VisualAlong,r.VisualSide),Is.EqualTo((rule.Kind,rule.Direction,5.0,2.0)));
            var cross=RoadProfiles.Create(0).Instantiate().Apply(RoadAuthoring.Segment(EntityId.New(),"Cross",AlignmentSegment.Line(new WorldPoint(130,0,-130),new WorldPoint(130,0,130)),RoadAuthoring.TwoWayLanes(3.5),0,0));var plan=AutomaticJunctions.Propose(map,new[]{cross});Assert.That(plan,Is.Not.Null);var next=map.WithEntities(map.Entities.Values.Where(e=>!plan.Deletes.Contains(e.Id)&&!plan.Upserts.Any(u=>u.Id==e.Id)).Concat(plan.Upserts),3);r=(SpeedLimit)next.Entities[rule.Id];Assert.That((r.Kind,r.Direction,r.VisualAlong,r.VisualSide),Is.EqualTo((rule.Kind,rule.Direction,5.0,2.0)));
        }
        [Test]
        public void GraphicOffsetsDoNotChangeCompiledFingerprintOrScope()
        {
            var road=Road();var rule=Rule(road,20);var map=Map(road,rule);var a=Compile(map);var moved=new SpeedLimit(rule.Id,road.Id,null,rule.StationMetres,rule.MetresPerSecond,rule.Kind,rule.Direction,10,3);var b=Compile(map.WithEntities(new MapEntity[]{road,moved},2));Assert.That(b.Fingerprint,Is.EqualTo(a.Fingerprint));Assert.That(b.SpeedSections.Select(s=>(s.Lane,s.From,s.To,s.RuleId)),Is.EqualTo(a.SpeedSections.Select(s=>(s.Lane,s.From,s.To,s.RuleId))));
        }
        [Test]
        public void V13MigrationKeepsLegacyBidirectionalScopeAndRejectsPretendedNewFields()
        {
            var path=System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v13.json");var text=System.IO.File.ReadAllText(path);var map=MapJson.Deserialize(text);var r=map.Entities.Values.OfType<SpeedLimit>().Single();Assert.That(r.Kind,Is.EqualTo(SpeedRuleKind.Limit));Assert.That(r.Direction,Is.Null);Assert.That(r.VisualAlong,Is.Zero);Assert.That(Compile(map).SpeedLimits.Count,Is.EqualTo(2));Assert.That(MapJson.Serialize(MapJson.Deserialize(MapJson.Serialize(map))),Is.EqualTo(MapJson.Serialize(map)));
            Assert.Throws<System.IO.InvalidDataException>(()=>MapJson.Deserialize(text.Replace("\"speedLimits\":[{","\"speedLimits\":[{\"kind\":\"End\",")));
        }
        [Test]
        public void V14RoundtripRetainsUnknownProvenanceAndEndRuleMetadata()
        {
            var road=Road();var rule=new SpeedLimit(EntityId.New(),road.Id,null,30,new MeasuredValue(null,DataStatus.Unknown,"survey"),SpeedRuleKind.End,LaneDirection.AgainstAlignment,2,3);var map=Map(road,rule);var next=MapJson.Deserialize(MapJson.Serialize(map));var r=(SpeedLimit)next.Entities[rule.Id];Assert.That(r.Kind,Is.EqualTo(rule.Kind));Assert.That(r.Direction,Is.EqualTo(rule.Direction));Assert.That(r.MetresPerSecond.Status,Is.EqualTo(DataStatus.Unknown));Assert.That(r.MetresPerSecond.Source,Is.EqualTo("survey"));Assert.That(Compile(next).SpeedLimits.Single().Kind,Is.EqualTo(SpeedRuleKind.End));
        }
        [Test]
        public void DirectionMismatchIsRejectedAtomically()
        {
            var road=Road();var lane=road.Lanes.Single(l=>l.Direction==LaneDirection.AgainstAlignment);Assert.Throws<ArgumentException>(()=>Map(road,Rule(road,20,lane:lane.Id)));var map=Map(road);Assert.That(map.Entities.Count,Is.EqualTo(1));
        }
        [Test]
        public void LimitDoesNotPropagateAcrossOwnedJunctionApproaches()
        {
            var map=MapDocument.Create("Junction");var plan=JunctionGenerator.Create(map,default,new JunctionSettings());var arm=plan.Roads[0];var rule=Rule(arm,0,30,dir:null);var roads=plan.Roads.ToArray();var links=new RoadPorts(roads,junctions:new[]{plan.Junction}).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());map=Map(roads.Cast<MapEntity>().Append(plan.Junction).Append(rule).Concat(links).ToArray());var snapshot=Compile(map);Assert.That(snapshot.SpeedSections.Where(s=>snapshot.Lanes[s.Lane].RoadId!=arm.Id).All(s=>s.RuleId==null),Is.True);
        }
    }
}
