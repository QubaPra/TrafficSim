using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;

namespace TrafficSim.Network
{
    public enum LaneKind { Driving, Turn, Merge, Exit, Bus, Shoulder, Median, Sidewalk, Cycleway, SharedPath, EmergencyLane }
    [Flags] public enum VehicleAccess { None = 0, Cars = 1, Heavy = 2, Buses = 4, Emergency = 8, Bicycles = 16, All = 31 }
    [Flags] public enum LaneTurns { None = 0, Straight = 1, Left = 2, Right = 4, UTurn = 8 }
    public enum BoundaryMarking { None, Dashed, Solid, DoubleSolid }
    public enum WidthCoordinate { RoadFraction, ReferenceMetres, RoadEndMetres }
    public enum CrossSectionAnchor { Centre, LeftEdge, RightEdge }
    public enum LaneRelationKind { Merge, Split, LaneChange }

    public readonly struct LaneWidthKey
    {
        public double Position { get; }
        public double Width { get; }
        public LaneWidthKey(double position, double width)
        {
            if (Measurements.Finite(position, nameof(position)) < 0 || Measurements.Finite(width, nameof(width)) < 0) throw new ArgumentOutOfRangeException();
            Position = position; Width = width;
        }
    }
    public sealed class LaneWidthProfile
    {
        public WidthCoordinate Coordinate { get; }
        public IReadOnlyList<LaneWidthKey> Keys { get; }
        public LaneWidthProfile(IEnumerable<LaneWidthKey> keys, WidthCoordinate coordinate = WidthCoordinate.RoadFraction)
        {
            if (!Enum.IsDefined(typeof(WidthCoordinate), coordinate)) throw new ArgumentOutOfRangeException(nameof(coordinate));
            var copy = (keys ?? throw new ArgumentNullException(nameof(keys))).ToArray();
            if (copy.Length == 0 || copy[0].Position != 0 || copy.Length > 256) throw new ArgumentException("Profil szerokości wymaga początku 0 i maksymalnie 256 kluczy.");
            for (int i = 1; i < copy.Length; i++) if (copy[i].Position <= copy[i - 1].Position) throw new ArgumentException("Pozycje profilu szerokości muszą rosnąć.");
            if (coordinate == WidthCoordinate.RoadFraction && copy.Any(k => k.Position > 1)) throw new ArgumentException("Ułamek długości drogi musi mieścić się w 0–1.");
            Coordinate = coordinate; Keys = Array.AsReadOnly(copy);
        }
        public double At(double station, double length)
        {
            double p = Coordinate == WidthCoordinate.RoadFraction ? station / Measurements.Positive(length, nameof(length)) : Coordinate == WidthCoordinate.RoadEndMetres ? length-station : station;
            if (p <= 0) return Keys[0].Width;
            for (int i = 1; i < Keys.Count; i++)
                if (p <= Keys[i].Position) return Keys[i - 1].Width + (Keys[i].Width - Keys[i - 1].Width) * ((p - Keys[i - 1].Position) / (Keys[i].Position - Keys[i - 1].Position));
            return Keys[Keys.Count - 1].Width;
        }
        public LaneWidthProfile Scale(double factor) => new LaneWidthProfile(Keys.Select(k => new LaneWidthKey(k.Position, k.Width * factor)), Coordinate);
        public IEnumerable<double> Stations(double length) => Keys.Select(k => Coordinate == WidthCoordinate.RoadFraction ? k.Position * length : Coordinate == WidthCoordinate.RoadEndMetres ? length-k.Position : k.Position);
    }
    public sealed class LaneRelation
    {
        public EntityId Id { get; }
        public EntityId From { get; }
        public EntityId To { get; }
        public LaneRelationKind Kind { get; }
        public double Start { get; }
        public double End { get; }
        public LaneRelation(EntityId id, EntityId from, EntityId to, LaneRelationKind kind, double start, double end)
        {
            if (id.IsEmpty || from.IsEmpty || to.IsEmpty || from == to) throw new ArgumentException("Niepoprawne identyfikatory relacji pasów.");
            if (!Enum.IsDefined(typeof(LaneRelationKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind));
            if (Measurements.Finite(start, nameof(start)) < 0 || Measurements.Finite(end, nameof(end)) > 1 || end - start < 0.001) throw new ArgumentException("Relacja wymaga niezerowego przedziału w 0–1 długości drogi.");
            Id = id; From = from; To = to; Kind = kind; Start = start; End = end;
        }
    }
    public sealed class CrossSectionSample
    {
        public double[] Widths { get; }
        public double[] Boundaries { get; }
        public double Width => Boundaries[Boundaries.Length - 1] - Boundaries[0];
        internal CrossSectionSample(double[] widths, double[] boundaries) { Widths = widths; Boundaries = boundaries; }
        public double Centre(int lane) => (Boundaries[lane] + Boundaries[lane + 1]) * 0.5;
    }
    public static class RoadCrossSection
    {
        public static CrossSectionSample At(Road road, double station, double length)
        {
            var widths = road.Lanes.Select(l => l.WidthAt(station, length)).ToArray();
            double total = widths.Sum();
            double left = road.Anchor == CrossSectionAnchor.LeftEdge ? road.LateralOffset : road.Anchor == CrossSectionAnchor.RightEdge ? road.LateralOffset - total : road.LateralOffset - total / 2;
            var boundaries = new double[widths.Length + 1]; boundaries[0] = left;
            for (int i = 0; i < widths.Length; i++) boundaries[i + 1] = boundaries[i] + widths[i];
            return new CrossSectionSample(widths, boundaries);
        }
        public static IEnumerable<double> Breakpoints(Road road, double length) => road.Lanes.Where(l => l.WidthProfile != null).SelectMany(l => l.WidthProfile.Stations(length)).Where(s => s > 0 && s < length).Distinct().OrderBy(s => s);
        public static void ValidateRelations(Road road, double length)
        {
            var motors=road.Lanes.Select((l,i)=>(lane:l,index:i)).Where(p=>p.lane.IsMotorLane).ToArray();
            if(motors.Length>1 && road.Lanes.Skip(motors.First().index+1).Take(motors.Last().index-motors.First().index-1).Any(l=>l.IsRoadside))
                throw new ArgumentException("Chodnik, droga rowerowa i pobocze muszą znajdować się po zewnętrznej stronie jezdni.");
            foreach (var relation in road.LaneRelations)
            {
                var from = road.Lanes.FirstOrDefault(l => l.Id == relation.From); var to = road.Lanes.FirstOrDefault(l => l.Id == relation.To);
                if (from == null || to == null || !from.IsTrafficLane || !to.IsTrafficLane || from.Direction != to.Direction) throw new ArgumentException("Relacja pasów musi łączyć istniejące pasy ruchu o zgodnym kierunku.");
                if((from.Access & to.Access)==VehicleAccess.None) throw new ArgumentException("Pasy relacji nie mają wspólnej klasy pojazdów.");
                if (relation.Kind == LaneRelationKind.LaneChange && (from.WidthAt(relation.Start * length, length) < 0.1 || from.WidthAt(relation.End * length, length) < 0.1 || to.WidthAt(relation.Start * length, length) < 0.1 || to.WidthAt(relation.End * length, length) < 0.1))
                    throw new ArgumentException("Zmiana pasa wymaga dwóch czynnych pasów w całym przedziale.");
                if(relation.Kind==LaneRelationKind.LaneChange)
                {
                    int boundary=Math.Min(road.Lanes.ToList().IndexOf(from),road.Lanes.ToList().IndexOf(to));
                    if(road.Lanes[boundary].RightMarking!=BoundaryMarking.Dashed)throw new ArgumentException("Zmiana pasa wymaga przerywanej linii między pasami.");
                    foreach(var lane in new[]{from,to})
                        if((lane.WidthProfile?.Stations(length)??Array.Empty<double>()).Where(s=>s>relation.Start*length && s<relation.End*length).Any(s=>lane.WidthAt(s,length)<0.1))throw new ArgumentException("Zmiana pasa przechodzi przez nieczynny fragment pasa.");
                }
                if (Math.Abs(road.Lanes.ToList().IndexOf(from)-road.Lanes.ToList().IndexOf(to))!=1 || from.Carriageway!=to.Carriageway) throw new ArgumentException("Relacja musi łączyć sąsiednie pasy tej samej jezdni.");
                if (relation.Kind == LaneRelationKind.Merge && (from.WidthAt(relation.End*length,length)>0.05 || to.WidthAt(relation.End*length,length)<0.1)) throw new ArgumentException("Scalenie musi prowadzić z kończącego się pasa do czynnego pasa.");
                if (relation.Kind == LaneRelationKind.Split && (to.WidthAt(relation.Start*length,length)>0.05 || to.WidthAt(relation.End*length,length)<0.1)) throw new ArgumentException("Rozdzielenie wymaga odcinka narastania nowego pasa.");
            }
            foreach (var lane in road.Lanes.Where(l => l.IsTrafficLane))
            {
                if(new[]{0.0,length}.Concat(lane.WidthProfile?.Stations(length).Where(s=>s>0&&s<length)??Array.Empty<double>()).All(s=>lane.WidthAt(s,length)<1e-6))continue;
                if (lane.WidthAt(0, length) < 0.01 && !road.LaneRelations.Any(r => r.Kind == LaneRelationKind.Split && r.To == lane.Id)) throw new ArgumentException("Pojawiający się pas wymaga relacji rozdzielenia.");
                if (lane.WidthAt(length, length) < 0.01 && !road.LaneRelations.Any(r => r.Kind == LaneRelationKind.Merge && r.From == lane.Id)) throw new ArgumentException("Kończący się pas wymaga relacji scalenia.");
            }
        }
    }
}
