using System;

namespace TrafficSim.Core
{
    /// <summary>Inclusive horizontal bounds in document metres, independent of the render origin.</summary>
    public sealed class MapArea
    {
        public double MinX { get; }
        public double MinZ { get; }
        public double MaxX { get; }
        public double MaxZ { get; }
        public double Width => MaxX - MinX;
        public double Length => MaxZ - MinZ;
        public WorldPoint Centre => new WorldPoint(MinX + Width * 0.5, 0, MinZ + Length * 0.5);
        public MapArea(double minX, double minZ, double maxX, double maxZ)
        {
            MinX = Measurements.Finite(minX, nameof(minX)); MinZ = Measurements.Finite(minZ, nameof(minZ));
            MaxX = Measurements.Finite(maxX, nameof(maxX)); MaxZ = Measurements.Finite(maxZ, nameof(maxZ));
            Measurements.Positive(Width, nameof(Width)); Measurements.Positive(Length, nameof(Length));
        }
        public static MapArea Default => new MapArea(-1024, -1024, 1024, 1024);
        public bool Contains(WorldPoint point) => point.X >= MinX && point.X <= MaxX && point.Z >= MinZ && point.Z <= MaxZ;
        public WorldPoint Clamp(WorldPoint point) => new WorldPoint(Math.Max(MinX, Math.Min(MaxX, point.X)), point.Y, Math.Max(MinZ, Math.Min(MaxZ, point.Z)));
    }
}
