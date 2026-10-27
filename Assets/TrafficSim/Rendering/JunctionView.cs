using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;
using UnityEngine;

namespace TrafficSim.Rendering
{
    internal sealed class JunctionView : IDisposable
    {
        public readonly TJunction Junction;
        public readonly JunctionGeometry Geometry;
        private readonly GameObject root;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly WorldFrame frame;
        private readonly WorldPicker picker;
        private readonly bool registered;
        private readonly List<LineRenderer> paths=new List<LineRenderer>();
        private readonly Vector3[] positions;
        private readonly int[] triangles;
        public JunctionView(TJunction junction,JunctionGeometry geometry,Transform parent,WorldFrame frame,WorldPicker picker,Material asphalt,Material marking,Material guide,bool registered)
        {
            Junction=junction;Geometry=geometry;this.frame=frame;this.picker=picker;this.registered=registered;
            root=new GameObject(registered?"Skrzyżowanie T":"T preview");root.transform.SetParent(parent,false);
            Vector3 Local(WorldPoint p)=>new Vector3((float)(p.X-junction.Centre.X),(float)(p.Y-junction.Centre.Y+0.04),(float)(p.Z-junction.Centre.Z));
            var vertices=geometry.Outline.Select(Local).ToList();var uv=vertices.Select(_=>Vector2.one).ToList();var border=new List<int>();
            foreach(int index in geometry.BorderEdges)
            {
                var a=vertices[index]+Vector3.up*0.015f;var b=vertices[(index+1)%geometry.Outline.Count]+Vector3.up*0.015f;var side=Vector3.Cross((b-a).normalized,Vector3.up)*0.055f;int first=vertices.Count;
                vertices.AddRange(new[]{a-side,b-side,a+side,b+side});uv.AddRange(Enumerable.Repeat(Vector2.one,4));border.AddRange(new[]{first,first+2,first+1,first+2,first+3,first+1});
            }
            positions=vertices.ToArray();triangles=geometry.Triangles.ToArray();
            mesh=new Mesh{name="T junction surface",vertices=positions,normals=Enumerable.Repeat(Vector3.up,positions.Length).ToArray(),uv=uv.ToArray(),colors=Enumerable.Repeat(Color.white,positions.Length).ToArray()};
            mesh.subMeshCount=2;mesh.SetTriangles(triangles,0);mesh.SetTriangles(border,1);mesh.RecalculateBounds();root.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterials=new[]{asphalt,marking};renderer.shadowCastingMode=registered?UnityEngine.Rendering.ShadowCastingMode.On:UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=true;
            foreach(var movement in junction.Movements.Where(m=>m.Enabled))
            {
                var axis=geometry.Paths[movement.Id];
                void Line(string name,Vector3[] points)
                {
                    var go=new GameObject(name);go.transform.SetParent(root.transform,false);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=guide;line.useWorldSpace=false;
                    line.positionCount=points.Length;line.SetPositions(points);line.widthMultiplier=0.13f;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",new Color(0.35f,0.9f,1));line.SetPropertyBlock(block);paths.Add(line);
                }
                Line("Tor pasa",axis.Samples.Select(s=>Local(s.Point)+Vector3.up*0.08f).ToArray());
                double parameter=axis.ParameterAtStation(axis.Length*0.55);var p=Local(axis.PointAt(parameter))+Vector3.up*0.09f;var t=axis.AxisDerivative(parameter).Normalized;
                var forward=new Vector3((float)t.X,0,(float)t.Z);var right=Vector3.Cross(Vector3.up,forward);
                Line("Kierunek ruchu",new[]{p-forward*1.3f-right*0.65f,p,p-forward*1.3f+right*0.65f});
            }
            Rebase();SetPaths(false);if(registered)picker.Register(junction.Id,junction.Id,null,PickKind.Junction,geometry.Bounds,Raycast);
        }
        public void Rebase(){if(root)root.transform.position=frame.ToLocal(Junction.Centre);}
        public void SetPaths(bool visible){foreach(var path in paths)if(path)path.enabled=visible;}
        public void Tint(Color color,bool preview=false)
        {if(!renderer)return;var block=new MaterialPropertyBlock();block.SetColor(preview?"_BaseColor":"_Tint",color);renderer.SetPropertyBlock(block);}
        public void Visible(bool visible){if(root)root.SetActive(visible);}
        private WorldPoint? Raycast(Ray ray)
        {
            if(!root)return null;var plane=new Plane(Vector3.up,root.transform.position+Vector3.up*0.04f);if(!plane.Raycast(ray,out float d))return null;
            var point=frame.ToDocument(ray.GetPoint(d));var shape=Geometry.Outline.Select(p=>new Point2d(p.X-Junction.Centre.X,p.Z-Junction.Centre.Z)).ToArray();
            return LassoGeometry.Contains(shape,new Point2d(point.X-Junction.Centre.X,point.Z-Junction.Centre.Z))?point:(WorldPoint?)null;
        }
        public void Dispose()
        {
            if(registered)picker.Remove(Junction.Id);
            void Release(UnityEngine.Object item){if(!item)return;if(Application.isPlaying)UnityEngine.Object.Destroy(item);else UnityEngine.Object.DestroyImmediate(item);}
            Release(root);Release(mesh);
        }
    }
}
