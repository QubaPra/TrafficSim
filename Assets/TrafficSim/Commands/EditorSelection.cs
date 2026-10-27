using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Network;

namespace TrafficSim.Commands
{
    /// <summary>Session selection is undoable, but is not serialized into the authoring document.</summary>
    public sealed class EditorSelection
    {
        public static EditorSelection Empty { get; } = new EditorSelection(Array.Empty<EntityId>());
        public IReadOnlyList<EntityId> Roads { get; }
        public EntityId? Active { get; }
        public WorldPoint? Point { get; }
        public EditorSelection(IEnumerable<EntityId> roads, EntityId? active = null, WorldPoint? point = null)
        {
            var ids=roads.Distinct().OrderBy(id=>id).ToArray();
            Roads=Array.AsReadOnly(ids); Active=active.HasValue && ids.Contains(active.Value)?active:ids.Length>0?(EntityId?)ids[0]:null; Point=point;
        }
        public EditorSelection Filter(MapDocument map)=>new EditorSelection(Roads.Where(id=>map.Entities.TryGetValue(id,out var entity) && (entity is Road||entity is TJunction)),Active,Point);
        public bool SameTargets(EditorSelection other)=>Active==other.Active && Roads.SequenceEqual(other.Roads);
    }
}
