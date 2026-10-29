using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    /// <summary>Property patches apply atomically to the current selection. Mixed fields never copy unrelated values.</summary>
    internal sealed class RoadProfilePanel
    {
        private readonly VisualElement document,root,rows,relations,details;
        private readonly RoadEditingTool tool;
        private readonly Label report,debug,selectionLabel;
        private readonly DropdownField preset;
        private Road[] sources=Array.Empty<Road>();
        private RoadProfileDefinition[] values;
        private RoadProfileDefinition lastNew;
        private readonly HashSet<int> expandedLanes=new HashSet<int>();
        private bool showDebug;
        private static readonly string[] Types={"Ruch","Skręt","Włączenie","Wyłączenie","Autobusowy","Pobocze","Separator","Chodnik","Droga rowerowa","Chodnik i rowery","Pas awaryjny"};
        private static readonly string[] Edges={"Linia ciągła","Chodnik","Droga rowerowa","Chodnik i rowery","Pobocze","Pas awaryjny"};
        private static readonly string[] Marks={"Brak","Przerywana","Ciągła","Podwójna ciągła"};
        public RoadProfilePanel(VisualElement document,RoadEditingTool tool,RoadEditorViewport viewport)
        {
            this.document=document;this.tool=tool;root=document.Q("laneEditor");rows=document.Q("laneRows");relations=document.Q("laneRelations");details=document.Q("laneControls");
            report=document.Q<Label>("laneReport");debug=document.Q<Label>("laneDebug");selectionLabel=document.Q<Label>("profileSelection");
            preset=document.Q<DropdownField>("roadPreset");preset.choices=new[]{"Wybierz szablon…"}.Concat(RoadProfiles.Names).ToList();preset.SetValueWithoutNotify(preset.choices[0]);
            preset.RegisterValueChangedCallback(_=>{if(preset.index<=0)return;int index=preset.index-1;
                Edit((p,r)=>r==null?RoadProfiles.Create(index,tool.LaneWidth):RoadProfiles.MatchToRoad(RoadProfiles.Create(index,tool.LaneWidth),r),"Ustaw szablon przekroju");
                preset.SetValueWithoutNotify(preset.choices[0]);});
            document.Q<Button>("lanesToggle").clicked+=()=>{root.ToggleInClassList("hidden");Expand();Refresh();};
            document.Q<Button>("addLane").clicked+=()=>Edit((p,r)=>
            {
                if(p.Lanes.Count>=16)throw new ArgumentException("Panel obsługuje do 16 pasów.");
                var lanes=p.Lanes.ToList();int index=lanes.Count;while(index>0&&lanes[index-1].IsRoadside)index--;var old=lanes[Math.Max(0,index-1)];
                if(index>0&&old.RightMarking==BoundaryMarking.Solid&&old.IsMotorLane)lanes[index-1]=Copy(old,marking:BoundaryMarking.Dashed);
                lanes.Insert(index,new Lane(EntityId.New(),old.Kind==LaneKind.Median?LaneDirection.AlongAlignment:old.Direction,new MeasuredValue(3.5,DataStatus.Manual),carriageway:old.Carriageway));
                return Def(p,lanes:lanes);
            },"Dodaj pas");
            document.Q<Button>("addLaneRelation").clicked+=()=>Edit((p,r)=>
            {
                int i=Enumerable.Range(1,p.Lanes.Count-1).FirstOrDefault(j=>p.Lanes[j-1].IsTrafficLane&&p.Lanes[j].IsTrafficLane&&p.Lanes[j-1].Direction==p.Lanes[j].Direction);
                if(i==0)throw new ArgumentException("Brak sąsiednich pasów o zgodnym kierunku.");
                return Def(p,relations:p.Relations.Concat(new[]{new LaneRelation(EntityId.New(),p.Lanes[i-1].Id,p.Lanes[i].Id,LaneRelationKind.LaneChange,0,1)}));
            },"Dodaj relację",false);
            document.Q<Button>("laneDebugToggle").clicked+=()=>{showDebug=!showDebug;debug.EnableInClassList("hidden",!showDebug);};
            Refresh();
        }
        public bool HasTextFocus(VisualElement focused)=>focused!=null&&root.Contains(focused);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",!root.ClassListContains("hidden")||!document.Q("viewSettings").ClassListContains("hidden")||!document.Q("roadProperties").ClassListContains("hidden")||!document.Q("networkPanel").ClassListContains("hidden")||!document.Q("junctionPanel").ClassListContains("hidden")||(!document.Q("physicalPanel").ClassListContains("hidden")&&document.Q<Foldout>("physicalPanel").value)||(!document.Q("elevationPanel").ClassListContains("hidden")&&document.Q<Foldout>("elevationPanel").value)||(!document.Q("speedPanel").ClassListContains("hidden")&&document.Q<Foldout>("speedPanel").value)||(!document.Q("junctionTrafficPanel").ClassListContains("hidden")&&document.Q<Foldout>("junctionTrafficPanel").value)||(!document.Q("crossingPanel").ClassListContains("hidden")&&document.Q<Foldout>("crossingPanel").value)||(!document.Q("signalPanel").ClassListContains("hidden")&&document.Q<Foldout>("signalPanel").value)||(!document.Q("boundaryPanel").ClassListContains("hidden")&&document.Q<Foldout>("boundaryPanel").value));
        public void Refresh()
        {
            var current=tool.Mode==RoadToolMode.Select?tool.SelectedRoads.ToArray():Array.Empty<Road>();
            if(values!=null&&sources.SequenceEqual(current)&&(current.Length>0||ReferenceEquals(lastNew,tool.NewProfile)))return;
            sources=current;lastNew=tool.NewProfile;
            values=current.Length==0?new[]{tool.NewProfile}:current.Select(RoadProfileDefinition.FromRoad).ToArray();
            Rebuild();
        }
        private void Edit(Func<RoadProfileDefinition,Road,RoadProfileDefinition> change,string description,bool repair=true)
        {
            try
            {
                var current=tool.Mode==RoadToolMode.Select?tool.SelectedRoads.ToArray():Array.Empty<Road>();
                if(!sources.SequenceEqual(current)){Refresh();report.text="Zaznaczenie zmieniło się. Ponów zmianę.";return;}
                var next=values.Select((p,i)=>
                {
                    var road=sources.Length>0?sources[i]:null;var edited=change(p,road);
                    double length=road==null?100:AlignmentTable.Build(road.Alignment,road.Elevation).Length;
                    if(repair)edited=RoadProfiles.RepairRelations(edited,length);
                    var candidate=road??RoadAuthoring.Segment(EntityId.New(),"Przekrój nowych dróg",AlignmentSegment.Line(new WorldPoint(0,0,0),new WorldPoint(100,0,0)),edited.Lanes,0,0);
                    RoadGeometry.Build(road==null?edited.Apply(candidate):RoadProfiles.PreserveEndpointPositions(road,edited.Apply(candidate)));return edited;
                }).ToArray();
                bool ok=sources.Length==0?tool.ApplyProfile(next[0]):tool.ApplyProfiles(sources.Select((r,i)=>(r.Id,profile:next[i])).ToDictionary(p=>p.Id,p=>p.profile),description);
                string message=tool.Status;
                if(ok){values=null;Refresh();report.text=message;}
                else{Rebuild();report.text=message;}
            }
            catch(ArgumentException e){Rebuild();report.text=e.Message;tool.ReportStatus("Nie zmieniono przekroju: "+e.Message);}
            catch(InvalidOperationException e){Rebuild();report.text=e.Message;tool.ReportStatus("Nie zmieniono przekroju: "+e.Message);}
        }
        private void LaneEdit(int index,Func<Lane,RoadProfileDefinition,Lane> edit,string description,bool repair=true)=>
            Edit((p,r)=>index>=p.Lanes.Count?p:Def(p,lanes:p.Lanes.Select((l,i)=>i==index?edit(l,p):l)),description,repair);
        private static RoadProfileDefinition Def(RoadProfileDefinition p,IEnumerable<Lane> lanes=null,IEnumerable<LaneRelation> relations=null,CrossSectionAnchor? anchor=null,double? offset=null,BoundaryMarking? left=null)=>
            new RoadProfileDefinition(p.Name,lanes??p.Lanes,relations??p.Relations,anchor??p.Anchor,offset??p.Offset,left??p.LeftMarking);
        private static Lane Copy(Lane l,LaneDirection? direction=null,LaneKind? kind=null,VehicleAccess? access=null,BoundaryMarking? marking=null,LaneTurns? turns=null,int? carriageway=null,LaneWidthProfile profile=null,bool replaceProfile=false)=>
            new Lane(l.Id,direction??l.Direction,l.WidthMetres,kind??l.Kind,access??l.Access,marking??l.RightMarking,turns??l.Turns,replaceProfile?profile:l.WidthProfile,carriageway??l.Carriageway);
        private void Rebuild()
        {
            rows.Clear();relations.Clear();details.Clear();
            selectionLabel.text=sources.Length==0?"Nowe drogi · zmiany działają od razu":$"Zaznaczono {sources.Length} odc. · — oznacza różne wartości";
            Choice(details,"Oś",new[]{"Środek","Stała lewa","Stała prawa"},values.Select(p=>(int)p.Anchor),v=>Edit((p,r)=>
            {double total=p.Lanes.Sum(l=>l.WidthAt(0,Length(r)));double oldLeft=p.Anchor==CrossSectionAnchor.LeftEdge?p.Offset:p.Anchor==CrossSectionAnchor.RightEdge?p.Offset-total:p.Offset-total/2;
                return Def(p,anchor:(CrossSectionAnchor)v,offset:oldLeft+(v==1?0:v==2?total:total/2));},"Zmień odniesienie przekroju"));
            Number(details,"Odsunięcie [m]",values.Select(p=>p.Offset),v=>Edit((p,r)=>Def(p,offset:v),"Zmień odsunięcie przekroju"));
            foreach(bool left in new[]{true,false})
                Choice(details,left?"Lewy bok":"Prawy bok",Edges,values.Select(p=>EdgeIndex(left?p.Lanes[0]:p.Lanes[p.Lanes.Count-1])),
                    v=>Edit((p,r)=>RoadProfiles.WithRoadside(p,left,v),"Zmień bok drogi"));
            for(int i=0;i<values.Max(p=>p.Lanes.Count);i++)LaneRow(i);
            for(int i=0;i<values.Max(p=>p.Relations.Count);i++)RelationRow(i);
            debug.text=string.Join("\n",values.Select((p,i)=>$"Odcinek {i+1}: "+string.Join(", ",p.Lanes.Select(l=>$"{l.Id} {l.Direction}"))+$" · relacje {p.Relations.Count}"));
            report.text="Zmiany są stosowane od razu. Ctrl+Z / Ctrl+Y obejmuje parametry i zaznaczenie.";
        }
        private double Length(Road r)=>r==null?100:AlignmentTable.Build(r.Alignment,r.Elevation).Length;
        private static int EdgeIndex(Lane l)=>l.Kind==LaneKind.Sidewalk?1:l.Kind==LaneKind.Cycleway?2:l.Kind==LaneKind.SharedPath?3:l.Kind==LaneKind.Shoulder?4:l.Kind==LaneKind.EmergencyLane?5:0;
        private void LaneRow(int index)
        {
            var lanes=values.Where(p=>index<p.Lanes.Count).Select(p=>p.Lanes[index]).ToArray();bool missing=lanes.Length!=values.Length;
            var box=new VisualElement();box.AddToClassList("lane-card");rows.Add(box);
            var header=new VisualElement();header.AddToClassList("row");box.Add(header);
            string title=$"Element {index+1}";
            if(lanes.All(l=>l.IsMotorLane))
            {
                var numbers=values.Where(p=>index<p.Lanes.Count).Select(p=>p.Lanes.Take(index+1).Count(l=>l.IsMotorLane)).Distinct().ToArray();
                title=numbers.Length==1?$"Pas {numbers[0]}":"Pas ruchu";
            }
            else if(lanes.All(l=>l.Kind==lanes[0].Kind))title=(index==0?"Lewy bok · ":values.All(p=>index==p.Lanes.Count-1)?"Prawy bok · ":"")+Types[(int)lanes[0].Kind];
            header.Add(new Label(title+(missing?$" ({lanes.Length}/{values.Length} odc.)":"")));
            void Button(string text,Action click,bool enabled=true){var b=new Button(click){text=text,focusable=false};b.SetEnabled(enabled);header.Add(b);}
            void Move(int delta)=>Edit((p,r)=>
            {if(index>=p.Lanes.Count||index+delta<0||index+delta>=p.Lanes.Count)return p;var list=p.Lanes.ToList();var lane=list[index];list.RemoveAt(index);list.Insert(index+delta,lane);return Def(p,lanes:list);},"Przestaw pas");
            Button("↑",()=>Move(-1),index>0);Button("↓",()=>Move(1),values.Any(p=>index+1<p.Lanes.Count));
            Button("Usuń",()=>Edit((p,r)=>{if(index>=p.Lanes.Count)return p;if(p.Lanes.Count==1)throw new ArgumentException("Droga musi zachować co najmniej jeden element przekroju.");return Def(p,lanes:p.Lanes.Where((l,i)=>i!=index));},"Usuń pas"));
            if(lanes.Any(l=>l.IsTrafficLane))
                Choice(box,"Kierunek",new[]{"Z osią →","Przeciwnie ←"},lanes.Select(l=>(int)l.Direction),v=>LaneEdit(index,(l,p)=>l.IsTrafficLane?Copy(l,direction:(LaneDirection)v):l,"Zmień kierunek pasów"),missing);
            Number(box,"Szerokość [m]",lanes.Select(l=>l.WidthMetres.Value??double.NaN),v=>LaneEdit(index,(l,p)=>
            {if(v<0.2||v>10)throw new ArgumentException("Szerokość: 0,2–10 m.");return l.WithWidth(v);},"Zmień szerokości pasów"),missing);
            var more=new VisualElement();more.EnableInClassList("hidden",!expandedLanes.Contains(index));
            box.Add(new Button(()=>{if(!expandedLanes.Add(index))expandedLanes.Remove(index);more.EnableInClassList("hidden",!expandedLanes.Contains(index));}){text="Opcje pasa",focusable=false});box.Add(more);
            Choice(more,"Typ",Types,lanes.Select(l=>(int)l.Kind),v=>LaneEdit(index,(l,p)=>Copy(l,kind:(LaneKind)v,
                access:v==(int)LaneKind.Median||v==(int)LaneKind.Sidewalk||v==(int)LaneKind.Shoulder?VehicleAccess.None:v==(int)LaneKind.Cycleway||v==(int)LaneKind.SharedPath?VehicleAccess.Bicycles:v==(int)LaneKind.Bus?VehicleAccess.Buses|VehicleAccess.Emergency:v==(int)LaneKind.EmergencyLane?VehicleAccess.Emergency:l.Kind==LaneKind.Median||l.IsRoadside?VehicleAccess.All:l.Access),"Zmień typ pasów"),missing);
            if(values.Any(p=>index+1<p.Lanes.Count))
                Choice(more,"Prawa linia",Marks,lanes.Select(l=>(int)l.RightMarking),v=>LaneEdit(index,(l,p)=>Copy(l,marking:index==p.Lanes.Count-1?BoundaryMarking.Solid:(BoundaryMarking)v),"Zmień oznakowanie"),missing);
            Number(more,"Jezdnia",lanes.Select(l=>(double)l.Carriageway),v=>LaneEdit(index,(l,p)=>
            {if(v<0||v>64||Math.Truncate(v)!=v)throw new ArgumentException("Numer jezdni: liczba całkowita 0–64.");return Copy(l,carriageway:(int)v);},"Zmień grupę jezdni"),missing);
            Choice(more,"Profil",new[]{"Stała","Pojawia się","Kończy się","0 → pełny → 0","Zapisany profil"},values.Where(p=>index<p.Lanes.Count).Select(p=>Variation(p.Lanes[index])),
                v=>LaneEdit(index,(l,p)=>Copy(l,profile:MakeWidth(l,v,0.75,0.9),replaceProfile:true),"Zmień profile szerokości"),missing);
            Number(more,"Od [%]",lanes.Select(l=>Bounds(l).from*100),v=>LaneEdit(index,(l,p)=>Copy(l,profile:MakeWidth(l,Variation(l),v/100,Bounds(l).to),replaceProfile:true),"Zmień początek przejścia"),missing);
            Number(more,"Do [%]",lanes.Select(l=>Bounds(l).to*100),v=>LaneEdit(index,(l,p)=>Copy(l,profile:MakeWidth(l,Variation(l),Bounds(l).from,v/100),replaceProfile:true),"Zmień koniec przejścia"),missing);
            foreach(var bit in new[]{VehicleAccess.Cars,VehicleAccess.Heavy,VehicleAccess.Buses,VehicleAccess.Emergency,VehicleAccess.Bicycles})
            {
                var captured=bit;string label=bit==VehicleAccess.Cars?"Samochody":bit==VehicleAccess.Heavy?"Ciężarowe":bit==VehicleAccess.Buses?"Autobusy":bit==VehicleAccess.Emergency?"Służby":"Rowery";
                Check(more,label,lanes.Select(l=>(l.Access&captured)!=0),v=>LaneEdit(index,(l,p)=>Copy(l,access:v?l.Access|captured:l.Access&~captured),"Zmień dostęp pojazdów"),missing);
            }
            foreach(var bit in new[]{LaneTurns.Straight,LaneTurns.Left,LaneTurns.Right,LaneTurns.UTurn})
            {
                var captured=bit;string label=bit==LaneTurns.Straight?"Prosto":bit==LaneTurns.Left?"Lewo":bit==LaneTurns.Right?"Prawo":"Zawracanie";
                Check(more,label,lanes.Select(l=>(l.Turns&captured)!=0),v=>LaneEdit(index,(l,p)=>Copy(l,turns:v?l.Turns|captured:l.Turns&~captured),"Zmień strzałki"),missing);
            }
        }
        private static int Variation(Lane l)=>l.WidthProfile==null?0:l.WidthProfile.Coordinate!=WidthCoordinate.RoadFraction?4:
            l.WidthProfile.Keys[0].Width==0?(l.WidthProfile.Keys.Last().Width==0?3:1):l.WidthProfile.Keys.Last().Width==0?2:4;
        private static (double from,double to) Bounds(Lane l)=>l.WidthProfile!=null&&l.WidthProfile.Coordinate==WidthCoordinate.RoadFraction&&l.WidthProfile.Keys.Count>=4?
            (l.WidthProfile.Keys[1].Position,l.WidthProfile.Keys[l.WidthProfile.Keys.Count-2].Position):(0.2,0.8);
        private static LaneWidthProfile MakeWidth(Lane lane,int variation,double from,double to)
        {
            if(variation==0)return null;if(variation==4)return lane.WidthProfile;
            if(from<=0||to>=1||from>=to)throw new ArgumentException("Zakres musi spełniać 0 < od < do < 100%.");
            double w=lane.WidthMetres.Value??throw new ArgumentException("Najpierw określ szerokość pasa.");
            return variation==3?new LaneWidthProfile(new[]{new LaneWidthKey(0,0),new LaneWidthKey(from,w),new LaneWidthKey(to,w),new LaneWidthKey(1,0)}):RoadProfiles.Taper(w,variation==1,from,to);
        }
        private void RelationRow(int index)
        {
            var available=values.Where(p=>index<p.Relations.Count).ToArray();var current=available.Select(p=>p.Relations[index]).ToArray();bool missing=available.Length!=values.Length;
            var box=new VisualElement();box.AddToClassList("lane-card");relations.Add(box);box.Add(new Label($"Relacja {index+1}"));
            var names=Enumerable.Range(1,values.Max(p=>p.Lanes.Count)).Select(i=>"Pas "+i).ToArray();
            void Change(Func<LaneRelation,RoadProfileDefinition,LaneRelation> action,string description)=>Edit((p,r)=>
                index>=p.Relations.Count?p:Def(p,relations:p.Relations.Select((old,i)=>i==index?action(old,p):old)),description,false);
            Choice(box,"Z",names,available.Select(p=>p.Lanes.ToList().FindIndex(l=>l.Id==p.Relations[index].From)),v=>Change((old,p)=>
                new LaneRelation(old.Id,TargetLane(p,v),old.To,old.Kind,old.Start,old.End),"Zmień źródło relacji"),missing);
            Choice(box,"Do",names,available.Select(p=>p.Lanes.ToList().FindIndex(l=>l.Id==p.Relations[index].To)),v=>Change((old,p)=>
                new LaneRelation(old.Id,old.From,TargetLane(p,v),old.Kind,old.Start,old.End),"Zmień cel relacji"),missing);
            Choice(box,"Rodzaj",new[]{"Scalenie","Rozdzielenie","Zmiana pasa"},current.Select(r=>(int)r.Kind),v=>Change((old,p)=>
                new LaneRelation(old.Id,old.From,old.To,(LaneRelationKind)v,old.Start,old.End),"Zmień rodzaj relacji"),missing);
            Number(box,"Od [%]",current.Select(r=>r.Start*100),v=>Change((old,p)=>new LaneRelation(old.Id,old.From,old.To,old.Kind,v/100,old.End),"Zmień początek relacji"),missing);
            Number(box,"Do [%]",current.Select(r=>r.End*100),v=>Change((old,p)=>new LaneRelation(old.Id,old.From,old.To,old.Kind,old.Start,v/100),"Zmień koniec relacji"),missing);
            box.Add(new Button(()=>Edit((p,r)=>index>=p.Relations.Count?p:Def(p,relations:p.Relations.Where((_,i)=>i!=index)),"Usuń relację",false)){text="Usuń relację",focusable=false});
        }
        private static void Number(VisualElement parent,string label,IEnumerable<double> values,Action<double> change,bool missing=false)
        {
            var list=values.ToArray();bool mixed=missing||list.Any(v=>double.IsNaN(v))||list.Any(v=>Math.Abs(v-list[0])>1e-7);
            var field=new MixedDoubleField(label){isDelayed=true,showMixedValue=mixed};field.SetValueWithoutNotify(mixed?double.NaN:list[0]);
            field.AddToClassList("number");parent.Add(field);
            field.RegisterValueChangedCallback(e=>{if(double.IsNaN(e.newValue)||double.IsInfinity(e.newValue))return;change(e.newValue);});
        }
        private static EntityId TargetLane(RoadProfileDefinition p,int index)=>index>=0&&index<p.Lanes.Count?p.Lanes[index].Id:throw new ArgumentException("Nie wszystkie fragmenty mają wybrany pas.");
        private static void Choice(VisualElement parent,string label,IEnumerable<string> choices,IEnumerable<int> values,Action<int> change,bool missing=false)
        {
            var list=values.ToArray();bool mixed=missing||list.Any(v=>v!=list[0]);var names=choices.ToList();if(mixed)names.Insert(0,"—");
            var field=new DropdownField(label,names,mixed?0:list[0]);field.showMixedValue=mixed;field.AddToClassList("number");parent.Add(field);
            field.RegisterValueChangedCallback(_=>{if(mixed&&field.index==0)return;change(field.index-(mixed?1:0));});
        }
        private static void Check(VisualElement parent,string label,IEnumerable<bool> values,Action<bool> change,bool missing)
        {
            var list=values.ToArray();var field=new Toggle(label){value=list[0],showMixedValue=missing||list.Any(v=>v!=list[0])};parent.Add(field);
            field.RegisterValueChangedCallback(e=>change(e.newValue));
        }
    }
}

