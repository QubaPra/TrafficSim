using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Commands;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class RoadTopologyTests
    {
        private static Road Make(int kind=2,bool curve=false,double start=0,double end=100)
        {
            var p=RoadProfiles.Create(kind).Instantiate();var a=new WorldPoint(start,0,0);var b=new WorldPoint(end,0,curve?30:0);
            var segment=curve?AlignmentSegment.Bezier(a,new WorldPoint(start+30,0,0),new WorldPoint(end-30,0,30),b):AlignmentSegment.Line(a,b);
            var road=RoadAuthoring.Segment(EntityId.New(),"Topology",segment,p.Lanes,0,0);return RoadProfiles.RepairRelations(p,AlignmentTable.Build(road.Alignment).Length).Apply(road);
        }
        private static MapDocument Map(params MapEntity[] entities)=>new MapDocument(EntityId.New(),"Topology",new MapCoordinates(),entities);
        private static void Execute(EditHistory history,RoadTopologyChange plan)=>history.Execute("Topology",plan.Deletes.Select(EntityEdit.Delete).Concat(plan.Upserts.Select(e=>history.Document.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e))),history.Document.Revision);
        [Test]
        public void CurveSplitAndMergePreserveRulePositionsIdentitiesAndUndoRedo()
        {
            var road=Make(curve:true);road=road.With(elevation:new ElevationProfile(new[]{new ElevationKey(0,0),new ElevationKey(25,8),new ElevationKey(110,0)}));
            var lane=road.Lanes.First(l=>l.IsMotorLane);var rule=new SpeedLimit(EntityId.New(),road.Id,lane.Id,70,new MeasuredValue(13.8,DataStatus.Imported,"survey"));var map=Map(road,rule);var before=MapJson.Serialize(map);var axis=AlignmentTable.Build(road.Alignment,road.Elevation);
            var split=RoadTopologyEditing.Split(map,road.Id,40);var history=new EditHistory(map);Execute(history,split);
            Assert.That(history.Document.Entities.Values.OfType<Road>().Count(),Is.EqualTo(2));Assert.That(history.Document.Entities.Values.OfType<LaneConnection>().Count(),Is.EqualTo(2));
            var relocated=(SpeedLimit)history.Document.Entities[rule.Id];Assert.That(relocated.RoadId,Is.Not.EqualTo(road.Id));Assert.That(relocated.MetresPerSecond,Is.SameAs(rule.MetresPerSecond));
            var part=(Road)history.Document.Entities[relocated.RoadId];var local=AlignmentTable.Build(part.Alignment,part.Elevation);
            Assert.That(Vector3d.Between(axis.PointAt(axis.ParameterAtStation(70)),local.PointAt(local.ParameterAtStation(relocated.StationMetres))).Length,Is.LessThan(1e-6));
            foreach(var mapping in split.Remapping)
            {
                var piece=(Road)history.Document.Entities[mapping.TargetRoad];var g=AlignmentTable.Build(piece.Alignment,piece.Elevation);
                foreach(double s in new[]{mapping.From,(mapping.From+mapping.To)/2,mapping.To})
                    Assert.That(Vector3d.Between(axis.PointAt(axis.ParameterAtStation(s)),g.PointAt(g.ParameterAtStation(mapping.MapStation(s)))).Length,Is.LessThan(0.01));
            }
            history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,0)),Is.EqualTo(before));history.Redo();
            var merged=RoadTopologyEditing.Merge(history.Document,road.Id,part.Id);Execute(history,merged);
            Assert.That(history.Document.Entities.Values.OfType<Road>().Count(),Is.EqualTo(1));Assert.That(history.Document.Entities[road.Id],Is.TypeOf<Road>());
            relocated=(SpeedLimit)history.Document.Entities[rule.Id];local=AlignmentTable.Build(((Road)history.Document.Entities[road.Id]).Alignment,((Road)history.Document.Entities[road.Id]).Elevation);
            Assert.That(Vector3d.Between(axis.PointAt(axis.ParameterAtStation(70)),local.PointAt(local.ParameterAtStation(relocated.StationMetres))).Length,Is.LessThan(0.01));
            Assert.That(NetworkCompiler.Compile(history.Document).ErrorCount,Is.Zero);
        }
        [TestCase(7,2)][TestCase(7,10)][TestCase(7,40)][TestCase(8,40)][TestCase(8,90)][TestCase(8,98)]
        public void SplitTapersPreserveWidthsAndDirectedReachabilityIncludingInactivePieces(int kind,double station)
        {
            var road=Make(kind);var map=Map(road);var plan=RoadTopologyEditing.Split(map,road.Id,station);var next=plan.Apply(map,1);var result=NetworkCompiler.Compile(next);
            Assert.That(result.ErrorCount,Is.Zero,string.Join(";",result.Issues.Select(i=>i.Message)));
            foreach(var mapping in plan.Remapping)
            {
                var part=(Road)next.Entities[mapping.TargetRoad];double length=AlignmentTable.Build(part.Alignment).Length;
                foreach(var lane in road.Lanes)foreach(double s in new[]{mapping.From,(mapping.From+mapping.To)/2,mapping.To})
                    Assert.That(part.Lanes.Single(l=>l.Id==mapping.Lanes[lane.Id]).WidthAt(mapping.MapStation(s),length),Is.EqualTo(lane.WidthAt(s,100)).Within(1e-7));
            }
            var left=(Road)next.Entities[road.Id];var right=next.Entities.Values.OfType<Road>().Single(r=>r.Id!=road.Id);
            Assert.That(result.Snapshot.CanReach(left.Lanes.First(l=>l.IsMotorLane).Id,right.Lanes.First(l=>l.IsMotorLane).Id),Is.True);
            var merged=RoadTopologyEditing.Merge(next,left.Id,right.Id);Assert.That(NetworkCompiler.Compile(merged.Apply(next,2)).ErrorCount,Is.Zero);
        }
        [TestCase(false,false)][TestCase(false,true)][TestCase(true,false)][TestCase(true,true)]
        public void MergeHandlesEveryAxisOrientationWithoutLosingElevationKeysOrLaneRules(bool reverseA,bool reverseB)
        {
            var a=Make(start:reverseA?100:0,end:reverseA?0:100);var b=Make(start:reverseB?200:100,end:reverseB?100:200);
            Road Direction(Road r,bool reverse)=>r.With(lanes:r.Lanes.Select(l=>l.IsMotorLane?new Lane(l.Id,reverse?LaneDirection.AgainstAlignment:LaneDirection.AlongAlignment,l.WidthMetres,l.Kind,l.Access,l.RightMarking,l.Turns,l.WidthProfile,l.Carriageway):l));
            a=Direction(a,reverseA);b=Direction(b,reverseB);a=a.With(elevation:new ElevationProfile(new[]{new ElevationKey(0,0),new ElevationKey(20,8),new ElevationKey(100,0)}));
            var links=new RoadPorts(new[]{a,b}).Connections(Array.Empty<LaneConnection>(),new[]{a.Id,b.Id}.ToHashSet()).ToArray();
            var rule=new SpeedLimit(EntityId.New(),b.Id,b.Lanes.First(l=>l.IsMotorLane).Id,25,new MeasuredValue(15,DataStatus.Manual));var map=Map(new MapEntity[]{a,b,rule}.Concat(links).ToArray());
            var plan=RoadTopologyEditing.Merge(map,a.Id,b.Id);var next=plan.Apply(map,1);var road=next.Entities.Values.OfType<Road>().Single();var axis=AlignmentTable.Build(road.Alignment,road.Elevation);
            Assert.That(axis.Length,Is.EqualTo(200).Within(1e-8));Assert.That(axis.PointAt(axis.ParameterAtStation(reverseA?80:20)).Y,Is.EqualTo(8).Within(1e-7));
            var moved=(SpeedLimit)next.Entities[rule.Id];Assert.That(moved.StationMetres,Is.EqualTo(reverseB?175:125).Within(1e-7));Assert.That(road.Lanes.Any(l=>l.Id==moved.LaneId),Is.True);
            Assert.That(next.Entities.Values.OfType<LaneConnection>(),Is.Empty);Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void SplitRemapsExternalConnectionsWithoutChangingTheirIds()
        {
            var a=Make(start:0,end:100);var b=Make(start:100,end:200);var links=new RoadPorts(new[]{a,b}).Connections(Array.Empty<LaneConnection>(),new[]{a.Id,b.Id}.ToHashSet()).ToArray();var map=Map(new MapEntity[]{a,b}.Concat(links).ToArray());
            var plan=RoadTopologyEditing.Split(map,a.Id,50);var next=plan.Apply(map,1);
            foreach(var old in links){var updated=(LaneConnection)next.Entities[old.Id];Assert.That(updated.From.RoadId,Is.Not.EqualTo(a.Id));Assert.That(updated.To.RoadId,Is.EqualTo(b.Id));}
            Assert.That(NetworkCompiler.Compile(next).Snapshot.CanReach(a.Lanes.First(l=>l.IsMotorLane).Id,b.Lanes.Last(l=>l.IsMotorLane).Id),Is.True);
        }
        [Test]
        public void InvalidSplitAndIncompatibleMergeLeaveOriginalDocumentUntouched()
        {
            var a=Make(1);var b=Make(2,start:100,end:200);var map=Map(a,b);string before=MapJson.Serialize(map);
            Assert.Throws<ArgumentException>(()=>RoadTopologyEditing.Split(map,a.Id,0.5));Assert.Throws<ArgumentException>(()=>RoadTopologyEditing.Merge(map,a.Id,b.Id));
            Assert.That(MapJson.Serialize(map),Is.EqualTo(before));
            var plan=RoadTopologyEditing.Split(map,a.Id,50);Assert.Throws<InvalidOperationException>(()=>plan.Apply(map.WithEntities(map.Entities.Values,1),2));
        }
        [Test]
        public void EqualWidthFromDifferentSourcesCanMergeWithoutDiscardingProvenance()
        {
            var a=Make(1);var b=Make(1,start:100,end:200);b=b.With(lanes:b.Lanes.Select(l=>l.IsMotorLane?new Lane(l.Id,l.Direction,new MeasuredValue(3.5,DataStatus.Imported,"survey:abc"),l.Kind,l.Access,l.RightMarking,l.Turns,l.WidthProfile,l.Carriageway):l));
            var links=new RoadPorts(new[]{a,b}).Connections(Array.Empty<LaneConnection>(),new[]{a.Id,b.Id}.ToHashSet());var map=Map(new MapEntity[]{a,b}.Concat(links).ToArray());
            var merged=RoadTopologyEditing.Merge(map,a.Id,b.Id).Apply(map,1).Entities.Values.OfType<Road>().Single();var value=merged.Lanes.Single(l=>l.IsMotorLane).WidthMetres;
            Assert.That(value.Value,Is.EqualTo(3.5));Assert.That(value.Status,Is.EqualTo(DataStatus.Inferred));Assert.That(value.Source,Does.Contain("merged-width-v1|").And.Contain("survey:abc"));
        }
    }
}
