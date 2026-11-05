---
name: unity-pipeline
description: >-
  Drives the open Unity Editor for TrafficSim using the Unity MCP server and
  com.unity.pipeline (0.10.0+). Use whenever inspecting or editing scenes and
  assets, checking compilation or console ground truth, running C# script_eval
  checks, or executing targeted EditMode/PlayMode tests in Unity.
---

# Unity Pipeline & MCP in TrafficSim

## 1. Prefer Direct MCP Tools Over Shell CLI

In Antigravity, the `unity` MCP server is connected directly to the host process.
Prefer calling `unity` MCP tools (`call_mcp_tool` with `ServerName: "unity"`) over spawning `unity.exe` in PowerShell, because MCP calls do not require `BypassSandbox: true`:

- **Editor & compilation state**:
  - `editor_status` — check `status`, `compiling`, `domainReloadInProgress`, `playMode`, `unityVersion`.
  - `script_recompile` / `script_recompile_status` — trigger compilation and verify `status == "completed"`, `failed == false`, `compilationFailed == false`.
- **Console ground truth**:
  - `console_status` — inspect `groundTruth.compilationFailed`, `groundTruth.compiling`, `groundTruth.consoleErrors`, and `groundTruth.consoleWarnings`.
  - `console_get` — fetch log entries (`level: "warn"` or `"error"`, `tail: 50`).
  - **Distinguish `groundTruth` from `counts`**: `counts` reflects the historical session buffer, whereas `groundTruth` reflects the live Unity Editor console. Never call `console_clear` to mask warnings or errors.
- **Fast C# evaluation & targeted tests**:
  - `script_eval` / `script_eval_file` — evaluate C# expressions in the live Editor (e.g. calling an NUnit test method directly: `new TrafficSim.Tests.AutomaticRoundaboutTests().ChangingApproachCountBuildsRoundLayoutsIncludingT(3); return "ok";`).
  - `test_run` / `test_status` — run NUnit tests with `mode: "editor"` (or `"playmode"`) and `filter: "<MethodOrClassName>"`.
- **Scene & packages**:
  - `scene_list_open`, `scene_get_hierarchy`, `package_list`, `package_resolve`.

When a CLI-only subcommand is needed (`unity status`, `unity pipeline list`, `unity vcs doctor .`), invoke `<PATH_TO_UNITY_CLI>` with `--project-path '<PATH_TO_TRAFFICSIM>'` and `--format json`.

## 2. Play Mode & C# Edit Guard (UUM-154172)

Before editing any `.cs` file in `Assets/` or `Packages/`:

1. Confirm `playMode == "stopped"` via `editor_status` (or check `EditorApplication.isPlaying == false && EditorApplication.isPlayingOrWillChangePlaymode == false` via `script_eval`).
2. If Play Mode is active, stop it with `editor_playmode_stop` and wait until `editor_status` reports `playMode: "stopped"` before writing C# changes.

## 3. Command Reference Discovery

- To search live Editor commands without dumping the entire catalog, call `pipeline_list_commands` with `query: "<keyword>"` and `detail: "compact"`.
- Full local documentation for `com.unity.pipeline` lives in `Library/PackageCache/com.unity.pipeline@303cb578aa66/Documentation~/command-reference.md`.

