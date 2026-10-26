using NUnit.Framework;
using TrafficSim.Rendering;
using TrafficSim.UnityAdapters;
using UnityEngine;

namespace TrafficSim.Tests
{
    public sealed class RenderingLifetimeTests
    {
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
