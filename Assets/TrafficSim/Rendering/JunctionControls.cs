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
    public enum JunctionControlMode { Approaches, Corners, Movement, Islands, Ring, Context }
    public enum JunctionHandleKind { ApproachPosition, ApproachDirection, CornerFirst, CornerSecond, PathControl, LaneEntry, LaneExit, IslandVertex, IslandCentre, RingShape, SplitterApex, TurbineOrientation }
    public sealed class JunctionEditHandle
    {
        public EntityId Id { get; }=EntityId.New();
        public EntityId Owner { get; }
        public JunctionHandleKind Kind { get; }
        public int Approach { get; }
        public EntityId FromArm { get; }
        public EntityId ToArm { get; }
        public EntityId Movement { get; }
        public int Segment { get; }
        public ControlKind Control { get; }
        public WorldPoint Point { get; }
        public EntityId Lane { get; }
        public EntityId Island { get; }
        internal GameObject View;
        internal float RegisteredRadius=-1;
        public JunctionEditHandle(EntityId owner,JunctionHandleKind kind,WorldPoint point,int approach=0,EntityId from=default,EntityId to=default,EntityId movement=default,int segment=0,ControlKind control=ControlKind.Control1,EntityId lane=default,EntityId island=default)
        {Owner=owner;Kind=kind;Point=point;Approach=approach;FromArm=from;ToArm=to;Movement=movement;Segment=segment;Control=control;Lane=lane;Island=island;}
    }
    internal sealed class JunctionControls : IDisposable
    {
        private readonly Transform root;private readonly Camera camera;private readonly WorldFrame frame;private readonly WorldPicker picker;private readonly Mesh mesh;private readonly Material material;
        private readonly List<JunctionEditHandle> handles=new List<JunctionEditHandle>();private Junction shown;private JunctionControlMode mode;private EntityId? movement;
        public JunctionControls(Transform root,Camera camera,WorldFrame frame,WorldPicker picker,Mesh mesh,Material material)
        {this.root=root;this.camera=camera;this.frame=frame;this.picker=picker;this.mesh=mesh;this.material=material;}
        public JunctionEditHandle Find(EntityId id)=>handles.FirstOrDefault(h=>h.Id==id);
        public JunctionEditHandle PickExit(EntityId owner,Vector2 screen)=>handles.Where(h=>h.Owner==owner&&h.Kind==JunctionHandleKind.LaneExit)
            .Select(h=>(handle:h,point:camera.WorldToScreenPoint(frame.ToLocal(h.Point)+Vector3.up*0.25f))).Where(p=>p.point.z>0&&((Vector2)p.point-screen).sqrMagnitude<144).OrderBy(p=>((Vector2)p.point-screen).sqrMagnitude).Select(p=>p.handle).FirstOrDefault();
        public void Update(Junction junction,JunctionGeometry geometry,JunctionControlMode selectedMode,EntityId? selectedMovement,bool visible,MapDocument document,bool linking)
        {
            if(!ReferenceEquals(shown,junction)||mode!=selectedMode||movement!=selectedMovement)
            {
                Clear();shown=junction;mode=selectedMode;movement=selectedMovement;
                if(junction!=null&&geometry!=null)
                {
                    if((mode==JunctionControlMode.Approaches||mode==JunctionControlMode.Context))for(int i=0;i<junction.Arms.Count;i++)
                    {
                        var p=junction.Settings.BoundaryDriven?junction.Settings.Portal(junction.Centre,i):junction.Settings.Start(junction.Centre,i);Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.ApproachPosition,p,i));
                        Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.ApproachDirection,(junction.Settings.Outward(i)*8).AddTo(p),i));
                        var app=junction.Settings.Approaches[i];
                        if(app.HasSplitterIsland||(junction.Settings.Roundabout?.SplitterIslands==true&&app.Incoming>0&&app.Outgoing>0))
                        {
                            double len=app.SplitterLength>0.1?app.SplitterLength:(junction.Settings.Roundabout?.SplitterLength??14.0);
                            Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.SplitterApex,(junction.Settings.Outward(i)*len).AddTo(p),i));
                        }
                    }
                    if((mode==JunctionControlMode.Approaches||mode==JunctionControlMode.Context)&&junction.Settings.Roundabout?.Shape.TurboArms>0)
                    {
                        double angleRad=(junction.Settings.Roundabout.Shape.Rotation+junction.Settings.YawDegrees)*Math.PI/180;
                        double dist=junction.Settings.Roundabout.IslandRadius*0.75;
                        Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.TurbineOrientation,new WorldPoint(junction.Centre.X+Math.Cos(angleRad)*dist,junction.Centre.Y,junction.Centre.Z+Math.Sin(angleRad)*dist)));
                    }
                    if(mode==JunctionControlMode.Movement&&movement.HasValue)
                    {
                        var path=junction.Movements.FirstOrDefault(m=>m.Id==movement)?.Path;
                        if(path!=null)for(int i=0;i<path.Segments.Count;i++)
                        {var s=path.Segments[i];if(s.Kind==SegmentKind.CubicBezier){Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.PathControl,s.Control1,movement:movement.Value,segment:i,control:ControlKind.Control1));Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.PathControl,s.Control2,movement:movement.Value,segment:i,control:ControlKind.Control2));}if(i+1<path.Segments.Count)Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.PathControl,s.End,movement:movement.Value,segment:i,control:ControlKind.End));}
                    }
                    if(mode==JunctionControlMode.Islands&&junction.Roundabout==null)foreach(var island in junction.Islands)
                    {
                        WorldPoint At(double x,double z){var p=junction.Settings.Transform(junction.Centre,x,z);return new WorldPoint(p.X,p.Y+(island.Kind==JunctionIslandKind.Painted?0:island.Height),p.Z);}
                        for(int i=0;i<island.Contour.Count;i++){var p=island.Contour[i];Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.IslandVertex,At(p.X,p.Y),segment:i,island:island.Id));}
                        Add(new JunctionEditHandle(junction.Id,JunctionHandleKind.IslandCentre,At(island.Contour.Average(p=>p.X),island.Contour.Average(p=>p.Y)),island:island.Id));
                    }
                    if(mode==JunctionControlMode.Movement&&junction.Roundabout==null)foreach(var id in junction.Arms)
                    {
                        var road=(Road)document.Entities[id];var at=new RoadEndpointEditing.EndFrame(road,RoadEnd.Start);
                        foreach(var lane in road.Lanes.Where(l=>l.IsMotorLane))Add(new JunctionEditHandle(junction.Id,lane.Direction==LaneDirection.AgainstAlignment?JunctionHandleKind.LaneEntry:JunctionHandleKind.LaneExit,at.Port(lane.Id),lane:lane.Id));
                    }
                }
            }
            float radius=6*(2*camera.orthographicSize/Math.Max(1,camera.pixelHeight));
            foreach(var h in handles)
            {
                if(!h.View)continue;h.View.SetActive(visible||linking&&(h.Kind==JunctionHandleKind.LaneEntry||h.Kind==JunctionHandleKind.LaneExit));var point=new WorldPoint(h.Point.X,h.Point.Y+0.25,h.Point.Z);
                h.View.transform.SetPositionAndRotation(frame.ToLocal(point),camera.transform.rotation);h.View.transform.localScale=Vector3.one*radius;
                if(Math.Abs(h.RegisteredRadius-radius)<1e-6)continue;h.RegisteredRadius=radius;
                picker.Register(h.Id,h.Owner,null,PickKind.Handle,Bounds3.Around(point,radius),ray=>
                {
                    if(!h.View||!h.View.activeInHierarchy)return null;var plane=new Plane(camera.transform.forward,frame.ToLocal(point));
                    if(!plane.Raycast(ray,out float d))return null;return (ray.GetPoint(d)-frame.ToLocal(point)).sqrMagnitude<=radius*radius?point:(WorldPoint?)null;
                });
            }
        }
        private void Add(JunctionEditHandle h)
        {
            var go=new GameObject(h.Kind.ToString());go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var color=h.Kind==JunctionHandleKind.LaneEntry?new Color(0.3f,1,0.7f):h.Kind==JunctionHandleKind.LaneExit?new Color(0.4f,0.8f,1):h.Kind==JunctionHandleKind.SplitterApex?new Color(0.2f,0.9f,0.85f):h.Kind==JunctionHandleKind.TurbineOrientation?new Color(1f,0.45f,0.15f):mode==JunctionControlMode.Corners?new Color(0.4f,1,0.5f):mode==JunctionControlMode.Movement?new Color(1,0.5f,0.85f):new Color(1,0.75f,0.3f);var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",color);r.SetPropertyBlock(block);h.View=go;handles.Add(h);
        }
        private void Clear(){foreach(var h in handles){picker.Remove(h.Id);if(h.View){if(Application.isPlaying)UnityEngine.Object.Destroy(h.View);else UnityEngine.Object.DestroyImmediate(h.View);}}handles.Clear();}
        public void Dispose()=>Clear();
    }
}
