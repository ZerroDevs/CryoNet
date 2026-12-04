# CryoNet — Context Overview

## Baseline Version & Licensing
- **Version:** `0.0.100` (`VERSION` file, MSBuild auto-injected)
- **License:** Apache License 2.0 (`LICENSE`, `NOTICE`)
- **Repository:** `https://github.com/ZerroDevs/CryoNet` (`ZeroNuxi` under `ZerroDevs`)
- **Compliance & Security Docs:** `README.md`, `SECURITY.md`, `CONTRIBUTING.md`, `FEATURES.md`, `FUNCTIONS.md`, `HANDOFF.md`

## Architecture Overview
- **Framework:** `.NET 10.0-windows`, pure WPF (`UseWPF=true`, zero WinForms/SkiaSharp), C# nullable/unsafe enabled.
- **Visual System:** Dark CryoTray `#141414` surfaces, CryoBlue `#2B88D8` default border (`BorderColorPreset`), custom controls (`FlushTabBtn`, `CryoComboBox`, `CryoCheckBox`, dark `ContextMenu`/`MenuItem`), EN/AR runtime localization with mirrored RTL.
- **Background Infrastructure:** `HWND_MESSAGE` (`-3`) native sinks for tray icon and global hotkeys, `MemoryTrimService` off-UI compaction, and complete `UpdaterService` (`ZerroDevs/CryoNet`) + Inno Setup Full/Lite packager.
