using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;
using TrafficSim.UnityAdapters;
using UnityEngine;
using EntityId = TrafficSim.Core.EntityId;

namespace TrafficSim.Tests
{
    public sealed class WorldSpaceTests
    {
        [Test]
        public void OverlappingHandlesPickTheClosestScreenPositionRegardlessOfId()
        {
            var picker=new WorldPicker();var frame=new WorldFrame();var far=EntityId.Parse("00000000-0000-0000-0000-000000000001");var near=EntityId.Parse("00000000-0000-0000-0000-000000000002");
            foreach(bool oblique in new[]{false,true})
            {
                picker.Clear();var ray=oblique?new Ray(new Vector3(0,10,-10),new Vector3(0,-1,1)):new Ray(new Vector3(0,10,0),Vector3.down);
                picker.Register(far,far,null,PickKind.Handle,Bounds3.Around(default,5),_=>new WorldPoint(0,0,-1));
                picker.Register(near,near,null,PickKind.Handle,Bounds3.Around(default,5),_=>new WorldPoint(0.1,0,0));
                Assert.That(picker.TryPick(ray,frame,Bounds3.Around(default,200),0,1,false,out var hit),Is.True);Assert.That(hit.TargetId,Is.EqualTo(near));
            }
        }
        [Test]
        public void RoadIndexMovesBoundsAndRemovesDeletedRoadsWithoutStaleCandidates()
        {
            var map = MapJson.Deserialize(File.ReadAllText(Path.Combine(Application.dataPath, "TrafficSim/Tests/Fixtures/map-v1.json")));
            var index = new RoadSpatialIndex(); index.Synchronize(map);
            var road = map.Entities.Values.OfType<Road>().First(r => r.Name == "Zachodnia");
            var result = new HashSet<EntityId>();
            index.Index.Query(Bounds3.Around(new WorldPoint(-40, 0, 0), 1), result);
            Assert.That(result, Does.Contain(road.Id));
            var moved = new Road(road.Id, road.Name, new ReferenceAlignment(new[] { AlignmentSegment.Line(new WorldPoint(10000, 0, 0), new WorldPoint(11000, 0, 0)) }), road.Lanes);
            var history = new EditHistory(map); history.Execute("Move road", new[] { EntityEdit.Update(moved) }, map.Revision);
            index.Synchronize(history.Document);
            index.Index.Query(Bounds3.Around(new WorldPoint(-40, 0, 0), 1), result);
            Assert.That(result, Is.Empty);
            index.Index.Query(Bounds3.Around(new WorldPoint(10500, 0, 0), 1), result);
            Assert.That(result, Does.Contain(road.Id));
            history.Execute("Delete network", history.Document.Entities.Keys.Select(EntityEdit.Delete), history.Document.Revision);
            index.Synchronize(history.Document);
            Assert.That(index.Index.Count, Is.Zero);
        }

        [Test]
        public void V1MigratesToExplicitDefaultAreaAndV2KeepsResizedArea()
        {
            var old = MapJson.Deserialize(File.ReadAllText(Path.Combine(Application.dataPath, "TrafficSim/Tests/Fixtures/map-v1.json")));
            Assert.That(old.Area.Width, Is.EqualTo(2048));
            Assert.That(old.Area.MinX, Is.EqualTo(-1024));
            var history = new EditHistory(old);
            var change = history.ResizeMap(new MapArea(-5000, 100, 12000, 800), old.Revision);
            Assert.That(change.AreaChanged, Is.True);
            string json = MapJson.Serialize(history.Document);
            Assert.That(json, Does.Contain("\"schemaVersion\":" + MapJson.CurrentSchemaVersion));
            var loaded = MapJson.Deserialize(json);
            Assert.That(loaded.Area.Width, Is.EqualTo(17000));
            Assert.That(loaded.Area.MinZ, Is.EqualTo(100));
            Assert.That(loaded.Entities.Count, Is.EqualTo(old.Entities.Count));
            history.Undo(); Assert.That(history.Document.Area.MinX, Is.EqualTo(-1024));
            history.Redo(); Assert.That(history.Document.Area.MaxX, Is.EqualTo(12000));
            Assert.Throws<InvalidDataException>(() => MapJson.Deserialize(json.Replace("\"area\":{", "\"unknownArea\":{")));
        }

        [Test]
        public void MovingOriginPreservesDocumentPointAtLargeCoordinates()
        {
            var frame = new WorldFrame();
            var focus = new WorldPoint(10000000.125, 123.25, -20000000.5);
            var map = MapDocument.Create("Origin invariant");
            string before = MapJson.Serialize(map);
            int events = 0; frame.OriginChanged += () => events++;
            Assert.That(frame.RebaseNear(focus), Is.True);
            Vector3 local = frame.ToLocal(focus);
            Assert.That(Math.Abs(local.x), Is.LessThan(512));
            Assert.That(Math.Abs(local.z), Is.LessThan(512));
            Assert.That(frame.ToDocument(local), Is.EqualTo(focus));
            Assert.That(frame.RebaseNear(focus), Is.False);
            Assert.That(events, Is.EqualTo(1));
            Assert.That(MapJson.Serialize(map), Is.EqualTo(before));
        }

