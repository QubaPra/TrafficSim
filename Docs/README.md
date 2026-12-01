# TrafficSim Documentation

This directory holds the engineering design specifications, verification checklists, and workspace setup guides for **TrafficSim**.

## Setup & Workspace Guides (English)

* [Project Setup & Environment (`PROJECT_SETUP.md`)](PROJECT_SETUP.md) — Scene units, URP rendering profile, Unity Editor settings, Git LFS, and asset conventions.
* [Unity / MCP Integration Guide (`UNITY_INTEGRATION.md`)](UNITY_INTEGRATION.md) — Unity `6000.7.0b8` toolchain versions, UUM-154795 / UUM-154172 notes, and Codex / Antigravity MCP configuration.
* [Agent Workspace Guidelines (`../AGENTS.md`)](../AGENTS.md) — Architectural boundaries and verification conventions.

## Architecture & Milestone Specifications (Polish)

The detailed milestone specifications below were authored during iterative development (E1–E12, R1–R5) and are currently written in Polish. English translations and contributions are welcome.

### Core & Road Editor (E1–E6)
* [Implementation Plan & Roadmap (`PLAN_IMPLEMENTACJI.md`)](PLAN_IMPLEMENTACJI.md)
* [E1: Core Data, Persistence & Undo/Redo (`CORE_DATA.md`)](CORE_DATA.md)
* [E2: World Coordinates, Camera & Picking (`WORLD_VIEW.md`)](WORLD_VIEW.md)
* [E3: Road Axes & Geometry (`ROAD_GEOMETRY.md`)](ROAD_GEOMETRY.md)
* [E4: Building Tool, Snapping & Validation Previews (`ROAD_BUILDING.md`)](ROAD_BUILDING.md)
* [E5: Cross-Sections & Lane Profiles (`LANES_AND_PROFILES.md`)](LANES_AND_PROFILES.md)
* [E6: Network Topology & Snapshot Compiler (`NETWORK_TOPOLOGY.md`)](NETWORK_TOPOLOGY.md)

### Junctions & Roundabouts (E7–E8, R1–R5)
* [Universal Junction Design (`JUNCTION_DESIGN.md`)](JUNCTION_DESIGN.md)
* [T-Junction Prototype (`T_JUNCTIONS.md`)](T_JUNCTIONS.md)
* [General Approaches, Shoulders & Polygon Backend (`JUNCTION_GEOMETRY.md`)](JUNCTION_GEOMETRY.md)
* [Junction Editing & Irregular Approaches (`JUNCTION_EDITING.md`)](JUNCTION_EDITING.md)
* [Automatic Crossings & Attachments (`AUTOMATIC_JUNCTIONS.md`)](AUTOMATIC_JUNCTIONS.md)
* [Junction Islands & Holes (`JUNCTION_ISLANDS.md`)](JUNCTION_ISLANDS.md)
* [Junction Stabilization & Docking (`JUNCTION_STABILIZATION.md`)](JUNCTION_STABILIZATION.md)
* [Single-Lane Roundabouts (`ROUNDABOUTS.md`)](ROUNDABOUTS.md)
* [Multi-Lane Roundabouts & Bypasses (`MULTILANE_ROUNDABOUTS.md`)](MULTILANE_ROUNDABOUTS.md)
* [Junction-to-Roundabout Conversion (`ROUNDABOUT_CONVERSION.md`)](ROUNDABOUT_CONVERSION.md)
* [Noncircular Roundabout Shapes (`ROUNDABOUT_SHAPES.md`)](ROUNDABOUT_SHAPES.md)
* [Roundabout Compositions & Limits (`ROUNDABOUT_COMPOSITIONS.md`)](ROUNDABOUT_COMPOSITIONS.md)
* [Roundabout Redesign R1–R5 (`ROUNDABOUT_REDESIGN.md`)](ROUNDABOUT_REDESIGN.md)

### Elevation, Traffic Rules & UI (E9–E12)
* [Road Clearance & Physical Profiles (`ROAD_CLEARANCE.md`)](ROAD_CLEARANCE.md)
* [Smooth Elevation & Ramp Profiles (`ROAD_ELEVATION_PROFILES.md`)](ROAD_ELEVATION_PROFILES.md)
* [Bridge Supports & Level Views (`BRIDGE_STRUCTURES.md`)](BRIDGE_STRUCTURES.md)
* [Polish Speed Signs (`SPEED_SIGNS.md`)](SPEED_SIGNS.md)
* [Junction Priority Controls (`JUNCTION_TRAFFIC_CONTROLS.md`)](JUNCTION_TRAFFIC_CONTROLS.md)
* [Pedestrian Crossings & Refuges (`PEDESTRIAN_CROSSINGS.md`)](PEDESTRIAN_CROSSINGS.md)
* [Manual Traffic Signals (`MANUAL_SIGNALS.md`)](MANUAL_SIGNALS.md)
* [Traffic Spawn/Destination Boundaries (`TRAFFIC_BOUNDARIES.md`)](TRAFFIC_BOUNDARIES.md)
* [UI Migration Spec (`BUILD_UI_MIGRATION.md`)](BUILD_UI_MIGRATION.md)
* [Road Sign SVG Asset Provenance (`UI_ASSETS_TO_DOWNLOAD.md`)](UI_ASSETS_TO_DOWNLOAD.md)
* [HTML Road Editor Prototype (`Prototypes/road-editor/README.md`)](Prototypes/road-editor/README.md)
