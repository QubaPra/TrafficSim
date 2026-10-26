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

## Git and verification

- Track project-local `.codex/config.toml`. Unity plugin stays disabled globally and enabled here. The MCP server is pinned to this checkout; adapt machine paths on another computer.
- Never track `Library`, `Temp`, `Logs`, `UserSettings`, generated solutions or `.csproj` files.
- Scenes, prefabs, materials, `.asset` and `.meta` stay text. Binary art/media patterns use Git LFS. On a new clone run `git lfs install --local`.
- Commit only when requested. Do not push or rewrite history without authorization.
- Check actual compilation and current console counts after changes; a reachable Pipeline server is insufficient.
- Use focused existing tests for behavior changes. Do not clear or suppress diagnostics to claim a clean result.
