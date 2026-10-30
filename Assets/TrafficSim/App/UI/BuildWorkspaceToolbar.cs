using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace TrafficSim.App
{
    internal sealed class BuildWorkspaceToolbar : IDisposable
    {
        private readonly VisualElement root,mapPopup,gridPopup,mapParent;
        private readonly Foldout map;
        private readonly RoadEditorViewport view;
        private readonly RoadEditingTool tool;
        private readonly List<(Button button,Action action)> bindings=new List<(Button,Action)>();
        private readonly TextField spacing;
        private readonly Label spacingError;
#if UNITY_EDITOR
        private UnityEditor.EditorWindow gameView;
        private UnityEditor.EditorWindow GameView=>gameView?gameView:gameView=Resources.FindObjectsOfTypeAll<UnityEditor.EditorWindow>().FirstOrDefault(w=>w.GetType().FullName=="UnityEditor.GameView");
#endif
        public BuildWorkspaceToolbar(VisualElement root,RoadEditorViewport view,RoadEditingTool tool,Foldout map,Action refreshFiles)
        {
            this.root=root;this.view=view;this.tool=tool;this.map=map;mapParent=map.parent;
            mapPopup=new ScrollView{name="buildMapPopup"};mapPopup.AddToClassList("build-toolbar-popup");mapPopup.AddToClassList("build-map-popup");mapPopup.AddToClassList("build-hidden");root.Add(mapPopup);mapPopup.Add(new Label("Mapa"){name="buildMapTitle"});map.RemoveFromHierarchy();map.value=true;mapPopup.Add(map);
            map.Q<Toggle>().style.display=DisplayStyle.None;map.style.width=Length.Percent(100);
            ((ScrollView)mapPopup).horizontalScrollerVisibility=ScrollerVisibility.Hidden;
            foreach(var field in map.Query<TextField>().ToList())field.RemoveFromClassList("number");
            foreach(var field in map.Query<DropdownField>().ToList())field.RemoveFromClassList("number");
            foreach(var b in map.Query<Button>().ToList())b.AddToClassList("build-button");
            gridPopup=new VisualElement{name="buildGridPopup"};gridPopup.AddToClassList("build-toolbar-popup");gridPopup.AddToClassList("build-grid-popup");gridPopup.AddToClassList("build-hidden");root.Add(gridPopup);
            var label=new Label("Rozmiar siatki i przyciągania");label.AddToClassList("build-section-title");gridPopup.Add(label);
            spacing=new TextField{name="buildGridSpacing",isDelayed=true};spacing.AddToClassList("build-edit-number");spacing.style.width=140;spacing.style.maxWidth=140;gridPopup.Add(spacing);
            spacingError=new Label();spacingError.style.whiteSpace=WhiteSpace.Normal;spacingError.style.color=new Color(1,.5f,.45f);gridPopup.Add(spacingError);
            spacing.RegisterValueChangedCallback(SpacingChanged);
            Bind("buildFile",()=>{bool show=mapPopup.ClassListContains("build-hidden");Hide();if(show){refreshFiles();mapPopup.RemoveFromClassList("build-hidden");}});
            Bind("buildGridSize",()=>{bool show=gridPopup.ClassListContains("build-hidden");Hide();if(show){spacing.SetValueWithoutNotify(view.SnapSpacing.ToString("0.###",CultureInfo.InvariantCulture));gridPopup.RemoveFromClassList("build-hidden");spacing.Focus();}});
            Bind("buildGrid",()=>view.GridVisible=!view.GridVisible);
            Bind("buildSetting-snap-grid",()=>view.SnapEnabled=!view.SnapEnabled);
            Bind("buildSetting-snap-road",()=>{if(tool.Placement!=null)tool.Placement.RoadSnapping=!tool.Placement.RoadSnapping;});
            Bind("buildSetting-junctions",()=>tool.SetAutomaticJunctions(!tool.AutomaticJunctions));
            Bind("buildView2D",()=>view.SetOblique(false));Bind("buildView3D",()=>view.SetOblique(true));
            Bind("buildSetting-fullscreen",Fullscreen);
            if(Application.isEditor)root.Q<Button>("buildSetting-fullscreen").tooltip="Maksymalizuj widok gry w edytorze";
            root.RegisterCallback<PointerDownEvent>(Outside,TrickleDown.TrickleDown);root.RegisterCallback<KeyDownEvent>(Keys,TrickleDown.TrickleDown);
            Tick();
        }
        private void Bind(string name,Action action){var b=root.Q<Button>(name);b.clicked+=action;bindings.Add((b,action));}
        private void Active(string name,bool value)=>root.Q<Button>(name).EnableInClassList("build-active",value);
        private void SpacingChanged(ChangeEvent<string> e)
        {
            if(!double.TryParse(e.newValue,NumberStyles.Float,CultureInfo.InvariantCulture,out var number)){spacingError.text="Wpisz liczbę z kropką: 0.1–100 m.";spacing.SetValueWithoutNotify(view.SnapSpacing.ToString("0.###",CultureInfo.InvariantCulture));return;}
            try{view.SetGridSpacing(number);spacingError.text="";Tick();}catch(ArgumentException error){spacingError.text=error.Message;spacing.SetValueWithoutNotify(view.SnapSpacing.ToString("0.###",CultureInfo.InvariantCulture));}
        }
        private void Hide(){mapPopup.AddToClassList("build-hidden");gridPopup.AddToClassList("build-hidden");}
        private static bool Within(VisualElement parent,VisualElement target)=>ReferenceEquals(parent,target)||parent.Contains(target);
        private void Outside(PointerDownEvent e)
        {if(e.target is not VisualElement target)return;if(Within(mapPopup,target)||Within(gridPopup,target)||Within(root.Q<Button>("buildFile"),target)||Within(root.Q<Button>("buildGridSize"),target))return;Hide();}
        private void Keys(KeyDownEvent e){if(e.keyCode==KeyCode.Escape){Hide();}}
        private bool IsFullscreen
        {
            get{
#if UNITY_EDITOR
                return GameView&&GameView.maximized;
#else
                return Screen.fullScreen;
#endif
            }
        }
        private void Fullscreen()
        {
#if UNITY_EDITOR
            if(GameView)GameView.maximized=!GameView.maximized;
#else
            Screen.fullScreenMode=Screen.fullScreen?FullScreenMode.Windowed:FullScreenMode.FullScreenWindow;
#endif
        }
        public void Tick()
        {
            Active("buildGrid",view.GridVisible);Active("buildSetting-snap-grid",view.SnapEnabled);Active("buildSetting-snap-road",tool.Placement?.RoadSnapping??true);Active("buildSetting-junctions",tool.AutomaticJunctions);Active("buildView2D",!view.IsOblique);Active("buildView3D",view.IsOblique);Active("buildSetting-fullscreen",IsFullscreen);Active("buildFile",!mapPopup.ClassListContains("build-hidden"));
            root.Q<Button>("buildGridSize").text=view.SnapSpacing.ToString("0.###",CultureInfo.InvariantCulture)+" m";
        }
        public void Dispose()
        {
            foreach(var binding in bindings)binding.button.clicked-=binding.action;bindings.Clear();spacing.UnregisterValueChangedCallback(SpacingChanged);root.UnregisterCallback<PointerDownEvent>(Outside,TrickleDown.TrickleDown);root.UnregisterCallback<KeyDownEvent>(Keys,TrickleDown.TrickleDown);
            map.RemoveFromHierarchy();mapParent?.Add(map);mapPopup.RemoveFromHierarchy();gridPopup.RemoveFromHierarchy();
        }
    }
}
