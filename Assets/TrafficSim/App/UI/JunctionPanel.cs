using System;
using System.Linq;
using TrafficSim.Network;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Rendering;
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
        private int cornerIndex;
        private EntityId? islandId;
        private int islandVertex;
        private long conversionVersion=-1;
        private EntityId? conversionOwner;
        private RoundaboutSettings conversionSettings;
        private bool conversionExpanded;
        private bool conversionAssist=true;
        private bool expandedRoundShape;
        private readonly System.Collections.Generic.HashSet<int> expandedApproaches=new System.Collections.Generic.HashSet<int>();
        public JunctionPanel(VisualElement document,RoadEditingTool tool)
        {
            this.document=document;this.tool=tool;root=document.Q("junctionPanel");
            document.Q<Button>("junctionTool").clicked+=()=>{tool.ToggleMode(RoadToolMode.JunctionT);root.RemoveFromClassList("hidden");Expand();};
            document.Q<Button>("junctionToggle").clicked+=()=>{root.ToggleInClassList("hidden");Expand();};Refresh();
        }
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel","physicalPanel","elevationPanel","speedPanel","junctionTrafficPanel","crossingPanel","signalPanel","boundaryPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")&&(n!="physicalPanel"&&n!="elevationPanel"&&n!="speedPanel"&&n!="junctionTrafficPanel"&&n!="crossingPanel"&&n!="signalPanel"&&n!="boundaryPanel"||document.Q<Foldout>(n).value)));
        public void Refresh()
        {
            var junction=tool.Mode==RoadToolMode.Select?tool.SelectedJunction:null;var settings=junction?.Settings??tool.JunctionSettings;
            bool locked=junction!=null&&tool.JunctionGeometryLocked;
            if(ReferenceEquals(selected,junction)&&ReferenceEquals(displayed,settings)&&previousMode==tool.Mode&&geometryLocked==locked&&conversionVersion==tool.RoundaboutConversionVersion)return;
            conversionVersion=tool.RoundaboutConversionVersion;
            bool changed=junction!=null&&!ReferenceEquals(selected,junction),leaving=selected!=null&&junction==null&&tool.Mode!=RoadToolMode.JunctionT;selected=junction;displayed=settings;previousMode=tool.Mode;geometryLocked=locked;
            if(leaving){root.AddToClassList("hidden");Expand();}
            if(changed||tool.Mode==RoadToolMode.JunctionT)
            {root.RemoveFromClassList("hidden");document.Q("roadProperties").AddToClassList("hidden");document.Q("laneEditor").AddToClassList("hidden");Expand();}Rebuild();
        }
        private void ConversionPanel()
        {
            if(conversionOwner!=selected.Id)
            {conversionOwner=selected.Id;conversionSettings=RoundaboutConversion.SuggestedSettings(selected);conversionExpanded=false;}
            if(tool.HasRoundaboutConversion){conversionSettings=tool.RoundaboutConversionSettings;conversionAssist=tool.RoundaboutConversionAssist;}
            var body=new Foldout{text="Przekształć w rondo",value=conversionExpanded||tool.HasRoundaboutConversion,name="roundConversion"};root.Add(body);
            body.RegisterValueChangedCallback(e=>{if(e.target==body)conversionExpanded=e.newValue;});
            void Change(RoundaboutSettings value)
            {conversionSettings=value;if(tool.HasRoundaboutConversion)tool.PreviewRoundaboutConversion(value,conversionAssist);displayed=null;Refresh();}
            void Number(string key,string label,double value,Action<double> change,string tip)
            {
                var field=new DoubleField(label){name=key,isDelayed=true,formatString="0.###",tooltip=tip};field.AddToClassList("number");field.SetValueWithoutNotify(value);body.Add(field);
                field.RegisterValueChangedCallback(e=>{try{change(e.newValue);}catch(ArgumentException error){tool.ReportStatus(error.Message);displayed=null;Refresh();}});
            }
            var lanes=new DropdownField("Pasy obwiedni",new System.Collections.Generic.List<string>{"1","2","3"},conversionSettings.LaneCount-1){name="conversionLanes"};lanes.AddToClassList("number");body.Add(lanes);lanes.RegisterValueChangedCallback(_=>Change(conversionSettings.With(lanes:lanes.index+1)));
            Number("conversionDiameter","Wyspa: średnica [m]",conversionSettings.IslandRadius*2,v=>Change(conversionSettings.With(radius:v/2)),"Wyspa od 1 m średnicy. Podgląd dopasuje połączone dojazdy, zachowując ich dalsze końce.");
            Number("conversionWidth","Pas obwiedni [m]",conversionSettings.LaneWidth,v=>Change(conversionSettings.With(width:v)),"Wloty zachowują własne przekroje. Liczba pasów obwiedni musi wystarczyć dla każdego wjazdu i wyjazdu.");
            Number("conversionApron","Pierścień [m]",conversionSettings.ApronWidth,v=>Change(conversionSettings.With(apron:v)),"Przejezdny pierścień poza wyspą; przy małej wyspie zapewnia minimalny promień obwiedni.");
            var assist=new Toggle("Dopasuj kierunki i rozstaw wlotów"){name="conversionAssist",value=conversionAssist,focusable=false,tooltip="Najpierw zachowuje obecny układ. Gdy to niemożliwe, próbuje kierunków promieniowych, potem równomiernego rozstawu bez powiększania wyspy. Dalsze końce dojazdów pozostają. Całą zmianę zobaczysz przed zatwierdzeniem."};body.Add(assist);assist.RegisterValueChangedCallback(e=>{conversionAssist=e.newValue;if(tool.HasRoundaboutConversion)tool.PreviewRoundaboutConversion(conversionSettings,conversionAssist);displayed=null;Refresh();});
            body.Add(new Button(()=>{conversionExpanded=true;tool.PreviewRoundaboutConversion(conversionSettings,conversionAssist);displayed=null;Refresh();}){name="previewRoundConversion",text=tool.HasRoundaboutConversion?"Przelicz podgląd":"Pokaż podgląd",focusable=false,tooltip="Pokazuje całą zmianę bez edycji mapy. Ręczne tory, pary, narożniki i zakazy wymagają rozwiązania przed konwersją; nie zostaną po cichu usunięte."});
            if(tool.HasRoundaboutConversion)
            {
                var status=new Label(tool.PreviewState==RoadPreviewState.Pending?"Obliczanie…":tool.PreviewDiagnostic){name="conversionDiagnostic"};status.style.whiteSpace=WhiteSpace.Normal;body.Add(status);
                var apply=new Button(()=>{tool.ApplyRoundaboutConversion();displayed=null;Refresh();}){name="applyRoundConversion",text="Zatwierdź konwersję",focusable=false,tooltip="Jedna zmiana historii, obejmująca rondo, podłączone drogi i zakotwiczone reguły."};apply.SetEnabled(tool.CanApplyRoundaboutConversion);body.Add(apply);
                body.Add(new Button(()=>{tool.CancelRoundaboutConversion();displayed=null;Refresh();}){name="cancelRoundConversion",text="Anuluj",focusable=false,tooltip="Esc także anuluje podgląd."});
            }
        }
        private void Rebuild()
        {
            root.Clear();root.Add(new Label(selected==null?"Nowy węzeł · niezależne wloty":$"Skrzyżowanie · wloty {selected.Arms.Count} · przejazdy {selected.Movements.Count(m=>m.Enabled)}/{selected.Movements.Count}"){tooltip="Uchwyty edytują wybraną kategorię. H: siatka, Alt: swobodnie. Połączone drogi i reguły są przebudowywane atomowo; sprzeczne ograniczenia odrzucają zmianę."});
            if(selected!=null&&selected.Roundabout==null)
            {ConversionPanel();if(tool.HasRoundaboutConversion)return;}
            if(selected==null)
            {
                var preset=new DropdownField("Szablon",JunctionTemplates.Names.ToList(),tool.JunctionTemplateIndex){name="junctionTemplate",tooltip="Ustawienia początkowe nowego węzła. Wszystkie wloty można później niezależnie zmieniać."};preset.AddToClassList("number");root.Add(preset);
                preset.RegisterValueChangedCallback(_=>{tool.SetJunctionTemplate(preset.index);displayed=null;Refresh();});
            }
            void Apply(JunctionSettings settings)
            {
                try{tool.SetJunctionSettings(settings);}catch(ArgumentException e){tool.ReportStatus(e.Message);}
                displayed=null;Refresh();
            }
            void Number(VisualElement parent,string key,string label,double value,Action<double> change,string tip)
            {
                var field=new DoubleField(label){name=key,isDelayed=true,tooltip=tip,formatString="0.###"};field.AddToClassList("number");field.SetValueWithoutNotify(value);field.SetEnabled(!geometryLocked);parent.Add(field);
                field.RegisterValueChangedCallback(e=>{try{change(e.newValue);}catch(ArgumentException error){tool.ReportStatus(error.Message);displayed=null;Refresh();}});
            }
            Number(root,"junctionYaw","Obrót [°]",displayed.YawDegrees,v=>Apply(displayed.WithGlobal(yaw:v)),"Obrót całego skrzyżowania; kąty wlotów są niezależne.");
            Number(root,"junctionHeight","Poziom Y [m]",displayed.Height,v=>Apply(displayed.WithGlobal(height:v)),"Wspólna płaska wysokość powierzchni. Podłączone drogi dopasowują się do wlotów; sprzeczne ograniczenia blokują zmianę.");
            if(displayed.Roundabout!=null)
            {
                var r=displayed.Roundabout;
                void Round(RoundaboutSettings value){tool.SetRoundaboutSettings(value);displayed=null;Refresh();}
                var lanes=new DropdownField("Pasy obwiedni",new System.Collections.Generic.List<string>{"1","2","3"},r.LaneCount-1){name="roundLaneCount"};lanes.AddToClassList("number");root.Add(lanes);lanes.RegisterValueChangedCallback(_=>Round(r.With(lanes:lanes.index+1)));
                Number(root,"roundIslandDiameter","Wyspa: średnica [m]",2*r.IslandRadius,v=>Round(r.With(radius:v/2)),"Minimum 1 m średnicy wyspy centralnej. Średnica całej jezdni jest większa o pas i pierścień.");
                Number(root,"roundLaneWidth","Pas obwiedni [m]",r.LaneWidth,v=>Round(r.With(width:v)),"Szerokość każdego pasa. Numeracja: 1 przy wyspie, ostatni przy zewnętrznej krawędzi.");
                Number(root,"roundApronWidth","Pierścień [m]",r.ApronWidth,v=>Round(r.With(apron:v)),"Zero usuwa przejezdny pierścień. Jezdnia obwiedniowa pozostaje poza nim.");
                var shapePanel=new Foldout{text="Kształt obwiedni",value=expandedRoundShape,name="roundShape"};root.Add(shapePanel);shapePanel.RegisterValueChangedCallback(e=>expandedRoundShape=e.newValue);
                void Shape(RoundaboutShape value){tool.SetRoundaboutShape(value);displayed=null;Refresh();}
                Number(shapePanel,"roundShapeX","Skala osi X",r.Shape.AxisX,v=>Shape(r.Shape.With(x:v)),"Skala wyspy w lokalnej osi X. Pasy zachowują stałą szerokość w metrach.");
                Number(shapePanel,"roundShapeZ","Skala osi Z",r.Shape.AxisZ,v=>Shape(r.Shape.With(z:v)),"Skala wyspy w lokalnej osi Z. To zmiana całej obwiedni, nie tylko konturu wyspy.");
                Number(shapePanel,"roundShapeRotation","Obrót kształtu [°]",r.Shape.Rotation,v=>Shape(r.Shape.With(rotation:v)),"Obrót kształtu względem wlotów. Nie obraca całego węzła.");
                shapePanel.Add(new Button(()=>Shape(new RoundaboutShape())){name="roundShapeCircle",text="Przywróć koło",focusable=false,tooltip="Usuwa modelowanie obwiedni i skale osi; zachowuje średnicę bazową, pasy, ręczne tory i zakazy, o ile geometria nadal pasuje."});
                shapePanel.Add(new Button(()=>Shape(new RoundaboutShape(1.4,1))){name="roundShapeEllipse",text="Szablon elipsy",focusable=false,tooltip="Elipsa o proporcjach 1,4:1. W razie potrzeby odsuwa wloty, dopasowując połączone drogi."});
                if(selected!=null)shapePanel.Add(new Button(()=>{tool.JunctionControlsMode=JunctionControlMode.Ring;displayed=null;Refresh();}){name="editRoundShape",text="Modeluj ośmioma uchwytami",focusable=false,tooltip="Przeciągaj promieniowo. Zmieniasz wyspę, pierścień i prawdziwe pasy obwiedni. Alt pomija siatkę. Wcięcia i zbyt ciasne łuki są odrzucane."});
                if(r.ApronWidth>0)
                {
                    Number(root,"roundApronHeight","Pierścień: Y [m]",r.ApronHeight,v=>Round(r.With(height:v)),"Wysokość ponad jezdnią; wyspa centralna ma własną wysokość.");
                    var access=new Foldout{text="Dostęp do pierścienia",value=false};root.Add(access);
                    foreach(var bit in new[]{VehicleAccess.Cars,VehicleAccess.Heavy,VehicleAccess.Buses,VehicleAccess.Emergency,VehicleAccess.Bicycles})
                    {var flag=bit;var field=new Toggle(flag==VehicleAccess.Cars?"Samochody":flag==VehicleAccess.Heavy?"Ciężarowe":flag==VehicleAccess.Buses?"Autobusy":flag==VehicleAccess.Emergency?"Uprzywilejowane":"Rowery"){value=(r.ApronAccess&flag)!=0};access.Add(field);field.RegisterValueChangedCallback(e=>Round(r.With(access:e.newValue?r.ApronAccess|flag:r.ApronAccess&~flag)));}
                }
                root.Add(new Label("Wjazdy i wyjazdy łączą się lokalnie z obwiednią."){tooltip="Podgląd grafu zawiera rzeczywisty pierścień. Pierwszeństwo i znaki będą edytowane wraz z regułami ruchu."});
                if(selected!=null)root.Add(new Button(()=>{tool.RefreshRoundaboutConnectors();displayed=null;Refresh();}){name="refreshRoundConnectors",text="Regeneruj automatyczne tory",focusable=false,tooltip="Przelicza automatyczne wjazdy i wyjazdy, także po wczytaniu starszej mapy. Zachowuje ręczne tory i zakazy. Ctrl+Z cofa zmianę."});
                if(selected!=null)
                {
                    var app=tool.GetComponent<RoadEditorApplication>();
                    if(r.LaneCount>1)
                    {
                        var changes=new Foldout{text="Zmiany pasów na obwiedni",value=false};root.Add(changes);
                        foreach(var section in selected.Roundabout.Sections)
                        {
                            var road=(Road)app.Document.Entities[section.RoadId];double metres=AlignmentTable.Build(road.Alignment,road.Elevation).Length;
                            var body=new Foldout{text=$"Odcinek {selected.Roundabout.Sections.ToList().IndexOf(section)+1} · {metres:0.#} m",value=false};changes.Add(body);
                            foreach(var rule in selected.Roundabout.LaneChanges.Where(c=>c.Road==road.Id))
                            {
                                var id=rule.Id;int from=road.Lanes.ToList().FindIndex(l=>l.Id==rule.From)+1,to=road.Lanes.ToList().FindIndex(l=>l.Id==rule.To)+1;bool available=rule.Available(metres);
                                var toggle=new Toggle($"Pas {from} → {to}"+(available?"":" · za krótki odcinek")){name="roundChange_"+id,value=rule.Enabled,focusable=false,tooltip="Zmiana tylko na sąsiedni pas, w oknie 10–90% odcinka o długości co najmniej 12 m. Nie działa na bardzo krótkich odcinkach przy wjazdach."};body.Add(toggle);toggle.SetEnabled(available);
                                toggle.RegisterValueChangedCallback(e=>{tool.SetRoundaboutLaneChange(id,e.newValue);displayed=null;Refresh();});
                            }
                        }
                    }
                    var skips=new Foldout{text="Wydzielony prawoskręt omijający",value=false};root.Add(skips);
                    var fromApproach=new DropdownField("Z wlotu",Enumerable.Range(1,selected.Arms.Count).Select(n=>n.ToString()).ToList(),0){name="roundBypassFrom"};fromApproach.AddToClassList("number");skips.Add(fromApproach);
                    skips.Add(new Button(()=>{tool.SetRoundaboutBypass(selected.Arms[fromApproach.index]);displayed=null;Refresh();}){name="addRoundBypass",text="Dodaj do następnego wlotu",focusable=false,tooltip="Rezerwuje skrajne pasy do omijania ronda, w razie potrzeby dodaje pas i odsuwa te dwa wloty. Pozostały ruch korzysta z obwiedni. Całość ma undo."});
                    foreach(var bypass in selected.Roundabout.Bypasses)
                    {
                        var from=bypass.FromApproach;skips.Add(new Button(()=>{tool.SetRoundaboutBypass(from,true);displayed=null;Refresh();}){name="removeRoundBypass_"+bypass.Id,text=$"Usuń omijanie {selected.Arms.ToList().IndexOf(from)+1} → {selected.Arms.ToList().IndexOf(bypass.ToApproach)+1}",focusable=false});
                    }
                }
            }
            var modes=new System.Collections.Generic.List<string>{"Wloty","Narożniki i obrys","Tor przejazdu","Wyspy"};if(displayed.Roundabout!=null)modes.Add("Obwiednia ronda");else if(tool.JunctionControlsMode==JunctionControlMode.Ring)tool.JunctionControlsMode=JunctionControlMode.Approaches;
            while(modes.Count<5)modes.Add("Obwiednia ronda"); modes.Add("Edycja w świecie");
            var mode=new DropdownField("Uchwyty",modes,(int)tool.JunctionControlsMode){name="junctionControlsMode"};mode.AddToClassList("number");root.Add(mode);
            mode.RegisterValueChangedCallback(_=>{tool.JunctionControlsMode=(JunctionControlMode)mode.index;displayed=null;Refresh();});
            for(int i=0;tool.JunctionControlsMode==JunctionControlMode.Approaches&&i<displayed.Approaches.Count;i++)
            {
                int index=i;var approach=displayed.Approaches[i];var body=new VisualElement();body.EnableInClassList("hidden",!expandedApproaches.Contains(i));
                root.Add(new Button(()=>{if(!expandedApproaches.Add(index))expandedApproaches.Remove(index);body.EnableInClassList("hidden",!expandedApproaches.Contains(index));})
                    {text=$"Wlot {i+1} · {approach.Incoming} → {approach.Outgoing} · {approach.AngleDegrees:0.#}°",focusable=false});root.Add(body);
                void Change(JunctionApproach a)=>Apply(displayed.WithApproach(index,a));
                Number(body,$"approachAngle{index}","Kąt [°]",approach.AngleDegrees,v=>Change(approach.With(angle:v)),"Kierunek pojedynczego wlotu względem obrotu całego skrzyżowania.");
                Number(body,$"approachDistance{index}","Odległość [m]",approach.Distance,v=>Change(approach.With(distance:v)),"Odległość wewnętrznego końca wlotu od środka.");
                if(approach.Length>JunctionApproach.SocketLength)Number(body,$"approachLength{index}","Przedłużenie [m]",approach.Length,v=>Change(approach.With(length:v)),"Starszy lub celowo wydłużony wlot. Zwykłe dojazdy buduj jako osobne krzywe; 0,25 m to krótki przekrój zaczepów.");
                Number(body,$"approachOffsetX{index}","Przesuń X [m]",approach.OffsetX,v=>Change(approach.With(offsetX:v)),"Lokalne przesunięcie wlotu względem jego pozycji radialnej.");
                Number(body,$"approachOffsetZ{index}","Przesuń Z [m]",approach.OffsetZ,v=>Change(approach.With(offsetZ:v)),"Pozycję i kierunek można też zmieniać uchwytami na mapie.");
                void Count(string key,string label,int value,bool incoming)
                {
                    var field=new IntegerField(label){name=key,isDelayed=true};field.AddToClassList("number");field.SetValueWithoutNotify(value);field.SetEnabled(!geometryLocked);body.Add(field);
                    field.RegisterValueChangedCallback(e=>{try{Change(incoming?approach.With(incoming:e.newValue):approach.With(outgoing:e.newValue));}catch(ArgumentException error){tool.ReportStatus(error.Message);displayed=null;Refresh();}});
                }
                Count($"incoming{index}","Wjazd [pasy]",approach.Incoming,true);Count($"outgoing{index}","Wyjazd [pasy]",approach.Outgoing,false);
                Number(body,$"approachWidth{index}","Pas [m]",approach.LaneWidth,v=>Change(approach.With(width:v)),"Szerokość pasów tego wlotu.");
                Number(body,$"leftShoulder{index}","Lewe pob. [m]",approach.LeftShoulder,v=>Change(approach.With(left:v)),"Szerokość powierzchni pobocza po lewej względem osi wychodzącej ze skrzyżowania.");
                Number(body,$"rightShoulder{index}","Prawe pob. [m]",approach.RightShoulder,v=>Change(approach.With(right:v)),"Pobocze łączy się z poboczem sąsiedniego wlotu w narożniku.");
                if(selected!=null){var remove=new Button(()=>tool.RemoveJunctionApproach(index)){name=$"removeApproach{index}",text="Usuń ten wlot",focusable=false,tooltip="Usuwa wlot i jego przejazdy/reguły. Podłączone drogi pozostają odłączone. Ctrl+Z przywraca cały zestaw."};remove.SetEnabled(selected.Arms.Count>2);body.Add(remove);}
            }
            if(selected!=null&&tool.JunctionControlsMode==JunctionControlMode.Approaches)
            {
                if(selected.Settings.Approaches.Any(a=>a.Length>JunctionApproach.SocketLength))root.Add(new Button(()=>tool.CompactJunction()){name="compactJunction",text="Skróć wloty do krawędzi placu",focusable=false,tooltip="Skraca dawne proste dojazdy do przekrojów zaczepów 0,25 m, dopasowując połączone drogi. Pozycje narożników placu pozostają bez zmian. Ctrl+Z cofa całość."});
                var angles=displayed.Approaches.Select(a=>a.AngleDegrees).OrderBy(a=>a).ToArray();int gap=Enumerable.Range(0,angles.Length).OrderByDescending(i=>(i+1==angles.Length?angles[0]+360:angles[i+1])-angles[i]).First();
                double next=(angles[gap]+((gap+1==angles.Length?angles[0]+360:angles[gap+1])-angles[gap])/2)%360;
                var angle=new DoubleField("Nowy kąt [°]"){name="newApproachAngle",isDelayed=true,value=next};angle.AddToClassList("number");root.Add(angle);
                var distance=new DoubleField("Odległość [m]"){name="newApproachDistance",isDelayed=true,value=displayed.Roundabout==null?Math.Max(35,displayed.Approaches.Max(a=>a.Distance)):displayed.Approaches.Max(a=>a.Distance)};distance.AddToClassList("number");root.Add(distance);
                root.Add(new Button(()=>{try{tool.AddJunctionApproach(new JunctionApproach(angle.value,distance:distance.value));}catch(ArgumentException e){tool.ReportStatus(e.Message);}displayed=null;Refresh();}){name="addJunctionApproach",text="Dodaj wlot",focusable=false,tooltip="Nowy wlot 1+1. Jeśli brak miejsca, rozsuń sąsiednie wloty lub zmień kąt. Parametry poprawisz po dodaniu."});
                root.Add(new Button(()=>{try{tool.AddJunctionApproach(new JunctionApproach(angle.value,distance:distance.value),true);}catch(ArgumentException e){tool.ReportStatus(e.Message);}displayed=null;Refresh();}){name="addSpreadJunctionApproach",text=displayed.Roundabout==null?"Dodaj i rozsuń wloty":"Dodaj i rozmieść wloty",focusable=false,tooltip="Rondo: najpierw zachowuje pozycje, a przy braku miejsca rozmieszcza wloty równomiernie kątowo; dopiero potem próbuje większej obwiedni. Dopasowuje podłączone drogi, Ctrl+Z cofa całość."});
            }
            var map=tool.GetComponent<RoadEditorApplication>().Document;
            if(selected!=null&&tool.JunctionControlsMode==JunctionControlMode.Islands)
            {
                var names=new System.Collections.Generic.List<string>{"Wyniesiona","Przejezdna","Oznakowana"};
                var kind=new DropdownField("Nowa wyspa",names,0){name="newIslandKind"};kind.AddToClassList("number");root.Add(kind);
                var shape=new DropdownField("Kontur",new System.Collections.Generic.List<string>{"Prostokąt","Trójkąt","Koło","Elipsa"},0){name="newIslandShape"};shape.AddToClassList("number");root.Add(shape);
                var width=new DoubleField("Szerokość [m]"){name="newIslandWidth",value=3,isDelayed=true};width.AddToClassList("number");root.Add(width);
                var length=new DoubleField("Długość [m]"){name="newIslandLength",value=5,isDelayed=true};length.AddToClassList("number");root.Add(length);
                shape.RegisterValueChangedCallback(_=>{width.label=shape.index==2?"Średnica [m]":"Szerokość [m]";length.SetEnabled(shape.index!=2);});
                root.Add(new Button(()=>
                {
                    try
                    {
                        var island=JunctionIsland.Create((JunctionIslandKind)kind.index,(JunctionIslandShape)shape.index,width.value,length.value);
                        if(tool.SetJunctionIsland(island)){islandId=island.Id;islandVertex=0;}displayed=null;Refresh();
                    }catch(ArgumentException e){tool.ReportStatus(e.Message);}
                }){name="addJunctionIsland",text="Dodaj wyspę na środku",focusable=false,tooltip="Przenieś wyspę środkowym uchwytem, a jej narożniki osobnymi punktami. Tory przecinające obwiednią wyspę zostaną wyłączone; popraw je w kategorii Tor przejazdu i włącz ręcznie."});
                if(selected.Islands.Count>0)
                {
                    int index=Math.Max(0,selected.Islands.ToList().FindIndex(i=>i.Id==islandId));var island=selected.Islands[index];islandId=island.Id;
                    var choice=new DropdownField("Wyspa",selected.Islands.Select((i,n)=>$"{n+1} · {names[(int)i.Kind]}").ToList(),index){name="editedIsland"};choice.AddToClassList("number");root.Add(choice);
                    choice.RegisterValueChangedCallback(_=>{islandId=selected.Islands[choice.index].Id;islandVertex=0;displayed=null;Refresh();});
                    void Change(JunctionIsland value){tool.SetJunctionIsland(value);displayed=null;Refresh();}
                    var type=new DropdownField("Rodzaj",names,(int)island.Kind){name="islandKind"};type.AddToClassList("number");root.Add(type);type.SetEnabled(selected.Roundabout?.CentralIsland!=island.Id);type.RegisterValueChangedCallback(_=>Change(island.With(kind:(JunctionIslandKind)type.index,access:type.index==1&&island.Access==VehicleAccess.None?VehicleAccess.Emergency:island.Access)));
                    double cx=island.Contour.Average(p=>p.X),cz=island.Contour.Average(p=>p.Y);
                    Number(root,"islandX","Środek X [m]",cx,v=>Change(island.With(contour:island.Contour.Select(p=>new Point2d(p.X+v-cx,p.Y)))),"Lokalne osie skrzyżowania.");
                    Number(root,"islandZ","Środek Z [m]",cz,v=>Change(island.With(contour:island.Contour.Select(p=>new Point2d(p.X,p.Y+v-cz)))),"Można też przeciągnąć środkowy uchwyt.");
                    if(island.Kind!=JunctionIslandKind.Painted)Number(root,"islandHeight","Wysokość [m]",island.Height,v=>Change(island.With(height:v)),"Rzeczywista wysokość nawierzchni wyspy nad jezdnią.");
                    if(island.Kind==JunctionIslandKind.Traversable)foreach(var flag in new[]{VehicleAccess.Cars,VehicleAccess.Heavy,VehicleAccess.Buses,VehicleAccess.Emergency,VehicleAccess.Bicycles})
                    {
                        var bit=flag;var toggle=new Toggle(bit==VehicleAccess.Cars?"Samochody":bit==VehicleAccess.Heavy?"Ciężarowe":bit==VehicleAccess.Buses?"Autobusy":bit==VehicleAccess.Emergency?"Uprzywilejowane":"Rowery"){value=(island.Access&bit)!=0,focusable=false};root.Add(toggle);
                        toggle.RegisterValueChangedCallback(e=>Change(island.With(access:e.newValue?island.Access|bit:island.Access&~bit)));
                    }
                    islandVertex=Math.Min(islandVertex,island.Contour.Count-1);var vertex=new DropdownField("Punkt konturu",Enumerable.Range(1,island.Contour.Count).Select(n=>n.ToString()).ToList(),islandVertex){name="islandVertex"};vertex.AddToClassList("number");root.Add(vertex);
                    vertex.RegisterValueChangedCallback(_=>{islandVertex=vertex.index;displayed=null;Refresh();});int pointIndex=islandVertex;var point=island.Contour[pointIndex];
                    void Point(Point2d p){var points=island.Contour.ToArray();points[pointIndex]=p;Change(island.With(contour:points));}
                    Number(root,"islandVertexX","Punkt X [m]",point.X,v=>Point(new Point2d(v,point.Y)),"Można też przeciągać punkty wyspy na mapie. Alt: ruch bez siatki.");
                    Number(root,"islandVertexZ","Punkt Z [m]",point.Y,v=>Point(new Point2d(point.X,v)),"Niepoprawny kontur zostanie odrzucony.");
                    root.Add(new Button(()=>{tool.InsertJunctionIslandVertex(island.Id,pointIndex);displayed=null;Refresh();}){name="insertIslandVertex",text="Wstaw punkt na krawędzi",focusable=false});
                    var remove=new Button(()=>{tool.RemoveJunctionIslandVertex(island.Id,pointIndex);displayed=null;Refresh();}){name="removeIslandVertex",text="Usuń punkt konturu",focusable=false};remove.SetEnabled(island.Contour.Count>3);root.Add(remove);
                    root.Add(new Button(()=>{tool.RemoveJunctionIsland(island.Id);displayed=null;Refresh();}){name="removeJunctionIsland",text="Usuń wyspę",focusable=false,tooltip="Nie włącza samoczynnie wcześniej zablokowanych przejazdów."});
                }
            }
            if(selected!=null&&tool.JunctionControlsMode==JunctionControlMode.Corners)
            if(selected.Roundabout!=null)root.Add(new Label("Obwiednię zmieniaj promieniem, a wjazdy torami i wlotami."));else
            {
                var corners=JunctionGeometry.AutomaticCorners(selected,selected.Arms.ToDictionary(id=>id,id=>(Road)map.Entities[id]));cornerIndex=Math.Min(cornerIndex,corners.Count-1);
                var choices=corners.Select(c=>$"{selected.Arms.ToList().IndexOf(c.FromArm)+1} → {selected.Arms.ToList().IndexOf(c.ToArm)+1}").ToList();var field=new DropdownField("Narożnik",choices,cornerIndex){name="editedCorner"};field.AddToClassList("number");root.Add(field);
                field.RegisterValueChangedCallback(_=>{cornerIndex=field.index;displayed=null;Refresh();});var corner=corners[cornerIndex];var custom=selected.Corners.FirstOrDefault(c=>c.FromArm==corner.FromArm&&c.ToArm==corner.ToArm);var first=custom?.First??default;var second=custom?.Second??default;
                void Edit(Point2d? a=null,Point2d? b=null){tool.SetJunctionCorner(corner.FromArm,corner.ToArm,a,b);displayed=null;Refresh();}
                Number(root,"cornerFirstX","Uchwyt 1 X [m]",first.X,v=>Edit(new Point2d(v,first.Y)),"Lokalne przesunięcie względem automatycznego narożnika.");
                Number(root,"cornerFirstZ","Uchwyt 1 Z [m]",first.Y,v=>Edit(new Point2d(first.X,v)),"Przesunięcie jest wspólne dla granicy jezdni i zewnętrznego pobocza.");
                Number(root,"cornerSecondX","Uchwyt 2 X [m]",second.X,v=>Edit(b:new Point2d(v,second.Y)),"Można też przeciągać zielone uchwyty na mapie.");
                Number(root,"cornerSecondZ","Uchwyt 2 Z [m]",second.Y,v=>Edit(b:new Point2d(second.X,v)),"Samoprzecięcie lub tor poza jezdnią blokuje zmianę.");
                root.Add(new Button(()=>{tool.SetJunctionCorner(corner.FromArm,corner.ToArm,reset:true);displayed=null;Refresh();}){text="Automatyczny narożnik",focusable=false});
            }
            if(selected!=null&&tool.JunctionControlsMode==JunctionControlMode.Movement)
            {
                root.Add(new Label("Połącz: zielony wjazd → niebieski wyjazd"){tooltip="Przeciągnij zaczep pasa na mapie albo wybierz parę poniżej. Różowe uchwyty kształtują wybrany tor."});
                var names=selected.Movements.Select(m=>$"{selected.Arms.ToList().IndexOf(m.From.RoadId)+1}/{((Road)map.Entities[m.From.RoadId]).Lanes.Where(l=>l.IsMotorLane).ToList().FindIndex(l=>l.Id==m.From.LaneId)+1} → {selected.Arms.ToList().IndexOf(m.To.RoadId)+1}/{((Road)map.Entities[m.To.RoadId]).Lanes.Where(l=>l.IsMotorLane).ToList().FindIndex(l=>l.Id==m.To.LaneId)+1}").ToList();
                string RoundName(JunctionMovement m)
                {
                    var a=(Road)map.Entities[m.From.RoadId];var b=(Road)map.Entities[m.To.RoadId];int from=a.Lanes.Where(l=>l.IsMotorLane).ToList().FindIndex(l=>l.Id==m.From.LaneId)+1,to=b.Lanes.Where(l=>l.IsMotorLane).ToList().FindIndex(l=>l.Id==m.To.LaneId)+1;
                    if(selected.Roundabout.Bypasses.Any(p=>p.Id==m.Id))return $"Omijanie {selected.Arms.ToList().IndexOf(a.Id)+1}/{from} → {selected.Arms.ToList().IndexOf(b.Id)+1}/{to}";
                    return selected.Arms.Contains(a.Id)?$"Wjazd {selected.Arms.ToList().IndexOf(a.Id)+1}/{from} → pas obw. {to}":$"Pas obw. {from} → wyjazd {selected.Arms.ToList().IndexOf(b.Id)+1}/{to}";
                }
                if(selected.Roundabout!=null)names=selected.Movements.Select(RoundName).ToList();
                if(names.Count>0)
                {
                    int index=Math.Max(0,selected.Movements.ToList().FindIndex(m=>m.Id==tool.EditedJunctionMovement));var choice=new DropdownField("Przejazd",names,index){name="editedMovement"};choice.AddToClassList("number");root.Add(choice);var movement=selected.Movements[index];tool.EditedJunctionMovement=movement.Id;
                    choice.RegisterValueChangedCallback(_=>{tool.EditedJunctionMovement=selected.Movements[choice.index].Id;displayed=null;Refresh();});
                    if(selected.Roundabout!=null&&!selected.Roundabout.Bypasses.Any(b=>b.Id==movement.Id))
                    {
                        var endpoint=selected.Arms.Contains(movement.From.RoadId)?movement.To:movement.From;var ring=(Road)map.Entities[endpoint.RoadId];int current=ring.Lanes.ToList().FindIndex(l=>l.Id==endpoint.LaneId);
                        var lane=new DropdownField("Podpięcie do pasa",Enumerable.Range(1,ring.Lanes.Count).Select(n=>n.ToString()).ToList(),current){name="roundMovementLane",tooltip="1 przy wyspie, ostatni przy zewnętrznej krawędzi. Jawne podpięcie pozostaje po regeneracji, jeśli geometria jest poprawna."};lane.AddToClassList("number");root.Add(lane);
                        lane.RegisterValueChangedCallback(_=>{tool.SetRoundaboutRingLane(movement.Id,lane.index);displayed=null;Refresh();});
                        if(movement.ManualConnection)root.Add(new Button(()=>{tool.SetRoundaboutRingLane(movement.Id,null);displayed=null;Refresh();}){name="resetRoundMovementLane",text="Domyślne podpięcie pasa",focusable=false});
                    }
                    root.Add(new Label(movement.ManualPath?"Tor ręczny · różowe uchwyty":"Tor automatyczny · przeciągnięcie tworzy nadpisanie"){tooltip="Końce pozostają na pasach. Skrajne uchwyty zachowują styczne; punkt wewnętrzny pozwala zmienić przebieg."});
                    root.Add(new Button(()=>{tool.InsertJunctionPathPoint(movement.Id);displayed=null;Refresh();}){name="insertMovementPoint",text="Dodaj punkt toru",focusable=false});
                    if(selected.Roundabout==null&&selected.Islands.Count>0)root.Add(new Button(()=>{tool.RouteJunctionMovementAroundIslands(movement.Id);displayed=null;Refresh();}){name="routeAroundIslands",text="Proponuj objazd wysp i włącz",focusable=false,tooltip="Próbuje prostego objazdu z dwoma segmentami i sprawdza obwiednię pojazdu. Wynik jest ręcznym torem do dalszej korekty; brak miejsca nie zmienia mapy."});
                    root.Add(new Button(()=>{tool.ResetJunctionPath(movement.Id);displayed=null;Refresh();}){name="resetMovementPath",text="Przywróć automatyczny tor",focusable=false});
                }
                var entries=selected.Arms.SelectMany((id,i)=>((Road)map.Entities[id]).Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment).Select((l,n)=>(lane:l.Id,label:$"Wlot {i+1} · pas {n+1}"))).ToArray();
                var exits=selected.Arms.SelectMany((id,i)=>((Road)map.Entities[id]).Lanes.Where(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment).Select((l,n)=>(lane:l.Id,label:$"Wlot {i+1} · pas {n+1}"))).ToArray();
                if(selected.Roundabout==null&&entries.Length>0&&exits.Length>0)
                {
                    var from=new DropdownField("Z pasa",entries.Select(p=>p.label).ToList(),0){name="movementFrom"};var to=new DropdownField("Do pasa",exits.Select(p=>p.label).ToList(),Math.Min(1,exits.Length-1)){name="movementTo"};from.AddToClassList("number");to.AddToClassList("number");root.Add(from);root.Add(to);
                    root.Add(new Button(()=>{tool.AddJunctionMovement(entries[from.index].lane,exits[to.index].lane);displayed=null;Refresh();}){name="connectMovement",text="Połącz pasy / odblokuj parę",focusable=false,tooltip="Nowa para zostaje zapisana jako ręczna. Wyłączenie w Dozwolone przejazdy blokuje ją także po regeneracji."});
                }
            }
            var paths=new Toggle("Pokaż tory pasów"){value=tool.ShowJunctionPaths,focusable=false};root.Add(paths);paths.RegisterValueChangedCallback(e=>tool.ShowJunctionPaths=e.newValue);
            if(selected!=null)
            {
                var details=new VisualElement();details.EnableInClassList("hidden",!expandedMovements);root.Add(new Button(()=>{expandedMovements=!expandedMovements;details.EnableInClassList("hidden",!expandedMovements);}){text="Dozwolone przejazdy",focusable=false});root.Add(details);
                foreach(var movement in selected.Movements)
                {
                    int from=selected.Arms.ToList().IndexOf(movement.From.RoadId)+1,to=selected.Arms.ToList().IndexOf(movement.To.RoadId)+1;var id=movement.Id;
                    var field=new Toggle($"{from} → {to} · "+(movement.Turn==JunctionTurn.Straight?"wprost":movement.Turn==JunctionTurn.Left?"lewo":"prawo")){value=movement.Enabled,focusable=false};details.Add(field);if(selected.Roundabout!=null){bool bypass=selected.Roundabout.Bypasses.Any(b=>b.Id==movement.Id);field.label=bypass?$"Omijanie {from} → {to}":from>0?$"Wjazd {from} / pas {((Road)map.Entities[movement.From.RoadId]).Lanes.Where(l=>l.IsMotorLane).ToList().FindIndex(l=>l.Id==movement.From.LaneId)+1}":$"Wyjazd {to} / pas {((Road)map.Entities[movement.To.RoadId]).Lanes.Where(l=>l.IsMotorLane).ToList().FindIndex(l=>l.Id==movement.To.LaneId)+1}";}
                    field.RegisterValueChangedCallback(e=>{tool.SetJunctionMovement(id,e.newValue);displayed=null;Refresh();});
                }
            }
        }
    }
}
