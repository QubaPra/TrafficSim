using System;
using TrafficSim.Core;
using TrafficSim.UnityAdapters;
using UnityEngine;

namespace TrafficSim.App
{
    /// <summary>One clipped quad; grid density and origin phase stay independent of snapping.</summary>
    public sealed class MapGridView : IDisposable
    {
        private readonly GameObject root;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly MeshRenderer renderer;
        private readonly Vector3[] vertices = new Vector3[4];
        public MapGridView(Transform parent, Material template)
        {
            root = new GameObject("Map grid"); root.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Viewport grid" }; mesh.MarkDynamic();
            var filter = root.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
            renderer = root.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
            material = new Material(template); renderer.sharedMaterial = material;
            mesh.vertices = vertices; mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        }
        public static double ChooseSpacing(double metresPerPixel)
        {
            double desired = Math.Max(1e-6, metresPerPixel * 35);
            double power = Math.Pow(10, Math.Floor(Math.Log10(desired)));
            double ratio = desired / power;
            return power * (ratio <= 1 ? 1 : ratio <= 2 ? 2 : ratio <= 5 ? 5 : 10);
        }
        public void Draw(Camera camera, WorldFrame frame, MapArea area, double height, double spacing, bool gridVisible, WorldPoint? pointer, WorldPoint? selection)
        {
            double minX = double.PositiveInfinity, maxX = double.NegativeInfinity, minZ = minX, maxZ = maxX;
            var plane = new Plane(Vector3.up, new Vector3(0, (float)(height - frame.Origin.Y), 0));
            for (int i = 0; i < 4; i++)
            {
                var ray = camera.ViewportPointToRay(new Vector3(i & 1, (i >> 1) & 1, 0));
                if (!plane.Raycast(ray, out float distance)) continue;
                var p = frame.ToDocument(ray.GetPoint(distance));
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X); minZ = Math.Min(minZ, p.Z); maxZ = Math.Max(maxZ, p.Z);
            }
            minX = Math.Max(minX, area.MinX); maxX = Math.Min(maxX, area.MaxX);
            minZ = Math.Max(minZ, area.MinZ); maxZ = Math.Min(maxZ, area.MaxZ);
            renderer.enabled = minX < maxX && minZ < maxZ;
            if (!renderer.enabled) return;
            vertices[0] = frame.ToLocal(new WorldPoint(minX, height + 0.025, minZ));
            vertices[1] = frame.ToLocal(new WorldPoint(maxX, height + 0.025, minZ));
            vertices[2] = frame.ToLocal(new WorldPoint(maxX, height + 0.025, maxZ));
            vertices[3] = frame.ToLocal(new WorldPoint(minX, height + 0.025, maxZ));
            mesh.vertices = vertices; mesh.RecalculateBounds();
            material.SetFloat("_Spacing", (float)spacing);
            material.SetVector("_GridOffset", new Vector4((float)(frame.Origin.X % (spacing * 10)), (float)(frame.Origin.Z % (spacing * 10)), 0, 0));
            material.SetFloat("_ShowGrid", gridVisible ? 1 : 0);
            material.SetFloat("_MetresPerPixel", 2 * camera.orthographicSize / Math.Max(1, camera.pixelHeight));
            var min = frame.ToLocal(new WorldPoint(area.MinX, height, area.MinZ)); var max = frame.ToLocal(new WorldPoint(area.MaxX, height, area.MaxZ));
            material.SetVector("_Area", new Vector4(min.x, min.z, max.x, max.z));
            var cursor = pointer.HasValue ? frame.ToLocal(pointer.Value) : Vector3.zero;
            var selected = selection.HasValue ? frame.ToLocal(selection.Value) : Vector3.zero;
            material.SetVector("_Cursor", new Vector4(cursor.x, cursor.z, pointer.HasValue ? 1 : 0, 0));
            material.SetVector("_Selection", new Vector4(selected.x, selected.z, selection.HasValue ? 1 : 0, 0));
        }
        public void Dispose()
        {
            UnityEngine.Object.Destroy(root); UnityEngine.Object.Destroy(mesh); UnityEngine.Object.Destroy(material);
        }
    }
}
