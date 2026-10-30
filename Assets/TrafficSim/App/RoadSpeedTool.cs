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
        private EntityId? activeSpeedSign;
        public EditorSelection SpeedSelection=>viewport.Selection;
        public void SetActiveSpeedSign(EntityId? id){activeSpeedSign=id;}
        public Road SpeedRoad=>Mode==RoadToolMode.Select&&SelectedRoads.Count==1&&JunctionRules.Owner(app.Document,SelectedRoads[0].Id)==null?SelectedRoads[0]:null;
        public SpeedLimit PickedSpeedSign=>viewport.SelectionHit?.Kind==TrafficSim.UnityAdapters.PickKind.Sign?rendering?.SpeedSignFor(viewport.SelectionHit.Value.TargetId)??(activeSpeedSign.HasValue&&viewport.SelectionHit.Value.TargetId==activeSpeedSign.Value&&app.Document.Entities.TryGetValue(activeSpeedSign.Value,out var value)&&value is SpeedLimit sign&&sign.RoadId==viewport.SelectionHit.Value.OwnerId?sign:null):null;
        public SpeedLimit[] SpeedSigns=>SpeedRoad==null?Array.Empty<SpeedLimit>():app.Document.Entities.Values.OfType<SpeedLimit>().Where(r=>r.RoadId==SpeedRoad.Id).OrderBy(r=>r.StationMetres).ThenBy(r=>r.Id).ToArray();
        public double SpeedPlacementStation
        {get{var r=SpeedRoad;if(r==null)return 0;var axis=AlignmentTable.Build(r.Alignment,r.Elevation);return viewport.SelectionPoint.HasValue?axis.StationAtParameter(axis.NearestParameter(viewport.SelectionPoint.Value)):axis.Length/2;}}
        public EntityId? AddSpeedSign(SpeedRuleKind kind,LaneDirection direction,EntityId? lane,double kmh)
        {
            var road=SpeedRoad;if(road==null)return null;var rule=new SpeedLimit(EntityId.New(),road.Id,lane,SpeedPlacementStation,new MeasuredValue(kmh/3.6,DataStatus.Manual),kind,direction);
            return ChangeSpeedSign(rule,true)?rule.Id:(EntityId?)null;
        }
        public bool ChangeSpeedSign(SpeedLimit rule,bool create=false)
        {
            try
            {
                if(!create&&(!app.Document.Entities.TryGetValue(rule.Id,out var old)||!(old is SpeedLimit)))throw new InvalidOperationException("Znak już nie istnieje.");
                if(!app.Document.Entities.TryGetValue(rule.RoadId,out var entity)||!(entity is Road road))throw new InvalidOperationException("Droga już nie istnieje. Wybierz znak ponownie.");double length=AlignmentTable.Build(road.Alignment,road.Elevation).Length;
                if(rule.StationMetres>length+1e-7||!road.Lanes.Any(l=>SpeedRules.Applies(rule,l)&&l.WidthAt(rule.StationMetres,length)>0.05))throw new ArgumentException("Wybierz stację i czynny pas zgodny z kierunkiem znaku.");
                Cancel();app.History.Execute(create?"Dodaj znak prędkości":"Zmień znak prędkości",new[]{create?EntityEdit.Create(rule):EntityEdit.Update(rule)},app.Document.Revision);Status="Znak zapisany. Ctrl+Z cofa zmianę.";return true;
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        public void RemoveSpeedSign(EntityId id)
        {if(!app.Document.Entities.TryGetValue(id,out var e)||!(e is SpeedLimit))return;Cancel();app.History.Execute("Usuń znak prędkości",new[]{EntityEdit.Delete(id)},app.Document.Revision);Status="Usunięto znak i jego regułę.";}
    }
}
