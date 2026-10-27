# TrafficSim

Desktop road-network editor, prepared for a future large-scale traffic simulator. The world uses metres, with X/Z horizontal and Y as elevation; the main view is orthographic from above.

## Open the project

1. Install Git LFS and run `git lfs install --local` in this repository. After cloning, run `git lfs pull`.
2. Open the repository root with Unity **6000.7.0b5**. Package versions are pinned in `Packages`.
3. Open `Assets/TrafficSim/Scenes/RoadEditor.unity`.
4. For scene/prefab merging on another computer, run `unity vcs merge-setup .` with Unity CLI installed.

E1 provides the independent map document, versioned persistence and transactional undo/redo. E2 adds navigation, grid, picking, floating origin and map bounds. E3 adds road geometry, surfaces, elevation profiles and control-point editing. In RoadEditor Play mode, B toggles straight roads and N toggles a spline through successive clicks; clicking an existing point or road finishes the stroke. Shift-drag moves coincident geometric anchors together. Lane routing, intersections and vehicles are not implemented yet. Standalone builds require an explicit user request.

E4 adds C to continue a selected road, stable snapping with Tab cycling, Alt suppression, explicit Ctrl lane-port targets, Shift angle steps and K/L locks. Preview validation uses immutable data: amber means pending, green means valid and red means rejected.

Small previews validate immediately while moving; larger ones use the background worker. Selected-road level editing raises the whole segment and adapts its connected approaches. Width changes preserve elevation; the two operations have separate buttons.

Height editing keeps the camera and ground grid fixed. Raised roads have shadows, a visible deck/visual piers and a signed height reference to ground Y=0. These visual supports are not yet the engineering/clearance system planned for E9.

E5 adds the “Pasy i przekrój” panel: 12 profiles, per-lane settings, width tapers, merge/split/lane-change relations and direction markings. Map format v4 migrates older documents. Profile edits report affected references and apply as one undoable operation.

## Documentation

- [Implementation plan](Docs/PLAN_IMPLEMENTACJI.md)
- [E1 data, editing and persistence contracts](Docs/CORE_DATA.md)
- [E2 controls and manual verification](Docs/WORLD_VIEW.md)
- [E3 road creation, geometry and manual verification](Docs/ROAD_GEOMETRY.md)
- [E4 snapping, continuation and preview controls](Docs/ROAD_BUILDING.md)
- [E5 lane profiles and manual verification](Docs/LANES_AND_PROFILES.md)
- [Project settings and development workflow](Docs/PROJECT_SETUP.md)
- [Unity / Codex integration and compatibility fixes](Docs/UNITY_INTEGRATION.md)
- [Instructions for coding agents](AGENTS.md)

Project-local Codex configuration is tracked in `.codex/config.toml`. Adjust its executable and project paths on another machine. Agent scratch files belong in the ignored `.agent-work/` directory. Unity caches, local Editor layouts and generated C# solutions are not tracked.
