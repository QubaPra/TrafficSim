using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public readonly struct BuildAttachment
    {
        public readonly WorldPoint Point, AnchorPoint;
        public readonly EntityId? RoadId, LaneId;
        public readonly double Parameter;
        public readonly Vector3d? Tangent;
        public BuildAttachment(WorldPoint point, EntityId? roadId, double parameter, Vector3d? tangent = null, EntityId? laneId = null, WorldPoint? anchorPoint = null)
        { Point = point; AnchorPoint = anchorPoint ?? point; RoadId = roadId; LaneId = laneId; Parameter = parameter; Tangent = tangent; }
    }
    public sealed class RoadBuildProposal
    {
        public MapDocument Source { get; }
        public IReadOnlyList<(Road road, RoadGeometry geometry)> Roads { get; }
        public string Error { get; }
        public string Warning { get; }
        public JunctionEditPlan Junctions { get; }
        public bool Valid => Error == null;
        private RoadBuildProposal(MapDocument source, List<(Road, RoadGeometry)> roads, string error, string warning,JunctionEditPlan junctions=null)
        { Source = source; Roads = roads.AsReadOnly(); Error = error; Warning = warning; Junctions=junctions; }
        public static RoadBuildProposal JunctionEdit(MapDocument source,Func<JunctionEditPlan> edit,CancellationToken cancellation)
        {
            try
            {
                cancellation.ThrowIfCancellationRequested();var plan=edit();cancellation.ThrowIfCancellationRequested();
                if(!ReferenceEquals(plan.Source,source))throw new InvalidOperationException("Podgląd dotyczy innej rewizji mapy.");
                RoadClearance.ValidatePlan(plan,cancellation);
                return new RoadBuildProposal(source,new List<(Road,RoadGeometry)>(),null,plan.Summary,plan);
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException)
            {return new RoadBuildProposal(source,new List<(Road,RoadGeometry)>(),e.Message,null);}
        }
        public static RoadBuildProposal Evaluate(MapDocument source, Func<CancellationToken, IEnumerable<Road>> create, CancellationToken cancellation, string warning = null,Func<IEnumerable<Road>> fallback=null,bool automaticJunctions=false)
        {
            var results = new List<(Road road, RoadGeometry geometry)>();
            Road[] proposed=null;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                proposed=create(cancellation).ToArray();
                if(automaticJunctions)
                {
                    var plan=AutomaticJunctions.Propose(source,proposed,cancellation);
                    if(plan!=null){RoadClearance.ValidatePlan(plan,cancellation);return new RoadBuildProposal(source,plan.Upserts.OfType<Road>().Select(r=>(r,RoadGeometry.Build(r,cancellation:cancellation))).ToList(),null,plan.Summary,plan);}
                }
                JunctionRules.ValidateRoadEdits(source,proposed);
                foreach (var road in proposed)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var geometry = RoadGeometry.Build(road, cancellation: cancellation);
                    if (!source.Area.Contains(geometry.Bounds.Min) || !source.Area.Contains(geometry.Bounds.Max)) throw new ArgumentException("Nawierzchnia wychodzi poza granice mapy.");
                    results.Add((road, geometry));
                }
                if (results.Count == 0) throw new ArgumentException("Brak zmian do zatwierdzenia.");
                RoadClearance.ValidateChanges(source,proposed,cancellation:cancellation,prepared:results.ToDictionary(r=>r.Item1.Id,r=>r.Item2));
                return new RoadBuildProposal(source, results, null, warning);
            }
            catch (ArgumentException e)
            {
                results.Clear();
                try
                {
                    foreach(var road in proposed??fallback?.Invoke()??Array.Empty<Road>())
                    {
                        cancellation.ThrowIfCancellationRequested();
                        try{results.Add((road,RoadGeometry.Build(road,cancellation:cancellation,validateGeometry:false)));}catch(ArgumentException){}
                    }
                }
                catch(ArgumentException){}
                return new RoadBuildProposal(source,results,e.Message,warning);
            }
        }
        public static IEnumerable<Road> Stroke(MapDocument document, WorldPoint[] knots, EntityId[] previousIds, EntityId nextId, Lane[] lanes,
            WorldPoint point, bool curve, BuildAttachment? first, BuildAttachment? target, Vector3d? initialTangent, CancellationToken cancellation, RoadProfileDefinition profile = null,RoadPhysicalProfile physical=null)
        {
            var result = new Dictionary<EntityId, Road>(); var a = knots[knots.Length - 1];
            var start = new WorldPoint(a.X, 0, a.Z); var end = new WorldPoint(point.X, 0, point.Z);
            if (!curve)
            {
                var road = RoadAuthoring.Segment(nextId, "Droga", AlignmentSegment.Line(start, end), lanes, a.Y, point.Y, cancellation); result.Add(road.Id, road);
            }
            else
            {
                var previous = previousIds.Select(id => (Road)document.Entities[id]).ToArray();
                bool ownInterior = target?.RoadId != null && previousIds.Contains(target.Value.RoadId.Value) && Math.Abs(target.Value.Parameter - Math.Round(target.Value.Parameter)) > 0.001;
                if (ownInterior)
                {
                    var last = previous[previous.Length - 1];
                    var tangent = CurveMath.Derivative(last.Alignment.Segments[last.Alignment.Segments.Count - 1], 1).Normalized;
                    double arm = Vector3d.Between(start, end).Length / 3;
                    var segment = AlignmentSegment.Bezier(start, (tangent * arm).AddTo(start), CurveMath.Lerp(start, end, 2.0 / 3), end);
                    var road = RoadAuthoring.Segment(nextId, "Droga", segment, lanes, a.Y, point.Y, cancellation); result.Add(road.Id, road);
                }
                else
                    foreach (var road in RoadAuthoring.CurveThrough(knots.Concat(new[] { point }).ToArray(), previous, nextId, lanes,
                        initialTangent ?? first?.Tangent, target?.Tangent, cancellation)) result.Add(road.Id, road);
            }
            if(profile!=null && result.TryGetValue(nextId,out var created)) result[nextId]=RoadProfiles.RepairRelations(profile,AlignmentTable.Build(created.Alignment,created.Elevation,cancellation:cancellation).Length).Apply(created);
            AttachNew(first,RoadEnd.Start);AttachNew(target,RoadEnd.End);
            Attach(first); Attach(target); return result.Values.Select(r=>r.With(physical:document.Entities.TryGetValue(r.Id,out var old)&&old is Road before?before.Physical:physical??RoadPhysicalProfile.Default));
            void AttachNew(BuildAttachment? attachment,RoadEnd endOfNew)
            {
                if(!attachment.HasValue||!attachment.Value.RoadId.HasValue)return;
                var at=attachment.Value;var targetRoad=result.TryGetValue(at.RoadId.Value,out var changed)?changed:(Road)document.Entities[at.RoadId.Value];
                if(at.Parameter!=0&&at.Parameter!=targetRoad.Alignment.Segments.Count)return;
                var targetEnd=at.Parameter==0?RoadEnd.Start:RoadEnd.End;
                var id=endOfNew==RoadEnd.Start && previousIds.Length>0?previousIds[0]:nextId;
                if(!result.TryGetValue(id,out var own))return;
                if(at.LaneId.HasValue)
                {
                    RoadEndpointEditing.CheckAvailable(document,id,endOfNew,new LaneEndpoint(targetRoad.Id,at.LaneId.Value,targetEnd));
                    var lane=RoadEndpointEditing.ChooseLane(own,endOfNew,targetRoad,targetEnd,at.LaneId.Value);
                    result[id]=RoadEndpointEditing.Attach(own,endOfNew,lane,targetRoad,targetEnd,at.LaneId.Value);
                    RoadEndpointEditing.CheckGroupAvailable(document,result[id],endOfNew,targetRoad,targetEnd);
                }
                else if(at.Tangent.HasValue)result[id]=RoadEndpointEditing.SetFrame(own,endOfNew,at.Point,at.Tangent.Value);
            }
            void Attach(BuildAttachment? attachment)
            {
                if (!attachment.HasValue || !attachment.Value.RoadId.HasValue) return;
                cancellation.ThrowIfCancellationRequested();
                var id = attachment.Value.RoadId.Value;
                var road = result.TryGetValue(id, out var changed) ? changed : (Road)document.Entities[id];
                var axis = AlignmentTable.Build(road.Alignment, road.Elevation, cancellation: cancellation);
                var updated = RoadAuthoring.InsertAnchor(road, axis.NearestParameter(attachment.Value.AnchorPoint));
                if (!ReferenceEquals(updated, road)) result[id] = updated;
            }
        }
    }
}
