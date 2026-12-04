# CryoNet — Session Handoff (v0.0.100)

## Current State & Completed Milestones
All NetLimiter-grade controls, cFosSpeed shaping/diagnostic systems, Connectify-inspired Hotspot + ICS repair, DNS/DoH benchmarking, dark CryoTray ContextMenu, `MemoryTrimService`, Self-Updater (`vX` -> `vY` + rollback), Full/Lite Inno Setup installers (`Build-CryoNet.cmd`), Apache 2.0 licensing (`LICENSE` + `NOTICE`), `README.md`, `SECURITY.md`, `CONTRIBUTING.md`, `FEATURES.md`, and Settings `About` card (`ZerroDevs/CryoNet`) are complete and verified passing (`0` build warnings/errors, `CHECKS=13 FAILURES=0`, `EN=64 AR=64 DIFF=0`, Inno Setup Full + Lite verified).

## Next Session Notes
- `.github/workflows/release.yml` is currently set to `workflow_dispatch:` so pushing code to `ZerroDevs/CryoNet` does NOT publish an automated release yet. Restore `on.push.paths: [VERSION]` or trigger `workflow_dispatch` manually when ready to ship a public release.
