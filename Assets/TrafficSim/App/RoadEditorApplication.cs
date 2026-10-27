using TrafficSim.Commands;
using TrafficSim.Network;
using TrafficSim.Persistence;
using UnityEngine;

namespace TrafficSim.App
{
    /// <summary>Runtime composition root. The scene is a view; the session owns its authoring document.</summary>
    [DisallowMultipleComponent]
    public sealed class RoadEditorApplication : MonoBehaviour
    {
        public EditHistory History { get; private set; }
        public MapDocument Document => History.Document;
        private MapDocument compiledSource;
        private NetworkCompilation compiled;
        public NetworkCompilation CurrentCompilation=>ReferenceEquals(compiledSource,Document)?compiled:null;
        public NetworkCompilation CompileNetwork(bool simulationReadiness=false)
        {compiled=NetworkCompiler.Compile(Document,new NetworkCompileOptions(simulationReadiness));compiledSource=Document;return compiled;}

        private void Awake() => NewMap();
        public void NewMap() {History=new EditHistory(MapDocument.Create("Nowa mapa"));compiled=null;compiledSource=null;}
        public void OpenMap(string path)
        {
            // Keep the active session and its history if reading or validation fails.
            var loaded = MapJson.Load(path);
            History = new EditHistory(loaded);
            compiled=null;compiledSource=null;
        }
        public void SaveMap(string path,bool requireSimulationReady=false)
        {
            if(requireSimulationReady&&!CompileNetwork(true).ReadyForSimulation)throw new System.InvalidOperationException("Sieć nie jest gotowa do symulacji. Zapisz szkic albo popraw raport diagnostyczny.");
            MapJson.Save(path,Document);
        }
    }
}
