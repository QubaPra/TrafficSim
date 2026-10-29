using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public static class RoadVerticalEditing
    {
        public static bool HasLegacyAxis(Road road)=>road.Alignment.Segments.Any(s=>new[]{s.Start.Y,s.Control1.Y,s.Control2.Y,s.End.Y}.Any(y=>Math.Abs(y)>1e-9));
        public static ReferenceAlignment Planar(ReferenceAlignment alignment)
        {WorldPoint P(WorldPoint p)=>new WorldPoint(p.X,0,p.Z);return new ReferenceAlignment(alignment.Segments.Select(s=>s.Kind==SegmentKind.Line?AlignmentSegment.Line(P(s.Start),P(s.End)):AlignmentSegment.Bezier(P(s.Start),P(s.Control1),P(s.Control2),P(s.End))));}
        public static ElevationProfile Ramp(double roadLength,double from,double length,double startHeight,double endHeight,ElevationInterpolation interpolation=ElevationInterpolation.Smooth)
        {
            if(from<0||length<0.5||from+length>roadLength+0.01)throw new ArgumentException("Najazd musi mieścić się na drodze i mieć co najmniej 0,5 m długości.");
            double end=Math.Min(roadLength,from+length);var keys=new SortedDictionary<double,double>{{0,startHeight}};keys[from]=startHeight;keys[end]=endHeight;keys[roadLength]=endHeight;
            return new ElevationProfile(keys.Select(k=>new ElevationKey(k.Key,k.Value,0,0)),interpolation);
        }
        public static RoadTopologyChange CreateRamp(MapDocument map,Road source,double from,double length,double startHeight,double endHeight,double maxGrade=0.12,ElevationInterpolation interpolation=ElevationInterpolation.Smooth)
        {var alignment=Planar(source.Alignment);double total=AlignmentTable.Build(alignment).Length;return Plan(map,source,Ramp(total,from,length,startHeight,endHeight,interpolation),maxGrade,true);}
        public static ElevationProfile Insert(ElevationProfile profile,double station,double length)
        {
            if(station<0.1||station>length-0.1||profile.Keys.Any(k=>Math.Abs(k.Station-station)<0.1))throw new ArgumentException("Nowy punkt wymaga odstępu co najmniej 0,1 m od pozostałych.");
            var p=profile.Remap(0,length,s=>s);return new ElevationProfile(p.Keys.Select((k,i)=>new ElevationKey(k.Station,k.Height,p.IncomingSlope(i),p.OutgoingSlope(i))).Append(new ElevationKey(station,p.HeightAt(station),p.SlopeAtSide(station,true),p.SlopeAtSide(station,false))).OrderBy(k=>k.Station),p.Interpolation);
        }
        public static RoadTopologyChange Plan(MapDocument map,Road source,ElevationProfile profile,double maxGrade=0.12,bool replaceLegacyAxis=false)
        {
            if(!map.Entities.TryGetValue(source.Id,out var e)||!ReferenceEquals(source,e))throw new InvalidOperationException("Nieaktualna droga. Ponów edycję profilu.");
            if(JunctionRules.Owner(map,source.Id)!=null)throw new ArgumentException("Profil wlotu należy do węzła. Edytuj zwykły dojazd.");
            if(Measurements.Finite(maxGrade,"maxGrade")<0.001||maxGrade>1)throw new ArgumentException("Limit spadku modelu: 0,1–100%.");
            if(HasLegacyAxis(source)&&!replaceLegacyAxis)throw new ArgumentException("Ta droga ma historyczne wysokości w osi. Użyj generatora najazdu, który jawnie zastąpi jej profil pionowy.");
            var alignment=replaceLegacyAxis?Planar(source.Alignment):source.Alignment;double length=AlignmentTable.Build(alignment).Length;
            if(profile.Keys.Count>4096||Math.Abs(profile.Keys.Last().Station-length)>0.01)throw new ArgumentException("Profil musi obejmować całą długość drogi (do 4096 punktów).");
            var root=source.With(alignment:alignment,elevation:profile);var updates=new Dictionary<EntityId,Road>{{root.Id,root}};var requested=new Dictionary<(EntityId,RoadEnd),(double height,double grade)>();var rootAxis=AlignmentTable.Build(root.Alignment,root.Elevation);
            foreach(var link in map.Entities.Values.OfType<LaneConnection>().Where(c=>c.From.RoadId==root.Id||c.To.RoadId==root.Id))
            {
                var own=link.From.RoadId==root.Id?link.From:link.To;var other=link.From.RoadId==root.Id?link.To:link.From;var a=new RoadEndpointEditing.EndFrame(root,own.End);var b=new RoadEndpointEditing.EndFrame((Road)map.Entities[other.RoadId],other.End);var p=a.Port(own.LaneId);var q=b.Port(other.LaneId);
                if(Vector3d.Between(new WorldPoint(p.X,0,p.Z),new WorldPoint(q.X,0,q.Z)).Length>0.01)throw new ArgumentException("Zapisane połączenie nie jest zgodne w planie. Popraw je przed edycją wysokości.");
                double parameter=own.End==RoadEnd.Start?0:root.Alignment.Segments.Count,grade=rootAxis.GradeAt(parameter,own.End==RoadEnd.End)*(own.End==other.End?-1:1);var key=(other.RoadId,other.End);var value=(a.Point.Y,grade);
                if(requested.TryGetValue(key,out var old)&&(Math.Abs(old.height-value.Item1)>0.001||Math.Abs(old.grade-grade)>0.0001))throw new ArgumentException("Połączone końce wymagają sprzecznych wysokości lub spadków.");requested[key]=value;
            }
            foreach(var pair in requested)
            {
                var before=(Road)map.Entities[pair.Key.Item1];var end=pair.Key.Item2;var road=updates.TryGetValue(before.Id,out var current)?current:before;var axis=AlignmentTable.Build(road.Alignment,road.Elevation);double parameter=end==RoadEnd.Start?0:road.Alignment.Segments.Count;
                bool matchGrade=profile.Interpolation==ElevationInterpolation.Smooth;
                if(Math.Abs(axis.PointAt(parameter).Y-pair.Value.height)<0.001&&(!matchGrade||Math.Abs(axis.GradeAt(parameter,end==RoadEnd.End)-pair.Value.grade)<0.0001))continue;
                if(before.Id==root.Id||JunctionRules.Owner(map,before.Id)!=null)throw new ArgumentException("Profil musi zachować wysokość i spadek połączonego węzła lub zamkniętej drogi. Zmień poziom węzła osobno.");
                updates[road.Id]=matchGrade?RetargetEnd(road,end,pair.Value.height,pair.Value.grade):RetargetHeight(road,end,pair.Value.height);
            }
            foreach(var road in updates.Values)
            {
                var range=road.Elevation.HeightRange;if(range.min< -10000||range.max>10000)throw new ArgumentException("Wysokość profilu wychodzi poza ±10 000 m.");
                double grade=HasLegacyAxis(road)?AlignmentTable.Build(road.Alignment,road.Elevation).Samples.Max(s=>Math.Abs(s.Tangent.Y/s.Tangent.HorizontalLength)):road.Elevation.MaximumSlope;
                if(grade>maxGrade+1e-7)throw new ArgumentException($"Najazd wymaga spadku {grade*100:0.##}%, powyżej limitu {maxGrade*100:0.##}%. Wydłuż go lub zwiększ limit modelu.");
                RoadGeometry.Build(road);
            }
            ValidateJoins(map,updates.Values);
            var upserts=updates.Values.Cast<MapEntity>().ToList();var remaps=new List<RoadStationRemap>();
            foreach(var road in updates.Values)
            {
                var original=(Road)map.Entities[road.Id];var a=AlignmentTable.Build(original.Alignment,original.Elevation);var b=AlignmentTable.Build(road.Alignment,road.Elevation);Func<double,double> station=s=>b.StationAtParameter(a.ParameterAtStation(s));remaps.Add(new RoadStationRemap(road.Id,road.Id,0,a.Length,road.Lanes.ToDictionary(l=>l.Id,l=>l.Id),station));
                foreach(var rule in map.Entities.Values.OfType<SpeedLimit>().Where(r=>r.RoadId==road.Id))
                {if(rule.StationMetres>a.Length+0.001)throw new ArgumentException("Reguła leży poza drogą. Popraw ją przed przebudową profilu.");upserts.Add(rule.WithAnchor(rule.RoadId,rule.LaneId,station(rule.StationMetres)));}
            }
            var plan=new RoadTopologyChange(map,upserts,Array.Empty<EntityId>(),remaps,new[]{source.Id});PedestrianCrossings.Analyze(plan.Apply(map,map.Revision),scope:updates.Keys.ToHashSet());return plan;
        }
        public static Road RetargetEnd(Road road,RoadEnd end,double height,double grade)
        {
            var axis=AlignmentTable.Build(road.Alignment,road.Elevation);double parameter=end==RoadEnd.Start?0:road.Alignment.Segments.Count;var p=road.Elevation.Remap(0,axis.Length,s=>s);var keys=p.Keys.Select((k,i)=>new ElevationKey(k.Station,k.Height,p.IncomingSlope(i),p.OutgoingSlope(i))).ToArray();int index=end==RoadEnd.Start?0:keys.Length-1;var d=axis.AxisDerivative(parameter);double slope=grade-d.Y/d.HorizontalLength;keys[index]=new ElevationKey(keys[index].Station,height-axis.AxisPoint(parameter).Y,slope,slope);return road.With(elevation:new ElevationProfile(keys,ElevationInterpolation.Smooth));
        }
        private static Road RetargetHeight(Road road,RoadEnd end,double height)
        {
            // A linear ramp deliberately permits a grade break. Do not bend a flat peer just to match its slope.
            if(road.Elevation.Interpolation==ElevationInterpolation.Smooth)return RetargetEnd(road,end,height,0);
            var axis=AlignmentTable.Build(road.Alignment,road.Elevation);var p=road.Elevation.Remap(0,axis.Length,s=>s);int index=end==RoadEnd.Start?0:p.Keys.Count-1;double parameter=end==RoadEnd.Start?0:road.Alignment.Segments.Count;
            return road.With(elevation:new ElevationProfile(p.Keys.Select((k,i)=>new ElevationKey(k.Station,i==index?height-axis.AxisPoint(parameter).Y:k.Height))));
        }
        public static void ValidateJoins(MapDocument map,IEnumerable<Road> updates)
        {
            var changed=updates.ToDictionary(r=>r.Id);var axes=new Dictionary<EntityId,AlignmentTable>();Road Road(EntityId id)=>changed.TryGetValue(id,out var r)?r:(Road)map.Entities[id];AlignmentTable Axis(Road r){if(!axes.TryGetValue(r.Id,out var a))axes[r.Id]=a=AlignmentTable.Build(r.Alignment,r.Elevation);return a;}
            foreach(var link in map.Entities.Values.OfType<LaneConnection>().Where(c=>changed.ContainsKey(c.From.RoadId)||changed.ContainsKey(c.To.RoadId)))
            {
                var a=Road(link.From.RoadId);var b=Road(link.To.RoadId);bool matchGrade=a.Elevation.Interpolation==ElevationInterpolation.Smooth&&b.Elevation.Interpolation==ElevationInterpolation.Smooth;
                double x=link.From.End==RoadEnd.Start?0:a.Alignment.Segments.Count,y=link.To.End==RoadEnd.Start?0:b.Alignment.Segments.Count;var aa=Axis(a);var bb=Axis(b);
                if(Math.Abs(aa.PointAt(x).Y-bb.PointAt(y).Y)>0.001||matchGrade&&Math.Abs(aa.GradeAt(x,link.From.End==RoadEnd.End)-bb.GradeAt(y,link.To.End==RoadEnd.End)*(link.From.End==link.To.End?-1:1))>0.001)throw new ArgumentException("Połączone profile mają różne wysokości lub spadki. Dopasuj ich końce w edytorze profilu.");
            }
        }
    }
}
