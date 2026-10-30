using System;
using System.Linq;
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
        private DoubleField angleField, buildLength;
        private RoadPhysicalPanel physical;
        private RoadElevationPanel elevation;
        private RoadSpeedPanel speeds;private JunctionTrafficPanel traffic;private RoadCrossingPanel crossings;private RoadSignalPanel signals;private RoadBoundaryPanel boundaries;
        private Button grid, snap, filter, undo, redo;
        private Label coordinates, message;
        private Label modeName, parameterSummary;
        private Button selectTool, straightTool, curveTool;
        private double selectedStartHeight, selectedEndHeight;
        private Label previewBadge, diagnostics, cursorHint, heightHint;
        private Button continueTool, roadSnap, tangentSnap, angleLock, lengthLock;
        private MapArea displayedArea;
        private float nextRefresh;
        private bool started;
        private Label hoverTip;
        private BuildWorkspaceNavigation buildNavigation;
        private BuildWorkspaceToolbar buildToolbar;
        private string hoverText;
        private float hoverSince;
        private RoadProfilePanel profiles;
        private SelectionOverlay selectionOverlay;
        private MapFilePanel mapFiles;
        private Road[] displayedGroup=Array.Empty<Road>();
        private Button splitRoad,mergeRoads;
        private Label networkSummary,networkDetails;
        private NetworkCompilation shownCompilation;
        private JunctionPanel junctions;
        private DoubleField levelHeight;private Toggle levelEnabled;private Label supportSummary;
        private void Start() { started = true; Bind(); }
        private void OnEnable() { if (started) Bind(); }
        private void OnDisable() { if (viewport) viewport.Panel = null; }
        private void OnDestroy() { buildToolbar?.Dispose(); buildNavigation?.Dispose(); }
        private void Bind()
        {
            document = GetComponent<UIDocument>(); viewport = GetComponent<RoadEditorViewport>(); application = GetComponent<RoadEditorApplication>();
            roads = GetComponent<RoadEditingTool>();
            viewport.Panel = this;
            var current = document.rootVisualElement;
            if (ReferenceEquals(root, current)) return;
            root = current; root.pickingMode = PickingMode.Ignore; root.AddToClassList("document-root");
            buildToolbar?.Dispose(); buildNavigation?.Dispose();
            buildNavigation = new BuildWorkspaceNavigation(root.Q("buildWorkspace"), roads, application);
            mapFiles=new MapFilePanel(root.Q<Foldout>("mapFiles"),application,roads);
            buildToolbar=new BuildWorkspaceToolbar(root.Q("buildWorkspace"),viewport,roads,root.Q<Foldout>("mapFiles"),mapFiles.RefreshFiles);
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
            previewBadge = root.Q<Label>("previewBadge"); diagnostics = root.Q<Label>("buildDiagnostics"); cursorHint = root.Q<Label>("cursorHint");
            heightHint = root.Q<Label>("heightHint");
            levelHeight=root.Q<DoubleField>("levelViewHeight");levelHeight.isDelayed=true;levelEnabled=root.Q<Toggle>("levelViewEnabled");supportSummary=root.Q<Label>("supportSummary");
            void Level(){try{viewport.SetLevelView(levelEnabled.value,levelHeight.value);}catch(ArgumentException e){roads.ReportStatus(e.Message);levelHeight.SetValueWithoutNotify(viewport.LevelViewHeight);}}
            levelHeight.RegisterValueChangedCallback(_=>Level());levelEnabled.RegisterValueChangedCallback(_=>Level());
            root.Q<Button>("levelViewFromSelection").clicked+=()=>{if(!viewport.SelectionPoint.HasValue){roads.ReportStatus("Zaznacz drogę lub skrzyżowanie.");return;}levelHeight.SetValueWithoutNotify(viewport.SelectionPoint.Value.Y);levelEnabled.SetValueWithoutNotify(true);Level();ReleaseTextFocus();};
            continueTool = root.Q<Button>("continueTool"); continueTool.clicked += () => roads.ContinueFromSelection();
            roadSnap = root.Q<Button>("roadSnap"); tangentSnap = root.Q<Button>("tangentSnap");
            roadSnap.clicked += () => roads.Placement.RoadSnapping = !roads.Placement.RoadSnapping;
            tangentSnap.clicked += () => roads.Placement.TangentSnapping = !roads.Placement.TangentSnapping;
            angleLock = root.Q<Button>("angleLock"); lengthLock = root.Q<Button>("lengthLock");
            angleLock.clicked += () => roads.Placement.AngleLocked = !roads.Placement.AngleLocked;
            lengthLock.clicked += () => roads.Placement.LengthLocked = !roads.Placement.LengthLocked;
            var settings = root.Q<VisualElement>("viewSettings"); var properties = root.Q<VisualElement>("roadProperties");
            void Expand(VisualElement element)
            {
                element.ToggleInClassList("hidden");
                root.Q<ScrollView>("sidebar").EnableInClassList("expanded", !settings.ClassListContains("hidden") || !properties.ClassListContains("hidden") || !root.Q("laneEditor").ClassListContains("hidden") || !root.Q("networkPanel").ClassListContains("hidden") || !root.Q("junctionPanel").ClassListContains("hidden") || (!root.Q("physicalPanel").ClassListContains("hidden") && root.Q<Foldout>("physicalPanel").value) || (!root.Q("elevationPanel").ClassListContains("hidden") && root.Q<Foldout>("elevationPanel").value) || (!root.Q("speedPanel").ClassListContains("hidden") && root.Q<Foldout>("speedPanel").value) || (!root.Q("junctionTrafficPanel").ClassListContains("hidden") && root.Q<Foldout>("junctionTrafficPanel").value) || (!root.Q("crossingPanel").ClassListContains("hidden") && root.Q<Foldout>("crossingPanel").value) || (!root.Q("signalPanel").ClassListContains("hidden") && root.Q<Foldout>("signalPanel").value) || (!root.Q("boundaryPanel").ClassListContains("hidden") && root.Q<Foldout>("boundaryPanel").value));
            }
            root.Q<Button>("settingsToggle").clicked += () => Expand(settings);
            root.Q<Button>("propertiesToggle").clicked += () => Expand(properties);
            root.Q<Button>("networkToggle").clicked+=()=>Expand(root.Q("networkPanel"));
            splitRoad=root.Q<Button>("splitRoad");mergeRoads=root.Q<Button>("mergeRoads");
            splitRoad.clicked+=()=>roads.SplitSelected();mergeRoads.clicked+=()=>roads.MergeSelected();
            networkSummary=root.Q<Label>("networkSummary");networkDetails=root.Q<Label>("networkDetails");
            void Compile(bool ready){var result=application.CompileNetwork(ready);shownCompilation=result;networkSummary.text=result.Summary;networkDetails.text=string.Join("\n",result.Issues.Take(30).Select(i=>$"{(i.Severity==NetworkSeverity.Error?"Błąd":i.Severity==NetworkSeverity.Warning?"Uwaga":"Informacja")}: {i.Message}"))+(result.Issues.Count>30?$"\n…oraz {result.Issues.Count-30} kolejnych.":"");}
            root.Q<Button>("compileDraft").clicked+=()=>Compile(false);root.Q<Button>("compileReady").clicked+=()=>Compile(true);
            root.Q<Button>("networkDetailsToggle").clicked+=()=>networkDetails.ToggleInClassList("hidden");
            laneWidth = MixedDoubleField.Replace(root.Q<DoubleField>("laneWidth")); endHeight = MixedDoubleField.Replace(root.Q<DoubleField>("endHeight"));
            foreach (var field in new[] { width, length, height, laneWidth, endHeight }) field.isDelayed = true;
            angleField = root.Q<DoubleField>("buildAngle"); buildLength = root.Q<DoubleField>("buildLength");
            angleField.isDelayed = true; buildLength.isDelayed = true;
            angleField.RegisterValueChangedCallback(evt =>
            {
                if (double.IsNaN(evt.newValue) || double.IsInfinity(evt.newValue)) { angleField.SetValueWithoutNotify(roads.Placement.AngleDegrees); return; }
                roads.Placement.AngleDegrees = evt.newValue % 360; roads.Placement.AngleLocked = true;
            });
            buildLength.RegisterValueChangedCallback(evt =>
            {
                if (double.IsNaN(evt.newValue) || evt.newValue < 0.1 || evt.newValue > 100000) { buildLength.SetValueWithoutNotify(roads.Placement.LengthMetres); message.text = "Długość: 0,1–100 000 m."; return; }
                roads.Placement.LengthMetres = evt.newValue; roads.Placement.LengthLocked = true; message.text = "";
            });
            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Tab || roads.Mode == RoadToolMode.Select || TextEntryFocused) return;
                root.focusController.IgnoreEvent(evt); evt.StopPropagation();
            }, TrickleDown.TrickleDown);
            laneWidth.RegisterValueChangedCallback(evt =>
            {
                if (double.IsNaN(evt.newValue) || evt.newValue < 2 || evt.newValue > 10) { laneWidth.SetValueWithoutNotify(roads.LaneWidth); message.text = "Szerokość pasa: 2–10 m."; }
                else
                {
                    roads.LaneWidth=evt.newValue;
                    if(roads.Mode==RoadToolMode.Select && roads.SelectedRoads.Count>0){if(!roads.ApplySelectedParameters(changeHeight:false))message.text=roads.Status;displayedGroup=Array.Empty<Road>();}
                    else roads.SetUniformNewWidth(evt.newValue);
                }
            });
            endHeight.RegisterValueChangedCallback(evt =>
            {
                if (double.IsNaN(evt.newValue) || Math.Abs(evt.newValue) > 10000) { endHeight.SetValueWithoutNotify(roads.EndHeight); message.text = "Wysokość końca: ±10 000 m."; }
                else
                {
                    roads.EndHeight=evt.newValue;
                    if(roads.Mode==RoadToolMode.Select && roads.SelectedRoads.Count>0){if(!roads.ApplySelectedParameters(changeHeight:true,changeWidth:false))message.text=roads.Status;displayedGroup=Array.Empty<Road>();}
                    else message.text="";
                }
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
            profiles=new RoadProfilePanel(root,roads,viewport);
            junctions=new JunctionPanel(root,roads);
            physical=new RoadPhysicalPanel(root,roads);
            elevation=new RoadElevationPanel(root,roads);
            speeds=new RoadSpeedPanel(root,roads);traffic=new JunctionTrafficPanel(root,roads);crossings=new RoadCrossingPanel(root,roads);signals=new RoadSignalPanel(root,roads);boundaries=new RoadBoundaryPanel(root,roads,application);
            selectionOverlay=new SelectionOverlay();root.Add(selectionOverlay);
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
                return focus != null && (buildNavigation?.HasTextFocus(focus)==true || levelHeight.Contains(focus) || width.Contains(focus) || length.Contains(focus) || height.Contains(focus) || laneWidth.Contains(focus) || endHeight.Contains(focus) || angleField.Contains(focus) || buildLength.Contains(focus) || profiles?.HasTextFocus(focus)==true || junctions?.HasTextFocus(focus)==true || boundaries?.HasTextFocus(focus)==true || signals?.HasTextFocus(focus)==true || crossings?.HasTextFocus(focus)==true || traffic?.HasTextFocus(focus)==true || speeds?.HasTextFocus(focus)==true || elevation?.HasTextFocus(focus)==true || physical?.HasTextFocus(focus)==true || mapFiles?.HasTextFocus(focus)==true);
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
            buildNavigation?.Tick();buildToolbar?.Tick();
            selectionOverlay?.SetPoints(roads?.LassoPoints);
            if (root == null || !application || application.History == null || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            profiles?.Refresh();
            junctions?.Refresh();
            physical?.Refresh();
            elevation?.Refresh();
            speeds?.Refresh();traffic?.Refresh();crossings?.Refresh();signals?.Refresh();boundaries?.Refresh();
            splitRoad.SetEnabled(roads.Mode==RoadToolMode.Select&&roads.SelectedRoads.Count==1);
            mergeRoads.SetEnabled(roads.Mode==RoadToolMode.Select&&roads.SelectedRoads.Count==2);
            if(shownCompilation!=null&&application.CurrentCompilation==null){networkSummary.text="Mapa zmieniona · sprawdź sieć ponownie.";networkDetails.text="";shownCompilation=null;}
            var area = application.Document.Area;
            if (!ReferenceEquals(displayedArea, area))
            {
                width.SetValueWithoutNotify(area.Width); length.SetValueWithoutNotify(area.Length); displayedArea = area;
            }
            if (!TextEntryFocused) height.SetValueWithoutNotify(viewport.ActiveHeight);
            height.tooltip = "Wysokość swobodnego początku nowej drogi. Wybieranie i edycja istniejących dróg działają na wszystkich poziomach.";
            var group=roads.Mode==RoadToolMode.Select?roads.SelectedRoads.ToArray():Array.Empty<Road>();
            var selected=group.FirstOrDefault();
            if (!displayedGroup.SequenceEqual(group) && !TextEntryFocused)
            {
                displayedGroup=group;
                if (selected != null)
                {
                    var widths=group.SelectMany(r=>r.Lanes.Where(l=>l.IsMotorLane)).Select(l=>l.WidthMetres.Value??double.NaN).ToArray();
                    roads.LaneWidth=widths.Length>0&&!double.IsNaN(widths[0])?widths[0]:3.5;
                    bool mixedWidth=widths.Length==0||widths.Any(v=>double.IsNaN(v)||Math.Abs(v-roads.LaneWidth)>1e-7);
                    var axes=group.Select(r=>AlignmentTable.Build(r.Alignment,r.Elevation)).ToArray();
                    var axis=axes[0];selectedStartHeight=axis.PointAt(0).Y;selectedEndHeight=axis.PointAt(selected.Alignment.Segments.Count).Y;
                    bool mixedHeight=axes.SelectMany(a=>a.Samples).Any(s=>Math.Abs(s.Point.Y-selectedStartHeight)>1e-7);
                    endHeight.tooltip=mixedHeight?$"Zmienna wysokość: {axes.SelectMany(a=>a.Samples).Min(s=>s.Point.Y):0.##}–{axes.SelectMany(a=>a.Samples).Max(s=>s.Point.Y):0.##} m. Wpisanie liczby wypłaszczy zaznaczone odcinki do tego poziomu.":"Wpisanie liczby ustawia poziom zaznaczonych odcinków i dopasowuje końce sąsiadów.";
                    roads.EndHeight = selectedEndHeight;
                    laneWidth.showMixedValue=mixedWidth;endHeight.showMixedValue=mixedHeight;
                    laneWidth.SetValueWithoutNotify(mixedWidth?double.NaN:roads.LaneWidth);endHeight.SetValueWithoutNotify(mixedHeight?double.NaN:roads.EndHeight);
                }
                else {laneWidth.showMixedValue=false;endHeight.showMixedValue=false;laneWidth.SetValueWithoutNotify(roads.LaneWidth);endHeight.SetValueWithoutNotify(roads.EndHeight);endHeight.tooltip="Wysokość następnego punktu nowej drogi. Enter zatwierdza.";}
            }
            selectTool.EnableInClassList("tool-selected", roads.Mode == RoadToolMode.Select);
            straightTool.EnableInClassList("tool-selected", roads.Mode == RoadToolMode.Straight);
            curveTool.EnableInClassList("tool-selected", roads.Mode == RoadToolMode.Curve);
            root.Q<Button>("junctionTool").EnableInClassList("tool-selected",roads.Mode==RoadToolMode.JunctionT);
            modeName.text = "Tryb: " + (roads.Mode == RoadToolMode.Select ? "Wybierz" : roads.Mode == RoadToolMode.Straight ? "Prosta" : roads.Mode==RoadToolMode.Curve?"Krzywa":"Skrzyżowanie T");
            if (roads.Continuing) modeName.text += " · kontynuacja";
            continueTool.SetEnabled(roads.Mode==RoadToolMode.Select&&(selected!=null||roads.SelectedJunction!=null));
            continueTool.text=roads.SelectedJunction!=null?"Kontynuuj wlot skrzyżowania":"Kontynuuj zaznaczoną drogę";
            roadSnap.text = "Przyciąganie do dróg: " + (roads.Placement.RoadSnapping ? "włączone" : "wyłączone");
            tangentSnap.text = "Styczne: " + (roads.Placement.TangentSnapping ? "włączone" : "wyłączone");
            angleLock.text = roads.Placement.AngleLocked ? "Kąt zablokowany [K]" : "Blokuj kąt [K]";
            lengthLock.text = roads.Placement.LengthLocked ? "Długość zablokowana [L]" : "Blokuj długość [L]";
            if (!TextEntryFocused) { angleField.SetValueWithoutNotify(roads.Placement.AngleDegrees); buildLength.SetValueWithoutNotify(roads.Placement.LengthMetres); }
            var state = roads.PreviewState;
            previewBadge.text = state == RoadPreviewState.Pending ? "Sprawdzanie…" : state == RoadPreviewState.Valid ? "Można zbudować" : state == RoadPreviewState.Invalid ? "Nie można zbudować" : "Gotowy";
            if (roads.HasPreviewWarning) previewBadge.text += " · uwaga";
            foreach (var item in new[] { RoadPreviewState.Pending, RoadPreviewState.Valid, RoadPreviewState.Invalid }) previewBadge.EnableInClassList(item.ToString().ToLowerInvariant(), state == item);
            diagnostics.text = roads.PreviewDiagnostic;
            supportSummary.text=roads.SupportDiagnostic??string.Empty;
            levelEnabled.SetValueWithoutNotify(viewport.LevelViewEnabled);if(!TextEntryFocused)levelHeight.SetValueWithoutNotify(viewport.LevelViewHeight);
            var heightPoint = roads.HeightLabelPoint;
            bool showHeight = heightPoint.HasValue;
            if (showHeight)
            {
                var screen = viewport.Camera.WorldToScreenPoint(viewport.Frame.ToLocal(heightPoint.Value));
                showHeight = screen.z > 0 && screen.x >= 0 && screen.x <= Screen.width && screen.y >= 0 && screen.y <= Screen.height;
                if (showHeight)
                {
                    var position = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height-screen.y));
                    heightHint.style.translate = new Translate(Mathf.Clamp(position.x+10,0,Mathf.Max(0,root.layout.width-200)),Mathf.Clamp(position.y-65,0,Mathf.Max(0,root.layout.height-70)));
                    heightHint.text = $"Droga Y={roads.SelectedHeightMetres:+0.0;-0.0;0.0} m\nGrunt Y=0 m";
                    heightHint.EnableInClassList("invalid", roads.SelectedHeightMetres < 0);
                }
            }
            heightHint.EnableInClassList("hidden", !showHeight);
            bool showHint = viewport.HasPointer && roads.Mode != RoadToolMode.Select;
            cursorHint.EnableInClassList("hidden", !showHint);
            if (showHint)
            {
                cursorHint.text = state == RoadPreviewState.Invalid ? roads.PreviewDiagnostic : state == RoadPreviewState.Pending ? "Sprawdzanie… Esc anuluje" : roads.Placement.Description;
                if (roads.HasPreviewWarning) cursorHint.text += "\nUwaga: " + roads.PreviewDiagnostic;
                foreach (var item in new[] { RoadPreviewState.Pending, RoadPreviewState.Valid, RoadPreviewState.Invalid }) cursorHint.EnableInClassList(item.ToString().ToLowerInvariant(), state == item);
                var position = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(viewport.ScreenPointer.x, Screen.height - viewport.ScreenPointer.y));
                // Position is runtime data; appearance remains in USS.
                cursorHint.style.translate = new Translate(Mathf.Clamp(position.x + 18, 0, Mathf.Max(0, root.layout.width - 310)), Mathf.Clamp(position.y + 20, 0, Mathf.Max(0, root.layout.height - 90)));
            }
            endHeight.label = selected == null ? "Koniec Y [m]" : "Poziom Y [m]";
            parameterSummary.text = selected == null ? $"Pasy ruchu: {roads.NewProfile.Lanes.Count(l=>l.IsMotorLane)} · szerokość {roads.NewProfile.Lanes.Sum(l=>l.WidthAt(0,100)):0.0}→{roads.NewProfile.Lanes.Sum(l=>l.WidthAt(100,100)):0.0} m · koniec {roads.EndHeight:0.0} m." :
                $"Zaznaczono {group.Length} odc. Zmiany działają od razu; — oznacza różne wartości. Zmiana Y poziomuje wybrane odcinki i dopasowuje sąsiadów.";
            grid.text = $"Siatka [G]: {(viewport.GridVisible ? "włączona" : "wyłączona")} · {viewport.GridSpacing:0.##} m";
            snap.text = $"Siatka [H]: {(viewport.SnapEnabled ? "włączona" : "wyłączona")} · {viewport.SnapSpacing:0.##} m";
            filter.text = "Filtr budowania: " + (viewport.FilterHeight ? "włączony" : "wszystkie poziomy");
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
