using System;
using System.IO;

namespace UnityEngine
{
    /// <summary>Minimal path shim allowing fixture-loading EditMode tests to run outside Unity.</summary>
    internal static class Application
    {
        public static string dataPath { get; } = FindAssetsRoot();

        private static string FindAssetsRoot()
        {
            var current = new DirectoryInfo(AppContext.BaseDirectory);
            while (current != null)
            {
                var assets = Path.Combine(current.FullName, "Assets");
                if (Directory.Exists(Path.Combine(assets, "TrafficSim", "Tests", "Fixtures")))
                {
                    return assets;
                }
                current = current.Parent;
            }
            throw new DirectoryNotFoundException("Could not locate Assets/TrafficSim/Tests/Fixtures from " + AppContext.BaseDirectory);
        }
    }
}
