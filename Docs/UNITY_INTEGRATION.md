# Unity / Codex & Antigravity Integration and Compatibility Notes

Verified configuration (`2026-11-05` update for `agy-tests` and Unity `6000.7.0b8`):

* **Unity Editor:** `6000.7.0b8` (`0bc2e945afca`, upgraded from `6000.7.0b5`)
* **Unity CLI:** `1.0.0-beta.16` (or newer)
* **Unity Agent Plugin (`unity@unity-agent-plugin` / Antigravity `unity`):** `0.1.8-beta`
* **Unity Pipeline (`com.unity.pipeline`):** `0.10.0-exp.1` (previously `0.9.1-exp.1`)
* **URP & SRP Core:** `17.7.0` (built-in from Unity `6000.7.0b8`)

## MCP Configuration Scope

`.codex/config.toml` and `.agents/` store templates for project-scoped Unity MCP stdio integration (`unity mcp --project-path ...`):

* `.agents/plugins.json` declares workspace plugins (`unity`, `context7`).
* `.agents/mcp_config.json` and `.agents/plugins/trafficsim-unity/` store the project-pinned Unity MCP configuration. When `"unity"` is already active globally, `trafficsim-unity` stays disabled by default (`"disabled": true`) to avoid server name collisions.
* `.agents/rules/antigravity.md` and `.agents/skills/` (`unity-pipeline`, `trafficsim-workflow`) document workspace rules and verification workflows.
* Keep `AGENTS.md` and each rule file under 24,000 bytes so Antigravity does not truncate trailing sections.

Machine-specific paths are intentionally kept as placeholders (`<PATH_TO_UNITY_CLI>` and `<PATH_TO_TRAFFICSIM>`). Replace them locally (or use git-ignored `.codex/*.local.toml` / `.agents/*.local.json`) when running on your workstation.

## UUM-154795 Resolution (`6000.7.0b5` -> `6000.7.0b8`)

In Unity `6000.7.0b5`, built-in SRP Core `17.7.0` lacked the `Unity.Pipeline.Attributes` assembly reference in `Editor/CLI/Unity.RenderPipelines.Core.Editor.CLI.asmdef`, causing `CS0246` compilation errors when `com.unity.pipeline` was installed.

As of Unity `6000.7.0b8`, built-in `com.unity.render-pipelines.core@17.7.0` includes `Unity.Pipeline.Attributes` and the updated `IUpscaler` types required by URP. The temporary embedded copy under `Packages/com.unity.render-pipelines.core` has been removed and `Packages/packages-lock.json` resolves `com.unity.render-pipelines.core` from `builtin`.

Additionally, `Assets/TrafficSim/App/UI/Editor/BuildThumbnailCache.cs` checks `ShaderUtil.anythingCompiling` and writes thumbnails only when pixel bytes actually change, preventing redundant `TextureImporter` warnings during domain reloads.

## CLI Verification Commands

Run from the repository root:

```powershell
unity status --project-path '<PATH_TO_TRAFFICSIM>' --format json
unity pipeline list --format json
unity command console status --project-path '<PATH_TO_TRAFFICSIM>' --format json
```

Always check live `groundTruth` console counts and `compilationFailed` rather than relying solely on historical log buffers or server reachability.

## Play Mode and C# Edits (UUM-154172)

Unity 6.7 beta can throw `Mismatched state in DefaultScenario, was Stopping but expected Idle` when exiting Play Mode if a C# script was modified during Play Mode with deferred recompilation. Always stop Play Mode before editing `.cs` files.
