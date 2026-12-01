# TrafficSim *(Experimental Branch: `agy-tests`)*

> **Note:** `master` is the official, stable development branch. `agy-tests` is an active test/experimental branch building on top of `master` (adding roundabout redesign steps **R1–R5**: non-circular/turbine roundabouts, splitter islands, deflection, tramway corridors, and roundabout control-mode switches).

**An open-source, realistic desktop road-network editor and traffic simulation platform tailored to Polish road geometry, signage, and municipal infrastructure planning.**

TrafficSim is being developed to help **municipalities, large cities, and infrastructure authorities** model real road layouts, evaluate traffic-flow bottlenecks, and prepare reproducible environments for **adaptive signal automation and AI-driven traffic optimization**.

---

## Project Status, Mission & Context

> **Current stage:** Interactive desktop road-network editor and deterministic lane-graph compiler (**E1–E11** implemented; UI migration **E12** and roundabout redesign **R1–R5** in progress). Prebuilt **Windows x64** binaries (`v0.1.0` from `master`) are available on [GitHub Releases](https://github.com/QubaPra/TrafficSim/releases).

* **Municipal Infrastructure Commission (Kraków):** TrafficSim is commissioned to build a strategic infrastructure planning and traffic analysis system for the **City of Kraków**, with operational deployment targeted for **December 2027** to support new route planning, roadwork staging, and urban corridor optimization.
* **National Infrastructure Potential:** If the platform validates successfully at municipal scale, there is prospective interest in evaluating it for broader infrastructure planning at the national ministry level.
* **Team & Development Schedule:** Currently developed solo through the foundational architecture and road-authoring milestones (`v0.1.0`), with a dedicated engineering and testing team scheduled to join in **July** to execute large-scale traffic simulations, scenario validation, and analytical reporting.
* **Honest Scope Today:** Vehicle micro-simulation, real-world GIS/OSM road import, telemetry measurement pipelines, and external AI signal controllers are **planned future milestones** built on top of the current road-network compiler.

---

## Screenshots (`v0.1.0` — `master`)

| Urban Corridor Overview (3D Oblique) |
| :---: |
| ![Urban corridor overview showing 2-lane roundabout, signalized intersection, pedestrian crossings, and elevated bridge overpass](Docs/screenshots/01-corridor-overview.png) |

| Boundary-Driven Roundabout & Inspector | Signalized 4-Way Junction, Signage & Overpass |
| :---: | :---: |
| ![Boundary-driven 2-lane roundabout with compiled lane graph and junction inspector](Docs/screenshots/02-roundabout-junctions.png) | ![Signalized 4-way intersection with Polish D-1 and A-7 signs, pedestrian crossings, signals, and elevated overpass](Docs/screenshots/03-signalized-junction-signs.png) |

---

### Implemented on `agy-tests`

Includes everything from `master`, plus experimental roundabout enhancements (**R1–R5**):

* **Pure C# Domain & Deterministic Compiler (`"noEngineReferences": true`):**
  * Immutable `MapDocument` model (`TrafficSim.Core`, `TrafficSim.Network`) completely decoupled from Unity `GameObject`s and `MonoBehaviour`s.
  * Station-based lane graph compiler (`NetworkCompiler`, `NetworkSnapshot` v21) exporting lane connectivity, conflict geometry, precedence, crossings, signals, and demand boundaries.
  * Atomic transactional editing and undo/redo history (`TrafficSim.Commands`) plus versioned JSON persistence with automatic schema migrations up to **v22** (`TrafficSim.Persistence`).
* **3D Metre-Scale World & Precision Road Geometry:**
  * Orthographic top-down editor (`X/Z` horizontal metres, `Y` elevation), floating origin, angle/grid snapping (`5 m` grid), and lane-socket continuation (`TrafficSim.Geometry` backed by double-precision `Clipper2` and `LibTessDotNet`).
  * 12 customizable lane cross-section profiles, width tapers, merge/split/lane-change relations, and non-destructive road splitting/merging.
* **Universal Junctions & Redesigned Roundabouts (R1–R5):**
  * Irregular multi-arm intersections with editable corners, per-lane movement paths/bans, and raised/traversable/painted islands.
  * Boundary-driven roundabouts (`RoundaboutShape` templates: circle, oval, rounded square, custom 8-weight convex splines), turbine roundabouts with spiral separators, angled approach deflection, splitter islands, tramway corridors, bypasses, and roundabout control-mode switching (`signs` / `signals` / `none`).
* **Elevation, Clearance & Bridge Structures:**
  * Smooth Hermite and linear ramp elevation profiles, `0.45 m` deck / `4.5 m` clearance validation, automatic bridge support placement, and level-filtered inspection views.
* **Polish Traffic Rules, Signage & Controls:**
  * Directional Polish speed limits (`B-33`, `B-34`, `B-42`), priority controls (`D-1`, `A-7`, `B-20`, `C-12`), area signs (`D-42`/`D-43`, `D-7`/`D-8`, `D-9`/`D-10`), lane markings (`P-8a`, `P-9`, `P-14`), pedestrian crossings with refuges (`D-6`), manual signal heads/groups (`S-2`), and spawn/destination demand weights (`TrafficBoundary`).

### Roadmap (Planned Milestones)

1. **Full Editor UX & Large-Map Performance (E12–E16):** Finalize UI Toolkit workspace, autosave/crash recovery, and large-scale map streaming.
2. **Realistic Micro-Simulation & Driver Behavior:** Multi-agent vehicle physics, lane-changing, gap acceptance, yielding, and pedestrian interactions compliant with Polish traffic rules.
3. **Real-World Map Import:** Ingestion of real street networks from open GIS / OpenStreetMap data for Polish cities.
4. **Traffic Measurements & Telemetry:** Virtual loop detectors, travel-time probes, queue length analytics, and intersection throughput benchmarking.
5. **AI & Signal Automation:** External API / RL environment integration for automated adaptive traffic-light optimization at intersection and corridor scale.

---

## Architecture

TrafficSim enforces a strict boundary between pure C# domain logic and Unity adapters across 12 `.asmdef` assemblies under `Assets/TrafficSim/`:

| Assembly | Purpose | Engine Dependency |
| :--- | :--- | :--- |
| `TrafficSim.Core` | Value types (`EntityId`, `WorldPoint`, `Vector3d`), base primitives | Pure C# (`noEngineReferences`) |
| `TrafficSim.Geometry` | Planar geometry and `PolygonBackend` (Clipper2 / LibTessDotNet) | Pure C# (`noEngineReferences`) |
| `TrafficSim.Network` | Immutable road/junction/roundabout model, rules, `NetworkCompiler` | Pure C# (`noEngineReferences`) |
| `TrafficSim.Persistence` | Versioned JSON DTOs and schema migrations (v1–v22) | Pure C# (`noEngineReferences`) |
| `TrafficSim.Commands` | Transactional undo/redo command stack | Pure C# (`noEngineReferences`) |
| `TrafficSim.UnityAdapters` | Bridge helpers between domain types and Unity types | Unity |
| `TrafficSim.Rendering` | Procedural road/junction/sign/bridge meshes and URP shaders | Unity + URP |
| `TrafficSim.App` | Road editor viewport, tools, camera, and UI Toolkit workspace | Unity + UI Toolkit |
| `TrafficSim.BuildUi.Editor` | Editor thumbnail baking utilities | Unity Editor |
| `TrafficSim.Tests.EditMode` | 36 NUnit regression test suites covering geometry, topology, and serialization | Unity Test Framework |
| `TrafficSim.Vendor.*` | Pinned `Clipper2` and `LibTessDotNet` sources | Pure C# |

---

## Getting Started

### Prerequisites

* **Windows Prebuilt Binary (No Unity Required):** Download `TrafficSim-v0.1.0-win64.zip` (`master`) from [GitHub Releases](https://github.com/QubaPra/TrafficSim/releases), extract, and launch `TrafficSim.exe`.
* **Building / Contributing from Source:**
  * **Git LFS** (required for binary `.png` thumbnails, screenshots, UI icons, and fonts)
  * **Unity `6000.7.0b9`** (see `ProjectSettings/ProjectVersion.txt`; URP `17.7.0`, Input System `6.7.0`)
  * **.NET 8+ SDK** *(optional)* — to compile and run the pure-C# domain test suite natively without launching Unity

### Setup

1. Clone the repository and pull LFS assets:
   ```bash
   git clone https://github.com/QubaPra/TrafficSim.git
   cd TrafficSim
   git lfs install --local
   git lfs pull
   ```
2. *(Optional, recommended for contributors)* Configure Unity SmartMerge:
   ```bash
   unity vcs merge-setup .
   ```
3. Open the repository root in **Unity `6000.7.0b9`**.
4. Open `Assets/TrafficSim/Scenes/RoadEditor.unity` and enter Play Mode to use the road editor.
   * **Shortcuts:** `B` (straight road), `N` (spline road), `C` (continue from selected endpoint), `G` (toggle grid), `H` (toggle 5 m snap), `Tab` (cycle snap targets), `Shift + Click/Drag` (multi-select / joint drag).
5. **Run Tests:**
   * **Pure-C# CI Suite (`.NET 8`, 24 test suites):**
     ```bash
     dotnet test .github/ci/TrafficSim.PureTests.csproj --configuration Release
     ```
   * **Full Unity EditMode Suite (36 test suites, including rendering & editor integration):** Open `Window > General > Test Runner > EditMode` in Unity to run everything under `Assets/TrafficSim/Tests/EditMode/`.

> **Note on `.codex/config.toml` & `.agents/`:** Machine-local Unity MCP paths are parameterized with placeholders (`<PATH_TO_UNITY_CLI>`, `<PATH_TO_TRAFFICSIM>`). Update them locally or use ignored `.codex/*.local.toml` / `.agents/*.local.json` overrides if running Unity MCP tools.

---

## Documentation

* [Documentation Index (`Docs/README.md`)](Docs/README.md)
* [Project Setup & Environment (`Docs/PROJECT_SETUP.md`)](Docs/PROJECT_SETUP.md)
* [Unity / MCP Integration Guide (`Docs/UNITY_INTEGRATION.md`)](Docs/UNITY_INTEGRATION.md)
* [Agent Workspace Guidelines (`AGENTS.md`)](AGENTS.md)
* Detailed milestone design specifications (`Docs/PLAN_IMPLEMENTACJI.md`, `CORE_DATA.md`, `NETWORK_TOPOLOGY.md`, `ROUNDABOUT_REDESIGN.md`, etc.) are currently written in Polish; translations and documentation contributions are welcome!

---

## Contributing, Security & Licensing

* Contributions are welcome — please read [CONTRIBUTING.md](CONTRIBUTING.md) and our [Code of Conduct](CODE_OF_CONDUCT.md).
* To report a security issue privately, see [SECURITY.md](SECURITY.md).
* Licensed under the [MIT License](LICENSE). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for bundled third-party libraries and Wikimedia Commons road sign attributions.
