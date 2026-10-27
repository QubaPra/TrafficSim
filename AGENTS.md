# TrafficSim workspace

Use `Docs/PLAN_IMPLEMENTACJI.md` for current status and the relevant roadmap stage, `Docs/PROJECT_SETUP.md` for workspace setup and `Docs/UNITY_INTEGRATION.md` for tool versions and the embedded SRP Core patch. Read relevant sections when first needed; reuse established context unless the files or task have changed.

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
- Project configuration and E1–E6 are accepted (E6 commit `eb00fe8`). E7.1 and the universal-junction design were checkpointed in `4f406506`. E7.2 is accepted and committed as `1976b28b`. E7.3 and its review corrections are accepted and committed as `d646e3e`. E7.4 automatic crossings are implemented with 229 passing cases and targeted mouse-driven Play Mode checks; they await user review before commit. E7 is not complete. Consult the task-relevant sections of `Docs/CORE_DATA.md`, `Docs/WORLD_VIEW.md`, `Docs/ROAD_GEOMETRY.md`, `Docs/ROAD_BUILDING.md`, `Docs/LANES_AND_PROFILES.md`, `Docs/NETWORK_TOPOLOGY.md`, `Docs/JUNCTION_DESIGN.md`, `Docs/JUNCTION_GEOMETRY.md`, `Docs/JUNCTION_EDITING.md` and `Docs/AUTOMATIC_JUNCTIONS.md`; this is a reference index, not a mandatory full reread each turn. `Docs/T_JUNCTIONS.md` describes the historical prototype. Reuse RoadEditor and the existing setup.
- E7.3 adds/removes irregular approaches, edits corners and actual lane pairs/paths, and rebuilds attached roads/junction approaches atomically through JunctionEditPlan. T remains the initial UI template, not a separate model. Format v7 stores corner offsets and ManualConnection/ManualPath; compiler version is 4. Preserve stable IDs, manual overrides, Enabled and anchored rules; reject conflicting constraints instead of partially applying changes. E7.4 adds automatic T/X/oblique crossings and endpoint-to-interior/patch attachment during building. Cuts, retained-lane/station remapping and rule/link references are one transaction. Require flat supported sections, preserve far endpoints, reject conflicts/central rules atomically, and never form a junction across separated heights. Next after acceptance is E7.5 islands; do not start islands/roundabouts prematurely.
- Direct outer-socket docking remains available: resize a free collinear approach, or rotate/translate a wholly unattached junction. The geometry panel now supports attached editing via JunctionEditing rather than the old generator's placement lock. Lasso focus must use bounds for both Road and Junction; compiler endpoint stations must be inserted as exact 0/axis.Length values rather than multiply/divide round trips.
- Geometry vendors are pinned pure C# sources under `Assets/TrafficSim/ThirdParty/` with licenses and `SOURCES.json`. Clipper2 handles booleans, LibTessDotNet is built with per-source `#define DOUBLE`. Product code must access them through Geometry/PolygonBackend; preserve source provenance and do not replace vendor code with ad-hoc diagnostics. See `Docs/JUNCTION_GEOMETRY.md` for precision and limits.
- Camera focus and ground grid must not follow ActiveHeight automatically. Raised-road deck edges/piers are provisional visual references, not E9 bridge engineering, collision or clearance rules.
- The E2 panel is provisional. Target a compact game UI with icons, categories/tabs, contextual properties and hover tooltips (E12); do not grow a permanent wall of explanatory text or duplicate every keyboard shortcut as a button.

## Efficient investigation and tool output

