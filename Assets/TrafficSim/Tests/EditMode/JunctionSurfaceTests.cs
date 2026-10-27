using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class JunctionSurfaceTests
    {
        private static Point2d[] Rectangle(double x,double y,double w,double h)=>new[]{new Point2d(x,y),new Point2d(x+w,y),new Point2d(x+w,y+h),new Point2d(x,y+h)};
        private static double Area(PolygonMesh mesh)
        {double area=0;for(int i=0;i<mesh.Triangles.Count;i+=3)area+=Math.Abs(PlanarPolygons.Area(new[]{mesh.Vertices[mesh.Triangles[i]],mesh.Vertices[mesh.Triangles[i+1]],mesh.Vertices[mesh.Triangles[i+2]]}));return area;}
        private static double Area(JunctionSurface region)
        {double area=0;for(int i=0;i<region.Triangles.Count;i+=3){var a=region.Vertices[region.Triangles[i]];var b=region.Vertices[region.Triangles[i+1]];var c=region.Vertices[region.Triangles[i+2]];area+=Vector3d.Cross(Vector3d.Between(a,b),Vector3d.Between(a,c)).Y/2;}return area;}
        [Test]
        public void PolygonBackendSubtractsMultipleHolesWithoutFillingThem()
        {
            var holes=new[]{Rectangle(2,2,2,3),Rectangle(10,3,4,5)};
            var contours=PolygonBackend.Combine(new[]{Rectangle(0,0,20,20)},holes,PolygonOperation.Difference);var mesh=PolygonBackend.Triangulate(contours);
            Assert.That(Area(mesh),Is.EqualTo(374).Within(1e-6));
            for(int i=0;i<mesh.Triangles.Count;i+=3)
            {
                var a=mesh.Vertices[mesh.Triangles[i]];var b=mesh.Vertices[mesh.Triangles[i+1]];var c=mesh.Vertices[mesh.Triangles[i+2]];var centroid=new Point2d((a.X+b.X+c.X)/3,(a.Y+b.Y+c.Y)/3);
                Assert.That(holes.Any(h=>LassoGeometry.Contains(h,centroid)),Is.False);
            }
        }
        [Test]
        public void BooleanGeometryHandlesConcavityTouchingContoursAndSubmillimetreEdges()
        {
            var a=Rectangle(0,0,10,10);var b=Rectangle(10,0,2,2);var hole=Rectangle(5,0,0.001,5);
            var union=PolygonBackend.Combine(new[]{a,b},null,PolygonOperation.Union);Assert.That(union.Count,Is.EqualTo(1));Assert.That(Area(PolygonBackend.Triangulate(union)),Is.EqualTo(104).Within(1e-6));
            var cut=PolygonBackend.Combine(union,new[]{hole},PolygonOperation.Difference);Assert.That(Area(PolygonBackend.Triangulate(cut)),Is.EqualTo(103.995).Within(1e-6));
            var reversed=PolygonBackend.Combine(new[]{b,a},null,PolygonOperation.Union);Assert.That(reversed.SelectMany(p=>p).Select(p=>(p.X,p.Y)),Is.EqualTo(union.SelectMany(p=>p).Select(p=>(p.X,p.Y))));
        }
        [TestCase(0)][TestCase(37)][TestCase(220)]
        public void ShouldersPartitionThePatchAndMeetEachApproachAtItsActualWidth(double yaw)
        {
            var settings=new JunctionSettings(yawDegrees:yaw);settings=settings.WithApproach(2,settings.Approaches[2].With(angle:260,left:1.2,right:0.4));
            var p=JunctionGenerator.Create(MapDocument.Create("Surfaces"),default,settings);Assert.That(p.Valid,Is.True,p.Error);
            var road=p.Geometry.Surfaces.Single(r=>r.Kind==JunctionSurfaceKind.Carriageway);var shoulder=p.Geometry.Surfaces.Single(r=>r.Kind==JunctionSurfaceKind.Shoulder);
            Assert.That(Area(shoulder),Is.GreaterThan(10));Assert.That(Area(road),Is.GreaterThan(10));
            var outline=p.Geometry.Outline.Select(v=>new Point2d(v.X,v.Z)).ToArray();Assert.That(Area(road)+Area(shoulder),Is.EqualTo(Math.Abs(PlanarPolygons.Area(outline))).Within(0.002));
            foreach(var arm in p.Roads)
            {
                var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.Start);int first=arm.Lanes.ToList().FindIndex(l=>l.IsMotorLane),last=arm.Lanes.ToList().FindLastIndex(l=>l.IsMotorLane);
                foreach(var offset in new[]{frame.Section.Boundaries[first],frame.Section.Boundaries[last+1]})
                {
                    var edge=(frame.Right*offset).AddTo(frame.Point);
                    Assert.That(p.Geometry.EdgeLines.Any(line=>Vector3d.Between(line[0],edge).Length<1e-6||Vector3d.Between(line.Last(),edge).Length<1e-6),Is.True);
                }
            }
        }
        [Test]
        public void EachApproachHasItsOwnCountsWidthsAndAngleAndSurvivesPersistence()
        {
            var settings=new JunctionSettings(radius:28);
            settings=settings.WithApproach(0,settings.Approaches[0].With(incoming:2,outgoing:1,width:3.2));
            settings=settings.WithApproach(2,settings.Approaches[2].With(angle:260,width:3,left:0.5,right:1.1));
            var p=JunctionGenerator.Create(MapDocument.Create("Independent"),default,settings);Assert.That(p.Valid,Is.True,p.Error);
            Assert.That(p.Roads[0].Lanes.Count(l=>l.IsMotorLane),Is.EqualTo(3));Assert.That(p.Roads[2].Lanes.Where(l=>l.IsMotorLane).All(l=>l.WidthMetres.Value==3),Is.True);
            var map=p.Source.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);var json=MapJson.Serialize(map);var loaded=MapJson.Deserialize(json);
            Assert.That(MapJson.Serialize(loaded),Is.EqualTo(json));Assert.That(loaded.Entities.Values.OfType<Junction>().Single().Settings.Approaches[2].AngleDegrees,Is.EqualTo(260));
            var result=NetworkCompiler.Compile(loaded);Assert.That(result.ErrorCount,Is.Zero);Assert.That(result.Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(map).Snapshot.Fingerprint));
        }
        [TestCase(4)][TestCase(5)]
        public void StorageAndGeneratorAreNotHardCodedToThreeApproaches(int count)
        {
            var approaches=Enumerable.Range(0,count).Select(i=>new JunctionApproach(i*360.0/count,distance:45));var p=JunctionGenerator.Create(MapDocument.Create("General"),default,new JunctionSettings(approaches:approaches));
            Assert.That(p.Valid,Is.True,p.Error);Assert.That(p.Junction.Arms.Count,Is.EqualTo(count));Assert.That(p.Geometry.Surfaces.Count,Is.EqualTo(2));
        }
        [Test]
        public void V5MigrationPreservesIdsDisabledMovementsAndExactPathsAndAddsApproachMetadata()
        {
            var path=Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v5.json");var json=File.ReadAllText(path).Replace("\"enabled\":true","\"enabled\":false");var loaded=MapJson.Deserialize(json);var junction=loaded.Entities.Values.OfType<Junction>().Single();
            Assert.That(junction.Settings.Approaches.Count,Is.EqualTo(3));Assert.That(junction.Settings.Approaches.Select(a=>a.AngleDegrees),Is.EqualTo(new[]{180,0,270}));
            var text=MapJson.Serialize(loaded);Assert.That(text,Does.Contain("\"schemaVersion\":"+MapJson.CurrentSchemaVersion));
            Assert.That(junction.Movements.All(m=>!m.Enabled),Is.True);
            var before=System.Text.RegularExpressions.Regex.Matches(json,"\\\"path\\\":(\\[.*?\\])").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Value).ToArray();
            Assert.That(before.Length,Is.EqualTo(junction.Movements.Count));
            var after=System.Text.RegularExpressions.Regex.Matches(text,"\\\"path\\\":(\\[.*?\\])").Cast<System.Text.RegularExpressions.Match>().Select(m=>m.Value).ToArray();Assert.That(after,Is.EqualTo(before));
            // All original identities remain present, including external connections from the real v5 fixture.
            foreach(var entity in loaded.Entities.Values)Assert.That(json,Does.Contain(entity.Id.ToString()));
            foreach(var m in junction.Movements)Assert.That(json,Does.Contain(m.Id.ToString()));
            var again=MapJson.Deserialize(text);Assert.That(MapJson.Serialize(again),Is.EqualTo(text));Assert.That(NetworkCompiler.Compile(again).ErrorCount,Is.Zero);
            var regenerated=JunctionGenerator.SetMovement(loaded,junction,junction.Movements[0].Id,false);
            Assert.That(regenerated.Junction.Movements.Select(m=>m.Path),Is.EqualTo(junction.Movements.Select(m=>m.Path)));
        }
        [Test]
        public void IndependentSettingsAndDisabledMovementsRestoreThroughUndoRedo()
        {
            var p=JunctionGenerator.Create(MapDocument.Create("History"),default,new JunctionSettings(radius:28));var map=p.Source.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);
            var disabled=JunctionGenerator.SetMovement(map,p.Junction,p.Junction.Movements[0].Id,false);map=map.WithEntities(disabled.Roads.Cast<MapEntity>().Append(disabled.Junction),2);
            string before=MapJson.Serialize(map);var changed=JunctionGenerator.Create(map,p.Junction.Centre,p.Junction.Settings.WithApproach(2,p.Junction.Settings.Approaches[2].With(angle:260,left:1.1)),disabled.Junction);
            Assert.That(changed.Valid,Is.True,changed.Error);var history=new TrafficSim.Commands.EditHistory(map);
            history.Execute("Approach",changed.Roads.Cast<MapEntity>().Append(changed.Junction).Select(TrafficSim.Commands.EntityEdit.Update),map.Revision);
            Assert.That(((Junction)history.Document.Entities[p.Junction.Id]).Movements.Single(m=>m.Id==p.Junction.Movements[0].Id).Enabled,Is.False);
            history.Undo();Assert.That(MapJson.Serialize(history.Document.WithEntities(history.Document.Entities.Values,map.Revision)),Is.EqualTo(before));history.Redo();
            Assert.That(((Junction)history.Document.Entities[p.Junction.Id]).Settings.Approaches[2].AngleDegrees,Is.EqualTo(260));
        }
        [Test]
        public void BadAnglesAndInvalidRegionInputsAreRejectedRatherThanSilentlyRepaired()
        {
            var settings=new JunctionSettings();settings=settings.WithApproach(2,settings.Approaches[2].With(angle:2));var p=JunctionGenerator.Create(MapDocument.Create("Bad"),default,settings);Assert.That(p.Valid,Is.False);
            Assert.Throws<ArgumentException>(()=>PolygonBackend.Triangulate(new[]{new[]{new Point2d(double.NaN,0),new Point2d(1,0),new Point2d(0,1)}}));
            Assert.Throws<ArgumentException>(()=>new JunctionSettings(approaches:new[]{new JunctionApproach(0)}));
        }
        [Test]
        public void ShoulderOnlyEditsKeepExistingPathsButRemovingABlockedPairIsRejected()
        {
            var p=JunctionGenerator.Create(MapDocument.Create("Paths"),default,new JunctionSettings(radius:28));var map=p.Source.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);
            var changed=JunctionGenerator.Create(map,default,p.Junction.Settings.WithApproach(2,p.Junction.Settings.Approaches[2].With(left:1.1)),p.Junction);
            Assert.That(changed.Valid,Is.True,changed.Error);foreach(var m in changed.Junction.Movements)Assert.That(m.Path,Is.SameAs(p.Junction.Movements.Single(old=>old.Id==m.Id).Path));
            var left=p.Junction.Movements.First(m=>m.Turn==JunctionTurn.Left);var disabled=JunctionGenerator.SetMovement(map,p.Junction,left.Id,false);map=map.WithEntities(disabled.Roads.Cast<MapEntity>().Append(disabled.Junction),2);
            int source=disabled.Junction.Arms.ToList().IndexOf(left.From.RoadId);var reduced=disabled.Junction.Settings.WithApproach(source,disabled.Junction.Settings.Approaches[source].With(incoming:0));
            var proposal=JunctionGenerator.Create(map,default,reduced,disabled.Junction);Assert.That(proposal.Valid,Is.False);Assert.That(proposal.Error,Does.Contain("wyłączony przejazd"));
        }
    }
}
