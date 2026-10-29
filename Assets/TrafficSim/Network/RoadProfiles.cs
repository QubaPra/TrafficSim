using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class RoadProfileDefinition
    {
        public string Name { get; }
        public IReadOnlyList<Lane> Lanes { get; }
        public IReadOnlyList<LaneRelation> Relations { get; }
        public CrossSectionAnchor Anchor { get; }
        public double Offset { get; }
        public BoundaryMarking LeftMarking { get; }
        public RoadProfileDefinition(string name, IEnumerable<Lane> lanes, IEnumerable<LaneRelation> relations = null,
            CrossSectionAnchor anchor = CrossSectionAnchor.Centre, double offset = 0, BoundaryMarking leftMarking = BoundaryMarking.Solid)
        { Name = name; Lanes = Array.AsReadOnly(lanes.ToArray()); Relations = Array.AsReadOnly((relations ?? Array.Empty<LaneRelation>()).ToArray()); Anchor = anchor; Offset = offset; LeftMarking = leftMarking; }
        public RoadProfileDefinition Instantiate()
        {
            var ids = Lanes.ToDictionary(l => l.Id, l => EntityId.New());
            return new RoadProfileDefinition(Name, Lanes.Select(l => Copy(l, ids[l.Id])), Relations.Select(r => new LaneRelation(EntityId.New(), ids[r.From], ids[r.To], r.Kind, r.Start, r.End)), Anchor, Offset, LeftMarking);
        }
        public Road Apply(Road road) => road.With(lanes: Lanes, anchor: Anchor, lateralOffset: Offset, leftMarking: LeftMarking, laneRelations: Relations);
        public static RoadProfileDefinition FromRoad(Road road) => new RoadProfileDefinition(road.Name, road.Lanes, road.LaneRelations, road.Anchor, road.LateralOffset, road.LeftMarking);
        public static Lane Copy(Lane l, EntityId id) => new Lane(id, l.Direction, l.WidthMetres, l.Kind, l.Access, l.RightMarking, l.Turns, l.WidthProfile, l.Carriageway);
    }
    public static class RoadProfiles
    {
        public static RoadProfileDefinition WithRoadside(RoadProfileDefinition profile,bool left,int option)
        {
            var lanes=profile.Lanes.ToList();int index=left?0:lanes.Count-1;
            if(lanes[index].IsRoadside)lanes.RemoveAt(index);
            if(lanes.Count==0)throw new ArgumentException("Zachowaj przynajmniej jeden pas jezdni.");
            if(option>0)
            {
                var kinds=new[]{LaneKind.Sidewalk,LaneKind.Cycleway,LaneKind.SharedPath,LaneKind.Shoulder,LaneKind.EmergencyLane};
                if(option>kinds.Length)throw new ArgumentOutOfRangeException(nameof(option));
                var kind=kinds[option-1];double width=kind==LaneKind.Shoulder?0.75:kind==LaneKind.EmergencyLane?2.5:2;
                var strip=new Lane(EntityId.New(),lanes[left?0:lanes.Count-1].Direction,new MeasuredValue(width,DataStatus.Manual),kind,
                    kind==LaneKind.Cycleway||kind==LaneKind.SharedPath?VehicleAccess.Bicycles:kind==LaneKind.EmergencyLane?VehicleAccess.Emergency:VehicleAccess.None,BoundaryMarking.Solid,LaneTurns.None);
                lanes.Insert(left?0:lanes.Count,strip);
            }
            var last=lanes[lanes.Count-1];lanes[lanes.Count-1]=new Lane(last.Id,last.Direction,last.WidthMetres,last.Kind,last.Access,BoundaryMarking.Solid,last.Turns,last.WidthProfile,last.Carriageway);
            if(!left && lanes.Count>1){var l=lanes[lanes.Count-2];if(lanes.Last().IsRoadside)lanes[lanes.Count-2]=new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,l.Access,BoundaryMarking.Solid,l.Turns,l.WidthProfile,l.Carriageway);}
            double Centre(IReadOnlyList<Lane> list,int i,double offset)
            {double total=list.Sum(l=>l.WidthAt(0,100));double first=profile.Anchor==CrossSectionAnchor.LeftEdge?offset:profile.Anchor==CrossSectionAnchor.RightEdge?offset-total:offset-total/2;return first+list.Take(i).Sum(l=>l.WidthAt(0,100))+list[i].WidthAt(0,100)/2;}
            var pivot=profile.Lanes.FirstOrDefault(l=>l.IsMotorLane);double shift=0;
            if(pivot!=null)shift=Centre(profile.Lanes,profile.Lanes.ToList().IndexOf(pivot),profile.Offset)-Centre(lanes,lanes.FindIndex(l=>l.Id==pivot.Id),profile.Offset);
            return new RoadProfileDefinition(profile.Name,lanes,profile.Relations,profile.Anchor,profile.Offset+shift,BoundaryMarking.Solid);
        }
        // Changing the reference/offset must keep the existing physical end cross-sections in place.
        public static Road PreserveEndpointPositions(Road source,Road updated)
        {
            if(source.Anchor==updated.Anchor && Math.Abs(source.LateralOffset-updated.LateralOffset)<1e-9)return updated;
            var oldAxis=AlignmentTable.Build(source.Alignment,source.Elevation);var newAxis=AlignmentTable.Build(updated.Alignment,updated.Elevation);
            var alignment=updated.Alignment;
            for(int end=0;end<2;end++)
            {
                double a=end==0?0:oldAxis.Length,b=end==0?0:newAxis.Length;
                var oldSection=RoadCrossSection.At(source,a,oldAxis.Length);var newSection=RoadCrossSection.At(updated,b,newAxis.Length);
                double oldCentre=(oldSection.Boundaries[0]+oldSection.Boundaries.Last())/2,newCentre=(newSection.Boundaries[0]+newSection.Boundaries.Last())/2;
                // A surviving traffic lane is the stable alignment reference when the width also changes.
                var common=source.Lanes.FirstOrDefault(l=>l.IsMotorLane && updated.Lanes.Any(n=>n.Id==l.Id && n.IsMotorLane));
                if(common!=null){oldCentre=oldSection.Centre(source.Lanes.ToList().IndexOf(common));newCentre=newSection.Centre(updated.Lanes.ToList().FindIndex(l=>l.Id==common.Id));}
                var tangent=oldAxis.AxisDerivative(end==0?0:source.Alignment.Segments.Count).Normalized;
                var right=new Vector3d(tangent.Z,0,-tangent.X).Normalized;
                int segment=end==0?0:alignment.Segments.Count-1;var control=end==0?ControlKind.Start:ControlKind.End;
                var point=end==0?alignment.Segments[segment].Start:alignment.Segments[segment].End;
                alignment=AlignmentEditing.Move(alignment,segment,control,(right*(oldCentre-newCentre)).AddTo(point));
            }
            return updated.With(alignment:alignment);
        }
        public static RoadProfileDefinition MatchToRoad(RoadProfileDefinition definition,Road source)
        {
            var profile=definition.Instantiate();var available=source.Lanes.ToList();var ids=new Dictionary<EntityId,EntityId>();
            foreach(var lane in profile.Lanes){var old=available.FirstOrDefault(l=>l.Direction==lane.Direction&&l.Kind==lane.Kind);ids[lane.Id]=old?.Id??lane.Id;if(old!=null)available.Remove(old);}
            return new RoadProfileDefinition(profile.Name,profile.Lanes.Select(l=>RoadProfileDefinition.Copy(l,ids[l.Id])),
                profile.Relations.Select(r=>new LaneRelation(r.Id,ids[r.From],ids[r.To],r.Kind,r.Start,r.End)),profile.Anchor,profile.Offset,profile.LeftMarking);
        }
        public static readonly string[] Names = { "Dwukierunkowa 1+1", "Jednokierunkowa 1", "Jednokierunkowa 2", "Jednokierunkowa 3", "Dwukierunkowa 2+2", "Asymetryczna 1+2", "2+2 z separatorem", "Poszerzenie 1 → 2", "Zwężenie 3 → 2", "Pas skrętu", "Pas włączenia", "Pas wyłączenia" };
        public static RoadProfileDefinition Create(int index, double width = 3.5,bool withShoulders=true)
        {
            RoadAuthoring.ValidateParameters(width, 0);
            var lanes = new List<Lane>(); var relations = new List<LaneRelation>();
            Lane Add(LaneDirection direction = LaneDirection.AlongAlignment, LaneKind kind = LaneKind.Driving, double? w = null, LaneWidthProfile profile = null, int carriageway = 0)
            {
                var l = new Lane(EntityId.New(), direction, new MeasuredValue(w ?? width, DataStatus.Default), kind,
                    kind == LaneKind.Median ? VehicleAccess.None : VehicleAccess.All, BoundaryMarking.Dashed,
                    kind == LaneKind.Turn ? LaneTurns.Right : LaneTurns.Straight, profile, carriageway);
                lanes.Add(l); return l;
            }
            if (index == 0) { Add(LaneDirection.AgainstAlignment); Add(); }
            else if (index >= 1 && index <= 3) { for (int i = 0; i < index; i++) Add(); }
            else if (index == 4 || index == 6)
            { Add(LaneDirection.AgainstAlignment); Add(LaneDirection.AgainstAlignment); if (index == 6) Add(kind: LaneKind.Median, w: 2); Add(carriageway: index == 6 ? 1 : 0); Add(carriageway: index == 6 ? 1 : 0); }
            else if (index == 5) { Add(LaneDirection.AgainstAlignment); Add(); Add(); }
            else if (index == 7 || index == 9 || index == 11)
            {
                var through = Add(); var added = Add(kind: index == 9 ? LaneKind.Turn : index == 11 ? LaneKind.Exit : LaneKind.Driving, profile: ShortTaper(width, true));
            }
            else if (index == 8 || index == 10)
            {
                var through = Add(); if (index == 8) through = Add();
                var ending = Add(kind: index == 10 ? LaneKind.Merge : LaneKind.Driving, profile: ShortTaper(width, false));
            }
            else throw new ArgumentOutOfRangeException(nameof(index));
            var last = lanes[lanes.Count - 1]; lanes[lanes.Count - 1] = new Lane(last.Id,last.Direction,last.WidthMetres,last.Kind,last.Access,BoundaryMarking.Solid,last.Turns,last.WidthProfile,last.Carriageway);
            for(int i=0;i+1<lanes.Count;i++)
                if(lanes[i].IsMotorLane && lanes[i+1].IsMotorLane && lanes[i].Direction!=lanes[i+1].Direction)
                {var l=lanes[i];lanes[i]=new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,l.Access,BoundaryMarking.DoubleSolid,l.Turns,l.WidthProfile,l.Carriageway);}
            relations.AddRange(DefaultChanges(lanes));
            bool transition = index >= 7;
            double startWidth = lanes.Sum(l => l.WidthAt(0,100));
            var definition=new RoadProfileDefinition(Names[index], lanes, relations, transition ? CrossSectionAnchor.LeftEdge : CrossSectionAnchor.Centre, transition ? -startWidth / 2 : 0);
            if(withShoulders){definition=WithRoadside(definition,true,4);definition=WithRoadside(definition,false,4);}
            return RepairRelations(definition,100);
        }
        public static LaneWidthProfile ShortTaper(double width,bool appearing) => new LaneWidthProfile(new[]{new LaneWidthKey(0,0),new LaneWidthKey(3,0),new LaneWidthKey(18,width)},appearing?WidthCoordinate.ReferenceMetres:WidthCoordinate.RoadEndMetres);
        public static LaneWidthProfile Taper(double width, bool appearing, double from = 0.2, double to = 0.8) => new LaneWidthProfile(new[]
        { new LaneWidthKey(0,appearing?0:width), new LaneWidthKey(from,appearing?0:width), new LaneWidthKey(to,appearing?width:0), new LaneWidthKey(1,appearing?width:0) });
        public static IEnumerable<LaneRelation> DefaultChanges(IReadOnlyList<Lane> lanes)
        {
            for (int i = 1; i < lanes.Count; i++)
            {
                var a = lanes[i-1]; var b = lanes[i];
                if (!a.IsMotorLane || !b.IsMotorLane || a.Direction != b.Direction || a.Carriageway != b.Carriageway || (a.Access&b.Access)==VehicleAccess.None || a.WidthProfile != null || b.WidthProfile != null) continue;
                if (a.RightMarking == BoundaryMarking.Dashed)
                { yield return new LaneRelation(EntityId.New(),a.Id,b.Id,LaneRelationKind.LaneChange,0,1); yield return new LaneRelation(EntityId.New(),b.Id,a.Id,LaneRelationKind.LaneChange,0,1); }
            }
        }
        public static RoadProfileDefinition Continuation(Road source, bool atStart, double length)
        {
            var active = source.Lanes.Select((l,i)=>(lane:l,index:i,width:l.WidthAt(atStart?0:length,length))).Where(p=>p.width>0.05).ToList();
            if (atStart) active.Reverse();
            var lanes = active.Select((p,i) => new Lane(EntityId.New(), atStart ? (p.lane.Direction==LaneDirection.AlongAlignment?LaneDirection.AgainstAlignment:LaneDirection.AlongAlignment) : p.lane.Direction,
                new MeasuredValue(p.width,DataStatus.Inferred,"continuation:"+p.lane.Id),p.lane.Kind,p.lane.Access,
                atStart ? (p.index==0?source.LeftMarking:source.Lanes[p.index-1].RightMarking) : p.lane.RightMarking,p.lane.Turns,null,p.lane.Carriageway)).ToArray();
            var section = RoadCrossSection.At(source,atStart?0:length,length);
            double centre = (section.Boundaries[0]+section.Boundaries[section.Boundaries.Length-1])/2;
            return new RoadProfileDefinition("Kontynuacja",lanes,DefaultChanges(lanes),CrossSectionAnchor.Centre,atStart?-centre:centre,
                atStart?source.Lanes[source.Lanes.Count-1].RightMarking:source.LeftMarking);
        }
        public static RoadProfileDefinition RepairRelations(RoadProfileDefinition profile,double length)
        {
            var lanes=profile.Lanes;
            var relations=profile.Relations.Where(r=>lanes.Any(l=>l.Id==r.From && l.IsTrafficLane) && lanes.Any(l=>l.Id==r.To && l.IsTrafficLane))
                .Where(r=>lanes.First(l=>l.Id==r.From).Direction==lanes.First(l=>l.Id==r.To).Direction)
                .Where(r=>Math.Abs(lanes.ToList().FindIndex(l=>l.Id==r.From)-lanes.ToList().FindIndex(l=>l.Id==r.To))==1)
                .Where(r=>lanes.First(l=>l.Id==r.From).Carriageway==lanes.First(l=>l.Id==r.To).Carriageway)
                .Where(r=>(lanes.First(l=>l.Id==r.From).Access&lanes.First(l=>l.Id==r.To).Access)!=VehicleAccess.None)
                .Where(r=>r.Kind!=LaneRelationKind.LaneChange || lanes[Math.Min(lanes.ToList().FindIndex(l=>l.Id==r.From),lanes.ToList().FindIndex(l=>l.Id==r.To))].RightMarking==BoundaryMarking.Dashed)
                .Where(r=>r.Kind!=LaneRelationKind.LaneChange || ActiveOver(lanes.First(l=>l.Id==r.From),r) && ActiveOver(lanes.First(l=>l.Id==r.To),r)).ToList();
            foreach(var relation in DefaultChanges(lanes)) if(!relations.Any(r=>r.From==relation.From && r.To==relation.To && r.Kind==relation.Kind)) relations.Add(relation);
            for(int i=0;i<lanes.Count;i++)
            {
                var lane=lanes[i]; if(!lane.IsTrafficLane || lane.WidthProfile==null)continue;
                var adjacent=new[]{i-1,i+1}.Where(j=>j>=0 && j<lanes.Count && lanes[j].IsTrafficLane && lanes[j].Direction==lane.Direction && lanes[j].Carriageway==lane.Carriageway).ToArray();
                if(adjacent.Length==0)continue;
                var stations=new[]{0.0,length}.Concat(lane.WidthProfile.Stations(length).Where(s=>s>0&&s<length)).Distinct().OrderBy(s=>s).ToArray();
                if(lane.WidthAt(0,length)<0.01)
                    for(int k=1;k<stations.Length;k++)if(lane.WidthAt(stations[k-1],length)<=0.01 && lane.WidthAt(stations[k],length)>0.01){Ensure(lanes[adjacent[0]].Id,lane.Id,LaneRelationKind.Split,stations[k-1]/length,stations[k]/length);break;}
                if(lane.WidthAt(length,length)<0.01)
                    for(int k=stations.Length-1;k>0;k--)if(lane.WidthAt(stations[k],length)<=0.01 && lane.WidthAt(stations[k-1],length)>0.01){Ensure(lane.Id,lanes[adjacent[0]].Id,LaneRelationKind.Merge,stations[k-1]/length,stations[k]/length);break;}
            }
            return new RoadProfileDefinition(profile.Name,lanes,relations,profile.Anchor,profile.Offset,profile.LeftMarking);
            bool ActiveOver(Lane lane,LaneRelation r)=>new[]{r.Start*length,r.End*length}.Concat(lane.WidthProfile?.Stations(length).Where(s=>s>r.Start*length && s<r.End*length)??Array.Empty<double>()).All(s=>lane.WidthAt(s,length)>=0.1);
            void Ensure(EntityId from,EntityId to,LaneRelationKind kind,double a,double b)
            {
                if(a<0 || b>1 || b-a<0.001)return;
                var old=relations.FirstOrDefault(r=>r.From==from && r.To==to && r.Kind==kind);
                if(old!=null)relations.Remove(old);
                relations.Add(new LaneRelation(old?.Id??EntityId.New(),from,to,kind,a,b));
            }
        }
    }
    public sealed class RoadProfileEdit
    {
        public Road Updated { get; }
        public IReadOnlyList<EntityId> DeleteIds { get; }
        public string Summary { get; }
        public RoadProfileEdit(MapDocument document, Road source, RoadProfileDefinition profile)
        {
            var validRelations=profile.Relations.Where(r=>profile.Lanes.Any(l=>l.Id==r.From && l.IsTrafficLane) && profile.Lanes.Any(l=>l.Id==r.To && l.IsTrafficLane))
                .Where(r=>profile.Lanes.First(l=>l.Id==r.From).Direction==profile.Lanes.First(l=>l.Id==r.To).Direction)
                .Where(r=>(profile.Lanes.First(l=>l.Id==r.From).Access&profile.Lanes.First(l=>l.Id==r.To).Access)!=VehicleAccess.None);
            var permitted=validRelations.ToArray();
            foreach(var invalid in profile.Relations.Where(r=>!permitted.Contains(r)))
                if(!source.LaneRelations.Any(old=>old.Id==invalid.Id && old.From==invalid.From && old.To==invalid.To && old.Kind==invalid.Kind && old.Start==invalid.Start && old.End==invalid.End))
                    throw new ArgumentException("Nowa relacja ma niezgodne pasy lub kierunki. Popraw propozycję przed zastosowaniem.");
            Updated = new RoadProfileDefinition(profile.Name,profile.Lanes,permitted,profile.Anchor,profile.Offset,profile.LeftMarking).Apply(source);
            double length = Geometry.AlignmentTable.Build(source.Alignment, source.Elevation).Length;
            var deleted = new HashSet<EntityId>(); int connections = 0, rules = 0;
            foreach (var entity in document.Entities.Values)
            {
                if (entity is LaneConnection c && (Invalid(c.From,true) || Invalid(c.To,false) || NoCommonAccess(c))) { deleted.Add(c.Id); connections++; }
                if (entity is SpeedLimit r && r.RoadId == source.Id && r.LaneId.HasValue && !Updated.Lanes.Any(l=>l.Id==r.LaneId.Value && l.IsTrafficLane && (!l.WidthMetres.Value.HasValue || l.WidthAt(r.StationMetres,length)>0.05))) { deleted.Add(r.Id); rules++; }
            }
            PedestrianCrossings.ValidateChanges(document,new[]{Updated});
            DeleteIds = Array.AsReadOnly(deleted.OrderBy(id=>id).ToArray());
            int changed = source.Lanes.Count(l=>Updated.Lanes.Any(n=>n.Id==l.Id && n.Direction!=l.Direction));
            int relations=source.LaneRelations.Count(r=>!Updated.LaneRelations.Any(n=>n.Id==r.Id));
            Summary = $"Zmiana kierunku: {changed}. Do usunięcia: {connections} połączeń, {rules} reguł, {relations} relacji pasów. Ctrl+Z cofnie całą operację.";
            bool Invalid(LaneEndpoint end, bool exit)
            {
                if (end.RoadId != source.Id) return false;
                var lane = Updated.Lanes.FirstOrDefault(l=>l.Id==end.LaneId);
                if (lane == null || !lane.IsTrafficLane || lane.WidthAt(end.End==RoadEnd.Start?0:length,length)<0.05) return true;
                return ((lane.Direction==LaneDirection.AlongAlignment)==(end.End==RoadEnd.End)) != exit;
            }
            bool NoCommonAccess(LaneConnection c)
            {
                Lane Resolve(LaneEndpoint e)=>(e.RoadId==source.Id?Updated:(Road)document.Entities[e.RoadId]).Lanes.FirstOrDefault(l=>l.Id==e.LaneId);
                var a=Resolve(c.From);var b=Resolve(c.To);return a==null || b==null || (a.Access&b.Access)==VehicleAccess.None;
            }
        }
    }
}
