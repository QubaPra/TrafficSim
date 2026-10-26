using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;
using UnityEngine;
using EntityId = TrafficSim.Core.EntityId;

namespace TrafficSim.Tests
{
    public sealed class DocumentTests
    {
        private static EntityId Id(int number) => EntityId.Parse("00000000-0000-0000-0000-" + number.ToString("D12"));
        private static string FixtureJson => File.ReadAllText(Path.Combine(Application.dataPath, "TrafficSim/Tests/Fixtures/map-v1.json"));
        private static MapDocument Fixture() => MapJson.Deserialize(FixtureJson);
        private static Road Rename(Road road, string name) => new Road(road.Id, name, road.Alignment, road.Lanes);
        private static string Content(MapDocument map) => MapJson.Serialize(map.WithEntities(map.Entities.Values, 0));

        [Test]
        public void VersionOneFixturePreservesExplicitReferencesUnitsAndUnknownValues()
        {
            var map = Fixture();
            Assert.That(map.Id, Is.EqualTo(Id(1)));
            Assert.That(map.Revision, Is.EqualTo(7));
            Assert.That(map.Entities.Count, Is.EqualTo(5));
            var road = (Road)map.Entities[Id(20)];
            Assert.That(road.Alignment.Segments[0].Kind, Is.EqualTo(SegmentKind.CubicBezier));
            Assert.That(road.Alignment.Segments[0].Control2.Z, Is.EqualTo(20));
            Assert.That(road.Lanes[0].WidthMetres.Source, Is.EqualTo("synthetic:survey-1"));
            Assert.That(road.Lanes[1].WidthMetres.Status, Is.EqualTo(DataStatus.Unknown));
            Assert.That(road.Lanes[1].WidthMetres.Value, Is.Null);
            var connection = (LaneConnection)map.Entities[Id(30)];
            Assert.That(connection.From.LaneId, Is.EqualTo(Id(11)));
            Assert.That(connection.To.RoadId, Is.EqualTo(Id(20)));
            var sign = (SpeedLimit)map.Entities[Id(40)];
            Assert.That(sign.LaneId, Is.EqualTo(Id(11)));
            Assert.That(sign.StationMetres, Is.EqualTo(10.25));
            Assert.That(Measurements.ToKilometresPerHour(sign.MetresPerSecond.Value.Value), Is.EqualTo(50).Within(1e-12));
            Assert.That(map.Coordinates.ProjectedCrs, Is.Null);
        }

        [Test]
        public void RoundTripIsCanonicalAndIndependentOfEntityInsertionOrder()
        {
            var map = Fixture();
            string json = MapJson.Serialize(map);
            Assert.That(MapJson.Serialize(MapJson.Deserialize(json)), Is.EqualTo(json));
            Assert.That(MapJson.Serialize(map.WithEntities(map.Entities.Values.Reverse(), map.Revision)), Is.EqualTo(json));
            Assert.That(json, Does.Not.Contain("UnityEngine").And.Not.Contain("__type"));
            Assert.That(MapJson.Deserialize(json).Name, Is.EqualTo("Dwie drogi — próba zapisu"));
        }

        [Test]
        public void DoublePrecisionAndCoordinateMetadataSurvivePersistence()
        {
            var p = new WorldPoint(123456789.12345679, 12.000000001, -987654321.9876543);
            var road = new Road(Id(10), "Precision", new ReferenceAlignment(new[] { AlignmentSegment.Line(p, new WorldPoint(p.X + 1, p.Y, p.Z)) }),
                new[] { new Lane(Id(11), LaneDirection.AlongAlignment, new MeasuredValue(3.5, DataStatus.Manual)) });
            var map = new MapDocument(Id(1), "Precision", new MapCoordinates("EPSG:2180", new WorldPoint(500000, 100, 400000), "PL-EVRF2007-NH"), new[] { road });
            var loaded = MapJson.Deserialize(MapJson.Serialize(map));
            Assert.That(((Road)loaded.Entities[Id(10)]).Alignment.Segments[0].Start, Is.EqualTo(p));
            Assert.That(loaded.Coordinates.ProjectedOriginMetres, Is.EqualTo(map.Coordinates.ProjectedOriginMetres));
            Assert.That(loaded.Coordinates.ProjectedCrs, Is.EqualTo("EPSG:2180"));
            Assert.That(loaded.Coordinates.VerticalDatum, Is.EqualTo("PL-EVRF2007-NH"));
        }

