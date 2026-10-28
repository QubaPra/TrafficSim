using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using UnityEngine;

namespace TrafficSim.Rendering
{
    /// <summary>Profile-sized deck and provisional piers; support-envelope engineering follows in E9.3.</summary>
    internal sealed class RoadStructureView : IDisposable
    {
        private readonly GameObject root;
        private readonly Mesh mesh;
        public RoadStructureView(Road road, RoadGeometry geometry, WorldPoint anchor, Transform parent, Material material,IGroundSurface ground=null)
        {
            ground=ground??FlatGroundSurface.Default;
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var triangles = new List<int>();
            var samples = geometry.Axis.Samples;
            for (int i = 1; i < samples.Count; i++)
            {
                if (Math.Max(samples[i - 1].Point.Y-ground.HeightAt(samples[i-1].Point.X,samples[i-1].Point.Z), samples[i].Point.Y-ground.HeightAt(samples[i].Point.X,samples[i].Point.Z)) < road.Physical.DeckThickness+0.2) continue;
                var left0 = geometry.Vertices[(i - 1) * 2].Position; var right0 = geometry.Vertices[(i - 1) * 2 + 1].Position;
                var left1 = geometry.Vertices[i * 2].Position; var right1 = geometry.Vertices[i * 2 + 1].Position;
                var direction = Vector3d.Between(left0, right0).Normalized;
                var lowerL0 = Bottom(left0); var lowerR0 = Bottom(right0); var lowerL1 = Bottom(left1); var lowerR1 = Bottom(right1);
                Quad(Lift(left0), lowerL0, lowerL1, Lift(left1), new Vector3((float)-direction.X, 0, (float)-direction.Z));
                Quad(Lift(right1), lowerR1, lowerR0, Lift(right0), new Vector3((float)direction.X, 0, (float)direction.Z));
                Quad(lowerL0, lowerR0, lowerR1, lowerL1, Vector3.down);
            }
            for (double station = 12; station < geometry.Axis.Length; station += 24)
            {
                double parameter = geometry.Axis.ParameterAtStation(station); var point = geometry.Axis.PointAt(parameter);
                if (point.Y-ground.HeightAt(point.X,point.Z) < Math.Max(2,road.Physical.DeckThickness+0.35)) continue;
                var tangent = geometry.Axis.AxisDerivative(parameter); var along = new Vector3d(tangent.X, 0, tangent.Z).Normalized;
                var right = new Vector3d(along.Z, 0, -along.X);
                var section=RoadCrossSection.At(road,station,geometry.Axis.Length); double width=section.Width;
                point=(right*((section.Boundaries[0]+section.Boundaries[section.Boundaries.Length-1])/2)).AddTo(point);
                double top = point.Y - road.Physical.DeckThickness;
                Box(point, right, along, width * 0.48, 0.8, top - 0.35, top);
                foreach (double sign in new[] { -1.0, 1.0 })
                {
                    var centre = (right * (sign * width * 0.28)).AddTo(point);
                    double bottom=ground.HeightAt(centre.X,centre.Z);if(top-0.35>bottom)Box(centre, right, along, Math.Min(0.45, width * 0.08), 0.45, bottom, top - 0.35);
                }
            }
            if (vertices.Count == 0) return;
            root = new GameObject("Raised road deck and piers"); root.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Road elevation structure", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0);
            mesh.colors = Enumerable.Repeat(Color.white, vertices.Count).ToArray(); mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; renderer.receiveShadows = true;

            WorldPoint Lift(WorldPoint p) => new WorldPoint(p.X, p.Y + 0.04, p.Z);
            WorldPoint Bottom(WorldPoint p) => new WorldPoint(p.X, Math.Max(ground.HeightAt(p.X,p.Z), p.Y - road.Physical.DeckThickness), p.Z);
            Vector3 Local(WorldPoint p) => new Vector3((float)(p.X - anchor.X), (float)(p.Y - anchor.Y), (float)(p.Z - anchor.Z));
            void Quad(WorldPoint a, WorldPoint b, WorldPoint c, WorldPoint d, Vector3 outward)
            {
                int start = vertices.Count;
                var points = new[] { Local(a), Local(b), Local(c), Local(d) };
                var normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]);
                if (normal.sqrMagnitude < 1e-10f) return;
                bool reverse = Vector3.Dot(normal, outward) < 0; normal = normal.normalized * (reverse ? -1 : 1);
                vertices.AddRange(points); for (int j = 0; j < 4; j++) normals.Add(normal);
                triangles.AddRange(reverse ? new[] { start, start + 2, start + 1, start, start + 3, start + 2 } : new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            void Box(WorldPoint centre, Vector3d right, Vector3d along, double halfWidth, double halfLength, double bottom, double top)
            {
                if (top <= bottom) return;
                var a = (right * -halfWidth + along * -halfLength).AddTo(centre); var b = (right * halfWidth + along * -halfLength).AddTo(centre);
                var c = (right * halfWidth + along * halfLength).AddTo(centre); var d = (right * -halfWidth + along * halfLength).AddTo(centre);
                WorldPoint At(WorldPoint p, double y) => new WorldPoint(p.X, y, p.Z);
                var l0 = At(a,bottom); var l1 = At(b,bottom); var l2 = At(c,bottom); var l3 = At(d,bottom);
                var u0 = At(a,top); var u1 = At(b,top); var u2 = At(c,top); var u3 = At(d,top);
                var side = new Vector3((float)right.X, 0, (float)right.Z); var forward = new Vector3((float)along.X,0,(float)along.Z);
                Quad(l0,l1,u1,u0,-forward); Quad(l1,l2,u2,u1,side); Quad(l2,l3,u3,u2,forward); Quad(l3,l0,u0,u3,-side);
                Quad(u0,u1,u2,u3,Vector3.up); Quad(l3,l2,l1,l0,Vector3.down);
            }
        }
        public void Dispose()
        {
            Release(root); Release(mesh);
        }
        private static void Release(UnityEngine.Object owned)
        { if (!owned) return; if (Application.isPlaying) UnityEngine.Object.Destroy(owned); else UnityEngine.Object.DestroyImmediate(owned); }
    }
}
