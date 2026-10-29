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
                RoadClearance.ValidatePlan(plan,cancellation);PedestrianCrossings.Analyze(plan.Apply(source,source.Revision),scope:plan.Upserts.OfType<Road>().Select(r=>r.Id).ToHashSet());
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
                    if(plan!=null){RoadClearance.ValidatePlan(plan,cancellation);PedestrianCrossings.Analyze(plan.Apply(source,source.Revision),scope:plan.Upserts.OfType<Road>().Select(r=>r.Id).ToHashSet());return new RoadBuildProposal(source,plan.Upserts.OfType<Road>().Select(r=>(r,RoadGeometry.Build(r,cancellation:cancellation))).ToList(),null,plan.Summary,plan);}
                }
                JunctionRules.ValidateRoadEdits(source,proposed);PedestrianCrossings.ValidateChanges(source,proposed);
                RoadVerticalEditing.ValidateJoins(source,proposed);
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
            WorldPoint point, bool curve, BuildAttachment? first, BuildAttachment? target, Vector3d? initialTangent, CancellationToken cancellation, RoadProfileDefinition profile = null,RoadPhysicalProfile physical=null,bool smoothElevation=false)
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
            Attach(first);Attach(target);
            return result.Values.Select(r=>
            {
                bool exists=document.Entities.TryGetValue(r.Id,out var old)&&old is Road;var before=old as Road;var axis=AlignmentTable.Build(r.Alignment,r.Elevation);var elevation=r.Elevation;
                if(exists&&previousIds.Contains(r.Id))
                {double oldLength=AlignmentTable.Build(before.Alignment,before.Elevation).Length;elevation=before.Elevation.Stretch(oldLength,axis.Length);elevation=elevation.AddLinear(r.Elevation.HeightAt(0)-elevation.HeightAt(0),r.Elevation.HeightAt(axis.Length)-elevation.HeightAt(axis.Length),axis.Length);}
                else if(!exists&&smoothElevation)
                {
                    double Grade(BuildAttachment? a,RoadEnd own)
                    {if(!a.HasValue||!a.Value.RoadId.HasValue||!document.Entities.TryGetValue(a.Value.RoadId.Value,out var e)||!(e is Road peer)||peer.Elevation.Interpolation==ElevationInterpolation.Linear)return 0;var table=AlignmentTable.Build(peer.Alignment,peer.Elevation);bool start=a.Value.Parameter<0.001;if(!start&&a.Value.Parameter<peer.Alignment.Segments.Count-0.001)return 0;var end=start?RoadEnd.Start:RoadEnd.End;return table.GradeAt(start?0:peer.Alignment.Segments.Count,!start)*(own==end?-1:1);}
                    double ga=Grade(first,RoadEnd.Start),gb=Grade(target,RoadEnd.End);
                    if(previousIds.Length>0&&document.Entities.TryGetValue(previousIds.Last(),out var prior)&&prior is Road tail){var oldAxis=AlignmentTable.Build(tail.Alignment,tail.Elevation);double newLength=result.TryGetValue(tail.Id,out var rebuilt)?AlignmentTable.Build(rebuilt.Alignment).Length:oldAxis.Length;ga=tail.Elevation.Interpolation==ElevationInterpolation.Smooth?oldAxis.GradeAt(tail.Alignment.Segments.Count,true)*oldAxis.Length/newLength:0;}
                    elevation=new ElevationProfile(new[]{new ElevationKey(0,r.Elevation.HeightAt(0),ga,ga),new ElevationKey(axis.Length,r.Elevation.HeightAt(axis.Length),gb,gb)},ElevationInterpolation.Smooth);
                }
                return r.With(elevation:elevation,physical:exists?before.Physical:physical??RoadPhysicalProfile.Default);
            });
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
