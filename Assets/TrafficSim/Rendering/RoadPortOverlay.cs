using System;
using System.Collections.Generic;
using TrafficSim.Core;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;
using UnityEngine;
using EntityId = TrafficSim.Core.EntityId;

namespace TrafficSim.Rendering
{
    /// <summary>One disposable mesh for direct lane sockets and local connection warnings.</summary>
    internal sealed class RoadPortOverlay : IDisposable
    {
        private readonly GameObject root;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly Camera camera;
        private readonly WorldFrame frame;
        private RoadPorts ports;
        private Vector3 previousPosition,previousOrigin;
        private Quaternion previousRotation;
        private float previousSize,previousAspect;
        private bool previousBuilding,dirty=true;
        public RoadPortOverlay(Transform parent,Camera camera,WorldFrame frame,Material template)
        {
            this.camera=camera;this.frame=frame;
            root=new GameObject("Lane sockets and connection warnings");root.transform.SetParent(parent,false);
            mesh=new Mesh{name="Lane socket overlay",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.MarkDynamic();
            material=new Material(template);material.SetColor("_BaseColor",Color.white);
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        public void Set(RoadPorts value){ports=value;dirty=true;}
        public void Draw(bool building,ISet<EntityId> selection)
        {
            var origin=frame.ToLocal(new WorldPoint(0,0,0));
            if(!dirty&&previousBuilding==building&&previousPosition==camera.transform.position&&previousRotation==camera.transform.rotation&&previousSize==camera.orthographicSize&&previousAspect==camera.aspect&&previousOrigin==origin)return;
            previousBuilding=building;previousPosition=camera.transform.position;previousRotation=camera.transform.rotation;previousSize=camera.orthographicSize;previousAspect=camera.aspect;previousOrigin=origin;dirty=false;
            var vertices=new List<Vector3>();var colors=new List<Color>();var triangles=new List<int>();
            double metres=2*camera.orthographicSize/Math.Max(1,camera.pixelHeight);
            if(ports!=null)foreach(var port in ports.Ports)
            {
                if(port.IsJunctionPort||port.IsInternal)continue;
                if(!building&&port.State==PortState.Connected&&!selection.Contains(port.Endpoint.RoadId))continue;
                var centre=frame.ToLocal(port.Point)+Vector3.up*0.22f;
                var screen=camera.WorldToViewportPoint(centre);if(screen.z<=0||screen.x<0||screen.x>1||screen.y<0||screen.y>1)continue;
                var color=port.State==PortState.Connected?new Color(0.35f,0.9f,0.72f):port.State==PortState.Open?new Color(1,0.7f,0.25f):new Color(1,0.24f,0.2f);
                float radius=(float)(metres*(building||selection.Contains(port.Endpoint.RoadId)?5:port.State==PortState.Open?2.5:4));
                // Hollow rings leave lane markings legible. Bound the overlay at extreme zoom-outs.
                if(vertices.Count>=196608)break;
                for(int i=0;i<12;i++)
                {
                    float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;int start=vertices.Count;
                    Vector3 At(float angle,float scale)=>centre+(camera.transform.right*Mathf.Cos(angle)+camera.transform.up*Mathf.Sin(angle))*radius*scale;
                    vertices.Add(At(a,1));vertices.Add(At(a,0.65f));vertices.Add(At(b,0.65f));vertices.Add(At(b,1));
                    for(int j=0;j<4;j++)colors.Add(color);
                    triangles.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
                }
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
        }
        public void Dispose()
        {
            void Release(UnityEngine.Object value){if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
            Release(root);Release(mesh);Release(material);
        }
    }
}
