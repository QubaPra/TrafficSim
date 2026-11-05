using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public static class JunctionRules
    {
        public static Junction Owner(MapDocument map,EntityId road)=>map.Entities.Values.OfType<Junction>().FirstOrDefault(j=>j.OwnedRoads.Contains(road));
        public static bool IsInner(MapDocument map,EntityId road,double parameter)=>Owner(map,road) is Junction owner&&(parameter==0||owner.Roundabout?.Sections.Any(s=>s.RoadId==road)==true);
        public static void ValidateReferences(Junction junction,IReadOnlyDictionary<EntityId,Road> roads)
        {
            for(int arm=0;arm<junction.Arms.Count;arm++)
            {
                if(!roads.TryGetValue(junction.Arms[arm],out var road))throw new ArgumentException("Brakuje wlotu skrzyżowania.");
                var settings=junction.Settings.Approaches[arm];var profile=settings.Profile();
                if(road.Lanes.Count!=profile.Lanes.Count||road.Anchor!=profile.Anchor||Math.Abs(road.LateralOffset-profile.Offset)>0.001)throw new ArgumentException("Przekrój wlotu nie pasuje do ustawień.");
                var frame=new RoadEndpointEditing.EndFrame(road,RoadEnd.Start);var direction=junction.Settings.Outward(arm);var expected=junction.Settings.Start(junction.Centre,arm);
                if(Vector3d.Between(frame.Point,expected).Length>0.001||Vector3d.Dot(frame.Tangent,direction)<0.999)throw new ArgumentException("Wlot nie pasuje do geometrii skrzyżowania.");
                if(Vector3d.Between(frame.Axis.PointAt(road.Alignment.Segments.Count),(direction*settings.Length).AddTo(expected)).Length>0.001||Math.Abs(frame.Axis.Length-settings.Length)>0.001)
                    throw new ArgumentException("Długość lub zewnętrzny koniec wlotu nie pasują do ustawień.");
                for(int i=0;i<road.Lanes.Count;i++)if(road.Lanes[i].Kind!=profile.Lanes[i].Kind||(road.Lanes[i].IsMotorLane&&road.Lanes[i].Direction!=profile.Lanes[i].Direction)||Math.Abs(frame.Section.Widths[i]-profile.Lanes[i].WidthMetres.Value.Value)>0.001)
                    throw new ArgumentException("Kierunki lub szerokości wlotu nie pasują do ustawień.");
            }
            foreach(var control in junction.Controls){var road=roads[control.Approach];if(control.Lane.HasValue&&!road.Lanes.Any(l=>l.Id==control.Lane.Value&&l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment))throw new ArgumentException("Reguła pierwszeństwa wskazuje usunięty lub niewjazdowy pas. Usuń nadpisanie przed zmianą przekroju.");}
            if(junction.Roundabout!=null){RoundaboutGenerator.ValidateReferences(junction,roads);return;}
            var pairs=new HashSet<(EntityId,EntityId)>();
            foreach(var m in junction.Movements)
            {
                if(!pairs.Add((m.From.LaneId,m.To.LaneId)))throw new ArgumentException("Powtórzony ruch między tymi samymi pasami.");
                if(!junction.Arms.Contains(m.From.RoadId)||!junction.Arms.Contains(m.To.RoadId)||m.From.RoadId==m.To.RoadId||m.From.End!=RoadEnd.Start||m.To.End!=RoadEnd.Start)throw new ArgumentException("Ruch odwołuje się do niepoprawnego wlotu.");
                var from=roads[m.From.RoadId].Lanes.FirstOrDefault(l=>l.Id==m.From.LaneId);var to=roads[m.To.RoadId].Lanes.FirstOrDefault(l=>l.Id==m.To.LaneId);
                if(from==null||to==null||!from.IsMotorLane||!to.IsMotorLane||from.Direction!=LaneDirection.AgainstAlignment||to.Direction!=LaneDirection.AlongAlignment||(from.Access&to.Access)==VehicleAccess.None)
                    throw new ArgumentException("Ruch ma niezgodne pasy lub kierunki.");
                var incoming=junction.Settings.Outward(junction.Arms.ToList().IndexOf(m.From.RoadId))*-1;var outgoing=junction.Settings.Outward(junction.Arms.ToList().IndexOf(m.To.RoadId));
                var expected=Vector3d.Dot(incoming,outgoing)>Math.Cos(Math.PI/6)?JunctionTurn.Straight:incoming.X*outgoing.Z-incoming.Z*outgoing.X>0?JunctionTurn.Left:JunctionTurn.Right;
                if(m.Turn!=expected)throw new ArgumentException("Rodzaj skrętu nie pasuje do wlotów.");
            }
        }
        public static void ValidateOwnedEdits(MapDocument map,IEnumerable<Road> updates)
        {
            foreach(var road in updates)
                if(map.Entities.TryGetValue(road.Id,out var old)&&!ReferenceEquals(old,road)&&Owner(map,road.Id)!=null)
                    throw new ArgumentException("Wlot należy do skrzyżowania. Edytuj parametry skrzyżowania; rozbudowę drogi rozpocznij od jego zewnętrznego zaczepu lub C.");
        }
        private static Bounds3 Bounds(Junction junction,bool approaches)
        {double size=junction.Settings.Approaches.Max(a=>a.Distance+Math.Abs(a.OffsetX)+Math.Abs(a.OffsetZ)+(approaches?a.Length:0))+junction.Settings.HalfWidth;var c=junction.Centre;return new Bounds3(new WorldPoint(c.X-size,c.Y-0.2,c.Z-size),new WorldPoint(c.X+size,c.Y+0.2,c.Z+size));}
        public static void ValidatePlacement(MapDocument map,Junction junction,IReadOnlyList<Road> roads,JunctionGeometry geometry,Junction previous,RoadSpatialIndex spatial=null,bool preserveAttachments=false)
        {
            if(previous!=null)
            {
                if(!preserveAttachments&&(map.Entities.Values.OfType<LaneConnection>().Any(c=>previous.Arms.Contains(c.From.RoadId)||previous.Arms.Contains(c.To.RoadId))||map.Entities.Values.OfType<SpeedLimit>().Any(r=>previous.Arms.Contains(r.RoadId))))
                    throw new ArgumentException("Węzeł ma podłączone drogi lub reguły. Użyj edycji wlotów, która przebudowuje zależne połączenia w jednej transakcji.");
                if(preserveAttachments)
                {
                    var changed=roads.ToDictionary(r=>r.Id);
                    foreach(var c in map.Entities.Values.OfType<LaneConnection>())foreach(var end in new[]{c.From,c.To}.Where(e=>previous.Arms.Contains(e.RoadId)))
                    {
                        if(!changed.TryGetValue(end.RoadId,out var next))throw new ArgumentException("Zmiana usuwa podłączony wlot.");
                        var oldFrame=new RoadEndpointEditing.EndFrame((Road)map.Entities[end.RoadId],end.End);var frame=new RoadEndpointEditing.EndFrame(next,end.End);
                        if(Vector3d.Between(oldFrame.Port(end.LaneId),frame.Port(end.LaneId)).Length>0.001||Vector3d.Dot(oldFrame.Tangent,frame.Tangent)<0.999999||Math.Abs(oldFrame.Section.Widths[oldFrame.Index(end.LaneId)]-frame.Section.Widths[frame.Index(end.LaneId)])>0.001)
                            throw new ArgumentException("Zmiana przesunęłaby istniejące połączenie innego wlotu.");
                    }
                    foreach(var rule in map.Entities.Values.OfType<SpeedLimit>().Where(r=>previous.Arms.Contains(r.RoadId)))
                    {
                        var old=(Road)map.Entities[rule.RoadId];var next=changed[old.Id];
                        var a=AlignmentTable.Build(old.Alignment,old.Elevation);var b=AlignmentTable.Build(next.Alignment,next.Elevation);
                        if(rule.StationMetres>b.Length||Vector3d.Between(a.PointAt(a.ParameterAtStation(rule.StationMetres)),b.PointAt(b.ParameterAtStation(rule.StationMetres))).Length>0.001)
                            throw new ArgumentException("Zmiana przesunęłaby zakotwiczoną regułę. Najpierw zmień jej położenie.");
                    }
                }
            }
            var proposed=new List<(WorldPoint[] points,int[] triangles)> { (geometry.Vertices.ToArray(),geometry.Triangles.ToArray()) };
            foreach(var road in roads){var g=RoadGeometry.Build(road);proposed.Add((g.Vertices.Select(v=>v.Position).ToArray(),g.SurfaceTriangles.ToArray()));}
            spatial=spatial??new RoadSpatialIndex();spatial.Synchronize(map);var nearby=new HashSet<EntityId>();spatial.Index.Query(Bounds(junction,true),nearby);
            var dockRoads=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);foreach(var road in roads)dockRoads[road.Id]=road;
            foreach(var existing in nearby.Where(id=>previous==null||!previous.OwnedRoads.Contains(id)).Select(id=>(Road)map.Entities[id]))
            {
                var g=RoadGeometry.Build(existing);var points=g.Vertices.Select(v=>v.Position).ToArray();
                if(proposed.Any(p=>JunctionGeometry.Overlap(p.points,p.triangles,points,g.SurfaceTriangles,RoundaboutGeometry.DockingAreas(junction,dockRoads,existing))))throw new ArgumentException("Skrzyżowanie nakłada się na istniejącą drogę. Wstaw je w wolnym miejscu i użyj zewnętrznych zaczepów.");
            }
            var all=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);
            foreach(var existing in map.Entities.Values.OfType<Junction>().Where(j=>(previous==null||j.Id!=previous.Id)&&Bounds(j,false).Intersects(Bounds(junction,true))))
            {
                var g=JunctionGeometry.Build(existing,all);var windows=existing.Arms.SelectMany(id=>RoundaboutGeometry.DockingAreas(junction,dockRoads,dockRoads[id])).Concat(junction.Arms.SelectMany(id=>RoundaboutGeometry.DockingAreas(existing,dockRoads,dockRoads[id]))).ToArray();
                if(proposed.Any(p=>JunctionGeometry.Overlap(p.points,p.triangles,g.Vertices,g.Triangles,windows)))throw new ArgumentException("Skrzyżowania nakładają się na tej wysokości.");
            }
        }
        public static void ValidateRoadEdits(MapDocument map,IReadOnlyList<Road> updates)
        {
            ValidateOwnedEdits(map,updates);if(!map.Entities.Values.OfType<Junction>().Any())return;
            var all=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);
            var changed=updates.Select(r=>(road:r,geometry:RoadGeometry.Build(r))).ToArray();
            foreach(var junction in map.Entities.Values.OfType<Junction>().Where(j=>changed.Any(r=>r.geometry.Bounds.Intersects(Bounds(j,true)))))
            {
                var patch=JunctionGeometry.Build(junction,all);var surfaces=new List<(WorldPoint[] points,IReadOnlyList<int> triangles)>{(patch.Vertices.ToArray(),patch.Triangles)};
                foreach(var arm in junction.Arms){var g=RoadGeometry.Build(all[arm]);surfaces.Add((g.Vertices.Select(v=>v.Position).ToArray(),g.SurfaceTriangles));}
                foreach(var item in changed.Where(r=>!junction.Arms.Contains(r.road.Id)&&r.geometry.Bounds.Intersects(Bounds(junction,true))))
                {var g=item.geometry;var points=g.Vertices.Select(v=>v.Position).ToArray();if(surfaces.Any(s=>JunctionGeometry.Overlap(points,g.SurfaceTriangles,s.points,s.triangles,RoundaboutGeometry.DockingAreas(junction,all,item.road))))throw new ArgumentException("Droga przecina istniejący węzeł. Zakończ budowaną drogę wewnątrz placu lub użyj wolnego zewnętrznego zaczepu.");}
            }
        }
    }
}
