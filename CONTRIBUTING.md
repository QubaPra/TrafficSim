# Contributing to TrafficSim

Thank you for your interest in contributing to **TrafficSim** — an open-source road-network editor and traffic simulation platform designed around Polish road geometry, signage, and urban traffic planning.

## Prerequisites

1. **Git LFS** (required for binary `.png`, `.ttf`, and media assets):
   ```bash
   git lfs install --local
   git lfs pull
   ```
2. **Unity Editor `6000.7.0b8`** (or compatible Unity 6.7 release; see `ProjectSettings/ProjectVersion.txt`).
3. **Unity SmartMerge** (optional, recommended for scene/prefab/asset merges):
   ```bash
   unity vcs merge-setup .
   ```

## Architecture Boundaries

TrafficSim intentionally isolates its simulation and network domain from Unity rendering:

* **Pure C# assemblies (`"noEngineReferences": true`):**
  * `TrafficSim.Core` — value types (`EntityId`, `WorldPoint`, `Vector3d`) and shared domain primitives.
  * `TrafficSim.Geometry` — planar geometry and `PolygonBackend` wrapper around Clipper2 and LibTessDotNet.
  * `TrafficSim.Network` — immutable `MapDocument`, roads, junctions, roundabouts, elevation profiles, clearance checks, signage, signals, traffic boundaries, and the deterministic `NetworkCompiler`.
  * `TrafficSim.Persistence` — versioned JSON DTOs and schema migrations (`MapJson`).
  * `TrafficSim.Commands` — transactional undo/redo command history.
* **Unity-facing assemblies:**
  * `TrafficSim.UnityAdapters`, `TrafficSim.Rendering`, `TrafficSim.App`, `TrafficSim.BuildUi.Editor`.

When contributing:

* **Never reference `UnityEngine` types** (`GameObject`, `MonoBehaviour`, `Transform`, `Vector3`) inside `Core/`, `Geometry/`, `Network/`, `Persistence/`, or `Commands/`.
* **Keep multi-entity edits atomic:** network transformations must preserve stable entity IDs, manual overrides, and anchored station rules (`RoadStationRemap`), or reject invalid edits without partial mutation.
* **Preserve `.meta` files and GUIDs:** move or rename assets inside Unity (`AssetDatabase`) rather than through raw file operations.
* **Bump schema/compiler versions** (`MapJson.CurrentSchemaVersion` and `NetworkSnapshot.CompilerVersion`) whenever persisted fields or compiled snapshot semantics change, and provide deterministic migrations without regenerating stored road geometry.
* **Never commit machine-specific paths or local caches:** `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `.agent-work/`, and `*.csproj` / `*.slnx` are git-ignored. Do not put absolute local paths in tracked configs.

## Testing

All core geometry, topology, compiler, and persistence changes should include NUnit regression tests in `Assets/TrafficSim/Tests/EditMode/`.

Run EditMode tests inside Unity Test Runner (`Window > General > Test Runner > EditMode`) or via the Unity Pipeline CLI.

## Pull Request Process

1. Fork the repository and create a branch from `master`.
2. Ensure changes keep pure-C# boundaries intact (`noEngineReferences: true` assemblies compile cleanly outside UnityEngine).
3. Add or update unit tests in `Assets/TrafficSim/Tests/EditMode/` for behavioral changes.
4. Keep third-party asset provenance updated in `SOURCES.json` if adding external icons, signs, or libraries.
5. Open a Pull Request describing the motivation, behavior changes, and how you verified them.
