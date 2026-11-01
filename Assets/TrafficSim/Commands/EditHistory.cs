using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Network;

namespace TrafficSim.Commands
{
    public enum EditKind { Create, Update, Delete }

    /// <summary>Declarative operations cannot mutate the live document or perform external side effects.</summary>
    public sealed class EntityEdit
    {
        public EditKind Kind { get; }
        public EntityId Id { get; }
        public MapEntity Entity { get; }
        private EntityEdit(EditKind kind, EntityId id, MapEntity entity) { Kind = kind; Id = id; Entity = entity; }
        public static EntityEdit Create(MapEntity entity) => new EntityEdit(EditKind.Create, (entity ?? throw new ArgumentNullException(nameof(entity))).Id, entity);
        public static EntityEdit Update(MapEntity entity) => new EntityEdit(EditKind.Update, (entity ?? throw new ArgumentNullException(nameof(entity))).Id, entity);
        public static EntityEdit Delete(EntityId id) => new EntityEdit(EditKind.Delete, id, null);
    }

    public sealed class ChangeSet
    {
        public string Description { get; }
        public long Revision { get; }
        public IReadOnlyList<EntityId> Created { get; }
        public IReadOnlyList<EntityId> Updated { get; }
        public IReadOnlyList<EntityId> Deleted { get; }
        public bool AreaChanged { get; }
        internal ChangeSet(string description, MapDocument before, MapDocument after)
        {
            Description = description; Revision = after.Revision;
            AreaChanged = before.Area.MinX != after.Area.MinX || before.Area.MinZ != after.Area.MinZ || before.Area.MaxX != after.Area.MaxX || before.Area.MaxZ != after.Area.MaxZ;
            Created = Array.AsReadOnly(after.Entities.Keys.Except(before.Entities.Keys).OrderBy(id => id).ToArray());
            Deleted = Array.AsReadOnly(before.Entities.Keys.Except(after.Entities.Keys).OrderBy(id => id).ToArray());
            Updated = Array.AsReadOnly(after.Entities.Keys.Where(id => before.Entities.TryGetValue(id, out var old) && !ReferenceEquals(old, after.Entities[id])).OrderBy(id => id).ToArray());
        }
    }

    public sealed class EditHistory
    {
        private sealed class Entry
        {
            public readonly string Description;
            public readonly MapDocument Before, After;
            public readonly EditorSelection SelectionBefore;
            public EditorSelection SelectionAfter;
            public Entry(string description, MapDocument before, MapDocument after, EditorSelection selectionBefore, EditorSelection selectionAfter)
            { Description=description; Before=before; After=after; SelectionBefore=selectionBefore; SelectionAfter=selectionAfter; }
        }
        private readonly List<Entry> undo = new List<Entry>();
        private readonly Stack<Entry> redo = new Stack<Entry>();
        private readonly int capacity;
        public MapDocument Document { get; private set; }
        public EditorSelection Selection { get; private set; } = EditorSelection.Empty;
        public void Select(IEnumerable<EntityId> roads,EntityId? active=null,WorldPoint? point=null,bool record=true)
        {
            var next=new EditorSelection(roads,active,point).Filter(Document);
            bool same=Selection.SameTargets(next);
            if(record && !same)
            {
                undo.Add(new Entry("Zmień zaznaczenie",Document,Document,Selection,next));
                if(undo.Count>capacity)undo.RemoveAt(0);redo.Clear();
            }
            else if(!record && undo.Count>0 && ReferenceEquals(undo[undo.Count-1].After,Document))undo[undo.Count-1].SelectionAfter=next;
            Selection=next;
        }
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public EditHistory(MapDocument document, int capacity = 128)
        {
            Document = document ?? throw new ArgumentNullException(nameof(document));
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            this.capacity = capacity;
        }

