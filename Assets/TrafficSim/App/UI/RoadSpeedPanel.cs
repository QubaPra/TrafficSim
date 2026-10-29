using System;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class RoadSpeedPanel
    {
        private readonly VisualElement document;private readonly Foldout root;private readonly RoadEditingTool tool;private readonly DropdownField list,kind,direction,lane;private readonly DoubleField value,station,along,side;private readonly VisualElement properties;private readonly Toggle showNumber;private SpeedLimit[] rules=Array.Empty<SpeedLimit>();private SpeedLimit shown;private EntityId? selected;private EntityId[] laneIds=Array.Empty<EntityId>();private bool refreshing;private object seenSelection;
        public RoadSpeedPanel(VisualElement document,RoadEditingTool tool)
        {
            this.document=document;this.tool=tool;root=document.Q<Foldout>("speedPanel");root.RegisterValueChangedCallback(e=>{if(e.target==root)Expand();});
            var row=new VisualElement();row.AddToClassList("row");root.Add(row);row.Add(new Button(()=>Add(SpeedRuleKind.Limit)){name="addSpeedLimit",text="+ Limit",focusable=false,tooltip="B-33 w zaznaczonym miejscu drogi; domyślnie 50 km/h w kierunku osi."});row.Add(new Button(()=>Add(SpeedRuleKind.End)){name="addSpeedEnd",text="+ Koniec",focusable=false,tooltip="B-34 odwołuje ograniczenie; prędkość domyślna scenariusza pozostaje osobną daną."});
            list=new DropdownField("Znak"){name="speedList"};list.AddToClassList("number");root.Add(list);list.RegisterValueChangedCallback(_=>{if(refreshing)return;selected=list.index>=0&&list.index<rules.Length?(EntityId?)rules[list.index].Id:null;Refresh();});
            properties=new VisualElement();root.Add(properties);kind=Choice("speedKind","Rodzaj",new[]{"Ograniczenie","Koniec"});direction=Choice("speedDirection","Kierunek",new[]{"Z osią →","Przeciwnie ←","Oba (starsze dane)"});lane=Choice("speedLane","Zakres",new[]{"Cały kierunek"});
            showNumber=new Toggle("Z liczbą (B-34)"){name="speedShowNumber",tooltip="Wyłącz dla pustego znaku końca zakazów B-42. W obecnym modelu odwołuje ograniczenie prędkości."};properties.Add(showNumber);showNumber.RegisterValueChangedCallback(_=>{if(!refreshing)Apply();});
            value=Number(properties,"speedKmh","Prędkość [km/h]","Liczba na znaku. Dla B-34 jest oznaczeniem odwoływanego ograniczenia, nie nowym limitem.");station=Number(properties,"speedStation","Stacja s [m]","Kotwica reguły. Zakres biegnie z ruchem do następnego znaku lub węzła, także przez zwykłe połączenia odcinków.");
            var visual=new Foldout{text="Położenie grafiki",value=false};properties.Add(visual);along=Number(visual,"speedVisualAlong","Wzdłuż [m]","Przesuwa tylko grafikę w kierunku ruchu. Kotwica i zakres reguły pozostają w tej samej stacji.");side=Number(visual,"speedVisualSide","Dalej na bok [m]","Dodatkowe odsunięcie tablicy od prawej krawędzi w kierunku ruchu. Nie zmienia reguły.");
            properties.Add(new Button(()=>{if(shown!=null){tool.RemoveSpeedSign(shown.Id);selected=null;Refresh();}}){name="removeSpeedSign",text="Usuń znak",focusable=false});Refresh();
        }
        private DropdownField Choice(string name,string label,string[] choices)
        {var field=new DropdownField(label,choices.ToList(),0){name=name};field.AddToClassList("number");properties.Add(field);field.RegisterValueChangedCallback(_=>{if(!refreshing)Apply();});return field;}
        private DoubleField Number(VisualElement parent,string name,string label,string tip)
        {var field=new DoubleField(label){name=name,isDelayed=true,formatString="0.###",tooltip=tip};field.AddToClassList("number");parent.Add(field);field.RegisterValueChangedCallback(_=>{if(!refreshing)Apply();});return field;}
        private void Add(SpeedRuleKind kind)
        {try{var road=tool.SpeedRoad;if(road==null)return;var dir=road.Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment)?LaneDirection.AlongAlignment:LaneDirection.AgainstAlignment;selected=tool.AddSpeedSign(kind,dir,null,50);root.value=true;Refresh();}catch(ArgumentException e){tool.ReportStatus(e.Message);}}
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel","physicalPanel","elevationPanel","speedPanel","junctionTrafficPanel","crossingPanel","signalPanel","boundaryPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")&&(n!="physicalPanel"&&n!="elevationPanel"&&n!="speedPanel"&&n!="junctionTrafficPanel"&&n!="crossingPanel"&&n!="signalPanel"&&n!="boundaryPanel"||document.Q<Foldout>(n).value)));
        public void Refresh()
        {
            bool visible=tool.SpeedRoad!=null;bool was=root.ClassListContains("hidden");root.EnableInClassList("hidden",!visible);if(was==visible)Expand();if(!visible){shown=null;tool.SetActiveSpeedSign(null);return;}refreshing=true;
            try
            {
                var hit=tool.PickedSpeedSign;if(hit!=null&&hit.RoadId==tool.SpeedRoad.Id&&!ReferenceEquals(seenSelection,tool.SpeedSelection)){selected=hit.Id;root.value=true;}
                seenSelection=tool.SpeedSelection;rules=tool.SpeedSigns;list.choices=rules.Select((r,i)=>(i+1)+". "+(r.Kind==SpeedRuleKind.End?(r.ShowNumber?"B-34 ":"B-42 "):"B-33 ")+(r.Kind==SpeedRuleKind.End&&!r.ShowNumber?string.Empty:r.MetresPerSecond.Value.HasValue?(r.MetresPerSecond.Value.Value*3.6).ToString("0.#"):"?")+(r.Direction==LaneDirection.AlongAlignment?" →":r.Direction==LaneDirection.AgainstAlignment?" ←":" ↔")).ToList();int index=Array.FindIndex(rules,r=>r.Id==selected);if(index<0&&rules.Length>0){index=0;selected=rules[0].Id;}list.SetValueWithoutNotify(index<0?string.Empty:list.choices[index]);list.SetEnabled(rules.Length>0);properties.EnableInClassList("hidden",index<0);if(index<0){shown=null;return;}
                var r=rules[index];list.tooltip=$"Stacja {r.StationMetres:0.###} m · {(r.LaneId.HasValue?"jeden pas":"cały kierunek")}";tool.SetActiveSpeedSign(r.Id);if(ReferenceEquals(shown,r))return;shown=r;showNumber.SetValueWithoutNotify(r.ShowNumber);showNumber.EnableInClassList("hidden",r.Kind!=SpeedRuleKind.End);value.SetEnabled(r.Kind!=SpeedRuleKind.End||r.ShowNumber);kind.SetValueWithoutNotify(r.Kind==SpeedRuleKind.End?"Koniec":"Ograniczenie");direction.SetValueWithoutNotify(!r.Direction.HasValue?"Oba (starsze dane)":r.Direction.Value==LaneDirection.AlongAlignment?"Z osią →":"Przeciwnie ←");
                var lanes=tool.SpeedRoad.Lanes.Where(l=>l.IsTrafficLane&&(!r.Direction.HasValue||l.Direction==r.Direction.Value)).ToArray();laneIds=lanes.Select(l=>l.Id).ToArray();lane.choices=new[]{"Cały kierunek"}.Concat(lanes.Select((l,i)=>"Pas "+(i+1)+(l.Direction==LaneDirection.AlongAlignment?" →":" ←"))).ToList();int li=r.LaneId.HasValue?Array.IndexOf(laneIds,r.LaneId.Value)+1:0;lane.SetValueWithoutNotify(lane.choices[Math.Max(0,li)]);value.SetValueWithoutNotify(r.MetresPerSecond.Value.HasValue?r.MetresPerSecond.Value.Value*3.6:double.NaN);station.SetValueWithoutNotify(r.StationMetres);along.SetValueWithoutNotify(r.VisualAlong);side.SetValueWithoutNotify(r.VisualSide);
            }
            finally{refreshing=false;}
        }
        private void Apply()
        {
            if(shown==null)return;
            try
            {
                bool numbered=kind.index==0||showNumber.value;if(numbered&&(double.IsNaN(value.value)||value.value<1||value.value>300))throw new ArgumentException("Prędkość na znaku: 1–300 km/h.");var dir=direction.index==2?(LaneDirection?)null:direction.index==0?LaneDirection.AlongAlignment:LaneDirection.AgainstAlignment;
                EntityId? target=lane.index>0&&lane.index<=laneIds.Length?laneIds[lane.index-1]:(EntityId?)null;if(shown.Direction!=dir)target=null;
                var speed=!numbered||shown.MetresPerSecond.Value.HasValue&&Math.Abs(value.value/3.6-shown.MetresPerSecond.Value.Value)<1e-9?shown.MetresPerSecond:new MeasuredValue(value.value/3.6,DataStatus.Manual);
                tool.ChangeSpeedSign(new SpeedLimit(shown.Id,shown.RoadId,target,station.value,speed,kind.index==0?SpeedRuleKind.Limit:SpeedRuleKind.End,dir,along.value,side.value,showNumber.value));
            }
            catch(ArgumentException e){tool.ReportStatus(e.Message);}shown=null;Refresh();
        }
    }
}
