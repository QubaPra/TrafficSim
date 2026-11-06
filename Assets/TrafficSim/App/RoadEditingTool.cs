using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Rendering;
using TrafficSim.UnityAdapters;
using UnityEngine;
using EntityId = TrafficSim.Core.EntityId;

namespace TrafficSim.App
{
    public enum RoadToolMode { Select, Straight, Curve, JunctionT }
    [DefaultExecutionOrder(20), RequireComponent(typeof(RoadEditorViewport))]
    public sealed partial class RoadEditingTool : MonoBehaviour
    {
        [SerializeField] private Material asphaltMaterial, markingMaterial, handleMaterial, structureMaterial;
        private RoadEditorApplication app;
        private RoadEditorViewport viewport;
        private RoadRenderWorld rendering;
        private RoadHandle dragHandle;
        private Road original;
        private JunctionProposal junctionProposal;
        private Junction dragJunction;
        private JunctionProposal dockingProposal;
        private JunctionEditHandle junctionControlDrag;
        private Junction junctionControlSource;
        private JunctionEditPlan junctionControlPlan;
        private string junctionControlError;
        private bool junctionControlCommitQueued;
        private long junctionResultGeneration=-1;
        public RoadSign PickedAreaSign=>viewport?.SelectionHit is PickHit hit && hit.Kind==PickKind.Sign ? rendering?.AreaSignFor(hit.TargetId)??(app.Document.Entities.TryGetValue(hit.TargetId,out var value)?value as RoadSign:null):null;
        internal Action<TrafficSim.UnityAdapters.PickHit?,WorldPoint> ElementPlacement { get; set; }
        internal Func<PickHit?,WorldPoint,MapDocument> ElementPreview { get; set; }
        internal PedestrianCrossing CrossingAt(PickHit hit)=>rendering?.CrossingFor(hit.TargetId)??(app.Document.Entities.TryGetValue(hit.TargetId,out var entity)?entity as PedestrianCrossing:null);
        internal TrafficSim.UnityAdapters.PickHit? ElementSelection => viewport?.SelectionHit;
        internal void SelectElement(TrafficSim.UnityAdapters.PickHit hit) => viewport.SelectHit(hit,hit.Point,false);
        internal void ClearElementSelection() => viewport.SelectRoads(Array.Empty<EntityId>(),record:false);
        public int JunctionContextVersion { get; private set; }
        public int SelectedJunctionApproach { get; private set; }
        public string SelectedJunctionPart { get; private set; } = "approach";
        private bool PickJunctionContext()
        {
            var j = SelectedJunction; if (j == null) return false;
            var hovered = viewport.HoveredHit; if (!hovered.HasValue || hovered.Value.OwnerId != j.Id && !j.OwnedRoads.Contains(hovered.Value.OwnerId)) return false;
            if(j.Settings.BoundaryDriven)
            {
                var point=viewport.PointerPoint;
                for(int i=0;i<j.Arms.Count;i++)
                {
                    var portal=j.Settings.Portal(j.Centre,i);var delta=Vector3d.Between(portal,point);var tangent=j.Settings.Outward(i);
                    if(Math.Abs(Vector3d.Dot(delta,tangent))<=1&&delta.HorizontalLength<=j.Settings.HalfWidth+.5){SelectedJunctionApproach=i;SelectedJunctionPart="approach";JunctionContextVersion++;return true;}
                }
            }
            if (ShowJunctionPaths)
            {
                var id=rendering.PickMovement(j.Id,viewport.ScreenPointer);
                if(id.HasValue){EditedJunctionMovement=id;SelectedJunctionPart="movement";JunctionContextVersion++;return true;}
            }
            int approach=j.Arms.ToList().IndexOf(hovered.Value.OwnerId);
            if(approach>=0){SelectedJunctionApproach=approach;SelectedJunctionPart="approach";JunctionContextVersion++;return true;}
            if (j.Roundabout != null)
            {
                var p=viewport.PointerPoint; var curve=new RoundaboutCurve(j.Settings);
                SelectedJunctionPart=curve.Contains(new Point2d(p.X-j.Centre.X,p.Z-j.Centre.Z),0)?"island":"ring"; JunctionContextVersion++;return true;
            }
            return false;
        }
        public JunctionControlMode JunctionControlsMode { get=>rendering?.JunctionControlMode??JunctionControlMode.Approaches;set{if(rendering!=null)rendering.JunctionControlMode=value;} }
        public EntityId? EditedJunctionMovement { get=>rendering?.EditedMovement;set{if(rendering!=null)rendering.EditedMovement=value;} }
        private JunctionSettings previewSettings;
        private WorldPoint? junctionPoint;
        private EntityId junctionId;
        public JunctionSettings JunctionSettings { get; private set; }=new JunctionSettings();
        public int JunctionTemplateIndex { get; private set; }
        public void SetJunctionTemplate(int index)
        {if(Mode!=RoadToolMode.JunctionT)SetMode(RoadToolMode.JunctionT);SetJunctionSettings(JunctionTemplates.CreateBoundary(index,JunctionSettings));JunctionTemplateIndex=index;JunctionControlsMode=JunctionControlMode.Approaches;}
        public bool SetRoundaboutSettings(RoundaboutSettings value)
        {
            var settings=Mode==RoadToolMode.Select?SelectedJunction?.Settings:JunctionSettings;if(settings?.Roundabout==null){Status="Zaznacz rondo.";return false;}
            return SetJunctionSettings(settings.WithRoundabout(value).WithApproaches(settings.Approaches.Select(a=>a.With(distance:Math.Max(a.Distance,value.OuterRadius+12)))));
        }
        public bool RefreshRoundaboutConnectors()=>EditJunction(j=>
        {if(j.Roundabout==null)throw new ArgumentException("Zaznacz rondo.");return JunctionEditing.Rebuild(app.Document,j,j.Settings);},"Regeneruj automatyczne tory ronda");
        public bool SetRoundaboutShape(RoundaboutShape shape)
        {
            if(Mode==RoadToolMode.JunctionT&&JunctionSettings.Roundabout!=null)return SetRoundaboutSettings(JunctionSettings.Roundabout.With(shape:shape));
            return EditJunction(j=>JunctionEditing.SetRoundaboutShape(app.Document,j,shape),"Zmień kształt obwiedni ronda");
        }
        public bool SetRoundaboutLaneChange(EntityId id,bool enabled)=>EditJunction(j=>JunctionEditing.SetRoundaboutLaneChange(app.Document,j,id,enabled),"Zmień blokadę zmiany pasa na obwiedni");
        public bool SetRoundaboutRingLane(EntityId id,int? lane)=>EditJunction(j=>JunctionEditing.SetRoundaboutRingLane(app.Document,j,id,lane),"Zmień jawne podpięcie pasa ronda");
        public bool SetRoundaboutBypass(EntityId approach,bool remove=false)=>EditJunction(j=>JunctionEditing.SetRoundaboutBypass(app.Document,j,approach,remove),remove?"Usuń pas omijający":"Dodaj wydzielony prawoskręt omijający");
        public bool SetRoundaboutControlMode(RoundaboutControlMode mode)
        {
            if(Mode==RoadToolMode.JunctionT&&JunctionSettings.Roundabout!=null)return SetRoundaboutSettings(JunctionSettings.Roundabout.With(controlMode:mode));
            return EditJunction(j=>JunctionEditing.SetRoundaboutControlMode(app.Document,j,mode),"Zmień organizację ruchu na rondzie");
        }
        public bool ShowJunctionPaths { get=>rendering?.ShowJunctionPaths??true;set{if(rendering!=null)rendering.ShowJunctionPaths=value;} }
        public Junction SelectedJunction=>app!=null&&viewport.SelectionHit.HasValue&&app.Document.Entities.TryGetValue(viewport.SelectionHit.Value.OwnerId,out var e)?e as Junction:null;
        public bool JunctionGeometryLocked=>false;
        private LaneEndpoint dragSocket,previousDragTarget;
        private RoadEndpointEditing.EndFrame dragEndFrame;
        private RoadSnapResolver dragResolver;
        private Vector2 dragStartScreen;
        private bool dragMoved;
        private EditorSelection dragOriginalSelection,selectionBefore;
        private bool dragAddSelection,selectionAdd;
        private readonly HashSet<EntityId> dragJointRoads=new HashSet<EntityId>();
        private readonly List<WorldPoint> knots = new List<WorldPoint>();
        private readonly List<EntityId> strokeIds = new List<EntityId>();
        private readonly Dictionary<EntityId, Road> candidates = new Dictionary<EntityId, Road>();
        private readonly List<(Road road, RoadGeometry geometry)> previewGeometry = new List<(Road, RoadGeometry)>();
        private EntityId nextRoadId;
        private Lane[] nextLanes;
        private RoadProfileDefinition nextProfile;
        private int profileRevision;
        public bool AutomaticJunctions {get;private set;}=true;
        public void SetAutomaticJunctions(bool enabled){if(AutomaticJunctions==enabled)return;Cancel();AutomaticJunctions=enabled;}
        public RoadProfileDefinition NewProfile { get; private set; } = RoadProfiles.Create(0);
        private int BuildConfiguration => HashCode.Combine(Placement.Configuration,profileRevision,AutomaticJunctions);
        public void SetNewProfile(RoadProfileDefinition profile)
        {
            NewProfile=profile ?? throw new ArgumentNullException(nameof(profile)); profileRevision++; previousPoint=null;
            if(knots.Count>0) { nextProfile=NewProfile.Instantiate(); nextLanes=nextProfile.Lanes.ToArray(); }
        }
        public void SetUniformNewWidth(double width)
        {
            LaneWidth=width;
            SetNewProfile(new RoadProfileDefinition(NewProfile.Name,NewProfile.Lanes.Select(l=>l.IsMotorLane?l.WithWidth(width):l),NewProfile.Relations,NewProfile.Anchor,NewProfile.Offset,NewProfile.LeftMarking));
        }
        private MapDocument baseDocument;
        private BuildAttachment? firstBuildAttachment, pendingBuildAttachment;
        private WorldPoint? pendingPoint, previousPoint;
        private double previousWidth, previousHeight;
        private bool previousShared;
        private TangentMode previousConstraint;
        private readonly RoadPreviewValidator validator = new RoadPreviewValidator();
        private enum CommitKind { None, Build, Drag }
        private CommitKind queuedCommit;
        private long commitGeneration, shownGeneration = -1;
        private WorldPoint[] guide = Array.Empty<WorldPoint>();
        private SnapKey? previousSnap;
        private int previousConfiguration;
        private int queuedConfiguration;
        private Vector3d? continuationTangent;
        public RoadPlacement Placement { get; private set; }
        public bool Continuing { get; private set; }
        public RoadSupports Supports=>rendering?.SupportData;
        public string SupportDiagnostic=>rendering?.SupportDiagnostic;
        public WorldPoint? HeightLabelPoint => rendering?.HeightLabelPoint;
        public double SelectedHeightMetres => rendering?.SelectedHeightMetres ?? 0;
        public RoadPreviewState PreviewState =>HasRoundaboutConversion?validator.State:Mode==RoadToolMode.JunctionT?junctionProposal==null?RoadPreviewState.None:junctionProposal.Valid?RoadPreviewState.Valid:RoadPreviewState.Invalid:
            junctionControlDrag!=null?validator.State:
            dragJunction!=null?dockingProposal==null?RoadPreviewState.None:dockingProposal.Valid?RoadPreviewState.Valid:RoadPreviewState.Invalid:validator.State;
        public bool HasPreviewWarning => !HasRoundaboutConversion && validator.State == RoadPreviewState.Valid && !string.IsNullOrEmpty(validator.Result?.Warning);
        public string PreviewDiagnostic { get; private set; } = "";
        public RoadToolMode Mode { get; private set; }
        public double EndHeight { get; set; }
        public double LaneWidth { get; set; } = 3.5;
        public string Status { get; private set; } = "Wybierz narzędzie drogi lub zaznacz obiekt.";
        private readonly List<Vector2> lasso=new List<Vector2>();
        private PickHit? clickHit; private WorldPoint clickPoint; private MapDocument selectionDocument;
        public IReadOnlyList<Vector2> LassoPoints=>lasso;
        public IReadOnlyList<Road> SelectedRoads => app==null?Array.Empty<Road>():viewport.SelectedRoadIds.Where(id=>app.Document.Entities.ContainsKey(id)).Select(id=>app.Document.Entities[id]).OfType<Road>().ToArray();
        public Road SelectedRoad => app != null && viewport.SelectionHit.HasValue &&
            app.Document.Entities.TryGetValue(viewport.SelectionHit.Value.OwnerId, out var entity) ? entity as Road : null;

