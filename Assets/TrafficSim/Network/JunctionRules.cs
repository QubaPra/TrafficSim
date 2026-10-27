using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public static class JunctionRules
    {
        public static TJunction Owner(MapDocument map,EntityId road)=>map.Entities.Values.OfType<TJunction>().FirstOrDefault(j=>j.Arms.Contains(road));
        public static bool IsInner(MapDocument map,EntityId road,double parameter)=>parameter==0&&Owner(map,road)!=null;
        public static void ValidateReferences(TJunction junction,IReadOnlyDictionary<EntityId,Road> roads)
        {
            int n=junction.Settings.LanesPerDirection;
            for(int arm=0;arm<3;arm++)
            {
                if(!roads.TryGetValue(junction.Arms[arm],out var road))throw new ArgumentException("Brakuje wlotu skrzyżowania.");
                if(road.Lanes.Count!=2*n+2||road.Lanes[0].Kind!=LaneKind.Shoulder||road.Lanes.Last().Kind!=LaneKind.Shoulder)throw new ArgumentException("Wlot nie pasuje do przekroju T.");
                var frame=new RoadEndpointEditing.EndFrame(road,RoadEnd.Start);var direction=junction.Settings.Outward(arm);var expected=(direction*junction.Settings.Radius).AddTo(junction.Centre);
                if(Vector3d.Between(frame.Point,expected).Length>0.001||Vector3d.Dot(frame.Tangent,direction)<0.999)throw new ArgumentException("Wlot nie pasuje do geometrii T; użyj panelu skrzyżowania.");
                for(int i=1;i<=2*n;i++)if(!road.Lanes[i].IsMotorLane||road.Lanes[i].Direction!=(i<=n?LaneDirection.AgainstAlignment:LaneDirection.AlongAlignment)||Math.Abs(frame.Section.Widths[i]-junction.Settings.LaneWidth)>0.001)
                    throw new ArgumentException("Kierunki lub szerokości wlotu nie pasują do skrzyżowania.");
            }
            var pairs=new HashSet<(EntityId,EntityId)>();
            foreach(var m in junction.Movements)
            {
                if(!pairs.Add((m.From.LaneId,m.To.LaneId)))throw new ArgumentException("Powtórzony ruch między tymi samymi pasami.");
                if(!junction.Arms.Contains(m.From.RoadId)||!junction.Arms.Contains(m.To.RoadId)||m.From.RoadId==m.To.RoadId||m.From.End!=RoadEnd.Start||m.To.End!=RoadEnd.Start)throw new ArgumentException("Ruch odwołuje się do niepoprawnego wlotu.");
                var from=roads[m.From.RoadId].Lanes.FirstOrDefault(l=>l.Id==m.From.LaneId);var to=roads[m.To.RoadId].Lanes.FirstOrDefault(l=>l.Id==m.To.LaneId);
                if(from==null||to==null||!from.IsMotorLane||!to.IsMotorLane||from.Direction!=LaneDirection.AgainstAlignment||to.Direction!=LaneDirection.AlongAlignment||(from.Access&to.Access)==VehicleAccess.None)
                    throw new ArgumentException("Ruch ma niezgodne pasy lub kierunki.");
                var incoming=junction.Settings.Outward(junction.Arms.ToList().IndexOf(m.From.RoadId))*-1;var outgoing=junction.Settings.Outward(junction.Arms.ToList().IndexOf(m.To.RoadId));
                var expected=Vector3d.Dot(incoming,outgoing)>0.99?JunctionTurn.Straight:incoming.X*outgoing.Z-incoming.Z*outgoing.X>0?JunctionTurn.Left:JunctionTurn.Right;
                if(m.Turn!=expected)throw new ArgumentException("Rodzaj skrętu nie pasuje do wlotów.");
            }
        }
        public static void ValidateOwnedEdits(MapDocument map,IEnumerable<Road> updates)
        {
            foreach(var road in updates)
                if(map.Entities.TryGetValue(road.Id,out var old)&&!ReferenceEquals(old,road)&&Owner(map,road.Id)!=null)
                    throw new ArgumentException("Wlot należy do T. Edytuj parametry skrzyżowania; rozbudowę drogi rozpocznij od jego zewnętrznego zaczepu lub C.");
        }
        private static Bounds3 Bounds(TJunction junction,bool approaches)
        {double size=junction.Settings.Radius+junction.Settings.HalfWidth+(approaches?junction.Settings.ApproachLength:0);var c=junction.Centre;return new Bounds3(new WorldPoint(c.X-size,c.Y-0.2,c.Z-size),new WorldPoint(c.X+size,c.Y+0.2,c.Z+size));}
        public static void ValidatePlacement(MapDocument map,TJunction junction,IReadOnlyList<Road> roads,JunctionGeometry geometry,TJunction previous,RoadSpatialIndex spatial=null)
        {
            if(previous!=null)
            {
                if(map.Entities.Values.OfType<LaneConnection>().Any(c=>previous.Arms.Contains(c.From.RoadId)||previous.Arms.Contains(c.To.RoadId))||map.Entities.Values.OfType<SpeedLimit>().Any(r=>previous.Arms.Contains(r.RoadId)))
                    throw new ArgumentException("T ma podłączone drogi lub reguły. W tym kroku parametry geometrii można zmieniać przed ich podłączeniem.");
            }
            var proposed=new List<(WorldPoint[] points,int[] triangles)> { (geometry.Outline.ToArray(),geometry.Triangles.ToArray()) };
            foreach(var road in roads){var g=RoadGeometry.Build(road);proposed.Add((g.Vertices.Select(v=>v.Position).ToArray(),g.SurfaceTriangles.ToArray()));}
            spatial=spatial??new RoadSpatialIndex();spatial.Synchronize(map);var nearby=new HashSet<EntityId>();spatial.Index.Query(Bounds(junction,true),nearby);
            foreach(var existing in nearby.Where(id=>previous==null||!previous.Arms.Contains(id)).Select(id=>(Road)map.Entities[id]))
            {
                var g=RoadGeometry.Build(existing);var points=g.Vertices.Select(v=>v.Position).ToArray();
                if(proposed.Any(p=>JunctionGeometry.Overlap(p.points,p.triangles,points,g.SurfaceTriangles)))throw new ArgumentException("Skrzyżowanie nakłada się na istniejącą drogę. Wstaw je w wolnym miejscu i użyj zewnętrznych zaczepów.");
            }
            var all=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);
            foreach(var existing in map.Entities.Values.OfType<TJunction>().Where(j=>(previous==null||j.Id!=previous.Id)&&Bounds(j,false).Intersects(Bounds(junction,true))))
            {var g=JunctionGeometry.Build(existing,all);if(proposed.Any(p=>JunctionGeometry.Overlap(p.points,p.triangles,g.Outline,g.Triangles)))throw new ArgumentException("Skrzyżowania nakładają się na tej wysokości.");}
        }
        public static void ValidateRoadEdits(MapDocument map,IReadOnlyList<Road> updates)
        {
            ValidateOwnedEdits(map,updates);if(!map.Entities.Values.OfType<TJunction>().Any())return;
            var all=map.Entities.Values.OfType<Road>().ToDictionary(r=>r.Id);
            var changed=updates.Select(r=>(road:r,geometry:RoadGeometry.Build(r))).ToArray();
            foreach(var junction in map.Entities.Values.OfType<TJunction>().Where(j=>changed.Any(r=>r.geometry.Bounds.Intersects(Bounds(j,true)))))
            {
                var patch=JunctionGeometry.Build(junction,all);var surfaces=new List<(WorldPoint[] points,IReadOnlyList<int> triangles)>{(patch.Outline.ToArray(),patch.Triangles)};
                foreach(var arm in junction.Arms){var g=RoadGeometry.Build(all[arm]);surfaces.Add((g.Vertices.Select(v=>v.Position).ToArray(),g.SurfaceTriangles));}
                foreach(var item in changed.Where(r=>!junction.Arms.Contains(r.road.Id)&&r.geometry.Bounds.Intersects(Bounds(junction,true))))
                {var g=item.geometry;var points=g.Vertices.Select(v=>v.Position).ToArray();if(surfaces.Any(s=>JunctionGeometry.Overlap(points,g.SurfaceTriangles,s.points,s.triangles)))throw new ArgumentException("Droga przecina gotowe T. Użyj wolnego zewnętrznego zaczepu.");}
            }
        }
    }
}
