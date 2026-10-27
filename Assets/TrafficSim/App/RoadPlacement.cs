using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Rendering;
using TrafficSim.UnityAdapters;

namespace TrafficSim.App
{
    /// <summary>Main-thread placement/picking state; does not edit the authoring document.</summary>
    public sealed class RoadPlacement
    {
        private readonly RoadEditorViewport viewport;
        private readonly RoadRenderWorld rendering;
        private readonly RoadSnapResolver resolver;
        public bool RoadSnapping { get; set; } = true;
        public bool TangentSnapping { get; set; } = true;
        public bool AngleLocked { get; set; }
        public bool LengthLocked { get; set; }
        public double AngleDegrees { get; set; }
        public double LengthMetres { get; set; } = 50;
        public PlacementSnap? Current { get; private set; }
        public string Description { get; private set; } = "Cel: brak";
        public string Warning { get; private set; }
        public int Configuration => HashCode.Combine(RoadSnapping, TangentSnapping, AngleLocked, LengthLocked, AngleDegrees, LengthMetres);
        public RoadPlacement(RoadEditorViewport viewport, RoadRenderWorld rendering)
        { this.viewport = viewport; this.rendering = rendering; resolver = new RoadSnapResolver(viewport.Camera, viewport.Frame); }
        public void Reset() { resolver.Reset(); Current = null; Description = "Cel: brak"; Warning = null; rendering.ShowSnap(null, null, null); }
        public void ClearLocks() { AngleLocked = false; LengthLocked = false; }
        public BuildAttachment? Resolve(MapDocument document, IReadOnlyList<WorldPoint> knots, double endHeight, RoadProfileDefinition profile, Vector3d? preferred, out WorldPoint point)
        {
            viewport.TryPointOnPlane(viewport.ScreenPointer, knots.Count==0?viewport.ActiveHeight:endHeight, out var raw);
            raw = new WorldPoint(raw.X, knots.Count == 0 ? viewport.ActiveHeight : endHeight, raw.Z);
            bool disabled = viewport.Input.FindAction("DisableSnap", true).IsPressed();
            var constraints = new PlacementConstraints(AngleLocked ? AngleDegrees * Math.PI / 180 : (double?)null,
                LengthLocked ? LengthMetres : (double?)null, viewport.Input.FindAction("Boost").IsPressed() && !disabled);
            WorldPoint? origin = knots.Count == 0 ? (WorldPoint?)null : knots[knots.Count - 1];
            var free = raw;
            if (viewport.SnapEnabled && !disabled)
                free = new WorldPoint(Math.Round(raw.X / viewport.SnapSpacing, MidpointRounding.AwayFromZero) * viewport.SnapSpacing, raw.Y,
                    Math.Round(raw.Z / viewport.SnapSpacing, MidpointRounding.AwayFromZero) * viewport.SnapSpacing);
            if (origin.HasValue)
            {
                free = constraints.Apply(origin.Value, free);
                if (!disabled && TangentSnapping && !AngleLocked && !constraints.StepAngle && preferred.HasValue)
                {
                    var direction = new Vector3d(preferred.Value.X, 0, preferred.Value.Z).Normalized;
                    var delta = Vector3d.Between(origin.Value, free);
                    if (Vector3d.Dot(direction, delta.Normalized) > Math.Cos(Math.PI / 30)) free = (direction * delta.HorizontalLength).AddTo(new WorldPoint(origin.Value.X, free.Y, origin.Value.Z));
                }
            }
            if (disabled) resolver.Reset();
            Current = disabled ? null : resolver.Resolve(document, viewport.Roads, id => rendering.GeometryFor(id)?.Axis, raw, free, viewport.ScreenPointer,
                knots, origin, constraints, RoadSnapping, true, viewport.SnapEnabled,
                viewport.Input.FindAction("CycleSnap", true).WasPressedThisFrame(), viewport.FilterHeight, viewport.ActiveHeight, viewport.PickHeightTolerance,
                accept:key=>
                {
                    if(key.Kind==SnapKind.RoadEnd)return false;
                    if(key.Kind==SnapKind.Axis)return JunctionRules.Owner(document,key.Road)==null;
                    if(key.Kind!=SnapKind.LanePort)return true;
                    var road=(Road)document.Entities[key.Road];var lane=road.Lanes.First(l=>l.Id==key.Lane);
                    double length=origin.HasValue?Math.Max(0.01,Vector3d.Between(origin.Value,raw).HorizontalLength):100;
                    return LanePortPlacement.CanMatch(lane.Direction,key.Index==0,profile.Lanes,knots.Count==0,length,lane.Access);
                },interiorAxisOnly:true);
            point = Current?.Point ?? free; Warning = null;
            if (!Current.HasValue || Current.Value.Key.Kind == SnapKind.Grid)
            {
                Description = disabled ? "Alt: przyciąganie wyłączone" : Current.HasValue ? "Cel: siatka" : "Cel: swobodny punkt";
                rendering.ShowSnap(null,null,null); return null;
            }
            var snap = Current.Value;
            Vector3d? tangent = null; EntityId? roadId = snap.IsRoad ? snap.Key.Road : (EntityId?)null;
            if (roadId.HasValue)
            {
                var road = (Road)document.Entities[roadId.Value];
                bool endpoint = snap.Parameter == 0 || snap.Parameter == road.Alignment.Segments.Count;
                if (endpoint && TangentSnapping&&snap.Key.Kind!=SnapKind.RoadJoint) tangent = LanePortPlacement.Direction(snap.Tangent, snap.Parameter == 0, knots.Count == 0);
                if (snap.Key.Kind == SnapKind.LanePort)
                {
                    try { point = LanePortPlacement.AxisForPort(snap.Point, snap.Tangent, snap.Parameter == 0, road.Lanes.First(l => l.Id == snap.Key.Lane).Direction, profile.Lanes, knots.Count == 0,
                        profile.Anchor,profile.Offset,origin.HasValue?Math.Max(0.01,Vector3d.Between(origin.Value,point).HorizontalLength):100,snap.AxisPoint,road.Lanes.First(l=>l.Id==snap.Key.Lane).Access); }
                    catch(ArgumentException e) { point=free; Current=null; Description=e.Message; rendering.ShowSnap(null,null,null); return null; }
                    if (origin.HasValue && !constraints.Allows(origin.Value, point))
                    { point = free; Current = null; Description = "Port poza blokadą kąta/długości"; rendering.ShowSnap(null,null,null); return null; }
                }
                var targetAxis=rendering.GeometryFor(road.Id).Axis;
                double targetWidth=RoadCrossSection.At(road,targetAxis.StationAtParameter(snap.Parameter),targetAxis.Length).Width;
                double ownLength=origin.HasValue?Math.Max(0.01,Vector3d.Between(origin.Value,point).HorizontalLength):100;
                double ownWidth=profile.Lanes.Sum(l=>l.WidthAt(knots.Count==0?0:ownLength,ownLength));
                Warning = snap.Key.Kind==SnapKind.Axis||snap.Key.Kind==SnapKind.RoadJoint?"Dołączenie do osi lub styku dróg utworzy skrzyżowanie, jeśli jest na nie miejsce.":Math.Abs(targetWidth-ownWidth) > 0.01 ?
                    "Połączą się dopasowane zaczepy; pozostałe pasy wymagają kontynuacji lub zwężenia." : null;
            }
            Description = "Cel: " + (snap.Key.Kind==SnapKind.RoadJoint?"styk dróg · skrzyżowanie":snap.Key.Kind == SnapKind.LanePort ? "zaczep pasa" : snap.Key.Kind == SnapKind.Axis ? "oś drogi" : snap.Key.Kind == SnapKind.StrokePoint ? "punkt ciągu" : "koniec / węzeł drogi") +
                (resolver.CandidateCount > 1 ? " · Tab: następny" : "");
            rendering.ShowSnap(snap.Point, tangent, roadId);
            return new BuildAttachment(point, roadId, snap.Parameter, tangent, snap.Key.Lane.IsEmpty ? (EntityId?)null : snap.Key.Lane, snap.AxisPoint);
        }
    }
}
