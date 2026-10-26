# TrafficSim

Desktop road-network editor, prepared for a future large-scale traffic simulator. The world uses metres, with X/Z horizontal and Y as elevation; the main view is orthographic from above.

## Open the project

1. Install Git LFS and run `git lfs install --local` in this repository. After cloning, run `git lfs pull`.
2. Open the repository root with Unity **6000.7.0b5**. Package versions are pinned in `Packages`.
3. Open `Assets/TrafficSim/Scenes/RoadEditor.unity`.
4. For scene/prefab merging on another computer, run `unity vcs merge-setup .` with Unity CLI installed.

E1 implements the independent map document, versioned JSON persistence and transactional undo/redo. E2 adds camera navigation, a runtime panel, adaptive grid, point selection, floating origin and editable map bounds. Start Play mode in RoadEditor and click the Game view. Road-building tools and vehicles are not implemented yet; the next stage is road geometry.

## Documentation

- [Implementation plan](Docs/PLAN_IMPLEMENTACJI.md)
- [E1 data, editing and persistence contracts](Docs/CORE_DATA.md)
- [E2 controls and manual verification](Docs/WORLD_VIEW.md)
- [Project settings and development workflow](Docs/PROJECT_SETUP.md)
- [Unity / Codex integration and compatibility fixes](Docs/UNITY_INTEGRATION.md)
- [Instructions for coding agents](AGENTS.md)

Project-local Codex configuration is tracked in `.codex/config.toml`. Adjust its executable and project paths on another machine. Agent scratch files belong in the ignored `.agent-work/` directory. Unity caches, local Editor layouts and generated C# solutions are not tracked.
