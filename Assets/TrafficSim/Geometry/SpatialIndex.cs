using System;
using System.Collections.Generic;
using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public readonly struct Bounds3
    {
        public WorldPoint Min { get; }
        public WorldPoint Max { get; }
        public Bounds3(WorldPoint min, WorldPoint max)
        {
            if (min.X > max.X || min.Y > max.Y || min.Z > max.Z) throw new ArgumentException("Inverted bounds.");
            Min = min; Max = max;
        }
        public bool Intersects(Bounds3 other) => Min.X <= other.Max.X && Max.X >= other.Min.X && Min.Y <= other.Max.Y && Max.Y >= other.Min.Y && Min.Z <= other.Max.Z && Max.Z >= other.Min.Z;
        public static Bounds3 Around(WorldPoint point, double radius)
        {
            if (Measurements.Finite(radius, nameof(radius)) < 0) throw new ArgumentOutOfRangeException(nameof(radius));
            return new Bounds3(new WorldPoint(point.X - radius, point.Y - radius, point.Z - radius), new WorldPoint(point.X + radius, point.Y + radius, point.Z + radius));
        }
    }

    /// <summary>Sparse X/Z broad phase with exact 3D bounds filtering. Large entries never allocate millions of buckets.</summary>
    public sealed class SpatialIndex<TKey>
    {
        private readonly double cellSize;
        private const int MaxBuckets = 256;
        private readonly Dictionary<TKey, Bounds3> entries = new Dictionary<TKey, Bounds3>();
        private readonly Dictionary<(long, long), HashSet<TKey>> buckets = new Dictionary<(long, long), HashSet<TKey>>();
        private readonly HashSet<TKey> large = new HashSet<TKey>();
        public int Count => entries.Count;
        public SpatialIndex(double cellSize = 64) => this.cellSize = Measurements.Positive(cellSize, nameof(cellSize));

        public void Upsert(TKey key, Bounds3 bounds)
        {
            Remove(key); entries.Add(key, bounds);
            if (!Cells(bounds, out var cells)) { large.Add(key); return; }
            for (long x = cells.minX; x <= cells.maxX; x++)
                for (long z = cells.minZ; z <= cells.maxZ; z++)
                {
                    if (!buckets.TryGetValue((x, z), out var bucket)) buckets.Add((x, z), bucket = new HashSet<TKey>());
                    bucket.Add(key);
                }
        }
        public bool Remove(TKey key)
        {
            if (!entries.TryGetValue(key, out var bounds)) return false;
            entries.Remove(key);
            if (large.Remove(key)) return true;
            if (!Cells(bounds, out var cells)) return true;
            for (long x = cells.minX; x <= cells.maxX; x++)
                for (long z = cells.minZ; z <= cells.maxZ; z++)
                    if (buckets.TryGetValue((x, z), out var bucket))
                    {
                        bucket.Remove(key);
                        if (bucket.Count == 0) buckets.Remove((x, z));
                    }
            return true;
        }
        public void Query(Bounds3 bounds, ISet<TKey> result)
        {
            result.Clear();
            if (!Cells(bounds, out var cells))
            {
                foreach (var pair in entries) if (pair.Value.Intersects(bounds)) result.Add(pair.Key);
                return;
            }
            for (long x = cells.minX; x <= cells.maxX; x++)
                for (long z = cells.minZ; z <= cells.maxZ; z++)
                    if (buckets.TryGetValue((x, z), out var bucket))
                        foreach (var key in bucket) if (entries[key].Intersects(bounds)) result.Add(key);
            foreach (var key in large) if (entries[key].Intersects(bounds)) result.Add(key);
        }
        private bool Cells(Bounds3 bounds, out (long minX, long maxX, long minZ, long maxZ) cells)
        {
            cells = default;
            double minX = Math.Floor(bounds.Min.X / cellSize), maxX = Math.Floor(bounds.Max.X / cellSize);
            double minZ = Math.Floor(bounds.Min.Z / cellSize), maxZ = Math.Floor(bounds.Max.Z / cellSize);
            if (minX < -9e18 || maxX > 9e18 || minZ < -9e18 || maxZ > 9e18 || (maxX - minX + 1) * (maxZ - minZ + 1) > MaxBuckets) return false;
            cells = ((long)minX, (long)maxX, (long)minZ, (long)maxZ);
            return true;
        }
    }

    public interface IHeightField
    {
        double HeightAt(double xMetres, double zMetres);
    }
    public sealed class FlatHeightField : IHeightField
    {
        public double HeightAt(double xMetres, double zMetres) => 0;
    }
}
