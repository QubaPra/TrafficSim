# Antigravity IDE / CLI (`agy`) — TrafficSim workspace rules

## Workspace configuration (`.agents/`)

- `.agents/plugins.json` declares the workspace plugins (`unity` and `context7` from `~/.gemini/config/plugins`).
- `.agents/mcp_config.json` and `.agents/plugins/trafficsim-unity/` store the tracked project-pinned `unity` MCP stdio configuration (`<PATH_TO_UNITY_CLI> mcp --project-path <PATH_TO_TRAFFICSIM>`), mirroring `.codex/config.toml`.
- When `"unity"` is already active in global `~/.gemini/config/mcp_config.json` (via `unity mcp configure antigravity --project-path '<PATH_TO_TRAFFICSIM>'`), keep `.agents/plugins/trafficsim-unity` disabled (`"disabled": true`) so MCP server names do not collide. If `"unity"` is removed from global `~/.gemini/config/mcp_config.json` to keep Unity MCP strictly project-local, enable `trafficsim-unity` (`customization://trafficsim-unity` or `agy plugin enable trafficsim-unity`).
- Keep `AGENTS.md` and each file in `.agents/rules/*.md` under Antigravity's `24,000`-byte per-file rule cap so no section at the end of `AGENTS.md` is truncated.

## Unity MCP and CLI usage in Antigravity

- Prefer direct `unity` MCP tools (`call_mcp_tool` on `ServerName: "unity"`, such as `editor_status`, `script_recompile`, `script_recompile_status`, `console_status`, `console_get`, `test_run`, `test_status`, `scene_list_open`, `scene_get_hierarchy`, `script_eval`, `script_eval_file`, `pipeline_list_commands`) for live Editor inspection, testing, and C# evaluation: MCP calls run through the host connection without needing terminal sandbox elevation.
- Target this checkout explicitly (`--project-path '<PATH_TO_TRAFFICSIM>'`) on every CLI invocation of `<PATH_TO_UNITY_CLI>`. Pass `--caller plugin --skill unity-cli` on `unity command` invocations.
- Project skills `.agents/skills/unity-pipeline/SKILL.md` and `.agents/skills/trafficsim-workflow/SKILL.md` document the Unity MCP/Pipeline workflow and TrafficSim architecture/collaboration rules.

## Windows sandbox boundaries

- Run workspace searches (`rg`), file reads, and preparation inside the standard sandbox (`BypassSandbox: false`).
- On Windows, `<PATH_TO_UNITY_CLI>` (outside workspace and localhost Editor socket), `.git/` lockfile writes (`git add`, `git commit`, `git switch`), and Git LFS MSYS2 `sh.exe` filters require running outside the sandbox (`BypassSandbox: true`). Isolate only the single command that requires elevation rather than chaining unrelated steps.

