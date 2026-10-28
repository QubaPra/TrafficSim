using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using UnityEngine;
using EntityId = TrafficSim.Core.EntityId;

namespace TrafficSim.UnityAdapters
{
    public sealed class RoadSnapResolver
    {
        private readonly Camera camera;
        private readonly WorldFrame frame;
        private readonly SnapSelector selector = new SnapSelector();
        private readonly HashSet<EntityId> nearby = new HashSet<EntityId>();
        private readonly List<PlacementSnap> candidates = new List<PlacementSnap>();
        private Vector2 cyclePosition;
        private bool cycled, previousPorts;
        private MapDocument jointSource;
        private readonly HashSet<(EntityId,int)> joints=new HashSet<(EntityId,int)>();
        public int CandidateCount => selector.CandidateCount;
        public RoadSnapResolver(Camera camera, WorldFrame frame) { this.camera = camera; this.frame = frame; }
        public void Reset() { selector.Reset(); cycled = false; }
        public PlacementSnap? Resolve(MapDocument document, RoadSpatialIndex roads, Func<EntityId, AlignmentTable> getAxis,
            WorldPoint raw, WorldPoint freePoint, Vector2 screen, IReadOnlyList<WorldPoint> stroke, WorldPoint? start,
            PlacementConstraints constraints, bool roadSnap, bool lanePorts, bool grid, bool cycle, bool filterHeight, double activeHeight, double heightTolerance, double radius = 12,Func<SnapKey,bool> accept=null,bool interiorAxisOnly=false)
        {
            candidates.Clear();
            if(!ReferenceEquals(jointSource,document))
            {
                joints.Clear();var owned=document.Entities.Values.OfType<Junction>().SelectMany(j=>j.OwnedRoads).ToHashSet();
                foreach(var link in document.Entities.Values.OfType<LaneConnection>())
                {
                    if(owned.Contains(link.From.RoadId)||owned.Contains(link.To.RoadId))continue;
                    var a=getAxis(link.From.RoadId);var b=getAxis(link.To.RoadId);if(a==null||b==null)continue;
                    int ai=link.From.End==RoadEnd.Start?0:a.Alignment.Segments.Count,bi=link.To.End==RoadEnd.Start?0:b.Alignment.Segments.Count;
                    if(Vector3d.Between(a.PointAt(ai),b.PointAt(bi)).Length<=0.005){joints.Add((link.From.RoadId,ai));joints.Add((link.To.RoadId,bi));}
                }
                jointSource=document;
            }
            if (previousPorts != lanePorts || (cycled && (screen - cyclePosition).magnitude > radius * 1.45)) Reset();
            previousPorts = lanePorts;
            if (cycle) { cyclePosition = screen; cycled = true; }
            if (roadSnap)
            {
                roads.Synchronize(document);
                double metres = radius * 1.45 * 2 * camera.orthographicSize / Math.Max(1, camera.pixelHeight);
                double pitch = Math.Max(0.15, Math.Abs(camera.transform.forward.y));
                var bounds = new Bounds3(new WorldPoint(raw.X - metres / pitch, filterHeight ? activeHeight - heightTolerance : -1e12, raw.Z - metres / pitch),
                    new WorldPoint(raw.X + metres / pitch, filterHeight ? activeHeight + heightTolerance : 1e12, raw.Z + metres / pitch));
                if (!filterHeight)
                {
                    // Include raised endpoints that project away from the active horizontal plane.
                    Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), max = -min;
                    for (int i = 0; i < 8; i++)
                    {
                        var p = camera.ViewportToWorldPoint(new Vector3(i & 1, (i >> 1) & 1, (i & 4) == 0 ? camera.nearClipPlane : camera.farClipPlane));
                        min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                    }
                    bounds = new Bounds3(frame.ToDocument(min), frame.ToDocument(max));
                }
                roads.Index.Query(bounds, nearby);
                foreach (var id in nearby)
                {
                    var road = (Road)document.Entities[id]; var axis = getAxis(id); if (axis == null) continue;
                    for (int i = 0; i <= road.Alignment.Segments.Count; i++)
                    {
                        var point = axis.PointAt(i); var tangent = axis.AxisDerivative(i).Normalized;
                        if(joints.Contains((id,i)))Add(new SnapKey(SnapKind.RoadJoint,id,index:i),point,point,tangent,i);
                        Add(new SnapKey(SnapKind.RoadEnd, id, index: i), point, point, tangent, i);
                        if (!lanePorts || (i != 0 && i != road.Alignment.Segments.Count)) continue;
                        var section=RoadCrossSection.At(road,axis.StationAtParameter(i),axis.Length);
                        var right = new Vector3d(tangent.Z, 0, -tangent.X).Normalized;
                        for(int laneIndex=0;laneIndex<road.Lanes.Count;laneIndex++)
                        {
                            var lane=road.Lanes[laneIndex]; if(!lane.IsTrafficLane || section.Widths[laneIndex]<0.05)continue;
                            var port = (right * section.Centre(laneIndex)).AddTo(point);
                            Add(new SnapKey(SnapKind.LanePort, id, lane.Id, i), port, point, tangent, i);
                        }
                    }
                    double parameter = axis.NearestParameter(raw);
                    if (Math.Abs(parameter - Math.Round(parameter)) < 0.001) parameter = Math.Round(parameter);
                    var onAxis = axis.PointAt(parameter);
                    Add(new SnapKey(SnapKind.Axis, id), onAxis, onAxis, axis.AxisDerivative(parameter).Normalized, parameter);
                }
                for (int i = 0; i < stroke.Count; i++) Add(new SnapKey(SnapKind.StrokePoint, index: i), stroke[i], stroke[i], default, 0);
            }
            if (grid) candidates.Add(new PlacementSnap(new SnapKey(SnapKind.Grid), freePoint, freePoint, default, 0, 0));
            return selector.Choose(candidates, radius, cycle);
            void Add(SnapKey key, WorldPoint point, WorldPoint axisPoint, Vector3d tangent, double parameter)
            {
                if(!key.Road.IsEmpty&&JunctionRules.IsInner(document,key.Road,parameter))return;
                if(interiorAxisOnly&&key.Kind==SnapKind.Axis&&(parameter<0.001||parameter>getAxis(key.Road).Alignment.Segments.Count-0.001))return;
                if(accept!=null&&!accept(key))return;
                if (filterHeight && Math.Abs(point.Y - activeHeight) > heightTolerance) return;
                if (key.Kind != SnapKind.LanePort && start.HasValue && !constraints.Allows(start.Value, point)) return;
                var projected = camera.WorldToScreenPoint(frame.ToLocal(point)); if (projected.z <= 0) return;
                double distance = ((Vector2)projected - screen).magnitude;
                if (distance > radius * 1.45) return;
                candidates.Add(new PlacementSnap(key, point, axisPoint, tangent, parameter, distance));
            }
        }
    }
}
