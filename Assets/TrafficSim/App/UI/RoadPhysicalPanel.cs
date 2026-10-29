using System;
using System.Linq;
using TrafficSim.Network;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class RoadPhysicalPanel
    {
        private readonly VisualElement document;private readonly Foldout root;private readonly RoadEditingTool tool;private readonly DoubleField thickness,clearance;
        private Road[] shown=Array.Empty<Road>();private RoadPhysicalProfile building;
        public RoadPhysicalPanel(VisualElement document,RoadEditingTool tool)
        {
            this.document=document;this.tool=tool;root=document.Q<Foldout>("physicalPanel");thickness=root.Q<DoubleField>("deckThickness");clearance=root.Q<DoubleField>("requiredClearance");thickness.isDelayed=clearance.isDelayed=true;thickness.formatString=clearance.formatString="0.###";
            thickness.RegisterValueChangedCallback(e=>{tool.SetRoadPhysicalSettings(thickness:e.newValue);building=null;shown=Array.Empty<Road>();Refresh();});
            clearance.RegisterValueChangedCallback(e=>{tool.SetRoadPhysicalSettings(clearance:e.newValue);building=null;shown=Array.Empty<Road>();Refresh();});root.RegisterValueChangedCallback(e=>{if(e.target==root)Expand();});Refresh();
        }
        public bool HasTextFocus(VisualElement focus)=>focus!=null&&root.Contains(focus);
        private void Expand()=>document.Q<ScrollView>("sidebar").EnableInClassList("expanded",new[]{"viewSettings","roadProperties","laneEditor","networkPanel","junctionPanel","physicalPanel","elevationPanel","speedPanel","junctionTrafficPanel","crossingPanel","signalPanel","boundaryPanel"}.Any(n=>!document.Q(n).ClassListContains("hidden")&&(n!="physicalPanel"&&n!="elevationPanel"&&n!="speedPanel"&&n!="junctionTrafficPanel"&&n!="crossingPanel"&&n!="signalPanel"&&n!="boundaryPanel"||document.Q<Foldout>(n).value)));
        public void Refresh()
        {
            var roads=tool.PhysicalTargets.ToArray();bool visible=roads.Length>0||tool.Mode==RoadToolMode.Straight||tool.Mode==RoadToolMode.Curve;bool wasHidden=root.ClassListContains("hidden");root.EnableInClassList("hidden",!visible);if(wasHidden==visible)Expand();if(!visible)return;
            if(shown.SequenceEqual(roads)&&ReferenceEquals(building,tool.NewPhysicalProfile))return;shown=roads;building=tool.NewPhysicalProfile;var profiles=roads.Length>0?roads.Select(r=>r.Physical).ToArray():new[]{building};
            Set(thickness,profiles.Select(p=>p.DeckThickness).ToArray());Set(clearance,profiles.Select(p=>p.RequiredClearance).ToArray());root.text=roads.Length>0?$"Pomost i prześwit · odcinki {roads.Length}":"Pomost i prześwit · nowa droga";
        }
        private static void Set(DoubleField field,double[] values)
        {bool mixed=values.Any(v=>Math.Abs(v-values[0])>1e-9);field.showMixedValue=mixed;field.SetValueWithoutNotify(mixed?double.NaN:values[0]);}
    }
}
