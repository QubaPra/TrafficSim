using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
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
            {live.Add(g.Boundary.Id);if(views.TryGetValue(g.Boundary.Id,out var old)&&ReferenceEquals(old.Geometry.Boundary,g.Boundary)&&ReferenceEquals(old.Geometry.Road,g.Road)&&old.Geometry.Valid==g.Valid&&old.Geometry.Sources.SequenceEqual(g.Sources)&&old.Geometry.Destinations.SequenceEqual(g.Destinations))continue;old?.Dispose();views[g.Boundary.Id]=new View(g,parent,camera,frame,picker,material);}
            foreach(var id in views.Keys.Where(id=>!live.Contains(id)).ToArray()){views[id].Dispose();views.Remove(id);}
        }
        public void Update(bool selectable,EntityId? active,bool level,double height){foreach(var v in views.Values)v.Update(selectable,active==v.Geometry.Boundary.Id,level,height);}
        public void Rebase(){foreach(var v in views.Values)v.Rebase();}
        public void Dispose(){foreach(var v in views.Values)v.Dispose();views.Clear();}
        private static void Release(UnityEngine.Object o){if(!o)return;if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
        private sealed class View : IDisposable
        {
            public readonly BoundaryGeometry Geometry;
            private readonly GameObject root;
            private readonly Mesh mesh;
            private readonly MeshRenderer renderer;
            private readonly List<(WorldPoint point,float radius,LineRenderer outline)> markers=new List<(WorldPoint,float,LineRenderer)>();
            private readonly WorldFrame frame;
            private readonly WorldPicker picker;
            private bool selectable,visible,disposed;
            public View(BoundaryGeometry geometry,Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material)
            {
                Geometry=geometry;this.frame=frame;this.picker=picker;
                root=new GameObject("Spawn and destination marker");root.transform.SetParent(parent,false);
                var vertices=new List<Vector3>();var colors=new List<Color>();var triangles=new List<int>();
                var source=geometry.Sources.Select(p=>p.LaneId).ToHashSet();var target=geometry.Destinations.Select(p=>p.LaneId).ToHashSet();
                var lanes=geometry.Road.Lanes.Where(l=>source.Contains(l.Id)||target.Contains(l.Id)).ToArray();
                // Invalid saved caps remain visible/selectable even after every lane has been connected.
                if(lanes.Length==0)lanes=geometry.Road.Lanes.Where(l=>l.IsTrafficLane&&l.WidthAt(geometry.Boundary.End==RoadEnd.Start?0:geometry.Frame.Axis.Length,geometry.Frame.Axis.Length)>=.1).ToArray();
                if(lanes.Length==0)lanes=geometry.Road.Lanes.Take(1).ToArray();
                void Triangle(Vector3 a,Vector3 b,Vector3 c,Color color)
                {
                    int n=vertices.Count;vertices.AddRange(new[]{a,b,c});colors.AddRange(Enumerable.Repeat(color,3));
                    if(Vector3.Cross(b-a,c-a).y>0)triangles.AddRange(new[]{n,n+1,n+2});else triangles.AddRange(new[]{n,n+2,n+1});
                }
                foreach(var lane in lanes)
                {
                    var port=geometry.Frame.Section.Widths[geometry.Frame.Index(lane.Id)]>=.1&&lane.IsTrafficLane?geometry.Frame.Port(lane.Id):geometry.Frame.Point;var delta=Vector3d.Between(geometry.Frame.Point,port);var centre=new Vector3((float)delta.X,(float)delta.Y+.12f,(float)delta.Z);
                    int laneIndex=geometry.Frame.Index(lane.Id);float radius=(float)Math.Max(.2,Math.Min(.9,geometry.Frame.Section.Widths[laneIndex]*.28));
                    var right=geometry.Frame.Right;var tangent=geometry.Frame.Tangent;
                    Vector3 At(float x,float z,float lift=0)=>centre+new Vector3((float)(right.X*x+tangent.X*z),lift,(float)(right.Z*x+tangent.Z*z));
                    void Disc(float r,Color color,float lift)
                    {for(int i=0;i<32;i++){float a=i*Mathf.PI/16,b=(i+1)*Mathf.PI/16;Triangle(At(0,0,lift),At(Mathf.Cos(a)*r,Mathf.Sin(a)*r,lift),At(Mathf.Cos(b)*r,Mathf.Sin(b)*r,lift),color);}}
                    void Rect(float x,float z,float w,float h,Color color)
                    {var a=At(x-w/2,z-h/2,.012f);var b=At(x-w/2,z+h/2,.012f);var c=At(x+w/2,z+h/2,.012f);var d=At(x+w/2,z-h/2,.012f);Triangle(a,b,c,color);Triangle(a,c,d,color);}
                    bool plus=(lane.Direction==LaneDirection.AlongAlignment)==(geometry.Boundary.End==RoadEnd.Start);
                    double weight=plus?geometry.Boundary.SourceWeight:geometry.Boundary.DestinationWeight;
                    var color=!geometry.Valid?new Color(1,.18f,.1f):weight==0?new Color(.4f,.45f,.48f):plus?new Color(.12f,1,.4f):new Color(.12f,.7f,1);
                    Disc(radius,geometry.Valid?new Color(.65f,.72f,.75f):new Color(1,.18f,.1f),0);Disc(radius*.88f,new Color(.025f,.055f,.065f),.005f);
                    Rect(0,0,radius*1.05f,radius*.22f,color);if(plus)Rect(0,0,radius*.22f,radius*1.05f,color);
                    var edge=new GameObject("Shared boundary selection");edge.transform.SetParent(root.transform,false);var outline=edge.AddComponent<LineRenderer>();outline.sharedMaterial=material;outline.useWorldSpace=false;outline.loop=true;outline.widthMultiplier=.05f;outline.positionCount=32;outline.SetPositions(Enumerable.Range(0,32).Select(i=>At(Mathf.Cos(i*Mathf.PI/16)*radius*1.08f,Mathf.Sin(i*Mathf.PI/16)*radius*1.08f,.02f)).ToArray());outline.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;outline.enabled=false;
                    markers.Add((new WorldPoint(port.X,port.Y+.12,port.Z),radius,outline));
                }
                mesh=new Mesh{name="One boundary with per-lane + / - circles"};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.SetNormals(Enumerable.Repeat(Vector3.up,vertices.Count).ToList());mesh.uv=Enumerable.Repeat(Vector2.one,vertices.Count).ToArray();mesh.RecalculateBounds();root.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                Rebase();Register();
            }
            private MaterialPropertyBlock Block(Color color)
            {var b=new MaterialPropertyBlock();b.SetFloat("_Unlit",1);b.SetFloat("_Marking",0);b.SetFloat("_LevelAnchorEnabled",1);b.SetFloat("_LevelAnchorY",(float)(Geometry.Frame.Point.Y-frame.Origin.Y));b.SetColor("_BaseColor",color);return b;}
            private void Register()
            {
                var points=markers.Select(m=>m.point).DefaultIfEmpty(Geometry.Frame.Point).ToArray();
                var bounds=new TrafficSim.Geometry.Bounds3(new WorldPoint(points.Min(p=>p.X)-1.2,points.Min(p=>p.Y)-.2,points.Min(p=>p.Z)-1.2),new WorldPoint(points.Max(p=>p.X)+1.2,points.Max(p=>p.Y)+.2,points.Max(p=>p.Z)+1.2));
                picker.Register(Geometry.Boundary.Id,Geometry.Road.Id,null,PickKind.Boundary,bounds,Raycast);
            }
            public void Rebase(){if(!root)return;root.transform.position=frame.ToLocal(Geometry.Frame.Point);renderer.SetPropertyBlock(Block(Color.white));foreach(var m in markers)m.outline.SetPropertyBlock(Block(new Color(1,.8f,.12f)));}
            public void Update(bool canSelect,bool selected,bool level,double height)
            {if(!root)return;selectable=canSelect;visible=!level||Math.Abs(Geometry.Frame.Point.Y-height)<=1.5;root.SetActive(visible);foreach(var m in markers)m.outline.enabled=selected;}
            private WorldPoint? Raycast(Ray ray)
            {
                if(!visible||!selectable||!root)return null;float best=float.PositiveInfinity;WorldPoint? result=null;
                foreach(var m in markers){var centre=frame.ToLocal(m.point);var plane=new Plane(Vector3.up,centre);if(plane.Raycast(ray,out float d)&&d<best&&(ray.GetPoint(d)-centre).sqrMagnitude<=m.radius*m.radius){best=d;result=m.point;}}
                return result;
            }
            public void Dispose(){if(disposed)return;disposed=true;picker.Remove(Geometry.Boundary.Id);Release(mesh);Release(root);}
        }
    }
}
