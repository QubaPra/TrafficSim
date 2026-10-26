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
    public enum RoadToolMode { Select, Straight, Curve }
    [DefaultExecutionOrder(20), RequireComponent(typeof(RoadEditorViewport))]
    public sealed class RoadEditingTool : MonoBehaviour
    {
        [SerializeField] private Material asphaltMaterial, markingMaterial, handleMaterial, structureMaterial;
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
        public WorldPoint? HeightLabelPoint => rendering?.HeightLabelPoint;
        public double SelectedHeightMetres => rendering?.SelectedHeightMetres ?? 0;
        public RoadPreviewState PreviewState => validator.State;
        public bool HasPreviewWarning => validator.State == RoadPreviewState.Valid && !string.IsNullOrEmpty(validator.Result?.Warning);
        public string PreviewDiagnostic { get; private set; } = "";
        public RoadToolMode Mode { get; private set; }
        public double EndHeight { get; set; }
        public double LaneWidth { get; set; } = 3.5;
        public string Status { get; private set; } = "Wybierz narzędzie drogi lub zaznacz obiekt.";
        public Road SelectedRoad => app != null && viewport.SelectionHit.HasValue &&
            app.Document.Entities.TryGetValue(viewport.SelectionHit.Value.OwnerId, out var entity) ? entity as Road : null;

        private void Start()
        {
            app = GetComponent<RoadEditorApplication>(); viewport = GetComponent<RoadEditorViewport>();
            if (!asphaltMaterial || !markingMaterial || !handleMaterial)
            { Debug.LogError("Road tool materials are missing.", this); enabled = false; return; }
            rendering = new RoadRenderWorld(viewport.WorldRoot, viewport.Frame, viewport.Picker, viewport.Camera, asphaltMaterial, markingMaterial, handleMaterial, structureMaterial);
            Placement = new RoadPlacement(viewport, rendering);
        }
        private void OnDisable() => Cancel();
        private void OnDestroy() { validator.Dispose(); rendering?.Dispose(); }
        public void ToggleMode(RoadToolMode requested) => SetMode(Mode == requested ? RoadToolMode.Select : requested);
        public void SetMode(RoadToolMode mode)
        {
            Cancel(); Mode = mode;
            if (mode == RoadToolMode.Select) Placement?.ClearLocks();
            Status = mode == RoadToolMode.Select ? "Wybierz · zaznacz drogę lub uchwyt. Shift: wspólna kotwica." :
                mode == RoadToolMode.Curve ? "Krzywa · klikaj kolejne punkty; kliknięcie istniejącego punktu lub drogi kończy ciąg." : "Prosta · wskaż początek i koniec.";
        }
        public void Cancel()
        {
            knots.Clear(); strokeIds.Clear(); candidates.Clear(); previewGeometry.Clear();
            dragHandle = null; original = null; baseDocument = null; previousPoint = null;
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
            rendering.Synchronize(app.Document, viewport.SelectionHit?.OwnerId); rendering.Update();
            if (!Application.isFocused) { Cancel(); return; }
            if (baseDocument != null && !ReferenceEquals(baseDocument, app.Document))
            { Cancel(); Status = "Dokument zmienił się. Ponów operację."; }
            if (viewport.Panel && viewport.Panel.TextEntryFocused)
            {
                if (dragHandle != null) Cancel();
                else if (queuedCommit != CommitKind.None) { validator.Cancel(); queuedCommit = CommitKind.None; previousPoint = null; rendering.ClearPreview(); }
                return;
            }
            if (Pressed("StraightRoad")) ToggleMode(RoadToolMode.Straight);
            if (Pressed("CurvedRoad")) ToggleMode(RoadToolMode.Curve);
            if (Pressed("Cancel")) { SetMode(RoadToolMode.Select); return; }
            if (Pressed("Undo")) { Cancel(); if (app.History.CanUndo) app.History.Undo(); return; }
            if (Pressed("Redo")) { Cancel(); if (app.History.CanRedo) app.History.Redo(); return; }
            if (Pressed("ContinueRoad")) ContinueFromSelection();
            if (knots.Count > 0)
            {
                var delta = Vector3d.Between(knots[knots.Count - 1], previousPoint ?? viewport.PointerPoint);
                if (Pressed("LockAngle")) { if (!Placement.AngleLocked) Placement.AngleDegrees = Math.Atan2(delta.Z, delta.X) * 180 / Math.PI; Placement.AngleLocked = !Placement.AngleLocked; previousPoint = null; }
                if (Pressed("LockLength")) { if (!Placement.LengthLocked) Placement.LengthMetres = Math.Max(0.1, delta.HorizontalLength); Placement.LengthLocked = !Placement.LengthLocked; previousPoint = null; }
            }
            if (TickPreview()) return;
            if (queuedCommit != CommitKind.None) return;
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
            BuildAttachment? target = Placement.Resolve(app.Document, knots, EndHeight, LaneWidth, continuationTangent ?? firstBuildAttachment?.Tangent, out WorldPoint point);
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
                !Nullable.Equals(previousSnap, Placement.Current?.Key) || previousConfiguration != Placement.Configuration)
                PreviewNew(point, target);
            if (viewport.PointerPressed)
            {
                QueueCommit(CommitKind.Build);
            }
        }
        private void PrepareNext()
        {
            nextRoadId = EntityId.New(); nextLanes = RoadAuthoring.TwoWayLanes(LaneWidth);
            previousPoint = null; previousSnap = null; candidates.Clear(); previewGeometry.Clear(); rendering.ClearPreview();
            validator.Cancel(); queuedCommit = CommitKind.None; shownGeneration = -1; Placement.Reset();
        }
        private void PreviewNew(WorldPoint point, BuildAttachment? target)
        {
            previousPoint = point; previousWidth = LaneWidth; previousHeight = EndHeight;
            previousSnap = Placement.Current?.Key; previousConfiguration = Placement.Configuration;
            pendingPoint = point; pendingBuildAttachment = target;
            var document = baseDocument; var points = knots.ToArray(); var ids = strokeIds.ToArray();
            var id = nextRoadId; var lanes = nextLanes.Select(l => new Lane(l.Id, l.Direction, new MeasuredValue(LaneWidth, DataStatus.Manual))).ToArray();
            bool curve = Mode == RoadToolMode.Curve;
            var first = CopyTangent(firstBuildAttachment); var end = CopyTangent(target);
            var tangent = Placement.TangentSnapping ? continuationTangent : null;
            RequestPreview(ct => RoadBuildProposal.Stroke(document, points, ids, id, lanes, point, curve, first, end, tangent, ct),
                points.Concat(new[] { point }).ToArray(), Placement.Warning);
        }
        private BuildAttachment? CopyTangent(BuildAttachment? value) => !value.HasValue ? null :
            new BuildAttachment(value.Value.Point, value.Value.RoadId, value.Value.Parameter, Placement.TangentSnapping ? value.Value.Tangent : null, value.Value.LaneId, value.Value.AnchorPoint);
        public void ContinueFromSelection()
        {
            var road = SelectedRoad;
            if (road == null) { Status = "Zaznacz drogę blisko końca, od którego chcesz kontynuować."; return; }
            var axis = rendering.GeometryFor(road.Id)?.Axis;
            if (axis == null) { Status = "Droga nie ma poprawnej geometrii."; return; }
            var selected = viewport.SelectionPoint ?? axis.PointAt(road.Alignment.Segments.Count);
            bool atStart = Vector3d.Between(selected, axis.PointAt(0)).Length < Vector3d.Between(selected, axis.PointAt(road.Alignment.Segments.Count)).Length;
            double parameter = atStart ? 0 : road.Alignment.Segments.Count; var point = axis.PointAt(parameter);
            var direction = LanePortPlacement.Direction(axis.AxisDerivative(parameter), atStart, true);
            SetMode(RoadToolMode.Curve); Continuing = true; continuationTangent = direction;
            LaneWidth = road.Lanes[0].WidthMetres.Value ?? 3.5; EndHeight = point.Y; viewport.SetActiveHeight(point.Y); knots.Add(point);
            firstBuildAttachment = new BuildAttachment(point, road.Id, parameter, direction);
            baseDocument = app.Document; PrepareNext(); Status = "Kontynuacja · wskaż następny punkt.";
        }
        private void Drag(bool overUi)
        {
            if (overUi) { if (viewport.PointerReleased) Cancel(); return; }
            if (!viewport.PointerHeld && !viewport.PointerReleased) return;
            if (!viewport.TryPointOnPlane(viewport.ScreenPointer, dragHandle.DisplayPoint.Y, out var point)) return;
            if (viewport.SnapEnabled && !viewport.SnapSuppressed)
                point = new WorldPoint(Math.Round(point.X / viewport.SnapSpacing) * viewport.SnapSpacing, point.Y, Math.Round(point.Z / viewport.SnapSpacing) * viewport.SnapSpacing);
            var move = new WorldPoint(point.X, dragHandle.AxisPoint.Y, point.Z);
            bool anchor = dragHandle.Kind == ControlKind.Start || dragHandle.Kind == ControlKind.End;
            bool shared = anchor && viewport.Input.FindAction("Boost").IsPressed();
            var constraint = viewport.Input.FindAction("FreeTangent").IsPressed() ? TangentMode.Free : !anchor && viewport.Input.FindAction("Boost").IsPressed() ? TangentMode.Mirrored : TangentMode.Aligned;
            if (!previousPoint.HasValue || !previousPoint.Value.Equals(move) || shared != previousShared || constraint != previousConstraint)
            {
                previousPoint = move; previousShared = shared; previousConstraint = constraint;
                var doc = baseDocument; var source = original; int index = dragHandle.Segment; var kind = dragHandle.Kind;
                RequestPreview(ct => shared ? RoadAuthoring.MoveSharedAnchor(doc, source, index, kind, move, cancellation: ct) :
                    new[] { new Road(source.Id, source.Name, AlignmentEditing.Move(source.Alignment, index, kind, move, constraint), source.Lanes, source.Elevation) },
                    new[] { dragHandle.DisplayPoint, point });
            }
            if (viewport.PointerReleased) QueueCommit(CommitKind.Drag);
        }
        private void RequestPreview(Func<CancellationToken, IEnumerable<Road>> create, WorldPoint[] fallback, string warning = null)
        {
            candidates.Clear(); previewGeometry.Clear(); guide = fallback; shownGeneration = -1;
            var doc = baseDocument;
            validator.Request(doc, ct => RoadBuildProposal.Evaluate(doc, create, ct, warning), Time.unscaledTimeAsDouble, CanValidateImmediately(fallback));
            rendering.ShowPending(guide); PreviewDiagnostic = "Sprawdzanie geometrii…";
            Status = "Oczekiwanie na walidację — podgląd nie jest jeszcze zatwierdzony.";
            TickPreview();
        }
        private bool CanValidateImmediately(WorldPoint[] fallback)
        {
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
            if (queuedCommit != CommitKind.None && queuedConfiguration != HashCode.Combine(Placement.Configuration, LaneWidth, EndHeight))
            {
                validator.Cancel(); queuedCommit = CommitKind.None; candidates.Clear(); previewGeometry.Clear(); previousPoint = null;
                rendering.ClearPreview(); Status = "Parametry zmienione — ponów wskazanie punktu."; return true;
            }
            validator.Tick(Time.unscaledTimeAsDouble, app.Document);
            if (validator.ResultGeneration != shownGeneration && (validator.State == RoadPreviewState.Valid || validator.State == RoadPreviewState.Invalid))
            {
                shownGeneration = validator.ResultGeneration; candidates.Clear(); previewGeometry.Clear();
                if (validator.Failure != null)
                { Debug.LogException(validator.Failure, this); PreviewDiagnostic = "Błąd obliczania podglądu. Szczegóły w konsoli."; rendering.ShowInvalid(guide); }
                else if (validator.State == RoadPreviewState.Valid)
                {
                    foreach (var item in validator.Result.Roads) { candidates.Add(item.road.Id, item.road); previewGeometry.Add(item); }
                    rendering.ShowPreviews(previewGeometry); PreviewDiagnostic = validator.Result.Warning ?? "Geometria poprawna.";
                    Status = dragHandle != null ? "Puść LPM, aby zatwierdzić przesunięcie; Esc anuluje." :
                        $"Długość {previewGeometry.Sum(r => r.geometry.Axis.Length):0.0} m · LPM: dodaj{(pendingBuildAttachment.HasValue ? " i zakończ" : "")}.";
                }
                else { PreviewDiagnostic = validator.Result.Error; Status = PreviewDiagnostic; rendering.ShowInvalid(guide); }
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
            queuedConfiguration = HashCode.Combine(Placement.Configuration, LaneWidth, EndHeight); validator.Expedite(Time.unscaledTimeAsDouble);
            Status = "Sprawdzanie wybranego punktu… Esc anuluje zatwierdzenie."; TickPreview();
        }
        private void Publish(string description)
        {
            if (!validator.CanCommit(app.Document)) throw new InvalidOperationException("Podgląd nie jest aktualny lub nie zakończył walidacji.");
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
                bool finish = Mode == RoadToolMode.Curve && pendingBuildAttachment.HasValue;
                var point = pendingPoint.Value;
                if (Mode == RoadToolMode.Straight || finish)
                {
                    if (finish) SetMode(RoadToolMode.Select);
                    else { Cancel(); Status = "Prosta · wskaż początek kolejnej drogi. B: wybierz."; }
                }
                else
                {
                    knots.Add(point); strokeIds.Add(last.Id); firstBuildAttachment = null;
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
            var road = SelectedRoad;
            if (road == null) { Status = "Najpierw zaznacz drogę."; return false; }
            Cancel();
            try
            {
                Road[] updates;
                if (changeHeight) updates = RoadElevationEditing.SetLevel(app.Document, road, EndHeight, changeWidth ? LaneWidth : (double?)null);
                else
                {
                    RoadAuthoring.ValidateParameters(LaneWidth, EndHeight);
                    updates = new[] { new Road(road.Id, road.Name, road.Alignment, road.Lanes.Select(l => new Lane(l.Id, l.Direction, new MeasuredValue(LaneWidth, DataStatus.Manual))), road.Elevation) };
                }
                RoadGeometry selectedGeometry = null;
                foreach (var updated in updates)
                {
                    var geometry = RoadGeometry.Build(updated);
                    if (!app.Document.Area.Contains(geometry.Bounds.Min) || !app.Document.Area.Contains(geometry.Bounds.Max)) throw new ArgumentException("Nawierzchnia wychodzi poza mapę.");
                    if (updated.Id == road.Id) selectedGeometry = geometry;
                }
                app.History.Execute(changeHeight ? "Ustaw wysokość odcinka i połączonych kotwic" : "Zmień szerokość drogi", updates.Select(EntityEdit.Update), app.Document.Revision);
                viewport.SelectRoad(road.Id, selectedGeometry.Axis.PointAt(road.Alignment.Segments.Count * 0.5));
                if (changeHeight) viewport.SetActiveHeight(EndHeight);
                Status = changeHeight ? $"Odcinek na {EndHeight:0.0} m; dostosowano {updates.Length - 1} sąsiednich odc. Ctrl+Z: cofnij." : $"Zastosowano szerokość {road.Lanes.Count * LaneWidth:0.0} m; profil wysokości zachowany.";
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

