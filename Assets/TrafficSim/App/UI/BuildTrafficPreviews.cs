using UnityEngine;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    /// <summary>Native, repaint-on-change traffic equipment artwork. No cameras or world objects.</summary>
    internal abstract class BuildTrafficPreview : VisualElement
    {
        protected Painter2D Painter;
        private float sx, sy;
        protected BuildTrafficPreview()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += context =>
            {
                if (contentRect.width <= 0 || contentRect.height <= 0) return;
                sx = contentRect.width / 290f; sy = contentRect.height / 195f;
                Painter = context.painter2D;
                Draw();
            };
        }
        protected abstract void Draw();
        protected Vector2 P(float x, float y) => new Vector2(x * sx, y * sy);
        protected static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        protected void Box(float x, float y, float w, float h, Color color)
        {
            Painter.fillColor = color; Painter.BeginPath(); Painter.MoveTo(P(x, y));
            Painter.LineTo(P(x + w, y)); Painter.LineTo(P(x + w, y + h)); Painter.LineTo(P(x, y + h)); Painter.ClosePath(); Painter.Fill();
        }
        protected void Circle(float x, float y, float radius, Color color)
        { Painter.fillColor = color; Painter.BeginPath(); Painter.Arc(P(x, y), radius * Mathf.Min(sx, sy), Angle.Degrees(0), Angle.Degrees(360)); Painter.Fill(); }
        protected void Line(Color color, float width, params Vector2[] points)
        {
            Painter.strokeColor = color; Painter.lineWidth = width * Mathf.Min(sx, sy);
            Painter.BeginPath(); Painter.MoveTo(P(points[0].x, points[0].y));
            for (int i = 1; i < points.Length; i++) Painter.LineTo(P(points[i].x, points[i].y));
            Painter.Stroke();
        }
        protected void Head(float x, float y, float scale, bool pedestrian, string state, bool arrow, bool arrowOn)
        {
            float height = pedestrian ? 112 : 158;
            Box(x + 23 * scale, y + height * scale, 6 * scale, 30 * scale, C("#7a8988"));
            Box(x - 2 * scale, y - 2 * scale, 56 * scale, (height + 4) * scale, C("#596361"));
            Box(x, y, 52 * scale, height * scale, C("#101719"));
            int count = pedestrian ? 2 : 3;
            for (int i = 0; i < count; i++)
            {
                float cy = y + (27 + i * 51) * scale;
                // Flat rectangular housing, black protective visor and circular lens.
                Box(x + 2 * scale, cy - 23 * scale, 48 * scale, 25 * scale, C("#070b0d"));
                Circle(x + 26 * scale, cy, 20 * scale, C("#20292b"));
                string color = i == 0 ? "red" : pedestrian ? "green" : i == 1 ? "yellow" : "green";
                bool on = state == color || state == "redYellow" && (color == "red" || color == "yellow");
                var lit = C(on ? color == "red" ? "#f04b40" : color == "yellow" ? "#ffc341" : "#41d98b" : "#30403a");
                float cx = x + 26 * scale;
                if (!pedestrian) Circle(cx, cy, 16 * scale, lit);
                else
                {
                    Circle(cx, cy - 11 * scale, 3.3f * scale, lit);
                    if (color == "red")
                    {
                        Box(cx - 3 * scale, cy - 6 * scale, 6 * scale, 13 * scale, lit);
                        Line(lit, 2.8f * scale, new Vector2(cx - 5 * scale, cy - 5 * scale), new Vector2(cx - 6 * scale, cy + 4 * scale));
                        Line(lit, 2.8f * scale, new Vector2(cx + 5 * scale, cy - 5 * scale), new Vector2(cx + 6 * scale, cy + 4 * scale));
                        Line(lit, 3 * scale, new Vector2(cx - 2 * scale, cy + 5 * scale), new Vector2(cx - 3 * scale, cy + 15 * scale));
                        Line(lit, 3 * scale, new Vector2(cx + 2 * scale, cy + 5 * scale), new Vector2(cx + 3 * scale, cy + 15 * scale));
                    }
                    else
                    {
                        Line(lit, 5 * scale, new Vector2(cx + 2 * scale, cy - 6 * scale), new Vector2(cx - 1 * scale, cy + 4 * scale));
                        Line(lit, 3 * scale, new Vector2(cx + 1 * scale, cy - 4 * scale), new Vector2(cx - 7 * scale, cy + 1 * scale), new Vector2(cx - 12 * scale, cy - 1 * scale));
                        Line(lit, 3 * scale, new Vector2(cx + 3 * scale, cy - 4 * scale), new Vector2(cx + 8 * scale, cy + 2 * scale), new Vector2(cx + 12 * scale, cy + 3 * scale));
                        Line(lit, 3.5f * scale, new Vector2(cx - 1 * scale, cy + 3 * scale), new Vector2(cx - 5 * scale, cy + 9 * scale), new Vector2(cx - 11 * scale, cy + 14 * scale));
                        Line(lit, 3.5f * scale, new Vector2(cx, cy + 4 * scale), new Vector2(cx + 5 * scale, cy + 9 * scale), new Vector2(cx + 8 * scale, cy + 15 * scale));
                    }
                }
            }
            if (!pedestrian && arrow)
            {
                Box(x + 58 * scale, y + 107 * scale, 46 * scale, 40 * scale, C("#080e10"));
                var green = C(arrowOn ? "#41d98b" : "#263a30");
                Line(green, 3 * scale, new Vector2(x + 67 * scale, y + 127 * scale), new Vector2(x + 94 * scale, y + 127 * scale));
                Line(green, 3 * scale, new Vector2(x + 86 * scale, y + 119 * scale), new Vector2(x + 94 * scale, y + 127 * scale), new Vector2(x + 86 * scale, y + 135 * scale));
            }
        }
    }
    internal sealed class BuildSignalPreview : BuildTrafficPreview
    {
        public bool Pedestrian, ArrowPresent, ArrowOn;
        public string SignalState = "red";
        public BuildSignalPreview(bool pedestrian) { Pedestrian = pedestrian; }
        protected override void Draw() => Head(119, Pedestrian ? 31 : 9, 1, Pedestrian, SignalState, ArrowPresent, ArrowOn);
    }
    internal sealed class BuildCrossingPreview : BuildTrafficPreview
    {
        public float Width = 4, StripeWidth = .5f;
        public bool WithSignal;
        public BuildCrossingPreview()
        {
            var sign = new VisualElement { pickingMode = PickingMode.Ignore };
            sign.AddToClassList("build-crossing-sign"); Add(sign);
        }
        protected override void Draw()
        {
            Box(0, 44, 290, 88, C("#9da99e")); Box(0, 47, 290, 82, C("#465255"));
            float width = Width * 14, left = 145 - width / 2, stripe = StripeWidth * 14;
            for (float x = 0; x < 290; x += 16)
                if (x < left - 12 || x > left + width + 6) Box(x, 87, 7, 1, C("#cbd4cb"));
            // P-10 bars are parallel to the vehicle direction, not perpendicular to it.
            for (float y = 49; y + stripe <= 129; y += stripe * 2) Box(left, y, width, stripe, C("#eceee4"));
            if (WithSignal) Head(222, 131, .28f, true, "red", false, false);
        }
    }
}
