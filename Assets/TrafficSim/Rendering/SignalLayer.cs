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
    internal sealed class SignalLayer : IDisposable
    {
        private readonly Transform parent;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly Material material;private readonly Dictionary<(SignalKind,SignalAspect,bool,bool),Mesh> meshes=new Dictionary<(SignalKind,SignalAspect,bool,bool),Mesh>();private readonly Dictionary<EntityId,View> views=new Dictionary<EntityId,View>();private MapDocument source;
        public SignalLayer(Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material){this.parent=parent;this.camera=camera;this.frame=frame;this.picker=picker;this.material=material;}
        public void Set(MapDocument map,IReadOnlyList<CrossingGeometry> crossingGeometry)
        {
            if(ReferenceEquals(map,source))return;source=map;var live=new HashSet<EntityId>();
            var issues=new List<NetworkIssue>();foreach(var data in TrafficSignals.Resolve(map,crossingGeometry,issues:issues)){live.Add(data.Head.Id);if(views.TryGetValue(data.Head.Id,out var old)&&old.Matches(data))continue;old?.Dispose();var key=(data.Head.Kind,data.Aspect,data.Head.RightArrowPresent,data.Head.RightArrowOn);if(!meshes.TryGetValue(key,out var mesh))meshes[key]=mesh=Board(key.Item1,key.Item2,key.Item3,key.Item4);views[data.Head.Id]=new View(data,parent,camera,frame,picker,material,mesh);}
            foreach(var id in views.Keys.Where(id=>!live.Contains(id)).ToArray()){views[id].Dispose();views.Remove(id);}
        }
        public void Update(bool selectable,ISet<EntityId> selected,bool level,double height){foreach(var v in views.Values)v.Update(selectable,selected.Contains(v.Data.Head.Id),level,height);}
        public void Rebase(){foreach(var v in views.Values)v.Rebase();}
        public void Dispose(){foreach(var v in views.Values)v.Dispose();views.Clear();foreach(var m in meshes.Values)Release(m);meshes.Clear();}
        private static void Release(UnityEngine.Object o){if(!o)return;if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
        private static Mesh Board(SignalKind kind,SignalAspect aspect,bool arrowPresent,bool arrowOn)
        {
            var vertices=new List<Vector3>();var colors=new List<Color>();var indices=new List<int>();
            void Tri(Vector2 a,Vector2 b,Vector2 c,Color color,float z){int i=vertices.Count;vertices.AddRange(new[]{new Vector3(a.x,a.y,z),new Vector3(b.x,b.y,z),new Vector3(c.x,c.y,z)});colors.AddRange(new[]{color,color,color});if((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x)>0)indices.AddRange(new[]{i,i+2,i+1});else indices.AddRange(new[]{i,i+1,i+2});}
            float h=kind==SignalKind.Vehicle?1.15f:0.8f;var dark=new Color(0.035f,0.045f,0.05f);Tri(new Vector2(-0.48f,-h),new Vector2(0.48f,-h),new Vector2(-0.48f,h),dark,0);Tri(new Vector2(-0.48f,h),new Vector2(0.48f,-h),new Vector2(0.48f,h),dark,0);
            void Disc(Vector2 centre,float radius,Color color,float z){for(int n=0;n<24;n++){float a=n*Mathf.PI*2/24,b=(n+1)*Mathf.PI*2/24;Tri(centre,centre+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,centre+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,color,z);}}
            void Line(Vector2 a,Vector2 b,float width,Color color){var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*width/2;Tri(a-n,a+n,b-n,color,-0.025f);Tri(a+n,b+n,b-n,color,-0.025f);}
            var red=new Color(1,0.035f,0.015f);var amber=new Color(1,0.65f,0.01f);var green=new Color(0.03f,1,0.19f);var off=new Color(0.11f,0.14f,0.13f);
            int count=kind==SignalKind.Vehicle?3:2;for(int i=0;i<count;i++)
            {
                float y=kind==SignalKind.Vehicle?0.72f-i*0.72f:0.38f-i*0.76f;bool lit=i==0?(aspect==SignalAspect.Red||aspect==SignalAspect.RedYellow):i==count-1?aspect==SignalAspect.Green:aspect==SignalAspect.Yellow||aspect==SignalAspect.RedYellow;var color=lit?(i==0?red:i==count-1?green:amber):off;
                if(kind==SignalKind.Vehicle)Disc(new Vector2(0,y),0.29f,color,-0.01f);
                else
                {
                    Disc(new Vector2(0,y),0.31f,new Color(0.055f,0.065f,0.065f),-0.01f);var o=new Vector2(0,y);Disc(o+new Vector2(0,0.16f),0.055f,color,-0.025f);Line(o+new Vector2(0,0.08f),o+new Vector2(0,-0.07f),0.07f,color);
                    if(i==0){Line(o+new Vector2(-0.06f,0.05f),o+new Vector2(-0.09f,-0.1f),0.04f,color);Line(o+new Vector2(0.06f,0.05f),o+new Vector2(0.09f,-0.1f),0.04f,color);Line(o+new Vector2(-0.025f,-0.06f),o+new Vector2(-0.035f,-0.23f),0.045f,color);Line(o+new Vector2(0.025f,-0.06f),o+new Vector2(0.035f,-0.23f),0.045f,color);}
                    else{Line(o+new Vector2(0,0.04f),o+new Vector2(-0.13f,-0.04f),0.04f,color);Line(o+new Vector2(0,0.04f),o+new Vector2(0.13f,-0.04f),0.04f,color);Line(o+new Vector2(0,-0.06f),o+new Vector2(-0.10f,-0.22f),0.05f,color);Line(o+new Vector2(0,-0.06f),o+new Vector2(0.10f,-0.22f),0.05f,color);}
                }
            }
            if(arrowPresent && kind==SignalKind.Vehicle)
            {
                var centre=new Vector2(.83f,-.72f);Tri(centre+new Vector2(-.32f,-.32f),centre+new Vector2(-.32f,.32f),centre+new Vector2(.32f,-.32f),dark,0);Tri(centre+new Vector2(-.32f,.32f),centre+new Vector2(.32f,.32f),centre+new Vector2(.32f,-.32f),dark,0);
                var color=arrowOn?green:off;Line(centre+new Vector2(-.2f,0),centre+new Vector2(.2f,0),.07f,color);Line(centre+new Vector2(.04f,.14f),centre+new Vector2(.2f,0),.07f,color);Line(centre+new Vector2(.04f,-.14f),centre+new Vector2(.2f,0),.07f,color);
            }
            var mesh=new Mesh{name=$"Signal {kind} {aspect}"};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.SetNormals(Enumerable.Repeat(Vector3.back,vertices.Count).ToList());mesh.uv=Enumerable.Repeat(Vector2.one,vertices.Count).ToArray();mesh.RecalculateBounds();return mesh;
        }
        private sealed class View : IDisposable
        {
            public readonly CompiledSignal Data;private readonly GameObject root;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly List<(GameObject board,MeshRenderer renderer,LineRenderer outline,WorldPoint point)> boards=new List<(GameObject,MeshRenderer,LineRenderer,WorldPoint)>();private readonly List<(GameObject root,Mesh mesh,WorldPoint point)> stops=new List<(GameObject,Mesh,WorldPoint)>();private readonly List<(LineRenderer line,WorldPoint point)> poles=new List<(LineRenderer,WorldPoint)>();private bool selectable,level,disposed;private double height;private float scale=-1;
            public View(CompiledSignal data,Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material,Mesh mesh)
            {
                Data=data;this.camera=camera;this.frame=frame;this.picker=picker;root=new GameObject("Traffic signal");root.transform.SetParent(parent,false);
                foreach(var point in data.Boards)
                {
                    var board=new GameObject("Signal head");board.transform.SetParent(root.transform,false);board.AddComponent<MeshFilter>().sharedMesh=mesh;var r=board.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    var border=new GameObject("Signal selection");border.transform.SetParent(board.transform,false);var line=border.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=false;line.loop=true;line.widthMultiplier=0.055f;float h=data.Head.Kind==SignalKind.Vehicle?1.18f:0.83f;line.positionCount=4;line.SetPositions(new[]{new Vector3(-0.51f,-h,-0.04f),new Vector3(0.51f,-h,-0.04f),new Vector3(0.51f,h,-0.04f),new Vector3(-0.51f,h,-0.04f)});boards.Add((board,r,line,point));var post=new GameObject("Signal post");post.transform.SetParent(root.transform,false);var pole=post.AddComponent<LineRenderer>();pole.sharedMaterial=material;pole.useWorldSpace=true;pole.positionCount=2;pole.widthMultiplier=.07f;pole.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;poles.Add((pole,point));
                }
                foreach(var stop in data.Stops)
                {
                    var go=new GameObject("P-14 signal stop rectangles");go.transform.SetParent(root.transform,false);
                    var left=frame.ToLocal(stop.Left);var right=frame.ToLocal(stop.Right);var across=(right-left).normalized;var along=new Vector3(-across.z,0,across.x).normalized;
                    float width=Vector3.Distance(left,right);int count=Math.Max(1,(int)Math.Floor((width+.5f)/1f));float blockWidth=Math.Min(.5f,width);float start=(width-(count*blockWidth+(count-1)*.5f))/2;
                    var vertices=new List<Vector3>();var triangles=new List<int>();var origin=frame.ToLocal(stop.Point);
                    // Reproduce the separate transverse rectangles in the source P-14 artwork, without its demonstration road/background.
                    for(int i=0;i<count;i++)
                    {
                        var a=left+across*(start+i*(blockWidth+.5f))-origin+Vector3.up*.09f;var b=a+across*blockWidth;int n=vertices.Count;
                        vertices.AddRange(new[]{a-along*.125f,a+along*.125f,b+along*.125f,b-along*.125f});
                        if(Vector3.Cross(vertices[n+1]-vertices[n],vertices[n+2]-vertices[n]).y>0)triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});else triangles.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
                    }
                    var marking=new Mesh{name="P-14 discontinuous stop marking"};marking.SetVertices(vertices);marking.SetTriangles(triangles,0);marking.SetNormals(Enumerable.Repeat(Vector3.up,vertices.Count).ToList());marking.SetColors(Enumerable.Repeat(Color.white,vertices.Count).ToList());marking.uv=Enumerable.Repeat(Vector2.one,vertices.Count).ToArray();marking.RecalculateBounds();go.AddComponent<MeshFilter>().sharedMesh=marking;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;stops.Add((go,marking,stop.Point));
                }
                Rebase();
            }
            public bool Matches(CompiledSignal next)=>ReferenceEquals(Data.Head,next.Head)&&Data.Aspect==next.Aspect&&Data.Owner==next.Owner&&Data.Boards.SequenceEqual(next.Boards)&&Data.Stops.Select(s=>(s.Left,s.Right)).SequenceEqual(next.Stops.Select(s=>(s.Left,s.Right)));
            private MaterialPropertyBlock Block(WorldPoint point,Color color){var b=new MaterialPropertyBlock();b.SetFloat("_Unlit",1);b.SetFloat("_Marking",0);b.SetFloat("_LevelAnchorEnabled",1);b.SetFloat("_LevelAnchorY",(float)(point.Y-frame.Origin.Y));b.SetColor("_BaseColor",color);return b;}
            public void Rebase()
            {
                if(!root)return;foreach(var b in boards){b.board.transform.position=frame.ToLocal(new WorldPoint(b.point.X,b.point.Y+2.7,b.point.Z));b.renderer.SetPropertyBlock(Block(b.point,Color.white));b.outline.SetPropertyBlock(Block(b.point,new Color(0.1f,1,0.8f)));}
                foreach(var s in stops){s.root.transform.position=frame.ToLocal(s.point);s.root.GetComponent<MeshRenderer>().SetPropertyBlock(Block(s.point,Color.white));}foreach(var p in poles){var ground=frame.ToLocal(p.point);p.line.SetPositions(new[]{ground,ground+Vector3.up*2.7f});p.line.SetPropertyBlock(Block(p.point,new Color(.55f,.58f,.6f)));}scale=-1;
            }
            public void Update(bool canSelect,bool selected,bool byLevel,double atHeight)
            {
                if(!root)return;selectable=canSelect;level=byLevel;height=atHeight;float size=1f;
                foreach(var b in boards){b.board.SetActive(!level||Math.Abs(b.point.Y-height)<=1.5);b.board.transform.rotation=camera.transform.rotation;b.board.transform.localScale=Vector3.one*size;b.outline.enabled=selected;}
                foreach(var s in stops)s.root.SetActive(!level||Math.Abs(s.point.Y-height)<=1.5);foreach(var p in poles)p.line.enabled=!level||Math.Abs(p.point.Y-height)<=1.5;
                if(Math.Abs(scale-size)<1e-5)return;scale=size;double r=size*1.3+3;var points=Data.Boards;var bounds=new Bounds3(new WorldPoint(points.Min(p=>p.X)-r,points.Min(p=>p.Y)-r,points.Min(p=>p.Z)-r),new WorldPoint(points.Max(p=>p.X)+r,points.Max(p=>p.Y)+r,points.Max(p=>p.Z)+r));picker.Register(Data.Head.Id,Data.Owner,null,PickKind.Signal,bounds,Raycast);
            }
            private WorldPoint? Raycast(Ray ray)
            {
                if(!selectable||!root)return null;float best=float.PositiveInfinity;WorldPoint? hit=null;foreach(var b in boards){if(!b.board.activeSelf)continue;var plane=new Plane(camera.transform.forward,b.board.transform.position);if(!plane.Raycast(ray,out float d)||d>=best)continue;var p=b.board.transform.InverseTransformPoint(ray.GetPoint(d));if(Math.Abs(p.x)>0.5||Math.Abs(p.y)>(Data.Head.Kind==SignalKind.Vehicle?1.18f:0.83f))continue;best=d;hit=b.point;}return hit;
            }
            public void Dispose(){if(disposed)return;disposed=true;picker.Remove(Data.Head.Id);foreach(var s in stops)Release(s.mesh);stops.Clear();Release(root);}
        }
    }
}
