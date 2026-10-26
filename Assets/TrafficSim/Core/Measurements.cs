using System;

namespace TrafficSim.Core
{
    public static class Measurements
    {
        public static double Finite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "A finite value is required.");
            return value;
        }
        public static double Positive(double value, string name)
        {
            if (Finite(value, name) <= 0) throw new ArgumentOutOfRangeException(name);
            return value;
        }
        public static double ToMetresPerSecond(double kilometresPerHour) => Finite(kilometresPerHour, nameof(kilometresPerHour)) / 3.6;
        public static double ToKilometresPerHour(double metresPerSecond) => Finite(metresPerSecond, nameof(metresPerSecond)) * 3.6;
    }

    /// <summary>X/Z horizontal, Y elevation. Values in metres in the document's local frame.</summary>
    public readonly struct WorldPoint : IEquatable<WorldPoint>
    {
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public WorldPoint(double x, double y, double z)
        {
            X = Measurements.Finite(x, nameof(x));
            Y = Measurements.Finite(y, nameof(y));
            Z = Measurements.Finite(z, nameof(z));
        }
        public bool Equals(WorldPoint other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
        public override bool Equals(object obj) => obj is WorldPoint other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
    }

    public enum DataStatus { Unknown, Manual, Imported, Inferred, Default }

    /// <summary>Unknown is null, never a fabricated zero; provenance belongs to this property.</summary>
    public sealed class MeasuredValue
    {
        public double? Value { get; }
        public DataStatus Status { get; }
        public string Source { get; }
        public MeasuredValue(double? value, DataStatus status, string source = null)
        {
            if (!Enum.IsDefined(typeof(DataStatus), status)) throw new ArgumentOutOfRangeException(nameof(status));
            if ((status == DataStatus.Unknown) != !value.HasValue)
                throw new ArgumentException("Only unknown values may be absent.");
            if (value.HasValue) Measurements.Finite(value.Value, nameof(value));
            Value = value;
            Status = status;
            Source = source;
        }
    }
}
