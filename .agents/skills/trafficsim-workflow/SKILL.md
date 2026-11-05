---
name: trafficsim-workflow
description: >-
  Project workflow, architecture boundaries, verification rules, and user
  collaboration conventions for TrafficSim. Use when planning, implementing,
  testing, or handing off road-editor, network, geometry, persistence, or UI
  changes in this repository.
---

# TrafficSim Project & Collaboration Workflow

## 1. Collaboration Rules with the User

- **Language & style**: Communicate in Polish when the user writes in Polish; keep responses concise, technical, and focused on results.
- **No unrequested commits or builds**:
  - Never create a Git commit unless the user explicitly asks for one or approves the completed step (e.g. *"dobrze, przejdź dalej"*).
  - Never build a standalone `.exe` player unless explicitly requested.
- **Step handoff**: When finishing an implementation step:
  1. Verify compilation (`script_recompile_status`) and live console (`console_status` -> `groundTruth`).
  2. Run the smallest meaningful verification (targeted NUnit methods via `script_eval` or `test_run` filter). Do not replay the full 470+ test suite or build elaborate Play Mode road layouts unless shared core invariants require it.
  3. Update the relevant section in `Docs/` (e.g. `Docs/BUILD_UI_MIGRATION.md`) when completing or revising a roadmap step.
  4. Provide concise manual verification steps for the user and state the next planned step.

## 2. Codebase Architecture (`Assets/TrafficSim/`)

- **`Core/` & `Geometry/`**:
  - Value types (`EntityId`, `WorldPoint`, `Vector3d`) and polygon operations (`PolygonBackend`, `PlanarPolygons`).
  - Access third-party geometry libraries (`Assets/TrafficSim/ThirdParty/`: Clipper2, LibTessDotNet with `#define DOUBLE`) strictly through `Geometry/PolygonBackend`.
- **`Network/`**:
  - Pure C# immutable domain model (`MapDocument`, `Road`, `Junction`, `Roundabout`, `RoundaboutShape`, `RoundaboutCurve`, `RoadClearance`, `RoadSupports`, `NetworkCompiler`, `NetworkSnapshot`).
  - Must remain completely independent of `GameObject`s, `MonoBehaviour`s, and rendering.
  - Background preview workers (`latest-request` worker) must never invoke Unity APIs.
  - All multi-entity edits (`JunctionEditing`, `RoadTopologyEditing`, `AutomaticJunctions`) must be atomic transactions that preserve stable IDs, manual overrides, and anchored rules (`RoadStationRemap`), rejecting invalid states without partial mutation.
- **`Persistence/`**:
  - `MapFileDtos.cs` and `MapJson.cs` (atomic save/load, schema version migrations without regenerating stored road geometry).
  - Bump format version (`CurrentSchemaVersion`) and `NetworkCompiler` version whenever persisted fields or snapshot fingerprint semantics change.
- **`Rendering/` & `App/`**:
  - `RoadEditingTool.cs`, `RoadEditorViewport.cs`, `JunctionView.cs`, `JunctionControls.cs`, `JunctionTrafficLayer.cs`, and UI Toolkit controllers under `App/UI/` (`BuildWorkspace*`).
  - Preserve selection/picking context (`PickKind`) across view rebuilds so `Delete` removes only the selected sign/crossing/signal/boundary, never its owning road or junction.
  - Protect scene keyboard shortcuts and camera zoom only when actual text/numeric input fields have focus.
- **`Tests/EditMode/`**:
  - Permanent NUnit regression tests for geometry, topology, remapping, compiler snapshots, and persistence migrations.
- **`.agent-work/` (git-ignored)**:
  - Keep all temporary scripts (`.agent-work/scripts/`), reports (`.agent-work/reports/`), screenshots (`.agent-work/screenshots/`), and scratch files (`.agent-work/tmp/`) out of `Assets/`.

