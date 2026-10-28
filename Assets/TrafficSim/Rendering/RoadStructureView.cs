using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using UnityEngine;

namespace TrafficSim.Rendering
{
    /// <summary>Derived deck skins and automatically planned support solids.</summary>
    internal sealed class RoadStructureView : IDisposable
    {
        private readonly GameObject root;
        private readonly Mesh mesh;
        public RoadStructureView(Road road, RoadGeometry geometry, WorldPoint anchor, Transform parent, Material material,IGroundSurface ground=null,IEnumerable<SupportSolid> supports=null)
            :this(road,geometry,null,road.Physical.DeckThickness,anchor,parent,material,ground,supports){}
        public RoadStructureView(JunctionGeometry geometry,RoadPhysicalProfile physical,WorldPoint anchor,Transform parent,Material material,IEnumerable<SupportSolid> supports)
            :this(null,null,geometry,physical.DeckThickness,anchor,parent,material,null,supports){}
        private RoadStructureView(Road road,RoadGeometry geometry,JunctionGeometry node,double thickness,WorldPoint anchor,Transform parent,Material material,IGroundSurface ground,IEnumerable<SupportSolid> supports)
        {
            ground=ground??FlatGroundSurface.Default;
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var triangles = new List<int>();
            var samples = geometry?.Axis.Samples;
            for (int i = 1; samples!=null && i < samples.Count; i++)
            {
                if (Math.Max(samples[i - 1].Point.Y-ground.HeightAt(samples[i-1].Point.X,samples[i-1].Point.Z), samples[i].Point.Y-ground.HeightAt(samples[i].Point.X,samples[i].Point.Z)) < thickness+0.2) continue;
                var left0 = geometry.Vertices[(i - 1) * 2].Position; var right0 = geometry.Vertices[(i - 1) * 2 + 1].Position;
                var left1 = geometry.Vertices[i * 2].Position; var right1 = geometry.Vertices[i * 2 + 1].Position;
                var direction = Vector3d.Between(left0, right0).Normalized;
                var lowerL0 = Bottom(left0); var lowerR0 = Bottom(right0); var lowerL1 = Bottom(left1); var lowerR1 = Bottom(right1);
                Quad(Lift(left0), lowerL0, lowerL1, Lift(left1), new Vector3((float)-direction.X, 0, (float)-direction.Z));
                Quad(Lift(right1), lowerR1, lowerR0, Lift(right0), new Vector3((float)direction.X, 0, (float)direction.Z));
                Quad(lowerL0, lowerR0, lowerR1, lowerL1, Vector3.down);
            }
            if(node!=null&&anchor.Y-ground.HeightAt(anchor.X,anchor.Z)>thickness+0.2)
            {
                var edges=new Dictionary<(int,int),(int a,int b,int count)>();
                for(int i=0;i<node.Triangles.Count;i+=3)
                {
                    int a=node.Triangles[i],b=node.Triangles[i+1],c=node.Triangles[i+2];int first=vertices.Count;
                    vertices.AddRange(new[]{Local(Bottom(node.Vertices[a])),Local(Bottom(node.Vertices[c])),Local(Bottom(node.Vertices[b]))});normals.AddRange(new[]{Vector3.down,Vector3.down,Vector3.down});triangles.AddRange(new[]{first,first+1,first+2});
                    foreach(var e in new[]{(a,b),(b,c),(c,a)}){var key=(Math.Min(e.Item1,e.Item2),Math.Max(e.Item1,e.Item2));edges[key]=edges.TryGetValue(key,out var old)?(old.a,old.b,old.count+1):(e.Item1,e.Item2,1);}
                }
                foreach(var edge in edges.Values.Where(e=>e.count==1)){var a=node.Vertices[edge.a];var b=node.Vertices[edge.b];Quad(Lift(a),Bottom(a),Bottom(b),Lift(b),new Vector3((float)(b.Z-a.Z),0,(float)(a.X-b.X)));}
            }
            foreach(var solid in supports??Array.Empty<SupportSolid>())Box(solid.Centre,solid.Right,solid.Along,solid.HalfWidth,solid.HalfLength,solid.Bottom,solid.Top);
            if (vertices.Count == 0) return;
            root = new GameObject("Raised road deck and piers"); root.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Road elevation structure", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0);
            mesh.colors = Enumerable.Repeat(Color.white, vertices.Count).ToArray(); mesh.RecalculateBounds();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; renderer.receiveShadows = true;

            WorldPoint Lift(WorldPoint p) => new WorldPoint(p.X, p.Y + 0.04, p.Z);
            WorldPoint Bottom(WorldPoint p) => new WorldPoint(p.X, Math.Max(ground.HeightAt(p.X,p.Z), p.Y - thickness), p.Z);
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
        public void Place(Vector3 position){if(root)root.transform.position=position;}
        public void Visible(bool visible){if(root)root.SetActive(visible);}
        public void Dispose()
        {
            Release(root); Release(mesh);
        }
        private static void Release(UnityEngine.Object owned)
        { if (!owned) return; if (Application.isPlaying) UnityEngine.Object.Destroy(owned); else UnityEngine.Object.DestroyImmediate(owned); }
    }
}