        [Test]
        public void UndoEntireSeriesAndRedoRestoresContentWithMonotonicRevisions()
        {
            var initial = MapDocument.Create("Session");
            var history = new EditHistory(initial);
            var fixture = Fixture();
            var create = history.Execute("Create connected roads", fixture.Entities.Values.Select(EntityEdit.Create), 0);
            Assert.That(create.Created.Count, Is.EqualTo(5));
            var road = (Road)history.Document.Entities[Id(10)];
            var update = history.Execute("Rename", new[] { EntityEdit.Update(Rename(road, "Updated")) }, 1);
            Assert.That(update.Updated, Is.EqualTo(new[] { Id(10) }));
            history.Execute("Delete speed rule", new[] { EntityEdit.Delete(Id(40)) }, 2);
            string final = Content(history.Document);
            long revision = history.Document.Revision;
            while (history.CanUndo) { history.Undo(); Assert.That(history.Document.Revision, Is.EqualTo(++revision)); }
            Assert.That(Content(history.Document), Is.EqualTo(Content(initial)));
            while (history.CanRedo) { history.Redo(); Assert.That(history.Document.Revision, Is.EqualTo(++revision)); }
            Assert.That(Content(history.Document), Is.EqualTo(final));
            Assert.That(history.Document.Entities.Count, Is.EqualTo(4));
            Assert.That(((Road)history.Document.Entities[Id(10)]).Name, Is.EqualTo("Updated"));
        }

        [Test]
        public void FailureInMiddleDoesNotPublishCandidateOrDestroyRedo()
        {
            var initial = Fixture(); var history = new EditHistory(initial);
            var road = (Road)initial.Entities[Id(10)];
            history.Execute("Rename", new[] { EntityEdit.Update(Rename(road, "Changed")) }, initial.Revision);
            history.Undo();
            var before = history.Document;
            Assert.Throws<InvalidOperationException>(() => history.Execute("Invalid group", new[]
            {
                EntityEdit.Update(Rename(road, "Must not survive")), EntityEdit.Delete(Id(999)), EntityEdit.Delete(Id(20))
            }, before.Revision));
            Assert.That(history.Document, Is.SameAs(before));
            Assert.That(history.CanUndo, Is.False);
            Assert.That(history.CanRedo, Is.True);
            history.Redo();
            Assert.That(((Road)history.Document.Entities[Id(10)]).Name, Is.EqualTo("Changed"));
        }

        [Test]
        public void ReferentialFailureRollsBackButGroupedDependencyDeletionIsAllowed()
        {
            var history = new EditHistory(Fixture());
            var before = history.Document;
            Assert.Throws<ArgumentException>(() => history.Execute("Dangling deletion", new[] { EntityEdit.Delete(Id(10)) }, before.Revision));
            Assert.That(history.Document, Is.SameAs(before));
            var changes = history.Execute("Delete road with its dependants", new[]
            { EntityEdit.Delete(Id(10)), EntityEdit.Delete(Id(30)), EntityEdit.Delete(Id(31)), EntityEdit.Delete(Id(40)) }, before.Revision);
            Assert.That(changes.Deleted.Count, Is.EqualTo(4));
            Assert.That(history.Document.Entities.Count, Is.EqualTo(1));
            history.Undo();
            Assert.That(Content(history.Document), Is.EqualTo(Content(before)));
        }

        [Test]
        public void CreateDependenciesMayAppearAfterTheirReferencesInOneTransaction()
        {
            var history = new EditHistory(MapDocument.Create("Import candidate"));
            var entities = Fixture().Entities.Values.OrderBy(e => e is Road ? 1 : 0);
            history.Execute("Create network", entities.Select(EntityEdit.Create), 0);
            Assert.That(history.Document.Entities.Count, Is.EqualTo(5));
            history.Undo();
            Assert.That(history.Document.Entities, Is.Empty);
        }

        [Test]
        public void NewBranchDropsRedoAndRejectsStaleResults()
        {
            var history = new EditHistory(Fixture());
            var road = (Road)history.Document.Entities[Id(10)];
            long stale = history.Document.Revision;
            history.Execute("First", new[] { EntityEdit.Update(Rename(road, "First")) }, stale);
            history.Undo();
            Assert.Throws<InvalidOperationException>(() => history.Execute("Stale result", new[] { EntityEdit.Update(road) }, stale));
            history.Execute("Branch", new[] { EntityEdit.Update(Rename(road, "Branch")) }, history.Document.Revision);
            Assert.That(history.CanRedo, Is.False);
        }

        [Test]
        public void HistoryCapacityBoundsUndoWithoutBreakingRedo()
        {
            var history = new EditHistory(Fixture(), 2);
            var road = (Road)history.Document.Entities[Id(10)];
            for (int i = 0; i < 3; i++) history.Execute("Rename", new[] { EntityEdit.Update(Rename(road, "Name" + i)) }, history.Document.Revision);
            history.Undo(); history.Undo();
            Assert.That(history.CanUndo, Is.False);
            Assert.That(((Road)history.Document.Entities[Id(10)]).Name, Is.EqualTo("Name0"));
            history.Redo(); history.Redo();
            Assert.That(((Road)history.Document.Entities[Id(10)]).Name, Is.EqualTo("Name2"));
        }

