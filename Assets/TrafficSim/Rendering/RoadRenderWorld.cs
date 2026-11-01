using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;
using UnityEngine;
using EntityId = TrafficSim.Core.EntityId;

namespace TrafficSim.Rendering
{
    public sealed class RoadHandle
    {
        public EntityId TargetId { get; } = EntityId.New();
        public EntityId RoadId { get; }
        public int Segment { get; }
        public ControlKind Kind { get; }
        public WorldPoint AxisPoint { get; }
        public WorldPoint DisplayPoint { get; }
        internal GameObject View;
        internal double Radius;
        public RoadHandle(EntityId roadId, int segment, ControlKind kind, WorldPoint axisPoint, WorldPoint displayPoint)
        { RoadId = roadId; Segment = segment; Kind = kind; AxisPoint = axisPoint; DisplayPoint = displayPoint; }
    }

    /// <summary>Disposable projection of authoring data. No rendering object owns road state.</summary>
    public sealed class RoadRenderWorld : IDisposable
    {
        private readonly Transform root;
        private readonly WorldFrame frame;
        private readonly WorldPicker picker;
        private readonly Camera camera;
        private readonly Material asphalt, marking, handleMaterial, structureMaterial;
        private readonly Dictionary<EntityId, RoadView> views = new Dictionary<EntityId, RoadView>();
        private readonly Dictionary<EntityId,JunctionView> junctionViews=new Dictionary<EntityId,JunctionView>();
        private JunctionView junctionPreview;
        private readonly Dictionary<EntityId,StructureState> structures=new Dictionary<EntityId,StructureState>();
        public RoadSupports SupportData { get; private set; }
        public string SupportDiagnostic=>SupportData==null?null:$"Podpory: {SupportData.Rows.Count} · pominięte miejsca: {SupportData.Skipped}";
        private readonly List<JunctionView> junctionEditPreviews=new List<JunctionView>();
        private readonly JunctionControls junctionControls;
        private readonly RoadSignLayer speedSigns;private readonly JunctionTrafficLayer traffic;private readonly CrossingLayer crossings;private readonly SignalLayer signals;private readonly TrafficBoundaryLayer boundaries;
        private GameObject elementPreviewRoot;
        private RoadSignLayer previewSigns;
        private JunctionTrafficLayer previewTraffic;
        private CrossingLayer previewCrossings;
        private SignalLayer previewSignals;
        private TrafficBoundaryLayer previewBoundaries;
        private MapDocument elementPreviewDocument;
        private readonly HashSet<EntityId> noSignals=new HashSet<EntityId>();
        public void ShowElementPreview(MapDocument proposed,MapDocument original)
        {
            if(proposed==null){if(elementPreviewRoot)elementPreviewRoot.SetActive(false);elementPreviewDocument=null;return;}
            if(!elementPreviewRoot)
            {
                elementPreviewRoot=new GameObject("Element placement preview");elementPreviewRoot.transform.SetParent(root,false);
                // Preview targets must never intercept picking of the actual road/crossing beneath them.
                var isolatedPicker=new WorldPicker();var parent=elementPreviewRoot.transform;
                previewSigns=new RoadSignLayer(parent,camera,frame,isolatedPicker,marking){ShowAnchors=true};
                previewTraffic=new JunctionTrafficLayer(parent,camera,frame,isolatedPicker,marking){ShowAnchors=true};
                previewCrossings=new CrossingLayer(parent,camera,frame,isolatedPicker,asphalt,marking);
                previewSignals=new SignalLayer(parent,camera,frame,isolatedPicker,marking);
                previewBoundaries=new TrafficBoundaryLayer(parent,camera,frame,isolatedPicker,marking);
            }
            elementPreviewRoot.SetActive(true);
            if(!ReferenceEquals(proposed,elementPreviewDocument))
            {
                var changed=proposed.Entities.Values.Where(e=>!original.Entities.TryGetValue(e.Id,out var old)||!ReferenceEquals(e,old)).ToArray();
                var ids=changed.Select(e=>e.Id).ToHashSet();
                var neededCrossings=changed.OfType<SignalHead>().Where(h=>h.Kind==SignalKind.Pedestrian).Select(h=>h.Target).ToHashSet();
                var data=proposed.Entities.Values.Where(e=>!(e is SpeedLimit||e is RoadSign||e is PedestrianCrossing||e is SignalHead||e is SignalGroup||e is TrafficBoundary)||ids.Contains(e.Id)||neededCrossings.Contains(e.Id)).Select(e=>e is SignalHead h?h.With(null,h.Aspect):e);
                var map=proposed.WithEntities(data,proposed.Revision);
                var geometry=views.ToDictionary(p=>p.Key,p=>p.Value.Geometry);
                foreach(var road in changed.OfType<Road>())geometry[road.Id]=RoadGeometry.Build(road);
                previewSigns.Synchronize(map,geometry);
                var crossingData=PedestrianCrossings.Analyze(map,prepared:geometry);
                // Existing target crossings are resolver dependencies, not a second visible zebra.
                var withoutTargetCrossings=map.WithEntities(map.Entities.Values.Where(e=>!(e is PedestrianCrossing)||ids.Contains(e.Id)).Where(e=>!(e is SignalHead)),map.Revision);
                previewCrossings.Set(withoutTargetCrossings,geometry);
                previewSignals.Set(map,crossingData);previewBoundaries.Set(map);
                var approaches=changed.OfType<Junction>().SelectMany(j=>j.Controls.Where(c=>!((Junction)original.Entities[j.Id]).Controls.Any(old=>ReferenceEquals(old,c))).Select(c=>c.Approach)).ToHashSet();
                previewTraffic.Set(map,geometry,junctionViews.ToDictionary(p=>p.Key,p=>p.Value.Geometry),approaches);
                elementPreviewDocument=proposed;
            }
            previewSigns.Update(false,null,LevelViewEnabled,LevelViewHeight);
            previewTraffic.Update(false,LevelViewEnabled,LevelViewHeight);
            previewCrossings.Update(false,null,noSignals,LevelViewEnabled,LevelViewHeight);
            previewSignals.Update(false,noSignals,LevelViewEnabled,LevelViewHeight);
            previewBoundaries.Update(false,null,LevelViewEnabled,LevelViewHeight);
        }
        public EntityId? ActiveBoundary { get; set; }
        public ISet<EntityId> SelectedSignals { get; set; }=new HashSet<EntityId>();
        public EntityId? ActiveCrossing { get; set; }
        public PedestrianCrossing CrossingFor(EntityId target)=>crossings.Picked(target);
        public CompiledJunctionControl TrafficControlFor(EntityId target)=>traffic.Picked(target);
        public bool SpeedSignsSelectable { get; set; }
        public bool LevelViewEnabled { get; set; }
        public double LevelViewHeight { get; set; }
        public EntityId? ActiveSpeedSign { get; set; }
        public SpeedLimit SpeedSignFor(EntityId target)=>speedSigns.RuleFor(target);
        public JunctionControlMode JunctionControlMode { get; set; }
        public EntityId? EditedMovement { get; set; }
        public bool LinkingJunctionLanes { get; set; }
        public bool ShowJunctionPaths { get; set; }=true;
        private readonly List<RoadHandle> handles = new List<RoadHandle>();
        private readonly Mesh handleMesh;
        private readonly LineRenderer controlLine, previewLine, snapMarker, snapDirection, heightRuler;
        private readonly RoadPortOverlay portOverlay;
        private RoadPorts portSnapshot;
        public bool ShowLanePorts { get; set; }
        private WorldPoint? snapPoint;
        private Vector3d? snapTangent;
        private EntityId? snapRoad;
        private WorldPoint[] guidePoints;
        private readonly List<RoadView> previews = new List<RoadView>();
        private EntityId? selected;
        private readonly HashSet<EntityId> selectedGroup=new HashSet<EntityId>();
        private Road selectedRoad;
        private MapDocument displayedDocument;
        private bool disposed;
        private readonly HashSet<EntityId> ringIds=new HashSet<EntityId>();
        public string Diagnostic { get; private set; }
        public WorldPoint? HeightLabelPoint { get; private set; }
        public double SelectedHeightMetres { get; private set; }
        public RoadRenderWorld(Transform root, WorldFrame frame, WorldPicker picker, Camera camera, Material asphalt, Material marking, Material handleMaterial, Material structureMaterial = null)
        {
            this.root = root; this.frame = frame; this.picker = picker; this.camera = camera; this.asphalt = asphalt; this.marking = marking; this.handleMaterial = handleMaterial;
            this.structureMaterial = structureMaterial ? structureMaterial : asphalt;
            handleMesh = Disc(); controlLine = Line("Control polygon"); previewLine = Line("Road preview");
            snapMarker = Line("Snap target"); snapDirection = Line("Snap tangent"); frame.OriginChanged += Rebase;
            heightRuler = Line("Selected road height above ground");
            portOverlay=new RoadPortOverlay(root,camera,frame,handleMaterial);
            junctionControls=new JunctionControls(root,camera,frame,picker,handleMesh,handleMaterial);
            speedSigns=new RoadSignLayer(root,camera,frame,picker,marking);traffic=new JunctionTrafficLayer(root,camera,frame,picker,marking);crossings=new CrossingLayer(root,camera,frame,picker,asphalt,marking);signals=new SignalLayer(root,camera,frame,picker,marking);boundaries=new TrafficBoundaryLayer(root,camera,frame,picker,marking);
        }
        private LineRenderer Line(string name)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = handleMaterial; line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false; line.positionCount = 0; return line;
        }
        public void Synchronize(MapDocument document, EntityId? selection,IEnumerable<EntityId> group=null)
        {
            var nextGroup=new HashSet<EntityId>(group??(selection.HasValue?new[]{selection.Value}:Array.Empty<EntityId>()));
            bool groupChanged=!selectedGroup.SetEquals(nextGroup);selectedGroup.Clear();selectedGroup.UnionWith(nextGroup);
            bool dataChanged=!ReferenceEquals(displayedDocument,document);
            if (dataChanged)
            {
            foreach (var id in views.Keys.Where(id => !document.Entities.TryGetValue(id, out var e) || !(e is Road)).ToArray()) { views[id].Dispose(); views.Remove(id); }
            Diagnostic = null;
            ringIds.Clear();foreach(var id in document.Entities.Values.OfType<Junction>().SelectMany(j=>j.Settings.BoundaryDriven?j.OwnedRoads:j.Roundabout?.Sections.Select(s=>s.RoadId)??Array.Empty<EntityId>()))ringIds.Add(id);
            foreach (var road in document.Entities.Values.OfType<Road>())
            {
                if (views.TryGetValue(road.Id, out var existing) && ReferenceEquals(existing.Road, road)) continue;
                if (existing != null) { existing.Dispose(); views.Remove(road.Id); }
                try { views.Add(road.Id, new RoadView(road, RoadGeometry.Build(road), root, frame, picker, asphalt, marking, structureMaterial, !ringIds.Contains(road.Id)));views[road.Id].Visible(!ringIds.Contains(road.Id)); }
                catch (ArgumentException e) { Diagnostic = road.Name + ": " + e.Message; }
            }
            foreach(var id in junctionViews.Keys.Where(id=>!document.Entities.ContainsKey(id)).ToArray()){junctionViews[id].Dispose();junctionViews.Remove(id);}
            var roadData=views.Values.ToDictionary(v=>v.Road.Id,v=>v.Road);
            foreach(var junction in document.Entities.Values.OfType<Junction>())
            {
                if(junctionViews.TryGetValue(junction.Id,out var old)&&ReferenceEquals(old.Junction,junction))continue;
                old?.Dispose();junctionViews.Remove(junction.Id);
                try{junctionViews.Add(junction.Id,new JunctionView(junction,JunctionGeometry.Build(junction,roadData),root,frame,picker,asphalt,marking,handleMaterial,true));}
                catch(ArgumentException e){Diagnostic=e.Message;}
            }
            SynchronizeStructures(document);
            speedSigns.Synchronize(document,views.ToDictionary(p=>p.Key,p=>p.Value.Geometry));traffic.Set(document,views.ToDictionary(p=>p.Key,p=>p.Value.Geometry),junctionViews.ToDictionary(p=>p.Key,p=>p.Value.Geometry));crossings.Set(document,views.ToDictionary(p=>p.Key,p=>p.Value.Geometry));signals.Set(document,crossings.GeometryData);boundaries.Set(document);
            portSnapshot=new RoadPorts(views.Values.Select(v=>v.Road),r=>views[r.Id].Geometry.Axis,preferred:document.Entities.Values.OfType<LaneConnection>(),junctions:document.Entities.Values.OfType<Junction>());
            portOverlay.Set(portSnapshot);
            displayedDocument = document;
            }
            Road selectedData = selection.HasValue && document.Entities.TryGetValue(selection.Value, out var value) ? value as Road : null;
            if (dataChanged || groupChanged || selected != selection || !ReferenceEquals(selectedRoad, selectedData))
            {
                portOverlay.Set(portSnapshot);
                selected = selection; selectedRoad = selectedData; RebuildHandles();
                foreach (var pair in views) pair.Value.Tint(selectedGroup.Contains(pair.Key)||document.Entities.Values.OfType<Junction>().Any(j=>selectedGroup.Contains(j.Id)&&j.Arms.Contains(pair.Key)) ? new Color(1, 1.55f, 1.9f) : Color.white);
                foreach(var pair in junctionViews)pair.Value.Tint(selectedGroup.Contains(pair.Key)?new Color(1,1.55f,1.9f):Color.white);
            }
        }
        public RoadHandle FindHandle(EntityId id) => handles.FirstOrDefault(h => h.TargetId == id);
        public EntityId? PickMovement(EntityId owner,Vector2 screen)
        {
            if(!junctionViews.TryGetValue(owner,out var view))return null;
            double best=7; EntityId? selected=null;
            foreach(var pair in view.Geometry.Paths)
            {
                var samples=pair.Value.Samples;
                for(int i=1;i<samples.Count;i++)
                {
                    var a=camera.WorldToScreenPoint(frame.ToLocal(samples[i-1].Point));var b=camera.WorldToScreenPoint(frame.ToLocal(samples[i].Point));
                    if(a.z<=0||b.z<=0)continue;var delta=(Vector2)(b-a);float t=delta.sqrMagnitude<.001f?0:Mathf.Clamp01(Vector2.Dot(screen-(Vector2)a,delta)/delta.sqrMagnitude);
                    double d=Vector2.Distance(screen,(Vector2)a+delta*t);if(d<best){best=d;selected=pair.Key;}
                }
            }
            return selected;
        }
        public RoadSign AreaSignFor(EntityId id)=>speedSigns.AreaFor(id);
        public JunctionEditHandle FindJunctionHandle(EntityId id)=>junctionControls.Find(id);
        public JunctionEditHandle PickJunctionExit(EntityId owner,Vector2 screen)=>junctionControls.PickExit(owner,screen);
        public RoadPort PickPort(Vector2 screen,bool filterHeight,double height,double tolerance)
        {
            if(portSnapshot==null)return null;
            return portSnapshot.Ports.Where(p=>!p.IsJunctionPort&&!p.IsInternal&&(p.State!=PortState.Connected||selectedGroup.Contains(p.Endpoint.RoadId)||displayedDocument?.Entities.Values.OfType<Junction>().Any(j=>selectedGroup.Contains(j.Id)&&j.Arms.Contains(p.Endpoint.RoadId))==true)&&(!filterHeight||Math.Abs(p.Point.Y-height)<=tolerance))
                .Select(p=>(port:p,screen:camera.WorldToScreenPoint(frame.ToLocal(p.Point)+Vector3.up*0.22f)))
                .Where(p=>p.screen.z>0&&((Vector2)p.screen-screen).sqrMagnitude<=49)
                .OrderBy(p=>((Vector2)p.screen-screen).sqrMagnitude).ThenByDescending(p=>selectedGroup.Contains(p.port.Endpoint.RoadId)).ThenBy(p=>p.port.Endpoint.RoadId)
                .Select(p=>p.port).FirstOrDefault();
        }
        public RoadGeometry GeometryFor(EntityId id) => views.TryGetValue(id, out var view) ? view.Geometry : null;
        public Bounds3? BoundsFor(EntityId id)=>views.TryGetValue(id,out var road)?road.Geometry.Bounds:
            junctionViews.TryGetValue(id,out var junction)?junction.Geometry.Bounds:(Bounds3?)null;
        public EntityId[] QueryLasso(IReadOnlyList<Vector2> polygon,bool filterHeight,double height,double tolerance)
        {
            if(polygon.Count<3)return Array.Empty<EntityId>();
            var shape=polygon.Select(p=>new Point2d(p.x,p.y)).ToArray();var selectedRoads=new List<EntityId>();
            double minX=shape.Min(p=>p.X),maxX=shape.Max(p=>p.X),minY=shape.Min(p=>p.Y),maxY=shape.Max(p=>p.Y);
            foreach(var pair in views)
            {
                var geometry=pair.Value.Geometry;
                for(int i=0;i<geometry.SurfaceTriangles.Count;i+=3)
                {
                    var a=geometry.Vertices[geometry.SurfaceTriangles[i]].Position;var b=geometry.Vertices[geometry.SurfaceTriangles[i+1]].Position;var c=geometry.Vertices[geometry.SurfaceTriangles[i+2]].Position;
                    if(filterHeight && (Math.Min(a.Y,Math.Min(b.Y,c.Y))>height+tolerance || Math.Max(a.Y,Math.Max(b.Y,c.Y))<height-tolerance))continue;
                    var pa=camera.WorldToScreenPoint(frame.ToLocal(a));var pb=camera.WorldToScreenPoint(frame.ToLocal(b));var pc=camera.WorldToScreenPoint(frame.ToLocal(c));
                    if(pa.z<=0||pb.z<=0||pc.z<=0||Math.Max(pa.x,Math.Max(pb.x,pc.x))<minX||Math.Min(pa.x,Math.Min(pb.x,pc.x))>maxX||Math.Max(pa.y,Math.Max(pb.y,pc.y))<minY||Math.Min(pa.y,Math.Min(pb.y,pc.y))>maxY)continue;
                    if(LassoGeometry.IntersectsTriangle(shape,new Point2d(pa.x,pa.y),new Point2d(pb.x,pb.y),new Point2d(pc.x,pc.y))) {selectedRoads.Add(pair.Key);break;}
                }
            }
            foreach(var junction in junctionViews.Values)
            {
                if(filterHeight&&Math.Abs(junction.Junction.Centre.Y-height)>tolerance)continue;
                var outline=junction.Geometry.Vertices.Select(p=>camera.WorldToScreenPoint(frame.ToLocal(p))).ToArray();var tris=junction.Geometry.Triangles;
                for(int i=0;i<tris.Count;i+=3)
                    if(LassoGeometry.IntersectsTriangle(shape,new Point2d(outline[tris[i]].x,outline[tris[i]].y),new Point2d(outline[tris[i+1]].x,outline[tris[i+1]].y),new Point2d(outline[tris[i+2]].x,outline[tris[i+2]].y))){selectedRoads.Add(junction.Junction.Id);break;}
            }
            return selectedRoads.OrderBy(id=>id).ToArray();
        }
        public void Update()
        {
            float radius = 7 * (2 * camera.orthographicSize / Math.Max(1, camera.pixelHeight));
            foreach (var handle in handles)
            {
                handle.View.SetActive(previews.Count == 0 && !ShowLanePorts);
                handle.View.transform.SetPositionAndRotation(frame.ToLocal(handle.DisplayPoint), camera.transform.rotation);
                handle.View.transform.localScale = Vector3.one * radius;
                if (Math.Abs(handle.Radius - radius) < 1e-6) continue;
                handle.Radius = radius;
                picker.Register(handle.TargetId, handle.RoadId, null, PickKind.Handle, Bounds3.Around(handle.DisplayPoint, radius), ray =>
                {
                    var plane = new Plane(camera.transform.forward, frame.ToLocal(handle.DisplayPoint));
                    if (!plane.Raycast(ray, out var distance)) return null;
                    return (ray.GetPoint(distance) - frame.ToLocal(handle.DisplayPoint)).sqrMagnitude <= handle.Radius * handle.Radius ? handle.DisplayPoint : (WorldPoint?)null;
                });
            }
            controlLine.enabled = previews.Count == 0 && !ShowLanePorts;
            portOverlay.Draw(ShowLanePorts,selectedGroup);
            speedSigns.Update(SpeedSignsSelectable,ActiveSpeedSign,LevelViewEnabled,LevelViewHeight);traffic.Update(SpeedSignsSelectable,LevelViewEnabled,LevelViewHeight);crossings.Update(SpeedSignsSelectable,ActiveCrossing,selectedGroup,LevelViewEnabled,LevelViewHeight);signals.Update(SpeedSignsSelectable,SelectedSignals,LevelViewEnabled,LevelViewHeight);boundaries.Update(SpeedSignsSelectable,ActiveBoundary,LevelViewEnabled,LevelViewHeight);
            foreach(var pair in junctionViews)pair.Value.SetPaths(ShowJunctionPaths&&selectedGroup.Contains(pair.Key));
            var activeJunction=selected.HasValue&&junctionViews.TryGetValue(selected.Value,out var active)?active:null;
            junctionControls.Update(activeJunction?.Junction,activeJunction?.Geometry,JunctionControlMode,EditedMovement,!ShowLanePorts&&previews.Count==0&&junctionEditPreviews.Count==0,displayedDocument,LinkingJunctionLanes);
            controlLine.widthMultiplier = radius * 0.12f; previewLine.widthMultiplier = radius * 0.18f;
            UpdateSnapMarker(radius);
            UpdateHeightRuler(radius);
        }
        private void UpdateHeightRuler(float radius)
        {
            HeightLabelPoint = null;
            if (!heightRuler) return;
            heightRuler.positionCount = 0;
            if (selectedRoad == null || !views.TryGetValue(selectedRoad.Id, out var view)) return;
            if(displayedDocument!=null&&JunctionRules.Owner(displayedDocument,selectedRoad.Id)!=null)return;
            double parameter = selectedRoad.Alignment.Segments.Count * 0.5;
            var point = view.Geometry.Axis.PointAt(parameter); SelectedHeightMetres = point.Y;
            if (Math.Abs(point.Y) < 0.1) return;
            var tangent = view.Geometry.Axis.AxisDerivative(parameter); var right = new Vector3d(tangent.Z, 0, -tangent.X).Normalized;
            var section=RoadCrossSection.At(selectedRoad,view.Geometry.Axis.StationAtParameter(parameter),view.Geometry.Axis.Length);
            var offset = (right * (section.Boundaries[section.Boundaries.Length-1] + 3)).AddTo(point);
            HeightLabelPoint = offset;
            var bottom = frame.ToLocal(new WorldPoint(offset.X, 0.05, offset.Z)); var top = frame.ToLocal(offset);
            var tick = camera.transform.right * radius * 0.65f;
            heightRuler.positionCount = 6;
            heightRuler.SetPositions(new[] { bottom-tick, bottom+tick, bottom, top, top-tick, top+tick });
            heightRuler.widthMultiplier = radius * 0.12f;
        }
        private void RebuildHandles()
        {
            foreach (var handle in handles) { picker.Remove(handle.TargetId); Release(handle.View); }
            handles.Clear(); controlLine.positionCount = 0;
            if (selectedRoad == null || !views.TryGetValue(selectedRoad.Id, out var view)) return;
            var polygon = new List<Vector3>();
            for (int i = 0; i < selectedRoad.Alignment.Segments.Count; i++)
            {
                var segment = selectedRoad.Alignment.Segments[i];
                if (i == 0) Add(i, ControlKind.Start, segment.Start, 0);
                if (segment.Kind == SegmentKind.CubicBezier)
                { Add(i, ControlKind.Control1, segment.Control1, 1.0 / 3); Add(i, ControlKind.Control2, segment.Control2, 2.0 / 3); }
                Add(i, ControlKind.End, segment.End, 1);
            }
            controlLine.positionCount = polygon.Count; controlLine.SetPositions(polygon.ToArray());
            void Add(int segment, ControlKind kind, WorldPoint point, double t)
            {
                double height = point.Y + selectedRoad.Elevation.HeightAt(view.Geometry.Axis.StationAtParameter(segment + t)) + 0.18;
                var display = new WorldPoint(point.X, height, point.Z);
                var handle = new RoadHandle(selectedRoad.Id, segment, kind, point, display);
                handle.View = new GameObject(kind.ToString()); handle.View.transform.SetParent(root, false);
                handle.View.AddComponent<MeshFilter>().sharedMesh = handleMesh;
                var renderer = handle.View.AddComponent<MeshRenderer>(); renderer.sharedMaterial = handleMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                handles.Add(handle); polygon.Add(frame.ToLocal(display));
            }
        }
        public void ShowPreview(Road road, RoadGeometry geometry)
            => ShowPreviews(new[] { (road, geometry) });
        public void ShowPreviews(IEnumerable<(Road road, RoadGeometry geometry)> candidates,Color? tint=null)
        {
            ClearPreview();
            var proposed=candidates.ToDictionary(p=>p.road.Id);
            foreach (var item in proposed.Values)
            {
                var preview = new RoadView(item.road, item.geometry, root, frame, picker, asphalt, marking, structureMaterial, false);
                previews.Add(preview); preview.PreviewTint(tint??new Color(0.1f,0.75f,0.25f));
                if (views.TryGetValue(item.road.Id, out var original)) original.Visible(false);
                if(structures.TryGetValue(item.road.Id,out var structure))structure.View.Visible(false);
            }
            var roads=views.Values.Where(v=>!proposed.ContainsKey(v.Road.Id)).Select(v=>v.Road).Concat(proposed.Values.Select(p=>p.road));
            portOverlay.Set(new RoadPorts(roads,r=>proposed.TryGetValue(r.Id,out var preview)?preview.geometry.Axis:views[r.Id].Geometry.Axis,preferred:displayedDocument?.Entities.Values.OfType<LaneConnection>(),junctions:displayedDocument?.Entities.Values.OfType<Junction>()));
        }
        public void ShowJunctionPreview(JunctionProposal proposal)
        {
            ShowPreviews(proposal.Roads.Where(r=>proposal.Junction?.Settings.BoundaryDriven!=true&&proposal.Junction?.Roundabout?.Sections.Any(s=>s.RoadId==r.Id)!=true).Select(r=>(r,RoadGeometry.Build(r,validateGeometry:false))),proposal.Valid?new Color(0.1f,0.75f,0.25f):new Color(1,0.12f,0.08f));
            if(proposal.Junction==null)return;
            if(junctionViews.TryGetValue(proposal.Junction.Id,out var original))original.Visible(false);
            if(structures.TryGetValue(proposal.Junction.Id,out var structure))structure.View.Visible(false);
            var all=views.Values.Where(v=>!proposal.Roads.Any(r=>r.Id==v.Road.Id)).Select(v=>v.Road).Concat(proposal.Roads).ToArray();
            portOverlay.Set(new RoadPorts(all,preferred:displayedDocument?.Entities.Values.OfType<LaneConnection>(),junctions:(displayedDocument?.Entities.Values.OfType<Junction>()??Array.Empty<Junction>()).Where(j=>j.Id!=proposal.Junction.Id).Append(proposal.Junction)));
            if(proposal.Geometry!=null){junctionPreview=new JunctionView(proposal.Junction,proposal.Geometry,root,frame,picker,asphalt,marking,handleMaterial,false);junctionPreview.Tint(proposal.Valid?new Color(0.1f,0.75f,0.25f):new Color(1,0.12f,0.08f),true);}
        }
        public void ShowJunctionEditPreview(JunctionEditPlan plan)
        {
            var updates=plan.Upserts.OfType<Road>().ToDictionary(r=>r.Id);var ring=plan.Upserts.OfType<Junction>().SelectMany(j=>j.Settings.BoundaryDriven?j.OwnedRoads:j.Roundabout?.Sections.Select(s=>s.RoadId)??Array.Empty<EntityId>()).ToHashSet();ShowPreviews(updates.Values.Where(r=>!ring.Contains(r.Id)).Select(r=>(r,RoadGeometry.Build(r))));
            var all=plan.Source.Entities.Values.OfType<Road>().Where(r=>!plan.Deletes.Contains(r.Id)&&!updates.ContainsKey(r.Id)).Concat(updates.Values).ToDictionary(r=>r.Id);
            foreach(var j in plan.Upserts.OfType<Junction>())
            {var view=new JunctionView(j,plan.Geometries[j.Id],root,frame,picker,asphalt,marking,handleMaterial,false);view.Tint(new Color(0.1f,0.75f,0.25f),true);junctionEditPreviews.Add(view);if(junctionViews.TryGetValue(j.Id,out var old))old.Visible(false);if(structures.TryGetValue(j.Id,out var structure))structure.View.Visible(false);}
            foreach(var id in plan.Deletes){if(views.TryGetValue(id,out var deleted))deleted.Visible(false);if(structures.TryGetValue(id,out var structure))structure.View.Visible(false);}
            var changed=plan.Upserts.OfType<Junction>().ToDictionary(j=>j.Id);var junctions=plan.Source.Entities.Values.OfType<Junction>().Where(j=>!changed.ContainsKey(j.Id)).Concat(changed.Values);
            portOverlay.Set(new RoadPorts(all.Values,junctions:junctions));
        }
        public void MarkPreviewPending()
        {
            var color=new Color(1,0.65f,0.12f);foreach(var preview in previews)preview.PreviewTint(color);
            foreach(var view in junctionEditPreviews)view.Tint(color,true);junctionPreview?.Tint(color,true);
        }
        public void ShowInvalid(IEnumerable<WorldPoint> points)
            => ShowGuide(points, new Color(1, 0.2f, 0.15f));
        public void ShowPending(IEnumerable<WorldPoint> points)
            => ShowGuide(points, new Color(1, 0.7f, 0.15f));
        private void ShowGuide(IEnumerable<WorldPoint> points, Color color)
        {
            ClearPreview(); guidePoints = points.ToArray(); var local = guidePoints.Select(frame.ToLocal).ToArray(); previewLine.positionCount = local.Length; previewLine.SetPositions(local);
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", color); previewLine.SetPropertyBlock(block);
        }
        public void ShowSnap(WorldPoint? point, Vector3d? tangent, EntityId? road)
        {
            if (snapRoad != road)
            {
                if (snapRoad.HasValue && views.TryGetValue(snapRoad.Value, out var old)) old.Tint(snapRoad == selected ? new Color(1, 1.3f, 1.5f) : Color.white);
                if (road.HasValue && views.TryGetValue(road.Value, out var next)) next.Tint(new Color(0.65f, 1.8f, 1.7f));
            }
            snapPoint = point; snapTangent = tangent; snapRoad = road;
        }
        private void UpdateSnapMarker(float radius)
        {
            if (!snapMarker || !snapDirection) return;
            snapMarker.positionCount = snapPoint.HasValue ? 17 : 0; snapDirection.positionCount = snapPoint.HasValue && snapTangent.HasValue ? 2 : 0;
            if (!snapPoint.HasValue) return;
            var p = frame.ToLocal(snapPoint.Value) + Vector3.up * 0.2f;
            for (int i = 0; i < 17; i++) { float angle = i * Mathf.PI / 8; snapMarker.SetPosition(i, p + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius); }
            snapMarker.widthMultiplier = radius * 0.18f; snapDirection.widthMultiplier = radius * 0.15f;
            if (snapTangent.HasValue)
            { var t = snapTangent.Value.Normalized; snapDirection.SetPosition(0, p); snapDirection.SetPosition(1, p + new Vector3((float)t.X, (float)t.Y, (float)t.Z) * radius * 5); }
        }
        public void ClearPreview()
        {
            foreach (var preview in previews) preview.Dispose(); previews.Clear();
            junctionPreview?.Dispose();junctionPreview=null;
            foreach(var view in junctionEditPreviews)view.Dispose();junctionEditPreviews.Clear();
            if (previewLine) previewLine.positionCount = 0;
            guidePoints = null;
            foreach(var state in structures.Values)state.View.Visible(true);
            foreach (var view in views.Values) view.Visible(!ringIds.Contains(view.Road.Id));
            foreach(var view in junctionViews.Values)view.Visible(true);
            portOverlay.Set(portSnapshot);
        }
        private void Rebase()
        {
            speedSigns.Rebase();traffic.Rebase();crossings.Rebase();signals.Rebase();boundaries.Rebase();previewSigns?.Rebase();previewTraffic?.Rebase();previewCrossings?.Rebase();previewSignals?.Rebase();previewBoundaries?.Rebase();
            foreach(var state in structures.Values)state.View.Place(frame.ToLocal(state.Anchor));
            foreach (var view in views.Values) view.Rebase(); foreach (var preview in previews) preview.Rebase();
            foreach(var view in junctionViews.Values)view.Rebase();junctionPreview?.Rebase();
            foreach(var view in junctionEditPreviews)view.Rebase();
            if (guidePoints != null && previewLine) previewLine.SetPositions(guidePoints.Select(frame.ToLocal).ToArray());
            // Preserve target IDs while repositioning existing control views.
            controlLine.positionCount = handles.Count;
            for (int i = 0; i < handles.Count; i++) controlLine.SetPosition(i, frame.ToLocal(handles[i].DisplayPoint));
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            frame.OriginChanged -= Rebase; ClearPreview();
            foreach(var state in structures.Values)state.View.Dispose();structures.Clear();
            foreach (var view in views.Values) view.Dispose();
            foreach(var view in junctionViews.Values)view.Dispose();
            junctionControls.Dispose();previewSigns?.Dispose();previewTraffic?.Dispose();previewCrossings?.Dispose();previewSignals?.Dispose();previewBoundaries?.Dispose();if(elementPreviewRoot)UnityEngine.Object.Destroy(elementPreviewRoot);speedSigns.Dispose();traffic.Dispose();crossings.Dispose();signals.Dispose();boundaries.Dispose();
            foreach (var handle in handles) { picker.Remove(handle.TargetId); Release(handle.View); }
            Release(handleMesh);
            if (controlLine) Release(controlLine.gameObject);
            if (previewLine) Release(previewLine.gameObject);
            if (snapMarker) Release(snapMarker.gameObject);
            if (snapDirection) Release(snapDirection.gameObject);
            if (heightRuler) Release(heightRuler.gameObject);
            portOverlay.Dispose();
        }
        private static void Release(UnityEngine.Object owned)
        {
            if (!owned) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(owned);
            else UnityEngine.Object.DestroyImmediate(owned);
        }
        private static Mesh Disc()
        {
            var points = new Vector3[17]; var triangles = new int[48];
            for (int i = 0; i < 16; i++)
            {
                double angle = i * Math.PI / 8; points[i + 1] = new Vector3((float)Math.Cos(angle), (float)Math.Sin(angle), 0);
                triangles[i * 3] = 0; triangles[i * 3 + 1] = (i + 1) % 16 + 1; triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "Road control disc", vertices = points, triangles = triangles }; mesh.RecalculateNormals(); return mesh;
        }
        private sealed class StructureState
        {public object Geometry;public RoadPhysicalProfile Physical;public SupportSolid[] Solids;public RoadStructureView View;public WorldPoint Anchor;}
        private void SynchronizeStructures(MapDocument document)
        {
            var roadGeometry=views.ToDictionary(p=>p.Key,p=>p.Value.Geometry);var nodeGeometry=junctionViews.ToDictionary(p=>p.Key,p=>p.Value.Geometry);
            if(SupportData!=null&&structures.Count==views.Count-ringIds.Count+junctionViews.Count&&structures.All(p=>roadGeometry.TryGetValue(p.Key,out var r)?ReferenceEquals(p.Value.Geometry,r):nodeGeometry.TryGetValue(p.Key,out var n)&&ReferenceEquals(p.Value.Geometry,n)))return;
            SupportData=new RoadSupports(document,roadGeometry,nodeGeometry);var grouped=SupportData.Rows.GroupBy(r=>r.Owner).ToDictionary(g=>g.Key,g=>g.SelectMany(r=>r.Solids).ToArray());var live=new HashSet<EntityId>();
            void Put(EntityId id,object geometry,RoadPhysicalProfile physical,WorldPoint anchor,Func<SupportSolid[],RoadStructureView> create)
            {
                live.Add(id);var solids=grouped.TryGetValue(id,out var found)?found:Array.Empty<SupportSolid>();
                if(structures.TryGetValue(id,out var old)&&ReferenceEquals(old.Geometry,geometry)&&old.Physical.Equals(physical)&&old.Solids.SequenceEqual(solids))return;
                old?.View.Dispose();var view=create(solids);view.Place(frame.ToLocal(anchor));structures[id]=new StructureState{Geometry=geometry,Physical=physical,Solids=solids,View=view,Anchor=anchor};
            }
            foreach(var view in views.Values.Where(v=>!ringIds.Contains(v.Road.Id)))
            {var road=view.Road;var g=view.Geometry;var anchor=g.Axis.Samples[0].Point;Put(road.Id,g,road.Physical,anchor,solids=>new RoadStructureView(road,g,anchor,root,structureMaterial,supports:solids));}
            foreach(var view in junctionViews.Values)
            {var j=view.Junction;var physical=RoadPhysicalProfile.Envelope(j.OwnedRoads.Select(id=>((Road)document.Entities[id]).Physical));Put(j.Id,view.Geometry,physical,j.Centre,solids=>new RoadStructureView(view.Geometry,physical,j.Centre,root,structureMaterial,solids));}
            foreach(var id in structures.Keys.Where(id=>!live.Contains(id)).ToArray()){structures[id].View.Dispose();structures.Remove(id);}
        }
        private sealed class RoadView : IDisposable
        {
            public readonly Road Road;
            public readonly RoadGeometry Geometry;
            private readonly GameObject root;
            private readonly Mesh mesh;
            private readonly MeshRenderer renderer;
            private readonly WorldFrame frame;
            private readonly WorldPicker picker;
            private readonly bool registered;
            private readonly WorldPoint anchor;
            private readonly Vector3[] vertices;
            private readonly int[] triangles;

