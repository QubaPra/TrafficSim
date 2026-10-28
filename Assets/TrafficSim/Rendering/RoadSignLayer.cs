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
    internal sealed class RoadSignLayer : IDisposable
    {
        private readonly Transform parent;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly Material material;private readonly Font font;
        private readonly Dictionary<(EntityId,LaneDirection),Sign> signs=new Dictionary<(EntityId,LaneDirection),Sign>();private readonly Dictionary<EntityId,SpeedLimit> targets=new Dictionary<EntityId,SpeedLimit>();private readonly Dictionary<SpeedRuleKind,Mesh> boards=new Dictionary<SpeedRuleKind,Mesh>();private MapDocument source;
        public RoadSignLayer(Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material)
        {this.parent=parent;this.camera=camera;this.frame=frame;this.picker=picker;this.material=material;font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");}
        public SpeedLimit RuleFor(EntityId target)=>targets.TryGetValue(target,out var rule)?rule:null;
        public void Synchronize(MapDocument document,IReadOnlyDictionary<EntityId,RoadGeometry> geometry)
        {
            if(ReferenceEquals(source,document))return;source=document;var live=new HashSet<(EntityId,LaneDirection)>();
            foreach(var rule in document.Entities.Values.OfType<SpeedLimit>().OrderBy(r=>r.Id))
            {
                if(!geometry.TryGetValue(rule.RoadId,out var g)||rule.StationMetres>g.Axis.Length+0.001)continue;var road=(Road)document.Entities[rule.RoadId];
                foreach(var direction in road.Lanes.Where(l=>SpeedRules.Applies(rule,l)).Select(l=>l.Direction).Distinct())
                {
                    var key=(rule.Id,direction);live.Add(key);if(signs.TryGetValue(key,out var old)&&ReferenceEquals(old.Rule,rule)&&ReferenceEquals(old.Road,road))continue;if(old!=null){targets.Remove(old.Target);old.Dispose();}
                    if(!boards.TryGetValue(rule.Kind,out var mesh)){mesh=Board(rule.Kind);boards.Add(rule.Kind,mesh);}var sign=new Sign(rule,road,g,direction,parent,camera,frame,picker,material,mesh,font);signs[key]=sign;targets[sign.Target]=rule;
                }
            }
            foreach(var key in signs.Keys.Where(k=>!live.Contains(k)).ToArray()){targets.Remove(signs[key].Target);signs[key].Dispose();signs.Remove(key);}
        }
        public void Update(bool selectable,EntityId? selected,bool levelView,double level)
        {foreach(var sign in signs.Values)sign.Update(selectable,selected==sign.Rule.Id,levelView,level);}
        public void Rebase(){foreach(var sign in signs.Values)sign.Rebase();}
        public void Dispose(){foreach(var sign in signs.Values)sign.Dispose();foreach(var mesh in boards.Values)Release(mesh);signs.Clear();targets.Clear();boards.Clear();}
        private static void Release(UnityEngine.Object value){if(!value)return;if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
        private static Mesh Board(SpeedRuleKind kind)
        {
            var vertices=new List<Vector3>();var colors=new List<Color>();var triangles=new List<int>();
            void Ring(float outer,float inner,Color color,float z=0)
            {int first=vertices.Count;for(int i=0;i<=64;i++){float a=i*Mathf.PI*2/64;vertices.Add(new Vector3(Mathf.Cos(a)*outer,Mathf.Sin(a)*outer,z));vertices.Add(new Vector3(Mathf.Cos(a)*inner,Mathf.Sin(a)*inner,z));colors.Add(color);colors.Add(color);}for(int i=0;i<64;i++){int a=first+i*2;triangles.AddRange(new[]{a,a+1,a+2,a+2,a+1,a+3});}}
            Ring(0.65f,0.62f,new Color(0.2f,0.2f,0.2f));Ring(0.62f,0.49f,kind==SpeedRuleKind.Limit?new Color(0.85f,0.025f,0.025f):Color.white);Ring(0.49f,0,Color.white);
            var mesh=new Mesh{name="Speed sign board"};mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.SetNormals(Enumerable.Repeat(Vector3.back,vertices.Count).ToList());mesh.uv=Enumerable.Repeat(Vector2.one,vertices.Count).ToArray();mesh.RecalculateBounds();return mesh;
        }
        private sealed class Sign : IDisposable
        {
            public readonly EntityId Target=EntityId.New();public readonly SpeedLimit Rule;public readonly Road Road;
            private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly GameObject root,board;private readonly MeshRenderer renderer,textRenderer;private readonly TextMesh text;private readonly LineRenderer pole,leader;private readonly List<LineRenderer> stripes=new List<LineRenderer>();private readonly WorldPoint anchor,visual;private bool selectable,visible=true;private float radius=-1;private bool fitted;
            public Sign(SpeedLimit rule,Road road,RoadGeometry g,LaneDirection direction,Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material,Mesh mesh,Font font)
            {
                Rule=rule;Road=road;this.camera=camera;this.frame=frame;this.picker=picker;double sign=direction==LaneDirection.AlongAlignment?1:-1;double s=Math.Max(0,Math.Min(g.Axis.Length,rule.StationMetres+sign*rule.VisualAlong));var point=g.Axis.PointAt(g.Axis.ParameterAtStation(s));var tangent=g.Axis.AxisDerivative(g.Axis.ParameterAtStation(s));var right=new Vector3d(tangent.Z,0,-tangent.X).Normalized;var section=RoadCrossSection.At(road,s,g.Axis.Length);double lateral=direction==LaneDirection.AlongAlignment?section.Boundaries.Last()+1.1+rule.VisualSide:section.Boundaries[0]-1.1-rule.VisualSide;
                var basePoint=(right*lateral).AddTo(point);visual=new WorldPoint(basePoint.X,point.Y+2.2,basePoint.Z);anchor=g.Axis.PointAt(g.Axis.ParameterAtStation(rule.StationMetres));root=new GameObject("Speed sign "+rule.Id);root.transform.SetParent(parent,false);board=new GameObject("Board");board.transform.SetParent(root.transform,false);board.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=board.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var label=new GameObject("Value");label.transform.SetParent(board.transform,false);label.transform.localPosition=new Vector3(0,0,-0.01f);text=label.AddComponent<TextMesh>();text.font=font;text.fontSize=64;text.fontStyle=FontStyle.Bold;text.characterSize=1;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.color=Color.black;text.text=rule.Kind==SpeedRuleKind.End&&!rule.ShowNumber?string.Empty:rule.MetresPerSecond.Value.HasValue?(rule.MetresPerSecond.Value.Value*3.6).ToString("0.#"):"?";textRenderer=label.GetComponent<MeshRenderer>();textRenderer.sharedMaterial=font.material;textRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                LineRenderer Line(string name,Transform target,Color color,float width)
                {var go=new GameObject(name);go.transform.SetParent(target,false);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=false;line.widthMultiplier=width;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",color);block.SetFloat("_Unlit",1);block.SetFloat("_Marking",0);block.SetFloat("_LevelAnchorEnabled",1);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));line.SetPropertyBlock(block);return line;}
                pole=Line("Post",root.transform,new Color(0.55f,0.58f,0.6f),0.07f);pole.positionCount=2;pole.SetPositions(new[]{Vector3.zero,new Vector3(0,-2.2f,0)});leader=Line("Rule anchor",root.transform,new Color(0.2f,0.85f,1),0.08f);leader.positionCount=2;leader.enabled=false;
                if(rule.Kind==SpeedRuleKind.End)
                {
                    var line=Line("Cancellation",board.transform,Color.black,0.12f);float x=0.60f*Mathf.Cos(65*Mathf.Deg2Rad),y=0.60f*Mathf.Sin(65*Mathf.Deg2Rad);line.positionCount=2;line.SetPositions(new[]{new Vector3(-x,-y,-0.025f),new Vector3(x,y,-0.025f)});stripes.Add(line);
                }
                Rebase();Update(false,false,false,0);
            }
            public void Rebase()
            {
                root.transform.position=frame.ToLocal(visual);leader.SetPositions(new[]{Vector3.zero,frame.ToLocal(anchor)-frame.ToLocal(visual)});var block=new MaterialPropertyBlock();block.SetFloat("_Unlit",1);block.SetFloat("_Marking",0);block.SetFloat("_LevelAnchorEnabled",1);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));renderer.SetPropertyBlock(block);foreach(var line in stripes.Concat(new[]{pole,leader})){line.GetPropertyBlock(block);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));line.SetPropertyBlock(block);}radius=-1;
            }
            public void Update(bool canSelect,bool selected,bool levelView,double level)
            {
                selectable=canSelect;visible=!levelView||Math.Abs(anchor.Y-level)<=1.5;root.SetActive(visible);if(!visible)return;board.transform.rotation=camera.transform.rotation;
                float scale=Mathf.Max(1,11*(2*camera.orthographicSize/Math.Max(1,camera.pixelHeight))/0.65f)*(selected?1.12f:1);board.transform.localScale=Vector3.one*scale;foreach(var stripe in stripes)stripe.widthMultiplier=0.20f*scale;leader.enabled=selected;
                if(!fitted){var size=textRenderer.localBounds.size;if(size.x>0&&size.y>0){text.transform.localScale=Vector3.one*Mathf.Min(1.02f/size.x,0.68f/size.y);fitted=true;}}
                if(Math.Abs(radius-scale*0.65f)<1e-5)return;radius=scale*0.65f;picker.Register(Target,Road.Id,Rule.LaneId,PickKind.Sign,Bounds3.Around(visual,radius+3),Raycast);
            }
            private WorldPoint? Raycast(Ray ray)
            {
                if(!selectable||!visible)return null;var p=frame.ToLocal(visual);var plane=new Plane(camera.transform.forward,p);if(!plane.Raycast(ray,out float distance)||(ray.GetPoint(distance)-p).sqrMagnitude>radius*radius)return null;
                return new WorldPoint(visual.X,anchor.Y,visual.Z);
            }
            public void Dispose(){picker.Remove(Target);Release(root);}
        }
    }
}