        [Test]
        public void SpatialIndexUpdatesRemovesDeduplicatesAndSeparatesElevations()
        {
            var index = new SpatialIndex<int>(10); var result = new HashSet<int>();
            index.Upsert(1, new Bounds3(new WorldPoint(-12, 0, -12), new WorldPoint(12, 0, 12)));
            index.Upsert(2, Bounds3.Around(new WorldPoint(0, 8, 0), 1));
            index.Query(Bounds3.Around(default, 2), result);
            Assert.That(result, Is.EquivalentTo(new[] { 1 }));
            index.Upsert(1, Bounds3.Around(new WorldPoint(100, 0, 100), 1));
            index.Query(Bounds3.Around(default, 20), result);
            Assert.That(result, Is.EquivalentTo(new[] { 2 }));
            index.Remove(2); index.Query(Bounds3.Around(default, 200), result);
            Assert.That(result, Is.EquivalentTo(new[] { 1 }));
        }

        [Test]
        public void HugeBoundsAndHugeQueriesDoNotRequireHugeBucketRanges()
        {
            var index = new SpatialIndex<int>(); var result = new HashSet<int>();
            index.Upsert(1, new Bounds3(new WorldPoint(-1e20, -1, -1e20), new WorldPoint(1e20, 1, 1e20)));
            index.Upsert(2, Bounds3.Around(new WorldPoint(50000, 0, 0), 1));
            index.Query(Bounds3.Around(default, 1), result);
            Assert.That(result, Is.EquivalentTo(new[] { 1 }));
            index.Query(new Bounds3(new WorldPoint(-1e21, -2, -1e21), new WorldPoint(1e21, 2, 1e21)), result);
            Assert.That(result, Is.EquivalentTo(new[] { 1, 2 }));
            index.Remove(1); index.Query(Bounds3.Around(default, 1), result);
            Assert.That(result, Is.Empty);
        }

        [Test]
        public void PrecisePickingRespectsPriorityHeightAndRemovedTargets()
        {
            var picker = new WorldPicker(); var frame = new WorldFrame();
            var road = EntityId.New(); var lane = EntityId.New(); var handle = EntityId.New();
            picker.Register(road, road, null, PickKind.Road, Bounds3.Around(default, 1), ignored => new WorldPoint(0, 0, 0));
            picker.Register(lane, road, lane, PickKind.Lane, Bounds3.Around(default, 1), ignored => new WorldPoint(0, 0, 0));
            picker.Register(handle, road, null, PickKind.Handle, Bounds3.Around(new WorldPoint(0, 8, 0), 1), ignored => new WorldPoint(0, 8, 0));
            var ray = new Ray(new Vector3(0, 100, 0), Vector3.down); var query = Bounds3.Around(default, 200);
            Assert.That(picker.TryPick(ray, frame, query, 0, 1, true, out var hit), Is.True);
            Assert.That(hit.Kind, Is.EqualTo(PickKind.Lane)); Assert.That(hit.LaneId, Is.EqualTo(lane));
            picker.TryPick(ray, frame, query, 0, 1, false, out hit);
            Assert.That(hit.Kind, Is.EqualTo(PickKind.Handle));
            picker.Remove(handle); picker.Remove(lane);
            picker.TryPick(ray, frame, query, 0, 1, false, out hit);
            Assert.That(hit.Kind, Is.EqualTo(PickKind.Road));
            picker.Clear();
            picker.Register(road, road, null, PickKind.Road, query, ignored => null);
            Assert.That(picker.TryPick(ray, frame, query, 0, 1, false, out hit), Is.False, "A broad-phase box must not become a precise hit.");
        }
        [Test]
        public void UpperRoadOccludesLowerHandlesWhenSelectingAcrossLevels()
        {
            var picker=new WorldPicker();var frame=new WorldFrame();var upper=EntityId.New();var lower=EntityId.New();
            picker.Register(lower,lower,null,PickKind.Handle,Bounds3.Around(new WorldPoint(0,0.2,0),1),_=>new WorldPoint(0,0.2,0));
            picker.Register(upper,upper,null,PickKind.Road,Bounds3.Around(new WorldPoint(0,8,0),1),_=>new WorldPoint(0,8,0));
            Assert.That(picker.TryPick(new Ray(new Vector3(0,100,0),Vector3.down),frame,Bounds3.Around(default,200),0,1,false,out var hit),Is.True);
            Assert.That(hit.OwnerId,Is.EqualTo(upper));Assert.That(hit.Kind,Is.EqualTo(PickKind.Road));
        }
    }
}
