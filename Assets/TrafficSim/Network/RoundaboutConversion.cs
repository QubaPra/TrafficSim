using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    /// <summary>Plans an explicit change of junction topology; never mutates the authoring document.</summary>
    public static class RoundaboutConversion
    {
        public static RoundaboutSettings SuggestedSettings(Junction source)
        {
            int count=source.Settings.Approaches.Max(a=>Math.Max(a.Incoming,a.Outgoing));
            return new RoundaboutSettings(laneCount:Math.Min(3,Math.Max(1,count)));
        }
        public static JunctionEditPlan Plan(MapDocument map,Junction source,RoundaboutSettings parameters)
        {
            if(!map.Entities.TryGetValue(source.Id,out var saved)||!ReferenceEquals(source,saved))throw new InvalidOperationException("Nieaktualne skrzyżowanie. Ponów podgląd konwersji.");
            if(source.Roundabout!=null)throw new ArgumentException("Ten węzeł jest już rondem.");
            if(parameters==null)throw new ArgumentNullException(nameof(parameters));
            if(source.Movements.Any(m=>!m.Enabled))throw new ArgumentException("Konwersja nie przeniesie zakazów skrętu między wlotami na wspólną obwiednię. Najpierw świadomie usuń te zakazy; mapa pozostaje bez zmian.");
            if(source.Movements.Any(m=>m.ManualConnection||m.ManualPath))throw new ArgumentException("Skrzyżowanie ma ręczne pary pasów lub tory. Nie mają bezpośredniego odpowiednika w rondzie; najpierw przywróć automatyczne przejazdy.");
            if(source.Corners.Count>0)throw new ArgumentException("Skrzyżowanie ma ręczny obrys. Przywróć automatyczne narożniki przed zastąpieniem placu rondem.");
            if(source.Settings.Approaches.Any(a=>a.Incoming>parameters.LaneCount||a.Outgoing>parameters.LaneCount))throw new ArgumentException("Obwiednia wymaga co najmniej tylu pasów, ile największy wjazd lub wyjazd. Konwersja nie usuwa pasów wlotów (maksimum 3 na obwiedni).");

            var approaches=new List<JunctionApproach>();double yaw=source.Settings.YawDegrees*Math.PI/180;
            for(int i=0;i<source.Arms.Count;i++)
            {
                var approach=source.Settings.Approaches[i];var start=source.Settings.Start(source.Centre,i);var delta=Vector3d.Between(source.Centre,start);double length=delta.HorizontalLength;
                if(length<1e-6)throw new ArgumentException("Wlot znajduje się w środku węzła. Przesuń go przed konwersją.");
                // A radial fillet at the maximum 36-degree attachment angle needs
                // approximately 1.963 times its ring-lane radius before the straight.
                double reach=Math.Max(parameters.OuterRadius+10,2.05*parameters.RadiusAt(parameters.LaneCount-1)+2);
                double shift=Math.Max(0,reach-length);var move=delta*(shift/length);
                approaches.Add(approach.With(offsetX:approach.OffsetX+Math.Cos(yaw)*move.X+Math.Sin(yaw)*move.Z,offsetZ:approach.OffsetZ-Math.Sin(yaw)*move.X+Math.Cos(yaw)*move.Z));
            }
            var settings=source.Settings.WithApproaches(approaches).WithRoundabout(parameters);
            var circle=JunctionIsland.Create(JunctionIslandKind.Raised,JunctionIslandShape.Circle,parameters.IslandRadius*2);
            if(!parameters.Shape.IsCircle)circle=circle.With(contour:new RoundaboutCurve(parameters.IslandRadius,parameters.Shape).IslandContour(0));
            var layout=new RoundaboutLayout(circle.Id,EntityId.New(),Array.Empty<RoundaboutSection>());
            var seed=new Junction(source.Id,source.Centre,settings,source.Arms,Array.Empty<JunctionMovement>(),islands:source.Islands.Append(circle),roundabout:layout);
            var proposal=JunctionEditing.Rebuild(map,source,settings,authoring:seed);
            if(proposal.Deletes.Count!=0)throw new ArgumentException("Konwersja usunęłaby istniejące połączenie lub regułę. Popraw ograniczenia przed ponowieniem podglądu.");
            var entities=proposal.Upserts.ToDictionary(e=>e.Id);var mappings=new List<RoadStationRemap>();
            foreach(var road in proposal.Upserts.OfType<Road>().Where(r=>map.Entities.ContainsKey(r.Id)))
            {
                var before=(Road)map.Entities[road.Id];var after=road;
                if(source.Arms.Contains(road.Id))
                {
                    if(!before.Lanes.Select(l=>l.Id).SequenceEqual(road.Lanes.Select(l=>l.Id))||before.Lanes.Any(l=>l.WidthProfile!=null))throw new ArgumentException("Niestandardowy przekrój wlotu wymaga osobnego przejścia profilu przed konwersją.");
                    var lanes=road.Lanes.Select(l=>{var old=before.Lanes.Single(a=>a.Id==l.Id);return new Lane(l.Id,l.Direction,old.WidthMetres,old.Kind,old.Access,l.RightMarking,l.Turns,carriageway:old.Carriageway);}).ToArray();
                    after=new Road(road.Id,before.Name,road.Alignment,lanes,road.Elevation,road.Anchor,road.LateralOffset,road.LeftMarking,before.LaneRelations);entities[road.Id]=after;
                }
                var a=AlignmentTable.Build(before.Alignment,before.Elevation);var b=AlignmentTable.Build(after.Alignment,after.Elevation);
                var ids=before.Lanes.ToDictionary(l=>l.Id,l=>l.Id);
                if(ids.Keys.Any(id=>!after.Lanes.Any(l=>l.Id==id)))throw new ArgumentException("Przebudowa usunęłaby pas podłączonej drogi. Mapa pozostaje bez zmian.");
                bool ring=proposal.Upserts.OfType<Junction>().Any(j=>j.Roundabout?.Sections.Any(section=>section.RoadId==road.Id)==true);
                mappings.Add(new RoadStationRemap(before.Id,after.Id,0,a.Length,ids,s=>ring?s/a.Length*b.Length:b.StationAtParameter(a.ParameterAtStation(s))));
                var far=JunctionRules.Owner(map,road.Id)!=null?(RoadEnd?)null:AttachedEnd(map,source,road.Id);
                if(far.HasValue)
                {
                    var x=new RoadEndpointEditing.EndFrame(before,far.Value);var y=new RoadEndpointEditing.EndFrame(after,far.Value);
                    if(Vector3d.Between(x.Point,y.Point).Length>0.001||Vector3d.Dot(x.Tangent,y.Tangent)<0.999999)throw new ArgumentException("Konwersja przesunęłaby dalszy koniec dojazdu. Rozdziel krótkie połączenie dodatkowym odcinkiem.");
                }
            }
            var all=map.Entities.Values.Where(e=>!entities.ContainsKey(e.Id)).Concat(entities.Values).ToArray();var roads=all.OfType<Road>().ToDictionary(r=>r.Id);var geometry=proposal.Geometries.ToDictionary(p=>p.Key,p=>p.Value);
            foreach(var junction in entities.Values.OfType<Junction>())geometry[junction.Id]=JunctionGeometry.Build(junction,roads);
            int external=proposal.Upserts.OfType<Road>().Count(r=>map.Entities.ContainsKey(r.Id)&&!source.Arms.Contains(r.Id));
            var plan=new JunctionEditPlan(map,proposal.Junction,entities.Values,proposal.Deletes,$"Konwersja w rondo: {source.Arms.Count} wloty, {parameters.LaneCount} pasy obwiedni; dopasowane odcinki zewnętrzne: {external}. Automatyczne przejazdy zastąpi obwiednia. ID wlotów, pasów, połączenia i reguły pozostają. Ctrl+Z cofa całość.",geometry,mappings);
            plan.Apply(map,map.Revision);return plan;
        }
        private static RoadEnd? AttachedEnd(MapDocument map,Junction source,EntityId road)
        {
            var ends=map.Entities.Values.OfType<LaneConnection>().Select(c=>source.Arms.Contains(c.From.RoadId)&&c.To.RoadId==road?c.To:source.Arms.Contains(c.To.RoadId)&&c.From.RoadId==road?c.From:null).Where(e=>e!=null).Select(e=>e.End).Distinct().ToArray();
            return ends.Length==1?(ends[0]==RoadEnd.Start?RoadEnd.End:RoadEnd.Start):(RoadEnd?)null;
        }
    }
}
