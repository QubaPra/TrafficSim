using NUnit.Framework;
using TrafficSim.Rendering;
using TrafficSim.UnityAdapters;
using UnityEngine;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class RenderingLifetimeTests
    {
        [Test]
        public void RaisedRoadHasGroundedVisualSupportsWithoutChangingTheDocument()
        {
            var root = new GameObject("Raised road test world"); var cameraObject = new GameObject("Raised road test camera");
            var material = new Material(Shader.Find("TrafficSim/Road"));
            var world = new RoadRenderWorld(root.transform, new WorldFrame(), new WorldPicker(), cameraObject.AddComponent<Camera>(), material, material, material);
            try
            {
                var road = RoadAuthoring.Segment(TrafficSim.Core.EntityId.New(), "Raised road", AlignmentSegment.Line(new WorldPoint(0,0,0), new WorldPoint(100,0,0)), RoadAuthoring.TwoWayLanes(3.5),8,8);
                var map = new MapDocument(TrafficSim.Core.EntityId.New(), "Visual invariant",new MapCoordinates(),new[] { road });
                string before = MapJson.Serialize(map);
                world.Synchronize(map,road.Id); world.Update();
                var structure = root.GetComponentsInChildren<MeshFilter>().Single(f => f.sharedMesh.name == "Road elevation structure");
                var points = structure.sharedMesh.vertices.Select(structure.transform.TransformPoint).ToArray();
                Assert.That(points.Min(p => p.y), Is.EqualTo(0).Within(0.00001));
                Assert.That(points.Max(p => p.y), Is.GreaterThan(7.5));
                Assert.That(structure.GetComponent<MeshRenderer>().shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.On));
                Assert.That(world.SelectedHeightMetres, Is.EqualTo(8));
                Assert.That(MapJson.Serialize(map), Is.EqualTo(before));
            }
            finally
            {
                world.Dispose(); Object.DestroyImmediate(root); Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(material);
            }
        }
        [Test]
        public void WorldCanBeDisposedAfterItsSceneObjectsHaveAlreadyBeenDestroyed()
        {
            var root = new GameObject("Lifetime test world");
            var cameraObject = new GameObject("Lifetime test camera");
            var material = new Material(Shader.Find("TrafficSim/Road"));
            var world = new RoadRenderWorld(root.transform, new WorldFrame(), new WorldPicker(), cameraObject.AddComponent<Camera>(), material, material, material);
            try
            {
                Object.DestroyImmediate(root);
                Assert.DoesNotThrow(world.ClearPreview);
                Assert.DoesNotThrow(world.Dispose);
                Assert.DoesNotThrow(world.Dispose);
            }
            finally
            {
                world.Dispose();
                if (root) Object.DestroyImmediate(root);
                Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(material);
            }
        }
    }
}
