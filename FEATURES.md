# CryoNet — Complete Feature Matrix (v0.0.100)

## 1. Monitor, Tray & HUD
- **Dual-Row Merged Tray Badge (`32×32`)**: Top Ice Blue (`#8DD0FA`) Download / Bottom Lime Green (`#C6D85D`) Upload crisp GDI badge hosted on `HWND_MESSAGE` (`-3`).
- **Dark CryoTray Context Menu**: Custom-styled dark WPF menu (`Controls.xaml`) with live telemetry header, submenus (`Traffic Shaping`, `HUD Overlay`, `Hotspot`), `Game Analyzer`, `Flush DNS`, `Trim App RAM`, `Check for Updates`, `Exit`.
- **Floating Ping & Bandwidth HUD (`Ctrl+Alt+N`)**: Draggable, click-through lock, **2s Hover Auto Click-Through**, **Fullscreen Game/Video Auto-Hide**, live Down/Up + Ping ms.
- **Line Calibration + Bufferbloat (`Calibrate Line`)**: Measures idle baseline ping, Download Mbps under load, Upload Mbps under load, grades Bufferbloat (`A+` to `F`), and calibrates dynamic `Favor Ping` throttling.
- **Multi-Hop Ping Breakdown**: Concurrent TTL Hop 1 (Router) + Hop 2 (ISP) + Destination latency diagnostics.
- **Traffic Analysis Category Slots**: Live stacked bar classifying bandwidth into Gaming, VoIP, Streaming, Browser, P2P/Downloads, and System.

## 2. Game Analyzer, Shaping & TCP Tuning
- **5-Minute Game Analyzer**: 300-sample rolling ring for Ping/Jitter, Total CPU % vs Peak Single-Core %, GPU 3D % + RAM %, Internet BW, and auto-diagnosis banner.
- **5-Tier Priority & Port Expressions**: DSCP QoS (`Highest=48`, `High=46`, `Normal=0`, `Low=8`, `Lowest=2`) + cFosSpeed port-range rules (`80,443,1000:1010`), `FG Boost` foreground window prioritization, and `Favor Ping`.
- **Windows TCP / RWIN / MTU Optimizer**: Reads & optimizes TCP Auto-Tuning (RWIN), Congestion Provider, ECN, RSC, probe Path-MTU (`ping -f -l`), and active DNS cache warming.
- **Built-in `spd` Console & `--cmd` CLI**: Interactive diagnostic bar (`cons`, `pingstat`, `netstat`, `prio`, `mtu`, `trim`, `flush`, `icsrepair`, `calibrate`, `help`).
- **Net-Talk (`UDP 889`) & Phone Web Skin**: LAN subnet peer sharing (`TTL=1`) and responsive mobile HTML5 Web UI (`/`) on configured Remote API port.

## 3. Apps Tree, Blocker, Filters, Quotas, Stats & Security
- **Expandable IPv4 + IPv6 Connection Tree**: Live per-app rates sorted top usage first, Dedicated Blocked Apps section on top, TCP `SetTcpEntry` Kill, **Info View** side drawer (`FileVersionInfo`, reverse DNS, live per-app chart).
- **Interactive Ask Mode (`BlockerPromptWindow`)**: Permanent or 15-min temporary Allow/Deny prompts with zone selector (`Any`, `Internet`, `LocalNetwork`).
- **Custom Filters, Data + Time Budgets & Scheduler**: Domain/IP/Port/Zone firewall & QoS filters, volume/time quotas (`Session`/`Daily`/`Monthly`), cross-midnight schedules, and ProtoWall / eMule `ipfilter.dat` blocklist loader.
- **Long-Term Stats, Connection History & Realtime Log**: Persistent `%APPDATA%\CryoNet\stats.json` hourly breakdown + top Apps/IPs/Ports + CSV log export.
- **Permissions PIN, JSON Backup & Memory Trim**: SHA-256 rule lock, JSON Backup/Restore, Scroll-Lock LED indicator, and off-UI `MemoryTrimService`.

## 4. DNS/DoH Benchmark & Connectify-Style PC Hotspot
- **1-Click DNS/DoH Switcher + Check All**: 9 presets + 5-probe multi-server latency & stability scoring + Windows 11 DoH templates.
- **Wi-Fi Spectrum Recommender (`2.4 / 5 / 6 GHz`)**: Scans nearby BSSIDs and recommends the least-congested channel.
- **PC Wi-Fi Hotspot**: SoftAP starter (Ethernet, Wi-Fi, VPN, USB tether), ZXing QR code join, ARP/MAC OUI client inspector, per-device Internet/Gaming toggles, Boot/Wake Auto-Start, and 1-click **Windows ICS Repair (`cFosICS`)**.

## 5. Self-Updater & Installers
- **GitHub Releases Self-Updater**: `Stable`/`Beta` channels, `vX -> vY` upgrade with `%` progress, Cancel, SHA-256 verification, verified rollback backup/restore, and `Successfully updated from vX to vY!` completion banner.
- **Full & Lite Inno Installers + `Build-CryoNet.cmd`**: Automated publishing, Inno Setup compilation, portable ZIPs, and `.sha256` manifests.
