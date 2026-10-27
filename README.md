# TrafficSim

Desktop road-network editor, prepared for a future large-scale traffic simulator. The world uses metres, with X/Z horizontal and Y as elevation; the main view is orthographic from above.

## Open the project

1. Install Git LFS and run `git lfs install --local` in this repository. After cloning, run `git lfs pull`.
2. Open the repository root with Unity **6000.7.0b5**. Package versions are pinned in `Packages`.
3. Open `Assets/TrafficSim/Scenes/RoadEditor.unity`.
4. For scene/prefab merging on another computer, run `unity vcs merge-setup .` with Unity CLI installed.

E1 provides the independent map document, versioned persistence and transactional undo/redo. E2 adds navigation, grid, picking, floating origin and map bounds. E3 adds road geometry, surfaces, elevation profiles and control-point editing. In RoadEditor Play mode, B toggles straight roads and N toggles a spline through successive clicks. Shift-click or Shift-lasso adds to the selection; Shift-drag of an end anchor moves its connected joint. Vehicles are not implemented yet. Standalone builds require an explicit user request.

E4 adds C to continue a selected road, stable snapping with Tab cycling, Alt suppression, Shift angle steps and K/L locks. E5/E6 make lane sockets the default connection targets without Ctrl. Grid visibility (G) and snapping (H) use a 5 m step; H starts enabled. Preview validation uses immutable data: amber means pending, green means valid and red means rejected.

Small previews validate immediately while moving; larger ones use the background worker. Selected-road level editing raises the whole segment and adapts its connected approaches. Width changes preserve elevation. Property edits apply automatically; a dash denotes mixed values or varying elevation.

Height editing keeps the camera and ground grid fixed. Raised roads have shadows, a visible deck/visual piers and a signed height reference to ground Y=0. These visual supports are not yet the engineering/clearance system planned for E9.

E5 adds the “Pasy i przekrój” panel: 12 profiles, per-lane settings, width tapers, merge/split/lane-change relations and direction markings. Map format v4 migrates older documents. Profile edits report affected references and apply as one undoable operation.

E6 adds “Podziel tutaj” / “Scal dwa” under road properties and “Sieć i diagnostyka” for draft/readiness checks. Its immutable, deterministic network snapshot provides a station-based lane graph, typed manoeuvres, geometry and reachability independently of Unity scenes. Split/merge preserve road rules and external lane references. Complex junction generation follows in E7.

E7.1 provides the **T** prototype with three owned approaches, lane movements, conflict geometry and editable movement permissions. Connect external roads through the outer lane sockets or C. Its fixed angles/shared cross-section and geometry lock after attaching roads are temporary prototype limits. The junction interior currently lacks a separate shoulder surface. The current map format is v5 and migrates older maps without inventing junctions.

The approved direction is a universal junction editor with automatic proposals and manual corrections. T/X and roundabouts will initialize the same editable model of independent approaches, surface regions, islands and lane paths. The next step is **E7.2: general approaches, outlines and continuous shoulder geometry**, followed by irregular manual junctions, automatic intersections and islands. Implementation is waiting for the user's next go-ahead; this checkpoint only records the prototype and updated roadmap.

## Documentation

- [Implementation plan](Docs/PLAN_IMPLEMENTACJI.md)
- [E1 data, editing and persistence contracts](Docs/CORE_DATA.md)
- [E2 controls and manual verification](Docs/WORLD_VIEW.md)
- [E3 road creation, geometry and manual verification](Docs/ROAD_GEOMETRY.md)
- [E4 snapping, continuation and preview controls](Docs/ROAD_BUILDING.md)
- [E5 lane profiles and manual verification](Docs/LANES_AND_PROFILES.md)
- [E6 topology, compiler and manual verification](Docs/NETWORK_TOPOLOGY.md)
- [E7.1 T junctions and manual verification](Docs/T_JUNCTIONS.md)
- [Approved junction design and next steps](Docs/JUNCTION_DESIGN.md)
- [Project settings and development workflow](Docs/PROJECT_SETUP.md)
- [Unity / Codex integration and compatibility fixes](Docs/UNITY_INTEGRATION.md)
- [Instructions for coding agents](AGENTS.md)

Project-local Codex configuration is tracked in `.codex/config.toml`. Adjust its executable and project paths on another machine. Agent scratch files belong in the ignored `.agent-work/` directory. Unity caches, local Editor layouts and generated C# solutions are not tracked.
