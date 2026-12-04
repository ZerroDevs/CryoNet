# CryoNet — Context Overview

## Baseline Version & Licensing
- **Version:** `0.0.100` (`VERSION` file, MSBuild auto-injected)
- **License:** Apache License 2.0 (`LICENSE`, `NOTICE`)
- **Repository:** `https://github.com/ZerroDevs/CryoNet` (`ZeroNuxi` under `ZerroDevs`)
- **Compliance & Security Docs:** `README.md`, `SECURITY.md`, `CONTRIBUTING.md`, `FEATURES.md`, `FUNCTIONS.md`, `HANDOFF.md`

## Architecture Overview
- **Framework:** `.NET 10.0-windows`, pure WPF (`UseWPF=true`, zero WinForms/SkiaSharp), C# nullable/unsafe enabled.
- **Visual System:** Compact `980×680` default (persisted `MainWindowWidth`/`MainWindowHeight`/`SidebarCollapsed`, `60px` collapsed rail vs `196px` expanded), Dark Obsidian/CryoTray and Light surfaces, smooth `DangerBtn` red hover (`#3DEF4444` / `#66EF4444` border), theme-aware snappable HUD + sparkline, edge-docked `MiniDockWindow` (with active Hotspot count), `F1` `HelpShortcutsWindow` legend, `Ctrl+K` Command Palette, CryoUtils-style Settings & Updates UI with top Health Pills, interactive Monitor & Game Analyzer chart crosshairs, Apps & Tree filter pills/sort/`LISTEN` badges, and EN/AR localization with RTL mirroring.
- **Background Infrastructure:** Silent adaptive `MemoryTrimService` (zero UI surface), `SecurityAndDiagnosticsService` (`crash.log`, Diagnostics `.zip`, Authenticode + SHA-256 Hash Guard + RDAP), `KillSwitchAndAuditService` (`Ctrl+Alt+K` Freeze, VPN Drop Kill-Switch, Firewall conflict auditor), `HostsBlockerService` (fenced system `hosts`), `WinDivertShaperService` + `HotspotForwardShaper` (optional opt-in packet RX + dual-layer Hotspot ICS per-device shaper/counter), `HotspotService` (WinRT hotspot + mDNS/NetBIOS discovery + sticky MAC rules, Guest Guard, quotas, timers, DNS picker, and activity log), `GameSessionScorecardService`, `NetworkProfileMatcherService`, `TrayIconService` (context menu Hotspot live summary + optional `TrayAlertsEnabled` toast balloons), `RemoteAdminService` v2 Phone Web Skin, and Authenticode-signable Inno Setup Full/Lite packager.
