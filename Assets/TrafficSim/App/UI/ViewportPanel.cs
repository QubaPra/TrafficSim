using System;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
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
        private RoadEditingTool roads;
        private VisualElement root;
        private DoubleField width, length, height;
        private DoubleField laneWidth, endHeight;
        private Button grid, snap, filter, undo, redo;
        private Label coordinates, message;
        private Label modeName, parameterSummary;
        private Button selectTool, straightTool, curveTool, applySelected;
        private Road displayedSelection;
        private MapArea displayedArea;
        private float nextRefresh;
        private bool started;
        private Label hoverTip;
        private string hoverText;
        private float hoverSince;
        private void Start() { started = true; Bind(); }
        private void OnEnable() { if (started) Bind(); }
        private void OnDisable() { if (viewport) viewport.Panel = null; }
        private void Bind()
        {
            document = GetComponent<UIDocument>(); viewport = GetComponent<RoadEditorViewport>(); application = GetComponent<RoadEditorApplication>();
            roads = GetComponent<RoadEditingTool>();
            viewport.Panel = this;
            var current = document.rootVisualElement;
            if (ReferenceEquals(root, current)) return;
            root = current; root.pickingMode = PickingMode.Ignore; root.AddToClassList("document-root");
            width = root.Q<DoubleField>("mapWidth"); length = root.Q<DoubleField>("mapLength"); height = root.Q<DoubleField>("pickHeight");
            coordinates = root.Q<Label>("coordinates"); message = root.Q<Label>("message");
            hoverTip = root.Q<Label>("hoverTip");
            grid = root.Q<Button>("toggleGrid"); snap = root.Q<Button>("toggleSnap"); filter = root.Q<Button>("toggleHeightFilter");
            undo = root.Q<Button>("undo"); redo = root.Q<Button>("redo");
            selectTool = root.Q<Button>("selectTool"); straightTool = root.Q<Button>("straightTool"); curveTool = root.Q<Button>("curveTool");
            selectTool.clicked += () => roads.SetMode(RoadToolMode.Select);
            straightTool.clicked += () => roads.ToggleMode(RoadToolMode.Straight);
            curveTool.clicked += () => roads.ToggleMode(RoadToolMode.Curve);
            modeName = root.Q<Label>("modeName"); parameterSummary = root.Q<Label>("parameterSummary");
            applySelected = root.Q<Button>("applySelected");
            applySelected.clicked += () => { ReleaseTextFocus(); roads.ApplySelectedParameters(); };
            var settings = root.Q<VisualElement>("viewSettings"); var properties = root.Q<VisualElement>("roadProperties");
            void Expand(VisualElement element)
            {
                element.ToggleInClassList("hidden");
                root.Q<ScrollView>("sidebar").EnableInClassList("expanded", !settings.ClassListContains("hidden") || !properties.ClassListContains("hidden"));
            }
            root.Q<Button>("settingsToggle").clicked += () => Expand(settings);
            root.Q<Button>("propertiesToggle").clicked += () => Expand(properties);
            laneWidth = root.Q<DoubleField>("laneWidth"); endHeight = root.Q<DoubleField>("endHeight");
            foreach (var field in new[] { width, length, height, laneWidth, endHeight }) field.isDelayed = true;
            laneWidth.RegisterValueChangedCallback(evt =>
            {
                if (double.IsNaN(evt.newValue) || evt.newValue < 2 || evt.newValue > 10) { laneWidth.SetValueWithoutNotify(roads.LaneWidth); message.text = "Szerokość pasa: 2–10 m."; }
                else { roads.LaneWidth = evt.newValue; message.text = ""; }
            });
            endHeight.RegisterValueChangedCallback(evt =>
            {
                if (double.IsNaN(evt.newValue) || Math.Abs(evt.newValue) > 10000) { endHeight.SetValueWithoutNotify(roads.EndHeight); message.text = "Wysokość końca: ±10 000 m."; }
                else { roads.EndHeight = evt.newValue; message.text = ""; }
            });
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
                return focus != null && (width.Contains(focus) || length.Contains(focus) || height.Contains(focus) || laneWidth.Contains(focus) || endHeight.Contains(focus));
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
            var selected = roads.Mode == RoadToolMode.Select ? roads.SelectedRoad : null;
            if (!ReferenceEquals(selected, displayedSelection) && !TextEntryFocused)
            {
                displayedSelection = selected;
                if (selected != null)
                {
                    roads.LaneWidth = selected.Lanes[0].WidthMetres.Value ?? 3.5;
                    var axis = AlignmentTable.Build(selected.Alignment, selected.Elevation);
                    roads.EndHeight = axis.PointAt(selected.Alignment.Segments.Count).Y;
                    laneWidth.SetValueWithoutNotify(roads.LaneWidth); endHeight.SetValueWithoutNotify(roads.EndHeight);
                }
            }
            selectTool.EnableInClassList("tool-selected", roads.Mode == RoadToolMode.Select);
            straightTool.EnableInClassList("tool-selected", roads.Mode == RoadToolMode.Straight);
            curveTool.EnableInClassList("tool-selected", roads.Mode == RoadToolMode.Curve);
            modeName.text = "Tryb: " + (roads.Mode == RoadToolMode.Select ? "Wybierz" : roads.Mode == RoadToolMode.Straight ? "Prosta" : "Krzywa");
            applySelected.SetEnabled(selected != null);
            parameterSummary.text = $"{(selected == null ? "Nowa droga" : "Po zastosowaniu")}: {(selected?.Lanes.Count ?? 2) * roads.LaneWidth:0.0} m łącznie · koniec {roads.EndHeight:0.0} m nad poziomem mapy.";
            grid.text = $"Siatka [G]: {(viewport.GridVisible ? "włączona" : "wyłączona")} · {viewport.GridSpacing:0.##} m";
            snap.text = $"Przyciąganie [H]: {(viewport.SnapEnabled ? "włączone" : "wyłączone")} · {viewport.SnapSpacing:0.##} m";
            filter.text = "Filtr wysokości: " + (viewport.FilterHeight ? "aktywny" : "wszystkie poziomy");
            undo.SetEnabled(application.History.CanUndo); redo.SetEnabled(application.History.CanRedo);
            coordinates.text = roads.Status + (viewport.HasPointer ? $"    |    X {viewport.PointerPoint.X:0.0}  Z {viewport.PointerPoint.Z:0.0}  Y {viewport.PointerPoint.Y:0.0} m" : "");
            var picked = root.panel?.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(viewport.ScreenPointer.x, Screen.height - viewport.ScreenPointer.y)));
            while (picked != null && string.IsNullOrEmpty(picked.tooltip)) picked = picked.parent;
            string tooltip = picked?.tooltip ?? "";
            if (tooltip != hoverText) { hoverText = tooltip; hoverSince = Time.unscaledTime; }
            hoverTip.text = hoverText;
            hoverTip.EnableInClassList("hidden", string.IsNullOrEmpty(hoverText) || Time.unscaledTime - hoverSince < 0.45f);
        }
    }
}
