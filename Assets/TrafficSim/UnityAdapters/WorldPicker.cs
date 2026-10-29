using System;
using System.Collections.Generic;
using TrafficSim.Core;
using TrafficSim.Geometry;
using UnityEngine;
using EntityId = TrafficSim.Core.EntityId;

namespace TrafficSim.UnityAdapters
{
    public enum PickKind { Object, Road, Junction, Lane, Crossing, Handle, Sign, Signal, Boundary }
    public readonly struct PickHit
    {
        public EntityId OwnerId { get; }
        public EntityId? LaneId { get; }
        public PickKind Kind { get; }
        public WorldPoint Point { get; }
        public EntityId TargetId { get; }
        public PickHit(EntityId ownerId, EntityId? laneId, PickKind kind, WorldPoint point, EntityId targetId = default)
        { OwnerId = ownerId; LaneId = laneId; Kind = kind; Point = point; TargetId = targetId; }
    }

    /// <summary>Views register precise ray tests for their actual geometry. Bounds alone never select a road.</summary>
    public sealed class WorldPicker
    {
        private sealed class Target
        {
            public EntityId Owner; public EntityId? Lane; public PickKind Kind;
            public Func<Ray, WorldPoint?> Raycast;
        }
        private readonly SpatialIndex<EntityId> index = new SpatialIndex<EntityId>();
        private readonly Dictionary<EntityId, Target> targets = new Dictionary<EntityId, Target>();
        private readonly HashSet<EntityId> candidates = new HashSet<EntityId>();
        private readonly List<(EntityId id,Target target,WorldPoint point,double distance,double lateral)> precise=new List<(EntityId,Target,WorldPoint,double,double)>();
        public void Register(EntityId targetId, EntityId owner, EntityId? lane, PickKind kind, Bounds3 bounds, Func<Ray, WorldPoint?> preciseRaycast)
        {
            if (targetId.IsEmpty || owner.IsEmpty) throw new ArgumentException("Picking requires valid identities.");
            if (preciseRaycast == null) throw new ArgumentNullException(nameof(preciseRaycast));
            index.Upsert(targetId, bounds);
            targets[targetId] = new Target { Owner = owner, Lane = lane, Kind = kind, Raycast = preciseRaycast };
        }
        public void Remove(EntityId targetId) { index.Remove(targetId); targets.Remove(targetId); }
        public void Clear()
        {
            foreach (var key in targets.Keys) index.Remove(key);
            targets.Clear();
        }
        public bool TryPick(Ray ray, WorldFrame frame, Bounds3 visibleQuery, double activeHeight, double heightTolerance, bool filterHeight, out PickHit hit)
        {
            index.Query(visibleQuery, candidates);
            precise.Clear();double front=double.PositiveInfinity;
            foreach (var id in candidates)
            {
                var target = targets[id]; var point = target.Raycast(ray);
                if (!point.HasValue || (filterHeight && Math.Abs(point.Value.Y - activeHeight) > heightTolerance)) continue;
                Vector3 local = frame.ToLocal(point.Value);
                double distance = Vector3.Dot(local - ray.origin, ray.direction);
                double lateral=(local-ray.GetPoint((float)distance)).sqrMagnitude;
                if(target.Kind==PickKind.Handle&&Math.Abs(ray.direction.y)>1e-6)distance=(local.y-ray.origin.y)/ray.direction.y;
                if (distance < 0) continue;
                precise.Add((id,target,point.Value,distance,lateral));front=Math.Min(front,distance);
            }
            hit = default; bool found = false; double nearest = double.PositiveInfinity; EntityId bestId = default;
            foreach(var candidate in precise)
            {
                // Apply priority only on the nearest deck; hidden lower handles cannot steal a click.
                if((candidate.distance-front)*Math.Abs(ray.direction.y)>0.5)continue;
                var target=candidate.target;double distance=candidate.target.Kind==PickKind.Handle?candidate.lateral:candidate.distance;var id=candidate.id;
                if (found && (target.Kind < hit.Kind || (target.Kind == hit.Kind && (distance > nearest || (distance == nearest && id.CompareTo(bestId) >= 0))))) continue;
                found=true;nearest=distance;bestId=id;
                hit=new PickHit(target.Owner,target.Lane,target.Kind,candidate.point,id);
            }
            return found;
        }
    }
}
