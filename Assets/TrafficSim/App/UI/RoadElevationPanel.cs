using System;
using System.Linq;
using TrafficSim.Geometry;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class RoadElevationPanel
    {
        private readonly VisualElement document;private readonly Foldout root;private readonly RoadEditingTool tool;private readonly ElevationProfilePlot plot;private readonly Label summary;private readonly DropdownField shape;private readonly DoubleField from,rampLength,start,end,limit;private Road shown;private double length;
        public RoadElevationPanel(VisualElement document,RoadEditingTool tool)
        {
            this.document=document;this.tool=tool;root=document.Q<Foldout>("elevationPanel");root.RegisterValueChangedCallback(e=>{if(e.target==root)Expand();});
            shape=new DropdownField("Profil",new System.Collections.Generic.List<string>{"Liniowy","Gładki S"},1){name="rampShape",tooltip="Zmiana od razu zastępuje profil w wybranym zakresie. Liniowy ma stały spadek; Gładki S łagodnie rozpoczyna i kończy najazd."};shape.AddToClassList("number");root.Add(shape);
            start=Number(root,"rampStartHeight","Początek Y [m]","Poziom przed najazdem.");end=Number(root,"rampEndHeight","Koniec Y [m]","Poziom za najazdem. Zmiana dopasowuje połączone zwykłe drogi, zachowując ich dalsze końce.");
            summary=new Label{name="elevationSummary"};summary.style.whiteSpace=WhiteSpace.Normal;root.Add(summary);plot=new ElevationProfilePlot();root.Add(plot);
            var range=new Foldout{text="Zakres i ograniczenia",value=false};root.Add(range);
            from=Number(range,"rampFrom","Początek s [m]","Pozioma stacja początku najazdu; poza zakresem są płaskie fragmenty.");rampLength=Number(range,"rampLength","Długość [m]","Domyślnie cały odcinek. Najazd musi mieścić się na drodze.");
            limit=Number(range,"profileGradeLimit","Limit spadku [%]","Limit modelu tej operacji; nie jest wyborem normy drogowej.",true);
            range.Add(new Button(()=>{from.SetValueWithoutNotify(0);rampLength.SetValueWithoutNotify(length);Apply();}){name="rampFullLength",text="Cały odcinek",focusable=false});shape.RegisterValueChangedCallback(_=>Apply());Refresh();
        }
        private DoubleField Number(VisualElement parent,string name,string label,string tip,bool gradeLimit=false)
        {
            var field=new DoubleField(label){name=name,isDelayed=true,formatString="0.###",tooltip=tip};field.AddToClassList("number");parent.Add(field);
            field.RegisterValueChangedCallback(e=>{if(gradeLimit){try{tool.SetProfileGradeLimit(e.newValue/100);Apply();}catch(ArgumentException error){tool.ReportStatus(error.Message);Refresh();}}else Apply();});return field;
        }
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel","physicalPanel","elevationPanel","speedPanel","junctionTrafficPanel","crossingPanel","signalPanel","boundaryPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")&&(n!="physicalPanel"&&n!="elevationPanel"&&n!="speedPanel"&&n!="junctionTrafficPanel"&&n!="crossingPanel"&&n!="signalPanel"&&n!="boundaryPanel"||document.Q<Foldout>(n).value)));
        public void Refresh()
        {
            var road=tool.ElevationRoad;bool visible=road!=null;bool hidden=root.ClassListContains("hidden");root.EnableInClassList("hidden",!visible);if(hidden==visible)Expand();if(!visible){shown=null;return;}
            if(!ReferenceEquals(shown,road))
            {
                var axis=AlignmentTable.Build(road.Alignment,road.Elevation);length=axis.Length;bool newSelection=shown==null||shown.Id!=road.Id;shown=road;var p=road.Elevation;
                shape.SetValueWithoutNotify(p.Interpolation==ElevationInterpolation.Linear?"Liniowy":"Gładki S");
                double a=0,b=length;var keys=p.Keys;double y0=axis.PointAt(0).Y,y1=axis.PointAt(road.Alignment.Segments.Count).Y;
                if(!RoadVerticalEditing.HasLegacyAxis(road)&&keys.Count>2&&Math.Abs(y1-y0)>1e-8)
                {for(int i=1;i<keys.Count&&Math.Abs(keys[i-1].Height-y0)<1e-8;i++)a=keys[i-1].Station;for(int i=keys.Count-2;i>=0&&Math.Abs(keys[i+1].Height-y1)<1e-8;i--)b=keys[i+1].Station;}
                if(newSelection||Math.Abs(y1-y0)>1e-8){from.SetValueWithoutNotify(a);rampLength.SetValueWithoutNotify(b-a);}
                start.SetValueWithoutNotify(y0);end.SetValueWithoutNotify(y1);plot.Set(road,tool.Supports);
                summary.text=$"{length:0.#} m · maks. spadek {p.MaximumSlope*100:0.##}%";
            }
            plot.Set(road,tool.Supports);
            limit.SetValueWithoutNotify(tool.ProfileGradeLimit*100);
        }
        private void Apply()
        {
            if(shown==null)return;if(!ReferenceEquals(shown,tool.ElevationRoad)){Refresh();tool.ReportStatus("Droga zmieniła się. Ponów edycję najazdu.");return;}
            bool applied=tool.CreateElevationRamp(from.value,rampLength.value,start.value,end.value,shape.index==0?ElevationInterpolation.Linear:ElevationInterpolation.Smooth);Refresh();if(!applied)summary.text="Zmiana odrzucona — szczegóły w komunikacie.";
        }
    }
}
