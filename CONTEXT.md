# CryoNet — Context Overview

## Baseline Version & Licensing
- **Version:** `0.0.100` (`VERSION` file, MSBuild auto-injected)
- **License:** Apache License 2.0 (`LICENSE`, `NOTICE`)
- **Repository:** `https://github.com/ZerroDevs/CryoNet` (`ZeroNuxi` under `ZerroDevs`)
- **Compliance & Security Docs:** `README.md`, `SECURITY.md`, `CONTRIBUTING.md`, `FEATURES.md`, `FUNCTIONS.md`, `HANDOFF.md`

## Architecture Overview
- **Framework:** `.NET 10.0-windows`, pure WPF (`UseWPF=true`, zero WinForms/SkiaSharp), C# nullable/unsafe enabled.
- **Visual System:** Compact `640×690` (`505px` compact toggle) Dark CryoTray `#141414` and Light `#F5F3EF` surfaces, theme-aware snappable HUD + sparkline, edge-docked `MiniDockWindow`, `F1` `HelpShortcutsWindow` legend, CryoUtils-style Settings & Updates UI with top Health Pills, interactive Monitor & Game Analyzer chart crosshairs, Visual Traceroute, Apps & Tree icons/sort/`LISTEN` badges, and EN/AR localization (`155` keys each) with RTL mirroring.
- **Background Infrastructure:** Silent adaptive `MemoryTrimService` (zero UI surface), `SecurityAndDiagnosticsService` (`crash.log`, Diagnostics `.zip`, Authenticode + SHA-256 Hash Guard + RDAP), `KillSwitchAndAuditService` (`Ctrl+Alt+K` Freeze, VPN Drop Kill-Switch, Firewall conflict auditor), `HostsBlockerService` (fenced system `hosts`), `WinDivertShaperService` (optional opt-in packet RX shaper), `GameSessionScorecardService` (scorecards + game updater suppression), `NetworkProfileMatcherService` (SSID/gateway auto-profiles), `TrayIconService` (`SpeedDualRow` / `LivePingMs` / `ClassicIcon`), `RemoteAdminService` v2 Phone Web Skin, and Authenticode-signable Inno Setup Full/Lite packager.
