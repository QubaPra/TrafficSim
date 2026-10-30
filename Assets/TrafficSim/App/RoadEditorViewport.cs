using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrafficSim.App
{
    [RequireComponent(typeof(RoadEditorApplication))]
    public sealed class RoadEditorViewport : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private Transform ground;
        [SerializeField] private Transform worldRoot;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private Material gridMaterial;
        [SerializeField, Min(0.01f)] private float snapMetres = 5f;
        [SerializeField, Min(0.01f)] private float heightTolerance = 1.5f;
        private RoadEditorApplication application;
        private InputActionAsset actions;
        private InputActionMap navigation;
        private InputAction pan, rotate, boost, pointer, drag, scroll, select, focusAction, home, reset, top, oblique, grid, snap, cancel;
        private MapGridView gridView;
        private bool dragging;
        private Vector2 previousPointer;
        private float yaw;
        private float size = 100;
        private MapDocument displayedDocument;
        public WorldFrame Frame { get; } = new WorldFrame();
        public WorldPicker Picker { get; } = new WorldPicker();
        public RoadSpatialIndex Roads { get; } = new RoadSpatialIndex();
        public IHeightField Terrain { get; } = new FlatHeightField();
        public WorldPoint FocusPoint { get; private set; }
        public WorldPoint PointerPoint { get; private set; }
        private EditorSelection seenSelection;
        private PickHit? selectionHit;
        public EditorSelection Selection => application?.History?.Selection ?? EditorSelection.Empty;
        public WorldPoint? SelectionPoint => Selection.Roads.Count>0?Selection.Point:null;
        public IReadOnlyList<TrafficSim.Core.EntityId> SelectedRoadIds => Selection.Roads;
        public PickHit? SelectionHit { get { SynchronizeSelection(); return selectionHit; } }
        public bool HasPointer { get; private set; }
        public bool GridVisible { get; set; } = true;
        public bool SnapEnabled { get; set; } = true;
        public bool FilterHeight { get; set; }
        public bool LevelViewEnabled { get; private set; }
        public double LevelViewHeight { get; private set; }
        public const double LevelViewTolerance=1.5;
        public void SetLevelView(bool enabled,double height)
        {if(Math.Abs(Measurements.Finite(height,nameof(height)))>10000)throw new ArgumentException("Poziom widoku: ±10 000 m.");LevelViewEnabled=enabled;LevelViewHeight=height;ApplyLevelView();}
        private void ApplyLevelView()
        {Shader.SetGlobalFloat("_TSLevelEnabled",LevelViewEnabled?1:0);Shader.SetGlobalFloat("_TSLevelHeight",(float)(LevelViewHeight-Frame.Origin.Y));}
        public bool IsOblique { get; private set; }
        public double ActiveHeight { get; private set; }
        public double GridSpacing { get; private set; }
        public double SnapSpacing => snapMetres;
        public void SetGridSpacing(double metres)
        {if(double.IsNaN(metres)||double.IsInfinity(metres)||metres<.1||metres>100)throw new ArgumentException("Siatka: 0.1–100 m.");snapMetres=(float)metres;GridSpacing=metres;}
        public double PickHeightTolerance => heightTolerance;
        public float ZoomSize => size;
        public Camera Camera => worldCamera;
        public Transform WorldRoot => worldRoot;
        public InputActionMap Input => navigation;
        public bool PointerPressed => select != null && select.WasPressedThisFrame() && HasPointer;
        public bool PointerHeld => select != null && select.IsPressed();
        public bool PointerReleased => select != null && select.WasReleasedThisFrame();
        public Vector2 ScreenPointer => pointer.ReadValue<Vector2>();
        public PickHit? HoveredHit => CurrentHit;
        public bool IsSceneDragActive { get; set; }
        public bool ManagedSelection { get; set; }
        public bool SelectionGestureActive { get; set; }
        public bool SnapSuppressed => navigation?.FindAction("DisableSnap")?.IsPressed() ?? false;
        public ViewportPanel Panel { get; set; }
        public MapArea Area => application.Document.Area;

        private void Start()
        {
            application = GetComponent<RoadEditorApplication>();
            if (!worldCamera || !ground || !worldRoot || !inputActions || !gridMaterial)
            {
                Debug.LogError("Road editor viewport is missing scene references.", this);
                enabled = false; return;
            }
            actions = Instantiate(inputActions);
            navigation = actions.FindActionMap("Editor", true);
            pan = Action("Pan"); rotate = Action("Rotate"); boost = Action("Boost"); pointer = Action("Pointer"); drag = Action("Drag"); scroll = Action("Zoom");
            select = Action("Select"); focusAction = Action("Focus"); home = Action("Centre"); reset = Action("ResetView"); top = Action("TopView");
            oblique = Action("ObliqueView"); grid = Action("ToggleGrid"); snap = Action("ToggleSnap"); cancel = Action("Cancel");
            navigation.Enable();
            gridView = new MapGridView(worldRoot, gridMaterial);
            ResetView();
            SynchronizeDocument();
            ApplyCamera();
        }
        private InputAction Action(string name) => navigation.FindAction(name, true);
        private void OnEnable() => navigation?.Enable();
        private void OnDisable() { navigation?.Disable(); dragging = false;Shader.SetGlobalFloat("_TSLevelEnabled",0); }
        private void OnDestroy()
        {
            gridView?.Dispose();
            if (actions) Destroy(actions);
        }

        private void Update()
        {
            if (navigation == null) return;
            ApplyLevelView();
            SynchronizeDocument();
            Vector2 position = pointer.ReadValue<Vector2>();
            bool inWindow = worldCamera.pixelRect.Contains(position);
            bool overUi = Panel && Panel.IsPointerOverUI(position);
            bool keyboardBlocked = Panel && Panel.TextEntryFocused;
            if (!Application.isFocused) { dragging = false; HasPointer = false; DrawGrid(); return; }

            if (!keyboardBlocked && !SelectionGestureActive)
            {
                if (home.WasPressedThisFrame()) Focus(Area.Centre);
                if (reset.WasPressedThisFrame()) ResetView();
                if (top.WasPressedThisFrame()) SetOblique(false);
                if (oblique.WasPressedThisFrame()) SetOblique(!IsOblique);
                if (grid.WasPressedThisFrame()) GridVisible = !GridVisible;
                if (snap.WasPressedThisFrame()) SnapEnabled = !SnapEnabled;
                if (focusAction.WasPressedThisFrame() && SelectionPoint.HasValue) Focus(SelectionPoint.Value);
                yaw = Mathf.Repeat(yaw + rotate.ReadValue<float>() * 90 * Time.unscaledDeltaTime, 360);
                Vector2 move = Vector2.ClampMagnitude(pan.ReadValue<Vector2>(), 1);
                float angle = yaw * Mathf.Deg2Rad;
                double speed = size * Time.unscaledDeltaTime * (boost.IsPressed() ? 4 : 1);
                if (!IsSceneDragActive) OffsetFocus((Math.Cos(angle) * move.x + Math.Sin(angle) * move.y) * speed, (-Math.Sin(angle) * move.x + Math.Cos(angle) * move.y) * speed);
            }
            ApplyCamera();
            if (drag.WasPressedThisFrame()) { dragging = inWindow && !overUi; previousPointer = position; }
            if (!drag.IsPressed()) dragging = false;
            if (dragging && inWindow && !overUi && TryPointOnPlane(previousPointer, ActiveHeight, out var from) && TryPointOnPlane(position, ActiveHeight, out var to))
                OffsetFocus(from.X - to.X, from.Z - to.Z);
            previousPointer = position;
            if (inWindow && !overUi && !keyboardBlocked && !SelectionGestureActive)
            {
                float zoom = scroll.ReadValue<float>();
                if (zoom != 0) ZoomAt(position, zoom);
            }
            ApplyCamera();
            UpdatePointer(position, inWindow && !overUi);
            if (select.WasPressedThisFrame() && HasPointer)
            {
                Panel?.ReleaseTextFocus();
                if(!ManagedSelection) SelectHit(CurrentHit,PointerPoint);
            }
            DrawGrid();
        }
        private PickHit? CurrentHit { get; set; }
        private void SynchronizeDocument()
        {
            var document = application.Document;
            if (ReferenceEquals(displayedDocument, document)) return;
            if (displayedDocument != null && document.Id != displayedDocument.Id)
            {
                Picker.Clear(); seenSelection=null; selectionHit=null;SetLevelView(false,0);
                Focus(document.Area.Centre);
            }
            Roads.Synchronize(document);
            FocusPoint = document.Area.Clamp(FocusPoint);
            displayedDocument = document;
        }
        public void Focus(WorldPoint point)
        {
            FocusPoint = Area.Clamp(point);
            ApplyCamera();
        }
        public void SelectRoad(TrafficSim.Core.EntityId id, WorldPoint point)
        { SelectRoads(new[]{id},id,point,false); }
        public void SelectRoads(IEnumerable<TrafficSim.Core.EntityId> ids,TrafficSim.Core.EntityId? active=null,WorldPoint? point=null,bool record=true)
        {
            TrafficSim.Core.EntityId Resolve(TrafficSim.Core.EntityId id)=>JunctionRules.Owner(application.Document,id)?.Id??id;
            application.History.Select(ids.Select(Resolve),active.HasValue?Resolve(active.Value):(TrafficSim.Core.EntityId?)null,point,record);SynchronizeSelection();
        }
        public void SelectHit(PickHit? hit,WorldPoint point,bool record=true)
        {
            if(hit.HasValue){var owner=JunctionRules.Owner(application.Document,hit.Value.OwnerId);if(owner!=null)hit=new PickHit(owner.Id,null,PickKind.Junction,hit.Value.Point,owner.Id);}
            SelectRoads(hit.HasValue?new[]{hit.Value.OwnerId}:Array.Empty<TrafficSim.Core.EntityId>(),hit?.OwnerId,point,record);
            selectionHit=hit;seenSelection=Selection;
        }
        private void SynchronizeSelection()
        {
            var current=Selection;if(ReferenceEquals(seenSelection,current))return;seenSelection=current;
            // History filters the owner selection after data edits; retain the picked sign within that same selection.
            if(selectionHit.HasValue&&(selectionHit.Value.Kind==PickKind.Sign||selectionHit.Value.Kind==PickKind.Crossing||selectionHit.Value.Kind==PickKind.Signal||selectionHit.Value.Kind==PickKind.Boundary)&&current.Active==selectionHit.Value.OwnerId&&current.Point.HasValue&&current.Point.Value.Equals(selectionHit.Value.Point))return;
            selectionHit=current.Active.HasValue?new PickHit(current.Active.Value,null,PickKind.Road,current.Point??default,current.Active.Value):(PickHit?)null;
        }
        public void ResetView()
        {
            yaw = 0; size = 100; IsOblique = false; SetActiveHeight(0); Focus(Area.Centre);
        }
        public void SetOblique(bool value) { IsOblique = value; ApplyCamera(); }
        public void SetActiveHeight(double metres)
        {
            Measurements.Finite(metres, nameof(metres));
            if (Math.Abs(metres) > 10000) throw new ArgumentOutOfRangeException(nameof(metres), "Pick height must be between -10000 and 10000 m.");
            ActiveHeight = metres;
            ApplyCamera();
        }
        private void OffsetFocus(double x, double z) => FocusPoint = Area.Clamp(new WorldPoint(FocusPoint.X + x, FocusPoint.Y, FocusPoint.Z + z));
        private void ApplyCamera()
        {
            if (!worldCamera) return;
            Frame.RebaseNear(FocusPoint);
            Quaternion rotation = Quaternion.Euler(IsOblique ? 40 : 90, yaw, 0);
            float distance = Mathf.Max(300, size * 2.5f);
            worldCamera.orthographic = true;
            worldCamera.orthographicSize = size;
            worldCamera.nearClipPlane = 0.1f;
            worldCamera.farClipPlane = distance + size * 8 + 20000;
            worldCamera.transform.SetPositionAndRotation(Frame.ToLocal(FocusPoint) - rotation * Vector3.forward * distance, rotation);
            if (application && ground)
            {
                ground.position = Frame.ToLocal(new WorldPoint(Area.Centre.X, Terrain.HeightAt(Area.Centre.X, Area.Centre.Z), Area.Centre.Z));
                ground.localScale = new Vector3((float)(Area.Width / 10), 1, (float)(Area.Length / 10));
            }
        }
        public bool TryPointOnPlane(Vector2 screen, double height, out WorldPoint point)
        {
            var ray = worldCamera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, new Vector3(0, (float)(height - Frame.Origin.Y), 0));
            if (plane.Raycast(ray, out float distance)) { point = Frame.ToDocument(ray.GetPoint(distance)); return true; }
            point = default; return false;
        }
        public void ZoomAt(Vector2 screen, float notches)
        {
            bool anchor = TryPointOnPlane(screen, ActiveHeight, out var before);
            size = Mathf.Clamp(size * Mathf.Exp(-Mathf.Clamp(notches, -4, 4) * 0.16f), 4, 10000);
            ApplyCamera();
            if (anchor && TryPointOnPlane(screen, ActiveHeight, out var after)) OffsetFocus(before.X - after.X, before.Z - after.Z);
            ApplyCamera();
        }
        private void UpdatePointer(Vector2 screen, bool available)
        {
            HasPointer = false; CurrentHit = null;
            if (!available) return;
            var ray = worldCamera.ScreenPointToRay(screen);
            Bounds3 query = VisibleBounds();
            if (Picker.TryPick(ray, Frame, query, LevelViewHeight, LevelViewTolerance, LevelViewEnabled, out var hit))
            {
                CurrentHit = hit; PointerPoint = hit.Point; HasPointer = Area.Contains(hit.Point); return;
            }
            if (!TryPointOnPlane(screen, ActiveHeight, out var point) || !Area.Contains(point)) return;
            if (SnapEnabled && !SnapSuppressed)
                point = Area.Clamp(new WorldPoint(Math.Round(point.X / snapMetres, MidpointRounding.AwayFromZero) * snapMetres, point.Y,
                    Math.Round(point.Z / snapMetres, MidpointRounding.AwayFromZero) * snapMetres));
            PointerPoint = point; HasPointer = true;
        }
        private Bounds3 VisibleBounds()
        {
            Vector3 min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity), max = -min;
            for (int i = 0; i < 8; i++)
            {
                var p = worldCamera.ViewportToWorldPoint(new Vector3(i & 1, (i >> 1) & 1, (i & 4) == 0 ? worldCamera.nearClipPlane : worldCamera.farClipPlane));
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            }
            return new Bounds3(Frame.ToDocument(min), Frame.ToDocument(max));
        }
        private void DrawGrid()
        {
            GridSpacing = snapMetres;
            gridView?.Draw(worldCamera, Frame, Area, Terrain.HeightAt(FocusPoint.X, FocusPoint.Z), GridSpacing, GridVisible, HasPointer ? (WorldPoint?)PointerPoint : null, SelectionPoint);
        }
    }
}
