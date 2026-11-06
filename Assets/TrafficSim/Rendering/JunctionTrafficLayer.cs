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
        private readonly Transform parent;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly Material material;
        private Mesh roundaboutMesh;private readonly Dictionary<JunctionPriority,Mesh> meshes=new Dictionary<JunctionPriority,Mesh>();private readonly List<Mark> marks=new List<Mark>();private MapDocument source;private readonly Dictionary<EntityId,CompiledJunctionControl> targets=new Dictionary<EntityId,CompiledJunctionControl>();
        public JunctionTrafficLayer(Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material){this.parent=parent;this.camera=camera;this.frame=frame;this.picker=picker;this.material=material;}
        public bool ShowAnchors { get; set; }
        public CompiledJunctionControl Picked(EntityId target)=>targets.TryGetValue(target,out var data)?data:null;
        public void Set(MapDocument map,IReadOnlyDictionary<EntityId,RoadGeometry> geometry,IReadOnlyDictionary<EntityId,JunctionGeometry> junctionGeometry,ISet<EntityId> approaches=null)
        {
            if(ReferenceEquals(source,map))return;source=map;var previous=marks.ToDictionary(m=>m.Data.Rule?.Id??m.Data.Approach,m=>m.Target);foreach(var m in marks)m.Dispose();marks.Clear();targets.Clear();var circles=map.Entities.Values.OfType<Junction>().Where(j=>j.Roundabout!=null).Select(j=>j.Id).ToHashSet();
            var vehicleSignals=map.Entities.Values.OfType<SignalHead>().Where(h=>h.Kind==SignalKind.Vehicle).Select(h=>h.Target).ToHashSet();
            var controls=JunctionTraffic.Resolve(map,geometry:geometry).Where(c=>!vehicleSignals.Contains(c.Approach)&&(approaches==null||approaches.Contains(c.Approach))&&(circles.Contains(c.Junction)||c.Rule!=null&&c.Priority!=JunctionPriority.Unspecified&&c.Priority!=JunctionPriority.RightHand)).ToArray();
            foreach(var group in controls.GroupBy(c=>c.Rule?.Id??c.Approach))
            {
                var data=group.First();if(!meshes.TryGetValue(data.Priority,out var mesh)){mesh=Board(data.Priority);meshes.Add(data.Priority,mesh);}var mark=new Mark(data,group.ToArray(),map,parent,camera,frame,picker,material,mesh,previous.TryGetValue(group.Key,out var target)?target:EntityId.New(),circles.Contains(data.Junction)?roundaboutMesh??(roundaboutMesh=RoundaboutBoard()):null,junctionGeometry.TryGetValue(data.Junction,out var prepared)?prepared:null);marks.Add(mark);targets.Add(mark.Target,data);
            }
        }
        public void Update(bool selectable,bool level,double height){foreach(var m in marks)m.Update(selectable,level,height,ShowAnchors);}
        public void Rebase(){foreach(var m in marks)m.Rebase();}
        public void Dispose(){foreach(var m in marks)m.Dispose();foreach(var mesh in meshes.Values)Release(mesh);marks.Clear();targets.Clear();meshes.Clear();Release(roundaboutMesh);roundaboutMesh=null;}
        private static void Release(UnityEngine.Object obj){if(!obj)return;if(Application.isPlaying)UnityEngine.Object.Destroy(obj);else UnityEngine.Object.DestroyImmediate(obj);}
        private static Mesh Board(JunctionPriority kind)=>SignQuad();
        private static Mesh RoundaboutBoard()=>SignQuad();
        private static Mesh SignQuad()
        {
            return new Mesh { name="Official SVG sign",vertices=new[]{new Vector3(-.7f,-.7f,0),new Vector3(-.7f,.7f,0),new Vector3(.7f,.7f,0),new Vector3(.7f,-.7f,0)},uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},triangles=new[]{0,1,2,0,2,3},normals=Enumerable.Repeat(Vector3.back,4).ToArray() };
        }
        private static Material SignMaterial(string name)=>Resources.Load<Material>("TrafficSigns/"+name)??throw new InvalidOperationException("Brak grafiki znaku: "+name);
        private sealed class Mark : IDisposable
        {
            public readonly EntityId Target;public readonly CompiledJunctionControl Data;private readonly GameObject root,board;private readonly GameObject roundaboutBoard;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly WorldPoint anchor;private readonly List<(GameObject root,WorldPoint anchor,Mesh mesh)> lines=new List<(GameObject,WorldPoint,Mesh)>();private bool disposed;private LineRenderer leader,pole;private Vector3 leaderEnd;private Vector3d outwardRight;private readonly Point2d[] outline;private float clearanceOffset,lastScale=-1;private Quaternion lastRotation; private bool selectable,visible;private float radius=-1;
            public Mark(CompiledJunctionControl data,CompiledJunctionControl[] lanes,MapDocument map,Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material,Mesh mesh,EntityId target,Mesh roundabout,JunctionGeometry prepared)
            {
                (WorldPoint centre,WorldPoint left,WorldPoint right,Vector3d direction,WorldPoint sign) Placement(CompiledJunctionControl c)
                {
                    var road=(Road)map.Entities[c.StopRoad];var table=AlignmentTable.Build(road.Alignment,road.Elevation);var tangent=table.AxisDerivative(table.ParameterAtStation(c.StopStation));
                    var direction=new Vector3d(tangent.X,0,tangent.Z).Normalized*(road.Lanes.Single(l=>l.Id==c.StopLane).Direction==LaneDirection.AlongAlignment?1:-1);
                    if(roundabout && c.Priority==JunctionPriority.Yield && c.Rule?.StopSetback==null && map.Entities.TryGetValue(c.Junction,out var entity) && entity is Junction node)
                    {
                        var arm=(Road)map.Entities[c.Approach];var start=new RoadEndpointEditing.EndFrame(arm,RoadEnd.Start);var travel=start.Tangent*-1;
                        var curve=new RoundaboutCurve(node.Settings);var r=node.Settings.Roundabout;double progress=double.PositiveInfinity;
                        foreach(var movement in node.Movements.Where(m=>m.From.RoadId==c.Approach))
                        {
                            var axis=prepared!=null && prepared.Paths.TryGetValue(movement.Id,out var cached)?cached:AlignmentTable.Build(movement.Path);var hit=axis.Samples.FirstOrDefault(v=>curve.Contains(new Point2d(v.Point.X-node.Centre.X,v.Point.Z-node.Centre.Z),r.ApronWidth+r.LaneWidth*r.LaneCount));
                            if(hit.Station<=0)continue;progress=Math.Min(progress,Vector3d.Dot(Vector3d.Between(start.Point,hit.Point),travel)-1);
                        }
                        if(!double.IsInfinity(progress))
                        {
                            var point=(travel*progress).AddTo(start.Port(c.Lane));var right=new Vector3d(travel.Z,0,-travel.X).Normalized;
                            double half=start.Section.Widths[start.Index(c.Lane)]/2-.12;
                            var origin=(travel*(progress-3)).AddTo(start.Point);double roadside=Math.Max(-start.Section.Boundaries[0],Vector3d.Dot(Vector3d.Between(origin,c.SignPoint),right)-1.1-(c.Rule?.SignOffset??0));
                            if(prepared!=null)
                            {
                                double nearest=double.PositiveInfinity;
                                for(int i=0;i<prepared.Outline.Count;i++)
                                {
                                    var a=prepared.Outline[i];var b=prepared.Outline[(i+1)%prepared.Outline.Count];double da=Vector3d.Dot(Vector3d.Between(origin,a),travel),db=Vector3d.Dot(Vector3d.Between(origin,b),travel);
                                    if(da*db>0||Math.Abs(da-db)<1e-9)continue;var cross=CurveMath.Lerp(a,b,da/(da-db));double lateral=Vector3d.Dot(Vector3d.Between(origin,cross),right);if(lateral>=0)nearest=Math.Min(nearest,lateral);
                                }
                                if(!double.IsInfinity(nearest))roadside=Math.Max(roadside,nearest);
                            }
                            var edge=(right*roadside).AddTo(origin);
                            var sign=(right*(1.1+(c.Rule?.SignOffset??0))).AddTo(edge);
                            return(point,(right*-half).AddTo(point),(right*half).AddTo(point),travel,sign);
                        }
                    }

                    return(c.Point,c.Left,c.Right,direction,c.SignPoint);
                }
                outline=prepared?.Outline.Select(p=>new Point2d(p.X,p.Z)).ToArray();
                Target=target;Data=data;this.camera=camera;this.frame=frame;this.picker=picker;
                var display=Placement(data);anchor=data.Rule?.Lane.HasValue==true?display.centre:display.sign;outwardRight=new Vector3d(display.direction.Z,0,-display.direction.X).Normalized;
                root=new GameObject("Priority "+data.Priority);root.transform.SetParent(parent,false);board=new GameObject("Board");board.transform.SetParent(root.transform,false);board.transform.localPosition=Vector3.up*2.5f;var leaderObject=new GameObject("Rule anchor");leaderObject.transform.SetParent(root.transform,false);leader=leaderObject.AddComponent<LineRenderer>();leader.sharedMaterial=material;leader.useWorldSpace=false;leader.positionCount=2;leader.widthMultiplier=.08f;leader.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;var leaderColor=new MaterialPropertyBlock();leaderColor.SetColor("_BaseColor",new Color(.2f,.85f,1));leaderColor.SetFloat("_Unlit",1);leader.SetPropertyBlock(leaderColor);leader.enabled=false;var offset=Vector3d.Between(anchor,display.centre);leaderEnd=new Vector3((float)offset.X,(float)offset.Y+.05f,(float)offset.Z);
                board.AddComponent<MeshFilter>().sharedMesh=mesh;var render=board.AddComponent<MeshRenderer>();render.sharedMaterial=SignMaterial(data.Priority==JunctionPriority.Stop?"B-20":data.Priority==JunctionPriority.Priority?"D-1":"A-7");render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var post=new GameObject("Sign post");post.transform.SetParent(root.transform,false);pole=post.AddComponent<LineRenderer>();pole.sharedMaterial=material;pole.useWorldSpace=false;pole.positionCount=2;pole.widthMultiplier=.07f;pole.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;var postColor=new MaterialPropertyBlock();postColor.SetColor("_BaseColor",new Color(.55f,.58f,.6f));postColor.SetFloat("_Unlit",1);postColor.SetFloat("_LevelAnchorEnabled",1);postColor.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));pole.SetPropertyBlock(postColor);
                var block=new MaterialPropertyBlock();block.SetFloat("_Unlit",1);block.SetFloat("_Marking",0);block.SetFloat("_LevelAnchorEnabled",1);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));render.SetPropertyBlock(block);
                if(roundabout)
                {
                    bool main=data.Priority==JunctionPriority.Stop||data.Priority==JunctionPriority.Yield||data.Priority==JunctionPriority.Priority;
                    if(!main)board.GetComponent<MeshRenderer>().enabled=false;
                    var circle=new GameObject("C-12 roundabout");roundaboutBoard=circle;circle.transform.SetParent(board.transform,false);circle.transform.localPosition=main?new Vector3(0,-1.5f,0):Vector3.zero;circle.AddComponent<MeshFilter>().sharedMesh=roundabout;var r=circle.AddComponent<MeshRenderer>();r.sharedMaterial=SignMaterial("C-12");r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.SetPropertyBlock(block);
                }

                foreach(var lane in lanes.Where(c=>c.HasLine&&!map.Entities.Values.OfType<SignalHead>().Any(h=>h.Kind==SignalKind.Vehicle&&h.Target==c.Approach)))
                {
                    var go=new GameObject(lane.Priority==JunctionPriority.Stop?"P-12 stop line":"P-13 yield triangles");go.transform.SetParent(parent,false);var points=new List<Vector3>();var tris=new List<int>();var placement=Placement(lane);var centre=placement.centre;var direction=placement.direction;var left=placement.left;var right=placement.right;
                    Vector3 P(WorldPoint p)=>new Vector3((float)(p.X-centre.X),(float)(p.Y-centre.Y+0.065),(float)(p.Z-centre.Z));
                    if(lane.Priority==JunctionPriority.Stop){points.AddRange(new[]{P((direction*-0.18).AddTo(left)),P((direction*-0.18).AddTo(right)),P((direction*0.18).AddTo(left)),P((direction*0.18).AddTo(right))});tris.AddRange(new[]{0,2,1,1,2,3});}
                    else{double width=Vector3d.Between(left,right).HorizontalLength;int count=Math.Max(1,(int)(width/0.65));for(int i=0;i<count;i++){double a=(i+0.15)/count,b=(i+0.85)/count;int first=points.Count;points.AddRange(new[]{P(CurveMath.Lerp(left,right,a)),P(CurveMath.Lerp(left,right,b)),P((direction*-0.5).AddTo(CurveMath.Lerp(left,right,(a+b)/2)))});tris.AddRange(new[]{first,first+2,first+1});}}
                    for(int i=0;i<tris.Count;i+=3)if(Vector3.Cross(points[tris[i+1]]-points[tris[i]],points[tris[i+2]]-points[tris[i]]).y<0){int v=tris[i+1];tris[i+1]=tris[i+2];tris[i+2]=v;}
                    var m=new Mesh{name="Approach stop marking"};m.SetVertices(points);m.SetTriangles(tris,0);m.SetNormals(Enumerable.Repeat(Vector3.up,points.Count).ToList());m.uv=Enumerable.Repeat(Vector2.one,points.Count).ToArray();m.colors=Enumerable.Repeat(Color.white,points.Count).ToArray();m.RecalculateBounds();go.AddComponent<MeshFilter>().sharedMesh=m;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;lines.Add((go,centre,m));
                }
                Rebase();
            }
            public void Rebase(){if(!root)return;root.transform.position=frame.ToLocal(anchor);foreach(var line in lines)line.root.transform.position=frame.ToLocal(line.anchor);var r=board.GetComponent<MeshRenderer>();var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));r.SetPropertyBlock(block);foreach(var child in board.GetComponentsInChildren<MeshRenderer>()){child.GetPropertyBlock(block);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));child.SetPropertyBlock(block);}var postBlock=new MaterialPropertyBlock();pole.GetPropertyBlock(postBlock);postBlock.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));pole.SetPropertyBlock(postBlock);radius=-1;}
            private void Layout(float scale)
            {
                var outward=new Vector3((float)outwardRight.X,0,(float)outwardRight.Z);
                bool stacked=roundaboutBoard&&(Data.Priority==JunctionPriority.Yield||Data.Priority==JunctionPriority.Stop||Data.Priority==JunctionPriority.Priority);
                float half=.7f*scale,up=Vector3.Dot(camera.transform.up,outward),right=Vector3.Dot(camera.transform.right,outward);
                clearanceOffset=Mathf.Max(0,half*(Mathf.Abs(up)+Mathf.Abs(right))-(stacked?Mathf.Min(0,-1.5f*scale*up):0)+.25f-1.1f);
                bool Overlap(float offset)
                {
                    if(outline==null)return false;
                    var centre=new WorldPoint(anchor.X+outward.x*offset,anchor.Y+2.5,anchor.Z+outward.z*offset);
                    bool Card(WorldPoint at)
                    {
                        var u=camera.transform.up*half;var r=camera.transform.right*half;
                        var points=new[]{(-r-u),(-r+u),(r+u),(r-u)}.Select(v=>new Point2d(at.X+v.x,at.Z+v.z)).ToArray();
                        if(Math.Abs(PlanarPolygons.Area(points))<1e-8)return false;
                        return PolygonBackend.Combine(new[]{outline},new[]{points},PolygonOperation.Intersection).Sum(p=>Math.Abs(PlanarPolygons.Area(p)))>.0001;
                    }
                    return Card(centre)||stacked&&Card(new WorldPoint(centre.X-camera.transform.up.x*1.5*scale,centre.Y-camera.transform.up.y*1.5*scale,centre.Z-camera.transform.up.z*1.5*scale));
                }
                for(int i=0;i<16&&Overlap(clearanceOffset);i++)clearanceOffset+=Mathf.Max(.5f,scale*.5f);
                board.transform.localPosition=Vector3.up*2.5f+outward*clearanceOffset;
                lastScale=scale;lastRotation=camera.transform.rotation;
            }
            public void Update(bool canSelect,bool level,double height,bool showAnchor=false)
            {
                if(!root)return;selectable=canSelect;visible=!level||Math.Abs(anchor.Y-height)<=1.5;root.SetActive(visible);foreach(var l in lines)l.root.SetActive(visible);if(!visible)return;board.transform.rotation=camera.transform.rotation;float scale=1f;board.transform.localScale=Vector3.one*scale;bool layoutChanged=lastScale!=scale||lastRotation!=camera.transform.rotation;if(layoutChanged)Layout(scale);leader.enabled=showAnchor;leader.SetPosition(0,new Vector3(board.transform.localPosition.x,.05f,board.transform.localPosition.z));leader.SetPosition(1,leaderEnd);pole.SetPosition(0,new Vector3(board.transform.localPosition.x,0,board.transform.localPosition.z));pole.SetPosition(1,board.transform.localPosition);

                if(!layoutChanged&&Math.Abs(radius-scale*0.72)<1e-5)return;radius=scale*0.72f;picker.Register(Target,Data.Junction,Data.Lane,PickKind.Sign,Bounds3.Around(anchor,radius+clearanceOffset+3+(roundaboutBoard?scale*1.5f:0)),Raycast);
            }
            private WorldPoint? Raycast(Ray ray){if(!selectable||!visible)return null;bool Hit(Vector3 centre){var plane=new Plane(camera.transform.forward,centre);return plane.Raycast(ray,out float d)&&(ray.GetPoint(d)-centre).sqrMagnitude<=radius*radius;}return Hit(board.transform.position)||roundaboutBoard&&Hit(roundaboutBoard.transform.position)?anchor:(WorldPoint?)null;}
            public void Dispose(){if(disposed)return;disposed=true;picker.Remove(Target);foreach(var l in lines){Release(l.mesh);Release(l.root);}lines.Clear();Release(root);}
        }
    }
}
