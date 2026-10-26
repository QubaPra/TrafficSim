using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public readonly struct ElevationKey
    {
        public double Station { get; }
        public double Height { get; }
        public ElevationKey(double station, double height)
        {
            if (Measurements.Finite(station, nameof(station)) < 0) throw new ArgumentOutOfRangeException(nameof(station));
            Station = station; Height = Measurements.Finite(height, nameof(height));
        }
    }
    /// <summary>Height in metres at horizontal reference distance s. End values continue beyond the key range.</summary>
    public sealed class ElevationProfile
    {
        public IReadOnlyList<ElevationKey> Keys { get; }
        public ElevationProfile(IEnumerable<ElevationKey> keys)
        {
            var copy = (keys ?? throw new ArgumentNullException(nameof(keys))).ToArray();
            if (copy.Length == 0 || copy[0].Station != 0) throw new ArgumentException("Elevation must start at station zero.");
            for (int i = 1; i < copy.Length; i++) if (copy[i].Station <= copy[i - 1].Station) throw new ArgumentException("Elevation stations must strictly increase.");
            Keys = Array.AsReadOnly(copy);
        }
        public static ElevationProfile Constant(double height) => new ElevationProfile(new[] { new ElevationKey(0, height) });
        public double HeightAt(double s)
        {
            int i = Interval(s);
            if (i < 0) return Keys[0].Height;
            if (i >= Keys.Count - 1) return Keys[Keys.Count - 1].Height;
            var a = Keys[i]; var b = Keys[i + 1];
            return a.Height + (b.Height - a.Height) * ((s - a.Station) / (b.Station - a.Station));
        }
        public double SlopeAt(double s)
        {
            int i = Interval(s);
            return i < 0 || i >= Keys.Count - 1 ? 0 : (Keys[i + 1].Height - Keys[i].Height) / (Keys[i + 1].Station - Keys[i].Station);
        }
        private int Interval(double s)
        {
            Measurements.Finite(s, nameof(s));
            if (s < 0) return -1;
            int lo = 0, hi = Keys.Count;
            while (lo + 1 < hi) { int mid = (lo + hi) / 2; if (Keys[mid].Station <= s) lo = mid; else hi = mid; }
            return lo;
        }
    }
}
