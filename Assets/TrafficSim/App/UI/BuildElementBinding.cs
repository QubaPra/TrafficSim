using System;
using System.Linq;
using System.Collections.Generic;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Commands;
using TrafficSim.UnityAdapters;
using UnityEngine;
using UnityEngine.UIElements;
using EntityId=TrafficSim.Core.EntityId;
namespace TrafficSim.App
{
    internal sealed partial class BuildWorkspaceProperties
    {
        private MapEntity observedElement;
        private bool planningElement;
        private MapDocument plannedElementMap, cachedElementMap, cachedElementSource;
        private string cachedElementKey;
        private WorldPoint cachedElementPoint;
        private MapDocument PreviewElement(PickHit? hit,WorldPoint point)
        {
            var key=$"{hit?.OwnerId}:{hit?.TargetId}:{draft.Page}:{draft.Id}:{draft.End}:{draft.Speed}:{draft.Pedestrian}:{draft.Signal}:{draft.Group}:{draft.ArrowPresent}:{draft.ArrowOn}:{draft.WithSignal}:{draft.CrossingWidth}:{draft.Weight}";
            if(ReferenceEquals(cachedElementSource,app.Document)&&key==cachedElementKey&&Vector3d.Between(cachedElementPoint,point).Length<.05)return cachedElementMap;
            cachedElementSource=app.Document;cachedElementKey=key;cachedElementPoint=point;
            planningElement=true;plannedElementMap=null;
            try { PlaceElement(hit,point);cachedElementMap=plannedElementMap;return cachedElementMap; }
            finally { planningElement=false; }
        }
        private void CaptureElementPreview(IEnumerable<MapEntity> values)
        {
            var list=values.ToArray();var ids=list.Select(v=>v.Id).ToHashSet();
            // Keep dependencies for the same resolvers used by committed objects; render only the proposed elements.
            plannedElementMap=app.Document.WithEntities(app.Document.Entities.Values.Where(v=>!ids.Contains(v.Id)).Concat(list),app.Document.Revision);
        }
        private JunctionControl observedControl;
        private bool IsElementPage=>draft!=null && draft.Page!="segments" && draft.Page!="junctions";
        private MapEntity PickedEntity=>tool.PickedAreaSign as MapEntity??tool.PickedSpeedSign as MapEntity??tool.PickedCrossing??(MapEntity)tool.PickedSignal??tool.PickedBoundary;
        public string PickedElementTemplate()
        {
            if(tool.ElementPlacement!=null)return null;
            if(tool.PickedAreaSign is RoadSign board)return board.Kind==RoadSignKind.BuiltUp?"built-up":board.Kind==RoadSignKind.Expressway?"expressway":"motorway";
            if(tool.PickedSpeedSign!=null)return "speed";
            if(tool.PickedCrossing!=null)return "crossing";
            if(tool.PickedSignal is SignalHead signal)return signal.Kind==SignalKind.Vehicle?"vehicle-signal":"pedestrian-signal";
            if(tool.PickedBoundary!=null)return "spawn";
            var control=tool.PickedTrafficControl;
            return control==null?null:control.Priority==JunctionPriority.Stop?"stop":control.Priority==JunctionPriority.Priority?"priority":"yield";
        }
        public void BeginElementBuild()
        {
            tool.SetMode(RoadToolMode.Select);tool.ClearElementSelection();observedElement=null;observedControl=null;bindingError="";
            tool.ElementPlacement=PlaceElement;tool.ElementPreview=PreviewElement;cachedElementSource=null;
        }
        private SignalAspect Aspect=>draft.Signal=="green"?SignalAspect.Green:draft.Signal=="yellow"?SignalAspect.Yellow:draft.Signal=="redYellow"?SignalAspect.RedYellow:draft.Signal=="off"?SignalAspect.Off:SignalAspect.Red;
        private EntityId? GroupId=>string.IsNullOrEmpty(draft.Group)?(EntityId?)null:tool.SignalGroups.FirstOrDefault(g=>g.Id.ToString()==draft.Group)?.Id;
        private void SaveElements(IEnumerable<MapEntity> values,IEnumerable<EntityId> removed=null,MapDocument basis=null)
        {
            var list=values.ToArray();var deletes=(removed??Array.Empty<EntityId>()).ToHashSet();var ids=list.Select(e=>e.Id).ToHashSet();
            var source=basis??app.Document;
            var next=source.WithEntities(source.Entities.Values.Where(e=>!ids.Contains(e.Id)&&!deletes.Contains(e.Id)).Concat(list),app.Document.Revision);
            foreach(var crossing in list.OfType<PedestrianCrossing>())PedestrianCrossings.Analyze(next,scope:new[]{crossing.RoadId}.ToHashSet());
            TrafficSignals.Resolve(next);
            foreach(var boundary in list.OfType<TrafficBoundary>()){var g=TrafficBoundaries.Describe(next,boundary);if(!g.Valid)throw new ArgumentException(g.Error);}
            if(planningElement){plannedElementMap=next;return;}
            app.History.Execute("Zmień elementy organizacji ruchu",app.Document.Entities.Keys.Where(id=>!next.Entities.ContainsKey(id)).Select(EntityEdit.Delete).Concat(next.Entities.Values.Where(e=>!app.Document.Entities.TryGetValue(e.Id,out var old)||!ReferenceEquals(e,old)).Select(e=>app.Document.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e))),app.Document.Revision);
        }
        private List<MapEntity> CrossingValues(PedestrianCrossing crossing,MapDocument basis=null)
        {
            var values=new List<MapEntity>{crossing};
            var source=basis??app.Document;
            var next=source.WithEntities(source.Entities.Values.Where(e=>e.Id!=crossing.Id).Append(crossing),app.Document.Revision);
            int stages=PedestrianCrossings.Analyze(next,scope:new[]{crossing.RoadId}.ToHashSet()).Single(g=>g.Crossing.Id==crossing.Id).Stages.Count;
            if(draft.WithSignal)for(int i=0;i<stages;i++)if(!tool.SignalHeads.Any(h=>h.Kind==SignalKind.Pedestrian&&h.Target==crossing.Id&&h.Stage==i))values.Add(new SignalHead(EntityId.New(),SignalKind.Pedestrian,crossing.Id,i));
            return values;
        }
        private void PlaceElement(PickHit? hit,WorldPoint point)
        {
            try
            {
                if(!hit.HasValue)throw new ArgumentException("Wskaż drogę, wlot albo przejście.");
                var owner=app.Document.Entities.TryGetValue(hit.Value.OwnerId,out var entity)?entity:null;
                var road=owner as Road;var node=owner as Junction??(road==null?null:JunctionRules.Owner(app.Document,road.Id));
                EntityId Arm(){if(node==null)throw new ArgumentException("Wskaż wlot skrzyżowania.");return road!=null&&node.Arms.Contains(road.Id)?road.Id:node.Arms.OrderBy(id=>Vector3d.Between(node.Settings.Start(node.Centre,node.Arms.ToList().IndexOf(id)),point).Length).First();}
                if(draft.Page=="signs" && (draft.Id=="priority"||draft.Id=="yield"||draft.Id=="stop"))
                {
                    if(node?.Roundabout!=null)throw new ArgumentException("Znaki ronda będą ustawiane na podłączonych odcinkach w kolejnym kroku.");
                    var arm=Arm();
                    var priority=draft.Id=="stop"?JunctionPriority.Stop:draft.Id=="yield"?JunctionPriority.Yield:draft.End?JunctionPriority.Unspecified:JunctionPriority.Priority;
                    if(planningElement)
                    {
                        var old=node.Controls.SingleOrDefault(c=>c.Approach==arm&&!c.Lane.HasValue);
                        var control=new JunctionControl(old?.Id??EntityId.New(),arm,null,priority);
                        var controls=node.Controls.Where(c=>c.Approach!=arm||c.Lane.HasValue);
                        if(priority!=JunctionPriority.Unspecified||node.Roundabout!=null)controls=controls.Append(control);
                        CaptureElementPreview(new[]{node.WithControls(controls)});return;
                    }
                    tool.SelectElement(new PickHit(node.Id,null,PickKind.Junction,point,node.Id));
                    if(!tool.SetJunctionControl(arm,null,priority,null,0))throw new ArgumentException(tool.Status);
                    var rule=tool.SelectedJunction?.Controls.SingleOrDefault(c=>c.Approach==arm&&!c.Lane.HasValue);
                    tool.ElementPlacement=null;if(rule!=null)tool.SelectElement(new PickHit(node.Id,null,PickKind.Sign,point,rule.Id));observedControl=null;TickElements();Render();return;
                }
                MapEntity placed=null;EntityId ownerId=hit.Value.OwnerId;PickKind kind=PickKind.Object;
                if(draft.Page=="signals")
                {
                    var target=draft.Pedestrian?(hit.Value.Kind==PickKind.Crossing&&tool.CrossingAt(hit.Value) is PedestrianCrossing targetCrossing?targetCrossing.Id:throw new ArgumentException("Wskaż istniejące przejście dla pieszych.")):Arm();
                    var signalKind=draft.Pedestrian?SignalKind.Pedestrian:SignalKind.Vehicle;
                    var existing=tool.SignalHeads.SingleOrDefault(h=>h.Kind==signalKind&&h.Target==target&&h.Stage==0);
                    placed=new SignalHead(existing?.Id??EntityId.New(),signalKind,target,0,GroupId,Aspect,draft.ArrowPresent,draft.ArrowPresent&&draft.ArrowOn);SaveElements(new[]{placed});ownerId=draft.Pedestrian?((PedestrianCrossing)app.Document.Entities[target]).RoadId:node.Id;kind=PickKind.Signal;
                }
                else if(draft.Page=="spawns"||draft.Id=="spawn")
                {
                    if(road==null&&node!=null)road=(Road)app.Document.Entities[Arm()];
                    if(road==null)throw new ArgumentException("Wskaż koniec odcinka drogi.");
                    var axis=AlignmentTable.Build(road.Alignment,road.Elevation);double station=axis.StationAtParameter(axis.NearestParameter(point));
                    var end=node!=null?RoadEnd.End:station<axis.Length/2?RoadEnd.Start:RoadEnd.End;
                    var old=app.Document.Entities.Values.OfType<TrafficBoundary>().SingleOrDefault(b=>b.RoadId==road.Id&&b.End==end);
                    placed=TrafficBoundaries.WithWeight(app.Document,road.Id,end,draft.Weight,old?.Id,old?.Name??"Punkt ruchu");SaveElements(new[]{placed});ownerId=road.Id;kind=PickKind.Boundary;
                }
                else
                {
                    if(road==null||node!=null)throw new ArgumentException("Wskaż zwykły odcinek drogi poza placem skrzyżowania.");
                    var axis=AlignmentTable.Build(road.Alignment,road.Elevation);double station=axis.StationAtParameter(axis.NearestParameter(point));
                    if(draft.Page=="signs" && draft.Id!="speed")
                    {
                        var section=RoadCrossSection.At(road,station,axis.Length);var t=axis.AxisDerivative(axis.ParameterAtStation(station));var right=new Vector3d(t.Z,0,-t.X).Normalized;double offset=Vector3d.Dot(Vector3d.Between(axis.PointAt(axis.ParameterAtStation(station)),point),right);
                        var direction=road.Lanes.Select((l,i)=>(l,i)).Where(x=>x.l.IsMotorLane&&x.l.WidthAt(station,axis.Length)>.1).OrderBy(x=>Math.Abs(section.Centre(x.i)-offset)).First().l.Direction;
                        placed=new RoadSign(EntityId.New(),road.Id,station,direction,draft.Id=="built-up"?RoadSignKind.BuiltUp:draft.Id=="expressway"?RoadSignKind.Expressway:RoadSignKind.Motorway,draft.End);SaveElements(new[]{placed});kind=PickKind.Sign;
                    }
                    else if(draft.Page=="signs")
                    {
                        var section=RoadCrossSection.At(road,station,axis.Length);var t=axis.AxisDerivative(axis.ParameterAtStation(station));var right=new Vector3d(t.Z,0,-t.X).Normalized;var at=axis.PointAt(axis.ParameterAtStation(station));double offset=Vector3d.Dot(Vector3d.Between(at,point),right);
                        var lane=road.Lanes.Select((l,i)=>(l,i)).Where(x=>x.l.IsMotorLane&&x.l.WidthAt(station,axis.Length)>.1).OrderBy(x=>Math.Abs(section.Centre(x.i)-offset)).First().l;
                        placed=new SpeedLimit(EntityId.New(),road.Id,null,station,new MeasuredValue(Math.Max(5,draft.Speed)/3.6,DataStatus.Manual),draft.End?SpeedRuleKind.End:SpeedRuleKind.Limit,lane.Direction,showNumber:draft.Speed>0);SaveElements(new[]{placed});kind=PickKind.Sign;
                    }
                    else if(draft.Page=="crossings")
                    {
                        var plan=PedestrianCrossings.Place(app.Document,road.Id,station,draft.CrossingWidth);var crossing=plan.Crossing;placed=crossing;ownerId=crossing.RoadId;SaveElements(CrossingValues(crossing,plan.Map),basis:plan.Map);kind=PickKind.Crossing;
                    }
                    else
                    {
                        throw new ArgumentException("Nieobsługiwany szablon elementu.");
                    }
                }
                if(planningElement)return;
                tool.ElementPlacement=null;if(placed is SignalHead head)tool.SelectSignals(new[]{head.Id});if(placed is SpeedLimit speed)tool.SetActiveSpeedSign(speed.Id);if(placed is PedestrianCrossing cross)tool.SetActiveCrossing(cross.Id);tool.SelectElement(new PickHit(ownerId,null,kind,point,placed.Id));observedElement=null;TickElements();bindingError="";Render();
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){if(!planningElement){bindingError=e.Message;Render();}}
        }
        private void TickElements()
        {
            if(tool.ElementPlacement!=null)return;
            var item=PickedEntity;var control=tool.PickedTrafficControl?.Rule;
            if(ReferenceEquals(item,observedElement)&&ReferenceEquals(control,observedControl))return;
            observedElement=item;observedControl=control;bindingError="";
            if(item is RoadSign board)draft.End=board.End;
            if(item is SpeedLimit speed){draft.Speed=(float)((speed.MetresPerSecond.Value??0)*3.6);draft.End=speed.Kind==SpeedRuleKind.End;if(!speed.ShowNumber)draft.Speed=0;}
            if(item is PedestrianCrossing crossing){draft.CrossingWidth=(float)crossing.Width;draft.WithSignal=tool.SignalHeads.Any(h=>h.Kind==SignalKind.Pedestrian&&h.Target==crossing.Id);}
            if(item is TrafficBoundary boundary){var geometry=TrafficBoundaries.Describe(app.Document,boundary);draft.Weight=(float)(geometry.Sources.Count>0?boundary.SourceWeight:boundary.DestinationWeight);}
            if(item is SignalHead head){var aspect=head.Aspect;draft.Signal=aspect==SignalAspect.RedYellow?"redYellow":aspect.ToString().ToLowerInvariant();draft.Group=head.Group?.ToString()??"";draft.Pedestrian=head.Kind==SignalKind.Pedestrian;draft.ArrowPresent=head.RightArrowPresent;draft.ArrowOn=head.RightArrowOn;}
            if(control!=null)draft.End=control.Priority==JunctionPriority.Unspecified;
            Render();
        }
        private bool PublishElement()
        {
            try
            {
                if(tool.ElementPlacement!=null)return true;
                var item=PickedEntity;
                if(item is RoadSign board)SaveElements(new[]{new RoadSign(board.Id,board.RoadId,board.Station,board.Direction,board.Kind,draft.End)});
                else if(item is SpeedLimit s){if(!tool.ChangeSpeedSign(new SpeedLimit(s.Id,s.RoadId,s.LaneId,s.StationMetres,new MeasuredValue(Math.Max(5,draft.Speed)/3.6,DataStatus.Manual),draft.End?SpeedRuleKind.End:SpeedRuleKind.Limit,s.Direction,s.VisualAlong,s.VisualSide,draft.Speed>0)))throw new ArgumentException(tool.Status);}
                else if(item is PedestrianCrossing c){var next=new PedestrianCrossing(c.Id,c.RoadId,c.Station,draft.CrossingWidth,c.Refuge);SaveElements(CrossingValues(next),draft.WithSignal?null:tool.SignalHeads.Where(h=>h.Kind==SignalKind.Pedestrian&&h.Target==c.Id).Select(h=>h.Id));}
                else if(item is TrafficBoundary b)SaveElements(new[]{TrafficBoundaries.WithWeight(app.Document,b.RoadId,b.End,draft.Weight,b.Id,b.Name)});
                else if(item is SignalHead h){
                    SaveElements(new[]{new SignalHead(h.Id,h.Kind,h.Target,h.Stage,GroupId,Aspect,draft.ArrowPresent,draft.ArrowPresent&&draft.ArrowOn)});
                }
                else if(tool.PickedTrafficControl is CompiledJunctionControl control){if(!tool.SetJunctionControl(control.Approach,control.Rule?.Lane,draft.End?JunctionPriority.Unspecified:draft.Id=="priority"?JunctionPriority.Priority:draft.Id=="stop"?JunctionPriority.Stop:JunctionPriority.Yield,control.Rule?.StopSetback,control.Rule?.SignOffset??0))throw new ArgumentException(tool.Status);}
                bindingError="";observedElement=PickedEntity;observedControl=tool.PickedTrafficControl?.Rule;return true;
            }catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){bindingError=e.Message;return false;}
        }
        private void CreateWorldSignalGroup(string name)
        {
            var head=tool.PickedSignal;if(head==null){bindingError="Wybierz postawione światło, aby utworzyć grupę.";Render();return;}
            var id=tool.CreateSignalGroup(tool.SelectedSignals.Contains(head.Id)?tool.SelectedSignals:new[]{head.Id},name);if(!id.HasValue){bindingError=tool.Status;Render();return;}observedElement=null;TickElements();
        }
        private void RemoveWorldElement()
        {
            var item=PickedEntity;
            if(item is RoadSign board)SaveElements(Array.Empty<MapEntity>(),new[]{board.Id});else if(item is SpeedLimit s)tool.RemoveSpeedSign(s.Id);else if(item is PedestrianCrossing c)tool.RemoveCrossing(c.Id);else if(item is SignalHead h)tool.RemoveSignals(new[]{h.Id});else if(item is TrafficBoundary b)tool.RemoveBoundary(b.Id);
            if(item==null && tool.PickedTrafficControl is CompiledJunctionControl control)tool.SetJunctionControl(control.Approach,control.Rule?.Lane,JunctionPriority.Unspecified,null,0);
            observedElement=null;observedControl=null;tool.ClearElementSelection();Render();
        }
    }
}
