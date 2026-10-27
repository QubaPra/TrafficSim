# TrafficSim workspace

Read `Docs/PLAN_IMPLEMENTACJI.md` for the roadmap, `Docs/PROJECT_SETUP.md` for the workspace setup and `Docs/UNITY_INTEGRATION.md` for tool versions and the embedded SRP Core patch.

## Project boundaries

- Unity project root is this repository. Target the open Editor by this checkout's absolute path on every Unity CLI operation.
- The product is a desktop road editor using a 3D world and an orthographic top view. X/Z are horizontal, Y is elevation; 1 Unity unit is 1 metre.
- Keep map data and future simulation independent of GameObjects/rendering. Do not implement new roadmap stages during unrelated cleanup.
- Application assets live under `Assets/TrafficSim/`. Preserve `.meta` files and GUIDs; move assets through AssetDatabase.
- Use Unity CLI / Pipeline for scene, asset and project settings. Discover unfamiliar commands from their live schema.
- Do not edit `Library/PackageCache`. The complete embedded Core RP package has two documented fixes; retain it until a verified upstream replacement.

## Agent working files

- Temporary scripts: `.agent-work/scripts/`; reports: `.agent-work/reports/`; screenshots: `.agent-work/screenshots/`; scratch data: `.agent-work/tmp/`.
- `.agent-work/` is ignored. Do not scatter diagnostic scripts or screenshots through the root or `Assets`.
- Product code, reusable tools and permanent documentation must stay in tracked folders.
- Prefer existing Unity CLI/Pipeline commands and one-off scripts in `.agent-work/`. Do not add diagnostic MonoBehaviours, setup wizards, menu items, generic bootstrappers or tool packages to `Assets` for agent convenience.
- Add a permanent editor tool only when the requested product workflow requires it and existing tools do not cover that need. Do not scaffold empty modules, classes or folders for distant roadmap stages.
- Project configuration and E1–E6 are accepted (E6 commit `eb00fe8`). E7.1 and the universal-junction design were checkpointed in `4f406506`. E7.2 is accepted with 204 passing cases and targeted Play Mode checks; its commit and continuation to E7.3 are authorized. E7 is not complete. Read `Docs/CORE_DATA.md`, `Docs/WORLD_VIEW.md`, `Docs/ROAD_GEOMETRY.md`, `Docs/ROAD_BUILDING.md`, `Docs/LANES_AND_PROFILES.md`, `Docs/NETWORK_TOPOLOGY.md`, `Docs/JUNCTION_DESIGN.md` and `Docs/JUNCTION_GEOMETRY.md`. `Docs/T_JUNCTIONS.md` describes the historical prototype. Reuse RoadEditor and the existing setup.
- E7.2 uses general Junction/JunctionApproach data, independent approach angles/counts/widths, separate carriageway/shoulder surfaces and v5→v6 migration. T remains the current UI template; model/generator tests cover four/five approaches. Next after acceptance is E7.3: adding/removing/manual irregular approaches and editing attached networks. Do not add another hard-coded X or start E7.4 automatic crossings prematurely. Geometry remains locked after external attachment until E7.3; movement toggles stay editable.
- Review fixes add direct outer-socket docking: resize a free collinear approach, or rotate/translate a wholly unattached junction. Preserve every existing external endpoint and anchored rule; reject occupied sockets. The general geometry panel remains locked after attachment. Lasso focus must use bounds for both Road and Junction; compiler endpoint stations must be inserted as exact 0/axis.Length values rather than multiply/divide round trips.
- Geometry vendors are pinned pure C# sources under `Assets/TrafficSim/ThirdParty/` with licenses and `SOURCES.json`. Clipper2 handles booleans, LibTessDotNet is built with per-source `#define DOUBLE`. Product code must access them through Geometry/PolygonBackend; preserve source provenance and do not replace vendor code with ad-hoc diagnostics. See `Docs/JUNCTION_GEOMETRY.md` for precision and limits.
- Camera focus and ground grid must not follow ActiveHeight automatically. Raised-road deck edges/piers are provisional visual references, not E9 bridge engineering, collision or clearance rules.
- The E2 panel is provisional. Target a compact game UI with icons, categories/tabs, contextual properties and hover tooltips (E12); do not grow a permanent wall of explanatory text or duplicate every keyboard shortcut as a button.

## Git and verification

- Track project-local `.codex/config.toml`. Unity plugin stays disabled globally and enabled here. The MCP server is pinned to this checkout; adapt machine paths on another computer.
- Never track `Library`, `Temp`, `Logs`, `UserSettings`, generated solutions or `.csproj` files.
- Scenes, prefabs, materials, `.asset` and `.meta` stay text. Binary art/media patterns use Git LFS. On a new clone run `git lfs install --local`.
- Commit only when requested. Do not push or rewrite history without authorization.
- Each implementation step requires user review before committing. Approval such as “dobrze, przejdź dalej” authorizes committing the completed step and proceeding; a request for corrections does not.
- When handing back an implementation step, include concise manual checks and a short description of the next planned step.
- Check actual compilation and current console counts after changes; a reachable Pipeline server is insufficient.
- Stop agent-started Play Mode before editing C# files. This Unity beta has UUM-154172: deferred compilation after a code change during Play Mode can assert in `DefaultScenario` on exit. Do not change global preferences or clear the assertion to conceal it.
- Choose verification to match the actual change. Settings/docs/simple asset moves normally need inspection, compilation/console checks or reference validation, not a new test suite.
- Do not build standalone executables unless the user explicitly requests a build. Normal development verification uses the Editor, compilation/console checks and targeted tests. Historical build requirements in the roadmap do not override this preference.
- Prefer compilation, console checks and cheap targeted checks. Leave complex interaction scenarios to the user and provide concise manual verification steps; do not spend agent time constructing elaborate road layouts just for verification.
- Add permanent tests for meaningful product invariants and regressions (geometry, graph connectivity, serialization, undo/redo). Avoid tests that merely repeat implementation, disposable smoke-test components and repeated vendor suites without a relevant change.
- Keep test outputs, benchmarks and one-off fixtures in `.agent-work/`. Reusable tests of product behavior may live beside the product's test code when needed.
- Do not clear or suppress diagnostics to claim a clean result. There is no requirement to run tests on every task.