        private void Start()
        {
            app = GetComponent<RoadEditorApplication>(); viewport = GetComponent<RoadEditorViewport>();
            if (!asphaltMaterial || !markingMaterial || !handleMaterial)
            { Debug.LogError("Road tool materials are missing.", this); enabled = false; return; }
            rendering = new RoadRenderWorld(viewport.WorldRoot, viewport.Frame, viewport.Picker, viewport.Camera, asphaltMaterial, markingMaterial, handleMaterial, structureMaterial);
            Placement = new RoadPlacement(viewport, rendering);
            dragResolver=new RoadSnapResolver(viewport.Camera,viewport.Frame);
            viewport.ManagedSelection=true;
        }
        private void OnDisable() => Cancel();
        private void OnDestroy() { validator.Dispose(); rendering?.Dispose(); }
        public void ToggleMode(RoadToolMode requested) => SetMode(Mode == requested ? RoadToolMode.Select : requested);
        public void ReportStatus(string message)=>Status=message;
        public bool SetJunctionSettings(JunctionSettings settings)
        {
            try
            {
                if(Mode==RoadToolMode.Select&&SelectedJunction!=null)
                {
                    var source=SelectedJunction;var arms=source.Arms.Take(settings.Approaches.Count).Concat(Enumerable.Range(0,Math.Max(0,settings.Approaches.Count-source.Arms.Count)).Select(_=>EntityId.New())).ToArray();
                    var plan=settings.BoundaryDriven&&source.Roundabout!=null?JunctionEditing.ReconfigureRoundabout(app.Document,source,settings,arms):JunctionEditing.Rebuild(app.Document,source,settings,armIds:arms);
                    return PublishJunctionEdit(plan,"Zmień wloty i połączone drogi");
                }
                JunctionSettings=settings;junctionPoint=null;return true;
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        public bool SetJunctionMovement(EntityId movement,bool enabled)
        {
            if(SelectedJunction==null)return false;
            try{return PublishJunction(JunctionGenerator.SetMovement(app.Document,SelectedJunction,movement,enabled),"Zmień dozwolony przejazd");}
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        private bool EditJunction(Func<Junction,JunctionEditPlan> edit,string description)
        {if(SelectedJunction==null){Status="Zaznacz skrzyżowanie.";return false;}try{return PublishJunctionEdit(edit(SelectedJunction),description);}catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}}
        public bool AddJunctionApproach(JunctionApproach approach,bool spread=false)=>EditJunction(j=>JunctionEditing.AddApproach(app.Document,j,approach,spread),spread?"Dodaj wlot i rozsuń skrzyżowanie":"Dodaj wlot");
        public bool RemoveJunctionApproach(int index)=>EditJunction(j=>JunctionEditing.RemoveApproach(app.Document,j,index),"Usuń wlot i odłącz zależności");
        public bool SetJunctionCorner(EntityId from,EntityId to,Point2d? first=null,Point2d? second=null,bool reset=false)=>EditJunction(j=>JunctionEditing.SetCorner(app.Document,j,from,to,first,second,reset),"Zmień narożnik i obrys");
        public bool AddJunctionMovement(EntityId from,EntityId to)=>EditJunction(j=>JunctionEditing.AddMovement(app.Document,j,from,to),"Połącz pasy wewnątrz węzła");
        public bool ResetJunctionPath(EntityId id)=>EditJunction(j=>JunctionEditing.SetPath(app.Document,j,id,null,true),"Przywróć automatyczny tor");
        public bool InsertJunctionPathPoint(EntityId id)=>EditJunction(j=>JunctionEditing.InsertPathKnot(app.Document,j,id),"Dodaj punkt toru");
        public bool CompactJunction()=>EditJunction(j=>JunctionEditing.Rebuild(app.Document,j,j.Settings.WithApproaches(j.Settings.Approaches.Select(a=>a.With(length:JunctionApproach.SocketLength)))),"Skróć wloty do przekrojów przyłączeniowych");
        public bool SetJunctionIsland(JunctionIsland island)=>EditJunction(j=>JunctionEditing.SetIsland(app.Document,j,island),"Zmień wyspę i dostępne przejazdy");
        public bool RemoveJunctionIsland(EntityId id)=>EditJunction(j=>JunctionEditing.SetIsland(app.Document,j,null,id),"Usuń wyspę");
        public bool RouteJunctionMovementAroundIslands(EntityId id)=>EditJunction(j=>JunctionEditing.RouteAroundIslands(app.Document,j,id),"Poprowadź i włącz tor omijający wyspy");
        public bool InsertJunctionIslandVertex(EntityId id,int index)=>EditJunction(j=>
        {
            var island=j.Islands.Single(i=>i.Id==id);var points=island.Contour.ToList();var a=points[index];var b=points[(index+1)%points.Count];points.Insert(index+1,new Point2d((a.X+b.X)/2,(a.Y+b.Y)/2));return JunctionEditing.SetIsland(app.Document,j,island.With(contour:points));
        },"Dodaj punkt konturu wyspy");
        public bool RemoveJunctionIslandVertex(EntityId id,int index)=>EditJunction(j=>
        {var island=j.Islands.Single(i=>i.Id==id);return JunctionEditing.SetIsland(app.Document,j,island.With(contour:island.Contour.Where((_,i)=>i!=index)));},"Usuń punkt konturu wyspy");
        private bool PublishJunctionEdit(JunctionEditPlan plan,string description)
        {
            if(!ReferenceEquals(plan.Source,app.Document))throw new InvalidOperationException("Mapa zmieniła się. Ponów edycję.");
            RoadClearance.ValidatePlan(plan);
            var edits=plan.Deletes.Select(EntityEdit.Delete).Concat(plan.Upserts.Select(e=>app.Document.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e))).ToArray();
            Cancel();app.History.Execute(description,edits,app.Document.Revision);viewport.SelectRoads(new[]{plan.Junction.Id},plan.Junction.Id,plan.Junction.Centre,false);Status=plan.Summary;return true;
        }
        private bool PublishJunction(JunctionProposal plan,string description)
        {
            if(!plan.Valid){Status=plan.Error;return false;}
            if(!ReferenceEquals(plan.Source,app.Document))throw new InvalidOperationException("Mapa zmieniła się. Ponów ustawienie T.");
            var junction=plan.Junction;
            if(junction.Roundabout!=null&&junction.Controls.Count==0&&junction.Settings.Roundabout.ControlMode==RoundaboutControlMode.Signs)
            {
                var yields=junction.Arms.Where(a=>plan.Roads.Any(r=>r.Id==a&&r.Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment)))
                    .Select(a=>new JunctionControl(EntityId.New(),a,null,JunctionPriority.Yield));
                junction=junction.WithControls(yields);
            }
            var edits=RoadEdits(plan.Roads,Array.Empty<EntityId>(),junction).Concat(new[]{app.Document.Entities.ContainsKey(junction.Id)?EntityEdit.Update(junction):EntityEdit.Create(junction)}).ToList();
            if(junction.Roundabout!=null&&junction.Settings.Roundabout.ControlMode==RoundaboutControlMode.Signals)
            {
                var group=new SignalGroup(EntityId.New(),"Sygnalizacja ronda",SignalKind.Vehicle,SignalAspect.Green);
                edits.Add(EntityEdit.Create(group));
                foreach(var arm in junction.Arms)
                {
                    var road=plan.Roads.FirstOrDefault(r=>r.Id==arm);
                    if(road!=null&&road.Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment))
                        edits.Add(EntityEdit.Create(new SignalHead(EntityId.New(),SignalKind.Vehicle,arm,0,group.Id,SignalAspect.Green)));
                }
            }
            var entities=edits.ToArray();
            Cancel();app.History.Execute(description,entities,app.Document.Revision);viewport.SelectRoads(new[]{junction.Id},junction.Id,junction.Centre,false);
            Status=plan.ChangeSummary??"Skrzyżowanie · zewnętrzne zaczepy służą do podłączania dróg. Ctrl+Z: cofnij.";return true;
        }
        public bool SplitSelected()
        {
            if(SelectedRoads.Count!=1||SelectedRoad==null||!viewport.SelectionPoint.HasValue){Status="Zaznacz jeden odcinek w miejscu podziału.";return false;}
            try
            {var road=SelectedRoad;var axis=AlignmentTable.Build(road.Alignment,road.Elevation);return ApplyTopology(RoadTopologyEditing.Split(app.Document,road.Id,axis.StationAtParameter(axis.NearestParameter(viewport.SelectionPoint.Value))),"Podziel drogę");}
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        public bool MergeSelected()
        {
            if(SelectedRoads.Count!=2){Status="Zaznacz dwa odcinki, używając Shift.";return false;}
            try{var first=SelectedRoad??SelectedRoads[0];return ApplyTopology(RoadTopologyEditing.Merge(app.Document,first.Id,SelectedRoads.First(r=>r.Id!=first.Id).Id),"Scal drogi");}
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        private bool ApplyTopology(RoadTopologyChange plan,string description)
        {
            if(!plan.IsCurrent(app.Document))throw new InvalidOperationException("Mapa zmieniła się. Ponów operację.");
            var point=viewport.SelectionPoint;Cancel();
            var edits=plan.Deletes.Select(EntityEdit.Delete).Concat(plan.Upserts.Select(e=>app.Document.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)));
            app.History.Execute(description,edits,app.Document.Revision);viewport.SelectRoads(plan.Selection,plan.Selection[0],point,false);Status=description+" · zachowano geometrię i odniesienia. Ctrl+Z cofa całą operację.";return true;
        }
        public void SetMode(RoadToolMode mode)
        {
            ElementPlacement=null; ElementPreview=null;rendering?.ShowElementPreview(null,null); Cancel(); Mode = mode;
            if(mode==RoadToolMode.JunctionT)junctionId=EntityId.New();
            if (mode == RoadToolMode.Select) Placement?.ClearLocks();
            Status = mode==RoadToolMode.JunctionT?"Węzeł · wybierz szablon i kliknij wolne miejsce. Esc: wybierz.":mode == RoadToolMode.Select ? "Wybierz · Shift+klik/obrys: dodaj. Shift+kotwica: wspólne przesunięcie." :
                mode == RoadToolMode.Curve ? "Krzywa · klikaj kolejne punkty; kliknięcie istniejącego punktu lub drogi kończy ciąg." : "Prosta · wskaż początek i koniec.";
        }
        public void Cancel()
        {
            if(conversionSource!=null)RoundaboutConversionVersion++;
            conversionSource=null;conversionPlan=null;conversionResult=-1;
            CancelSelectionGesture();
            junctionProposal=null;junctionPoint=null;previewSettings=null;
            dragJunction=null;dockingProposal=null;
            junctionControlDrag=null;junctionControlSource=null;junctionControlPlan=null;junctionControlError=null;
            junctionControlCommitQueued=false;junctionResultGeneration=-1;
            knots.Clear(); strokeIds.Clear(); candidates.Clear(); previewGeometry.Clear();
            dragHandle = null; original = null; baseDocument = null; previousPoint = null;
            dragSocket=null;previousDragTarget=null;dragEndFrame=null;dragMoved=false;dragResolver?.Reset();dragJointRoads.Clear();dragOriginalSelection=null;
            pendingPoint = null; firstBuildAttachment = null; pendingBuildAttachment = null;
            if (viewport) viewport.IsSceneDragActive = false;
            validator.Cancel(); queuedCommit = CommitKind.None; shownGeneration = -1;
            Placement?.Reset(); continuationTangent = null; Continuing = false; PreviewDiagnostic = "";
            rendering?.ClearPreview();
        }
        private bool Pressed(string action) => viewport.Input.FindAction(action, true).WasPressedThisFrame();
        private void Update()
        {
            if (rendering == null || viewport.Input == null) return;
            rendering.ActiveBoundary=PickedBoundary?.Id;rendering.SelectedSignals=signalSelection;rendering.ActiveCrossing=PickedCrossing?.Id??activeCrossing;rendering.SpeedSignsSelectable=Mode==RoadToolMode.Select;rendering.LevelViewEnabled=viewport.LevelViewEnabled;rendering.LevelViewHeight=viewport.LevelViewHeight;rendering.ActiveSpeedSign=PickedAreaSign?.Id??PickedSpeedSign?.Id??activeSpeedSign;
            rendering.LinkingJunctionLanes=junctionControlDrag?.Kind==JunctionHandleKind.LaneEntry;
            rendering.ShowLanePorts=Mode!=RoadToolMode.Select || dragHandle!=null || junctionControlDrag!=null;
            rendering.Synchronize(app.Document, viewport.SelectionHit?.OwnerId,viewport.SelectedRoadIds); rendering.Update();
            if (!Application.isFocused) { Cancel(); return; }
            if (baseDocument != null && !ReferenceEquals(baseDocument, app.Document))
            { Cancel(); Status = "Dokument zmienił się. Ponów operację."; }
            if(HasRoundaboutConversion)UpdateRoundaboutConversion();
            if (viewport.Panel && viewport.Panel.TextEntryFocused)
            {
                if (dragHandle != null||junctionControlDrag!=null) Cancel();
                else if (queuedCommit != CommitKind.None) { validator.Cancel(); queuedCommit = CommitKind.None; previousPoint = null; rendering.ClearPreview(); }
                return;
            }
            if (Pressed("StraightRoad")) ToggleMode(RoadToolMode.Straight);
            if (Pressed("CurvedRoad")) ToggleMode(RoadToolMode.Curve);
            if (Pressed("Cancel")) { SetMode(RoadToolMode.Select); return; }
            if (Pressed("Undo")) { Cancel(); if (app.History.CanUndo) app.History.Undo(); return; }
            if (Pressed("Redo")) { Cancel(); if (app.History.CanRedo) app.History.Redo(); return; }
            if(HasRoundaboutConversion)return;
            if (Pressed("ContinueRoad")) ContinueFromSelection();
            if(junctionControlDrag!=null){DragJunctionControl(viewport.Panel&&viewport.Panel.IsPointerOverUI(viewport.ScreenPointer));return;}
            if(Mode==RoadToolMode.JunctionT)
            {
                bool over=viewport.Panel&&viewport.Panel.IsPointerOverUI(viewport.ScreenPointer);if(over)return;
                if(!viewport.TryPointOnPlane(viewport.ScreenPointer,JunctionSettings.Height,out var placePoint))return;
                if(viewport.SnapEnabled&&!viewport.SnapSuppressed)placePoint=new WorldPoint(Math.Round(placePoint.X/viewport.SnapSpacing)*viewport.SnapSpacing,JunctionSettings.Height,Math.Round(placePoint.Z/viewport.SnapSpacing)*viewport.SnapSpacing);
                if(!junctionPoint.HasValue||!junctionPoint.Value.Equals(placePoint)||!ReferenceEquals(previewSettings,JunctionSettings)||junctionProposal!=null&&!ReferenceEquals(junctionProposal.Source,app.Document))
                {
                    junctionPoint=placePoint;previewSettings=JunctionSettings;junctionProposal=JunctionGenerator.Create(app.Document,placePoint,JunctionSettings,id:junctionId,spatial:viewport.Roads);
                    rendering.ShowJunctionPreview(junctionProposal);PreviewDiagnostic=junctionProposal.Error??"Można wstawić T.";
                }
                if(viewport.PointerPressed&&junctionProposal?.Valid==true)
                {var plan=junctionProposal;if(PublishJunction(plan,"Wstaw skrzyżowanie")){Mode=RoadToolMode.Select;}}
                return;
            }
            if (knots.Count > 0)
            {
                var delta = Vector3d.Between(knots[knots.Count - 1], previousPoint ?? viewport.PointerPoint);
                if (Pressed("LockAngle")) { if (!Placement.AngleLocked) Placement.AngleDegrees = Math.Atan2(delta.Z, delta.X) * 180 / Math.PI; Placement.AngleLocked = !Placement.AngleLocked; previousPoint = null; }
                if (Pressed("LockLength")) { if (!Placement.LengthLocked) Placement.LengthMetres = Math.Max(0.1, delta.HorizontalLength); Placement.LengthLocked = !Placement.LengthLocked; previousPoint = null; }
            }
            if (TickPreview()) return;
            if (queuedCommit != CommitKind.None) return;
            bool overUi = viewport.Panel && viewport.Panel.IsPointerOverUI(viewport.ScreenPointer);
            if(ElementPlacement!=null)
            {
                var preview=!overUi&&viewport.HasPointer?ElementPreview?.Invoke(viewport.HoveredHit,viewport.PointerPoint):null;
                rendering.ShowElementPreview(preview,app.Document);
                if(!overUi&&viewport.PointerPressed)ElementPlacement(viewport.HoveredHit,viewport.PointerPoint);
                if(ElementPlacement==null)rendering.ShowElementPreview(null,null);
                return;
            }
            rendering.ShowElementPreview(null,null);
            if (dragHandle != null) { Drag(overUi); return; }
            if (Mode == RoadToolMode.Select)
            {
                if(selectionDocument!=null)
                {
                    if(!ReferenceEquals(selectionDocument,app.Document)){CancelSelectionGesture();return;}
                    if(viewport.PointerReleased)FinishSelection(viewport.ScreenPointer,overUi);
                    else if(viewport.PointerHeld)TraceSelection(viewport.ScreenPointer);
                    return;
                }
                if (!overUi && Pressed("InsertKnot")) EditJoin(false);
                if (!overUi && Pressed("Delete")){var sign=PickedSpeedSign;if(PickedAreaSign is RoadSign areaSign){Cancel();app.History.Execute("Usuń znak obszarowy",new[]{EntityEdit.Delete(areaSign.Id)},app.Document.Revision);}else if(PickedBoundary is TrafficBoundary boundary)RemoveBoundary(boundary.Id);else if(PickedSignal is SignalHead signal)RemoveSignals(signalSelection.Contains(signal.Id)?signalSelection:new[]{signal.Id});else if(PickedCrossing is PedestrianCrossing crossing)RemoveCrossing(crossing.Id);else if(sign!=null)RemoveSpeedSign(sign.Id);else if(PickedTrafficControl is CompiledJunctionControl control)SetJunctionControl(control.Approach,control.Rule?.Lane,JunctionPriority.Unspecified,null,0);else if(viewport.SelectionHit?.Kind==PickKind.Sign||viewport.SelectionHit?.Kind==PickKind.Crossing||viewport.SelectionHit?.Kind==PickKind.Signal||viewport.SelectionHit?.Kind==PickKind.Boundary)Status="Znak już nie istnieje. Wybierz ponownie.";else EditJoin(true);}
                if(viewport.PointerPressed&&!overUi)
                {
                    if(viewport.HoveredHit?.Kind==PickKind.Sign||viewport.HoveredHit?.Kind==PickKind.Crossing||viewport.HoveredHit?.Kind==PickKind.Signal||viewport.HoveredHit?.Kind==PickKind.Boundary){BeginSelection(viewport.ScreenPointer,viewport.HoveredHit,viewport.PointerPoint);return;}
                    var junctionHandle=viewport.HoveredHit?.Kind==PickKind.Handle?rendering.FindJunctionHandle(viewport.HoveredHit.Value.TargetId):null;
                    if(junctionHandle!=null){BeginJunctionControl(junctionHandle);return;}
                    if(PickJunctionContext())return;
                    var handle=viewport.HoveredHit?.Kind==PickKind.Handle?rendering.FindHandle(viewport.HoveredHit.Value.TargetId):null;
                    var port=rendering.PickPort(viewport.ScreenPointer,false,viewport.ActiveHeight,viewport.PickHeightTolerance);
                    if(port!=null&&viewport.HoveredHit.HasValue&&viewport.Camera.WorldToScreenPoint(viewport.Frame.ToLocal(port.Point)).z>
                        viewport.Camera.WorldToScreenPoint(viewport.Frame.ToLocal(viewport.HoveredHit.Value.Point)).z+0.5f)port=null;
                    if(port!=null && (handle==null||handle.Kind==ControlKind.Start||handle.Kind==ControlKind.End))
                    {
                        var road=(Road)app.Document.Entities[port.Endpoint.RoadId];
                        int index=port.Endpoint.End==RoadEnd.Start?0:road.Alignment.Segments.Count-1;
                        var axisControl=port.Endpoint.End==RoadEnd.Start?road.Alignment.Segments[index].Start:road.Alignment.Segments[index].End;
                        var visual=new WorldPoint(port.Point.X,port.Point.Y+0.22,port.Point.Z);
                        BeginDrag(new RoadHandle(road.Id,index,port.Endpoint.End==RoadEnd.Start?ControlKind.Start:ControlKind.End,axisControl,visual),port.Endpoint);
                    }
                    else if(handle!=null)BeginDrag(handle,null);
                    else BeginSelection(viewport.ScreenPointer,viewport.HoveredHit,viewport.PointerPoint);
                }
                return;
            }
            if (!viewport.HasPointer || overUi) return;
            BuildAttachment? target = Placement.Resolve(app.Document, knots, EndHeight, NewProfile, continuationTangent ?? firstBuildAttachment?.Tangent, out WorldPoint point);
            if (knots.Count == 0)
            {
                if (!viewport.PointerPressed) return;
                try { RoadAuthoring.ValidateParameters(LaneWidth, EndHeight); }
                catch (ArgumentException e) { Status = e.Message; return; }
                knots.Add(target?.Point ?? new WorldPoint(point.X, viewport.ActiveHeight, point.Z));
                firstBuildAttachment = target; baseDocument = app.Document; PrepareNext();
                Status = "Wskaż następny punkt. N / Esc kończy prowadzenie krzywej.";
                return;
            }
            if (target.HasValue && Vector3d.Between(point, knots[knots.Count - 1]).Length < 0.01)
            {
                if (viewport.PointerPressed) SetMode(RoadToolMode.Select);
                else { candidates.Clear(); previewGeometry.Clear(); rendering.ClearPreview(); if (validator.State != RoadPreviewState.None) validator.Cancel(); previousPoint = null; Status = "Kliknij kolejny punkt albo kliknij tu ponownie, aby zakończyć."; }
                return;
            }
            if (!previousPoint.HasValue || !previousPoint.Value.Equals(point) || previousWidth != LaneWidth || previousHeight != EndHeight ||
                !Nullable.Equals(previousSnap, Placement.Current?.Key) || previousConfiguration != BuildConfiguration)
                PreviewNew(point, target);
            if (viewport.PointerPressed)
            {
                QueueCommit(CommitKind.Build);
            }
        }
        public void BeginSelection(Vector2 screen,PickHit? hit,WorldPoint point)
        {
            if(Mode!=RoadToolMode.Select)return;
            lasso.Clear();lasso.Add(screen);clickHit=hit;clickPoint=point;selectionDocument=app.Document;
            selectionBefore=viewport.Selection;selectionAdd=viewport.Input.FindAction("Boost").IsPressed();
            viewport.SelectionGestureActive=true;viewport.IsSceneDragActive=true;
        }
        public void TraceSelection(Vector2 screen)
        {
            if(selectionDocument==null||lasso.Count==0||(screen-lasso[lasso.Count-1]).sqrMagnitude<9)return;
            if(lasso.Count>=256)for(int i=lasso.Count-2;i>0;i-=2)lasso.RemoveAt(i);
            lasso.Add(screen);
        }
        public void FinishSelection(Vector2 screen,bool cancel=false)
        {
            if(selectionDocument==null)return;
            if(cancel||!ReferenceEquals(selectionDocument,app.Document)){CancelSelectionGesture();return;}
            try
            {
                TraceSelection(screen);
                bool area=lasso.Count>=3 && lasso.Any(p=>(p-lasso[0]).sqrMagnitude>36);
                if(area)
                {
                    var ids=rendering.QueryLasso(lasso,viewport.LevelViewEnabled,viewport.LevelViewHeight,RoadEditorViewport.LevelViewTolerance);
                    WorldPoint? focus=null;
                    if(ids.Length>0)
                    {
                        var bounds=ids.Select(rendering.BoundsFor).Where(b=>b.HasValue).Select(b=>b.Value).ToArray();
                        if(bounds.Length>0)focus=new WorldPoint((bounds.Min(b=>b.Min.X)+bounds.Max(b=>b.Max.X))/2,(bounds.Min(b=>b.Min.Y)+bounds.Max(b=>b.Max.Y))/2,(bounds.Min(b=>b.Min.Z)+bounds.Max(b=>b.Max.Z))/2);
                    }
                    var chosen=selectionAdd?selectionBefore.Roads.Concat(ids).Distinct().ToArray():ids;
                    viewport.SelectRoads(chosen,ids.Length>0?(EntityId?)ids[0]:selectionAdd?selectionBefore.Active:null,focus??selectionBefore.Point);
                    Status=$"Zaznaczono {chosen.Length} odc.";
                }
                else if(selectionAdd)viewport.SelectRoads(selectionBefore.Roads.Concat(clickHit.HasValue?new[]{clickHit.Value.OwnerId}:Array.Empty<EntityId>()),clickHit?.OwnerId??selectionBefore.Active,clickPoint);
                else viewport.SelectHit(clickHit,clickPoint);
            }
            finally{CancelSelectionGesture();}
        }
        private void CancelSelectionGesture()
        {lasso.Clear();selectionDocument=null;selectionBefore=null;if(viewport){viewport.SelectionGestureActive=false;viewport.IsSceneDragActive=false;}}
        private void PrepareNext()
        {
            nextRoadId = EntityId.New(); nextProfile=NewProfile.Instantiate(); nextLanes = nextProfile.Lanes.ToArray();
            previousPoint = null; previousSnap = null; candidates.Clear(); previewGeometry.Clear(); rendering.ClearPreview();
            validator.Cancel(); queuedCommit = CommitKind.None; shownGeneration = -1; Placement.Reset();
        }
        private void PreviewNew(WorldPoint point, BuildAttachment? target)
        {
            previousPoint = point; previousWidth = LaneWidth; previousHeight = EndHeight;
            previousSnap = Placement.Current?.Key; previousConfiguration = BuildConfiguration;
            pendingPoint = point; pendingBuildAttachment = target;
            var document = baseDocument; var points = knots.ToArray(); var ids = strokeIds.ToArray();
            var id = nextRoadId; var lanes = nextLanes.ToArray(); var profile=nextProfile;var physical=NewPhysicalProfile;
            bool curve = Mode == RoadToolMode.Curve;
            var first = CopyTangent(firstBuildAttachment); var end = CopyTangent(target);
            var tangent = Placement.TangentSnapping ? continuationTangent : null;
            RequestPreview(ct => RoadBuildProposal.Stroke(document, points, ids, id, lanes, point, curve, first, end, tangent, ct, profile,physical,true),
                points.Concat(new[] { point }).ToArray(), Placement.Warning,()=>
                {
                    var a=points[points.Length-1];var start=new WorldPoint(a.X,0,a.Z);var finish=new WorldPoint(point.X,0,point.Z);
                    var segment=AlignmentSegment.Bezier(start,((first?.Tangent??Vector3d.Between(start,finish).Normalized)*(Vector3d.Between(start,finish).HorizontalLength/3)).AddTo(start),
                        ((end?.Tangent??Vector3d.Between(start,finish).Normalized)*(-Vector3d.Between(start,finish).HorizontalLength/3)).AddTo(finish),finish);
                    return new[]{profile.Apply(RoadAuthoring.Segment(id,"Podgląd drogi",segment,lanes,a.Y,point.Y))};
                },automaticJunctions:AutomaticJunctions);
        }
        private BuildAttachment? CopyTangent(BuildAttachment? value) => !value.HasValue ? null :
            new BuildAttachment(value.Value.Point, value.Value.RoadId, value.Value.Parameter, Placement.TangentSnapping ? value.Value.Tangent : null, value.Value.LaneId, value.Value.AnchorPoint);
        public void ContinueFromSelection()
        {
            var road = SelectedRoad;
            if(road==null&&SelectedJunction!=null)
                road=SelectedJunction.Arms.Select(id=>(Road)app.Document.Entities[id]).OrderBy(r=>Vector3d.Between(new RoadEndpointEditing.EndFrame(r,RoadEnd.End).Point,viewport.SelectionPoint??SelectedJunction.Centre).Length).First();
            if (road == null) { Status = "Zaznacz drogę blisko końca, od którego chcesz kontynuować."; return; }
            AlignmentTable axis;
            try{axis=AlignmentTable.Build(road.Alignment,road.Elevation);}
            catch(ArgumentException e){Status=e.Message;return;}
            var selected = viewport.SelectionPoint ?? axis.PointAt(road.Alignment.Segments.Count);
            bool atStart = JunctionRules.Owner(app.Document,road.Id)==null&&Vector3d.Between(selected, axis.PointAt(0)).Length < Vector3d.Between(selected, axis.PointAt(road.Alignment.Segments.Count)).Length;
            double parameter = atStart ? 0 : road.Alignment.Segments.Count; var point = axis.PointAt(parameter);
            var direction = LanePortPlacement.Direction(axis.AxisDerivative(parameter), atStart, true);
            SetMode(RoadToolMode.Curve); Continuing = true; continuationTangent = direction;
            SetNewProfile(RoadProfiles.Continuation(road,atStart,axis.Length));
            SetNewPhysicalProfile(road.Physical);
            LaneWidth = road.Lanes.FirstOrDefault(l=>l.IsMotorLane)?.WidthMetres.Value ?? 3.5; EndHeight = point.Y; knots.Add(point);
            firstBuildAttachment = new BuildAttachment(point, road.Id, parameter, direction);
            baseDocument = app.Document; PrepareNext(); Status = "Kontynuacja · wskaż następny punkt.";
        }
        private void BeginDrag(RoadHandle handle,LaneEndpoint socket)
        {
            original=(Road)app.Document.Entities[handle.RoadId];baseDocument=app.Document;dragHandle=handle;dragSocket=socket;
            dragJunction=JunctionRules.Owner(baseDocument,original.Id);dockingProposal=null;
            dragStartScreen=viewport.ScreenPointer;dragMoved=false;previousPoint=null;previousDragTarget=null;dragResolver.Reset();
            dragOriginalSelection=viewport.Selection;dragAddSelection=viewport.Input.FindAction("Boost").IsPressed();
            var end=handle.Kind==ControlKind.Start&&handle.Segment==0?RoadEnd.Start:RoadEnd.End;
            dragEndFrame=new RoadEndpointEditing.EndFrame(original,end);
            dragJointRoads.Clear();dragJointRoads.Add(original.Id);
            foreach(var port in new RoadPorts(baseDocument.Entities.Values.OfType<Road>()).Ports.Where(p=>p.Endpoint.RoadId==original.Id&&p.Endpoint.End==end&&p.Peer!=null))dragJointRoads.Add(port.Peer.Endpoint.RoadId);
            if(!dragAddSelection)viewport.SelectHit(socket==null?new PickHit(original.Id,null,PickKind.Handle,handle.DisplayPoint,handle.TargetId):
                new PickHit(original.Id,socket.LaneId,PickKind.Lane,handle.DisplayPoint,original.Id),handle.DisplayPoint);
            viewport.IsSceneDragActive=true;
        }
        private void BeginJunctionControl(JunctionEditHandle handle)
        {
            if(handle.Kind==JunctionHandleKind.LaneExit){Status="Łączenie rozpoczyna się na zielonym zaczepie pasa wjeżdżającego.";return;}
            SelectedJunctionApproach=handle.Approach; SelectedJunctionPart=handle.Kind==JunctionHandleKind.RingShape?"ring":handle.Kind==JunctionHandleKind.IslandCentre?"island":handle.Kind==JunctionHandleKind.CornerFirst||handle.Kind==JunctionHandleKind.CornerSecond?"corner":"approach"; JunctionContextVersion++;
            Cancel();junctionControlDrag=handle;junctionControlSource=(Junction)app.Document.Entities[handle.Owner];baseDocument=app.Document;dragStartScreen=viewport.ScreenPointer;dragMoved=false;
            viewport.SelectRoads(new[]{handle.Owner},handle.Owner,handle.Point);viewport.IsSceneDragActive=true;
        }
        private void DragJunctionControl(bool overUi)
        {
            if(!junctionControlCommitQueued)
            {
                if(overUi){if(viewport.PointerReleased)Cancel();return;}
                if(!viewport.PointerHeld&&!viewport.PointerReleased)return;
                if(!dragMoved&&(viewport.ScreenPointer-dragStartScreen).sqrMagnitude<9){if(viewport.PointerReleased)Cancel();return;}dragMoved=true;
                if(!viewport.TryPointOnPlane(viewport.ScreenPointer,junctionControlSource.Centre.Y,out var point)){if(viewport.PointerReleased)Cancel();return;}
                if(viewport.SnapEnabled&&!viewport.SnapSuppressed&&junctionControlDrag.Kind!=JunctionHandleKind.LaneEntry)point=new WorldPoint(Math.Round(point.X/viewport.SnapSpacing)*viewport.SnapSpacing,point.Y,Math.Round(point.Z/viewport.SnapSpacing)*viewport.SnapSpacing);
                if(!previousPoint.HasValue||!previousPoint.Value.Equals(point))
                {
                    previousPoint=point;junctionControlPlan=null;junctionControlError=null;junctionResultGeneration=-1;
                    var h=junctionControlDrag;var source=junctionControlSource;var document=baseDocument;var destination=point;
                    var exit=h.Kind==JunctionHandleKind.LaneEntry?rendering.PickJunctionExit(source.Id,viewport.ScreenPointer):null;
                    JunctionEditPlan Evaluate()
                    {
                        if(h.Kind==JunctionHandleKind.LaneEntry)
                        {if(exit==null)throw new ArgumentException("Najedź na niebieski zaczep pasa wyjeżdżającego.");return JunctionEditing.AddMovement(document,source,h.Lane,exit.Lane);}
                        return h.Kind==JunctionHandleKind.ApproachPosition||h.Kind==JunctionHandleKind.ApproachDirection?
                            JunctionEditing.MoveApproach(document,source,h.Approach,destination,h.Kind==JunctionHandleKind.ApproachDirection):
                            h.Kind==JunctionHandleKind.SplitterApex?
                            JunctionEditing.MoveSplitter(document,source,h.Approach,destination):
                            h.Kind==JunctionHandleKind.TurbineOrientation?
                            JunctionEditing.RotateTurbine(document,source,destination):
                            h.Kind==JunctionHandleKind.RingShape?JunctionEditing.MoveRoundaboutShapePoint(document,source,h.Segment,destination):
                            h.Kind==JunctionHandleKind.IslandVertex?JunctionEditing.MoveIslandVertex(document,source,h.Island,h.Segment,destination):
                            h.Kind==JunctionHandleKind.IslandCentre?JunctionEditing.MoveIsland(document,source,h.Island,destination):
                            h.Kind==JunctionHandleKind.CornerFirst||h.Kind==JunctionHandleKind.CornerSecond?JunctionEditing.MoveCornerControl(document,source,h.FromArm,h.ToArm,h.Kind==JunctionHandleKind.CornerFirst,destination):
                            JunctionEditing.MovePathControl(document,source,h.Movement,h.Segment,h.Control,destination);
                    }
                    validator.Request(document,ct=>RoadBuildProposal.JunctionEdit(document,Evaluate,ct),Time.unscaledTimeAsDouble);
                    rendering.MarkPreviewPending();Status=PreviewDiagnostic="Sprawdzanie węzła… Esc anuluje.";
                }
                if(viewport.PointerReleased)junctionControlCommitQueued=true;
            }
            validator.Tick(Time.unscaledTimeAsDouble,app.Document);
            if(validator.ResultGeneration!=junctionResultGeneration&&(validator.State==RoadPreviewState.Valid||validator.State==RoadPreviewState.Invalid))
            {
                junctionResultGeneration=validator.ResultGeneration;
                if(validator.Failure!=null){Debug.LogException(validator.Failure,this);junctionControlError="Błąd obliczania węzła. Szczegóły w konsoli.";}
                else if(validator.State==RoadPreviewState.Valid){junctionControlPlan=validator.Result.Junctions;rendering.ShowJunctionEditPreview(junctionControlPlan);Status=PreviewDiagnostic=junctionControlPlan.Summary;}
                else junctionControlError=validator.Result.Error;
                if(junctionControlError!=null){Status=PreviewDiagnostic=junctionControlError;rendering.ShowJunctionPreview(JunctionDocking.RejectedMove(baseDocument,junctionControlSource,junctionControlError));}
            }
            if(junctionControlCommitQueued)
            {
                if(validator.CanCommit(app.Document))PublishJunctionEdit(junctionControlPlan,"Przesuń uchwyt węzła i przebuduj połączenia");
                else if(validator.State==RoadPreviewState.Invalid){var error=PreviewDiagnostic;Cancel();Status="Anulowano edycję. "+error;}
            }
        }
        private void Drag(bool overUi)
        {
            if (overUi) { if (viewport.PointerReleased) Cancel(); return; }
            if (!viewport.PointerHeld && !viewport.PointerReleased) return;
            if(!dragMoved && (viewport.ScreenPointer-dragStartScreen).sqrMagnitude<9)
            {if(viewport.PointerReleased){if(dragAddSelection)viewport.SelectRoads(dragOriginalSelection.Roads.Concat(new[]{original.Id}),original.Id,dragHandle.DisplayPoint);Cancel();}return;}
            dragMoved=true;
            if(dragJunction!=null){DragJunction();return;}
            if (!viewport.TryPointOnPlane(viewport.ScreenPointer, dragHandle.DisplayPoint.Y, out var point)) {if(viewport.PointerReleased)Cancel();return;}
            var raw=point;
            if (viewport.SnapEnabled && !viewport.SnapSuppressed)
                point = new WorldPoint(Math.Round(point.X / viewport.SnapSpacing) * viewport.SnapSpacing, point.Y, Math.Round(point.Z / viewport.SnapSpacing) * viewport.SnapSpacing);
            bool anchor = dragHandle.Kind == ControlKind.Start || dragHandle.Kind == ControlKind.End;
            bool shared = anchor && viewport.Input.FindAction("Boost").IsPressed();
            var constraint = viewport.Input.FindAction("FreeTangent").IsPressed() ? TangentMode.Free : !anchor && viewport.Input.FindAction("Boost").IsPressed() ? TangentMode.Mirrored : TangentMode.Aligned;
            bool endpoint=anchor && (dragHandle.Kind==ControlKind.Start&&dragHandle.Segment==0 || dragHandle.Kind==ControlKind.End&&dragHandle.Segment==original.Alignment.Segments.Count-1);
            LaneEndpoint target=null;
            if(endpoint && Placement.RoadSnapping && !viewport.SnapSuppressed)
            {
                var snap=dragResolver.Resolve(baseDocument,viewport.Roads,id=>rendering.GeometryFor(id)?.Axis,raw,point,viewport.ScreenPointer,Array.Empty<WorldPoint>(),null,
                    new PlacementConstraints(null,null,false),true,true,false,Pressed("CycleSnap"),false,viewport.ActiveHeight,viewport.PickHeightTolerance,
                    accept:key=>key.Kind==SnapKind.LanePort && (!shared||!dragJointRoads.Contains(key.Road)) &&
                        (key.Road!=original.Id || key.Index!=(dragEndFrame.End==RoadEnd.Start?0:original.Alignment.Segments.Count)));
                if(snap.HasValue)
                {
                    var at=snap.Value;var road=(Road)baseDocument.Entities[at.Key.Road];
                    target=new LaneEndpoint(road.Id,at.Key.Lane,at.Parameter==0?RoadEnd.Start:RoadEnd.End);
                    point=at.Point;rendering.ShowSnap(at.Point,LanePortPlacement.Direction(at.Tangent,at.Parameter==0,dragEndFrame.End==RoadEnd.Start),road.Id);
                }
                else rendering.ShowSnap(null,null,null);
            }
            else {dragResolver.Reset();rendering.ShowSnap(null,null,null);}
            var axisPoint=point;
            if(dragSocket!=null)axisPoint=(dragEndFrame.Right*-dragEndFrame.Section.Centre(dragEndFrame.Index(dragSocket.LaneId))).AddTo(point);
            var move = new WorldPoint(axisPoint.X, dragHandle.AxisPoint.Y, axisPoint.Z);
            bool sameTarget=target==null?previousDragTarget==null:previousDragTarget!=null&&RoadPorts.Same(target,previousDragTarget);
            if (!previousPoint.HasValue || !previousPoint.Value.Equals(move) || !sameTarget || shared != previousShared || constraint != previousConstraint)
            {
                previousPoint = move; previousShared = shared; previousConstraint = constraint;
                previousDragTarget=target;
                var doc = baseDocument; var source = original; int index = dragHandle.Segment; var kind = dragHandle.Kind;
                var socket=dragSocket;var destination=target;
                if(destination!=null&&socket==null)
                {
                    try{socket=new LaneEndpoint(source.Id,RoadEndpointEditing.ChooseLane(source,dragEndFrame.End,(Road)doc.Entities[destination.RoadId],destination.End,destination.LaneId),dragEndFrame.End);}
                    catch(ArgumentException){socket=new LaneEndpoint(source.Id,source.Lanes.First(l=>l.IsTrafficLane).Id,dragEndFrame.End);}
                }
                Func<IEnumerable<Road>> fallback=()=>new[]{source.With(alignment:AlignmentEditing.Move(RoadEndpointEditing.PromoteEnds(source.Alignment),index,kind,move,constraint))};
                var physical=dragSocket!=null?new WorldPoint(point.X,dragEndFrame.Point.Y,point.Z):(WorldPoint?)null;
                RequestPreview(ct=>RoadEndpointEditing.Move(doc,source,index,kind,move,constraint,shared,socket,destination,ct,physical),new[]{dragHandle.DisplayPoint,point},null,fallback);
            }
            if (viewport.PointerReleased)
            {
                if(validator.State==RoadPreviewState.Invalid||validator.State==RoadPreviewState.None){var error=PreviewDiagnostic;Cancel();Status="Anulowano niedozwolone przesunięcie. "+error;}
                else QueueCommit(CommitKind.Drag);
            }
        }
        private void DragJunction()
        {
            if(dragSocket==null){Cancel();Status="Przeciągnij zewnętrzny zaczep wlotu.";return;}
            if(!viewport.TryPointOnPlane(viewport.ScreenPointer,dragJunction.Centre.Y,out var raw)){if(viewport.PointerReleased)Cancel();return;}
            var point=raw;
            if(viewport.SnapEnabled&&!viewport.SnapSuppressed)point=new WorldPoint(Math.Round(point.X/viewport.SnapSpacing)*viewport.SnapSpacing,point.Y,Math.Round(point.Z/viewport.SnapSpacing)*viewport.SnapSpacing);
            LaneEndpoint target=null;
            if(Placement.RoadSnapping&&!viewport.SnapSuppressed)
            {
                var own=original.Lanes.Single(l=>l.Id==dragSocket.LaneId);bool exit=own.Direction==LaneDirection.AlongAlignment;
                var snap=dragResolver.Resolve(baseDocument,viewport.Roads,id=>rendering.GeometryFor(id)?.Axis,raw,point,viewport.ScreenPointer,Array.Empty<WorldPoint>(),null,new PlacementConstraints(null,null,false),true,true,false,Pressed("CycleSnap"),false,0,viewport.PickHeightTolerance,
                    accept:key=>
                    {
                        if(key.Kind!=SnapKind.LanePort||dragJunction.Arms.Contains(key.Road))return false;
                        var road=(Road)baseDocument.Entities[key.Road];var lane=road.Lanes.Single(l=>l.Id==key.Lane);
                        return ((lane.Direction==LaneDirection.AlongAlignment)==(key.Index==road.Alignment.Segments.Count))!=exit&&(lane.Access&own.Access)!=VehicleAccess.None;
                    });
                if(snap.HasValue)
                {
                    var s=snap.Value;var road=(Road)baseDocument.Entities[s.Key.Road];target=new LaneEndpoint(road.Id,s.Key.Lane,s.Parameter==0?RoadEnd.Start:RoadEnd.End);point=s.Point;
                    rendering.ShowSnap(point,s.Tangent,road.Id);
                }
                else rendering.ShowSnap(null,null,null);
            }
            else rendering.ShowSnap(null,null,null);
            bool same=target==null?previousDragTarget==null:previousDragTarget!=null&&RoadPorts.Same(target,previousDragTarget);
            if(!previousPoint.HasValue||!previousPoint.Value.Equals(point)||!same)
            {
                previousPoint=point;previousDragTarget=target;
                try{dockingProposal=JunctionDocking.Move(baseDocument,dragJunction,dragSocket,point,target,viewport.Roads);}
                catch(ArgumentException e)
                {
                    dockingProposal=JunctionDocking.RejectedMove(baseDocument,dragJunction,e.Message);
                }
                rendering.ShowJunctionPreview(dockingProposal);PreviewDiagnostic=dockingProposal.Error??(target!=null?"Dopasowano wloty i zgodne pary pasów.":"Przesunięcie skrzyżowania / wolnego wlotu.");Status=PreviewDiagnostic;
            }
            if(viewport.PointerReleased)
            {
                var plan=dockingProposal;
                if(plan?.Valid==true)PublishJunction(plan,previousDragTarget==null?"Przesuń skrzyżowanie lub wlot":"Połącz zaczepy skrzyżowań");
                else {var error=PreviewDiagnostic;Cancel();Status="Anulowano niedozwolone dopasowanie. "+error;}
            }
        }
        private void RequestPreview(Func<CancellationToken, IEnumerable<Road>> create, WorldPoint[] fallback, string warning = null,Func<IEnumerable<Road>> fallbackRoads=null,bool automaticJunctions=false)
        {
            candidates.Clear(); previewGeometry.Clear(); guide = fallback; shownGeneration = -1;
            var doc = baseDocument;
            validator.Request(doc, ct => RoadBuildProposal.Evaluate(doc, create, ct, warning,fallbackRoads,automaticJunctions), Time.unscaledTimeAsDouble, !automaticJunctions&&CanValidateImmediately(fallback));
            if(validator.State==RoadPreviewState.Pending&&fallbackRoads!=null)
            {
                try{rendering.ShowPreviews(fallbackRoads().Select(r=>(r,RoadGeometry.Build(r,new GeometryToleranceProfile(0.3,10,2048),validateGeometry:false))),new Color(1,0.65f,0.12f));}
                catch(ArgumentException){rendering.ClearPreview();}
            }
            PreviewDiagnostic = "Sprawdzanie geometrii…";
            Status = "Oczekiwanie na walidację — podgląd nie jest jeszcze zatwierdzony.";
            TickPreview();
        }
        private bool CanValidateImmediately(WorldPoint[] fallback)
        {
            if(nextLanes!=null && (nextLanes.Length>8 || nextLanes.Sum(l=>l.WidthProfile?.Keys.Count??0)>64))return false;
            // Bound synchronous work by affected geometry, not by the size of the whole map.
            double metres = 0; int segments = 0;
            for (int i = 1; i < fallback.Length; i++) metres += Vector3d.Between(fallback[i - 1], fallback[i]).Length;
            var ids = new HashSet<EntityId>(strokeIds);
            if (firstBuildAttachment?.RoadId != null) ids.Add(firstBuildAttachment.Value.RoadId.Value);
            if (pendingBuildAttachment?.RoadId != null) ids.Add(pendingBuildAttachment.Value.RoadId.Value);
            if (original != null)
            {
                if (previousShared)
                {
                    if (baseDocument.Entities.Count > 32) return false;
                    foreach (var road in baseDocument.Entities.Values.OfType<Road>()) ids.Add(road.Id);
                }
                else ids.Add(original.Id);
            }
            foreach (var id in ids)
            {
                var road = (Road)baseDocument.Entities[id];
                if (road.Lanes.Count > 8 || road.Elevation.Keys.Count > 64) return false;
                foreach (var segment in road.Alignment.Segments)
                {
                    metres += Vector3d.Between(segment.Start, segment.Control1).Length + Vector3d.Between(segment.Control1, segment.Control2).Length + Vector3d.Between(segment.Control2, segment.End).Length;
                    if (++segments > 32 || metres > 600) return false;
                }
            }
            return fallback.Length <= 12 && metres <= 600;
        }
        private bool TickPreview()
        {
            if (queuedCommit != CommitKind.None && queuedConfiguration != HashCode.Combine(BuildConfiguration, LaneWidth, EndHeight))
            {
                validator.Cancel(); queuedCommit = CommitKind.None; candidates.Clear(); previewGeometry.Clear(); previousPoint = null;
                rendering.ClearPreview(); Status = "Parametry zmienione — ponów wskazanie punktu."; return true;
            }
            validator.Tick(Time.unscaledTimeAsDouble, app.Document);
            if (validator.ResultGeneration != shownGeneration && (validator.State == RoadPreviewState.Valid || validator.State == RoadPreviewState.Invalid))
            {
                shownGeneration = validator.ResultGeneration; candidates.Clear(); previewGeometry.Clear();
                if (validator.Failure != null)
                { Debug.LogException(validator.Failure, this); PreviewDiagnostic = "Błąd obliczania podglądu. Szczegóły w konsoli."; rendering.ClearPreview(); }
                else if (validator.State == RoadPreviewState.Valid)
                {
                    foreach (var item in validator.Result.Roads) { candidates.Add(item.road.Id, item.road); previewGeometry.Add(item); }
                    if(validator.Result.Junctions!=null)rendering.ShowJunctionEditPreview(validator.Result.Junctions);else rendering.ShowPreviews(previewGeometry); PreviewDiagnostic = validator.Result.Warning ?? "Geometria poprawna.";
                    Status = dragHandle != null ? "Puść LPM, aby zatwierdzić przesunięcie; Esc anuluje." :
                        $"Długość {previewGeometry.Sum(r => r.geometry.Axis.Length):0.0} m · LPM: dodaj{(pendingBuildAttachment.HasValue ? " i zakończ" : "")}.";
                }
                else { PreviewDiagnostic = validator.Result.Error; Status = PreviewDiagnostic;
                    if(validator.Result.Roads.Count>0)rendering.ShowPreviews(validator.Result.Roads,new Color(1,0.12f,0.08f));
                    else if(original!=null&&rendering.GeometryFor(original.Id)!=null)rendering.ShowPreviews(new[]{(original,rendering.GeometryFor(original.Id))},new Color(1,0.12f,0.08f));
                    else rendering.ClearPreview(); }
            }
            if (queuedCommit == CommitKind.None) return false;
            if (commitGeneration != validator.Generation) { queuedCommit = CommitKind.None; return true; }
            if (validator.State == RoadPreviewState.Valid && validator.CanCommit(app.Document))
            { var kind = queuedCommit; queuedCommit = CommitKind.None; if (kind == CommitKind.Build) CommitBuild(); else CommitDrag(); return true; }
            if (validator.State == RoadPreviewState.Invalid)
            { bool drag = queuedCommit == CommitKind.Drag; queuedCommit = CommitKind.None; if (drag) { var error = PreviewDiagnostic; Cancel(); Status = error; } return true; }
            return false;
        }
        private void QueueCommit(CommitKind kind)
        {
            if (validator.State == RoadPreviewState.None || validator.State == RoadPreviewState.Invalid) return;
            queuedCommit = kind; commitGeneration = validator.Generation;
            queuedConfiguration = HashCode.Combine(BuildConfiguration, LaneWidth, EndHeight); validator.Expedite(Time.unscaledTimeAsDouble);
            Status = "Sprawdzanie wybranego punktu… Esc anuluje zatwierdzenie."; TickPreview();
        }
        private void Publish(string description)
        {
            if (!validator.CanCommit(app.Document)) throw new InvalidOperationException("Podgląd nie jest aktualny lub nie zakończył walidacji.");
            var edits = RoadEdits(candidates.Values,Array.Empty<EntityId>()).ToArray();
            app.History.Execute(description, edits, baseDocument.Revision);
        }
        private IEnumerable<EntityEdit> RoadEdits(IEnumerable<Road> roads,IEnumerable<EntityId> deleteIds,Junction junctionUpdate=null)
        {
            var updates=roads.ToDictionary(r=>r.Id);var deleted=new HashSet<EntityId>(deleteIds);
            RoadVerticalEditing.ValidateJoins(app.Document,updates.Values);PedestrianCrossings.ValidateChanges(app.Document,updates.Values);
            RoadClearance.ValidateChanges(app.Document,updates.Values,junctionUpdate==null?null:new[]{junctionUpdate},deleted);
            var finalRoads=app.Document.Entities.Values.OfType<Road>().Select(r=>updates.TryGetValue(r.Id,out var n)?n:r).Concat(updates.Values.Where(r=>!app.Document.Entities.ContainsKey(r.Id))).ToArray();
            var old=app.Document.Entities.Values.OfType<LaneConnection>().ToArray();
            var junctions=app.Document.Entities.Values.OfType<Junction>().Where(j=>junctionUpdate==null||j.Id!=junctionUpdate.Id).Concat(junctionUpdate==null?Array.Empty<Junction>():new[]{junctionUpdate});
            var graph=new RoadPorts(finalRoads,preferred:old.Where(c=>!deleted.Contains(c.Id)),junctions:junctions);var direct=graph.Connections(old.Where(c=>!deleted.Contains(c.Id)),new HashSet<EntityId>(updates.Keys)).ToArray();
            foreach(var c in old.Where(c=>updates.ContainsKey(c.From.RoadId)||updates.ContainsKey(c.To.RoadId)))if(!direct.Any(n=>n.Id==c.Id))deleted.Add(c.Id);
            foreach(var id in deleted)yield return EntityEdit.Delete(id);
            foreach(var sign in app.Document.Entities.Values.OfType<RoadSign>().Where(s=>updates.ContainsKey(s.RoadId)&&!deleted.Contains(s.Id)))
            {var previousRoad=app.Document.Entities[sign.RoadId] as Road;if(previousRoad!=null){var before=AlignmentTable.Build(previousRoad.Alignment,previousRoad.Elevation);var after=AlignmentTable.Build(updates[sign.RoadId].Alignment,updates[sign.RoadId].Elevation);yield return EntityEdit.Update(sign.WithAnchor(sign.RoadId,after.StationAtParameter(before.ParameterAtStation(Math.Min(sign.Station,before.Length)))));}}
            foreach(var road in updates.Values)yield return app.Document.Entities.ContainsKey(road.Id)?EntityEdit.Update(road):EntityEdit.Create(road);
            foreach(var c in direct)if(!app.Document.Entities.ContainsKey(c.Id))yield return EntityEdit.Create(c);
        }
        private void CommitBuild()
        {
            try
            {
                if(validator.Result?.Junctions!=null)
                {var plan=validator.Result.Junctions;PublishJunctionEdit(plan,"Utwórz automatyczne skrzyżowania i podziel drogi");SetMode(RoadToolMode.Select);Status=plan.Summary;return;}
                Publish(Mode == RoadToolMode.Curve ? "Dodaj punkt krzywej" : "Dodaj drogę");
                var last = candidates[nextRoadId]; var geometry = previewGeometry.First(p => p.road.Id == nextRoadId).geometry;
                viewport.SelectRoad(last.Id, geometry.Axis.PointAt(0.5));
                bool finish = Mode == RoadToolMode.Curve && pendingBuildAttachment.HasValue;
                var point = pendingPoint.Value;
                if (Mode == RoadToolMode.Straight || finish)
                {
                    if (finish) SetMode(RoadToolMode.Select);
                    else { Cancel(); Status = "Prosta · wskaż początek kolejnej drogi. B: wybierz."; }
                }
                else
                {
                    knots.Add(point); strokeIds.Add(last.Id);
                    baseDocument = app.Document; PrepareNext();
                    Status = "Krzywa · dodaj kolejny punkt lub kliknij istniejący punkt/drogę, aby zakończyć.";
                }
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { Cancel(); Status = e.Message; }
        }
        private void CommitDrag()
        {
            try
            {
                Publish(candidates.Count > 1 ? "Przesuń wspólną kotwicę" : "Przesuń uchwyt drogi");
                var id = original.Id; var point = previewGeometry.First(p => p.road.Id == id).geometry.Axis.PointAt(0.5);
                viewport.SelectRoad(id, point); Cancel(); Status = "Przesunięto kotwicę. Ctrl+Z: cofnij.";
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { Cancel(); Status = e.Message; }
        }
        public bool ApplySelectedParameters(bool changeHeight = true, bool changeWidth = true)
        {
            var selection=SelectedRoads.ToArray();var road=SelectedRoad;
            if (selection.Length==0 || road==null) { Status = "Najpierw zaznacz drogę."; return false; }
            Cancel();
            try
            {
                Road[] updates;
                if (changeHeight) updates = RoadElevationEditing.SetLevels(app.Document, selection, EndHeight, changeWidth ? LaneWidth : (double?)null);
                else
                {
                    RoadAuthoring.ValidateParameters(LaneWidth, EndHeight);
                    updates = selection.Select(r=>r.With(lanes:r.Lanes.Select(l=>l.IsMotorLane?l.WithWidth(LaneWidth):l))).ToArray();
                }
                RoadGeometry selectedGeometry = null;
                foreach (var updated in updates)
                {
                    var geometry = RoadGeometry.Build(updated);
                    if (!app.Document.Area.Contains(geometry.Bounds.Min) || !app.Document.Area.Contains(geometry.Bounds.Max)) throw new ArgumentException("Nawierzchnia wychodzi poza mapę.");
                    if (updated.Id == road.Id) selectedGeometry = geometry;
                }
                JunctionRules.ValidateOwnedEdits(app.Document,updates);
                app.History.Execute(changeHeight ? "Ustaw wysokość odcinka i połączonych kotwic" : "Zmień szerokość drogi", RoadEdits(updates,Array.Empty<EntityId>()), app.Document.Revision);
                viewport.SelectRoads(selection.Select(r=>r.Id),road.Id,selectedGeometry.Axis.PointAt(road.Alignment.Segments.Count*0.5),false);
                Status = changeHeight ? $"Ustawiono {selection.Length} odc. na {EndHeight:0.0} m; dostosowano sąsiadów. Ctrl+Z: cofnij." : $"Zmieniono szerokości {selection.Length} odc.; wysokości zachowane.";
                return true;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { Status = e.Message; return false; }
        }
        public RoadProfileEdit InspectProfile(RoadProfileDefinition profile)
        {
            var source=SelectedRoad ?? throw new ArgumentException("Najpierw zaznacz drogę.");
            return new RoadProfileEdit(app.Document,source,profile);
        }
        public bool ApplyProfile(RoadProfileDefinition profile)
        {
            if(Mode!=RoadToolMode.Select || SelectedRoad==null) { SetNewProfile(profile); Status="Przekrój ustawiony dla nowych dróg."; return true; }
            return ApplyProfiles(SelectedRoads.ToDictionary(r=>r.Id,r=>SelectedRoads.Count==1?profile:RoadProfiles.MatchToRoad(profile,r)),"Zmień przekrój i relacje pasów");
        }
        public bool ApplyProfiles(IReadOnlyDictionary<EntityId,RoadProfileDefinition> profiles,string description)
        {
            try
            {
                var plan=new RoadProfileBatchEdit(app.Document,profiles);
                foreach(var road in plan.Updated)
                {var geometry=RoadGeometry.Build(road);if(!app.Document.Area.Contains(geometry.Bounds.Min)||!app.Document.Area.Contains(geometry.Bounds.Max))throw new ArgumentException("Przekrój wychodzi poza mapę.");}
                Cancel();
                var edits=RoadEdits(plan.Updated,plan.DeleteIds).ToArray();
                app.History.Execute(description,edits,app.Document.Revision);
                Status=plan.Summary; return true;
            }
            catch(Exception e)when(e is ArgumentException || e is InvalidOperationException){Status=e.Message;return false;}
        }
        private void EditJoin(bool delete)
        {
            var hit = viewport.SelectionHit;
            if(delete&&hit.HasValue&&hit.Value.Kind!=PickKind.Handle)
            {
                var selected=viewport.Selection.Roads.Select(id=>JunctionRules.Owner(app.Document,id)?.Id??id).ToHashSet();var owned=selected.Where(id=>app.Document.Entities[id] is Junction).SelectMany(id=>((Junction)app.Document.Entities[id]).OwnedRoads).ToArray();selected.UnionWith(owned);
                var dependents=app.Document.Entities.Values.Where(e=>e is LaneConnection c&&(selected.Contains(c.From.RoadId)||selected.Contains(c.To.RoadId))||e is SpeedLimit r&&selected.Contains(r.RoadId)||e is PedestrianCrossing crossing&&selected.Contains(crossing.RoadId)).Select(e=>e.Id);
                if(selected.Count>0){Cancel();app.History.Execute("Usuń zaznaczenie",TrafficBoundaries.DependentDeletes(app.Document,TrafficSignals.DependentDeletes(app.Document,selected.Concat(dependents))).Select(EntityEdit.Delete),app.Document.Revision);Status="Usunięto zaznaczone obiekty. Ctrl+Z: cofnij.";}return;
            }
            if (!hit.HasValue || !app.Document.Entities.TryGetValue(hit.Value.OwnerId, out var entity) || !(entity is Road road)) return;
            try
            {
                if (delete && hit.Value.Kind != PickKind.Handle)
                {
                    var ids=new HashSet<EntityId>(SelectedRoads.Select(r=>r.Id));
                    var dependents=app.Document.Entities.Values.Where(e=>e is LaneConnection c&&(ids.Contains(c.From.RoadId)||ids.Contains(c.To.RoadId))||e is SpeedLimit rule&&ids.Contains(rule.RoadId)||e is PedestrianCrossing crossing&&ids.Contains(crossing.RoadId)).Select(e=>e.Id);
                    app.History.Execute("Usuń zaznaczone drogi",TrafficBoundaries.DependentDeletes(app.Document,TrafficSignals.DependentDeletes(app.Document,ids.Concat(dependents))).Select(EntityEdit.Delete),app.Document.Revision);
                }
                else
                {
                    ReferenceAlignment alignment;
                    if (delete)
                    {
                        var handle = rendering.FindHandle(hit.Value.TargetId);
                        if (handle == null || (handle.Kind != ControlKind.Start && handle.Kind != ControlKind.End)) throw new ArgumentException("Usuń wewnętrzny węzeł osi albo zaznacz całą drogę.");
                        alignment = AlignmentEditing.RemoveJoin(road.Alignment, handle.Kind == ControlKind.End ? handle.Segment + 1 : handle.Segment);
                    }
                    else
                    {
                        if (!viewport.HasPointer) return;
                        alignment = AlignmentEditing.Insert(road.Alignment, rendering.GeometryFor(road.Id).Axis.NearestParameter(viewport.PointerPoint));
                    }
                    var updated = road.With(alignment: alignment); RoadGeometry.Build(updated);
                    app.History.Execute(delete ? "Usuń węzeł osi" : "Wstaw węzeł osi", new[] { EntityEdit.Update(updated) }, app.Document.Revision);
                }
                Status = "Zmieniono drogę.";
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { Status = e.Message; }
        }
    }
}

