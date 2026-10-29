using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    /// <summary>Presentation-only navigation. No map, editing tool or command history references.</summary>
    internal sealed class BuildWorkspaceNavigation : IDisposable
    {
        private sealed class Template
        {
            public readonly string Id, Page, Title, Panel, Sign;
            public readonly int Forward, Backward, Arms;
            public Template(string id, string page, string title, string panel, int forward = 0, int backward = 0, int arms = 0, string sign = null)
            { Id = id; Page = page; Title = title; Panel = panel; Forward = forward; Backward = backward; Arms = arms; Sign = sign; }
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
            new Template("t-11", "junctions", "Skrzyżowanie 1 + 1 × 3T", "buildJunctionProperties", 1, 1, 3),
            new Template("x-11", "junctions", "Skrzyżowanie 1 + 1 × 4T", "buildJunctionProperties", 1, 1, 4),
            new Template("x-22", "junctions", "Skrzyżowanie 2 + 2 × 4T", "buildJunctionProperties", 2, 2, 4),
            new Template("r-11", "junctions", "Rondo 1 + 1 × 4R", "buildRoundaboutProperties", 1, 1, 4),
            new Template("r-22", "junctions", "Rondo 2 + 2 × 4R", "buildRoundaboutProperties", 2, 2, 4),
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

        public BuildWorkspaceNavigation(VisualElement root)
        {
            this.root = root ?? throw new ArgumentNullException(nameof(root));
            foreach (var category in new[] { "roads", "elements", "terrain" })
            { var key = category; Bind("category-" + key, () => SelectCategory(key)); }
            foreach (var page in Catalogs.Keys) { var key = page; Bind("tab-" + key, () => SelectPage(key)); }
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
            var entry = Templates.First(t => t.Id == id);
            choices[entry.Page] = id;
            SelectPage(entry.Page);
            root.Q<ScrollView>(entry.Panel).scrollOffset = Vector2.zero;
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
            foreach (var template in Templates) Active("template-" + template.Id, choices[template.Page] == template.Id);
            root.Q<Label>(className: "build-object-title").text = entry.Title;
            var header = root.Q(className: "build-header");
            header.Q(className: "build-field").EnableInClassList("build-hidden", entry.Page != "segments");
            Visible(entry.Panel, true);
            if (entry.Page == "segments") RoadPreview(entry);
            if (entry.Page == "junctions") JunctionPreview(entry);
            if (entry.Page == "signs") SignPreview(entry);
            if (entry.Page == "signals") SignalPreview(entry);
            if (entry.Page == "crossings")
            {
                var old = root.Q(entry.Panel).Q(className: "build-element-preview");
                if (!(old is BuildCrossingPreview))
                { var artwork = new BuildCrossingPreview(); artwork.AddToClassList("build-element-preview"); old.parent.Insert(old.parent.IndexOf(old), artwork); old.RemoveFromHierarchy(); }
            }
        }
        private static void Value(VisualElement parent, string title, string value)
        {
            foreach (var field in parent.Query<VisualElement>(className: "build-field").ToList())
                if (field.Q<Label>(className: "build-field-label")?.text == title)
                    field.Q(className: "build-value").Q<Label>().text = value;
        }
        private static void FieldVisible(VisualElement parent, string title, bool show)
        {
            foreach (var field in parent.Query<VisualElement>(className: "build-field").ToList())
                if (field.Q<Label>(className: "build-field-label")?.text == title) field.EnableInClassList("build-hidden", !show);
        }
        private void RoadPreview(Template entry)
        {
            var panel = root.Q(entry.Panel);
            var strips = panel.Q(className: "build-road-strips");
            strips.Clear();
            double total = 1.5 + 3.5 * (entry.Forward + entry.Backward) + (entry.Backward > 0 ? 0.15 : 0);
            float scale = 250f / Mathf.Max(14, (float)total);
            void Strip(string style, float width, string icon = null)
            {
                var element = new VisualElement(); element.AddToClassList("build-strip"); element.AddToClassList(style);
                element.style.width = width * scale;
                if (icon != null) { var arrow = new VisualElement(); arrow.AddToClassList("build-icon"); arrow.AddToClassList("icon-" + icon); element.Add(arrow); }
                strips.Add(element);
            }
            Strip("build-shoulder", .75f); strips[0].AddToClassList("build-strip-selected");
            for (int i = 0; i < entry.Backward; i++) Strip("build-driving", 3.5f, "arrow-right");
            if (entry.Backward > 0) Strip("build-centerline", .15f);
            for (int i = 0; i < entry.Forward; i++) Strip("build-driving", 3.5f, "arrow-left");
            Strip("build-shoulder", .75f);
            panel.Q<Label>(className: "build-dimension").text = total.ToString("0.##", CultureInfo.InvariantCulture) + " m";
            Value(panel, "Typ", "Pobocze"); Value(panel, "Szerokość", "0.75");
        }
        private void JunctionPreview(Template entry)
        {
            var panel = root.Q(entry.Panel);
            var preview = panel.Q(className: "build-junction-placeholder");
            foreach (var template in Templates.Where(t => t.Page == "junctions")) preview.RemoveFromClassList("thumb-" + template.Id);
            preview.RemoveFromClassList("preview-junction"); preview.RemoveFromClassList("preview-roundabout");
            preview.AddToClassList("thumb-" + entry.Id);
            Value(panel, "Liczba wlotów", entry.Arms.ToString(CultureInfo.InvariantCulture));
            Value(panel, "Liczba pasów", (entry.Forward + entry.Backward).ToString(CultureInfo.InvariantCulture));
        }
        private void SignPreview(Template entry)
        {
            var panel = root.Q(entry.Panel);
            var face = panel.Q(className: "build-sign-face");
            foreach (var name in face.GetClasses().Where(c => c.StartsWith("sign-", StringComparison.Ordinal)).ToArray()) face.RemoveFromClassList(name);
            face.AddToClassList("sign-" + entry.Sign);
            FieldVisible(panel, "Wariant", entry.Id != "yield" && entry.Id != "stop");
            foreach (var section in panel.Query<VisualElement>(className: "build-section").ToList())
                if (section.Q<Label>(className: "build-section-title")?.text == "Prędkość") section.EnableInClassList("build-hidden", entry.Id != "speed");
        }
        private void SignalPreview(Template entry)
        {
            var panel = root.Q(entry.Panel); bool pedestrian = entry.Id == "pedestrian-signal";
            FieldVisible(panel, "Zielona strzałka w prawo", !pedestrian);
            var old = panel.Q(className: "build-element-preview");
            var preview = new BuildSignalPreview(pedestrian); preview.AddToClassList("build-element-preview");
            old.parent.Insert(old.parent.IndexOf(old), preview); old.RemoveFromHierarchy();
        }
        public void Dispose()
        {
            foreach (var binding in subscriptions) binding.button.clicked -= binding.callback;
            subscriptions.Clear();
        }
    }
}
