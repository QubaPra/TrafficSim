## Summary

<!-- Describe what this PR changes and why. -->

## Architectural & Quality Checklist

- [ ] Pure-C# assemblies (`TrafficSim.Core`, `TrafficSim.Geometry`, `TrafficSim.Network`, `TrafficSim.Persistence`, `TrafficSim.Commands`) remain free of `UnityEngine` references.
- [ ] Multi-entity network edits remain atomic and preserve IDs, overrides, and anchored rules.
- [ ] Added or updated EditMode regression tests in `Assets/TrafficSim/Tests/EditMode/` (if applicable).
- [ ] No machine-specific paths, credentials, or ignored artifacts (`Library/`, `Temp/`, `.agent-work/`) are included.
- [ ] Documentation / third-party `SOURCES.json` updated (if applicable).