        /// <summary>Validate only the final candidate: dependent creates/deletes can share one transaction.</summary>
        public ChangeSet Execute(string description, IEnumerable<EntityEdit> edits, long expectedRevision)
        {
            if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("Describe the edit.", nameof(description));
            if (expectedRevision != Document.Revision) throw new InvalidOperationException("The edit targets a stale document revision.");
            var candidate = Document.Entities.ToDictionary(pair => pair.Key, pair => pair.Value);
            int count = 0;
            foreach (var edit in edits ?? throw new ArgumentNullException(nameof(edits)))
            {
                if (edit == null) throw new ArgumentException("Null edit.");
                bool exists = candidate.TryGetValue(edit.Id, out var old);
                switch (edit.Kind)
                {
                    case EditKind.Create:
                        if (exists) throw new InvalidOperationException("Entity already exists: " + edit.Id);
                        candidate.Add(edit.Id, edit.Entity); break;
                    case EditKind.Update:
                        if (!exists || old.GetType() != edit.Entity.GetType()) throw new InvalidOperationException("Update requires an existing entity of the same kind.");
                        candidate[edit.Id] = edit.Entity; break;
                    case EditKind.Delete:
                        if (!candidate.Remove(edit.Id)) throw new InvalidOperationException("Entity does not exist: " + edit.Id);
                        break;
                    default: throw new ArgumentOutOfRangeException();
                }
                count++;
            }
            if (count == 0) throw new ArgumentException("An empty transaction has no effect.");
            var before = Document;
            var after = before.WithEntities(candidate.Values, checked(before.Revision + 1));
            // Remove a cap only when this edit has connected its last available lane.
            var completed=after.Entities.Values.OfType<TrafficBoundary>().Where(boundary=>
            {
                if(!before.Entities.TryGetValue(boundary.Id,out var old)||old is not TrafficBoundary previous)return false;
                var was=TrafficBoundaries.Describe(before,previous);var now=TrafficBoundaries.Describe(after,boundary);
                return was.Sources.Count+was.Destinations.Count>0&&now.Sources.Count+now.Destinations.Count==0;
            }).Select(b=>b.Id).ToHashSet();
            if(completed.Count>0)after=after.WithEntities(after.Entities.Values.Where(e=>!completed.Contains(e.Id)),after.Revision);
            return Publish(description, before, after);
        }

        public ChangeSet ResizeMap(MapArea area, long expectedRevision)
        {
            if (expectedRevision != Document.Revision) throw new InvalidOperationException("The edit targets a stale document revision.");
            return Publish("Resize map", Document, Document.WithArea(area, checked(Document.Revision + 1)));
        }

        private ChangeSet Publish(string description, MapDocument before, MapDocument after)
        {
            var changes = new ChangeSet(description, before, after);
            var nextSelection=Selection.Filter(after);
            undo.Add(new Entry(description, before, after,Selection,nextSelection));
            if (undo.Count > capacity) undo.RemoveAt(0);
            redo.Clear();
            Document = after;
            Selection=nextSelection;
            return changes;
        }

        public ChangeSet Undo()
        {
            if (!CanUndo) throw new InvalidOperationException("Nothing to undo.");
            var entry = undo[undo.Count - 1];
            var target = ReferenceEquals(entry.Before,entry.After)?Document:entry.Before.WithEntities(entry.Before.Entities.Values, checked(Document.Revision + 1));
            var changes = new ChangeSet("Undo: " + entry.Description, Document, target);
            undo.RemoveAt(undo.Count - 1); redo.Push(entry); Document = target;
            Selection=entry.SelectionBefore.Filter(target);
            return changes;
        }
        public ChangeSet Redo()
        {
            if (!CanRedo) throw new InvalidOperationException("Nothing to redo.");
            var entry = redo.Peek();
            var target = ReferenceEquals(entry.Before,entry.After)?Document:entry.After.WithEntities(entry.After.Entities.Values, checked(Document.Revision + 1));
            var changes = new ChangeSet("Redo: " + entry.Description, Document, target);
            redo.Pop(); undo.Add(entry); Document = target;
            Selection=entry.SelectionAfter.Filter(target);
            return changes;
        }
    }
}
