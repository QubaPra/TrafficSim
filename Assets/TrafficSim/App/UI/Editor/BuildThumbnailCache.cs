using System;
using System.IO;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Rendering;
using TrafficSim.UnityAdapters;
using UnityEditor;
using UnityEngine;
using EntityId = TrafficSim.Core.EntityId;

namespace TrafficSim.BuildUi.Editor
{
    // Product asset pipeline: expensive previews are baked only when their sources change.
    [InitializeOnLoad]
    public sealed class BuildThumbnailCache : AssetPostprocessor
    {
        private const string Art = "Assets/TrafficSim/App/UI/Art/";
        private const string Stamp = "Library/TrafficSim/build-thumbnails.hash";
        private static bool queued, baking;
        private static readonly string[] Names = { "one", "two-way", "two", "three", "four", "merge-in", "merge-out", "t-11", "x-11", "x-22", "r-11", "r-22", "r-mini", "r-oval", "r-square", "r-turbo2", "r-turbo4", "r-33" };
        static BuildThumbnailCache() { Queue(); EditorApplication.playModeStateChanged += _ => Queue(); }
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (baking) return;
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(IsSource)) Queue();
        }
        private static bool IsSource(string p) => p.StartsWith("Assets/TrafficSim/Materials/", StringComparison.Ordinal) ||
            p.StartsWith("Assets/TrafficSim/Rendering/", StringComparison.Ordinal) ||
            p.StartsWith("Assets/TrafficSim/Network/", StringComparison.Ordinal) ||
            p.StartsWith("Assets/TrafficSim/Geometry/", StringComparison.Ordinal) ||
            p.Contains("/UI/Editor/BuildThumbnailCache.cs");
        private static void Queue()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += BakeWhenReady;
        }
        private static void BakeWhenReady()
        {
            queued = false;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || ShaderUtil.anythingCompiling) { Queue(); return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { Bake(); } catch (Exception e) { Debug.LogException(e); }
        }
        public static bool Bake()
        {
            var sourceFiles = AssetDatabase.GetAllAssetPaths().Where(IsSource).Where(File.Exists).OrderBy(p => p, StringComparer.Ordinal);
            var fingerprint = Hash128.Compute("Build thumbnails v4;512x320;" + string.Join(";", sourceFiles.Select(p => p + ":" + AssetDatabase.GetAssetDependencyHash(p)))).ToString();
            if (File.Exists(Stamp) && File.ReadAllText(Stamp) == fingerprint && Names.All(n => File.Exists(Art + "thumb-" + n + ".png"))) return false;
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake thumbnails outside Play Mode.");
            baking = true;
            try
            {
                var asphalt = AssetDatabase.LoadAssetAtPath<Material>("Assets/TrafficSim/Materials/RoadAsphalt.mat");
                var marking = AssetDatabase.LoadAssetAtPath<Material>("Assets/TrafficSim/Materials/RoadMarkings.mat");
                var handles = AssetDatabase.LoadAssetAtPath<Material>("Assets/TrafficSim/Materials/RoadHandles.mat");
                if (!asphalt || !marking || !handles) throw new InvalidOperationException("Road thumbnail materials are missing.");
                var changed = new System.Collections.Generic.List<string>();
                foreach (var name in Names)
                {
                    var target = Art + "thumb-" + name + ".png";
                    var bytes = Render(name, asphalt, marking, handles);
                    if (!File.Exists(target) || !File.ReadAllBytes(target).SequenceEqual(bytes))
                    {
                        File.WriteAllBytes(target, bytes);
                        changed.Add(target);
                    }
                }
                foreach (var target in changed) AssetDatabase.ImportAsset(target);
                Directory.CreateDirectory(Path.GetDirectoryName(Stamp));
                File.WriteAllText(Stamp, fingerprint);
                return true;
            }
            finally { baking = false; }
        }
        private static MapDocument Example(string name)
        {
            var empty = new MapDocument(EntityId.New(), "UI thumbnail", new MapCoordinates(), Array.Empty<MapEntity>());
            if (name.StartsWith("r-", StringComparison.Ordinal) || name.Contains("-11") || name.Contains("-22"))
            {
                bool round = name.StartsWith("r-", StringComparison.Ordinal);
                int index = round
                    ? name == "r-22" ? 4
                    : name == "r-mini" ? 5
                    : name == "r-oval" ? 6
                    : name == "r-square" ? 7
                    : name == "r-turbo2" ? 8
                    : name == "r-turbo4" ? 9
                    : name == "r-33" ? 10
                    : 3
                    : name.StartsWith("t-", StringComparison.Ordinal) ? 0 : 1;
                var settings = JunctionTemplates.CreateBoundary(index);
                if (name == "x-22") settings = settings.WithApproaches(settings.Approaches.Select(a => a.With(incoming: 2, outgoing: 2)));
                if(!round) settings=JunctionTemplates.RegularBoundary(settings);
                var proposal = JunctionGenerator.Create(empty, default, settings);
                if (!proposal.Valid) throw new InvalidOperationException(name + ": " + proposal.Error);
                var entities = proposal.Roads.Cast<MapEntity>().Append(proposal.Junction);
                if (round) entities = entities.Concat(RoundaboutGenerator.Continuations(proposal.Junction, proposal.Roads.ToDictionary(r => r.Id)));
                return new MapDocument(empty.Id, empty.Name, empty.Coordinates, entities);
            }
            int preset = name == "one" ? 1 : name == "two-way" ? 0 : name == "two" ? 2 : name == "three" ? 5 : name == "four" ? 4 : name == "merge-in" ? 7 : 10;
            var profile = RoadProfiles.Create(preset).Instantiate();
            var axis = AlignmentSegment.Bezier(new WorldPoint(-24, 0, -6), new WorldPoint(-8, 0, -6), new WorldPoint(8, 0, 6), new WorldPoint(24, 0, 6));
            var road = profile.Apply(RoadAuthoring.Segment(EntityId.New(), name, axis, profile.Lanes, 0, 0));
            return new MapDocument(empty.Id, empty.Name, empty.Coordinates, new MapEntity[] { road });
        }
        private static byte[] Render(string name, Material asphalt, Material marking, Material handles)
        {
            var preview = new PreviewRenderUtility();
            RoadRenderWorld world = null;
            Texture2D pixels = null;
            var previousTarget = RenderTexture.active;
            try
            {
                var root = new GameObject("Road catalog preview") { hideFlags = HideFlags.HideAndDontSave };
                preview.AddSingleGO(root);
                var camera = preview.camera;
                camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.14f, 0.18f, 0.16f);
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 500;
                preview.lights[0].intensity = 1.2f;
                preview.lights[0].transform.rotation = Quaternion.Euler(50, -35, 0);
                preview.lights[1].intensity = 0.4f;
                world = new RoadRenderWorld(root.transform, new WorldFrame(), new WorldPicker(), camera, asphalt, marking, handles);
                world.Synchronize(Example(name), null);
                if (world.Diagnostic != null) throw new InvalidOperationException(world.Diagnostic);
                var surfaces = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.GetComponent<MeshFilter>()?.sharedMesh?.name == "Road surface" || r.GetComponent<MeshFilter>()?.sharedMesh?.name == "Junction surface").ToArray();
                if (surfaces.Length == 0) surfaces = root.GetComponentsInChildren<MeshRenderer>();
                var bounds = surfaces[0].bounds;
                foreach (var renderer in surfaces.Skip(1)) bounds.Encapsulate(renderer.bounds);
                camera.transform.position = bounds.center + Vector3.up * 150;
                camera.transform.rotation = Quaternion.Euler(90, 0, 0);
                camera.orthographicSize = Mathf.Max(bounds.size.z * 0.5f, bounds.size.x * 0.5f / 1.6f) * 1.12f;
                preview.BeginPreview(new Rect(0, 0, 512, 320), GUIStyle.none);
                preview.Render(true);
                var texture = preview.EndPreview();
                RenderTexture.active = texture as RenderTexture;
                pixels = new Texture2D(512, 320, TextureFormat.RGBA32, false);
                pixels.ReadPixels(new Rect(0, 0, 512, 320), 0, 0);
                if (QualitySettings.activeColorSpace == ColorSpace.Linear)
                {
                    var colors = pixels.GetPixels();
                    for (int i = 0; i < colors.Length; i++) colors[i] = colors[i].gamma;
                    pixels.SetPixels(colors);
                }
                pixels.Apply();
                return pixels.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = previousTarget;
                world?.Dispose();
                preview.Cleanup();
                if (pixels) UnityEngine.Object.DestroyImmediate(pixels);
            }
        }
    }
}
