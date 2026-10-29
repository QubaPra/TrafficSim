using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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
        public static JunctionEditPlan Plan(MapDocument map,Junction source,RoundaboutSettings parameters,bool assist=false,CancellationToken cancellation=default)
        {
            cancellation.ThrowIfCancellationRequested();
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
            JunctionEditPlan Build(JunctionSettings candidate)
            {
                cancellation.ThrowIfCancellationRequested();var circle=JunctionIsland.Create(JunctionIslandKind.Raised,JunctionIslandShape.Circle,parameters.IslandRadius*2);
                if(!parameters.Shape.IsCircle)circle=circle.With(contour:new RoundaboutCurve(parameters.IslandRadius,parameters.Shape).IslandContour(0));
                var layout=new RoundaboutLayout(circle.Id,EntityId.New(),Array.Empty<RoundaboutSection>());
                var seed=new Junction(source.Id,source.Centre,candidate,source.Arms,Array.Empty<JunctionMovement>(),islands:source.Islands.Append(circle),roundabout:layout,controls:source.Controls);
                return JunctionEditing.Rebuild(map,source,candidate,authoring:seed);
            }
            JunctionEditPlan proposal;
            try{proposal=Build(settings);}
            catch(ArgumentException)when(assist)
            {
                var physical=settings.Approaches.Select((a,i)=>{var p=settings.Start(source.Centre,i);return(index:i,angle:Math.Atan2(p.Z-source.Centre.Z,p.X-source.Centre.X));}).OrderBy(p=>p.angle).ToArray();
                JunctionSettings Aligned(bool spread)
                {
                    double step=2*Math.PI/physical.Length;double phase=Math.Atan2(physical.Select((p,i)=>Math.Sin(p.angle-i*step)).Sum(),physical.Select((p,i)=>Math.Cos(p.angle-i*step)).Sum());var list=settings.Approaches.ToArray();
                    for(int k=0;k<physical.Length;k++)
                    {
                        int i=physical[k].index;var original=settings.Approaches[i];var point=settings.Start(source.Centre,i);double angle=spread?phase+k*step:physical[k].angle;double distance=Vector3d.Between(source.Centre,point).HorizontalLength;
                        if(spread)distance=Math.Max(distance,Math.Max(parameters.OuterRadius+12,2.1*parameters.OuterRadius));
                        double local=angle-yaw;list[i]=original.With(angle:local*180/Math.PI,distance:Math.Max(8,Math.Min(200,distance)),offsetX:Math.Cos(local)*(distance-Math.Max(8,Math.Min(200,distance))),offsetZ:Math.Sin(local)*(distance-Math.Max(8,Math.Min(200,distance))));
                    }
                    return settings.WithApproaches(list);
                }
                try{proposal=Build(Aligned(false));}
                catch(ArgumentException){proposal=Build(Aligned(true));}
            }
            cancellation.ThrowIfCancellationRequested();
            if(proposal.Deletes.Count!=0)throw new ArgumentException("Konwersja usunęłaby istniejące połączenie lub regułę. Popraw ograniczenia przed ponowieniem podglądu.");
            var entities=proposal.Upserts.ToDictionary(e=>e.Id);var mappings=new List<RoadStationRemap>();
            foreach(var road in proposal.Upserts.OfType<Road>().Where(r=>map.Entities.ContainsKey(r.Id)))
            {
                var before=(Road)map.Entities[road.Id];var after=road;
                if(source.Arms.Contains(road.Id))
                {
                    if(!before.Lanes.Select(l=>l.Id).SequenceEqual(road.Lanes.Select(l=>l.Id))||before.Lanes.Any(l=>l.WidthProfile!=null))throw new ArgumentException("Niestandardowy przekrój wlotu wymaga osobnego przejścia profilu przed konwersją.");
                    var lanes=road.Lanes.Select(l=>{var old=before.Lanes.Single(a=>a.Id==l.Id);return new Lane(l.Id,l.Direction,old.WidthMetres,old.Kind,old.Access,l.RightMarking,l.Turns,carriageway:old.Carriageway);}).ToArray();
                    after=new Road(road.Id,before.Name,road.Alignment,lanes,road.Elevation,road.Anchor,road.LateralOffset,road.LeftMarking,before.LaneRelations,before.Physical);entities[road.Id]=after;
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
            int rotated=Enumerable.Range(0,source.Arms.Count).Count(i=>Vector3d.Dot(source.Settings.Outward(i),proposal.Junction.Settings.Outward(i))<0.999999);
            var plan=new JunctionEditPlan(map,proposal.Junction,entities.Values,proposal.Deletes,$"Konwersja w rondo: {source.Arms.Count} wloty, {parameters.LaneCount} pasy obwiedni; dopasowane odcinki zewnętrzne: {external}; zmienione kierunki wlotów: {rotated}. Automatyczne przejazdy zastąpi obwiednia. Wyspa zachowuje wybrany rozmiar. ID wlotów, pasów, połączenia i reguły pozostają. Ctrl+Z cofa całość.",geometry,mappings);
            plan.Apply(map,map.Revision);return plan;
        }
        private static RoadEnd? AttachedEnd(MapDocument map,Junction source,EntityId road)
        {
            var ends=map.Entities.Values.OfType<LaneConnection>().Select(c=>source.Arms.Contains(c.From.RoadId)&&c.To.RoadId==road?c.To:source.Arms.Contains(c.To.RoadId)&&c.From.RoadId==road?c.From:null).Where(e=>e!=null).Select(e=>e.End).Distinct().ToArray();
            return ends.Length==1?(ends[0]==RoadEnd.Start?RoadEnd.End:RoadEnd.Start):(RoadEnd?)null;
        }
    }
}
