using System;
using System.Linq;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;

namespace TrafficSim.App
{
    public sealed partial class RoadEditingTool
    {
        private EntityId? activeCrossing;
        public Road CrossingRoad=>Mode==RoadToolMode.Select&&SelectedRoads.Count==1&&JunctionRules.Owner(app.Document,SelectedRoads[0].Id)==null?SelectedRoads[0]:null;
        public PedestrianCrossing PickedCrossing=>viewport.SelectionHit?.Kind==PickKind.Crossing?rendering?.CrossingFor(viewport.SelectionHit.Value.TargetId)??(activeCrossing.HasValue&&app.Document.Entities.TryGetValue(activeCrossing.Value,out var e)&&e is PedestrianCrossing c&&c.RoadId==viewport.SelectionHit.Value.OwnerId?c:null):null;
        public PedestrianCrossing[] RoadCrossings=>CrossingRoad==null?Array.Empty<PedestrianCrossing>():app.Document.Entities.Values.OfType<PedestrianCrossing>().Where(c=>c.RoadId==CrossingRoad.Id).OrderBy(c=>c.Station).ToArray();
        public void SetActiveCrossing(EntityId? id){activeCrossing=id;}
        public EntityId? AddCrossing(EntityId? approach,double distance)
        {
            try
            {
                Road road=CrossingRoad;double station=SpeedPlacementStation;if(SelectedJunction is Junction node){if(!approach.HasValue||!node.Arms.Contains(approach.Value))throw new ArgumentException("Wybierz wlot.");var at=PedestrianCrossings.Approach(app.Document,node,approach.Value,distance);road=at.road;station=at.station;}
                if(road==null)return null;var crossing=new PedestrianCrossing(EntityId.New(),road.Id,station,4,road.Lanes.Any(l=>l.Kind==LaneKind.Median));return ChangeCrossing(crossing,true)?crossing.Id:(EntityId?)null;
            }
            catch(ArgumentException e){Status=e.Message;return null;}
        }
        public bool ChangeCrossing(PedestrianCrossing crossing,bool create=false)
        {
            try
            {
                var document=app.Document;if(!create&&!document.Entities.ContainsKey(crossing.Id))throw new ArgumentException("Przejście już nie istnieje.");if(!document.Entities.TryGetValue(crossing.RoadId,out var entity)||!(entity is Road road))throw new ArgumentException("Droga już nie istnieje.");
                var next=document.WithEntities(document.Entities.Values.Where(e=>e.Id!=crossing.Id).Append(crossing),document.Revision);var geometry=PedestrianCrossings.Analyze(next,scope:new[]{road.Id}.ToHashSet()).Single(c=>c.Crossing.Id==crossing.Id);
                var controls=JunctionTraffic.Resolve(next);if(controls.Any(c=>c.HasLine&&c.Rule?.StopSetback.HasValue==true&&c.StopRoad==road.Id&&Math.Abs(c.StopStation-crossing.Station)<crossing.Width/2+0.25))throw new ArgumentException("Przejście pokrywa ręczną linię zatrzymania. Odsuń linię lub przejście.");
                Cancel();app.History.Execute(create?"Dodaj przejście":"Zmień przejście",new[]{create?EntityEdit.Create(crossing):EntityEdit.Update(crossing)},app.Document.Revision);var point=geometry.Axis.PointAt(geometry.Axis.ParameterAtStation(crossing.Station));viewport.SelectHit(new PickHit(road.Id,null,PickKind.Crossing,point,crossing.Id),point,false);activeCrossing=crossing.Id;Status="Przejście zapisane. Ctrl+Z cofa zmianę.";return true;
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        public void RemoveCrossing(EntityId id)
        {if(!app.Document.Entities.TryGetValue(id,out var e)||!(e is PedestrianCrossing))return;Cancel();app.History.Execute("Usuń przejście",TrafficSignals.DependentDeletes(app.Document,new[]{id}).Select(EntityEdit.Delete),app.Document.Revision);activeCrossing=null;Status="Usunięto przejście. Ctrl+Z przywraca całość.";}
    }
}
