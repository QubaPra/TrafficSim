using System;
using System.Collections.Generic;
using System.Linq;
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
    public enum RoadToolMode { Select, Straight, Curve }
    [DefaultExecutionOrder(20), RequireComponent(typeof(RoadEditorViewport))]
    public sealed class RoadEditingTool : MonoBehaviour
    {
        [SerializeField] private Material asphaltMaterial, markingMaterial, handleMaterial;
        private RoadEditorApplication app;
        private RoadEditorViewport viewport;
        private RoadRenderWorld rendering;
        private RoadHandle dragHandle;
        private Road original;
        private readonly List<WorldPoint> knots = new List<WorldPoint>();
        private readonly List<EntityId> strokeIds = new List<EntityId>();
        private readonly Dictionary<EntityId, Road> candidates = new Dictionary<EntityId, Road>();
        private readonly List<(Road road, RoadGeometry geometry)> previewGeometry = new List<(Road, RoadGeometry)>();
        private EntityId nextRoadId;
        private Lane[] nextLanes;
        private MapDocument baseDocument;
        private Attachment? firstAttachment, pendingAttachment;
        private WorldPoint? pendingPoint, previousPoint;
        private double previousWidth, previousHeight;
        private bool previousShared;
        private TangentMode previousConstraint;
        public RoadToolMode Mode { get; private set; }
        public double EndHeight { get; set; }
        public double LaneWidth { get; set; } = 3.5;
        public string Status { get; private set; } = "Wybierz narzędzie drogi lub zaznacz obiekt.";
        public Road SelectedRoad => app != null && viewport.SelectionHit.HasValue &&
            app.Document.Entities.TryGetValue(viewport.SelectionHit.Value.OwnerId, out var entity) ? entity as Road : null;

        private readonly struct Attachment
        {
            public readonly WorldPoint Point;
            public readonly EntityId? RoadId;
            public readonly double Parameter;
            public Attachment(WorldPoint point, EntityId? roadId, double parameter)
            { Point = point; RoadId = roadId; Parameter = parameter; }
        }

        private void Start()
        {
            app = GetComponent<RoadEditorApplication>(); viewport = GetComponent<RoadEditorViewport>();
            if (!asphaltMaterial || !markingMaterial || !handleMaterial)
            { Debug.LogError("Road tool materials are missing.", this); enabled = false; return; }
            rendering = new RoadRenderWorld(viewport.WorldRoot, viewport.Frame, viewport.Picker, viewport.Camera, asphaltMaterial, markingMaterial, handleMaterial);
        }
        private void OnDisable() => Cancel();
        private void OnDestroy() => rendering?.Dispose();
        public void ToggleMode(RoadToolMode requested) => SetMode(Mode == requested ? RoadToolMode.Select : requested);
        public void SetMode(RoadToolMode mode)
        {
            Cancel(); Mode = mode;
            Status = mode == RoadToolMode.Select ? "Wybierz · zaznacz drogę lub uchwyt. Shift: wspólna kotwica." :
                mode == RoadToolMode.Curve ? "Krzywa · klikaj kolejne punkty; kliknięcie istniejącego punktu lub drogi kończy ciąg." : "Prosta · wskaż początek i koniec.";
        }
        public void Cancel()
        {
            knots.Clear(); strokeIds.Clear(); candidates.Clear(); previewGeometry.Clear();
            dragHandle = null; original = null; baseDocument = null; previousPoint = null;
            pendingPoint = null; firstAttachment = null; pendingAttachment = null;
            if (viewport) viewport.IsSceneDragActive = false;
            rendering?.ClearPreview();
        }
        private bool Pressed(string action) => viewport.Input.FindAction(action, true).WasPressedThisFrame();
        private void Update()
        {
            if (rendering == null || viewport.Input == null) return;
            rendering.Synchronize(app.Document, viewport.SelectionHit?.OwnerId); rendering.Update();
            if (!Application.isFocused) { Cancel(); return; }
            if (baseDocument != null && !ReferenceEquals(baseDocument, app.Document))
            { Cancel(); Status = "Dokument zmienił się. Ponów operację."; }
            if (viewport.Panel && viewport.Panel.TextEntryFocused) { if (dragHandle != null) Cancel(); return; }
            if (Pressed("StraightRoad")) ToggleMode(RoadToolMode.Straight);
            if (Pressed("CurvedRoad")) ToggleMode(RoadToolMode.Curve);
            if (Pressed("Cancel")) { SetMode(RoadToolMode.Select); return; }
            if (Pressed("Undo")) { Cancel(); if (app.History.CanUndo) app.History.Undo(); return; }
            if (Pressed("Redo")) { Cancel(); if (app.History.CanRedo) app.History.Redo(); return; }
            bool overUi = viewport.Panel && viewport.Panel.IsPointerOverUI(viewport.ScreenPointer);
            if (dragHandle != null) { Drag(overUi); return; }
            if (Mode == RoadToolMode.Select)
            {
                if (!overUi && Pressed("InsertKnot")) EditJoin(false);
                if (!overUi && Pressed("Delete")) EditJoin(true);
                if (viewport.PointerPressed && viewport.SelectionHit?.Kind == PickKind.Handle)
                {
                    dragHandle = rendering.FindHandle(viewport.SelectionHit.Value.TargetId);
                    if (dragHandle != null && app.Document.Entities.TryGetValue(dragHandle.RoadId, out var road))
                    { original = (Road)road; baseDocument = app.Document; previousPoint = null; viewport.IsSceneDragActive = true; }
                }
                return;
            }
            if (!viewport.HasPointer || overUi) return;
            Attachment? target = FindAttachment();
            WorldPoint point = target?.Point ?? new WorldPoint(viewport.PointerPoint.X, EndHeight, viewport.PointerPoint.Z);
            if (knots.Count == 0)
            {
                if (!viewport.PointerPressed) return;
                try { RoadAuthoring.ValidateParameters(LaneWidth, EndHeight); }
                catch (ArgumentException e) { Status = e.Message; return; }
                knots.Add(target?.Point ?? new WorldPoint(point.X, viewport.ActiveHeight, point.Z));
                firstAttachment = target; baseDocument = app.Document; PrepareNext();
                Status = "Wskaż następny punkt. N / Esc kończy prowadzenie krzywej.";
                return;
            }
            if (target.HasValue && Vector3d.Between(point, knots[knots.Count - 1]).Length < 0.01)
            {
                if (viewport.PointerPressed) SetMode(RoadToolMode.Select);
                else { candidates.Clear(); previewGeometry.Clear(); rendering.ClearPreview(); previousPoint = null; Status = "Kliknij kolejny punkt albo kliknij tu ponownie, aby zakończyć."; }
                return;
            }
            if (!previousPoint.HasValue || !previousPoint.Value.Equals(point) || previousWidth != LaneWidth || previousHeight != EndHeight)
                PreviewNew(point, target);
            if (viewport.PointerPressed)
            {
                if (candidates.Count > 0) CommitBuild();
                else if (target.HasValue)
                { string reason = Status; SetMode(RoadToolMode.Select); Status = "Zakończono ciąg bez niepoprawnego ostatniego odcinka: " + reason; }
            }
        }
        private void PrepareNext()
        {
            nextRoadId = EntityId.New(); nextLanes = RoadAuthoring.TwoWayLanes(LaneWidth);
            previousPoint = null; candidates.Clear(); previewGeometry.Clear(); rendering.ClearPreview();
        }
        private void PreviewNew(WorldPoint point, Attachment? target)
        {
            previousPoint = point; previousWidth = LaneWidth; previousHeight = EndHeight;
            pendingPoint = point; pendingAttachment = target;
            TryCandidate(() =>
            {
                RoadAuthoring.ValidateParameters(LaneWidth, EndHeight);
                nextLanes = nextLanes.Select(l => new Lane(l.Id, l.Direction, new MeasuredValue(LaneWidth, DataStatus.Manual))).ToArray();
                var a = knots[knots.Count - 1];
                var start = new WorldPoint(a.X, 0, a.Z); var end = new WorldPoint(point.X, 0, point.Z);
                if (Mode == RoadToolMode.Straight)
                {
                    var road = RoadAuthoring.Segment(nextRoadId, "Droga", AlignmentSegment.Line(start, end), nextLanes, a.Y, point.Y);
                    candidates.Add(road.Id, road);
                }
                else
                {
                    var previous = strokeIds.Select(id => (Road)baseDocument.Entities[id]).ToArray();
                    bool ownInterior = target?.RoadId != null && strokeIds.Contains(target.Value.RoadId.Value) &&
                        Math.Abs(target.Value.Parameter - Math.Round(target.Value.Parameter)) > 0.001;
                    if (ownInterior)
                    {
                        // Preserve the curve being joined. Only the final branch is new.
                        var last = previous[previous.Length - 1];
                        var tangent = CurveMath.Derivative(last.Alignment.Segments[last.Alignment.Segments.Count - 1], 1).Normalized;
                        double arm = Vector3d.Between(start, end).Length / 3;
                        var segment = AlignmentSegment.Bezier(start, (tangent * arm).AddTo(start), CurveMath.Lerp(start, end, 2.0 / 3), end);
                        var road = RoadAuthoring.Segment(nextRoadId, "Droga", segment, nextLanes, a.Y, point.Y);
                        candidates.Add(road.Id, road);
                    }
                    else
                        foreach (var road in RoadAuthoring.CurveThrough(knots.Concat(new[] { point }).ToArray(), previous, nextRoadId, nextLanes))
                            candidates.Add(road.Id, road);
                }
                Attach(firstAttachment); Attach(target);
            }, knots.Concat(new[] { point }).ToArray());
        }
        private void Attach(Attachment? target)
        {
            if (!target.HasValue || !target.Value.RoadId.HasValue) return;
            var id = target.Value.RoadId.Value;
            var road = candidates.TryGetValue(id, out var changed) ? changed : (Road)baseDocument.Entities[id];
            var axis = AlignmentTable.Build(road.Alignment, road.Elevation);
            double parameter = axis.NearestParameter(target.Value.Point);
            var updated = RoadAuthoring.InsertAnchor(road, parameter);
            if (!ReferenceEquals(road, updated)) candidates[id] = updated;
        }
        private Attachment? FindAttachment()
        {
            Attachment? best = null; float distance = 9 * 9;
            foreach (var point in knots) Consider(point, null, 0);
            foreach (var road in app.Document.Entities.Values.OfType<Road>())
            {
                var axis = rendering.GeometryFor(road.Id)?.Axis;
                if (axis == null) continue;
                for (int i = 0; i <= road.Alignment.Segments.Count; i++) Consider(axis.PointAt(i), road.Id, i);
            }
            if (best.HasValue) return best;
            var hovered = viewport.HoveredHit;
            if (hovered.HasValue && app.Document.Entities.TryGetValue(hovered.Value.OwnerId, out var entity) && entity is Road r)
            {
                var axis = rendering.GeometryFor(r.Id)?.Axis;
                if (axis == null) return null;
                double parameter = axis.NearestParameter(viewport.PointerPoint);
                if (Math.Abs(parameter - Math.Round(parameter)) < 0.001) parameter = Math.Round(parameter);
                return new Attachment(axis.PointAt(parameter), r.Id, parameter);
            }
            return null;
            void Consider(WorldPoint point, EntityId? id, double parameter)
            {
                if (viewport.FilterHeight && Math.Abs(point.Y - viewport.ActiveHeight) > viewport.PickHeightTolerance) return;
                var screen = viewport.Camera.WorldToScreenPoint(viewport.Frame.ToLocal(point));
                if (screen.z <= 0) return;
                float d = ((Vector2)screen - viewport.ScreenPointer).sqrMagnitude;
                if (d > distance) return;
                distance = d; best = new Attachment(point, id, parameter);
            }
        }
        private void Drag(bool overUi)
        {
            if (viewport.PointerReleased)
            { if (candidates.Count > 0 && !overUi) CommitDrag(); else Cancel(); return; }
            if (!viewport.PointerHeld || overUi) return;
            if (!viewport.TryPointOnPlane(viewport.ScreenPointer, dragHandle.DisplayPoint.Y, out var point)) return;
            if (viewport.SnapEnabled)
                point = new WorldPoint(Math.Round(point.X / viewport.SnapSpacing) * viewport.SnapSpacing, point.Y, Math.Round(point.Z / viewport.SnapSpacing) * viewport.SnapSpacing);
            var move = new WorldPoint(point.X, dragHandle.AxisPoint.Y, point.Z);
            bool anchor = dragHandle.Kind == ControlKind.Start || dragHandle.Kind == ControlKind.End;
            bool shared = anchor && viewport.Input.FindAction("Boost").IsPressed();
            var constraint = viewport.Input.FindAction("FreeTangent").IsPressed() ? TangentMode.Free : !anchor && viewport.Input.FindAction("Boost").IsPressed() ? TangentMode.Mirrored : TangentMode.Aligned;
            if (previousPoint.HasValue && previousPoint.Value.Equals(move) && shared == previousShared && constraint == previousConstraint) return;
            previousPoint = move; previousShared = shared; previousConstraint = constraint;
            TryCandidate(() =>
            {
                var roads = shared ? RoadAuthoring.MoveSharedAnchor(baseDocument, original, dragHandle.Segment, dragHandle.Kind, move) :
                    new[] { new Road(original.Id, original.Name, AlignmentEditing.Move(original.Alignment, dragHandle.Segment, dragHandle.Kind, move, constraint), original.Lanes, original.Elevation) };
                foreach (var road in roads) candidates.Add(road.Id, road);
            }, new[] { dragHandle.DisplayPoint, point });
        }
        private void TryCandidate(Action create, IEnumerable<WorldPoint> fallback)
        {
            candidates.Clear(); previewGeometry.Clear();
            try
            {
                create();
                foreach (var road in candidates.Values)
                {
                    var geometry = RoadGeometry.Build(road);
                    if (!app.Document.Area.Contains(geometry.Bounds.Min) || !app.Document.Area.Contains(geometry.Bounds.Max))
                        throw new ArgumentException("Nawierzchnia wychodzi poza granice mapy.");
                    previewGeometry.Add((road, geometry));
                }
                rendering.ShowPreviews(previewGeometry);
                Status = dragHandle != null ? $"Puść LPM, aby przesunąć {candidates.Count} odc. Shift: wspólna kotwica; Esc: anuluj." :
                    $"Krzywa/prosta · następny punkt Y={pendingPoint.Value.Y:0.0} m · LPM: dodaj{(pendingAttachment.HasValue ? " i zakończ" : "")}.";
            }
            catch (ArgumentException e) { candidates.Clear(); previewGeometry.Clear(); Status = e.Message; rendering.ShowInvalid(fallback); }
        }
        private void Publish(string description)
        {
            var edits = candidates.Values.Select(r => baseDocument.Entities.ContainsKey(r.Id) ? EntityEdit.Update(r) : EntityEdit.Create(r)).ToArray();
            app.History.Execute(description, edits, baseDocument.Revision);
        }
        private void CommitBuild()
        {
            try
            {
                Publish(Mode == RoadToolMode.Curve ? "Dodaj punkt krzywej" : "Dodaj drogę");
                var last = candidates[nextRoadId]; var geometry = previewGeometry.First(p => p.road.Id == nextRoadId).geometry;
                viewport.SelectRoad(last.Id, geometry.Axis.PointAt(0.5));
                bool finish = Mode == RoadToolMode.Curve && pendingAttachment.HasValue;
                var point = pendingPoint.Value;
                if (Mode == RoadToolMode.Straight || finish)
                {
                    if (finish) SetMode(RoadToolMode.Select);
                    else { Cancel(); Status = "Prosta · wskaż początek kolejnej drogi. B: wybierz."; }
                }
                else
                {
                    knots.Add(point); strokeIds.Add(last.Id); firstAttachment = null;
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
        public bool ApplySelectedParameters()
        {
            var road = SelectedRoad;
            if (road == null) { Status = "Najpierw zaznacz drogę."; return false; }
            Cancel();
            try
            {
                var updated = RoadAuthoring.WithParameters(road, LaneWidth, EndHeight);
                var geometry = RoadGeometry.Build(updated);
                if (!app.Document.Area.Contains(geometry.Bounds.Min) || !app.Document.Area.Contains(geometry.Bounds.Max))
                    throw new ArgumentException("Szersza droga wychodzi poza mapę.");
                app.History.Execute("Zmień szerokość i wysokość drogi", new[] { EntityEdit.Update(updated) }, app.Document.Revision);
                Status = $"Zastosowano: {road.Lanes.Count * LaneWidth:0.0} m szerokości, koniec {EndHeight:0.0} m nad poziomem mapy.";
                return true;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { Status = e.Message; return false; }
        }
        private void EditJoin(bool delete)
        {
            var hit = viewport.SelectionHit;
            if (!hit.HasValue || !app.Document.Entities.TryGetValue(hit.Value.OwnerId, out var entity) || !(entity is Road road)) return;
            try
            {
                if (delete && hit.Value.Kind != PickKind.Handle)
                    app.History.Execute("Usuń drogę", new[] { EntityEdit.Delete(road.Id) }, app.Document.Revision);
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
                    var updated = new Road(road.Id, road.Name, alignment, road.Lanes, road.Elevation); RoadGeometry.Build(updated);
                    app.History.Execute(delete ? "Usuń węzeł osi" : "Wstaw węzeł osi", new[] { EntityEdit.Update(updated) }, app.Document.Revision);
                }
                Status = "Zmieniono drogę.";
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { Status = e.Message; }
        }
    }
}

