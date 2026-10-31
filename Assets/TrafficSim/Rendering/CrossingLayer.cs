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
    internal sealed class CrossingLayer : IDisposable
    {
        private readonly Transform parent;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly Material asphalt,marking;private readonly Mesh signMesh;private readonly Dictionary<EntityId,View> views=new Dictionary<EntityId,View>();private readonly Dictionary<EntityId,PedestrianCrossing> targets=new Dictionary<EntityId,PedestrianCrossing>();private MapDocument source;
        public CrossingLayer(Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material asphalt,Material marking){this.parent=parent;this.camera=camera;this.frame=frame;this.picker=picker;this.asphalt=asphalt;this.marking=marking;signMesh=D6();}
        public IReadOnlyList<CrossingGeometry> GeometryData { get; private set; }=Array.Empty<CrossingGeometry>();
        public PedestrianCrossing Picked(EntityId target)=>targets.TryGetValue(target,out var c)?c:null;
        public void Set(MapDocument map,IReadOnlyDictionary<EntityId,RoadGeometry> geometry)
        {
            if(ReferenceEquals(source,map))return;source=map;var live=new HashSet<EntityId>();var issues=new List<NetworkIssue>();
            GeometryData=PedestrianCrossings.Analyze(map,issues,prepared:geometry);foreach(var g in GeometryData)
            {
                var c=g.Crossing;live.Add(c.Id);if(views.TryGetValue(c.Id,out var old)&&ReferenceEquals(old.Geometry.Crossing,c)&&ReferenceEquals(old.Geometry.Road,g.Road))continue;var ids=old?.SignIds;old?.Dispose();views[c.Id]=new View(g,parent,camera,frame,picker,asphalt,marking,signMesh,ids);
            }
            foreach(var id in views.Keys.Where(id=>!live.Contains(id)).ToArray()){views[id].Dispose();views.Remove(id);}targets.Clear();foreach(var view in views.Values){targets[view.Geometry.Crossing.Id]=view.Geometry.Crossing;foreach(var id in view.SignIds)targets[id]=view.Geometry.Crossing;}
        }
        public void Update(bool selectable,EntityId? selected,ISet<EntityId> selectedRoads,bool level,double height){foreach(var v in views.Values)v.Update(selectable,selected==v.Geometry.Crossing.Id,selectedRoads.Contains(v.Geometry.Road.Id),level,height);}
        public void Rebase(){foreach(var v in views.Values)v.Rebase();}
        public void Dispose(){foreach(var v in views.Values)v.Dispose();views.Clear();targets.Clear();Release(signMesh);}
        private static void Release(UnityEngine.Object obj){if(!obj)return;if(Application.isPlaying)UnityEngine.Object.Destroy(obj);else UnityEngine.Object.DestroyImmediate(obj);}
        private static Mesh D6()=>new Mesh{name="D-6 source SVG",vertices=new[]{new Vector3(-.65f,-.65f,0),new Vector3(-.65f,.65f,0),new Vector3(.65f,.65f,0),new Vector3(.65f,-.65f,0)},uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},normals=Enumerable.Repeat(Vector3.back,4).ToArray(),triangles=new[]{0,1,2,0,2,3}};
        private sealed class View : IDisposable
        {
            public readonly CrossingGeometry Geometry;public readonly EntityId[] SignIds;private readonly GameObject root;private readonly Mesh mesh;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly WorldPoint anchor;private readonly List<(GameObject board,WorldPoint point,EntityId target)> signs=new List<(GameObject,WorldPoint,EntityId)>();private readonly MeshRenderer renderer;private readonly LineRenderer outline;private readonly WorldPoint[] pickPoints;private bool visible,selectable,disposed;private float radius=-1;
            private readonly List<(LineRenderer line,WorldPoint point)> poles=new List<(LineRenderer,WorldPoint)>();
            public View(CrossingGeometry g,Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material asphalt,Material marking,Mesh boardMesh,EntityId[] oldIds)
            {
                Geometry=g;this.camera=camera;this.frame=frame;this.picker=picker;anchor=g.Axis.PointAt(g.Axis.ParameterAtStation(g.Crossing.Station));root=new GameObject("Pedestrian crossing");root.transform.SetParent(parent,false);var vertices=new List<Vector3>();var colors=new List<Color>();var surface=new List<int>();var zebra=new List<int>();var refuge=new List<int>();var picks=new List<WorldPoint>();
                Vector3 Local(WorldPoint p,float lift)=>new Vector3((float)(p.X-anchor.X),(float)(p.Y-anchor.Y)+lift,(float)(p.Z-anchor.Z));
                void Quad(WorldPoint a,WorldPoint b,WorldPoint c,WorldPoint d,List<int> target,float lift,Color color){int first=vertices.Count;vertices.AddRange(new[]{Local(a,lift),Local(b,lift),Local(c,lift),Local(d,lift)});colors.AddRange(Enumerable.Repeat(color,4));var t=new[]{first,first+2,first+1,first+1,first+2,first+3};for(int i=0;i<t.Length;i+=3)if(Vector3.Cross(vertices[t[i+1]]-vertices[t[i]],vertices[t[i+2]]-vertices[t[i]]).y<0){int x=t[i+1];t[i+1]=t[i+2];t[i+2]=x;}target.AddRange(t);}
                var ss=g.Stations;var section=RoadCrossSection.At(g.Road,g.Crossing.Station,g.Axis.Length);
                foreach(var lane in g.Lanes)
                {
                    int index=g.Road.Lanes.ToList().FindIndex(l=>l.Id==lane.Id);double a=section.Boundaries[index],b=section.Boundaries[index+1];
                    for(int i=1;i<ss.Count;i++)Quad(g.Point(ss[i-1],index,0),g.Point(ss[i-1],index,1),g.Point(ss[i],index,0),g.Point(ss[i],index,1),surface,0.066f,Color.white);
                    for(double x=Math.Floor(a);x<b;x+=1){double l=Math.Max(a,x),r=Math.Min(b,x+0.5);if(r-l<0.02)continue;double lf=(l-a)/(b-a),rf=(r-a)/(b-a);for(int i=1;i<ss.Count;i++)Quad(g.Point(ss[i-1],index,lf),g.Point(ss[i-1],index,rf),g.Point(ss[i],index,lf),g.Point(ss[i],index,rf),zebra,0.076f,Color.white);}
                }
                if(g.Refuge.Count>0)
                {var contour=g.Refuge.Select(p=>new Point2d(p.X-anchor.X,p.Z-anchor.Z)).ToArray();var shape=PolygonBackend.Triangulate(new[]{contour});int first=vertices.Count;vertices.AddRange(shape.Vertices.Select(p=>new Vector3((float)p.X,(float)(g.Axis.PointAt(g.Axis.NearestParameter(new WorldPoint(anchor.X+p.X,anchor.Y,anchor.Z+p.Y))).Y-anchor.Y)+0.069f,(float)p.Y)));colors.AddRange(Enumerable.Repeat(new Color(0.65f,0.68f,0.65f),shape.Vertices.Count));refuge.AddRange(shape.Triangles.Select(i=>first+i));}
                for(int i=1;i<ss.Count;i++){var a=g.Point(ss[i-1],0,0);var b=g.Point(ss[i-1],g.Road.Lanes.Count-1,1);var c=g.Point(ss[i],0,0);var d=g.Point(ss[i],g.Road.Lanes.Count-1,1);picks.AddRange(new[]{a,c,b,b,c,d});}pickPoints=picks.ToArray();
                mesh=new Mesh{name="P-10 zebra and refuge",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetNormals(Enumerable.Repeat(Vector3.up,vertices.Count).ToList());mesh.uv=Enumerable.Repeat(Vector2.one,vertices.Count).ToArray();mesh.subMeshCount=3;mesh.SetTriangles(surface,0);mesh.SetTriangles(zebra,1);mesh.SetTriangles(refuge,2);mesh.RecalculateBounds();root.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterials=new[]{asphalt,marking,marking};renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var lineObject=new GameObject("Crossing selection");lineObject.transform.SetParent(root.transform,false);outline=lineObject.AddComponent<LineRenderer>();outline.sharedMaterial=marking;outline.useWorldSpace=false;outline.positionCount=g.Outline.Count+1;outline.SetPositions(g.Outline.Append(g.Outline[0]).Select(p=>Local(p,0.11f)).ToArray());outline.widthMultiplier=0.1f;var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",new Color(0.15f,0.9f,0.4f));block.SetFloat("_Marking",0);block.SetFloat("_Unlit",1);outline.SetPropertyBlock(block);
                var directions=g.Lanes.Select(l=>l.Direction).Distinct().ToArray();SignIds=directions.Select((d,i)=>oldIds!=null&&i<oldIds.Length?oldIds[i]:EntityId.New()).ToArray();
                for(int i=0;i<directions.Length;i++){bool along=directions[i]==LaneDirection.AlongAlignment;double station=g.Crossing.Station+(along?-1:1)*(g.Crossing.Width/2+0.6);var point=along?g.Point(station,g.Road.Lanes.Count-1,1):g.Point(station,0,0);var tangent=g.Axis.AxisDerivative(g.Axis.ParameterAtStation(station));var right=new Vector3d(tangent.Z,0,-tangent.X).Normalized;point=(right*(along?1.1:-1.1)).AddTo(point);var board=new GameObject("D-6 crossing sign");board.transform.SetParent(root.transform,false);board.AddComponent<MeshFilter>().sharedMesh=boardMesh;var r=board.AddComponent<MeshRenderer>();r.sharedMaterial=Resources.Load<Material>("TrafficSigns/D-6");r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;signs.Add((board,point,SignIds[i]));var post=new GameObject("D-6 post");post.transform.SetParent(root.transform,false);var pole=post.AddComponent<LineRenderer>();pole.sharedMaterial=marking;pole.useWorldSpace=true;pole.positionCount=2;pole.widthMultiplier=.07f;pole.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;poles.Add((pole,point));}
                Rebase();picker.Register(g.Crossing.Id,g.Road.Id,null,PickKind.Crossing,new Bounds3(new WorldPoint(g.Bounds.Min.X,g.Bounds.Min.Y-0.1,g.Bounds.Min.Z),new WorldPoint(g.Bounds.Max.X,g.Bounds.Max.Y+0.2,g.Bounds.Max.Z)),Raycast);
            }
            public void Rebase(){if(!root)return;root.transform.position=frame.ToLocal(anchor);foreach(var p in poles){var ground=frame.ToLocal(p.point);p.line.SetPositions(new[]{ground,ground+Vector3.up*2.2f});var color=new MaterialPropertyBlock();color.SetColor("_BaseColor",new Color(.55f,.58f,.6f));color.SetFloat("_Unlit",1);color.SetFloat("_LevelAnchorEnabled",1);color.SetFloat("_LevelAnchorY",(float)(p.point.Y-frame.Origin.Y));p.line.SetPropertyBlock(color);}foreach(var s in signs){s.board.transform.position=frame.ToLocal(new WorldPoint(s.point.X,s.point.Y+2.2,s.point.Z));var block=new MaterialPropertyBlock();block.SetFloat("_Unlit",1);block.SetFloat("_Marking",0);block.SetFloat("_LevelAnchorEnabled",1);block.SetFloat("_LevelAnchorY",(float)(s.point.Y-frame.Origin.Y));s.board.GetComponent<MeshRenderer>().SetPropertyBlock(block);}radius=-1;}
            public void Update(bool select,bool selected,bool roadSelected,bool level,double height)
            {
                if(!root)return;selectable=select;visible=!level||Math.Abs(anchor.Y-height)<=1.5;root.SetActive(visible);if(!visible)return;outline.enabled=selected;var block=new MaterialPropertyBlock();block.SetColor("_Tint",roadSelected?new Color(1,1.55f,1.9f):Color.white);renderer.SetPropertyBlock(block);float r=0.65f;
                foreach(var s in signs){s.board.transform.rotation=camera.transform.rotation;s.board.transform.localScale=Vector3.one*(r/0.65f);if(Math.Abs(radius-r)>1e-5){var item=s;picker.Register(s.target,Geometry.Road.Id,null,PickKind.Crossing,Bounds3.Around(s.point,r+3),ray=>SignHit(ray,item.board,item.point,r));}}radius=r;
            }
            private WorldPoint? SignHit(Ray ray,GameObject board,WorldPoint point,float r){if(!visible||!selectable||!board)return null;var centre=board.transform.position;var plane=new Plane(camera.transform.forward,centre);if(!plane.Raycast(ray,out float d)||(ray.GetPoint(d)-centre).sqrMagnitude>r*r)return null;return point;}
            private WorldPoint? Raycast(Ray ray)
            {
                if(!visible||!selectable)return null;float nearest=float.PositiveInfinity;
                for(int i=0;i<pickPoints.Length;i+=3){var a=frame.ToLocal(pickPoints[i])+Vector3.up*0.07f;var b=frame.ToLocal(pickPoints[i+1])+Vector3.up*0.07f;var c=frame.ToLocal(pickPoints[i+2])+Vector3.up*0.07f;var e=b-a;var f=c-a;var p=Vector3.Cross(ray.direction,f);float det=Vector3.Dot(e,p);if(Math.Abs(det)<1e-8)continue;float inv=1/det;var q=ray.origin-a;float u=Vector3.Dot(q,p)*inv;if(u<0||u>1)continue;var cross=Vector3.Cross(q,e);float v=Vector3.Dot(ray.direction,cross)*inv;if(v<0||u+v>1)continue;float d=Vector3.Dot(f,cross)*inv;if(d>=0)nearest=Math.Min(nearest,d);}return float.IsInfinity(nearest)?(WorldPoint?)null:frame.ToDocument(ray.GetPoint(nearest));
            }
            public void Dispose(){if(disposed)return;disposed=true;picker.Remove(Geometry.Crossing.Id);foreach(var id in SignIds)picker.Remove(id);Release(root);Release(mesh);}
        }
    }
}
