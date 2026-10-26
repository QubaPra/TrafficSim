using System;

namespace TrafficSim.Core
{
    /// <summary>Persistent identity, unrelated to array indices or Unity instance IDs.</summary>
    public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
    {
        private readonly Guid value;
        public bool IsEmpty => value == Guid.Empty;
        public EntityId(Guid value)
        {
            if (value == Guid.Empty) throw new ArgumentException("An identity cannot be empty.", nameof(value));
            this.value = value;
        }
        public static EntityId New() => new EntityId(Guid.NewGuid());
        public static EntityId Parse(string text) => new EntityId(Guid.ParseExact(text, "D"));
        public int CompareTo(EntityId other) => value.CompareTo(other.value);
        public bool Equals(EntityId other) => value.Equals(other.value);
        public override bool Equals(object obj) => obj is EntityId other && Equals(other);
        public override int GetHashCode() => value.GetHashCode();
        public override string ToString() => value.ToString("D");
        public static bool operator ==(EntityId left, EntityId right) => left.Equals(right);
        public static bool operator !=(EntityId left, EntityId right) => !left.Equals(right);
    }
}