- Search with `rg`/`rg --files` before reading large files. Read the matching symbols and surrounding lines; expand only when dependencies or uncertainty require it. For known files, inspect the relevant diff instead of repeatedly dumping their full contents. Do not reread unchanged documentation just because a turn resumed or context was compacted; recover missing facts selectively.
- Discover unfamiliar Unity commands through targeted CLI search and their live schema. Filter command inventories before emitting results; retain the schemas needed for the current task and refresh them after version changes or a schema mismatch. Do not print entire command catalogs or broad help pages.
- Parse CLI JSON before returning it to the model. Normally show success/failure, the needed result fields and actionable diagnostics; omit repeated request parameters, server addresses and unrelated metadata. Preserve error codes/messages and inspect every failed operation. Summarize test totals and print individual failures rather than every passing case.
- Bound output at the source, not just with a tool token cap. If a result is truncated, narrow the query rather than repeat the same dump. Save genuinely useful full reports in `.agent-work/reports/` and read details on demand; do not create a report for every routine call.
- Batch independent reads/checks; keep dependent commands sequential. After compilation or Play Mode transitions, check readiness before sending dependent Editor commands. Use a bounded readiness wait for expected domain reloads; stop and report unexpected persistent failures instead of repeatedly retrying unchanged commands.
- Distinguish current console ground truth from the historical captured buffer. Report current compilation and Editor console counts; retrieve relevant log entries when diagnosing a failure. Historical errors are not evidence of a current failure, and server reachability is not evidence of successful compilation.
- Reuse suitable scratch scripts or helper routines for repeated UI interactions instead of recreating their setup. Add a small helper only when actual repetition justifies it; keep agent-only helpers in `.agent-work/`. Do not introduce a new MCP, package, generic framework or permanent product tool solely to reduce agent effort.
- Keep handoffs and progress updates focused on results, unresolved issues and the next action. Do not reproduce raw logs, already-known context or a chronological list of routine commands. Efficiency must not omit relevant source inspection, failure diagnostics or required verification.

## Git and verification

- Track project-local `.codex/config.toml`. Unity plugin stays disabled globally and enabled here. The MCP server is pinned to this checkout; adapt machine paths on another computer.
- Never track `Library`, `Temp`, `Logs`, `UserSettings`, generated solutions or `.csproj` files.
- Scenes, prefabs, materials, `.asset` and `.meta` stay text. Binary art/media patterns use Git LFS. On a new clone run `git lfs install --local`.
- Commit only when requested. Do not push or rewrite history without authorization.
- Each implementation step requires user review before committing. Approval such as “dobrze, przejdź dalej” authorizes committing the completed step and proceeding; a request for corrections does not.
- When handing back an implementation step, include concise manual checks and a short description of the next planned step.
- After product code or Unity asset/settings changes, check actual compilation and current console counts; a reachable Pipeline server is insufficient. Instruction/documentation-only edits need diff/content checks, not Unity startup, recompilation or tests.
- Stop agent-started Play Mode before editing C# files. This Unity beta has UUM-154172: deferred compilation after a code change during Play Mode can assert in `DefaultScenario` on exit. Do not change global preferences or clear the assertion to conceal it.
- Choose verification to match the actual change. Settings/docs/simple asset moves normally need inspection, compilation/console checks or reference validation, not a new test suite.
- Run the smallest meaningful verification first. Broaden to the product suite when shared geometry, topology, persistence or other affected invariants justify it. Once checks pass, repeat them only for relevant subsequent changes, failures or unresolved concerns; a tooltip/documentation change does not require replaying an entire interaction suite. Reuse prior results only when they still cover the current code.
- Do not build standalone executables unless the user explicitly requests a build. Normal development verification uses the Editor, compilation/console checks and targeted tests. Historical build requirements in the roadmap do not override this preference.
- Prefer compilation, console checks and cheap targeted checks. Leave complex interaction scenarios to the user and provide concise manual verification steps; do not spend agent time constructing elaborate road layouts just for verification.
- Add permanent tests for meaningful product invariants and regressions (geometry, graph connectivity, serialization, undo/redo). Avoid tests that merely repeat implementation, disposable smoke-test components and repeated vendor suites without a relevant change.
- Keep test outputs, benchmarks and one-off fixtures in `.agent-work/`. Reusable tests of product behavior may live beside the product's test code when needed.
- Do not clear or suppress diagnostics to claim a clean result. There is no requirement to run tests on every task.
