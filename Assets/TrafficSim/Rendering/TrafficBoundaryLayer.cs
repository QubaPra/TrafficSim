using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;
using UnityEngine;
using EntityId=TrafficSim.Core.EntityId;

namespace TrafficSim.Rendering
{
    internal sealed class TrafficBoundaryLayer : IDisposable
    {
        private readonly Transform parent;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly Material material;private readonly Dictionary<EntityId,View> views=new Dictionary<EntityId,View>();private MapDocument source;
        public TrafficBoundaryLayer(Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material){this.parent=parent;this.camera=camera;this.frame=frame;this.picker=picker;this.material=material;}
        public void Set(MapDocument map)
        {
            if(ReferenceEquals(source,map))return;source=map;var live=new HashSet<EntityId>();var issues=new List<NetworkIssue>();foreach(var g in TrafficBoundaries.Analyze(map,issues))
            {live.Add(g.Boundary.Id);if(views.TryGetValue(g.Boundary.Id,out var old)&&ReferenceEquals(old.Geometry.Boundary,g.Boundary)&&ReferenceEquals(old.Geometry.Road,g.Road)&&old.Geometry.Valid==g.Valid)continue;old?.Dispose();views[g.Boundary.Id]=new View(g,parent,camera,frame,picker,material);}
            foreach(var id in views.Keys.Where(id=>!live.Contains(id)).ToArray()){views[id].Dispose();views.Remove(id);}
        }
        public void Update(bool selectable,EntityId? active,bool level,double height){foreach(var v in views.Values)v.Update(selectable,active==v.Geometry.Boundary.Id,level,height);}
        public void Rebase(){foreach(var v in views.Values)v.Rebase();}
        public void Dispose(){foreach(var v in views.Values)v.Dispose();views.Clear();}
        private static void Release(UnityEngine.Object o){if(!o)return;if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
        private sealed class View : IDisposable
        {
            public readonly BoundaryGeometry Geometry;private readonly GameObject root,board;private readonly Mesh mesh;private readonly MeshRenderer renderer;private readonly LineRenderer connector,outline;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private WorldPoint point;private float scale=-1;private bool selectable,visible,disposed,hasPoint;
            public View(BoundaryGeometry geometry,Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material)
            {
                Geometry=geometry;this.camera=camera;this.frame=frame;this.picker=picker;root=new GameObject("Traffic boundary");root.transform.SetParent(parent,false);board=new GameObject("Spawn and destination marker");board.transform.SetParent(root.transform,false);mesh=Icon();board.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=board.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var line=new GameObject("Boundary anchor");line.transform.SetParent(root.transform,false);connector=line.AddComponent<LineRenderer>();connector.sharedMaterial=material;connector.useWorldSpace=true;connector.positionCount=2;connector.widthMultiplier=0.1f;
                var edge=new GameObject("Boundary selection");edge.transform.SetParent(board.transform,false);outline=edge.AddComponent<LineRenderer>();outline.sharedMaterial=material;outline.useWorldSpace=false;outline.loop=true;outline.positionCount=4;outline.SetPositions(new[]{new Vector3(-1.04f,-0.78f,-0.04f),new Vector3(1.04f,-0.78f,-0.04f),new Vector3(1.04f,0.78f,-0.04f),new Vector3(-1.04f,0.78f,-0.04f)});outline.widthMultiplier=0.06f;Rebase();
            }
            private Mesh Icon()
            {
                var vertices=new List<Vector3>();var colors=new List<Color>();var triangles=new List<int>();
                void Rect(float x,float y,float w,float h,Color color,float z){int n=vertices.Count;vertices.AddRange(new[]{new Vector3(x-w/2,y-h/2,z),new Vector3(x-w/2,y+h/2,z),new Vector3(x+w/2,y-h/2,z),new Vector3(x+w/2,y+h/2,z)});colors.AddRange(Enumerable.Repeat(color,4));triangles.AddRange(new[]{n,n+1,n+2,n+2,n+1,n+3});}
                var red=new Color(1,0.15f,0.08f);var disabled=new Color(0.24f,0.28f,0.3f);Rect(0,0,2,1.5f,Geometry.Valid?new Color(0.5f,0.6f,0.65f):red,0);Rect(0,0,1.86f,1.36f,new Color(0.025f,0.055f,0.065f),-0.01f);var b=Geometry.Boundary;var source=b.SourceWeight>0?(Geometry.Valid?new Color(0.12f,1,0.4f):red):disabled;var target=b.DestinationWeight>0?(Geometry.Valid?new Color(0.12f,0.7f,1):red):disabled;Rect(-0.45f,0,0.56f,0.14f,source,-0.025f);Rect(-0.45f,0,0.14f,0.56f,source,-0.025f);Rect(0.45f,0,0.56f,0.14f,target,-0.025f);var mesh=new Mesh{name="Traffic boundary + source / - destination"};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.SetNormals(Enumerable.Repeat(Vector3.back,vertices.Count).ToList());mesh.uv=Enumerable.Repeat(Vector2.one,vertices.Count).ToArray();mesh.RecalculateBounds();return mesh;
            }
            private MaterialPropertyBlock Block(Color color){var b=new MaterialPropertyBlock();b.SetFloat("_Unlit",1);b.SetFloat("_Marking",0);b.SetFloat("_LevelAnchorEnabled",1);b.SetFloat("_LevelAnchorY",(float)(Geometry.Frame.Point.Y-frame.Origin.Y));b.SetColor("_BaseColor",color);return b;}
            private void Place(){board.transform.position=frame.ToLocal(new WorldPoint(point.X,point.Y+1,point.Z));connector.SetPositions(new[]{frame.ToLocal(Geometry.Frame.Point)+Vector3.up*0.15f,frame.ToLocal(point)+Vector3.up*0.15f});}
            public void Rebase(){if(!root)return;if(hasPoint)Place();renderer.SetPropertyBlock(Block(Color.white));connector.SetPropertyBlock(Block(Geometry.Valid?new Color(0.55f,0.7f,0.75f):new Color(1,0.15f,0.08f)));outline.SetPropertyBlock(Block(new Color(1,0.8f,0.12f)));scale=-1;}
            public void Update(bool canSelect,bool selected,bool level,double height)
            {
                if(!root)return;selectable=canSelect;visible=!level||Math.Abs(Geometry.Frame.Point.Y-height)<=1.5;root.SetActive(visible);if(!visible)return;outline.enabled=selected;board.transform.rotation=camera.transform.rotation;float size=Mathf.Max(1,10*(2*camera.orthographicSize/Math.Max(1,camera.pixelHeight)));board.transform.localScale=Vector3.one*size;
                if(Math.Abs(scale-size)<1e-5)return;scale=size;var outward=Geometry.Frame.Tangent*(Geometry.Boundary.End==RoadEnd.End?1:-1);point=(outward*Math.Max(4,3*size)).AddTo(Geometry.Frame.Point);hasPoint=true;Place();picker.Register(Geometry.Boundary.Id,Geometry.Road.Id,null,PickKind.Boundary,TrafficSim.Geometry.Bounds3.Around(point,size*1.4+2),Raycast);
            }
            private WorldPoint? Raycast(Ray ray){if(!visible||!selectable||!board)return null;var plane=new Plane(camera.transform.forward,board.transform.position);if(!plane.Raycast(ray,out float d))return null;var p=board.transform.InverseTransformPoint(ray.GetPoint(d));return Math.Abs(p.x)<=1.05&&Math.Abs(p.y)<=0.8?point:(WorldPoint?)null;}
            public void Dispose(){if(disposed)return;disposed=true;picker.Remove(Geometry.Boundary.Id);Release(mesh);Release(root);}
        }
    }
}
