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
    internal sealed class JunctionTrafficLayer : IDisposable
    {
        private readonly Transform parent;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly Material material;private readonly Font font;
        private Mesh roundaboutMesh;private readonly Dictionary<JunctionPriority,Mesh> meshes=new Dictionary<JunctionPriority,Mesh>();private readonly List<Mark> marks=new List<Mark>();private MapDocument source;private readonly Dictionary<EntityId,CompiledJunctionControl> targets=new Dictionary<EntityId,CompiledJunctionControl>();
        public JunctionTrafficLayer(Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material){this.parent=parent;this.camera=camera;this.frame=frame;this.picker=picker;this.material=material;font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");}
        public CompiledJunctionControl Picked(EntityId target)=>targets.TryGetValue(target,out var data)?data:null;
        public void Set(MapDocument map,IReadOnlyDictionary<EntityId,RoadGeometry> geometry)
        {
            if(ReferenceEquals(source,map))return;source=map;var previous=marks.ToDictionary(m=>m.Data.Rule?.Id??m.Data.Approach,m=>m.Target);foreach(var m in marks)m.Dispose();marks.Clear();targets.Clear();var circles=map.Entities.Values.OfType<Junction>().Where(j=>j.Roundabout!=null).Select(j=>j.Id).ToHashSet();var controls=JunctionTraffic.Resolve(map,geometry:geometry).Where(c=>circles.Contains(c.Junction)||c.Rule!=null&&c.Priority!=JunctionPriority.Unspecified&&c.Priority!=JunctionPriority.RightHand).ToArray();
            foreach(var group in controls.GroupBy(c=>c.Rule?.Id??c.Approach))
            {
                var data=group.First();if(!meshes.TryGetValue(data.Priority,out var mesh)){mesh=Board(data.Priority);meshes.Add(data.Priority,mesh);}var mark=new Mark(data,group.ToArray(),map,parent,camera,frame,picker,material,mesh,font,previous.TryGetValue(group.Key,out var target)?target:EntityId.New(),circles.Contains(data.Junction)?roundaboutMesh??(roundaboutMesh=RoundaboutBoard()):null);marks.Add(mark);targets.Add(mark.Target,data);
            }
        }
        public void Update(bool selectable,bool level,double height){foreach(var m in marks)m.Update(selectable,level,height);}
        public void Rebase(){foreach(var m in marks)m.Rebase();}
        public void Dispose(){foreach(var m in marks)m.Dispose();foreach(var mesh in meshes.Values)Release(mesh);marks.Clear();targets.Clear();meshes.Clear();Release(roundaboutMesh);roundaboutMesh=null;}
        private static void Release(UnityEngine.Object obj){if(!obj)return;if(Application.isPlaying)UnityEngine.Object.Destroy(obj);else UnityEngine.Object.DestroyImmediate(obj);}
        private static Mesh Board(JunctionPriority kind)
        {
            int n=kind==JunctionPriority.Stop?8:kind==JunctionPriority.Yield?3:4;float angle=kind==JunctionPriority.Stop?22.5f:kind==JunctionPriority.Yield?-90:0;
            var vertices=new List<Vector3>();var colors=new List<Color>();var triangles=new List<int>();
            void Shape(float size,Color color,float z)
            {int first=vertices.Count;vertices.Add(new Vector3(0,0,z));colors.Add(color);for(int i=0;i<n;i++){float a=(angle+i*360f/n)*Mathf.Deg2Rad;vertices.Add(new Vector3(size*Mathf.Cos(a),size*Mathf.Sin(a),z));colors.Add(color);}for(int i=0;i<n;i++)triangles.AddRange(new[]{first,first+(i+1)%n+1,first+i+1});}
            Shape(0.72f,Color.black,0);Shape(0.69f,kind==JunctionPriority.Priority?Color.white:kind==JunctionPriority.Yield?Color.red:Color.white,-0.002f);Shape(kind==JunctionPriority.Stop?0.62f:0.53f,kind==JunctionPriority.Priority?new Color(1,0.8f,0.05f):kind==JunctionPriority.Stop?new Color(0.85f,0.02f,0.02f):new Color(1,0.68f,0.02f),-0.004f);
            var mesh=new Mesh{name="Priority sign"};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetNormals(Enumerable.Repeat(Vector3.back,vertices.Count).ToList());mesh.uv=Enumerable.Repeat(Vector2.one,vertices.Count).ToArray();mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
        }
        private static Mesh RoundaboutBoard()
        {
            var vertices=new List<Vector3>();var colors=new List<Color>();var triangles=new List<int>();
            void Triangle(Vector3 a,Vector3 b,Vector3 c,Color color){int n=vertices.Count;vertices.AddRange(new[]{a,b,c});colors.AddRange(new[]{color,color,color});if(Vector3.Cross(b-a,c-a).z>0)triangles.AddRange(new[]{n,n+2,n+1});else triangles.AddRange(new[]{n,n+1,n+2});}
            for(int i=0;i<64;i++){float a=i*Mathf.PI*2/64,b=(i+1)*Mathf.PI*2/64;Triangle(Vector3.zero,new Vector3(Mathf.Cos(a)*0.65f,Mathf.Sin(a)*0.65f),new Vector3(Mathf.Cos(b)*0.65f,Mathf.Sin(b)*0.65f),new Color(0.02f,0.22f,0.8f));}
            for(int k=0;k<3;k++)
            {
                for(int i=0;i<12;i++){float a=(k*120+10+i*6)*Mathf.Deg2Rad,b=(k*120+16+i*6)*Mathf.Deg2Rad;Vector3 P(float t,float r)=>new Vector3(Mathf.Cos(t)*r,Mathf.Sin(t)*r,-0.01f);Triangle(P(a,0.34f),P(a,0.42f),P(b,0.34f),Color.white);Triangle(P(b,0.34f),P(a,0.42f),P(b,0.42f),Color.white);}
                float end=(k*120+82)*Mathf.Deg2Rad;var p=new Vector3(Mathf.Cos(end)*0.38f,Mathf.Sin(end)*0.38f,-0.01f);var t=new Vector3(-Mathf.Sin(end),Mathf.Cos(end),0);var n=new Vector3(Mathf.Cos(end),Mathf.Sin(end),0);Triangle(p+t*0.14f,p-t*0.08f+n*0.13f,p-t*0.08f-n*0.13f,Color.white);
            }
            var mesh=new Mesh{name="C-12 roundabout"};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetNormals(Enumerable.Repeat(Vector3.back,vertices.Count).ToList());mesh.uv=Enumerable.Repeat(Vector2.one,vertices.Count).ToArray();mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
        }
        private sealed class Mark : IDisposable
        {
            public readonly EntityId Target;public readonly CompiledJunctionControl Data;private readonly GameObject root,board;private readonly GameObject roundaboutBoard;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly WorldPoint anchor;private readonly List<(GameObject root,WorldPoint anchor,Mesh mesh)> lines=new List<(GameObject,WorldPoint,Mesh)>();private bool disposed;private readonly TextMesh text;private bool selectable,visible;private float radius=-1;
            public Mark(CompiledJunctionControl data,CompiledJunctionControl[] lanes,MapDocument map,Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material,Mesh mesh,Font font,EntityId target,Mesh roundabout)
            {
                Target=target;Data=data;this.camera=camera;this.frame=frame;this.picker=picker;anchor=data.Rule?.Lane.HasValue==true?data.Point:data.SignPoint;root=new GameObject("Priority "+data.Priority);root.transform.SetParent(parent,false);board=new GameObject("Board");board.transform.SetParent(root.transform,false);board.transform.localPosition=Vector3.up*2.2f;board.AddComponent<MeshFilter>().sharedMesh=mesh;var render=board.AddComponent<MeshRenderer>();render.sharedMaterial=material;render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var block=new MaterialPropertyBlock();block.SetFloat("_Unlit",1);block.SetFloat("_Marking",0);block.SetFloat("_LevelAnchorEnabled",1);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));render.SetPropertyBlock(block);
                if(roundabout)
                {
                    bool main=data.Priority==JunctionPriority.Stop||data.Priority==JunctionPriority.Yield||data.Priority==JunctionPriority.Priority;
                    if(!main)board.GetComponent<MeshRenderer>().enabled=false;
                    var circle=new GameObject("C-12 roundabout");roundaboutBoard=circle;circle.transform.SetParent(board.transform,false);circle.transform.localPosition=main?new Vector3(0,-1.5f,0):Vector3.zero;circle.AddComponent<MeshFilter>().sharedMesh=roundabout;var r=circle.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.SetPropertyBlock(block);
                }
                if(data.Priority==JunctionPriority.Stop){var label=new GameObject("STOP");label.transform.SetParent(board.transform,false);label.transform.localPosition=new Vector3(0,0,-0.02f);text=label.AddComponent<TextMesh>();text.font=font;text.fontSize=64;text.fontStyle=FontStyle.Bold;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.color=Color.white;text.text="STOP";text.characterSize=0.12f;label.GetComponent<MeshRenderer>().sharedMaterial=font.material;}
                foreach(var lane in lanes.Where(c=>c.HasLine&&!map.Entities.Values.OfType<SignalHead>().Any(h=>h.Kind==SignalKind.Vehicle&&h.Target==c.Approach)))
                {
                    var go=new GameObject(lane.Priority==JunctionPriority.Stop?"P-12 stop line":"P-13 yield triangles");go.transform.SetParent(parent,false);var points=new List<Vector3>();var tris=new List<int>();var centre=lane.Point;var road=(Road)map.Entities[lane.StopRoad];var axis=AlignmentTable.Build(road.Alignment,road.Elevation);var t=axis.AxisDerivative(axis.ParameterAtStation(lane.StopStation));var direction=new Vector3d(t.X,0,t.Z).Normalized*(road.Lanes.Single(l=>l.Id==lane.StopLane).Direction==LaneDirection.AlongAlignment?1:-1);
                    Vector3 P(WorldPoint p)=>new Vector3((float)(p.X-centre.X),(float)(p.Y-centre.Y+0.065),(float)(p.Z-centre.Z));
                    if(lane.Priority==JunctionPriority.Stop){points.AddRange(new[]{P((direction*-0.18).AddTo(lane.Left)),P((direction*-0.18).AddTo(lane.Right)),P((direction*0.18).AddTo(lane.Left)),P((direction*0.18).AddTo(lane.Right))});tris.AddRange(new[]{0,2,1,1,2,3});}
                    else{double width=Vector3d.Between(lane.Left,lane.Right).HorizontalLength;int count=Math.Max(1,(int)(width/0.65));for(int i=0;i<count;i++){double a=(i+0.15)/count,b=(i+0.85)/count;int first=points.Count;points.AddRange(new[]{P(CurveMath.Lerp(lane.Left,lane.Right,a)),P(CurveMath.Lerp(lane.Left,lane.Right,b)),P((direction*-0.5).AddTo(CurveMath.Lerp(lane.Left,lane.Right,(a+b)/2)))});tris.AddRange(new[]{first,first+2,first+1});}}
                    for(int i=0;i<tris.Count;i+=3)if(Vector3.Cross(points[tris[i+1]]-points[tris[i]],points[tris[i+2]]-points[tris[i]]).y<0){int v=tris[i+1];tris[i+1]=tris[i+2];tris[i+2]=v;}
                    var m=new Mesh{name="Approach stop marking"};m.SetVertices(points);m.SetTriangles(tris,0);m.SetNormals(Enumerable.Repeat(Vector3.up,points.Count).ToList());m.uv=Enumerable.Repeat(Vector2.one,points.Count).ToArray();m.colors=Enumerable.Repeat(Color.white,points.Count).ToArray();m.RecalculateBounds();go.AddComponent<MeshFilter>().sharedMesh=m;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;lines.Add((go,centre,m));
                }
                Rebase();
            }
            public void Rebase(){if(!root)return;root.transform.position=frame.ToLocal(anchor);foreach(var line in lines)line.root.transform.position=frame.ToLocal(line.anchor);var r=board.GetComponent<MeshRenderer>();var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));r.SetPropertyBlock(block);foreach(var child in board.GetComponentsInChildren<MeshRenderer>()){child.GetPropertyBlock(block);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));child.SetPropertyBlock(block);}radius=-1;}
            public void Update(bool canSelect,bool level,double height)
            {
                if(!root)return;selectable=canSelect;visible=!level||Math.Abs(anchor.Y-height)<=1.5;root.SetActive(visible);foreach(var l in lines)l.root.SetActive(visible);if(!visible)return;board.transform.rotation=camera.transform.rotation;float scale=Mathf.Max(1,12*(2*camera.orthographicSize/Math.Max(1,camera.pixelHeight))/0.72f);board.transform.localScale=Vector3.one*scale;
                if(text){var size=text.GetComponent<MeshRenderer>().localBounds.size;if(size.x>0&&text.transform.localScale.x==1)text.transform.localScale=Vector3.one*Mathf.Min(1.05f/size.x,0.38f/Mathf.Max(0.01f,size.y));}
                if(Math.Abs(radius-scale*0.72)<1e-5)return;radius=scale*0.72f;picker.Register(Target,Data.Junction,Data.Lane,PickKind.Sign,Bounds3.Around(anchor,radius+3+(roundaboutBoard?scale*1.5f:0)),Raycast);
            }
            private WorldPoint? Raycast(Ray ray){if(!selectable||!visible)return null;bool Hit(Vector3 centre){var plane=new Plane(camera.transform.forward,centre);return plane.Raycast(ray,out float d)&&(ray.GetPoint(d)-centre).sqrMagnitude<=radius*radius;}return Hit(board.transform.position)||roundaboutBoard&&Hit(roundaboutBoard.transform.position)?anchor:(WorldPoint?)null;}
            public void Dispose(){if(disposed)return;disposed=true;picker.Remove(Target);foreach(var l in lines){Release(l.mesh);Release(l.root);}lines.Clear();Release(root);}
        }
    }
}
