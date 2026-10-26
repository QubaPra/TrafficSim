using System;
using TrafficSim.Core;
using UnityEngine;

namespace TrafficSim.UnityAdapters
{
    /// <summary>Converts document doubles to small rendering floats. Never transforms the document itself.</summary>
    public sealed class WorldFrame
    {
        public WorldPoint Origin { get; private set; }
        public event Action OriginChanged;
        public Vector3 ToLocal(WorldPoint point) => new Vector3((float)(point.X - Origin.X), (float)(point.Y - Origin.Y), (float)(point.Z - Origin.Z));
        public WorldPoint ToDocument(Vector3 point) => new WorldPoint(Origin.X + point.x, Origin.Y + point.y, Origin.Z + point.z);
        public bool RebaseNear(WorldPoint focus, double threshold = 4096, double quantum = 512)
        {
            Measurements.Positive(threshold, nameof(threshold)); Measurements.Positive(quantum, nameof(quantum));
            if (Math.Abs(focus.X - Origin.X) < threshold && Math.Abs(focus.Y - Origin.Y) < threshold && Math.Abs(focus.Z - Origin.Z) < threshold) return false;
            SetOrigin(new WorldPoint(Math.Floor(focus.X / quantum) * quantum, Math.Floor(focus.Y / quantum) * quantum, Math.Floor(focus.Z / quantum) * quantum));
            return true;
        }
        public void SetOrigin(WorldPoint origin)
        {
            if (Origin.Equals(origin)) return;
            Origin = origin;
            OriginChanged?.Invoke();
        }
    }
}
