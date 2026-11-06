using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    /// <summary>Catalog navigation with staged bindings to the road editor.</summary>
    internal sealed class BuildWorkspaceNavigation : IDisposable
    {
        private sealed class Template
        {
            public readonly string Id, Page, Title, Panel, Sign;
            public readonly int Forward, Backward, Arms, TemplateIndex;
            public Template(string id, string page, string title, string panel, int forward = 0, int backward = 0, int arms = 0, string sign = null, int templateIndex = -1)
            { Id = id; Page = page; Title = title; Panel = panel; Forward = forward; Backward = backward; Arms = arms; Sign = sign; TemplateIndex = templateIndex; }
        }
        private static readonly Template[] Templates =
        {
            new Template("one", "segments", "Droga 1", "buildRoadProperties", 1),
            new Template("two-way", "segments", "Droga 1 + 1", "buildRoadProperties", 1, 1),
            new Template("two", "segments", "Droga 2", "buildRoadProperties", 2),
            new Template("three", "segments", "Droga 2 + 1", "buildRoadProperties", 2, 1),
            new Template("four", "segments", "Droga 2 + 2", "buildRoadProperties", 2, 2),
            new Template("merge-in", "segments", "Droga 1->2", "buildRoadProperties", 2),
            new Template("merge-out", "segments", "Droga 2->1", "buildRoadProperties", 2),
            new Template("t-11", "junctions", "Skrzyżowanie 1 + 1 × 3T", "buildJunctionProperties", 1, 1, 3, templateIndex: 0),
            new Template("x-11", "junctions", "Skrzyżowanie 1 + 1 × 4T", "buildJunctionProperties", 1, 1, 4, templateIndex: 1),
            new Template("x-22", "junctions", "Skrzyżowanie 2 + 2 × 4T", "buildJunctionProperties", 2, 2, 4, templateIndex: 1),
            new Template("r-11", "junctions", "Rondo · jeden pas", "buildRoundaboutProperties", 1, 1, 4, templateIndex: 3),
            new Template("r-22", "junctions", "Rondo · dwa pasy", "buildRoundaboutProperties", 2, 2, 4, templateIndex: 4),
            new Template("r-mini", "junctions", "Rondo · mini", "buildRoundaboutProperties", 1, 1, 4, templateIndex: 5),
            new Template("r-oval", "junctions", "Rondo · owalne", "buildRoundaboutProperties", 1, 1, 4, templateIndex: 6),
            new Template("r-square", "junctions", "Rondo · zaokrąglony kwadrat", "buildRoundaboutProperties", 1, 1, 4, templateIndex: 7),
            new Template("r-turbo2", "junctions", "Rondo · turbinowe (2 kierunki)", "buildRoundaboutProperties", 2, 2, 4, templateIndex: 8),
            new Template("r-turbo4", "junctions", "Rondo · turbinowe gwiazdka (4 kierunki)", "buildRoundaboutProperties", 2, 2, 4, templateIndex: 9),
            new Template("r-33", "junctions", "Rondo · rozbudowane (3 pasy)", "buildRoundaboutProperties", 3, 3, 4, templateIndex: 10),
            new Template("built-up", "signs", "Obszar zabudowany · D-42", "buildSignProperties", sign: "D-42"),
            new Template("expressway", "signs", "Droga ekspresowa · D-7", "buildSignProperties", sign: "D-7"),
            new Template("motorway", "signs", "Autostrada · D-9", "buildSignProperties", sign: "D-9"),
            new Template("speed", "signs", "Ograniczenie prędkości · B-33", "buildSignProperties", sign: "B-33-50"),
            new Template("priority", "signs", "Pierwszeństwo · D-1", "buildSignProperties", sign: "D-1"),
            new Template("yield", "signs", "Ustąp pierwszeństwa · A-7", "buildSignProperties", sign: "A-7"),
            new Template("stop", "signs", "STOP · B-20", "buildSignProperties", sign: "B-20"),
            new Template("vehicle-signal", "signals", "Sygnalizator pojazdów", "buildSignalProperties"),
            new Template("pedestrian-signal", "signals", "Sygnalizator pieszych", "buildSignalProperties"),
            new Template("crossing", "crossings", "Przejście dla pieszych", "buildCrossingProperties"),
            new Template("spawn", "spawns", "Punkt ruchu", "buildSpawnProperties")
        };
        private static readonly Dictionary<string, string> Catalogs = new Dictionary<string, string>
        {
            { "segments", "buildRoadCatalog" }, { "junctions", "buildJunctionCatalog" },
            { "signs", "buildSignCatalog" }, { "signals", "buildSignalCatalog" },
            { "crossings", "buildCrossingCatalog" }, { "spawns", "buildSpawnCatalog" }
        };
        private readonly VisualElement root;
        private readonly RoadEditingTool tool;
        private string activeBuild;
        private object observedSelection;
        private readonly BuildWorkspaceProperties properties;
        private readonly List<(Button button, Action callback)> subscriptions = new List<(Button, Action)>();
        private readonly Dictionary<string, string> choices = new Dictionary<string, string>
        {
            { "segments", "two-way" }, { "junctions", "t-11" }, { "signs", "speed" },
            { "signals", "vehicle-signal" }, { "crossings", "crossing" }, { "spawns", "spawn" }
        };
        private readonly Dictionary<string, string> pages = new Dictionary<string, string> { { "roads", "segments" }, { "elements", "signs" } };
        public string Category { get; private set; } = "roads";
        public string Page { get; private set; } = "segments";
        public string SelectedTemplate => Category == "terrain" ? null : choices[Page];

        public BuildWorkspaceNavigation(VisualElement root, RoadEditingTool tool, RoadEditorApplication app)
        {
            this.root = root ?? throw new ArgumentNullException(nameof(root)); this.tool = tool;
            foreach (var category in new[] { "roads", "elements", "terrain" })
            { var key = category; Bind("category-" + key, () => {tool.SetMode(RoadToolMode.Select);tool.ClearElementSelection();activeBuild=null;SelectCategory(key);}); }
            foreach (var page in Catalogs.Keys) { var key = page; Bind("tab-" + key, () => {tool.SetMode(RoadToolMode.Select);tool.ClearElementSelection();activeBuild=null;SelectPage(key);}); }
            foreach (var template in Templates)
            { var item = template; Bind("template-" + item.Id, () => SelectTemplate(item.Id)); }
            // Simulation is not an available mode yet; do not pretend to switch to it.
            root.Q<Button>("simulationMode").SetEnabled(false);
            root.Q<Button>("simulationMode").tooltip = "Symulacja — późniejszy etap";
            foreach (var id in new[] { "vehicle-signal", "pedestrian-signal", "crossing" })
            {
                var thumbnail = root.Q<Button>("template-" + id).Q(className: "build-thumbnail");
                thumbnail.RemoveFromClassList("thumb-" + id);
                BuildTrafficPreview artwork = id == "crossing" ? (BuildTrafficPreview)new BuildCrossingPreview() : new BuildSignalPreview(id == "pedestrian-signal");
                artwork.style.position = Position.Absolute;
                artwork.style.left = artwork.style.right = artwork.style.top = artwork.style.bottom = 0;
                thumbnail.Add(artwork);
            }
            properties = new BuildWorkspaceProperties(root, SelectTemplate, tool, app);
            root.Q<Button>("template-speed").tooltip="Wskaż pas zwykłej drogi; kierunek znaku wynika z wybranej strony jezdni.";
            root.Q<Button>("template-vehicle-signal").tooltip="Wskaż wlot skrzyżowania. Obecny model obsługuje jeden sygnał dla całego wlotu.";
            root.Q<Button>("template-pedestrian-signal").tooltip="Wskaż istniejące przejście dla pieszych.";
            root.Q<Button>("template-spawn").tooltip="Wskaż koniec zwykłej drogi. Start i cel wynikają z kierunków pasów.";
            Render();
        }
        private void Bind(string name, Action callback)
        {
            var button = root.Q<Button>(name) ?? throw new InvalidOperationException("Missing build UI button: " + name);
            button.clicked += callback;
            subscriptions.Add((button, callback));
        }
        private void SelectCategory(string category)
        {
            Category = category;
            if (pages.TryGetValue(category, out var page)) Page = page;
            Render();
        }
        private void SelectPage(string page)
        {
            Category = page == "segments" || page == "junctions" ? "roads" : "elements";
            Page = page; pages[Category] = page;
            Render();
        }
        private void SelectTemplate(string id)
        {
            if (activeBuild == id) { tool.SetMode(RoadToolMode.Select); activeBuild = null; Render(); return; }
            var entry = Templates.First(t => t.Id == id);
            activeBuild = id;
            choices[entry.Page] = id;
            SelectPage(entry.Page);
            if (entry.Page == "segments") properties.BeginRoadBuild();
            else if (entry.Page == "junctions") properties.BeginJunctionBuild();
            else properties.BeginElementBuild();
            Render();root.Q<ScrollView>(entry.Panel).scrollOffset = Vector2.zero;
        }
        private void Visible(string name, bool show) => root.Q(name).EnableInClassList("build-hidden", !show);
        private void Active(string name, bool active) => root.Q<Button>(name).EnableInClassList("build-active", active);
        private void Render()
        {
            foreach (var category in new[] { "roads", "elements", "terrain" }) Active("category-" + category, Category == category);
            root.Q<Label>(className: "build-library-title").text = Category == "roads" ? "Drogi" : Category == "elements" ? "Elementy" : "Teren";
            Visible("buildRoadTabs", Category == "roads");
            Visible("buildElementTabs", Category == "elements");
            foreach (var catalog in Catalogs)
            {
                Visible(catalog.Value, Category != "terrain" && Page == catalog.Key);
                Active("tab-" + catalog.Key, Category != "terrain" && Page == catalog.Key);
            }
            foreach (var panel in Templates.Select(t => t.Panel).Append("buildDrivingProperties").Distinct()) Visible(panel, false);
            Visible("buildInspector", Category != "terrain");
            if (Category == "terrain") return;
            var entry = Templates.First(t => t.Id == SelectedTemplate);
            foreach (var template in Templates) Active("template-" + template.Id, activeBuild == template.Id);
            root.Q<Label>(className: "build-object-title").text = entry.Title;
            Visible(entry.Panel, true);
            properties.Show(entry.Id, entry.Page, entry.Panel, entry.Sign, entry.Forward, entry.Backward, entry.Arms, entry.TemplateIndex);
        }
        public void Tick()
        {
            var element=properties.PickedElementTemplate();
            if(tool.ElementPlacement==null && element!=null && element!=SelectedTemplate) { var entry=Templates.First(t=>t.Id==element);choices[entry.Page]=element;SelectPage(entry.Page); }
            var selection=tool.Mode==RoadToolMode.Select && tool.ElementPlacement==null && element==null ? (object)tool.SelectedJunction??tool.SelectedRoad : null;
            if(!ReferenceEquals(selection,observedSelection)) { observedSelection=selection; if(element==null && tool.ElementPlacement==null){if(selection==null && tool.Mode==RoadToolMode.Select)Render();if(selection!=null && tool.SelectedJunction!=null && Page!="junctions")SelectPage("junctions");else if(selection!=null && tool.SelectedJunction==null && tool.SelectedRoad!=null && Page!="segments")SelectPage("segments");} }
            if(activeBuild!=null && tool.Mode==RoadToolMode.Select && tool.ElementPlacement==null){activeBuild=null;foreach(var t in Templates)Active("template-"+t.Id,false);}
            properties.Tick();
        }
        public bool HasTextFocus(VisualElement focus) => properties.HasTextFocus(focus);
        public void Dispose()
        {
            foreach (var binding in subscriptions) binding.button.clicked -= binding.callback;
            subscriptions.Clear();
            properties.Dispose();
        }
    }
}
