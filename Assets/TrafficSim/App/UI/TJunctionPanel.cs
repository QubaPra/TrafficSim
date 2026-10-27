using System;
using System.Linq;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class TJunctionPanel
    {
        private readonly VisualElement document,root;
        private readonly RoadEditingTool tool;
        private TJunction selected;
        private TJunctionSettings displayed;
        private RoadToolMode previousMode;
        private bool expandedMovements;
        private bool geometryLocked;
        public TJunctionPanel(VisualElement document,RoadEditingTool tool)
        {
            this.document=document;this.tool=tool;root=document.Q("junctionPanel");
            document.Q<Button>("junctionTool").clicked+=()=>{tool.ToggleMode(RoadToolMode.JunctionT);root.RemoveFromClassList("hidden");Expand();};
            document.Q<Button>("junctionToggle").clicked+=()=>{root.ToggleInClassList("hidden");Expand();};Refresh();
        }
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")));
        public void Refresh()
        {
            var junction=tool.Mode==RoadToolMode.Select?tool.SelectedJunction:null;var settings=junction?.Settings??tool.JunctionSettings;
            bool locked=junction!=null&&tool.JunctionGeometryLocked;
            if(ReferenceEquals(selected,junction)&&ReferenceEquals(displayed,settings)&&previousMode==tool.Mode&&geometryLocked==locked)return;
            bool changed=junction!=null&&!ReferenceEquals(selected,junction),leaving=selected!=null&&junction==null&&tool.Mode!=RoadToolMode.JunctionT;selected=junction;displayed=settings;previousMode=tool.Mode;geometryLocked=locked;
            if(leaving){root.AddToClassList("hidden");Expand();}
            if(changed||tool.Mode==RoadToolMode.JunctionT)
            {root.RemoveFromClassList("hidden");document.Q("roadProperties").AddToClassList("hidden");document.Q("laneEditor").AddToClassList("hidden");Expand();}Rebuild();
        }
        private void Rebuild()
        {
            root.Clear();root.Add(new Label(selected==null?"Nowe skrzyżowanie T":$"T · przejazdy {selected.Movements.Count(m=>m.Enabled)}/{selected.Movements.Count}"){tooltip=geometryLocked?"Odłącz zewnętrzne drogi i reguły przed zmianą geometrii. Dozwolone przejazdy pozostają edytowalne.":"Wloty są częścią T. Drogi podłączaj do ich zewnętrznych zaczepów. Pierwszeństwo i sygnalizacja zostaną dodane osobno."});
            var count=new DropdownField("Przekrój",new System.Collections.Generic.List<string>{"1+1","2+2"},displayed.LanesPerDirection-1);count.AddToClassList("number");root.Add(count);
            DoubleField Number(string name,double value,string tip)
            {var field=new DoubleField(name){isDelayed=true,tooltip=tip};field.AddToClassList("number");field.SetValueWithoutNotify(value);root.Add(field);return field;}
            var width=Number("Pas [m]",displayed.LaneWidth,"Szerokość każdego pasa ruchu. Pobocza mają po 0,75 m.");
            var radius=Number("Promień [m]",displayed.Radius,"Odległość środka od wlotu. Za mały promień jest odrzucany.");
            var approach=Number("Wlot [m]",displayed.ApproachLength,"Długość prostych wlotów od brzegu skrzyżowania do zewnętrznych zaczepów.");
            var yaw=Number("Obrót [°]",displayed.YawDegrees,"Obrót całego T względem osi X mapy.");
            var height=Number("Poziom Y [m]",displayed.Height,"Wspólna płaska wysokość T i jego trzech wlotów.");
            count.SetEnabled(!geometryLocked);foreach(var field in new[]{width,radius,approach,yaw,height})field.SetEnabled(!geometryLocked);
            void Edit()
            {
                try{tool.SetJunctionSettings(new TJunctionSettings(radius.value,approach.value,width.value,count.index+1,yaw.value,height.value));}
                catch(ArgumentException e){tool.ReportStatus(e.Message);}
                displayed=null;Refresh();
            }
            count.RegisterValueChangedCallback(_=>Edit());foreach(var field in new[]{width,radius,approach,yaw,height})field.RegisterValueChangedCallback(_=>Edit());
            var paths=new Toggle("Pokaż tory pasów"){value=tool.ShowJunctionPaths,focusable=false};root.Add(paths);paths.RegisterValueChangedCallback(e=>tool.ShowJunctionPaths=e.newValue);
            if(selected!=null)
            {
                var details=new VisualElement();details.EnableInClassList("hidden",!expandedMovements);root.Add(new Button(()=>{expandedMovements=!expandedMovements;details.EnableInClassList("hidden",!expandedMovements);}){text="Dozwolone przejazdy",focusable=false});root.Add(details);
                foreach(var movement in selected.Movements)
                {
                    int from=selected.Arms.ToList().IndexOf(movement.From.RoadId)+1,to=selected.Arms.ToList().IndexOf(movement.To.RoadId)+1;var id=movement.Id;
                    var field=new Toggle($"{from} → {to} · "+(movement.Turn==JunctionTurn.Straight?"wprost":movement.Turn==JunctionTurn.Left?"lewo":"prawo")){value=movement.Enabled,focusable=false};details.Add(field);
                    field.RegisterValueChangedCallback(e=>{tool.SetJunctionMovement(id,e.newValue);displayed=null;Refresh();});
                }
            }
        }
    }
}
