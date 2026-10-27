using System;
using System.Linq;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class JunctionPanel
    {
        private readonly VisualElement document,root;
        private readonly RoadEditingTool tool;
        private Junction selected;
        private JunctionSettings displayed;
        private RoadToolMode previousMode;
        private bool expandedMovements;
        private bool geometryLocked;
        private readonly System.Collections.Generic.HashSet<int> expandedApproaches=new System.Collections.Generic.HashSet<int>();
        public JunctionPanel(VisualElement document,RoadEditingTool tool)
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
            root.Clear();root.Add(new Label(selected==null?"Szablon T · niezależne wloty":$"Skrzyżowanie · przejazdy {selected.Movements.Count(m=>m.Enabled)}/{selected.Movements.Count}"){tooltip=geometryLocked?"Odłącz zewnętrzne drogi i reguły przed zmianą geometrii. Dozwolone przejazdy pozostają edytowalne.":"Wloty są częścią T. Drogi podłączaj do ich zewnętrznych zaczepów. Pierwszeństwo i sygnalizacja zostaną dodane osobno."});
            void Apply(JunctionSettings settings)
            {
                try{tool.SetJunctionSettings(settings);}catch(ArgumentException e){tool.ReportStatus(e.Message);}
                displayed=null;Refresh();
            }
            void Number(VisualElement parent,string key,string label,double value,Action<double> change,string tip)
            {
                var field=new DoubleField(label){name=key,isDelayed=true,tooltip=tip};field.AddToClassList("number");field.SetValueWithoutNotify(value);field.SetEnabled(!geometryLocked);parent.Add(field);
                field.RegisterValueChangedCallback(e=>{try{change(e.newValue);}catch(ArgumentException error){tool.ReportStatus(error.Message);displayed=null;Refresh();}});
            }
            Number(root,"junctionYaw","Obrót [°]",displayed.YawDegrees,v=>Apply(displayed.WithGlobal(yaw:v)),"Obrót całego skrzyżowania; kąty wlotów są niezależne.");
            Number(root,"junctionHeight","Poziom Y [m]",displayed.Height,v=>Apply(displayed.WithGlobal(height:v)),"Wspólna płaska wysokość powierzchni. Edycja podłączonych wlotów zostanie rozszerzona w następnym kroku.");
            for(int i=0;i<displayed.Approaches.Count;i++)
            {
                int index=i;var approach=displayed.Approaches[i];var body=new VisualElement();body.EnableInClassList("hidden",!expandedApproaches.Contains(i));
                root.Add(new Button(()=>{if(!expandedApproaches.Add(index))expandedApproaches.Remove(index);body.EnableInClassList("hidden",!expandedApproaches.Contains(index));})
                    {text=$"Wlot {i+1} · {approach.Incoming} → {approach.Outgoing} · {approach.AngleDegrees:0.#}°",focusable=false});root.Add(body);
                void Change(JunctionApproach a)=>Apply(displayed.WithApproach(index,a));
                Number(body,$"approachAngle{index}","Kąt [°]",approach.AngleDegrees,v=>Change(approach.With(angle:v)),"Kierunek pojedynczego wlotu względem obrotu całego skrzyżowania.");
                Number(body,$"approachDistance{index}","Odległość [m]",approach.Distance,v=>Change(approach.With(distance:v)),"Odległość wewnętrznego końca wlotu od środka.");
                Number(body,$"approachLength{index}","Długość [m]",approach.Length,v=>Change(approach.With(length:v)),"Długość wlotu do zewnętrznych zaczepów.");
                void Count(string key,string label,int value,bool incoming)
                {
                    var field=new IntegerField(label){name=key,isDelayed=true};field.AddToClassList("number");field.SetValueWithoutNotify(value);field.SetEnabled(!geometryLocked);body.Add(field);
                    field.RegisterValueChangedCallback(e=>{try{Change(incoming?approach.With(incoming:e.newValue):approach.With(outgoing:e.newValue));}catch(ArgumentException error){tool.ReportStatus(error.Message);displayed=null;Refresh();}});
                }
                Count($"incoming{index}","Wjazd [pasy]",approach.Incoming,true);Count($"outgoing{index}","Wyjazd [pasy]",approach.Outgoing,false);
                Number(body,$"approachWidth{index}","Pas [m]",approach.LaneWidth,v=>Change(approach.With(width:v)),"Szerokość pasów tego wlotu.");
                Number(body,$"leftShoulder{index}","Lewe pob. [m]",approach.LeftShoulder,v=>Change(approach.With(left:v)),"Szerokość powierzchni pobocza po lewej względem osi wychodzącej ze skrzyżowania.");
                Number(body,$"rightShoulder{index}","Prawe pob. [m]",approach.RightShoulder,v=>Change(approach.With(right:v)),"Pobocze łączy się z poboczem sąsiedniego wlotu w narożniku.");
            }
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
