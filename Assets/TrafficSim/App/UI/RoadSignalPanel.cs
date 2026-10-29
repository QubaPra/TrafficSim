using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class RoadSignalPanel
    {
        private readonly VisualElement document;private readonly Foldout root;private readonly RoadEditingTool tool;private readonly DropdownField target,group,color;private readonly TextField name;private readonly ScrollView list;private readonly Label summary;private readonly Button add,assign,create,removeGroup,remove;private readonly HashSet<EntityId> selected=new HashSet<EntityId>();private SignalHead[] shown=Array.Empty<SignalHead>();private SignalGroup[] groups=Array.Empty<SignalGroup>();private readonly List<(SignalKind kind,EntityId id,int stage,string label)> targets=new List<(SignalKind,EntityId,int,string)>();private EntityId? chosenGroup,lastPick;private bool refreshing;private SignalAspect?[] colors=Array.Empty<SignalAspect?>();
        public RoadSignalPanel(VisualElement document,RoadEditingTool tool)
        {
            this.document=document;this.tool=tool;root=document.Q<Foldout>("signalPanel");root.RegisterValueChangedCallback(e=>{if(e.target==root)Expand();});target=new DropdownField("Umieść na"){name="signalTarget"};target.AddToClassList("number");root.Add(target);add=new Button(()=>{if(target.index>=0&&target.index<targets.Count){var t=targets[target.index];tool.AddSignal(t.kind,t.id,t.stage);Refresh();}}){name="addSignal",text="+ Światła",focusable=false};root.Add(add);
            list=new ScrollView(){name="signalList"};root.Add(list);group=new DropdownField("Grupa"){name="signalGroup",tooltip="Wybierz grupę i użyj Przypisz dla zaznaczonych świateł. Kolor poniżej zmienia całą wybraną grupę."};group.AddToClassList("number");root.Add(group);group.RegisterValueChangedCallback(_=>{if(refreshing)return;chosenGroup=group.index>0&&group.index<=groups.Length?groups[group.index-1].Id:(EntityId?)null;Refresh();});
            assign=new Button(()=>{tool.AssignSignalGroup(selected,chosenGroup);Refresh();}){name="assignSignals",text="Przypisz zaznaczone",focusable=false};root.Add(assign);name=new TextField("Nowa grupa"){name="signalGroupName",isDelayed=true,tooltip="Nazwa grupy. Puste pole wybiera kolejny numer."};name.AddToClassList("number");root.Add(name);
            create=new Button(()=>{var id=tool.CreateSignalGroup(selected,string.IsNullOrWhiteSpace(name.value)?$"Grupa {groups.Length+1}":name.value);if(id.HasValue)chosenGroup=id;Refresh();}){name="createSignalGroup",text="+ Grupa z zaznaczonych",focusable=false};root.Add(create);
            color=new DropdownField("Kolor"){name="signalColor",tooltip="Ręczna zmiana bez upływu czasu. Wybrana grupa: zmienia wszystkich członków. Bez grupy w polu Grupa: zmienia zaznaczone światła i ich grupy."};color.AddToClassList("number");root.Add(color);color.RegisterValueChangedCallback(_=>{if(refreshing||color.index<0||color.index>=colors.Length||!colors[color.index].HasValue)return;tool.SetSignalAspect(selected,chosenGroup,colors[color.index].Value);Refresh();});
            var row=new VisualElement();row.AddToClassList("signal-actions");root.Add(row);removeGroup=new Button(()=>{if(chosenGroup.HasValue)tool.RemoveSignalGroup(chosenGroup.Value);chosenGroup=null;Refresh();}){name="removeSignalGroup",text="Usuń grupę",focusable=false,tooltip="Zachowuje światła i ich bieżące kolory."};row.Add(removeGroup);remove=new Button(()=>{tool.RemoveSignals(selected);selected.Clear();Refresh();}){name="removeSignals",text="Usuń światła",focusable=false};row.Add(remove);summary=new Label{name="signalSummary"};summary.AddToClassList("help");root.Add(summary);Refresh();
        }
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel","physicalPanel","elevationPanel","speedPanel","junctionTrafficPanel","crossingPanel","signalPanel","boundaryPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")&&(n!="physicalPanel"&&n!="elevationPanel"&&n!="speedPanel"&&n!="junctionTrafficPanel"&&n!="crossingPanel"&&n!="signalPanel"&&n!="boundaryPanel"||document.Q<Foldout>(n).value)));
        public void Refresh()
        {
            bool visible=tool.Mode==RoadToolMode.Select,hidden=root.ClassListContains("hidden");root.EnableInClassList("hidden",!visible);if(hidden==visible)Expand();if(!visible)return;refreshing=true;
            try
            {
                var heads=tool.SignalHeads;selected.IntersectWith(heads.Select(h=>h.Id));var picked=tool.PickedSignal;
                if(picked!=null&&lastPick!=picked.Id){selected.Clear();selected.Add(picked.Id);chosenGroup=picked.Group;root.value=true;}lastPick=picked?.Id;
                if(!heads.SequenceEqual(shown))
                {
                    list.Clear();shown=heads;foreach(var head in heads){var id=head.Id;var toggle=new Toggle(tool.SignalLabel(head)){name="signalSelect-"+id,value=selected.Contains(id)};toggle.AddToClassList("signal-choice");toggle.RegisterValueChangedCallback(e=>{if(refreshing)return;if(e.newValue)selected.Add(id);else selected.Remove(id);Refresh();});list.Add(toggle);}
                }
                foreach(var head in heads)list.Q<Toggle>("signalSelect-"+head.Id).SetValueWithoutNotify(selected.Contains(head.Id));tool.SelectSignals(selected);
                var previous=target.index>=0&&target.index<targets.Count?targets[target.index]:default;targets.Clear();var node=tool.SelectedJunction;
                if(node!=null)foreach(var arm in node.Arms)if(tool.DocumentRoad(arm).Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment))targets.Add((SignalKind.Vehicle,arm,0,$"Wlot {node.Arms.ToList().IndexOf(arm)+1}"));
                if(node==null)foreach(var c in tool.RoadCrossings)for(int stage=0;stage<(c.Refuge?2:1);stage++)targets.Add((SignalKind.Pedestrian,c.Id,stage,$"Piesi s={c.Station:0.#} · etap {stage+1}"));
                target.choices=targets.Select(t=>t.label).ToList();int index=targets.FindIndex(t=>t.id==previous.id&&t.stage==previous.stage);target.SetValueWithoutNotify(target.choices.Count==0?string.Empty:target.choices[Math.Max(0,index)]);target.SetEnabled(targets.Count>0);add.SetEnabled(targets.Count>0);
                groups=tool.SignalGroups;if(chosenGroup.HasValue&&!groups.Any(g=>g.Id==chosenGroup))chosenGroup=null;group.choices=new[]{"Bez grupy / zaznaczone"}.Concat(groups.Select(g=>g.Name+(g.Kind==SignalKind.Vehicle?" · auta":" · piesi"))).ToList();group.SetValueWithoutNotify(group.choices[chosenGroup.HasValue?Array.FindIndex(groups,g=>g.Id==chosenGroup)+1:0]);
                var chosen=chosenGroup.HasValue?groups.Single(g=>g.Id==chosenGroup):null;var checkedHeads=heads.Where(h=>selected.Contains(h.Id)).ToArray();var kinds=checkedHeads.Select(h=>h.Kind).Distinct().ToArray();bool compatible=checkedHeads.Length>0&&(chosen==null||checkedHeads.All(h=>h.Kind==chosen.Kind));assign.SetEnabled(compatible);create.SetEnabled(kinds.Length==1);remove.SetEnabled(checkedHeads.Length>0);removeGroup.SetEnabled(chosen!=null);
                var aspects=chosen!=null?new[]{chosen.Aspect}:checkedHeads.Select(h=>h.Group.HasValue?groups.Single(g=>g.Id==h.Group).Aspect:h.Aspect).Distinct().ToArray();bool pedestrian=chosen?.Kind==SignalKind.Pedestrian||chosen==null&&kinds.Contains(SignalKind.Pedestrian);colors=new SignalAspect?[]{null,SignalAspect.Off,SignalAspect.Red}.Concat(pedestrian?Array.Empty<SignalAspect?>():new SignalAspect?[]{SignalAspect.RedYellow,SignalAspect.Yellow}).Append(SignalAspect.Green).ToArray();color.choices=colors.Select(Label).ToList();int at=aspects.Length==1?Array.IndexOf(colors,(SignalAspect?)aspects[0]):0;color.SetValueWithoutNotify(color.choices[Math.Max(0,at)]);color.SetEnabled(chosen!=null||checkedHeads.Length>0);summary.text=$"Zaznaczone światła: {selected.Count}"+(chosen!=null?$" · w grupie: {heads.Count(h=>h.Group==chosen.Id)}":"");
            }
            finally{refreshing=false;}
        }
        private static string Label(SignalAspect? a)=>!a.HasValue?"—":a==SignalAspect.Off?"Wyłączone":a==SignalAspect.Red?"Czerwone":a==SignalAspect.RedYellow?"Czerwone + żółte":a==SignalAspect.Yellow?"Żółte":"Zielone";
    }
}
