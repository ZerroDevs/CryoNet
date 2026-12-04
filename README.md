<p align="center">
  <img src="Images/CryoNet-Icon.png" alt="CryoNet" width="72" height="72">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-blue" alt="Windows 10 / 11">
  <img src="https://img.shields.io/badge/.NET-10.0%20WPF-purple" alt=".NET 10.0 WPF">
  <img src="https://img.shields.io/badge/License-Apache--2.0-blue" alt="Apache-2.0">
</p>

<p align="center">
  <strong>Offline-first Windows network monitor, NetLimiter-grade per-app firewall &amp; QoS manager, cFosSpeed latency analyzer, DNS/DoH switcher, and Wi-Fi hotspot suite by ZeroNuxi under ZerroDevs.</strong>
</p>

CryoNet combines live bandwidth telemetry, tray dual-row Up/Down speed badges, expandable per-app IPv4/IPv6 connections, firewall Ask prompts, quotas, scheduler, Game Analyzer diagnostics, Line Calibration (Bufferbloat A+..F), Wi-Fi spectrum channel recommender, DNS benchmarking, and a Connectify-inspired PC Wi-Fi hotspot in one sleek CryoTray-styled desktop utility (`0.0.100`).

---

## Key Features

- **Telemetry, Dark CryoTray Menu & Floating Ping HUD:**
  - Dual-row `32x32` taskbar tray badge (`#8DD0FA` Download / `#C6D85D` Upload) + dark themed WPF tray context menu with quick submenus.
  - Resizable `NetOverlayWindow` HUD (`Ctrl+Alt+N` global hotkey) with click-through lock, **2s Hover Auto Click-Through**, and **Fullscreen Auto-Hide**.
  - Optional Scroll-Lock keyboard LED indicator + `MemoryTrimService` off-UI RAM compaction.
- **NetLimiter-Grade App, Connection & Firewall Suite:**
  - Expandable App → IPv4/IPv6 TCP/UDP connections (`SetTcpEntry` kill), **Info View** drawer (`FileVersionInfo`, live per-app chart), **Ask Mode** outbound prompt (`BlockerPromptWindow`), Dedicated Blocked Apps section, Permissions PIN lock.
  - Custom Filters (exe, domains, IP/CIDR, ports, zone `Any`/`Internet`/`LocalNetwork`), Data + Online Time Budgets (`Quotas`), Rule Scheduler (with cross-midnight windows), `ipfilter.dat` / ProtoWall IP Blocklists, Realtime Connection Log (+ CSV export), Connection History, and persistent Long-Term Stats (`%APPDATA%\CryoNet\stats.json`).
- **cFosSpeed Shaping, Game Analyzer & Diagnostics:**
  - 5-tier DSCP QoS priorities (`Highest` to `Lowest`), port-range expressions (`80,443,1000:1010`), Auto Foreground Window boost (`fg_detect`), and `Favor Ping` low-latency scaling.
  - **Line Calibration + Bufferbloat (`A+`..`F`) Speed Test** & **Multi-Hop Ping Breakdown** (Router Hop 1 vs ISP Hop 2 vs Target).
  - **5-Minute Game Analyzer** (Ping, Total & Max-Core CPU %, GPU %, RAM %, Internet BW + automatic bottleneck diagnosis).
  - **Traffic Analysis Category Slots**, **Windows TCP/RWIN/MTU Optimizer**, built-in **`spd` Console (`--cmd`)**, **Net-Talk LAN Sync (`UDP 889`)**, and **Phone/Tablet Mobile Web Skin (`http://LAN-IP:9845/`)**.
- **1-Click DNS/DoH Benchmark & Wi-Fi Spectrum:**
  - 9 built-in DNS/DoH presets (Cloudflare, AdGuard, Quad9, Google, OpenDNS, CleanBrowsing, Control D, NextDNS) + 5-probe latency & stability benchmark.
  - Live Wi-Fi signal inspector & **2.4 / 5 / 6 GHz Spectrum Crowding Recommender**.
- **Connectify-Inspired PC Wi-Fi Hotspot:**
  - Share Ethernet, Wi-Fi, VPN, or USB tether + instant ZXing QR join, connected client ARP/MAC OUI lookup, per-device Internet/Gaming firewall controls, Boot/Wake auto-start, and 1-click **Windows ICS Repair (`SharedAccess + icssvc`)**.
- **Self-Updater & Full/Lite Installers:**
  - Built-in GitHub Releases updater (`vX` → `vY`) with SHA-256 verification, verified rollback backup, and Full Offline / Lite Inno Setup installers.

---

## Build & Packaging

```powershell
dotnet build CryoNet.csproj -c Release
dotnet run --project Tests\CryoNet.Tests.csproj -c Release
```

Build Full + Lite Inno Setup installers & portable ZIPs:

```cmd
Build-CryoNet.cmd
```

See [FEATURES.md](FEATURES.md), [FUNCTIONS.md](FUNCTIONS.md), [SECURITY.md](SECURITY.md), and [CONTRIBUTING.md](CONTRIBUTING.md).

## License

Licensed under the [Apache License 2.0](LICENSE). See [NOTICE](NOTICE).
