using System;
using TrafficSim.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    [RequireComponent(typeof(UIDocument), typeof(RoadEditorViewport))]
    public sealed class ViewportPanel : MonoBehaviour
    {
        private UIDocument document;
        private RoadEditorViewport viewport;
        private RoadEditorApplication application;
        private VisualElement root;
        private DoubleField width, length, height;
        private Button grid, snap, filter, undo, redo;
        private Label coordinates, message;
        private MapArea displayedArea;
        private float nextRefresh;
        private bool started;
        private void Start() { started = true; Bind(); }
        private void OnEnable() { if (started) Bind(); }
        private void OnDisable() { if (viewport) viewport.Panel = null; }
        private void Bind()
        {
            document = GetComponent<UIDocument>(); viewport = GetComponent<RoadEditorViewport>(); application = GetComponent<RoadEditorApplication>();
            viewport.Panel = this;
            var current = document.rootVisualElement;
            if (ReferenceEquals(root, current)) return;
            root = current; root.pickingMode = PickingMode.Ignore;
            width = root.Q<DoubleField>("mapWidth"); length = root.Q<DoubleField>("mapLength"); height = root.Q<DoubleField>("pickHeight");
            coordinates = root.Q<Label>("coordinates"); message = root.Q<Label>("message");
            grid = root.Q<Button>("toggleGrid"); snap = root.Q<Button>("toggleSnap"); filter = root.Q<Button>("toggleHeightFilter");
            undo = root.Q<Button>("undo"); redo = root.Q<Button>("redo");
            root.Q<Button>("topView").clicked += () => viewport.SetOblique(false);
            root.Q<Button>("obliqueView").clicked += () => viewport.SetOblique(!viewport.IsOblique);
            root.Q<Button>("resetView").clicked += () => viewport.ResetView();
            grid.clicked += () => viewport.GridVisible = !viewport.GridVisible;
            snap.clicked += () => viewport.SnapEnabled = !viewport.SnapEnabled;
            filter.clicked += () => viewport.FilterHeight = !viewport.FilterHeight;
            height.RegisterValueChangedCallback(evt =>
            {
                try { viewport.SetActiveHeight(evt.newValue); message.text = ""; }
                catch (ArgumentException) { message.text = "Wysokość musi mieścić się między -10 000 a 10 000 m."; height.SetValueWithoutNotify(viewport.ActiveHeight); }
            });
            root.Q<Button>("applyArea").clicked += ApplyArea;
            undo.clicked += () => { if (application.History.CanUndo) application.History.Undo(); };
            redo.clicked += () => { if (application.History.CanRedo) application.History.Redo(); };
        }
        private void ApplyArea()
        {
            double w = width.value, l = length.value;
            if (double.IsNaN(w) || double.IsNaN(l) || w < 8 || l < 8 || w > 100000000 || l > 100000000)
            { message.text = "Wymiary muszą mieścić się między 8 a 100 000 000 m."; return; }
            var centre = application.Document.Area.Centre;
            application.History.ResizeMap(new MapArea(centre.X - w / 2, centre.Z - l / 2, centre.X + w / 2, centre.Z + l / 2), application.Document.Revision);
            ReleaseTextFocus(); message.text = "Zmieniono granice mapy. Możesz cofnąć tę operację.";
        }
        public bool TextEntryFocused
        {
            get
            {
                var focus = root?.focusController?.focusedElement as VisualElement;
                return focus != null && (width.Contains(focus) || length.Contains(focus) || height.Contains(focus));
            }
        }
        public void ReleaseTextFocus() => root?.focusController?.focusedElement?.Blur();
        public bool IsPointerOverUI(Vector2 screen)
        {
            if (root?.panel == null) return false;
            Vector2 point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            var picked = root.panel.Pick(point);
            return picked != null && picked != root;
        }
        private void Update()
        {
            if (root == null || !application || application.History == null || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            var area = application.Document.Area;
            if (!ReferenceEquals(displayedArea, area))
            {
                width.SetValueWithoutNotify(area.Width); length.SetValueWithoutNotify(area.Length); displayedArea = area;
            }
            if (!TextEntryFocused) height.SetValueWithoutNotify(viewport.ActiveHeight);
            grid.text = $"Siatka [G]: {(viewport.GridVisible ? "włączona" : "wyłączona")} · {viewport.GridSpacing:0.##} m";
            snap.text = $"Przyciąganie [H]: {(viewport.SnapEnabled ? "włączone" : "wyłączone")} · {viewport.SnapSpacing:0.##} m";
            filter.text = "Filtr wysokości: " + (viewport.FilterHeight ? "aktywny" : "wszystkie poziomy");
            undo.SetEnabled(application.History.CanUndo); redo.SetEnabled(application.History.CanRedo);
            coordinates.text = viewport.HasPointer
                ? $"X {viewport.PointerPoint.X:0.00} m    Z {viewport.PointerPoint.Z:0.00} m    Y {viewport.PointerPoint.Y:0.00} m    |    LPM: zaznacz punkt · F: wycentruj"
                : "Wskaż punkt na mapie. Drogi będzie można budować w kolejnych etapach.";
        }
    }
}
