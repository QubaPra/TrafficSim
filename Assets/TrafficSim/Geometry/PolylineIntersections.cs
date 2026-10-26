using System;
using System.Collections.Generic;
using System.Threading;
using TrafficSim.Core;

namespace TrafficSim.Geometry
{
    public static class PolylineIntersections
    {
        public static bool HasSelfIntersection(IReadOnlyList<WorldPoint> points, bool closed, double heightTolerance = 0.1, CancellationToken cancellation = default)
        {
            var index = new SpatialIndex<int>(32); var candidates = new HashSet<int>();
            for (int i = 1; i < points.Count; i++)
            {
                cancellation.ThrowIfCancellationRequested();
                var a = points[i - 1]; var b = points[i];
                var bounds = new Bounds3(new WorldPoint(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y) - heightTolerance, Math.Min(a.Z, b.Z)),
                    new WorldPoint(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y) + heightTolerance, Math.Max(a.Z, b.Z)));
                index.Query(bounds, candidates);
                foreach (int j in candidates)
                {
                    if (j == i - 1 || (closed && i == points.Count - 1 && j == 1)) continue;
                    if (Crosses(a, b, points[j - 1], points[j], heightTolerance)) return true;
                }
                index.Upsert(i, bounds);
            }
            return false;
        }
        private static bool Crosses(WorldPoint a, WorldPoint b, WorldPoint c, WorldPoint d, double heightTolerance)
        {
            double rx = b.X - a.X, rz = b.Z - a.Z, sx = d.X - c.X, sz = d.Z - c.Z;
            double denominator = rx * sz - rz * sx;
            if (Math.Abs(denominator) < 1e-12)
            {
                if (Math.Abs((c.X - a.X) * rz - (c.Z - a.Z) * rx) > 1e-8) return false;
                double length2 = rx * rx + rz * rz;
                if (length2 < 1e-16) return false;
                double t0 = ((c.X - a.X) * rx + (c.Z - a.Z) * rz) / length2, t1 = ((d.X - a.X) * rx + (d.Z - a.Z) * rz) / length2;
                double t = Math.Max(0, Math.Min(t0, t1));
                if (t > Math.Min(1, Math.Max(t0, t1)) + 1e-9) return false;
                var p = CurveMath.Lerp(a, b, t);
                double otherLength2 = sx * sx + sz * sz;
                double u = otherLength2 < 1e-16 ? 0 : ((p.X - c.X) * sx + (p.Z - c.Z) * sz) / otherLength2;
                return Math.Abs(p.Y - CurveMath.Lerp(c, d, Math.Max(0, Math.Min(1, u))).Y) <= heightTolerance;
            }
            double crossX = c.X - a.X, crossZ = c.Z - a.Z;
            double tHit = (crossX * sz - crossZ * sx) / denominator, uHit = (crossX * rz - crossZ * rx) / denominator;
            return tHit >= -1e-9 && tHit <= 1 + 1e-9 && uHit >= -1e-9 && uHit <= 1 + 1e-9 && Math.Abs(CurveMath.Lerp(a, b, tHit).Y - CurveMath.Lerp(c, d, uHit).Y) <= heightTolerance;
        }
    }
}