            public RoadView(Road road, RoadGeometry geometry, Transform parent, WorldFrame frame, WorldPicker picker, Material asphalt, Material marking, Material structureMaterial, bool registered)
            {
                Road = road; Geometry = geometry; this.frame = frame; this.picker = picker; this.registered = registered; anchor = geometry.Axis.Samples[0].Point;
                root = new GameObject(registered ? road.Name : "Road preview"); root.transform.SetParent(parent, false);
                // Use one vertical rendering lift: slope-dependent normal offsets would separate joined end rows.
                vertices = geometry.Vertices.Select(v => new Vector3((float)(v.Position.X - anchor.X), (float)(v.Position.Y - anchor.Y + 0.04), (float)(v.Position.Z - anchor.Z))).ToArray();
                mesh = new Mesh { name = "Road surface", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.vertices = vertices; mesh.normals = geometry.Vertices.Select(v => new Vector3((float)v.Normal.X, (float)v.Normal.Y, (float)v.Normal.Z)).ToArray();
                mesh.uv = geometry.Vertices.Select(v => new Vector2((float)v.U, (float)v.V)).ToArray();
                mesh.colors = geometry.Vertices.Select(v => v.Roadside==LaneKind.Sidewalk||v.Roadside==LaneKind.SharedPath?new Color(0.55f,0.58f,0.58f):v.Roadside==LaneKind.Cycleway?new Color(0.5f,0.2f,0.17f):v.Roadside.HasValue?new Color(0.18f,0.2f,0.21f):v.Separator ? new Color(0.4f,0.65f,0.4f) : Color.white).ToArray();
                triangles = geometry.SurfaceTriangles.ToArray(); mesh.subMeshCount = 2; mesh.SetTriangles(triangles, 0); mesh.SetTriangles(geometry.MarkingTriangles.ToArray(), 1); mesh.RecalculateBounds();
                root.AddComponent<MeshFilter>().sharedMesh = mesh; renderer = root.AddComponent<MeshRenderer>(); renderer.sharedMaterials = new[] { asphalt, marking };
                renderer.shadowCastingMode = registered ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;

                Rebase();
                if (registered) picker.Register(road.Id, road.Id, null, PickKind.Road, geometry.Bounds, Raycast);
            }
            public void Rebase() { if (root) root.transform.position = frame.ToLocal(anchor); }
            public void Visible(bool value) { if (root) root.SetActive(value); }
            public void Tint(Color tint) { if (!renderer) return; var block = new MaterialPropertyBlock(); block.SetColor("_Tint", tint); renderer.SetPropertyBlock(block); }
            public void PreviewTint(Color color) { if (!renderer) return; var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", color); renderer.SetPropertyBlock(block); }
            private WorldPoint? Raycast(Ray ray)
            {
                Vector3 origin = ray.origin - root.transform.position; float nearest = float.PositiveInfinity;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]], edge1 = vertices[triangles[i + 1]] - a, edge2 = vertices[triangles[i + 2]] - a;
                    Vector3 cross = Vector3.Cross(ray.direction, edge2); float determinant = Vector3.Dot(edge1, cross);
                    if (Mathf.Abs(determinant) < 1e-8f) continue;
                    float inverse = 1 / determinant; Vector3 delta = origin - a; float u = Vector3.Dot(delta, cross) * inverse;
                    if (u < 0 || u > 1) continue;
                    Vector3 q = Vector3.Cross(delta, edge1); float v = Vector3.Dot(ray.direction, q) * inverse;
                    if (v < 0 || u + v > 1) continue;
                    float distance = Vector3.Dot(edge2, q) * inverse;
                    if (distance >= 0) nearest = Math.Min(nearest, distance);
                }
                return float.IsPositiveInfinity(nearest) ? (WorldPoint?)null : frame.ToDocument(ray.GetPoint(nearest));
            }
            public void Dispose() { if (registered) picker.Remove(Road.Id); Release(root); Release(mesh); }
        }
    }
}
