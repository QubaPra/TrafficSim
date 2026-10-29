using System;
using System.Linq;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;

namespace TrafficSim.App
{
    public sealed partial class RoadEditingTool
    {
        public TrafficBoundary PickedBoundary=>viewport!=null&&viewport.SelectionHit?.Kind==PickKind.Boundary&&app.Document.Entities.TryGetValue(viewport.SelectionHit.Value.TargetId,out var e)?e as TrafficBoundary:null;
        public TrafficBoundary[] RoadBoundaries=>app!=null&&CrossingRoad!=null?app.Document.Entities.Values.OfType<TrafficBoundary>().Where(b=>b.RoadId==CrossingRoad.Id).ToArray():Array.Empty<TrafficBoundary>();
        public BoundaryGeometry InspectBoundary(RoadEnd end)
        {var road=CrossingRoad;if(road==null)return null;var b=RoadBoundaries.SingleOrDefault(b=>b.End==end)??new TrafficBoundary(EntityId.New(),road.Id,end,"Punkt",0,0);return TrafficBoundaries.Describe(app.Document,b);}
        public void AddBoundary(RoadEnd end)
        {
            if(CrossingRoad==null)return;var existing=RoadBoundaries.SingleOrDefault(b=>b.End==end);if(existing!=null){SelectBoundary(existing);return;}
            var g=InspectBoundary(end);var boundary=new TrafficBoundary(EntityId.New(),CrossingRoad.Id,end,"Punkt "+(app.Document.Entities.Values.OfType<TrafficBoundary>().Count()+1),g.Sources.Count>0?1:0,g.Destinations.Count>0?1:0);ChangeBoundary(boundary,true);
        }
        public void SelectBoundary(TrafficBoundary boundary)
        {var g=TrafficBoundaries.Describe(app.Document,boundary);viewport.SelectHit(new PickHit(boundary.RoadId,null,PickKind.Boundary,g.Frame.Point,boundary.Id),g.Frame.Point,false);}
        public bool ChangeBoundary(TrafficBoundary boundary,bool create=false)
        {
            try
            {
                var g=TrafficBoundaries.Describe(app.Document,boundary);if(!g.Valid)throw new ArgumentException(g.Error);Cancel();app.History.Execute(create?"Dodaj punkt ruchu":"Zmień punkt ruchu",new[]{create?EntityEdit.Create(boundary):EntityEdit.Update(boundary)},app.Document.Revision);SelectBoundary(boundary);Status="Zapisano punkt ruchu i wagi względne. Ctrl+Z cofa zmianę.";return true;
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        public void RemoveBoundary(EntityId id)
        {if(!app.Document.Entities.TryGetValue(id,out var e)||!(e is TrafficBoundary))return;Cancel();app.History.Execute("Usuń punkt ruchu",new[]{EntityEdit.Delete(id)},app.Document.Revision);Status="Usunięto punkt ruchu. Droga pozostaje; Ctrl+Z przywraca punkt.";}
    }
}
