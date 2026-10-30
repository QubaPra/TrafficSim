using System;
using System.Linq;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;

namespace TrafficSim.App
{
    public sealed partial class RoadEditingTool
    {
        public CompiledJunctionControl PickedTrafficControl
        {
            get
            {
                if(viewport?.SelectionHit is not TrafficSim.UnityAdapters.PickHit hit || hit.Kind!=TrafficSim.UnityAdapters.PickKind.Sign)return null;
                return rendering?.TrafficControlFor(hit.TargetId)??(app?.History==null?null:JunctionTraffic.Resolve(app.Document).FirstOrDefault(c=>c.Rule?.Id==hit.TargetId));
            }
        }
        public Road DocumentRoad(EntityId id)=>(Road)app.Document.Entities[id];
        public bool SetJunctionControl(EntityId approach,EntityId? lane,JunctionPriority priority,double? setback,double signOffset)
        {
            var source=SelectedJunction;if(source==null)return false;
            try
            {
                var old=source.Controls.SingleOrDefault(c=>c.Approach==approach&&c.Lane==lane);var rule=new JunctionControl(old?.Id??EntityId.New(),approach,lane,priority,setback,signOffset);var values=source.Controls.Where(c=>c.Approach!=approach||c.Lane!=lane);if(priority!=JunctionPriority.Unspecified||source.Roundabout!=null&&!lane.HasValue)values=values.Append(rule);return PublishJunctionControls(source,source.WithControls(values));
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        public void SetEqualJunctionPriority()
        {
            var source=SelectedJunction;if(source==null)return;
            try{PublishJunctionControls(source,source.WithControls(source.Arms.Where(id=>DocumentRoad(id).Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment)).Select(id=>new JunctionControl(source.Controls.FirstOrDefault(c=>c.Approach==id&&!c.Lane.HasValue)?.Id??EntityId.New(),id,null,source.Roundabout==null?JunctionPriority.RightHand:JunctionPriority.Yield))));}
            catch(ArgumentException e){Status=e.Message;}
        }
        private bool PublishJunctionControls(Junction source,Junction next)
        {
            var map=app.Document;var final=map.WithEntities(map.Entities.Values.Select(e=>e.Id==next.Id?next:e),map.Revision);var issues=new System.Collections.Generic.List<NetworkIssue>();JunctionTraffic.Resolve(final,issues);
            var error=issues.FirstOrDefault(i=>i.Entity==next.Id&&(i.Code=="StopLineOutsideApproach"||i.Code=="StopLineOnCrossing"));if(error!=null)throw new ArgumentException(error.Message);
            Cancel();app.History.Execute("Zmień pierwszeństwo i linie zatrzymania",new[]{EntityEdit.Update(next)},app.Document.Revision);Status="Zmieniono reguły wlotu. Ctrl+Z cofa zmianę.";return true;
        }
    }
}