        [Test]
        public void RevisionOverflowDoesNotMutateHistory()
        {
            var map = Fixture(); var history = new EditHistory(map.WithEntities(map.Entities.Values, long.MaxValue));
            var before = history.Document;
            Assert.Throws<OverflowException>(() => history.Execute("Overflow", new[] { EntityEdit.Delete(Id(40)) }, long.MaxValue));
            Assert.That(history.Document, Is.SameAs(before));
            Assert.That(history.CanUndo, Is.False);
        }

        [Test]
        public void UpdatingLaneOrderAndWidthKeepsIdsAndOldSnapshotImmutable()
        {
            var map = Fixture(); var history = new EditHistory(map);
            var original = (Road)map.Entities[Id(10)];
            var lanes = original.Lanes.Reverse().Select(l => new Lane(l.Id, l.Direction, new MeasuredValue(4, DataStatus.Manual))).ToArray();
            var updated = new Road(original.Id, original.Name, original.Alignment, lanes);
            // The domain copies caller-owned arrays.
            lanes[0] = null;
            history.Execute("Reorder lanes", new[] { EntityEdit.Update(updated) }, map.Revision);
            Assert.That(updated.Lanes[0].Id, Is.EqualTo(Id(12)));
            Assert.That(original.Lanes[0].Id, Is.EqualTo(Id(11)));
            Assert.That(original.Lanes[0].WidthMetres.Value, Is.EqualTo(3.5));
            Assert.That(((LaneConnection)history.Document.Entities[Id(30)]).From.LaneId, Is.EqualTo(Id(11)));
        }

        [Test]
        public void RemovingReferencedLaneIsRejected()
        {
            var map = Fixture(); var history = new EditHistory(map); var road = (Road)map.Entities[Id(10)];
            var updated = new Road(road.Id, road.Name, road.Alignment, road.Lanes.Skip(1));
            Assert.Throws<ArgumentException>(() => history.Execute("Remove referenced lane", new[] { EntityEdit.Update(updated) }, map.Revision));
            Assert.That(history.Document, Is.SameAs(map));
        }

        [TestCase("\"schemaVersion\": 1", "\"schemaVersion\": 999")]
        [TestCase("\"schemaVersion\": 1", "\"schemaVersion\": 0")]
        public void UnsupportedSchemasAreNeverSilentlyDowngraded(string from, string to) =>
            Assert.Throws<NotSupportedException>(() => MapJson.Deserialize(FixtureJson.Replace(from, to)));

        [TestCase("\"format\": \"TrafficSim.Map\"", "\"format\": \"Other.Map\"")]
        [TestCase("\"units\": \"metres-seconds-radians\"", "\"units\": \"feet\"")]
        [TestCase("\"direction\": \"AlongAlignment\"", "\"direction\": \"1\"")]
        [TestCase("\"value\": 3.5", "\"value\": -2")]
        [TestCase("\"value\": null", "\"value\": 0")]
        [TestCase("\"end\": \"Start\"", "\"end\": \"End\"")]
        [TestCase("00000000-0000-0000-0000-000000000011", "00000000-0000-0000-0000-000000000010")]
        [TestCase("00000000-0000-0000-0000-000000000001", "broken-id")]
        public void InvalidFileValuesAndReferencesAreRejected(string from, string to) =>
            Assert.Throws<InvalidDataException>(() => MapJson.Deserialize(FixtureJson.Replace(from, to)));

        [TestCase("")]
        [TestCase("{")]
        [TestCase("null")]
        [TestCase("{}")]
        public void MalformedAndIncompleteMapsAreRejected(string json) => Assert.Throws<InvalidDataException>(() => MapJson.Deserialize(json));

        [Test]
        public void SaveCreatesAndAtomicallyReplacesFileWithoutLeavingTemporaryFiles()
        {
            string directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ".agent-work/tmp/persistence-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "map.trafficsim.json");
                var original = Fixture(); MapJson.Save(path, original);
                Assert.That(MapJson.Serialize(MapJson.Load(path)), Is.EqualTo(MapJson.Serialize(original)));
                var history = new EditHistory(original);
                history.Execute("Remove rule", new[] { EntityEdit.Delete(Id(40)) }, original.Revision);
                MapJson.Save(path, history.Document);
                Assert.That(MapJson.Load(path).Entities.ContainsKey(Id(40)), Is.False);
                Assert.That(Directory.GetFiles(directory).Length, Is.EqualTo(1));
                Assert.Throws<ArgumentNullException>(() => MapJson.Save(path, null));
                Assert.That(MapJson.Load(path).Entities.ContainsKey(Id(40)), Is.False);
            }
            finally
            {
                // Only this test's known files, no recursive cleanup of user paths.
                foreach (string file in Directory.GetFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
        }

        [Test]
        public void NonFiniteCoordinatesAndEmptyIdentitiesAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldPoint(double.NaN, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldPoint(0, double.PositiveInfinity, 0));
            Assert.Throws<ArgumentException>(() => new MapDocument(default, "Empty ID", new MapCoordinates(), Array.Empty<MapEntity>()));
            Assert.Throws<ArgumentException>(() => new MeasuredValue(0, DataStatus.Unknown));
        }
    }
}
