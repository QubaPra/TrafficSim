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

        private void Awake() => NewMap();
        public void NewMap() => History = new EditHistory(MapDocument.Create("Nowa mapa"));
        public void OpenMap(string path)
        {
            // Keep the active session and its history if reading or validation fails.
            var loaded = MapJson.Load(path);
            History = new EditHistory(loaded);
        }
        public void SaveMap(string path) => MapJson.Save(path, Document);
    }
}
