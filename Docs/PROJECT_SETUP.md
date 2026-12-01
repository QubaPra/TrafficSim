# Project Setup and Workspace Environment

Status: Updated for Unity `6000.7.0b8`. For milestone progress see [PLAN_IMPLEMENTACJI.md](PLAN_IMPLEMENTACJI.md); for core E1 contracts see [CORE_DATA.md](CORE_DATA.md).

## Scene and Coordinate Units

* Startup scene: `Assets/TrafficSim/Scenes/RoadEditor.unity` (the only scene in Build Settings).
* `X/Z`: horizontal map plane; `Y`: elevation. `1` Unity unit = `1` metre.
* Flat `2048 × 2048 m` starter ground plane at `Y = 0` (visual starter surface, not a hard map limit).
* Orthographic camera at `Y = 200 m` looking straight down; initial orthographic size `100 m`.
* Single directional light, neutral ambient lighting, no fog, skybox, or post-processing.
* Dedicated URP Lit ground material without heavy terrain or lightmap baking.

## Player and Rendering Settings

* Windows desktop target; resizable `1920 × 1080` default window.
* Product name and root namespace: `TrafficSim`; product version `0.1.0`.
* Linear Color Space, Run in Background enabled, `.NET Standard` API compatibility.
* Single `Desktop` quality level (`PC_RPAsset.asset`): render scale `1`, MSAA `4×`, HDR disabled, VSync `1`, directional shadow distance `800 m` (`4096` shadow atlas, 2 cascades) to cover elevated roads.
* User layers: `Ground`, `Roads`, `RoadPreview`, `EditorHandles`, `Vehicles`.

## Unity Editor Configuration

* `Force Text` serialization and `Visible Meta Files` enabled so scenes, prefabs, materials, and `.meta` GUIDs remain clean in Git.
* New C# scripts use Unix `LF` line endings and the `TrafficSim` namespace.
* Asynchronous shader compilation enabled.
* Full domain and scene reload on Play Mode entry to guarantee deterministic resets during editor verification.
* Local window layouts (`UserSettings/Layouts/*.wlt`) and generated `.csproj` / `.slnx` files are git-ignored.

## Assets and Packages

* Project-owned assets live under `Assets/TrafficSim/`.
* Third-party pure-C# geometry sources (`Clipper2`, `LibTessDotNet`) live under `Assets/TrafficSim/ThirdParty/` with provenance recorded in `SOURCES.json`.
* `com.unity.pipeline` is configured as an Editor-only tool (excluded from development/release player builds).
* Built-in `com.unity.render-pipelines.core@17.7.0` from Unity `6000.7.0b8` is used directly via `Packages/packages-lock.json` (no embedded Core RP copy).

## Git, Git LFS, and Local Files

* `.gitattributes` normalizes source and Unity YAML (`*.cs`, `*.unity`, `*.prefab`, `*.mat`, `*.asset`, `*.meta`) to `LF` text and routes binary images, models, fonts, audio, and archives (`*.png`, `*.ttf`, `*.fbx`, etc.) through **Git LFS**.
* `.agent-work/` (temporary scripts, reports, screenshots, scratch maps) and `.codex/*.local.toml` / `.agents/*.local.json` are git-ignored.
* Run once after cloning:
  ```bash
  git lfs install --local
  git lfs pull
  unity vcs merge-setup .
  ```
