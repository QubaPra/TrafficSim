using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class BuildRoadPlanPreview : BuildTrafficPreview
    {
        private readonly BuildUiDraft draft;
        private readonly Action<int> choose;
        public BuildRoadPlanPreview(BuildUiDraft draft, Action<int> choose)
        {
            this.draft = draft; this.choose = choose; pickingMode = PickingMode.Position;
            AddToClassList("build-plan-preview"); AddToClassList("build-click-target");
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                var p = e.localPosition; float y = (p.y - contentRect.y) / contentRect.height * 195, x = (p.x - contentRect.x) / contentRect.width * 290;
                float t = Mathf.Clamp01((y - 8) / 179);
                int boundary = -1; float nearest = 4.5f;
                for (int i = 0; i <= draft.Parts.Count; i++) { float distance = Mathf.Abs(x - BoundaryAt(i, t)); if (distance < nearest) { nearest = distance; boundary = i; } }
                if (boundary >= 0) choose(-boundary - 1);
                else for (int i = 0; i < draft.Parts.Count; i++) { var b = Bounds(i, t); if (x >= b.x && x <= b.y) { choose(i); break; } }
                e.StopPropagation();
            });
            for (int i = 0; i < draft.Parts.Count; i++)
                if (draft.Parts[i].Kind == "driving" || draft.Parts[i].Kind == "cycle" || draft.Parts[i].Kind == "emergency")
                {
                    var glyph = new VisualElement { name = "laneArrow-" + i, pickingMode = PickingMode.Ignore };
                    glyph.AddToClassList("build-road-mark"); glyph.AddToClassList(draft.Parts[i].Shape == "merge" ? "build-merge-arrow" : "build-straight-arrow"); Add(glyph);
                }
            RegisterCallback<GeometryChangedEvent>(_ => PlaceMergeArrows());
        }
        private int AnchorIndex()
        {
            int best = draft.Parts.FindIndex(p => p.Kind == "driving" && p.Shape == "normal");
            if (best < 0) best = draft.Parts.FindIndex(p => p.Shape == "normal");
            return best < 0 ? 0 : best;
        }
        private void PlaceMergeArrows()
        {
            foreach (var glyph in Children())
            {
                int index = int.Parse(glyph.name.Substring("laneArrow-".Length), System.Globalization.CultureInfo.InvariantCulture);
                var b = Bounds(index, .5f); bool backward = draft.Parts[index].Direction == "backward";
                float sign = draft.Parts[index].Shape == "merge" ? (index < AnchorIndex() ? -1 : 1) * (backward ? -1 : 1) : 1;
                glyph.style.width = Length.Percent(26f / 290 * 100); glyph.style.height = Length.Percent(44f / 195 * 100);
                glyph.style.left = Length.Percent(((b.x + b.y) / 2 - 13) / 290 * 100); glyph.style.top = Length.Percent(77f / 195 * 100);
                glyph.style.scale = new Scale(new Vector3(sign, 1, 1)); glyph.style.rotate = new Rotate(backward ? 180 : 0);
            }
        }
        private float Width(BuildUiDraft.Part p, float t)
        {
            float progress = p.Direction == "forward" ? 1 - t : t;
            float smooth = progress * progress * (3 - 2 * progress);
            return p.Width * (p.Shape == "merge" ? 1 - smooth : p.Shape == "split" ? smooth : 1);
        }
        private Vector2 Bounds(int index, float t)
        {
            float scale = 250 / Mathf.Max(14, draft.Parts.Sum(p => p.Width));
            int anchor = AnchorIndex();
            // Keep the surviving carriageway at a fixed X. Only the added/ending lane moves sideways.
            float anchorCentre = (290 - draft.Parts.Sum(p => p.Width) * scale) / 2;
            for (int i = 0; i < anchor; i++) anchorCentre += draft.Parts[i].Width * scale;
            anchorCentre += draft.Parts[anchor].Width * scale / 2;
            float left = anchorCentre - Width(draft.Parts[anchor], t) * scale / 2;
            for (int i = 0; i < anchor; i++) left -= Width(draft.Parts[i], t) * scale;
            for (int i = 0; i < index; i++) left += Width(draft.Parts[i], t) * scale;
            return new Vector2(left, left + Width(draft.Parts[index], t) * scale);
        }
        private float BoundaryAt(int index, float t) => index == 0 ? Bounds(0, t).x : Bounds(index - 1, t).y;
        protected override void Draw()
        {
            float scale = 250 / Mathf.Max(14, draft.Parts.Sum(p => p.Width));
            for (int i = 0; i < draft.Parts.Count; i++)
            {
                var part = draft.Parts[i];
                var color = part.Kind == "driving" || part.Kind == "shoulder" || part.Kind == "emergency" ? "#485357" : part.Kind == "island" ? "#71856b" : part.Kind == "cycle" ? "#885c50" : "#a0a49d";
                Painter.BeginPath();
                for (int step = 0; step <= 24; step++) { float t = step / 24f; var bounds = Bounds(i, t); if (step == 0) Painter.MoveTo(P(bounds.x, 8)); else Painter.LineTo(P(bounds.x, 8 + t * 179)); }
                for (int step = 24; step >= 0; step--) { float t = step / 24f; var bounds = Bounds(i, t); Painter.LineTo(P(bounds.y, 8 + t * 179)); }
                Painter.ClosePath(); Painter.fillColor = draft.SelectedBoundary < 0 && i == draft.SelectedPart ? Color.Lerp(C(color), C("#79bfa7"), .18f) : C(color); Painter.Fill();
                if (draft.SelectedBoundary < 0 && i == draft.SelectedPart) { Painter.strokeColor = C("#8cd4be"); Painter.lineWidth = 2; Painter.Stroke(); }
            }
            for (int index = 0; index <= draft.Parts.Count; index++)
            {
                string marking = draft.BoundaryMarking(index); float width = draft.BoundaryWidth(index) * scale;
                bool selected = draft.SelectedBoundary == index;
                for (int step = 0; step < 60; step++)
                {
                    float t = step / 60f, next = (step + 1) / 60f;
                    var a = new Vector2(BoundaryAt(index, t), 8 + t * 179); var b = new Vector2(BoundaryAt(index, next), 8 + next * 179);
                    if (selected) Line(new Color(.55f, .83f, .74f, .2f), width + 5, a, b);
                    bool edge = index == 0 || index == draft.Parts.Count || draft.Parts[index - 1].Kind == "shoulder" || draft.Parts[index].Kind == "shoulder";
                    bool gap = marking == "dashed" && (edge ? step % 4 >= 2 : step % 12 >= 4) || marking == "warning" && step % 10 >= 8;
                    if (marking == "none" || gap) continue;
                    if (marking == "double")
                    {
                        Line(C("#eceee4"), width, a + Vector2.left * width, b + Vector2.left * width);
                        Line(C("#eceee4"), width, a + Vector2.right * width, b + Vector2.right * width);
                    }
                    else Line(C("#eceee4"), width, a, b);
                }
                Circle(BoundaryAt(index, .98f), 183, selected ? 3.2f : 2.1f, C(selected ? "#8cd4be" : "#9caea8"));
            }
        }
    }
    internal sealed class BuildJunctionPlanPreview : BuildTrafficPreview
    {
        private readonly BuildUiDraft draft;
        private readonly Action<int, bool> port;
        private readonly Action<int> route;
        private readonly bool paths;
        private readonly List<Vector2[]> curves = new List<Vector2[]>();
        public BuildJunctionPlanPreview(BuildUiDraft draft, bool paths, Action<int, bool> port, Action<int> route)
        {
            this.draft = draft; this.paths = paths; this.port = port; this.route = route;
            pickingMode = PickingMode.Position; AddToClassList("build-plan-preview"); AddToClassList("build-click-target");
            RegisterCallback<PointerDownEvent>(Click);
            for (int arm = 0; arm < draft.Arms; arm++)
            {
                int index = arm;
                var number = new Label((arm + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) { name = "junction-port-label-" + (arm + 1), tooltip = "Wlot " + (arm + 1), focusable = true };
                number.AddToClassList("build-port-number");
                number.RegisterCallback<PointerDownEvent>(e => { if (e.button != 0) return; port(index, false); e.StopPropagation(); });
                number.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.Space) { port(index, false); e.StopPropagation(); } });
                Add(number);
            }
            RegisterCallback<GeometryChangedEvent>(_ => PlaceLabels());
        }
        private bool Round => draft.Id.StartsWith("r-", StringComparison.Ordinal);
        private float IslandRadius => Mathf.Clamp(draft.Diameter * .6f, 2, 36);
        private float RingInner => IslandRadius;
        private float RingOuter => Mathf.Min(73, RingInner + 10 + draft.RingLanes * 9);
        private float Angle(int arm) => draft.Arms == 3 ? new[] { Mathf.PI, 0, Mathf.PI / 2 }[arm] : -Mathf.PI / 2 + arm * 2 * Mathf.PI / draft.Arms;
        private Vector2 Radial(float angle, float radius) => new Vector2(145 + Mathf.Cos(angle) * radius, 99 + Mathf.Sin(angle) * radius);
        private void PlaceLabels()
        {
            for (int arm = 0; arm < draft.Arms; arm++)
            {
                float angle = Angle(arm); var centre = Radial(angle, 85) + new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * (draft.Ports[arm] * 3 + 17);
                var label = this[arm]; label.style.left = Length.Percent((centre.x - 7) / 290 * 100); label.style.top = Length.Percent((centre.y - 7) / 195 * 100);
                label.style.width = Length.Percent(14f / 290 * 100); label.style.height = Length.Percent(14f / 195 * 100);
                label.style.color = C(!draft.RingSelected && draft.SelectedPort == arm ? "#8cd4be" : "#dce5df");
            }
        }
        private Vector2 End(int arm, int lane, bool exit)
        { float angle = Angle(arm), offset = (lane + .7f) * 6 * (exit ? 1 : -1); return Radial(angle, 79) + new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * offset; }
        private static Vector2 Cubic(Vector2 a, Vector2 c, Vector2 d, Vector2 b, float t)
        { float s = 1 - t; return s * s * s * a + 3 * s * s * t * c + 3 * s * t * t * d + t * t * t * b; }
        private Vector2[] Curve(BuildUiDraft.Route r)
        {
            var a = End(r.From, r.FromLane, false); var b = End(r.To, r.ToLane, true); var result = new List<Vector2>();
            var centre = new Vector2(145, 99);
            if (Round)
            {
                float first = Angle(r.From) + .12f, last = Angle(r.To) - .12f;
                while (last >= first) last -= 2 * Mathf.PI;
                if (r.From == r.To) last -= 2 * Mathf.PI;
                float delta = first - last, laneWidth = (RingOuter - RingInner) / draft.RingLanes;
                float radius = RingInner + ((r.FromLane % draft.RingLanes) + .5f) * laneWidth;
                // Slight route offsets separate exits that would otherwise share the exact same circle.
                radius += (delta / (2 * Mathf.PI) - .5f) * 5 + r.ToLane * 1.2f;
                radius = Mathf.Clamp(radius, RingInner + 2, RingOuter - 2);
                // Screen Y grows downward: decreasing angles travel counterclockwise.
                // Intersect each straight, lane-aligned approach with its circulation circle.
                float entryOffset = (r.FromLane + .7f) * 6;
                float exitOffset = (r.ToLane + .7f) * 6;
                radius = Mathf.Max(radius, Mathf.Max(entryOffset, exitOffset) + 1);
                first = Angle(r.From) - Mathf.Asin(entryOffset / radius) - .16f;
                last = Angle(r.To) + Mathf.Asin(exitOffset / radius) + .16f;
                while (last >= first) last -= 2 * Mathf.PI;
                var inward = -new Vector2(Mathf.Cos(Angle(r.From)), Mathf.Sin(Angle(r.From)));
                var outward = new Vector2(Mathf.Cos(Angle(r.To)), Mathf.Sin(Angle(r.To)));
                var start = Radial(first, radius); var end = Radial(last, radius);
                var startTangent = new Vector2(Mathf.Sin(first), -Mathf.Cos(first));
                var endTangent = new Vector2(Mathf.Sin(last), -Mathf.Cos(last));
                float blend = 8;
                var entry = a + inward * Mathf.Max(0, 79 - radius - blend);
                var exit = b - outward * Mathf.Max(0, 79 - radius - blend);
                result.Add(a); result.Add(entry);
                for (int i = 1; i <= 12; i++) result.Add(Cubic(entry, entry + inward * blend, start - startTangent * blend, start, i / 12f));
                for (int i = 1; i <= 64; i++) result.Add(Radial(Mathf.Lerp(first, last, i / 64f), radius));
                for (int i = 1; i <= 12; i++) result.Add(Cubic(end, end + endTangent * blend, exit - outward * blend, exit, i / 12f));
                result.Add(b);
            }
            else
            {
                var incoming = -new Vector2(Mathf.Cos(Angle(r.From)), Mathf.Sin(Angle(r.From)));
                var outgoing = new Vector2(Mathf.Cos(Angle(r.To)), Mathf.Sin(Angle(r.To)));
                float plate = Mathf.Clamp(draft.Radius * 2 + 25, 35, 75);
                float approach = Mathf.Max(4, 79 - plate + 8);
                var entry = a + incoming * approach; var exit = b - outgoing * approach;
                result.Add(a); result.Add(entry);
                if (r.From == r.To)
                {
                    // A semicircle with tangents parallel to the approach: no crossed control handles.
                    var midpoint = (entry + exit) * .5f; var lateral = (entry - exit) * .5f;
                    for (int i = 1; i <= 32; i++)
                    { float angle = i * Mathf.PI / 32; result.Add(midpoint + lateral * Mathf.Cos(angle) + incoming * lateral.magnitude * Mathf.Sin(angle)); }
                }
                else
                {
                    float distance = Vector2.Distance(entry, exit);
                    float handle = distance * .55f;
                    var c = entry + incoming * handle; var d = exit - outgoing * handle;
                    for (int i = 1; i <= 32; i++) result.Add(Cubic(entry, c, d, exit, i / 32f));
                }
                result.Add(b);
            }
            return result.ToArray();
        }
        protected override void Draw()
        {
            Circle(145, 99, Round ? RingOuter + 2 : Mathf.Clamp(draft.Radius * 2 + 25, 35, 75), C("#414c4e"));
            for (int arm = 0; arm < draft.Arms; arm++)
            {
                float ang = Angle(arm);
                var end = Radial(ang, 85); Line(C("#414c4e"), draft.Ports[arm] * 6 + 10, new Vector2(145, 99), end);
                bool selected = arm == draft.SelectedPort && !draft.RingSelected;
                Circle(end.x, end.y, 10 + draft.Ports[arm], C(selected ? "#466e5c" : "#2c3a39"));
                for (int lane = 0; lane < draft.Ports[arm]; lane++)
                { float offset = (lane - (draft.Ports[arm] - 1) / 2f) * 6; Circle(end.x - Mathf.Sin(ang) * offset, end.y + Mathf.Cos(ang) * offset, 2, C("#d6dfcd")); }
                if (Round && draft.SplitterIslands && draft.Ports[arm] >= 2)
                {
                    var mouth = Radial(ang, RingOuter + 1);
                    var apex = Radial(ang, RingOuter + 14);
                    var perp = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                    Polygon(C(draft.SplitterKind == "painted" ? "#e6c875" : "#71856b"), new[] { mouth - perp * 3.5f, apex, mouth + perp * 3.5f });
                }
            }
            if (Round)
            {
                Circle(145, 99, RingOuter + 1, C(draft.RingSelected ? "#8cd4be" : "#94a49a"));
                Circle(145, 99, RingOuter - 1, C("#414c4e"));
                if (draft.ShapeKind == TrafficSim.Network.RoundaboutShapeKind.TurboStar)
                {
                    int arms = draft.TurboArms > 0 ? draft.TurboArms : 2;
                    double step = draft.TurboStep > 0 ? draft.TurboStep : 0.28;
                    var shape = TrafficSim.Network.RoundaboutShape.TurboStar(arms, step);
                    float rotRad = draft.TurboRotation * Mathf.Deg2Rad;
                    var pts = new List<Vector2>();
                    for (int i = 0; i < 96; i++)
                    {
                        double th = i * 2 * Math.PI / 96;
                        double f = shape.IslandFactor(th - rotRad);
                        pts.Add(new Vector2(145 + Mathf.Cos((float)th) * (IslandRadius * (float)f), 99 + Mathf.Sin((float)th) * (IslandRadius * (float)f)));
                    }
                    Polygon(C("#71856b"), pts.ToArray());
                }
                else if (draft.ShapeKind == TrafficSim.Network.RoundaboutShapeKind.RoundedSquare)
                {
                    var shape = TrafficSim.Network.RoundaboutShape.RoundedSquare(draft.Squareness > 0 ? draft.Squareness : 0.85);
                    var pts = new List<Vector2>();
                    for (int i = 0; i < 96; i++)
                    {
                        double th = i * 2 * Math.PI / 96;
                        double r = shape.Radial(th).r;
                        pts.Add(new Vector2(145 + Mathf.Cos((float)th) * (IslandRadius * (float)r), 99 + Mathf.Sin((float)th) * (IslandRadius * (float)r)));
                    }
                    Polygon(C("#71856b"), pts.ToArray());
                }
                else if (draft.ShapeKind == TrafficSim.Network.RoundaboutShapeKind.Oval)
                {
                    var pts = new List<Vector2>();
                    for (int i = 0; i < 96; i++)
                    {
                        double th = i * 2 * Math.PI / 96;
                        pts.Add(new Vector2(145 + Mathf.Cos((float)th) * (IslandRadius * 1.35f), 99 + Mathf.Sin((float)th) * IslandRadius));
                    }
                    Polygon(C("#71856b"), pts.ToArray());
                }
                else
                {
                    Circle(145, 99, IslandRadius, C("#71856b"));
                }
                if (draft.TransitCorridor)
                {
                    float rad = draft.TransitAngle * Mathf.Deg2Rad;
                    var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                    Line(C("#e6c875"), 2.5f, new Vector2(145, 99) - dir * RingOuter, new Vector2(145, 99) + dir * RingOuter);
                }
                if (draft.ShapeKind == TrafficSim.Network.RoundaboutShapeKind.TurboStar)
                {
                    int arms = draft.TurboArms > 0 ? draft.TurboArms : 2;
                    float sector = 2 * Mathf.PI / arms;
                    float span = sector * 0.85f;
                    float rotRad = draft.TurboRotation * Mathf.Deg2Rad;
                    for (int lane = 1; lane < draft.RingLanes; lane++)
                    {
                        for (int arm = 0; arm < arms; arm++)
                        {
                            float start = arm * sector + rotRad;
                            var spiralPts = new List<Vector2>();
                            for (int k = 0; k <= 24; k++)
                            {
                                float u = 0.05f + 0.85f * (k / 24f);
                                float th = start + span * u;
                                float r = RingInner + (RingOuter - RingInner) * (lane - 1 + u) / draft.RingLanes;
                                spiralPts.Add(new Vector2(145 + Mathf.Cos(th) * r, 99 + Mathf.Sin(th) * r));
                            }
                            var col = draft.TurbineSeparators ? C("#e6a15c") : C("#d1d9cf");
                            Line(col, draft.TurbineSeparators ? 2.0f : 1.2f, spiralPts.ToArray());
                        }
                    }
                }
                else
                {
                    for (int lane = 1; lane < draft.RingLanes; lane++)
                    {
                        float radius = RingInner + (RingOuter - RingInner) * lane / draft.RingLanes;
                        for (int i = 0; i < 120; i++) if (i % 6 < 2) Line(C("#d1d9cf"), .7f, Radial(i * Mathf.PI / 60, radius), Radial((i + 1) * Mathf.PI / 60, radius));
                    }
                }
            }
            var all = draft.Routes(); draft.SelectedRoute = Mathf.Clamp(draft.SelectedRoute, 0, all.Count - 1); int source = all[draft.SelectedRoute].From;
            curves.Clear(); foreach (var r in all) curves.Add(r.From == source || r.FromLane == 0 && r.ToLane == 0 ? Curve(r) : Array.Empty<Vector2>());
            if (!paths) return;
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < all.Count; i++)
            {
                bool selected = i == draft.SelectedRoute; if ((pass == 1) != selected || curves[i].Length == 0) continue;
                var c = C(draft.Blocked.Contains(all[i].Key) ? "#ee9389" : "#8cd4be"); c.a = selected ? 1 : all[i].From == source ? .32f : .045f;
                Line(c, selected ? 2.5f : 1, curves[i]);
            }
        }
        private void Click(PointerDownEvent e)
        {
            if (e.button != 0) return;
            var p = new Vector2((e.localPosition.x - contentRect.x) / contentRect.width * 290, (e.localPosition.y - contentRect.y) / contentRect.height * 195);
            for (int arm = 0; arm < draft.Arms; arm++) if (Vector2.Distance(p, Radial(Angle(arm), 85)) < 12 + draft.Ports[arm]) { port(arm, false); e.StopPropagation(); return; }
            if (Round && Vector2.Distance(p, new Vector2(145, 99)) < RingInner) { port(0, true); e.StopPropagation(); return; }
            if (paths)
            {
                float closest = 5.5f; int index = -1;
                for (int i = 0; i < curves.Count; i++) for (int j = 1; j < curves[i].Length; j++)
                {
                    var a = curves[i][j - 1]; var segment = curves[i][j] - a;
                    float t = segment.sqrMagnitude < .0001f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, segment) / segment.sqrMagnitude);
                    float distance = Vector2.Distance(p, a + segment * t);
                    if (distance < closest) { closest = distance; index = i; }
                }
                if (index >= 0) route(index);
            }
            e.StopPropagation();
        }
    }

}
