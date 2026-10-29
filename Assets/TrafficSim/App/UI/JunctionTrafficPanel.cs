using System;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class JunctionTrafficPanel
    {
        private readonly VisualElement document;private readonly Foldout root;private readonly RoadEditingTool tool;private readonly DropdownField approach,lane,priority;private readonly Toggle auto;private readonly DoubleField setback,signOffset;private readonly Label summary;private Junction shown;private EntityId? approachId,laneId;private EntityId[] laneIds=Array.Empty<EntityId>();private bool refreshing;private object seenSelection;
        private static readonly string[] priorities={"Nieustalone","Równorzędne","D-1 · pierwszeństwo","A-7 · ustąp","B-20 · STOP"};
        public JunctionTrafficPanel(VisualElement document,RoadEditingTool tool)
        {
            this.document=document;this.tool=tool;root=document.Q<Foldout>("junctionTrafficPanel");root.RegisterValueChangedCallback(e=>{if(e.target==root)Expand();});
            approach=new DropdownField("Wlot"){name="priorityApproach"};lane=new DropdownField("Zakres"){name="priorityLane"};priority=new DropdownField("Reguła",priorities.ToList(),0){name="junctionPriority"};foreach(var f in new[]{approach,lane,priority}){f.AddToClassList("number");root.Add(f);}
            approach.tooltip="Numery odpowiadają wlotom panelu geometrii. Reguła dotyczy ruchów wjeżdżających tym wlotem.";lane.tooltip="Reguła całego wlotu lub nadpisanie jednego pasa. Nieustalone dla pojedynczego pasa usuwa jego nadpisanie.";
            auto=new Toggle("Automatyczna linia"){name="autoStopLine",value=true,tooltip="STOP: linia ciągła; ustąp: trójkąty. Domyślnie 1 m przed wejściem do węzła, na dojeździe; bez miejsca na wolnym gnieździe używany jest jego początek."};root.Add(auto);
            setback=Number("stopLineSetback","Linia przed węzłem [m]","Odległość wstecz po pasie wlotu/dojazdu. Linia zachowuje kotwicę podczas przebudowy.");signOffset=Number("prioritySignOffset","Znak dalej na bok [m]","Przesuwa tylko tablicę względem prawej krawędzi kierunku jazdy.");
            summary=new Label{name="prioritySummary"};summary.AddToClassList("help");root.Add(summary);root.Add(new Button(()=>{tool.SetEqualJunctionPriority();Refresh();}){name="equalJunctionPriority",text="Równorzędne / typowe rondo",tooltip="Zastępuje konfigurację wlotów: równorzędne dla zwykłego węzła, ustąp na każdym wlocie ronda. Usuwa nadpisania pasów. Możesz cofnąć Ctrl+Z.",focusable=false});
            approach.RegisterValueChangedCallback(_=>{if(refreshing)return;var j=tool.SelectedJunction;if(j!=null&&approach.index>=0&&approach.index<j.Arms.Count){approachId=j.Arms[approach.index];laneId=null;shown=null;Refresh();}});
            lane.RegisterValueChangedCallback(_=>{if(refreshing)return;laneId=lane.index>0&&lane.index<=laneIds.Length?laneIds[lane.index-1]:(EntityId?)null;shown=null;Refresh();});priority.RegisterValueChangedCallback(_=>Apply());auto.RegisterValueChangedCallback(_=>Apply());Refresh();
        }
        private DoubleField Number(string name,string label,string tip)
        {var f=new DoubleField(label){name=name,isDelayed=true,formatString="0.##",tooltip=tip};f.AddToClassList("number");root.Add(f);f.RegisterValueChangedCallback(_=>Apply());return f;}
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel","physicalPanel","elevationPanel","speedPanel","junctionTrafficPanel","crossingPanel","signalPanel","boundaryPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")&&(n!="physicalPanel"&&n!="elevationPanel"&&n!="speedPanel"&&n!="junctionTrafficPanel"&&n!="crossingPanel"&&n!="signalPanel"&&n!="boundaryPanel"||document.Q<Foldout>(n).value)));
        public void Refresh()
        {
            var j=tool.Mode==RoadToolMode.Select?tool.SelectedJunction:null;bool visible=j!=null,hidden=root.ClassListContains("hidden");root.EnableInClassList("hidden",!visible);if(hidden==visible)Expand();if(!visible){shown=null;return;}var picked=tool.PickedTrafficControl;if(picked!=null&&!ReferenceEquals(seenSelection,tool.SpeedSelection)){approachId=picked.Approach;laneId=picked.Rule?.Lane;shown=null;root.value=true;}seenSelection=tool.SpeedSelection;if(ReferenceEquals(shown,j))return;refreshing=true;
            try
            {
                if(!approachId.HasValue||!j.Arms.Contains(approachId.Value)){approachId=j.Arms[0];laneId=null;}shown=j;approach.choices=j.Arms.Select((id,i)=>$"Wlot {i+1}").ToList();approach.SetValueWithoutNotify(approach.choices[j.Arms.ToList().IndexOf(approachId.Value)]);
                var road=tool.DocumentRoad(approachId.Value);laneIds=road.Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Select(l=>l.Id).ToArray();if(laneId.HasValue&&!laneIds.Contains(laneId.Value))laneId=null;lane.choices=new[]{"Cały wlot"}.Concat(laneIds.Select((id,i)=>$"Pas {i+1} wjazdu")).ToList();lane.SetValueWithoutNotify(lane.choices[laneId.HasValue?Array.IndexOf(laneIds,laneId.Value)+1:0]);
                priority.SetEnabled(laneIds.Length>0);root.Q<Button>("equalJunctionPriority").text=j.Roundabout==null?"Węzeł równorzędny":"Ustąp na wlotach ronda";var rule=j.Controls.SingleOrDefault(c=>c.Approach==approachId&&c.Lane==laneId);var inherited=laneId.HasValue?j.Controls.SingleOrDefault(c=>c.Approach==approachId&&!c.Lane.HasValue):null;priority.SetValueWithoutNotify(priorities[(int)(rule?.Priority??JunctionPriority.Unspecified)]);auto.SetValueWithoutNotify(!rule?.StopSetback.HasValue??true);setback.SetValueWithoutNotify(rule?.StopSetback??1);signOffset.SetValueWithoutNotify(rule?.SignOffset??0);bool line=rule?.Priority==JunctionPriority.Stop||rule?.Priority==JunctionPriority.Yield;auto.SetEnabled(line);setback.SetEnabled(line&&!auto.value);
                int moves=j.Movements.Count(m=>m.Enabled&&m.From.RoadId==approachId&&(!laneId.HasValue||m.From.LaneId==laneId));summary.text=$"Ruchy wjazdowe: {moves}."+(inherited!=null&&rule==null?$" Dziedziczy: {priorities[(int)inherited.Priority]}.":string.Empty);
            }
            finally{refreshing=false;}
        }
        private void Apply()
        {if(refreshing||shown==null||!approachId.HasValue)return;if(!ReferenceEquals(shown,tool.SelectedJunction)){shown=null;Refresh();tool.ReportStatus("Węzeł zmienił się. Ponów zmianę.");return;}tool.SetJunctionControl(approachId.Value,laneId,(JunctionPriority)priority.index,auto.value?(double?)null:setback.value,signOffset.value);shown=null;Refresh();}
    }
}
