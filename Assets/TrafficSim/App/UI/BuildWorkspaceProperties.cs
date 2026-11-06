using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using TrafficSim.Network;
using TrafficSim.Core;
using EntityId = TrafficSim.Core.EntityId;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    /// <summary>Build drafts and road editing through the existing transactional world commands.</summary>
    internal sealed partial class BuildWorkspaceProperties : IDisposable
    {
        private readonly VisualElement root;
        private readonly RoadEditingTool tool;
        private readonly RoadEditorApplication app;
        private Road observedRoad;
        private Junction observedJunction;
        private int selectedMovement;
        private int contextVersion = -1;
        public void BeginJunctionBuild()
        {
            tool.SetMode(RoadToolMode.JunctionT);
            int templateIndex = draft.TemplateIndex >= 0
                ? draft.TemplateIndex
                : draft.Id == "t-11" ? 0 : draft.Id.StartsWith("r-") ? (draft.RingLanes > 1 ? 4 : 3) : 1;
            tool.SetJunctionTemplate(templateIndex);
            if (tool.JunctionSettings.Roundabout == null) draft.Radius = (float)tool.JunctionSettings.Approaches.Average(a=>a.Distance);
            else LoadRoundaboutFromSettings(tool.JunctionSettings.Roundabout);
            observedJunction = null; PublishJunction();
        }
        private void LoadRoundaboutFromSettings(RoundaboutSettings round)
        {
            if (round == null) return;
            draft.Diameter = (float)(round.IslandRadius * 2);
            draft.RingLanes = round.LaneCount;
            draft.ShapeKind = round.Shape.Kind;
            draft.Squareness = (float)round.Shape.Squareness;
            draft.TurboArms = round.Shape.TurboArms;
            draft.TurboStep = (float)round.Shape.TurboStep;
            draft.TurboRotation = (float)round.Shape.Rotation;
            draft.TurbineSeparators = round.TurbineSeparators;
            draft.TurbineSeparatorKind = round.TurbineSeparatorKind == JunctionIslandKind.Painted ? "painted" : round.TurbineSeparatorKind == JunctionIslandKind.Traversable ? "traversable" : "raised";
            draft.TransitCorridor = round.TransitCorridor.Enabled;
            draft.TransitAngle = (float)round.TransitCorridor.AngleDegrees;
            draft.TransitWidth = (float)round.TransitCorridor.WidthMetres;
            draft.SplitterIslands = round.SplitterIslands;
            draft.SplitterWidth = (float)round.SplitterWidth;
            draft.SplitterLength = (float)round.SplitterLength;
            draft.SplitterKind = round.SplitterKind == JunctionIslandKind.Painted ? "painted" : "raised";
            draft.ApproachDeflection = (float)round.ApproachDeflection;
            draft.RoundaboutControl = round.ControlMode == RoundaboutControlMode.Signals ? "signals" : round.ControlMode == RoundaboutControlMode.None ? "none" : "signs";
        }
        private bool PublishJunction()
        {
            try
            {
                var basis = tool.Mode == RoadToolMode.Select ? tool.SelectedJunction?.Settings : tool.JunctionSettings;
                if (basis == null) return true;
                basis=basis.WithBoundaryDriven();
                var values=basis.Approaches.Take(draft.Arms).ToList();
                while(values.Count<draft.Arms)
                {
                    var sorted=values.Select(a=>(Math.Atan2(Math.Sin(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetZ,Math.Cos(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetX)*180/Math.PI+360)%360).OrderBy(a=>a).ToArray();
                    int gap=Enumerable.Range(0,sorted.Length).OrderByDescending(i=>(sorted[(i+1)%sorted.Length]-sorted[i]+360)%360).First();
                    double angle=(sorted[gap]+(sorted[(gap+1)%sorted.Length]-sorted[gap]+360)%360/2)%360;
                    double distance=basis.Roundabout==null?basis.Approaches.Average(a=>a.Distance):basis.Roundabout.OuterRadius+2.25;
                    values.Add(new JunctionApproach(angle,distance:distance));
                }
                var approaches=values.Select((a,i)=>a.Incoming+a.Outgoing==draft.Ports[i]?a:a.With(incoming:draft.Ports[i]/2,outgoing:(draft.Ports[i]+1)/2)).ToArray();
                RoundaboutSettings round = null;
                if (basis.Roundabout != null)
                {
                    RoundaboutShape shape;
                    if (draft.ShapeKind == RoundaboutShapeKind.TurboStar)
                        shape = RoundaboutShape.TurboStar(draft.TurboArms == 0 ? 2 : draft.TurboArms, draft.TurboStep <= 0 ? 0.28 : draft.TurboStep, rotation: draft.TurboRotation);
                    else if (draft.ShapeKind == RoundaboutShapeKind.RoundedSquare)
                        shape = RoundaboutShape.RoundedSquare(draft.Squareness <= 0 ? 0.85 : draft.Squareness);
                    else if (draft.ShapeKind == RoundaboutShapeKind.Oval)
                        shape = RoundaboutShape.Oval(1.35, 1);
                    else
                        shape = RoundaboutShape.Circle();

                    var transit = new RoundaboutTransitCorridor(draft.TransitCorridor, draft.TransitAngle, draft.TransitWidth < 3 ? 7.0 : draft.TransitWidth);
                    double radius = Math.Max(0.5, draft.Diameter / 2);
                    var sKind = draft.SplitterKind == "painted" ? JunctionIslandKind.Painted : JunctionIslandKind.Raised;
                    var tKind = draft.TurbineSeparatorKind == "painted" ? JunctionIslandKind.Painted : draft.TurbineSeparatorKind == "traversable" ? JunctionIslandKind.Traversable : JunctionIslandKind.Raised;
                    var controlMode = draft.RoundaboutControl == "signals" ? RoundaboutControlMode.Signals : draft.RoundaboutControl == "none" ? RoundaboutControlMode.None : RoundaboutControlMode.Signs;
                    round = basis.Roundabout.With(radius: radius, lanes: draft.RingLanes, shape: shape, transitCorridor: transit, splitterIslands: draft.SplitterIslands, splitterWidth: draft.SplitterWidth, splitterLength: draft.SplitterLength, splitterKind: sKind, deflection: draft.ApproachDeflection, turbineSeparators: draft.TurbineSeparators, turbineSeparatorKind: tKind, controlMode: controlMode);
                    if (draft.SplitterIslands)
                    {
                        approaches = approaches.Select(a =>
                        {
                            if (a.Incoming > 0 && a.Outgoing > 0)
                            {
                                a = a.With(splitterWidth: draft.SplitterWidth, splitterLength: draft.SplitterLength, splitterKind: sKind);
                                if (Math.Abs(draft.ApproachDeflection) > 0.01) a = a.WithDeflection(draft.ApproachDeflection);
                            }
                            return a;
                        }).ToArray();
                    }
                }
                if(tool.Mode!=RoadToolMode.Select)
                {
                    double reach=round==null?approaches.Max(a=>(a.Incoming+a.Outgoing)*a.LaneWidth/2+Math.Max(a.LeftShoulder,a.RightShoulder)):round.OuterRadius+2.25;
                    approaches=approaches.Select(a=>a.With(distance:reach,offsetX:0,offsetZ:0)).ToArray();
                }
                var settings=new JunctionSettings(basis.Radius,basis.ApproachLength,basis.LaneWidth,basis.LanesPerDirection,basis.YawDegrees,basis.Height,approaches,round,basis.BoundaryDriven);
                if(round==null&&(tool.Mode!=RoadToolMode.Select||draft.Arms!=basis.Approaches.Count))settings=JunctionTemplates.RegularBoundary(settings);
                if(round!=null&&(tool.Mode!=RoadToolMode.Select||draft.Arms!=basis.Approaches.Count))settings=JunctionTemplates.RoundBoundary(settings);
                if (!tool.SetJunctionSettings(settings)) throw new ArgumentException(tool.Status);
                observedJunction = tool.Mode == RoadToolMode.Select ? tool.SelectedJunction : null; bindingError = ""; return true;
            } catch (ArgumentException e) { bindingError = e.Message; return false; }
        }
        private void LoadJunction(Junction j)
        {
            tool.JunctionControlsMode=TrafficSim.Rendering.JunctionControlMode.Context;
            draft = draft.Copy(); draft.Arms = j.Arms.Count; draft.Ports = j.Settings.Approaches.Select(a=>a.Incoming+a.Outgoing).ToList(); draft.Radius=(float)j.Settings.Approaches.Average(a=>a.Distance);
            if (j.Settings.Roundabout != null)
            {
                LoadRoundaboutFromSettings(j.Settings.Roundabout);
            }
            draft.Id = j.Roundabout == null ? "selected-junction" : "r-selected";
            var nextPanel = j.Roundabout == null ? "buildJunctionProperties" : "buildRoundaboutProperties";
            if(panelName != nextPanel)root.Q<ScrollView>(panelName)?.Clear();
            panelName = nextPanel;
            foreach(var n in new[]{"buildJunctionProperties","buildRoundaboutProperties"}) root.Q(n).EnableInClassList("build-hidden",n!=panelName);
            draft.SelectedPort = Math.Min(tool.SelectedJunctionApproach, draft.Arms-1); draft.RingSelected=tool.SelectedJunctionPart == "ring";
            if (tool.EditedJunctionMovement.HasValue) selectedMovement = j.Movements.ToList().FindIndex(m=>m.Id==tool.EditedJunctionMovement.Value);
            selectedMovement = Math.Max(0,Math.Min(selectedMovement,Math.Max(0,j.Movements.Count-1))); bindingError=""; Render();
        }
        private bool initialized;
        private string bindingError = "";
        public void BeginRoadBuild()
        {
            if (draft?.Page != "segments" || tool == null) return;
            tool.SetMode(RoadToolMode.Curve); observedRoad = null; Publish(false);
        }
        public void Tick()
        {
            if (tool == null || app?.History == null || tool.Placement == null) return;
            if(paths!=tool.ShowJunctionPaths){paths=tool.ShowJunctionPaths;pathsButton.EnableInClassList("build-active",paths);if(draft?.Page=="junctions")Render();}
            if(IsElementPage) { TickElements(); UpdateHistory(); return; }
            if (draft?.Page == "junctions") { var j = tool.Mode == RoadToolMode.Select ? tool.SelectedJunction : null; if (!ReferenceEquals(j,observedJunction) || contextVersion != tool.JunctionContextVersion) { observedJunction=j; contextVersion=tool.JunctionContextVersion; if(j!=null) LoadJunction(j); } UpdateHistory(); return; }
            if (draft?.Page != "segments") return;
            if (!initialized) { initialized = true; Publish(false); }
            var selected = tool.Mode == RoadToolMode.Select ? tool.SelectedRoad : null;
            if (!ReferenceEquals(selected, observedRoad))
            {
                observedRoad = selected;
                if (selected != null) LoadRoad(selected);
            }
            UpdateHistory();
        }
        private void LoadRoad(Road road)
        {
            draft = draft.Copy(); draft.Parts.Clear(); draft.SelectedBoundary = -1;
            foreach (var lane in road.Lanes)
            {
                string kind = lane.Kind == LaneKind.Shoulder ? "shoulder" : lane.Kind == LaneKind.Sidewalk ? "sidewalk" : lane.Kind == LaneKind.Cycleway ? "cycle" : lane.Kind == LaneKind.SharedPath ? "shared" : lane.Kind == LaneKind.EmergencyLane ? "emergency" : lane.Kind == LaneKind.Median ? "island" : "driving";
                draft.Parts.Add(new BuildUiDraft.Part { Source = lane, Kind = kind, Width = (float)(lane.WidthMetres.Value ?? 3.5), Direction = lane.Direction == LaneDirection.AlongAlignment ? "forward" : "backward", Access = (int)lane.Access, Marking = MarkName(lane.RightMarking), MarkingAuthored = true, Shape = lane.WidthProfile == null || Math.Abs(lane.WidthAt(0,100)-lane.WidthAt(100,100)) < .001 ? "normal" : lane.WidthAt(0,100) < lane.WidthAt(100,100) ? (lane.Direction == LaneDirection.AlongAlignment ? "split" : "merge") : (lane.Direction == LaneDirection.AlongAlignment ? "merge" : "split") });
            }
            foreach (var part in draft.Parts) part.SourceShape = part.Shape;
            draft.LeftMarking = MarkName(road.LeftMarking); draft.Height = (float)road.Elevation.HeightAt(0); bindingError = ""; Render();
        }
        private static string MarkName(BoundaryMarking m) => m == BoundaryMarking.DoubleSolid ? "double" : m == BoundaryMarking.Solid ? "solid" : m == BoundaryMarking.Dashed ? "dashed" : "none";
        private static BoundaryMarking Mark(string m) => m == "double" ? BoundaryMarking.DoubleSolid : m == "solid" ? BoundaryMarking.Solid : m == "dashed" ? BoundaryMarking.Dashed : m == "none" ? BoundaryMarking.None : throw new ArgumentException("Linia ostrzegawcza nie jest jeszcze obsługiwana na mapie.");
        private RoadProfileDefinition Profile()
        {
            if (Math.Abs(draft.LeftLineWidth - .12f) > .001f) throw new ArgumentException("Mapa używa obecnie stałej grubości oznakowania 0.12 m.");
            var lanes = draft.Parts.Select(p =>
            {
                if (Math.Abs(p.LineWidth - .12f) > .001f) throw new ArgumentException("Mapa używa obecnie stałej grubości oznakowania 0.12 m.");
                var kind = p.Kind == "shoulder" ? LaneKind.Shoulder : p.Kind == "sidewalk" ? LaneKind.Sidewalk : p.Kind == "cycle" ? LaneKind.Cycleway : p.Kind == "shared" ? LaneKind.SharedPath : p.Kind == "emergency" ? LaneKind.EmergencyLane : p.Kind == "island" ? LaneKind.Median : p.Source?.IsMotorLane == true ? p.Source.Kind : LaneKind.Driving;
                var direction = p.Direction == "forward" ? LaneDirection.AlongAlignment : LaneDirection.AgainstAlignment;
                LaneWidthProfile width = null;
                if (p.Shape != "normal") { bool grows = (p.Shape == "split") == (direction == LaneDirection.AlongAlignment); width = new LaneWidthProfile(new[]{new LaneWidthKey(0,grows?0:p.Width),new LaneWidthKey(1,grows?p.Width:0)}); }
                if (p.Source?.WidthProfile != null && p.Shape == p.SourceShape && direction == p.Source.Direction) width = p.Source.WidthProfile.Scale(p.Width / (p.Source.WidthMetres.Value ?? p.Width));
                return new Lane(p.Source?.Id ?? EntityId.New(), direction, new MeasuredValue(p.Width, DataStatus.Manual), kind, kind == LaneKind.Median || kind == LaneKind.Shoulder || kind == LaneKind.Sidewalk ? VehicleAccess.None : (VehicleAccess)p.Access, Mark(p.Marking), p.Source?.Turns ?? LaneTurns.Straight, width, p.Source?.Carriageway ?? 0);
            }).ToArray();
            var road = tool.Mode == RoadToolMode.Select ? tool.SelectedRoad : null;
            var ids = lanes.Select(l=>l.Id).ToHashSet();
            return new RoadProfileDefinition("Przekrój UI", lanes, road?.LaneRelations.Where(r=>ids.Contains(r.From)&&ids.Contains(r.To)), road?.Anchor ?? CrossSectionAnchor.Centre, road?.LateralOffset ?? 0, Mark(draft.LeftMarking));
        }
        private bool Publish(bool heightOnly)
        {
            try
            {
                if (tool == null) return true;
                bool selected = tool.Mode == RoadToolMode.Select && tool.SelectedRoad != null;
                if (heightOnly) { tool.EndHeight = draft.Height; if (selected && !tool.ApplySelectedParameters(true,false)) throw new ArgumentException(tool.Status); }
                else { var profile = Profile(); if (selected) { if (!tool.ApplyProfile(profile)) throw new ArgumentException(tool.Status); } else tool.SetNewProfile(profile); }
                if (!selected) tool.EndHeight = draft.Height;
                observedRoad = selected ? tool.SelectedRoad : null; bindingError = ""; return true;
            }
            catch (ArgumentException e) { bindingError = e.Message; return false; }
        }
        private readonly Action<string> selectTemplate;
        private readonly Dictionary<string, BuildUiDraft> drafts = new Dictionary<string, BuildUiDraft>();
        private readonly List<string> groups = new List<string>();
        private readonly Stack<(string id, BuildUiDraft before, BuildUiDraft after, string[] groupsBefore, string[] groupsAfter)> past = new Stack<(string, BuildUiDraft, BuildUiDraft, string[], string[])>(), future = new Stack<(string, BuildUiDraft, BuildUiDraft, string[], string[])>();
        private string panelName;
        private BuildUiDraft draft;
        private bool paths = true;
        private readonly Button undo, redo, pathsButton;
        private readonly Action undoAction, redoAction, pathsAction;
        private static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>
        { { "driving", "Pas ruchu" }, { "shoulder", "Pobocze" }, { "sidewalk", "Chodnik" }, { "cycle", "Ścieżka rowerowa" }, { "shared", "Piesi i rowery" }, { "emergency", "Pas awaryjny" }, { "island", "Separator" } };
        public BuildWorkspaceProperties(VisualElement root, Action<string> selectTemplate, RoadEditingTool tool, RoadEditorApplication app)
        {
            this.root = root; this.selectTemplate = selectTemplate; this.tool = tool; this.app = app;
            foreach (var panel in root.Query<ScrollView>(className: "build-properties").ToList()) panel.Clear();
            undo = root.Q<Button>("buildUndo"); redo = root.Q<Button>("buildRedo"); pathsButton = root.Q<Button>("buildSetting-paths");
            undoAction = () => History(false); redoAction = () => History(true); pathsAction = () => { paths = !paths; if(tool!=null)tool.ShowJunctionPaths=paths; pathsButton.EnableInClassList("build-active", paths); if (draft?.Page == "junctions") Render(); };
            undo.clicked += undoAction; redo.clicked += redoAction; pathsButton.clicked += pathsAction;
            root.focusable = true; root.RegisterCallback<KeyDownEvent>(Keys, TrickleDown.TrickleDown);
            UpdateHistory();
        }
        internal static bool IsTextInput(VisualElement focus)
        {
            for(var element=focus;element!=null;element=element.parent)
                if(element is TextField||element is FloatField||element is DoubleField||element is IntegerField||element is LongField)return true;
            return false;
        }
        public bool HasTextFocus(VisualElement focus) => focus!=null&&root.Contains(focus)&&IsTextInput(focus);
        private void Keys(KeyDownEvent e)
        {
            if (!(e.ctrlKey || e.commandKey)) return;
            if (e.keyCode != KeyCode.Z && e.keyCode != KeyCode.Y) return;
            History(e.keyCode == KeyCode.Y || e.shiftKey); e.StopImmediatePropagation();
        }
        public void Show(string id, string page, string panel, string sign, int forward, int backward, int arms, int templateIndex = -1)
        {
            if (!drafts.TryGetValue(id, out draft)) { draft = BuildUiDraft.Create(id, page, sign, forward, backward, arms, templateIndex); drafts.Add(id, draft); }
            if (panelName != null && panelName != panel) root.Q<ScrollView>(panelName).Clear();
            panelName = panel; observedRoad = null; observedJunction = null; Render();
        }
        private void Change(Action action)
        {
            var before = draft.Copy(); var groupNames = groups.ToArray(); action(); if(IsElementPage && !PublishElement()) { draft=before; Render(); return; } if (draft.Page == "segments") draft.ReconcileBoundaries(); if (draft.Page == "junctions" && !PublishJunction()) { draft=before; Render(); return; } if (draft.Page == "segments" && !Publish(before.Height != draft.Height)) { draft = before; Render(); return; } past.Push((draft.Id, before, draft.Copy(), groupNames, groups.ToArray())); future.Clear(); UpdateHistory(); Render(); root.Focus();
        }
        private void History(bool again)
        {
            if ((draft?.Page == "segments" || draft?.Page == "junctions" || IsElementPage) && app != null) { if (again && app.History.CanRedo) app.History.Redo(); else if (!again && app.History.CanUndo) app.History.Undo(); observedRoad = null; observedJunction = null; observedElement=null; Tick(); return; }
            var source = again ? future : past; if (source.Count == 0) return;
            var edit = source.Pop(); (again ? past : future).Push(edit);
            drafts[edit.id] = (again ? edit.after : edit.before).Copy(); groups.Clear(); groups.AddRange(again ? edit.groupsAfter : edit.groupsBefore); UpdateHistory(); selectTemplate(edit.id); root.Focus();
        }
        private void UpdateHistory() { if (app != null && app.History == null) return; undo.SetEnabled((draft?.Page == "segments" || draft?.Page == "junctions" || IsElementPage) && app != null ? app.History.CanUndo : past.Count > 0); redo.SetEnabled((draft?.Page == "segments" || draft?.Page == "junctions" || IsElementPage) && app != null ? app.History.CanRedo : future.Count > 0); redo.RemoveFromClassList("build-muted"); }
        private static VisualElement Section(VisualElement parent, string title)
        {
            var section = new VisualElement(); section.AddToClassList("build-section");
            var label = new Label(title); label.AddToClassList("build-section-title"); section.Add(label); parent.Add(section); return section;
        }
        private static VisualElement Row(VisualElement parent, string title, VisualElement control, string unit = "")
        {
            var row = new VisualElement(); row.AddToClassList("build-field");
            var label = new Label(title); label.AddToClassList("build-field-label"); row.Add(label); row.Add(control);
            var units = new Label(unit); units.AddToClassList("build-unit"); row.Add(units); parent.Add(row); return row;
        }
        private void Number(VisualElement parent, string title, string name, float value, float min, float max, Action<float> assign, string unit = "", bool empty = false, bool integer = false)
        {
            var field = new TextField { name = name, isDelayed = true };
            field.AddToClassList("build-edit-number"); field.SetValueWithoutNotify(value.ToString("0.###", CultureInfo.InvariantCulture));
            field.tooltip = $"{min.ToString(CultureInfo.InvariantCulture)}–{max.ToString(CultureInfo.InvariantCulture)} {unit}";
            Row(parent, title, field, unit);
            field.RegisterValueChangedCallback(e =>
            {
                float result;
                if (empty && string.IsNullOrWhiteSpace(e.newValue)) result = 0;
                else if (!float.TryParse(e.newValue, NumberStyles.Float, CultureInfo.InvariantCulture, out result) || !float.IsFinite(result) || result < min || result > max || integer && Mathf.Round(result) != result)
                { field.SetValueWithoutNotify(value.ToString("0.###", CultureInfo.InvariantCulture)); return; }
                if (Math.Abs(result - value) > .00001f) Change(() => assign(result));
            });
        }
        private void Choice(VisualElement parent, string title, string name, string current, Dictionary<string, string> options, Action<string> assign)
        {
            var keys = options.Keys.ToList(); var values = options.Values.ToList();
            var field = new PopupField<string>(values, Math.Max(0, keys.IndexOf(current))) { name = name };
            field.AddToClassList("build-edit-choice");
            if (name == "draftRoute") { field.style.width = 156; field.style.minWidth = 156; field.style.maxWidth = 156; }
            var arrow = new VisualElement { pickingMode = PickingMode.Ignore }; arrow.AddToClassList("build-chevron"); field.Add(arrow);
            Row(parent, title, field);
            field.RegisterValueChangedCallback(e => { int index = values.IndexOf(e.newValue); if (index >= 0 && keys[index] != current) { if(name == "mapRoadPart" || name == "mapMovement" || name == "draftRoute") { assign(keys[index]); Render(); } else Change(() => assign(keys[index])); } });
        }
        private void Check(VisualElement parent, string title, string name, bool value, Action<bool> assign)
        {
            var field = new Toggle { name = name }; field.AddToClassList("build-edit-toggle"); field.SetValueWithoutNotify(value); var mark = new VisualElement { pickingMode = PickingMode.Ignore }; mark.AddToClassList("build-toggle-mark"); field.Q(className: "unity-toggle__checkmark").Add(mark); Row(parent, title, field);
            field.RegisterValueChangedCallback(e => { if (e.newValue != value) Change(() => assign(e.newValue)); });
        }
        private static Button ActionButton(string name, string title, string icon, Action clicked)
        {
            var button = new Button(clicked) { name = name, tooltip = title, focusable = false }; button.AddToClassList("build-button");
            if (icon != null) { var image = new VisualElement { pickingMode = PickingMode.Ignore }; image.AddToClassList("build-icon"); image.AddToClassList("icon-" + icon); button.Add(image); }
            else button.text = title;
            return button;
        }
        private void Render()
        {
            if (draft == null || panelName == null) return;
            var scroll = root.Q<ScrollView>(panelName); Vector2 offset = scroll.scrollOffset; scroll.Clear();
            if(tool.Mode==RoadToolMode.Select && !IsElementPage)
            {
                var j=tool.SelectedJunction;var road=tool.SelectedRoad;
                if(j!=null)root.Q<Label>(className:"build-object-title").text=j.Roundabout==null?$"Skrzyżowanie · wloty: {j.Arms.Count}":$"Rondo · wloty: {j.Arms.Count} · pasy: {j.Settings.Roundabout.LaneCount}";
                else if(road!=null)root.Q<Label>(className:"build-object-title").text=$"Droga · pasy ruchu: {road.Lanes.Count(l=>l.IsMotorLane)}";
            }
            var header = root.Q(className: "build-header"); header.Q(className: "build-field")?.RemoveFromHierarchy();
            if (draft.Page == "segments") Number(header, "Poziom", "draftHeight", draft.Height, -20, 100, v => draft.Height = v, "m");
            if (draft.Page == "segments") Road(scroll);
            else if (draft.Page == "junctions") Junction(scroll);
            else if (draft.Page == "signals") Signal(scroll);
            else if (draft.Page == "crossings") Crossing(scroll);
            else if (draft.Page == "signs") Sign(scroll);
            else Spawn(scroll);
            if(IsElementPage && (observedElement!=null || observedControl!=null)) { var remove=ActionButton("removeMapElement","Usuń element","trash-2",RemoveWorldElement);remove.AddToClassList("build-danger");scroll.Add(remove); }
            if (!string.IsNullOrEmpty(bindingError)) { var error = new Label(bindingError); error.style.whiteSpace = WhiteSpace.Normal; error.style.color = new Color(1,.5f,.45f); scroll.Insert(0,error); }
            scroll.schedule.Execute(() => scroll.scrollOffset = offset);
        }
        private void Road(VisualElement parent)
        {
            draft.SelectedPart = Mathf.Clamp(draft.SelectedPart, 0, draft.Parts.Count - 1);
            var section = Section(parent, "Przekrój drogi");
            section.Add(new BuildRoadPlanPreview(draft, i => { if (i < 0) { draft.SelectedBoundary = -i - 1; } else { draft.SelectedPart = i; draft.SelectedBoundary = -1; } Render(); }));
            var dimension = new Label(draft.Parts.Sum(p => p.Width).ToString("0.##", CultureInfo.InvariantCulture) + " m"); dimension.AddToClassList("build-dimension"); section.Add(dimension);
            var actions = new VisualElement(); actions.AddToClassList("build-row"); actions.AddToClassList("build-part-actions"); section.Add(actions);
            bool boundary = draft.SelectedBoundary >= 0;
            var add = ActionButton("buildAddPart", "Dodaj pas", "plus", () => Change(() => { int at = draft.SelectedBoundary >= 0 ? draft.SelectedBoundary : draft.SelectedPart + 1; draft.Parts.Insert(at, new BuildUiDraft.Part()); draft.SelectedPart = at; draft.SelectedBoundary = -1; })); add.Add(new Label("Dodaj pas")); actions.Add(add);
            var left = ActionButton("buildMoveLeft", "Przesuń w lewo", "arrow-left", () => MovePart(-1)); left.SetEnabled(!boundary && draft.SelectedPart > 0); actions.Add(left);
            var right = ActionButton("buildMoveRight", "Przesuń w prawo", "arrow-right", () => MovePart(1)); right.SetEnabled(!boundary && draft.SelectedPart < draft.Parts.Count - 1); actions.Add(right);
            var remove = ActionButton("buildRemovePart", boundary ? "Usuń oznakowanie" : "Usuń pas", "trash-2", () => Change(() => { if (draft.SelectedBoundary >= 0) draft.SetBoundaryMarking(draft.SelectedBoundary, "none"); else { draft.Parts.RemoveAt(draft.SelectedPart); draft.SelectedPart = Math.Max(0, draft.SelectedPart - 1); } })); remove.SetEnabled(boundary || draft.Parts.Count > 1); remove.AddToClassList("build-danger"); actions.Add(remove);
            if (boundary)
            {
                int index = draft.SelectedBoundary;
                bool edge = index == 0 || index == draft.Parts.Count || draft.Parts[index - 1].Kind == "shoulder" || draft.Parts[index].Kind == "shoulder";
                var line = Section(parent, edge ? "Linia krawędziowa" : "Granica pasów");
                Choice(line, "Oznakowanie", "draftBoundaryMarking", draft.BoundaryMarking(index), new Dictionary<string, string> { { "none", "Brak linii" }, { "solid", edge ? "P-7b · ciągła" : "P-2 · ciągła" }, { "double", "P-4 · podwójna ciągła" }, { "dashed", edge ? "P-7a · przerywana" : "P-1 · przerywana" }, { "warning", "P-6 · ostrzegawcza" } }, v => draft.SetBoundaryMarking(index, v));
                if (draft.BoundaryMarking(index) != "none") Number(line, "Szerokość kreski", "draftBoundaryWidth", draft.BoundaryWidth(index), .08f, .3f, v => draft.SetBoundaryWidth(index, v), "m");
                return;
            }
            var p = draft.Parts[draft.SelectedPart]; var detail = Section(parent, "Wybrany element");
            Choice(detail, "Typ", "draftPartType", p.Kind, Kinds, v => { p.Kind = v; p.Width = v == "driving" ? 3.5f : v == "shoulder" ? .75f : 2; p.Shape = "normal"; });
            Number(detail, "Szerokość", "draftPartWidth", p.Width, .05f, 10, v => p.Width = v, "m");
            if (p.Kind == "driving" || p.Kind == "cycle" || p.Kind == "emergency")
            {
                Choice(detail, "Kierunek", "draftPartDirection", p.Direction, new Dictionary<string, string> { { "forward", "Zgodny" }, { "backward", "Przeciwny" } }, v => p.Direction = v);
                Choice(detail, "Przebieg", "draftPartShape", p.Shape, new Dictionary<string, string> { { "normal", "Stały" }, { "merge", "Zwężenie" }, { "split", "Rozdzielenie" } }, v => p.Shape = v);
            }
            if (p.Kind == "driving")
            {
                var chips = new VisualElement(); chips.AddToClassList("build-chips"); detail.Add(chips);
                var names = new[] { "Osobowe", "Ciężarowe", "Autobusy", "Rowery", "Ratunkowe" }; var flags = new[]{1,2,4,16,8}; var icons = new[] { "car-front", "truck", "bus-front", "bike", "siren" };
                for (int i = 0; i < names.Length; i++) { int flag = flags[i]; var button = ActionButton("access-" + icons[i], names[i], icons[i], () => Change(() => p.Access ^= flag)); button.Add(new Label(names[i])); button.AddToClassList("build-chip"); button.EnableInClassList("build-active", (p.Access & flag) != 0); chips.Add(button); }
            }
        }
        private void MovePart(int by)
        { int next = draft.SelectedPart + by; if (next < 0 || next >= draft.Parts.Count) return; Change(() => { var p = draft.Parts[draft.SelectedPart]; draft.Parts.RemoveAt(draft.SelectedPart); draft.Parts.Insert(next, p); draft.SelectedPart = next; }); }
        private void Junction(VisualElement parent)
        {
            bool onMap = tool.Mode == RoadToolMode.Select && tool.SelectedJunction != null;
            string context = onMap ? tool.SelectedJunctionPart : "template";
            bool round = draft.Id.StartsWith("r-", StringComparison.Ordinal);
            if (tool.Mode != RoadToolMode.Select || tool.SelectedJunction == null)
            { var preview = Section(parent, "Podgląd");
            preview.Add(new BuildJunctionPlanPreview(draft, paths, (i, ring) => { draft.SelectedPort = i; draft.RingSelected = ring; if (!ring) { var routes = draft.Routes(); if (routes[draft.SelectedRoute].From != i) draft.SelectedRoute = routes.FindIndex(r => r.From == i); } Render(); }, i => { draft.SelectedRoute = i; draft.SelectedPort = draft.Routes()[i].From; draft.RingSelected = false; Render(); }));
            }
            draft.SelectedPort = Mathf.Clamp(draft.SelectedPort, 0, draft.Arms - 1);
            if (!onMap || context == "approach" || context == "ring")
            { var selected = Section(parent, round && draft.RingSelected ? "Obwiednia ronda" : "Wlot " + (draft.SelectedPort + 1));
            if (round && draft.RingSelected) Number(selected, "Pasy obwiedni", "draftRingLanes", draft.RingLanes, 1, 3, v => { draft.RingLanes = (int)v; for(int i=0;i<draft.Ports.Count;i++)draft.Ports[i]=Math.Min(draft.Ports[i],draft.RingLanes*2); }, integer: true);
            else Number(selected, "Liczba pasów", "draftPortCount", draft.Ports[draft.SelectedPort], 1, 8, v => draft.Ports[draft.SelectedPort] = (int)v, integer: true);
            }
            var geometry = Section(parent, context == "island" ? "Wyspa ronda" : context == "corner" ? "Narożnik — uchwyty na mapie" : "Geometria");
            Number(geometry, "Liczba wlotów", "draftArms", draft.Arms, 3, 16, v => { draft.Arms = (int)v; while (draft.Ports.Count < draft.Arms) draft.Ports.Add(2); while (draft.Ports.Count > draft.Arms) draft.Ports.RemoveAt(draft.Ports.Count - 1); }, integer: true);
            if (round)
            {
                var island = Section(parent, "Wyspa ronda");
                Number(island, "Średnica wyspy", "draftDiameter", draft.Diameter, 1, 100, v => draft.Diameter = v, "m");
                var shapeOptions = new Dictionary<string, string>
                {
                    { "circle", "Koło" },
                    { "oval", "Owal" },
                    { "square", "Zaokrąglony kwadrat" },
                    { "turbo2", "Turbinowa (2 ramiona)" },
                    { "turbo4", "Turbinowa (4 ramiona)" }
                };
                string currentShape = draft.ShapeKind == RoundaboutShapeKind.TurboStar
                    ? (draft.TurboArms == 4 ? "turbo4" : "turbo2")
                    : draft.ShapeKind == RoundaboutShapeKind.RoundedSquare ? "square"
                    : draft.ShapeKind == RoundaboutShapeKind.Oval ? "oval" : "circle";
                Choice(island, "Kształt wyspy", "draftShapeKind", currentShape, shapeOptions, v =>
                {
                    if (v == "circle") { draft.ShapeKind = RoundaboutShapeKind.Circle; draft.TurboArms = 0; draft.Squareness = 0; }
                    else if (v == "oval") { draft.ShapeKind = RoundaboutShapeKind.Oval; draft.TurboArms = 0; draft.Squareness = 0; }
                    else if (v == "square") { draft.ShapeKind = RoundaboutShapeKind.RoundedSquare; draft.TurboArms = 0; if (draft.Squareness <= 0) draft.Squareness = 0.85f; }
                    else if (v == "turbo2") { draft.ShapeKind = RoundaboutShapeKind.TurboStar; draft.TurboArms = 2; draft.Squareness = 0; if (draft.TurboStep <= 0) draft.TurboStep = 0.28f; }
                    else if (v == "turbo4") { draft.ShapeKind = RoundaboutShapeKind.TurboStar; draft.TurboArms = 4; draft.Squareness = 0; if (draft.TurboStep <= 0) draft.TurboStep = 0.28f; }
                });
                if (draft.ShapeKind == RoundaboutShapeKind.RoundedSquare)
                {
                    Number(island, "Współczynnik kwadratu", "draftSquareness", draft.Squareness, 0.1f, 1.0f, v => draft.Squareness = v);
                }
                else if (draft.ShapeKind == RoundaboutShapeKind.TurboStar)
                {
                    Number(island, "Kąt obrotu turbiny", "draftTurboRotation", draft.TurboRotation, 0, 360, v => draft.TurboRotation = v, "°");
                    Number(island, "Uskok turbiny", "draftTurboStep", draft.TurboStep, 0.05f, 0.45f, v => draft.TurboStep = v);
                    Check(island, "Separatory pasów", "draftTurbineSeparators", draft.TurbineSeparators, v => draft.TurbineSeparators = v);
                    if (draft.TurbineSeparators)
                    {
                        Choice(island, "Typ separatora", "draftTurbineSeparatorKind", draft.TurbineSeparatorKind, new Dictionary<string, string>
                        {
                            { "raised", "Wyniesione (krawężnik)" },
                            { "traversable", "Najazdowe (trawersowalne)" },
                            { "painted", "Malowane (P-2b)" }
                        }, v => draft.TurbineSeparatorKind = v);
                    }
                }
                var transit = Section(parent, "Korytarz tramwajowy (rezerwacja)");
                Check(transit, "Rezerwacja korytarza", "draftTransitCorridor", draft.TransitCorridor, v => draft.TransitCorridor = v);
                if (draft.TransitCorridor)
                {
                    Number(transit, "Kąt korytarza", "draftTransitAngle", draft.TransitAngle, 0, 360, v => draft.TransitAngle = v, "°");
                    Number(transit, "Szerokość korytarza", "draftTransitWidth", draft.TransitWidth, 3, 20, v => draft.TransitWidth = v, "m");
                }
                var splitters = Section(parent, "Wysepki dzielne (wloty)");
                Check(splitters, "Wysepki trójkątne", "draftSplitterIslands", draft.SplitterIslands, v => draft.SplitterIslands = v);
                if (draft.SplitterIslands)
                {
                    Number(splitters, "Szerokość wysepki", "draftSplitterWidth", draft.SplitterWidth, 1.5f, 6.0f, v => draft.SplitterWidth = v, "m");
                    Number(splitters, "Długość wysepki", "draftSplitterLength", draft.SplitterLength, 6.0f, 30.0f, v => draft.SplitterLength = v, "m");
                    Choice(splitters, "Typ wysepki", "draftSplitterKind", draft.SplitterKind, new Dictionary<string, string>
                    {
                        { "raised", "Wyniesiona (krawężnik)" },
                        { "painted", "Malowana (P-21)" }
                    }, v => draft.SplitterKind = v);
                    Number(splitters, "Odgięcie wlotu", "draftApproachDeflection", draft.ApproachDeflection, -30f, 30f, v => draft.ApproachDeflection = v, "°");
                }
                var controlSection = Section(parent, "Organizacja ruchu");
                Choice(controlSection, "Sterowanie", "draftRoundaboutControl", draft.RoundaboutControl, new Dictionary<string, string>
                {
                    { "signs", "Znaki (A-7 + C-12)" },
                    { "signals", "Światła (1 grupa)" },
                    { "none", "Równorzędne (brak znaków)" }
                }, v =>
                {
                    draft.RoundaboutControl = v;
                    var mode = v == "signals" ? RoundaboutControlMode.Signals : v == "none" ? RoundaboutControlMode.None : RoundaboutControlMode.Signs;
                    if (tool.Mode == RoadToolMode.Select && tool.SelectedJunction != null)
                    {
                        if (!tool.SetRoundaboutControlMode(mode))
                        {
                            bindingError = tool.Status;
                            Render();
                        }
                        else
                        {
                            observedJunction = null;
                            Tick();
                        }
                    }
                });
            }
            if (paths && tool?.Mode == RoadToolMode.Select && tool.SelectedJunction != null)
            {
                var j = tool.SelectedJunction;
                if (j.Movements.Count > 0)
                {
                    selectedMovement = Mathf.Clamp(selectedMovement,0,j.Movements.Count-1);
                    var section = Section(parent,"Przejazdy na mapie");
                    string Label(JunctionMovement m) { int from=j.Arms.ToList().IndexOf(m.From.RoadId)+1, to=j.Arms.ToList().IndexOf(m.To.RoadId)+1; return from>0 && to>0 ? $"Wlot {from} → {to}" : from>0 ? $"Wjazd {from} na obwiednię" : $"Zjazd z obwiedni → {to}"; }
                    Choice(section,"Połączenie","mapMovement",selectedMovement.ToString(),j.Movements.Select((m,i)=>(m,i)).ToDictionary(x=>x.i.ToString(),x=>$"{x.i+1}. {Label(x.m)}"),v=>{ selectedMovement=int.Parse(v); tool.EditedJunctionMovement=j.Movements[selectedMovement].Id; });
                    var movement=j.Movements[selectedMovement];
                    var toggle=new Toggle {name="mapMovementEnabled",value=movement.Enabled};toggle.AddToClassList("build-edit-toggle");var checkmark=new VisualElement{pickingMode=PickingMode.Ignore};checkmark.AddToClassList("build-toggle-mark");toggle.Q(className:"unity-toggle__checkmark").Add(checkmark);Row(section,"Dozwolona",toggle);
                    toggle.RegisterValueChangedCallback(e=> { if(!tool.SetJunctionMovement(movement.Id,e.newValue)) { bindingError=tool.Status; Render(); } else { observedJunction=null; Tick(); } });
                }
            }
            else if (paths)
            {
                var all = draft.Routes(); draft.SelectedRoute = Mathf.Clamp(draft.SelectedRoute, 0, all.Count - 1); var r = all[draft.SelectedRoute];
                var section = Section(parent, "Trasa");
                Choice(section, "Połączenie", "draftRoute", draft.SelectedRoute.ToString(CultureInfo.InvariantCulture), all.Select((item, i) => (item, i)).ToDictionary(p => p.i.ToString(CultureInfo.InvariantCulture), p => p.item.Label), v => { draft.SelectedRoute = int.Parse(v, CultureInfo.InvariantCulture); draft.SelectedPort = all[draft.SelectedRoute].From; draft.RingSelected = false; });
                Check(section, "Dozwolona", "draftRouteEnabled", !draft.Blocked.Contains(r.Key), v => { if (v) draft.Blocked.Remove(r.Key); else draft.Blocked.Add(r.Key); });
                var enabled = root.Q<Toggle>("draftRouteEnabled"); enabled.SetEnabled(false); enabled.tooltip = "Przejazdy mapy można zmieniać po ustawieniu i zaznaczeniu skrzyżowania.";
            }
        }
        private void Signal(VisualElement parent)
        {
            if(observedElement==null) Section(parent, "Podgląd").Add(SignalArtwork(draft.Pedestrian, draft.Signal, draft.ArrowPresent, draft.ArrowOn));
            var section = Section(parent, "Sygnalizator");
            var colors = new Dictionary<string, string> { { "red", "Czerwone" } }; if (!draft.Pedestrian) colors.Add("redYellow", "Czerwone i żółte"); colors.Add("green", "Zielone"); if (!draft.Pedestrian) colors.Add("yellow", "Żółte"); colors.Add("off", "Wyłączone");
            Choice(section, "Stan", "draftSignal", draft.Signal, colors, v => draft.Signal = v);
            if (!draft.Pedestrian)
            {
                Check(section, "Zielona strzałka w prawo", "draftArrowPresent", draft.ArrowPresent, v => draft.ArrowPresent = v);
                if (draft.ArrowPresent) Check(section, "Strzałka włączona", "draftArrowOn", draft.ArrowOn, v => draft.ArrowOn = v);
            }
            var options = new Dictionary<string, string> { { "", "Bez grupy" } }; foreach (var group in tool.SignalGroups.Where(g=>g.Kind==(draft.Pedestrian?SignalKind.Pedestrian:SignalKind.Vehicle))) options.Add(group.Id.ToString(), group.Name);
            Choice(section, "Grupa skrzyżowania", "draftGroup", draft.Group, options, v => draft.Group = v);
            var row = new VisualElement(); row.AddToClassList("build-row"); var name = new TextField { name = "draftNewGroup", maxLength = 50 }; name.AddToClassList("build-edit-number"); name.style.flexGrow = 1; name.style.maxWidth = StyleKeyword.None; name.style.minWidth = 0; name.style.width = StyleKeyword.Auto; name.style.marginLeft = 0; name.tooltip = "Nazwa nowej grupy"; row.Add(name);
            var add = ActionButton("draftAddGroup", "Utwórz grupę", "plus", () => { var text = name.value.Trim(); if (text.Length == 0) return; CreateWorldSignalGroup(text); }); row.Add(add); section.Add(row);
        }
        private static BuildSignalPreview SignalArtwork(bool pedestrian, string state, bool arrow, bool on)
        { var view = new BuildSignalPreview(pedestrian) { SignalState = state, ArrowPresent = arrow, ArrowOn = on }; view.AddToClassList("build-plan-preview"); return view; }
        private void Crossing(VisualElement parent)
        {
            var view = new BuildCrossingPreview { Width = draft.CrossingWidth, StripeWidth = draft.StripeWidth, WithSignal = draft.WithSignal }; view.AddToClassList("build-plan-preview"); if(observedElement==null) Section(parent, "Podgląd").Add(view);
            var section = Section(parent, "Przejście"); Number(section, "Szerokość przejścia", "draftCrossingWidth", draft.CrossingWidth, 2, 10, v => draft.CrossingWidth = v, "m"); Number(section, "Szerokość białego pasa", "draftStripeWidth", draft.StripeWidth, .3f, .8f, v => draft.StripeWidth = v, "m"); root.Q<TextField>("draftStripeWidth").SetEnabled(false); root.Q<TextField>("draftStripeWidth").tooltip="Mapa używa obecnie stałej szerokości kreski zebry."; Check(section, "Światło dla pieszych", "draftCrossingSignal", draft.WithSignal, v => draft.WithSignal = v);
        }
        private void Sign(VisualElement parent)
        {
            if (draft.Id == "speed") root.Q<Label>(className: "build-object-title").text = draft.End
                ? draft.Speed > 0 ? "Koniec ograniczenia · B-34" : "Koniec zakazów · B-42"
                : "Ograniczenie prędkości · B-33";
            var section = Section(parent, "Znak");
            bool original = draft.Id != "speed" || (draft.End ? draft.Speed == 0 || draft.Speed == 40 || draft.Speed == 50 : new[] { 5f, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140 }.Contains(draft.Speed));
            if (!original)
            {
                var preview = new BuildSpeedPreview(draft.Speed, draft.End); preview.AddToClassList("build-plan-preview"); section.Add(preview);
            }
            else
            {
                var preview = new VisualElement(); preview.AddToClassList("build-element-preview"); preview.AddToClassList("build-sign-container"); var face = new VisualElement(); face.AddToClassList("build-sign-face"); string code = draft.Sign;
                if (draft.Id == "speed") code = draft.End ? draft.Speed > 0 ? "B-34-" + draft.Speed.ToString("0", CultureInfo.InvariantCulture) : "B-42" : "B-33-" + draft.Speed.ToString("0", CultureInfo.InvariantCulture);
                if (draft.End) code = code == "D-42" ? "D-43" : code == "D-7" ? "D-8" : code == "D-9" ? "D-10" : code == "D-1" ? "D-2" : code;
                face.AddToClassList("sign-" + code); preview.Add(face); section.Add(preview);
            }
            if (draft.Id != "yield" && draft.Id != "stop") Choice(section, "Wariant", "draftSignEnd", draft.End ? "end" : "start", new Dictionary<string, string> { { "start", "Początek" }, { "end", "Koniec" } }, v => { draft.End = v == "end"; if (!draft.End && draft.Speed < 5) draft.Speed = 50; });
            if (draft.Id == "speed") Number(Section(parent, "Prędkość"), "Ograniczenie", "draftSpeed", draft.Speed, draft.End ? 0 : 5, 140, v => draft.Speed = v, "km/h", empty: draft.End, integer: true);
        }
        private void Spawn(VisualElement parent) => Number(Section(parent, "Punkt ruchu"), "Waga start/end", "draftWeight", draft.Weight, 0, 1000000, v => draft.Weight = v);
        public void Dispose() { if(tool.ElementPlacement?.Target==this){tool.ElementPlacement=null;tool.ElementPreview=null;} undo.clicked -= undoAction; redo.clicked -= redoAction; pathsButton.clicked -= pathsAction; root.UnregisterCallback<KeyDownEvent>(Keys, TrickleDown.TrickleDown); }
    }
    internal sealed class BuildSpeedPreview : BuildTrafficPreview
    {
        private readonly float speed; private readonly bool end;
        public BuildSpeedPreview(float speed, bool end)
        {
            this.speed = speed; this.end = end;
            if (!end || speed > 0)
            { var number = new Label(speed.ToString("0", CultureInfo.InvariantCulture)); number.AddToClassList("build-speed-number"); number.style.fontSize = speed >= 100 ? 44.2f : 55.8f;
                number.style.letterSpacing = end ? speed >= 100 ? 8 : speed >= 10 ? 24 : 0 : speed >= 100 ? .65f : speed >= 10 ? 2.2f : 0;
                number.style.translate = new Translate(!end && speed == 50 ? 2 : 0, -.5f, 0);
                if (end) number.AddToClassList("build-speed-number-ended"); Add(number); }
            if (end) { var slash = new VisualElement { pickingMode = PickingMode.Ignore }; slash.AddToClassList("build-speed-end-overlay"); Add(slash); }
        }
        protected override void Draw()
        {
            Circle(145, 97, 62, C(end ? "#ffffff" : "#d40000")); Circle(145, 97, end ? 62 : 49.6f, C("#ffffff"));

        }
    }
}
