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
    public sealed class RoundaboutConversionTests
    {
        private static MapDocument Create(out Junction junction,int count=3,int lanes=1,double height=0)
        {
            var map=MapDocument.Create("Conversion");var settings=count==3?new JunctionSettings(lanesPerDirection:lanes,radius:25,height:height):new JunctionSettings(height:height,approaches:Enumerable.Range(0,count).Select(i=>new JunctionApproach(i*360.0/count,distance:38,incoming:lanes,outgoing:lanes)));
            var p=JunctionGenerator.Create(map,default,settings);Assert.That(p.Valid,Is.True,p.Error);junction=p.Junction;return map.WithEntities(p.Roads.Cast<MapEntity>().Append(junction),1);
        }
        private static MapDocument Attach(MapDocument map,Junction j,int index,out Road extension)
        {
            var road=(Road)map.Entities[j.Arms[index]];var frame=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);var profile=RoadProfiles.Continuation(road,false,frame.Axis.Length).Instantiate();var far=(frame.Tangent*110).AddTo(frame.Point);
            extension=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Existing road",AlignmentSegment.Line(new WorldPoint(frame.Point.X,0,frame.Point.Z),new WorldPoint(far.X,0,far.Z)),profile.Lanes,frame.Point.Y,far.Y));
            var links=new RoadPorts(map.Entities.Values.OfType<Road>().Append(extension),junctions:new[]{j}).Connections(Array.Empty<LaneConnection>(),new[]{extension.Id}.ToHashSet());
            return map.WithEntities(map.Entities.Values.Append(extension).Concat(links),map.Revision+1);
        }
        [TestCase(3,1)][TestCase(4,2)][TestCase(5,1)]
        public void ConversionPreservesApproachAndLaneIdsAndReplacesShortcutsWithARealRing(int arms,int lanes)
        {
            var map=Create(out var j,arms,lanes);string original=MapJson.Serialize(map);var plan=RoundaboutConversion.Plan(map,j,RoundaboutConversion.SuggestedSettings(j));
            Assert.That(MapJson.Serialize(map),Is.EqualTo(original));Assert.That(plan.Deletes,Is.Empty);Assert.That(plan.Junction.Id,Is.EqualTo(j.Id));Assert.That(plan.Junction.Arms,Is.EqualTo(j.Arms));
            var next=plan.Apply(map,2);foreach(var id in j.Arms)Assert.That(((Road)next.Entities[id]).Lanes.Select(l=>l.Id),Is.EqualTo(((Road)map.Entities[id]).Lanes.Select(l=>l.Id)));
            Assert.That(plan.Junction.Movements.All(m=>!(j.Arms.Contains(m.From.RoadId)&&j.Arms.Contains(m.To.RoadId))),Is.True);Assert.That(plan.Junction.Movements.Select(m=>m.Id).Intersect(j.Movements.Select(m=>m.Id)),Is.Empty);
            var result=NetworkCompiler.Compile(next);Assert.That(result.ErrorCount,Is.Zero,result.Summary);Assert.That(result.Snapshot.Roundabouts.Single().CirculatingLanes.Count,Is.EqualTo(arms*2*lanes));
            foreach(var from in j.Arms)foreach(var to in j.Arms.Where(id=>id!=from))
            {var a=((Road)next.Entities[from]).Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);var b=((Road)next.Entities[to]).Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);Assert.That(result.Snapshot.CanReach(a.Id,b.Id),Is.True);}
        }
        [Test]
        public void ConnectedRoadsRulesAndMeasuredLaneMetadataSurviveConversionUndoAndSave()
        {
            var map=Create(out var j);for(int i=0;i<j.Arms.Count;i++)map=Attach(map,j,i,out _);
            var arm=(Road)map.Entities[j.Arms[0]];var imported=new MeasuredValue(3.5,DataStatus.Imported,"survey");var lane=arm.Lanes.First(l=>l.IsMotorLane);var changed=arm.With(lanes:arm.Lanes.Select(l=>l.Id==lane.Id?new Lane(l.Id,l.Direction,imported,l.Kind,VehicleAccess.Cars|VehicleAccess.Emergency,l.RightMarking,l.Turns):l));
            var external=map.Entities.Values.OfType<Road>().First(r=>!j.Arms.Contains(r.Id));var limit=new SpeedLimit(EntityId.New(),external.Id,external.Lanes.First(l=>l.IsMotorLane).Id,35,new MeasuredValue(12,DataStatus.Imported,"survey"));
            map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=arm.Id).Append(changed).Append(limit),5);string original=MapJson.Serialize(map);var plan=RoundaboutConversion.Plan(map,j,new RoundaboutSettings(islandRadius:12));var next=plan.Apply(map,6);
            Assert.That(MapJson.Serialize(map),Is.EqualTo(original));Assert.That(next.Entities.Values.OfType<LaneConnection>().Select(c=>c.Id),Does.Contain(map.Entities.Values.OfType<LaneConnection>().First().Id));
            foreach(var road in map.Entities.Values.OfType<Road>().Where(r=>!j.Arms.Contains(r.Id)))
            {var a=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);var b=new RoadEndpointEditing.EndFrame((Road)next.Entities[road.Id],RoadEnd.End);Assert.That(Vector3d.Between(a.Point,b.Point).Length,Is.LessThan(1e-7));Assert.That(Vector3d.Dot(a.Tangent,b.Tangent),Is.GreaterThan(0.999999));}
            Assert.That(((Road)next.Entities[arm.Id]).Lanes.Single(l=>l.Id==lane.Id).WidthMetres,Is.SameAs(imported));Assert.That(((Road)next.Entities[arm.Id]).Lanes.Single(l=>l.Id==lane.Id).Access,Is.EqualTo(VehicleAccess.Cars|VehicleAccess.Emergency));
            var rule=(SpeedLimit)next.Entities[limit.Id];var mapping=plan.Remapping.Single(m=>m.SourceRoad==external.Id);Assert.That(rule.StationMetres,Is.EqualTo(mapping.MapStation(limit.StationMetres)).Within(1e-7));Assert.That(rule.MetresPerSecond,Is.SameAs(limit.MetresPerSecond));
            var history=new EditHistory(map);history.Execute("Conversion",plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(original));history.Redo();
            var result=NetworkCompiler.Compile(history.Document);Assert.That(result.ErrorCount,Is.Zero,result.Summary);Assert.That(NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(history.Document))).Snapshot.Fingerprint,Is.EqualTo(result.Snapshot.Fingerprint));Assert.Throws<InvalidOperationException>(()=>plan.Apply(next,7));
        }
        [TestCase("ban")][TestCase("path")][TestCase("pair")]
        public void ConversionRejectsAuthoredConstraintsWithoutMutatingTheMap(string kind)
        {
            var map=Create(out var j);var move=j.Movements.First();var replacement=new JunctionMovement(move.Id,move.From,move.To,move.Turn,move.Path,kind!="ban",kind=="pair",kind=="path");
            j=new Junction(j.Id,j.Centre,j.Settings,j.Arms,j.Movements.Select(m=>m.Id==move.Id?replacement:m));map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=j.Id).Append(j),2);string original=MapJson.Serialize(map);
            Assert.Throws<ArgumentException>(()=>RoundaboutConversion.Plan(map,j,new RoundaboutSettings()));Assert.That(MapJson.Serialize(map),Is.EqualTo(original));
        }
        [Test]
        public void TooFewRingLanesAndStaleSourcesAreRejected()
        {
            var map=Create(out var j,4,2);Assert.Throws<ArgumentException>(()=>RoundaboutConversion.Plan(map,j,new RoundaboutSettings()));var next=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=j.Id).Append(new Junction(j.Id,j.Centre,j.Settings,j.Arms,j.Movements)),2);Assert.Throws<InvalidOperationException>(()=>RoundaboutConversion.Plan(next,j,new RoundaboutSettings(laneCount:2)));
        }
        [Test]
        public void CompactSocketsMoveOutwardWithoutChangingHeight()
        {
            var map=MapDocument.Create("Compact");var p=JunctionGenerator.Create(map,default,new JunctionSettings(height:8));Assert.That(p.Valid,Is.True,p.Error);map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);
            var plan=RoundaboutConversion.Plan(map,p.Junction,new RoundaboutSettings());var next=plan.Apply(map,2);Assert.That(plan.Junction.Centre.Y,Is.EqualTo(8));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            foreach(var road in plan.Upserts.OfType<Road>())Assert.That(AlignmentTable.Build(road.Alignment,road.Elevation).Samples.All(s=>Math.Abs(s.Point.Y-8)<1e-7),Is.True);
        }
        [Test]
        public void DirectlyDockedNeighbourRemainsConnectedDuringConversion()
        {
            var map=Create(out var j);var neighbour=JunctionGenerator.Create(map,new WorldPoint(180,0,0),new JunctionSettings(radius:25));Assert.That(neighbour.Valid,Is.True,neighbour.Error);map=map.WithEntities(map.Entities.Values.Concat(neighbour.Roads).Append(neighbour.Junction),2);
            var a=(Road)map.Entities[j.Arms[1]];var b=neighbour.Roads[0];var from=new LaneEndpoint(a.Id,a.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Id,RoadEnd.End);var target=new LaneEndpoint(b.Id,b.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Id,RoadEnd.End);
            var dock=JunctionDocking.Move(map,j,from,default,target);Assert.That(dock.Valid,Is.True,dock.Error);var edits=dock.Roads.Cast<MapEntity>().Append(dock.Junction).ToDictionary(e=>e.Id);map=map.WithEntities(map.Entities.Values.Where(e=>!edits.ContainsKey(e.Id)).Concat(edits.Values),3);j=dock.Junction;
            var links=new RoadPorts(map.Entities.Values.OfType<Road>(),junctions:map.Entities.Values.OfType<Junction>()).Connections(Array.Empty<LaneConnection>(),j.Arms.ToHashSet()).ToArray();map=map.WithEntities(map.Entities.Values.Concat(links),4);
            var plan=RoundaboutConversion.Plan(map,j,new RoundaboutSettings(islandRadius:12));var next=plan.Apply(map,5);Assert.That(next.Entities.Values.OfType<LaneConnection>().Select(c=>c.Id).Intersect(links.Select(c=>c.Id)).Count(),Is.EqualTo(links.Count()));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
            var updated=(Junction)next.Entities[neighbour.Junction.Id];Assert.That(updated.Centre,Is.EqualTo(neighbour.Junction.Centre));foreach(int i in new[]{1,2})Assert.That(((Road)next.Entities[updated.Arms[i]]).Alignment.Segments[0].End,Is.EqualTo(neighbour.Roads[i].Alignment.Segments[0].End));
        }
        [TestCase(8)][TestCase(13)][TestCase(30)]
        public void CompactXConversionReservesEnoughSpaceForFilletsWhenTheIslandGrows(double radius)
        {
            var map=MapDocument.Create("Compact X");var p=JunctionGenerator.Create(map,default,JunctionTemplates.Create(1));Assert.That(p.Valid,Is.True,p.Error);map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);
            var plan=RoundaboutConversion.Plan(map,p.Junction,new RoundaboutSettings(islandRadius:radius));var next=plan.Apply(map,2);Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);Assert.That(plan.Junction.Settings.Roundabout.IslandRadius,Is.EqualTo(radius));
        }
        [Test]
        public void EnlargedRingCannotOverwriteUnrelatedRoads()
        {
            var map=Create(out var j);var profile=RoadProfiles.Create(0).Instantiate();var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Unrelated",AlignmentSegment.Line(new WorldPoint(-80,0,22),new WorldPoint(80,0,22)),profile.Lanes,0,0));map=map.WithEntities(map.Entities.Values.Append(road),2);string original=MapJson.Serialize(map);
            Assert.Throws<ArgumentException>(()=>RoundaboutConversion.Plan(map,j,new RoundaboutSettings(islandRadius:22)));Assert.That(MapJson.Serialize(map),Is.EqualTo(original));
        }
    }
}
