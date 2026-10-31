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
        private readonly Dictionary<EntityId,RoadSign> areaTargets=new Dictionary<EntityId,RoadSign>();
        public RoadSign AreaFor(EntityId target)=>areaTargets.TryGetValue(target,out var sign)?sign:null;
        private readonly Dictionary<(EntityId,LaneDirection),Sign> signs=new Dictionary<(EntityId,LaneDirection),Sign>();private readonly Dictionary<EntityId,SpeedLimit> targets=new Dictionary<EntityId,SpeedLimit>();private readonly Dictionary<SpeedRuleKind,Mesh> boards=new Dictionary<SpeedRuleKind,Mesh>();private MapDocument source;
        public RoadSignLayer(Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material)
        {this.parent=parent;this.camera=camera;this.frame=frame;this.picker=picker;this.material=material;font=Resources.Load<Font>("TrafficSigns/RoadNumerals");}
        public bool ShowAnchors { get; set; }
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
                    if(!boards.TryGetValue(rule.Kind,out var mesh)){mesh=Board(rule.Kind);boards.Add(rule.Kind,mesh);}var sign=new Sign(rule,road,g,direction,parent,camera,frame,picker,material,mesh,font,target:old?.Target);signs[key]=sign;targets[sign.Target]=rule;
                }
            }
            foreach(var area in document.Entities.Values.OfType<RoadSign>())
            {
                if(!geometry.TryGetValue(area.RoadId,out var g)||area.Station>g.Axis.Length+.001)continue;var road=(Road)document.Entities[area.RoadId];var key=(area.Id,area.Direction);live.Add(key);
                if(signs.TryGetValue(key,out var old)&&ReferenceEquals(old.Area,area)&&ReferenceEquals(old.Road,road))continue;
                if(old!=null){areaTargets.Remove(old.Target);old.Dispose();}
                if(!boards.TryGetValue(SpeedRuleKind.Limit,out var quad)){quad=Board(SpeedRuleKind.Limit);boards.Add(SpeedRuleKind.Limit,quad);}
                var anchor=new SpeedLimit(area.Id,area.RoadId,null,area.Station,new MeasuredValue(1,DataStatus.Manual),direction:area.Direction);
                var sign=new Sign(anchor,road,g,area.Direction,parent,camera,frame,picker,material,quad,font,area,old?.Target);signs[key]=sign;areaTargets[sign.Target]=area;
            }
            foreach(var key in signs.Keys.Where(k=>!live.Contains(k)).ToArray()){targets.Remove(signs[key].Target);areaTargets.Remove(signs[key].Target);signs[key].Dispose();signs.Remove(key);}
        }
        public void Update(bool selectable,EntityId? selected,bool levelView,double level)
        {foreach(var sign in signs.Values)sign.Update(selectable,selected==sign.Rule.Id,levelView,level,ShowAnchors);}
        public void Rebase(){foreach(var sign in signs.Values)sign.Rebase();}
        public void Dispose(){foreach(var sign in signs.Values)sign.Dispose();foreach(var mesh in boards.Values)Release(mesh);signs.Clear();targets.Clear();areaTargets.Clear();boards.Clear();}
        private static void Release(UnityEngine.Object value){if(!value)return;if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
        private static Mesh Board(SpeedRuleKind kind)=>new Mesh{name="Source SVG road sign",vertices=new[]{new Vector3(-.65f,-.65f,0),new Vector3(-.65f,.65f,0),new Vector3(.65f,.65f,0),new Vector3(.65f,-.65f,0)},uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},normals=Enumerable.Repeat(Vector3.back,4).ToArray(),triangles=new[]{0,1,2,0,2,3}};
        private sealed class Sign : IDisposable
        {
            public readonly EntityId Target=EntityId.New();public readonly RoadSign Area;public readonly SpeedLimit Rule;public readonly Road Road;
            private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly GameObject root,board;private readonly MeshRenderer renderer,textRenderer;private readonly TextMesh text;private readonly LineRenderer pole,leader;private readonly WorldPoint anchor,visual;private bool selectable,visible=true;private float radius=-1;private bool fitted;
            public Sign(SpeedLimit rule,Road road,RoadGeometry g,LaneDirection direction,Transform parent,Camera camera,WorldFrame frame,WorldPicker picker,Material material,Mesh mesh,Font font,RoadSign area=null,EntityId? target=null)
            {
                Target=target??EntityId.New();Area=area;Rule=rule;Road=road;this.camera=camera;this.frame=frame;this.picker=picker;double sign=direction==LaneDirection.AlongAlignment?1:-1;double s=Math.Max(0,Math.Min(g.Axis.Length,rule.StationMetres+sign*rule.VisualAlong));var point=g.Axis.PointAt(g.Axis.ParameterAtStation(s));var tangent=g.Axis.AxisDerivative(g.Axis.ParameterAtStation(s));var right=new Vector3d(tangent.Z,0,-tangent.X).Normalized;var section=RoadCrossSection.At(road,s,g.Axis.Length);double lateral=direction==LaneDirection.AlongAlignment?section.Boundaries.Last()+1.1+rule.VisualSide:section.Boundaries[0]-1.1-rule.VisualSide;
                var basePoint=(right*lateral).AddTo(point);visual=new WorldPoint(basePoint.X,point.Y+2.2,basePoint.Z);anchor=g.Axis.PointAt(g.Axis.ParameterAtStation(rule.StationMetres));root=new GameObject("Speed sign "+rule.Id);root.transform.SetParent(parent,false);board=new GameObject("Board");board.transform.SetParent(root.transform,false);board.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=board.AddComponent<MeshRenderer>();int kmh=(int)Math.Round((rule.MetresPerSecond.Value??0)*3.6);string code=area?.Code??(rule.Kind==SpeedRuleKind.Limit?"B-33-"+kmh:rule.ShowNumber?"B-34-"+kmh:"B-42");var artwork=Resources.Load<Material>("TrafficSigns/"+code);bool exact=artwork!=null;
                renderer.sharedMaterial=artwork??Resources.Load<Material>("TrafficSigns/"+(rule.Kind==SpeedRuleKind.Limit?"B-33-blank":"B-42"));renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var label=new GameObject("Value");label.transform.SetParent(board.transform,false);label.transform.localPosition=new Vector3(0,0,-0.01f);text=label.AddComponent<TextMesh>();text.font=font;text.fontSize=64;text.fontStyle=FontStyle.Normal;text.characterSize=1;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.color=rule.Kind==SpeedRuleKind.End?new Color(.66f,.66f,.66f):Color.black;text.text=rule.Kind==SpeedRuleKind.End&&!rule.ShowNumber?string.Empty:rule.MetresPerSecond.Value.HasValue?(rule.MetresPerSecond.Value.Value*3.6).ToString("0.#"):"?";textRenderer=label.GetComponent<MeshRenderer>();textRenderer.sharedMaterial=font.material;textRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;textRenderer.enabled=!exact && area==null;
                LineRenderer Line(string name,Transform target,Color color,float width)
                {var go=new GameObject(name);go.transform.SetParent(target,false);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=false;line.widthMultiplier=width;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",color);block.SetFloat("_Unlit",1);block.SetFloat("_Marking",0);block.SetFloat("_LevelAnchorEnabled",1);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));line.SetPropertyBlock(block);return line;}
                pole=Line("Post",root.transform,new Color(0.55f,0.58f,0.6f),0.07f);pole.positionCount=2;pole.SetPositions(new[]{Vector3.zero,new Vector3(0,-2.2f,0)});leader=Line("Rule anchor",root.transform,new Color(0.2f,0.85f,1),0.08f);leader.positionCount=2;leader.enabled=false;
                if(rule.Kind==SpeedRuleKind.End && !exact)
                {
                    var overlay=new GameObject("Source end stripe");overlay.transform.SetParent(board.transform,false);overlay.transform.localPosition=new Vector3(0,0,-.025f);overlay.AddComponent<MeshFilter>().sharedMesh=mesh;var face=overlay.AddComponent<MeshRenderer>();face.sharedMaterial=Resources.Load<Material>("TrafficSigns/B-42-overlay");face.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Rebase();Update(false,false,false,0);
            }
            public void Rebase()
            {
                root.transform.position=frame.ToLocal(visual);leader.SetPositions(new[]{new Vector3(0,-2.2f+.05f,0),frame.ToLocal(anchor)-frame.ToLocal(visual)+Vector3.up*.05f});var block=new MaterialPropertyBlock();block.SetFloat("_Unlit",1);block.SetFloat("_Marking",0);block.SetFloat("_LevelAnchorEnabled",1);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));renderer.SetPropertyBlock(block);foreach(var line in new[]{pole,leader}){line.GetPropertyBlock(block);block.SetFloat("_LevelAnchorY",(float)(anchor.Y-frame.Origin.Y));line.SetPropertyBlock(block);}radius=-1;
            }
            public void Update(bool canSelect,bool selected,bool levelView,double level,bool showAnchor=false)
            {
                selectable=canSelect;visible=!levelView||Math.Abs(anchor.Y-level)<=1.5;root.SetActive(visible);if(!visible)return;board.transform.rotation=camera.transform.rotation;
                float scale=1f*(selected?1.12f:1)*(Area?.Kind==RoadSignKind.BuiltUp?1.25f:1);board.transform.localScale=Vector3.one*scale;leader.enabled=selected||showAnchor;
                if(!fitted && textRenderer.enabled){var size=textRenderer.localBounds.size;if(size.x>0&&size.y>0){text.transform.localScale=Vector3.one*Mathf.Min(1.02f/size.x,(kmhForFit()>=100?.45f:.585f)/size.y);fitted=true;}}
                if(Math.Abs(radius-scale*0.65f)<1e-5)return;radius=scale*0.65f;picker.Register(Target,Road.Id,Rule.LaneId,PickKind.Sign,Bounds3.Around(visual,radius+3),Raycast);
            }
            private int kmhForFit()=>(int)Math.Round((Rule.MetresPerSecond.Value??0)*3.6);
            private WorldPoint? Raycast(Ray ray)
            {
                if(!selectable||!visible)return null;var p=frame.ToLocal(visual);var plane=new Plane(camera.transform.forward,p);if(!plane.Raycast(ray,out float distance)||(ray.GetPoint(distance)-p).sqrMagnitude>radius*radius)return null;
                return new WorldPoint(visual.X,anchor.Y,visual.Z);
            }
            public void Dispose(){picker.Remove(Target);Release(root);}
        }
    }
}
