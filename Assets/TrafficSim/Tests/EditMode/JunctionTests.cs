using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class JunctionTests
    {
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)]
        public void CompactCatalogPresetsRetainValidConnectedGeometry(int index)
        {
            var proposal=JunctionGenerator.Create(MapDocument.Create("Compact preset"),default,JunctionTemplates.Create(index));
            Assert.That(proposal.Valid,Is.True,proposal.Error);
            Assert.That(proposal.Geometry.Paths.Count,Is.EqualTo(proposal.Junction.Movements.Count));
            Assert.That(proposal.Roads.Where(r=>proposal.Junction.Arms.Contains(r.Id)).All(r=>r.Alignment.Segments.Count>0),Is.True);
        }
        [TestCase(4.5)][TestCase(5.0)][TestCase(6.0)]
        public void CompactXSupportsTightLowSpeedTurnsWithoutASprawlingPlate(double distance)
        {
            var s=JunctionTemplates.Create(1);s=s.WithApproaches(s.Approaches.Select(a=>a.With(distance:distance)));
            var p=JunctionGenerator.Create(MapDocument.Create("Compact X"),default,s);Assert.That(p.Valid,Is.True,p.Error);
            Assert.That(p.Junction.Movements.Count(m=>m.Enabled),Is.GreaterThan(0));Assert.That(p.Geometry.Bounds.Max.X-p.Geometry.Bounds.Min.X,Is.LessThan(15));
        }
        private static JunctionProposal Create(int lanes=1,double angle=0,double height=0)
        {return JunctionGenerator.Create(MapDocument.Create("T"),new WorldPoint(0,0,0),new JunctionSettings(lanesPerDirection:lanes,yawDegrees:angle,height:height));}
        private static MapDocument Publish(JunctionProposal p)=>p.Source.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);
        [TestCase(1,0,0)][TestCase(1,37,0)][TestCase(1,90,8)][TestCase(1,221,0)]
        [TestCase(2,0,0)][TestCase(2,37,8)][TestCase(2,90,0)][TestCase(2,271,0)]
        public void TSurfaceAndMovementsMatchAllPortsAtEitherLaneCountAndRotatedElevations(int lanes,double angle,double height)
        {
            var p=Create(lanes,angle,height);Assert.That(p.Valid,Is.True,p.Error);Assert.That(p.Roads.Count,Is.EqualTo(3));Assert.That(p.Junction.Movements.Count,Is.EqualTo(lanes==1?6:8));
            var outline=p.Geometry.Vertices;double area=0;
            for(int i=0;i<p.Geometry.Triangles.Count;i+=3)
            {
                var a=outline[p.Geometry.Triangles[i]];var b=outline[p.Geometry.Triangles[i+1]];var c=outline[p.Geometry.Triangles[i+2]];
                var normal=Vector3d.Cross(Vector3d.Between(a,b),Vector3d.Between(a,c));Assert.That(normal.Y,Is.GreaterThan(0));area+=normal.Y/2;
            }
            Assert.That(area,Is.EqualTo(Math.Abs(PlanarPolygons.Area(p.Geometry.Outline.Select(v=>new Point2d(v.X,v.Z)).ToArray()))).Within(1e-6));
            foreach(var path in p.Geometry.Paths.Values)Assert.That(path.Samples.All(s=>Math.Abs(s.Point.Y-height)<1e-7),Is.True);
            var map=Publish(p);Assert.That(NetworkCompiler.Compile(map).ErrorCount,Is.Zero);
        }
        [Test]
        public void CompiledRoutesCrossTheJunctionAndRoundTripDeterministicallyWithoutScenes()
        {
            var p=Create();var map=Publish(p);var compiled=NetworkCompiler.Compile(map);Assert.That(compiled.ErrorCount,Is.Zero);var s=compiled.Snapshot;
            Assert.That(s.JunctionMovements.Count,Is.EqualTo(6));Assert.That(s.Edges.Count(e=>e.Kind==NetworkEdgeKind.Junction),Is.EqualTo(6));
            Assert.That(compiled.Issues.Count(i=>i.Code=="OpenPort"),Is.EqualTo(6),"Only outer endpoints should be open.");
            foreach(var movement in p.Junction.Movements)
            {
                Assert.That(s.CanReach(movement.From.LaneId,movement.To.LaneId),Is.True);
                var edge=s.Edges.Select((e,i)=>(e,i)).Single(e=>e.e.Source==movement.Id);Assert.That(edge.e.LengthMetres,Is.GreaterThan(0));
                Assert.That(Vector3d.Between(s.PointOnEdge(edge.i,0),s.Nodes[edge.e.From].Point).Length,Is.LessThan(0.001));
                Assert.That(Vector3d.Between(s.PointOnEdge(edge.i,1),s.Nodes[edge.e.To].Point).Length,Is.LessThan(0.001));
            }
            string json=MapJson.Serialize(map);var loaded=MapJson.Deserialize(json);Assert.That(MapJson.Serialize(loaded),Is.EqualTo(json));
            Assert.That(NetworkCompiler.Compile(loaded).Snapshot.Fingerprint,Is.EqualTo(s.Fingerprint));
            Assert.That(NetworkCompiler.Compile(map.WithEntities(map.Entities.Values.Reverse(),7)).Snapshot.Fingerprint,Is.EqualTo(s.Fingerprint));
        }
        [Test]
        public void SweptVehicleAreasFindCrossingsButDoNotConflictOppositeStraightLanes()
        {
            var p=Create();var conflicts=JunctionConflicts.Build(p.Junction,p.Geometry);Assert.That(conflicts.Any(c=>c.Kind==JunctionConflictKind.Crossing),Is.True);Assert.That(conflicts.Any(c=>c.Kind==JunctionConflictKind.Merge),Is.True);
            var straight=p.Junction.Movements.Where(m=>m.Turn==JunctionTurn.Straight).ToArray();Assert.That(straight.Length,Is.EqualTo(2));
            Assert.That(conflicts.Any(c=>(c.First==straight[0].Id&&c.Second==straight[1].Id)||(c.First==straight[1].Id&&c.Second==straight[0].Id)),Is.False);
            foreach(var c in conflicts){Assert.That(c.Bounds.Max.X-c.Bounds.Min.X,Is.GreaterThan(0));Assert.That(c.Bounds.Max.Z-c.Bounds.Min.Z,Is.GreaterThan(0));Assert.That(c.FirstTo-c.FirstFrom,Is.GreaterThan(0));}
        }
        [Test]
        public void BlockingMovementChangesReachabilityAndPaintWithOneUndoableTransaction()
        {
            var p=Create();var map=Publish(p);var move=p.Junction.Movements.First(m=>m.Turn==JunctionTurn.Left);var changed=JunctionGenerator.SetMovement(map,p.Junction,move.Id,false);
            var history=new EditHistory(map);var data=changed.Roads.Cast<MapEntity>().Append(changed.Junction).Select(EntityEdit.Update);history.Execute("Block turn",data,map.Revision);
            var snapshot=NetworkCompiler.Compile(history.Document).Snapshot;Assert.That(snapshot.JunctionMovements.ContainsKey(move.Id),Is.False);Assert.That(snapshot.CanReach(move.From.LaneId,move.To.LaneId),Is.False);
            history.Undo();Assert.That(NetworkCompiler.Compile(history.Document).Snapshot.CanReach(move.From.LaneId,move.To.LaneId),Is.True);history.Redo();
            var text=MapJson.Serialize(history.Document);Assert.That(MapJson.Deserialize(text).Entities.Values.OfType<Junction>().Single().Movements.Single(m=>m.Id==move.Id).Enabled,Is.False);
        }
        [Test]
        public void ReconfiguringUnattachedTPreservesIdsAndDisabledMovementSettings()
        {
            var p=Create();var map=Publish(p);var move=p.Junction.Movements[0];var disabled=JunctionGenerator.SetMovement(map,p.Junction,move.Id,false);
            map=map.WithEntities(disabled.Roads.Cast<MapEntity>().Append(disabled.Junction),2);
            var updated=JunctionGenerator.Create(map,new WorldPoint(10,0,20),new JunctionSettings(radius:22,approachLength:40,yawDegrees:30,height:8),disabled.Junction);
            Assert.That(updated.Valid,Is.True,updated.Error);Assert.That(updated.Junction.Id,Is.EqualTo(p.Junction.Id));Assert.That(updated.Junction.Arms,Is.EqualTo(p.Junction.Arms));
            Assert.That(updated.Junction.Movements.Select(m=>m.Id),Is.EquivalentTo(p.Junction.Movements.Select(m=>m.Id)));Assert.That(updated.Junction.Movements.Single(m=>m.Id==move.Id).Enabled,Is.False);
        }
        [Test]
        public void ExternalRoadCanConnectToOuterPortsWhileInnerPortsAndOwnedGeometryAreProtected()
        {
            var p=Create();var map=Publish(p);var arm=p.Roads[1];var profile=RoadProfiles.Create(0).Instantiate();
            var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"External",AlignmentSegment.Line(arm.Alignment.Segments.Last().End,new WorldPoint(120,0,0)),profile.Lanes,0,0));
            var links=new RoadPorts(p.Roads.Append(road)).Connections(Array.Empty<LaneConnection>(),new[]{road.Id}.ToHashSet()).ToArray();Assert.That(links.Length,Is.EqualTo(2));
            var extended=map.WithEntities(map.Entities.Values.Append(road).Concat(links),2);Assert.That(NetworkCompiler.Compile(extended).ErrorCount,Is.Zero);
            Assert.Throws<ArgumentException>(()=>RoadEndpointEditing.CheckAvailable(extended,road.Id,RoadEnd.End,new LaneEndpoint(arm.Id,arm.Lanes.First(l=>l.IsMotorLane).Id,RoadEnd.Start)));
            Assert.Throws<ArgumentException>(()=>RoadTopologyEditing.Split(extended,arm.Id,15));Assert.Throws<ArgumentException>(()=>RoadTopologyEditing.Merge(extended,arm.Id,road.Id));
            var changed=JunctionGenerator.Create(extended,p.Junction.Centre,new JunctionSettings(radius:22),p.Junction);Assert.That(changed.Valid,Is.False);
            var moved=arm.With(alignment:AlignmentEditing.Move(arm.Alignment,0,ControlKind.End,new WorldPoint(60,0,4)));Assert.That(RoadBuildProposal.Evaluate(extended,_=>new[]{moved},default).Valid,Is.False);
            var toggled=JunctionGenerator.SetMovement(extended,p.Junction,p.Junction.Movements[0].Id,false);Assert.That(toggled.Valid,Is.True);
            Assert.That(new RoadPorts(p.Roads,junctions:new[]{p.Junction}).Ports.Where(q=>q.IsJunctionPort).All(q=>q.State==PortState.Connected&&q.Peer==null),Is.True);
        }
        [Test]
        public void OverlapIsRejectedAtSameHeightButNotForRoadUnderAnElevatedT()
        {
            var lanes=RoadProfiles.Create(0).Instantiate();var road=lanes.Apply(RoadAuthoring.Segment(EntityId.New(),"Under",AlignmentSegment.Line(new WorldPoint(-100,0,0),new WorldPoint(100,0,0)),lanes.Lanes,0,0));
            var map=new MapDocument(EntityId.New(),"Overlap",new MapCoordinates(),new[]{road});var blocked=JunctionGenerator.Create(map,default,new JunctionSettings());Assert.That(blocked.Valid,Is.False);
            var bridge=JunctionGenerator.Create(map,default,new JunctionSettings(height:8));Assert.That(bridge.Valid,Is.True,bridge.Error);
            Assert.That(new RoadPorts(bridge.Roads.Append(road),junctions:new[]{bridge.Junction}).Ports.Where(q=>q.Endpoint.RoadId==road.Id).All(q=>q.Peer==null),Is.True);
        }
        [Test]
        public void OverlappingProjectionOfARampUsesHeightAtTheIntersectionRatherThanWholeTriangleBounds()
        {
            var p=RoadProfiles.Create(0);var road=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Height interpolation regression",AlignmentSegment.Line(new WorldPoint(0,0,0),new WorldPoint(4,0,3)),p.Lanes,0,100));
            var map=new MapDocument(EntityId.New(),"Ramp",new MapCoordinates(),new[]{road});
            var asset=JunctionGenerator.Create(map,new WorldPoint(51,0,-2),new JunctionSettings());Assert.That(asset.Valid,Is.True,asset.Error);
        }
        [Test]
        public void InvalidParametersDanglingReferencesAndDuplicateMovementIdsAreRejected()
        {
            Assert.Throws<ArgumentException>(()=>new JunctionSettings(radius:5));Assert.Throws<ArgumentException>(()=>new JunctionSettings(lanesPerDirection:3));
            var p=Create();Assert.Throws<ArgumentException>(()=>p.Source.WithEntities(new MapEntity[]{p.Junction},1));
            var bad=new Junction(p.Junction.Id,p.Junction.Centre,p.Junction.Settings,p.Junction.Arms,p.Junction.Movements.Concat(new[]{p.Junction.Movements[0]}));
            Assert.Throws<ArgumentException>(()=>p.Source.WithEntities(p.Roads.Cast<MapEntity>().Append(bad),1));
            var outside=JunctionGenerator.Create(p.Source,new WorldPoint(1020,0,1020),new JunctionSettings());Assert.That(outside.Valid,Is.False);
        }
        [Test]
        public void V4MigrationKeepsRoadsAndAddsNoImaginaryJunctions()
        {
            var text=File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v4.json"));var map=MapJson.Deserialize(text);
            Assert.That(map.Entities.Values.OfType<Road>().Count(),Is.EqualTo(1));Assert.That(map.Entities.Values.OfType<Junction>(),Is.Empty);
            var serialized=MapJson.Serialize(map);Assert.That(serialized,Does.Contain("\"schemaVersion\":"+MapJson.CurrentSchemaVersion));Assert.That(MapJson.Serialize(MapJson.Deserialize(serialized)),Is.EqualTo(serialized));
        }
        [Test]
        public void OutlineAndPortsRemainUsableFarFromTheWorldOrigin()
        {
            double x=1e9;var map=new MapDocument(EntityId.New(),"Large coordinates",new MapCoordinates(),Array.Empty<MapEntity>(),area:new MapArea(x-1000,x-1000,x+1000,x+1000));
            var p=JunctionGenerator.Create(map,new WorldPoint(x,0,x),new JunctionSettings(yawDegrees:37));Assert.That(p.Valid,Is.True,p.Error);
            Assert.That(NetworkCompiler.Compile(Publish(p)).ErrorCount,Is.Zero);
        }
        [TestCase(1,37,8)][TestCase(2,211,0)]
        public void RotatedMovementAndConflictDataRoundTripWithStableFingerprint(int lanes,double yaw,double level)
        {
            var p=Create(lanes,yaw,level);var map=Publish(p);var a=NetworkCompiler.Compile(map).Snapshot;var b=NetworkCompiler.Compile(MapJson.Deserialize(MapJson.Serialize(map))).Snapshot;
            Assert.That(b.Fingerprint,Is.EqualTo(a.Fingerprint));Assert.That(b.JunctionConflicts.Count,Is.EqualTo(a.JunctionConflicts.Count));
        }
        [Test]
        public void RenderingJunctionHasUpwardSurfaceAndBordersAndCanBeDisposedAfterSceneDestruction()
        {
            var p=Create();var map=Publish(p);string before=MapJson.Serialize(map);var root=new UnityEngine.GameObject("T rendering test");var cameraObject=new UnityEngine.GameObject("T test camera");
            var material=new UnityEngine.Material(UnityEngine.Shader.Find("TrafficSim/Road"));var picker=new TrafficSim.UnityAdapters.WorldPicker();var frame=new TrafficSim.UnityAdapters.WorldFrame();
            var world=new TrafficSim.Rendering.RoadRenderWorld(root.transform,frame,picker,cameraObject.AddComponent<UnityEngine.Camera>(),material,material,material);
            try
            {
                world.Synchronize(map,p.Junction.Id);world.Update();var mesh=root.GetComponentsInChildren<UnityEngine.MeshFilter>().Single(f=>f.sharedMesh.name=="Junction surface").sharedMesh;var vv=mesh.vertices;
                Assert.That(world.GeometryFor(p.Junction.Id),Is.Null);Assert.That(world.BoundsFor(p.Junction.Id).HasValue,Is.True,"Lasso focus must support junction IDs, not only RoadGeometry.");
                var camera=cameraObject.GetComponent<UnityEngine.Camera>();camera.orthographic=true;camera.orthographicSize=100;camera.transform.SetPositionAndRotation(new UnityEngine.Vector3(0,100,0),UnityEngine.Quaternion.Euler(90,0,0));
                UnityEngine.Vector2 Project(double x,double z){var s=camera.WorldToScreenPoint(new UnityEngine.Vector3((float)x,0,(float)z));return new UnityEngine.Vector2(s.x,s.y);}
                var picked=world.QueryLasso(new[]{Project(-30,-30),Project(30,-30),Project(30,30),Project(-30,30)},false,0,1);
                Assert.That(picked.Contains(p.Junction.Id),Is.True);Assert.That(picked.All(id=>world.BoundsFor(id).HasValue),Is.True);
                foreach(int sub in new[]{0,1}){var ii=mesh.GetTriangles(sub);for(int k=0;k<ii.Length;k+=3)Assert.That(UnityEngine.Vector3.Cross(vv[ii[k+1]]-vv[ii[k]],vv[ii[k+2]]-vv[ii[k]]).y,Is.GreaterThan(0));}
                Assert.That(picker.TryPick(new UnityEngine.Ray(new UnityEngine.Vector3(0,100,0),UnityEngine.Vector3.down),frame,Bounds3.Around(default,1000),0,1,false,out var hit),Is.True);Assert.That(hit.OwnerId,Is.EqualTo(p.Junction.Id));
                Assert.That(MapJson.Serialize(map),Is.EqualTo(before));UnityEngine.Object.DestroyImmediate(root);Assert.DoesNotThrow(world.Dispose);
            }
            finally{world.Dispose();if(root)UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(material);}
        }
    }
}
