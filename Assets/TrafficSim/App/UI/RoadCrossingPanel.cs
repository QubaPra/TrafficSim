using System;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class RoadCrossingPanel
    {
        private readonly VisualElement document;private readonly Foldout root;private readonly RoadEditingTool tool;private readonly VisualElement properties,nodePlacement;private readonly DropdownField list,approach;private readonly DoubleField station,width,distance;private readonly Toggle refuge;private PedestrianCrossing shown;private EntityId? selected;private PedestrianCrossing[] crossings=Array.Empty<PedestrianCrossing>();private Junction node;private bool refreshing;private object seenSelection;
        public RoadCrossingPanel(VisualElement document,RoadEditingTool tool)
        {
            this.document=document;this.tool=tool;root=document.Q<Foldout>("crossingPanel");root.RegisterValueChangedCallback(e=>{if(e.target==root)Expand();});nodePlacement=new VisualElement();root.Add(nodePlacement);approach=new DropdownField("Wlot"){name="crossingApproach"};approach.AddToClassList("number");nodePlacement.Add(approach);distance=Number(nodePlacement,"crossingDistance","Od węzła [m]","Odległość wstecz po wlocie i podłączonej drodze. Przejście powstaje na zwykłym dojeździe.");distance.SetValueWithoutNotify(8);
            root.Add(new Button(Add){name="addCrossing",text="+ Przejście",tooltip="Na zaznaczonej drodze w klikniętej stacji albo na wybranym wlocie, poza placem węzła. Domyślnie 4 m, azyl przy istniejącym separatorze.",focusable=false});list=new DropdownField("Przejście"){name="crossingList"};list.AddToClassList("number");root.Add(list);list.RegisterValueChangedCallback(_=>{if(refreshing)return;selected=list.index>=0&&list.index<crossings.Length?(EntityId?)crossings[list.index].Id:null;shown=null;Refresh();});
            properties=new VisualElement();root.Add(properties);station=Number(properties,"crossingStation","Stacja s [m]","Kotwica środka przejścia na poziomej osi drogi.");width=Number(properties,"crossingWidth","Szerokość [m]","Wymiar przejścia wzdłuż ruchu samochodów, 2–10 m. Zebra przechodzi poprzecznie przez jezdnię.");refuge=new Toggle("Azyl na separatorze"){name="crossingRefuge",tooltip="Wymaga istniejącego separatora co najmniej 1,5 m (np. droga 2+2 z separatorem). Nie zwęża po cichu pasów."};properties.Add(refuge);refuge.RegisterValueChangedCallback(_=>Apply());properties.Add(new Button(()=>{if(shown!=null){tool.RemoveCrossing(shown.Id);selected=null;Refresh();}}){name="removeCrossing",text="Usuń przejście",focusable=false});Refresh();
        }
        private DoubleField Number(VisualElement parent,string name,string label,string tip)
        {var f=new DoubleField(label){name=name,isDelayed=true,formatString="0.##",tooltip=tip};f.AddToClassList("number");parent.Add(f);f.RegisterValueChangedCallback(_=>{if(name!="crossingDistance")Apply();});return f;}
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel","physicalPanel","elevationPanel","speedPanel","junctionTrafficPanel","crossingPanel","signalPanel","boundaryPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")&&(n!="physicalPanel"&&n!="elevationPanel"&&n!="speedPanel"&&n!="junctionTrafficPanel"&&n!="crossingPanel"&&n!="signalPanel"&&n!="boundaryPanel"||document.Q<Foldout>(n).value)));
        public void Refresh()
        {
            var junction=tool.Mode==RoadToolMode.Select?tool.SelectedJunction:null;bool visible=junction!=null||tool.CrossingRoad!=null,hidden=root.ClassListContains("hidden");root.EnableInClassList("hidden",!visible);if(hidden==visible)Expand();if(!visible){shown=null;tool.SetActiveCrossing(null);return;}refreshing=true;
            try
            {
                nodePlacement.EnableInClassList("hidden",junction==null);if(!ReferenceEquals(node,junction)){node=junction;if(node!=null){approach.choices=node.Arms.Select((id,i)=>$"Wlot {i+1}").ToList();approach.SetValueWithoutNotify(approach.choices[0]);}}
                if(junction!=null){list.AddToClassList("hidden");properties.AddToClassList("hidden");shown=null;return;}list.RemoveFromClassList("hidden");var picked=tool.PickedCrossing;if(picked!=null&&!ReferenceEquals(seenSelection,tool.SpeedSelection)){selected=picked.Id;root.value=true;}seenSelection=tool.SpeedSelection;
                crossings=tool.RoadCrossings;list.choices=crossings.Select((c,i)=>$"{i+1}. s={c.Station:0.#} m").ToList();int index=Array.FindIndex(crossings,c=>c.Id==selected);if(index<0&&crossings.Length>0){index=0;selected=crossings[0].Id;}list.SetValueWithoutNotify(index<0?string.Empty:list.choices[index]);list.SetEnabled(index>=0);properties.EnableInClassList("hidden",index<0);if(index<0){shown=null;return;}var c=crossings[index];tool.SetActiveCrossing(c.Id);if(ReferenceEquals(shown,c))return;shown=c;station.SetValueWithoutNotify(c.Station);width.SetValueWithoutNotify(c.Width);refuge.SetValueWithoutNotify(c.Refuge);
            }
            finally{refreshing=false;}
        }
        private void Add(){try{selected=tool.AddCrossing(node!=null&&approach.index>=0?node.Arms[approach.index]:(EntityId?)null,distance.value);shown=null;root.value=true;Refresh();}catch(ArgumentException e){tool.ReportStatus(e.Message);}}
        private void Apply(){if(refreshing||shown==null)return;try{tool.ChangeCrossing(new PedestrianCrossing(shown.Id,shown.RoadId,station.value,width.value,refuge.value));}catch(ArgumentException e){tool.ReportStatus(e.Message);}shown=null;Refresh();}
    }
}
