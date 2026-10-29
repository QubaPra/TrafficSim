using System;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class RoadBoundaryPanel
    {
        private readonly VisualElement document;private readonly Foldout root;private readonly RoadEditingTool tool;private readonly RoadEditorApplication app;private readonly DropdownField end;private readonly VisualElement properties;private readonly TextField name;private readonly DoubleField source,destination;private readonly Label summary;private readonly Button add;private RoadEnd selectedEnd;private EntityId? roadId,lastPick;private TrafficBoundary shown;private bool refreshing;
        public RoadBoundaryPanel(VisualElement document,RoadEditingTool tool,RoadEditorApplication app)
        {
            this.document=document;this.tool=tool;this.app=app;root=document.Q<Foldout>("boundaryPanel");root.RegisterValueChangedCallback(e=>{if(e.target==root)Expand();});end=new DropdownField("Koniec drogi",new[]{"Początek","Koniec"}.ToList(),0){name="boundaryEnd"};end.AddToClassList("number");root.Add(end);end.RegisterValueChangedCallback(_=>{if(refreshing)return;selectedEnd=end.index==0?RoadEnd.Start:RoadEnd.End;var point=tool.RoadBoundaries.SingleOrDefault(b=>b.End==selectedEnd);if(point!=null)tool.SelectBoundary(point);shown=null;Refresh();});add=new Button(()=>{tool.AddBoundary(selectedEnd);Refresh();}){name="addBoundary",text="+ Punkt ruchu",focusable=false};root.Add(add);
            properties=new VisualElement();root.Add(properties);name=new TextField("Nazwa"){name="boundaryName",isDelayed=true};name.AddToClassList("number");properties.Add(name);name.RegisterValueChangedCallback(_=>Apply());source=Number("sourceWeight","Waga źródła","Względny udział punktu w przyszłym generowaniu. 10 oznacza 10× więcej niż 1, niezależnie od liczby pasów; 0 wyłącza źródło.");destination=Number("destinationWeight","Waga celu","Względna atrakcyjność jako celu podróży. Wagi normalizują się tylko wśród osiągalnych celów; 0 wyłącza cel.");properties.Add(new Button(()=>{if(shown!=null){tool.RemoveBoundary(shown.Id);shown=null;Refresh();}}){name="removeBoundary",text="Usuń punkt",focusable=false});
            root.Add(new Button(()=>{app.CompileNetwork();Refresh();}){name="checkTrafficAccess",text="Sprawdź dostępność",tooltip="Kompiluje graf i sprawdza osiągalne cele dla samochodów. Nie uruchamia pojazdów.",focusable=false});summary=new Label{name="boundarySummary"};summary.AddToClassList("help");root.Add(summary);Refresh();
        }
        private DoubleField Number(string id,string label,string tip)
        {var field=new DoubleField(label){name=id,tooltip=tip,isDelayed=true,formatString="0.###"};field.AddToClassList("number");properties.Add(field);field.RegisterValueChangedCallback(_=>Apply());return field;}
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel","physicalPanel","elevationPanel","speedPanel","junctionTrafficPanel","crossingPanel","signalPanel","boundaryPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")&&(n!="physicalPanel"&&n!="elevationPanel"&&n!="speedPanel"&&n!="junctionTrafficPanel"&&n!="crossingPanel"&&n!="signalPanel"&&n!="boundaryPanel"||document.Q<Foldout>(n).value)));
        public void Refresh()
        {
            var road=tool.CrossingRoad;bool visible=road!=null,hidden=root.ClassListContains("hidden");root.EnableInClassList("hidden",!visible);if(hidden==visible)Expand();if(!visible){shown=null;roadId=null;return;}refreshing=true;
            try
            {
                if(roadId!=road.Id){roadId=road.Id;selectedEnd=tool.SpeedPlacementStation<=tool.InspectBoundary(RoadEnd.Start).Frame.Axis.Length/2?RoadEnd.Start:RoadEnd.End;shown=null;}
                var picked=tool.PickedBoundary;if(picked!=null&&lastPick!=picked.Id){selectedEnd=picked.End;root.value=true;}lastPick=picked?.Id;end.SetValueWithoutNotify(selectedEnd==RoadEnd.Start?"Początek":"Koniec");var geometry=tool.InspectBoundary(selectedEnd);var boundary=tool.RoadBoundaries.SingleOrDefault(b=>b.End==selectedEnd);add.EnableInClassList("hidden",boundary!=null);add.SetEnabled(geometry.Valid);properties.EnableInClassList("hidden",boundary==null);
                if(boundary!=null){if(!ReferenceEquals(shown,boundary)){shown=boundary;name.SetValueWithoutNotify(boundary.Name);source.SetValueWithoutNotify(boundary.SourceWeight);destination.SetValueWithoutNotify(boundary.DestinationWeight);}source.SetEnabled(geometry.Sources.Count>0||boundary.SourceWeight>0);destination.SetEnabled(geometry.Destinations.Count>0||boundary.DestinationWeight>0);}else shown=null;
                summary.text=geometry.Error??$"Pasy źródła: {geometry.Sources.Count} · celu: {geometry.Destinations.Count}.";var snapshot=app.CurrentCompilation?.Snapshot;if(boundary!=null&&geometry.Valid&&snapshot!=null&&boundary.SourceWeight>0){var choices=snapshot.ReachableTrafficDestinations(boundary.Id);summary.text+=$"\nOsiągalne cele (auta): {choices.Count}.";foreach(var choice in choices.Take(3))summary.text+=$"\n{snapshot.TrafficBoundaries.Single(b=>b.Id==choice.Boundary).Name}: {choice.Probability:P0}";}
            }
            catch(ArgumentException e){summary.text=e.Message;add.SetEnabled(false);properties.AddToClassList("hidden");}
            finally{refreshing=false;}
        }
        private void Apply()
        {if(refreshing||shown==null)return;try{tool.ChangeBoundary(new TrafficBoundary(shown.Id,shown.RoadId,shown.End,name.value,source.value,destination.value));}catch(ArgumentException e){tool.ReportStatus(e.Message);}shown=null;Refresh();}
    }
}
