using System.Collections.Generic;
using System.Linq;

namespace TrafficSim.App
{
    // UI-only working values. Deliberately separate from authored map entities and their history.
    internal sealed class BuildUiDraft
    {
        internal sealed class Part
        {
            public string Kind = "driving", Direction = "forward", Shape = "normal", Marking = "none";
            public float Width = 3.5f;
            public float LineWidth = .12f;
            public bool MarkingAuthored;
            public TrafficSim.Network.Lane Source;
            public string SourceShape;
            public int Access = 23;
            public Part Copy() => (Part)MemberwiseClone();
        }
        public string Id, Page, Sign, Signal = "red", Group = "";
        public float Height, Diameter = 20, Radius = 8, CrossingWidth = 4, StripeWidth = .5f, Speed = 50, Weight = 1;
        public int Arms, RingLanes = 1, SelectedPart, SelectedPort, SelectedRoute, SelectedBoundary = -1;
        public int TemplateIndex = -1;
        public TrafficSim.Network.RoundaboutShapeKind ShapeKind = TrafficSim.Network.RoundaboutShapeKind.Circle;
        public float Squareness = 0;
        public int TurboArms = 0;
        public float TurboStep = 0.28f;
        public float TurboRotation = 0;
        public bool TurbineSeparators = true;
        public string TurbineSeparatorKind = "raised";
        public bool TransitCorridor = false;
        public float TransitAngle = 0;
        public float TransitWidth = 7.0f;
        public bool SplitterIslands = false;
        public float SplitterWidth = 2.5f;
        public float SplitterLength = 14.0f;
        public string SplitterKind = "raised";
        public float ApproachDeflection = 0;
        public string RoundaboutControl = "signs";
        public string LeftMarking = "none";
        public float LeftLineWidth = .12f;
        public bool RingSelected, End, Pedestrian, ArrowPresent, ArrowOn, WithSignal;
        public List<Part> Parts = new List<Part>();
        public List<int> Ports = new List<int>();
        public HashSet<string> Blocked = new HashSet<string>();
        public BuildUiDraft Copy()
        {
            var copy = (BuildUiDraft)MemberwiseClone();
            copy.Parts = Parts.Select(p => p.Copy()).ToList(); copy.Ports = new List<int>(Ports); copy.Blocked = new HashSet<string>(Blocked);
            return copy;
        }
        public static BuildUiDraft Create(string id, string page, string sign, int forward, int backward, int arms, int templateIndex = -1)
        {
            var value = new BuildUiDraft { Id = id, Page = page, Sign = sign, Arms = arms, Pedestrian = id == "pedestrian-signal", RingLanes = forward > 0 ? forward : 1, TemplateIndex = templateIndex };
            for (int i = 0; i < arms; i++) value.Ports.Add(forward + backward);
            if (id == "r-mini") { value.RingLanes = 1; value.Diameter = 3; value.ShapeKind = TrafficSim.Network.RoundaboutShapeKind.Circle; }
            else if (id == "r-oval") { value.RingLanes = 1; value.Diameter = 20; value.ShapeKind = TrafficSim.Network.RoundaboutShapeKind.Oval; value.SplitterIslands = true; value.SplitterWidth = 2.5f; value.SplitterLength = 14f; value.ApproachDeflection = 15f; }
            else if (id == "r-square") { value.RingLanes = 1; value.Diameter = 20; value.ShapeKind = TrafficSim.Network.RoundaboutShapeKind.RoundedSquare; value.Squareness = 0.85f; value.SplitterIslands = true; value.SplitterWidth = 2.5f; value.SplitterLength = 14f; value.ApproachDeflection = 15f; }
            else if (id == "r-turbo2") { value.RingLanes = 2; value.Diameter = 28; value.ShapeKind = TrafficSim.Network.RoundaboutShapeKind.TurboStar; value.TurboArms = 2; value.TurboStep = 0.28f; value.SplitterIslands = true; value.SplitterWidth = 3.0f; value.SplitterLength = 16f; value.ApproachDeflection = 20f; }
            else if (id == "r-turbo4") { value.RingLanes = 2; value.Diameter = 28; value.ShapeKind = TrafficSim.Network.RoundaboutShapeKind.TurboStar; value.TurboArms = 4; value.TurboStep = 0.28f; value.SplitterIslands = true; value.SplitterWidth = 3.0f; value.SplitterLength = 16f; value.ApproachDeflection = 20f; }
            else if (id == "r-33") { value.RingLanes = 3; value.Diameter = 36; value.ShapeKind = TrafficSim.Network.RoundaboutShapeKind.RoundedSquare; value.Squareness = 0.55f; value.SplitterIslands = true; value.SplitterWidth = 3.5f; value.SplitterLength = 18f; value.ApproachDeflection = 20f; }
            else if (id == "r-11") { value.RingLanes = 1; value.Diameter = 16; value.ShapeKind = TrafficSim.Network.RoundaboutShapeKind.Circle; value.SplitterIslands = true; value.SplitterWidth = 2.5f; value.SplitterLength = 14f; value.ApproachDeflection = 15f; }
            else if (id == "r-22") { value.RingLanes = 2; value.Diameter = 16; value.ShapeKind = TrafficSim.Network.RoundaboutShapeKind.Circle; value.SplitterIslands = true; value.SplitterWidth = 3.0f; value.SplitterLength = 16f; value.ApproachDeflection = 18f; }
            if (page == "segments")
            {
                value.Parts.Add(new Part { Kind = "shoulder", Width = .75f });
                for (int i = 0; i < backward; i++) value.Parts.Add(new Part { Direction = "backward" });
                for (int i = 0; i < forward; i++) value.Parts.Add(new Part());
                value.Parts.Add(new Part { Kind = "shoulder", Width = .75f });
                if (id == "merge-in" || id == "merge-out") value.Parts[value.Parts.Count - 2].Shape = id == "merge-in" ? "split" : "merge";
                value.ReconcileBoundaries();
            }
            return value;
        }
        // Painted boundaries belong to the left strip's right edge, like Lane.RightMarking.
        // Paint never contributes to the sum of physical widths.
        public void ReconcileBoundaries()
        {
            for (int i = 0; i < Parts.Count; i++)
            {
                var left = Parts[i]; if (left.MarkingAuthored) continue;
                var right = i + 1 < Parts.Count ? Parts[i + 1] : null;
                bool a = left.Kind == "driving" || left.Kind == "cycle" || left.Kind == "emergency";
                bool b = right != null && (right.Kind == "driving" || right.Kind == "cycle" || right.Kind == "emergency");
                left.Marking = right == null ? "none" : a && b ? left.Direction == right.Direction ? "dashed" : "double" : a || b ? "solid" : "none";
            }
            if (SelectedBoundary > Parts.Count) SelectedBoundary = Parts.Count;
        }
        public string BoundaryMarking(int i) => i == 0 ? LeftMarking : Parts[i - 1].Marking;
        public float BoundaryWidth(int i) => i == 0 ? LeftLineWidth : Parts[i - 1].LineWidth;
        public void SetBoundaryMarking(int i, string value)
        { if (i == 0) LeftMarking = value; else { Parts[i - 1].Marking = value; Parts[i - 1].MarkingAuthored = true; } }
        public void SetBoundaryWidth(int i, float value)
        { if (i == 0) LeftLineWidth = value; else Parts[i - 1].LineWidth = value; }
        public readonly struct Route
        {
            public readonly int From, FromLane, To, ToLane;
            public Route(int from, int fromLane, int to, int toLane) { From = from; FromLane = fromLane; To = to; ToLane = toLane; }
            public string Key => $"{From}-{FromLane}-{To}-{ToLane}";
            public string Label => $"{From + 1}.{FromLane + 1} → {To + 1}.{ToLane + 1}" + (From == To ? " · Zawracanie" : "");
        }
        public List<Route> Routes()
        {
            var list = new List<Route>();
            for (int a = 0; a < Arms; a++) for (int i = 0; i < System.Math.Max(1, Ports[a] / 2); i++)
                for (int b = 0; b < Arms; b++) for (int j = 0; j < (Ports[b] + 1) / 2; j++) list.Add(new Route(a, i, b, j));
            return list;
        }
    }
}
