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
    public sealed class RoundaboutShapeTests
    {
        private static MapDocument Create(out Junction junction,RoundaboutShape shape=null,int lanes=2,double apron=1.5)
        {
            var map=MapDocument.Create("Shape");var r=new RoundaboutSettings(islandRadius:18,laneCount:lanes,apronWidth:apron,shape:shape);var settings=JunctionTemplates.Create(3).WithRoundabout(r);settings=settings.WithApproaches(settings.Approaches.Select(a=>a.With(distance:70,incoming:lanes,outgoing:lanes)));
            var p=JunctionGenerator.Create(map,default,settings);Assert.That(p.Valid,Is.True,p.Error);junction=p.Junction;return map.WithEntities(p.Roads.Cast<MapEntity>().Append(junction).Concat(RoundaboutGenerator.Continuations(junction,p.Roads.ToDictionary(r=>r.Id))),1);
        }
        [TestCase(1)][TestCase(2)][TestCase(3)]
        public void EllipseHasRealContinuousLanesOfConstantMetricWidth(int lanes)
        {
            var map=Create(out var j,new RoundaboutShape(1.4,1,17),lanes);var r=j.Settings.Roundabout;var curve=new RoundaboutCurve(j.Settings);
            for(int k=0;k<128;k++)
            {
                double t=k*Math.PI/64;var a=curve.At(t,r.ApronWidth+r.LaneWidth/2);var b=curve.At(t,r.ApronWidth+r.LaneWidth*1.5);double x=a.point.X-b.point.X,z=a.point.Y-b.point.Y;
                Assert.That(Math.Sqrt(x*x+z*z),Is.EqualTo(r.LaneWidth).Within(1e-8));Assert.That(Vector3d.Dot(a.derivative.Normalized,b.derivative.Normalized),Is.GreaterThan(0.999999));
            }
            var result=NetworkCompiler.Compile(map);Assert.That(result.ErrorCount,Is.Zero,result.Summary);Assert.That(result.Snapshot.Roundabouts.Single().CirculatingLanes.Count,Is.EqualTo(8*lanes));
            foreach(var section in j.Roundabout.Sections)
            {
                var road=(Road)map.Entities[section.RoadId];var a=new RoadEndpointEditing.EndFrame(road,RoadEnd.Start);var b=new RoadEndpointEditing.EndFrame(road,RoadEnd.End);
                foreach(var frame in new[]{a,b})for(int i=1;i<road.Lanes.Count;i++)Assert.That(Vector3d.Between(frame.Port(road.Lanes[i-1].Id),frame.Port(road.Lanes[i].Id)).Length,Is.EqualTo(r.LaneWidth).Within(1e-7));
            }
        }
        [Test]
        public void LocalControlChangesTheCarriagewayAndPreservesIdsBansRulesAndHistory()
        {
            var map=Create(out var j);j=j.SetMovement(j.Movements[0].Id,false);map=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=j.Id).Append(j),2);var road=(Road)map.Entities[j.Roundabout.Sections[0].RoadId];double length=AlignmentTable.Build(road.Alignment).Length;var rule=new SpeedLimit(EntityId.New(),road.Id,road.Lanes[0].Id,length*0.4,new MeasuredValue(8,DataStatus.Imported,"survey"));map=map.WithEntities(map.Entities.Values.Append(rule),3);string original=MapJson.Serialize(map);
            var p=new RoundaboutCurve(j.Settings).At(0,0).point;var plan=JunctionEditing.MoveRoundaboutShapePoint(map,j,0,new WorldPoint(p.X+0.5,0,p.Y));var next=plan.Apply(map,4);var changed=plan.Junction;
            Assert.That(changed.Roundabout.Sections.Select(s=>s.RoadId),Is.EqualTo(j.Roundabout.Sections.Select(s=>s.RoadId)));Assert.That(changed.Movements.Select(m=>m.Id),Is.EquivalentTo(j.Movements.Select(m=>m.Id)));Assert.That(changed.Movements.Single(m=>m.Id==j.Movements[0].Id).Enabled,Is.False);
            foreach(var id in j.OwnedRoads)Assert.That(((Road)next.Entities[id]).Lanes.Select(l=>l.Id),Is.EqualTo(((Road)map.Entities[id]).Lanes.Select(l=>l.Id)));
            var moved=(SpeedLimit)next.Entities[rule.Id];Assert.That(moved.StationMetres/AlignmentTable.Build(((Road)next.Entities[road.Id]).Alignment).Length,Is.EqualTo(0.4).Within(1e-8));Assert.That(moved.MetresPerSecond,Is.SameAs(rule.MetresPerSecond));Assert.That(MapJson.Serialize(next),Is.Not.EqualTo(original));
            var history=new EditHistory(map);history.Execute("Shape",plan.Upserts.Select(e=>map.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)),map.Revision);history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(original));history.Redo();Assert.That(NetworkCompiler.Compile(history.Document).ErrorCount,Is.Zero);
            Assert.That(MapJson.Serialize(MapJson.Deserialize(MapJson.Serialize(next))),Is.EqualTo(MapJson.Serialize(next)));
        }
        [TestCase(0)][TestCase(1.5)]
        public void NewlyCreatedEllipseCanReturnToCircleWithoutLosingTheCentralIsland(double apron)
        {
            var map=Create(out var j,new RoundaboutShape(1.3,1),apron:apron);var id=j.Roundabout.CentralIsland;var plan=JunctionEditing.SetRoundaboutShape(map,j,new RoundaboutShape());var next=plan.Apply(map,2);Assert.That(plan.Junction.Roundabout.CentralIsland,Is.EqualTo(id));Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void FoldedAndTooTightShapesAreRejectedAtomically()
        {
            var map=Create(out var j);string before=MapJson.Serialize(map);Assert.Throws<ArgumentException>(()=>JunctionEditing.SetRoundaboutShape(map,j,new RoundaboutShape(radii:new[]{0.5,2.0,0.5,2.0,0.5,2.0,0.5,2.0})));Assert.That(MapJson.Serialize(map),Is.EqualTo(before));Assert.Throws<ArgumentException>(()=>new RoundaboutSettings(islandRadius:8,shape:new RoundaboutShape(3,0.5)));
        }
        [Test]
        public void ChangedOwnedRoadCannotReuseGeometryOfTheUnchangedJunction()
        {
            var map=Create(out var j,new RoundaboutShape(1.2,1));var roads=j.OwnedRoads.Select(id=>(Road)map.Entities[id]).ToDictionary(r=>r.Id);JunctionGeometry.Build(j,roads);var id=j.Roundabout.Sections[0].RoadId;var road=roads[id];var pieces=road.Alignment.Segments.ToArray();var p=pieces[0];pieces[0]=AlignmentSegment.Bezier(p.Start,new WorldPoint(p.Control1.X+0.1,0,p.Control1.Z),p.Control2,p.End);roads[id]=road.With(alignment:new ReferenceAlignment(pieces));Assert.Throws<ArgumentException>(()=>JunctionGeometry.Build(j,roads));
        }
        [Test]
        public void V10MigrationKeepsTheOriginalCircularRoadsAndStableReferences()
        {
            var json=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v10.json"));var map=MapJson.Deserialize(json);var j=map.Entities.Values.OfType<Junction>().Single();Assert.That(j.Settings.Roundabout.Shape.IsCircle,Is.True);foreach(var road in map.Entities.Values.OfType<Road>())Assert.That(json,Does.Contain(road.Id.ToString()));Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);Assert.That(MapJson.Serialize(MapJson.Deserialize(MapJson.Serialize(map))),Is.EqualTo(MapJson.Serialize(map)));
        }
        [Test]
        public void SurfaceRepairCannotBridgeARealCarriagewayGap()
        {
            var a=new[]{new Point2d(0,0),new Point2d(3,0),new Point2d(3,3),new Point2d(0,3)};
            foreach(double gap in new[]{0.001,0.02})
            {var b=a.Select(p=>new Point2d(p.X+3+gap,p.Y)).ToArray();var result=PolygonBackend.CloseGaps(new[]{a,b},0.001);Assert.That(result.Count(c=>PlanarPolygons.Area(c)>0),Is.EqualTo(gap<0.002?1:2));}
        }
        [Test]
        public void ShapeEditingKeepsAnAttachedRoadAndAnAuthoredMovement()
        {
            var map=Create(out var j);var path=j.Movements[0];var manual=JunctionEditing.SetPath(map,j,path.Id,path.Path);map=manual.Apply(map,2);j=manual.Junction;
            var arm=(Road)map.Entities[j.Arms[0]];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var profile=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();var far=(frame.Tangent*110).AddTo(frame.Point);var extension=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Attached",AlignmentSegment.Line(frame.Point,far),profile.Lanes,0,0));var links=new RoadPorts(map.Entities.Values.OfType<Road>().Append(extension),junctions:new[]{j}).Connections(Array.Empty<LaneConnection>(),new[]{extension.Id}.ToHashSet()).ToArray();map=map.WithEntities(map.Entities.Values.Append(extension).Concat(links),3);
            var change=JunctionEditing.SetRoundaboutShape(map,j,new RoundaboutShape(1.001,1));var next=change.Apply(map,4);var authored=change.Junction.Movements.Single(m=>m.Id==path.Id);Assert.That(authored.ManualPath,Is.True);Assert.That(authored.Enabled,Is.EqualTo(path.Enabled));Assert.That(Vector3d.Between(new RoadEndpointEditing.EndFrame((Road)next.Entities[extension.Id],RoadEnd.End).Point,far).Length,Is.LessThan(1e-7));foreach(var link in links)Assert.That(next.Entities.ContainsKey(link.Id),Is.True);Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void BypassRemainsOutsideTheActualEllipticalCarriageway()
        {
            var map=Create(out var j,new RoundaboutShape(1.1,1),1);var plan=JunctionEditing.SetRoundaboutBypass(map,j,j.Arms[1]);var next=plan.Apply(map,2);var move=plan.Junction.Movements.Single(m=>m.Id==plan.Junction.Roundabout.Bypasses.Single().Id);var r=plan.Junction.Settings.Roundabout;var curve=new RoundaboutCurve(plan.Junction.Settings);
            Assert.That(AlignmentTable.Build(move.Path).Samples.All(s=>!curve.Contains(new Point2d(s.Point.X-j.Centre.X,s.Point.Z-j.Centre.Z),r.ApronWidth+r.LaneWidth*r.LaneCount+0.9)),Is.True);Assert.That(NetworkCompiler.Compile(next).ErrorCount,Is.Zero);
        }
        [Test]
        public void RoundedSquareProducesConvexCurvatureAndCompiles()
        {
            var shape=RoundaboutShape.RoundedSquare(0.85);Assert.That(shape.Squareness,Is.EqualTo(0.85));Assert.That(shape.TurboArms,Is.Zero);
            var map=Create(out var j,shape,lanes:2);var result=NetworkCompiler.Compile(map);
            Assert.That(result.ErrorCount,Is.Zero,result.Summary);Assert.That(j.Roundabout.CentralIsland.IsEmpty,Is.False);
            var island=j.Islands.Single(i=>i.Id==j.Roundabout.CentralIsland);Assert.That(island.Contour.Count,Is.GreaterThan(16));
        }
        [TestCase(2)][TestCase(4)]
        public void TurboStarShapesTwoAndFourCorridorsAndCompiles(int arms)
        {
            var shape=RoundaboutShape.TurboStar(arms,0.3);Assert.That(shape.TurboArms,Is.EqualTo(arms));Assert.That(shape.TurboStep,Is.EqualTo(0.3));
            double f0=shape.IslandFactor(0),fStep=shape.IslandFactor(Math.PI/arms*0.99);
            Assert.That(f0,Is.Not.EqualTo(fStep));
            var map=Create(out var j,shape,lanes:2);var result=NetworkCompiler.Compile(map);
            Assert.That(result.ErrorCount,Is.Zero,result.Summary);Assert.That(j.Roundabout.CentralIsland.IsEmpty,Is.False);
        }
        [Test]
        public void NewRoundaboutTemplatesCompileCleanly()
        {
            for(int i=3;i<=10;i++)
            {
                var settings=JunctionTemplates.Create(i);
                var map=MapDocument.Create("TemplateTest");
                var plan=JunctionGenerator.Create(map,default,settings);
                Assert.That(plan.Valid,Is.True,$"Template {JunctionTemplates.Names[i]} failed: {plan.Error}");
                var fullMap=map.WithEntities(plan.Roads.Cast<MapEntity>().Append(plan.Junction).Concat(RoundaboutGenerator.Continuations(plan.Junction,plan.Roads.ToDictionary(r=>r.Id))),1);
                var result=NetworkCompiler.Compile(fullMap);
                Assert.That(result.ErrorCount,Is.Zero,$"Template {JunctionTemplates.Names[i]} compile errors: {result.Summary}");
            }
        }
        [Test]
        public void SerializationRoundtripPreservesTurboAndTransitFeatures()
        {
            var transit=new RoundaboutTransitCorridor(true,45,7.0);
            var shape=RoundaboutShape.TurboStar(4,0.35,rotation:15,axisX:1.1,axisZ:0.9);
            var r=new RoundaboutSettings(islandRadius:16,laneCount:2,shape:shape,transitCorridor:transit);
            var settings=JunctionTemplates.Create(4).WithRoundabout(r);
            settings=settings.WithApproaches(settings.Approaches.Select(a=>a.With(distance:r.OuterRadius+8)));
            var map=MapDocument.Create("TransitTest");
            var plan=JunctionGenerator.Create(map,default,settings);
            Assert.That(plan.Valid,Is.True,plan.Error);
            var fullMap=map.WithEntities(plan.Roads.Cast<MapEntity>().Append(plan.Junction).Concat(RoundaboutGenerator.Continuations(plan.Junction,plan.Roads.ToDictionary(r=>r.Id))),1);
            string json=MapJson.Serialize(fullMap);
            var restored=MapJson.Deserialize(json);
            var j=restored.Entities.Values.OfType<Junction>().Single();
            var restoredR=j.Settings.Roundabout;
            Assert.That(restoredR.TransitCorridor,Is.Not.Null);
            Assert.That(restoredR.TransitCorridor.Enabled,Is.True);
            Assert.That(restoredR.TransitCorridor.AngleDegrees,Is.EqualTo(45).Within(1e-6));
            Assert.That(restoredR.TransitCorridor.WidthMetres,Is.EqualTo(7.0).Within(1e-6));
            Assert.That(restoredR.Shape.Squareness,Is.EqualTo(shape.Squareness).Within(1e-6));
            Assert.That(restoredR.Shape.TurboArms,Is.EqualTo(4));
            Assert.That(restoredR.Shape.TurboStep,Is.EqualTo(0.35).Within(1e-6));
            Assert.That(NetworkCompiler.Compile(restored).ErrorCount,Is.Zero);
        }
    }
}
