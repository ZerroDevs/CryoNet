# CryoNet — Context Overview

## Baseline Version & Licensing
- **Version:** `0.0.100` (`VERSION` file, MSBuild auto-injected)
- **License:** Apache License 2.0 (`LICENSE`, `NOTICE`)
- **Repository:** `https://github.com/ZerroDevs/CryoNet` (`ZeroNuxi` under `ZerroDevs`)
- **Compliance & Security Docs:** `README.md`, `SECURITY.md`, `CONTRIBUTING.md`, `FEATURES.md`, `FUNCTIONS.md`, `HANDOFF.md`

## Architecture Overview
- **Framework:** `.NET 10.0-windows`, pure WPF (`UseWPF=true`, zero WinForms/SkiaSharp), C# nullable/unsafe enabled.
- **Visual System:** Compact `640×690` (`505px` compact toggle) Dark CryoTray `#141414` and Light `#F5F3EF` surfaces, theme-aware snappable HUD + sparkline, custom 7px arrowless `ScrollBar`, `CryoTextBox`/`Slider` styles, zero horizontal scrollbars (`WrapPanel` nav + control strips), interactive Monitor & Game Analyzer chart crosshairs, cached `.exe` app icons + `LISTEN` badges + sort/context menu in Apps & Tree, CryoUtils-style Settings & Updates UI with top Health Pills, CryoBlue `#2B88D8` default border (`BorderColorPreset`), custom accessible controls (`Controls.xaml`), and EN/AR runtime localization (`133` keys each) with mirrored RTL.
- **Background Infrastructure:** Global crash handler (`crash.log` + redacted Diagnostics `.zip` export), silent adaptive `MemoryTrimService` (`StartIdleMonitor` + LOH compaction + cache pruners + `SetProcessWorkingSetSizeEx`, zero UI surface), `HWND_MESSAGE` (`-3`) native sinks for tray icon (`NIF_INFO` desktop balloon alerts) and global hotkeys, Windows startup automation (`--minimized`), Auto-Gaming profile switching, SSID/Gateway `NetworkProfileMatcherService`, `ShapingProfileService` + `FirewallAndQosService` real UL QoS + DL Watch auto-block, `PingAndWifiService` + Game Matrix probing, `HotspotService` LAN subnet scanning, Authenticode + RDAP inspector, and `UpdaterService` (`ZerroDevs/CryoNet`) + Authenticode-signable Inno Setup Full/Lite packager.
