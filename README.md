<p align="center">
  <img src="Images/CryoNet-Icon.png" alt="CryoNet" width="72" height="72">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-blue" alt="Windows 10 / 11">
  <img src="https://img.shields.io/badge/.NET-10.0%20WPF-purple" alt=".NET 10.0 WPF">
  <img src="https://img.shields.io/badge/License-Apache--2.0-blue" alt="Apache-2.0">
</p>

<p align="center">
  <strong>A native Windows network telemetry, per-app firewall, traffic shaping, DNS/DoH, and PC hotspot utility created by ZeroNuxi under ZerroDevs.</strong>
</p>

CryoNet keeps live download/upload throughput, game ping, per-application sockets, firewall rules, traffic prioritization, DNS/DoH switching, Wi-Fi spectrum diagnostics, and a shareable PC Wi-Fi hotspot in one compact tray application. Monitor individual IPv4/IPv6 connections, block or throttle applications on the fly, calibrate true line bandwidth against bufferbloat, run 5-minute bottleneck captures in Game Analyzer, benchmark DNS resolvers, and turn your PC into a QR-join Wi-Fi hotspot with per-device controls. Everything runs locally on the machine with no account, no cloud backend, and no telemetry.

The current baseline is `0.0.100`. CryoNet launches as a standard user (`asInvoker`) and requests elevation on demand only when writing Windows Firewall rules, DSCP QoS policies, adapter DNS/TCP stack settings, or starting/repairing the Windows Hotspot and ICS service.

## Contents

- [At a glance](#at-a-glance)
- [Feature tour](#feature-tour)
- [Traffic shaping, line calibration, and Game Analyzer](#traffic-shaping-line-calibration-and-game-analyzer)
- [Apps, firewall rules, and filters](#apps-firewall-rules-and-filters)
- [Long-term stats, logs, and remote admin](#long-term-stats-logs-and-remote-admin)
- [DNS/DoH benchmark and Wi-Fi spectrum](#dnsdoh-benchmark-and-wi-fi-spectrum)
- [PC Wi-Fi Hotspot](#pc-wi-fi-hotspot)
- [Tray, floating HUD, memory trim, and appearance](#tray-floating-hud-memory-trim-and-appearance)
- [Updates](#updates)
- [Install and run](#install-and-run)
- [Build from source](#build-from-source)
- [Testing and diagnostics](#testing-and-diagnostics)
- [Data, privacy, and local files](#data-privacy-and-local-files)
- [Architecture](#architecture)
- [Project layout](#project-layout)
- [Limitations](#limitations)
- [Troubleshooting](#troubleshooting)
- [Security policy](#security-policy)
- [Contributing](#contributing)
- [License and attribution](#license-and-attribution)

## At a glance

| Item | Details |
| --- | --- |
| Platform | Windows 10 and Windows 11, x64 |
| Runtime | .NET 10 with pure WPF (zero WinForms / SkiaSharp) |
| Privileges | Standard user (`asInvoker`) at launch; UAC elevation on demand for Firewall/QoS/DNS/TCP/Hotspot writes |
| Tray badge | `32×32` split badge on `HWND_MESSAGE` (`#8DD0FA` Download top / `#C6D85D` Upload bottom) + dark WPF tray context menu |
| Floating HUD | Optional always-on-top `NetOverlayWindow` (`Ctrl+Alt+N`), click-through lock, 2 s hover auto-unlock, fullscreen auto-hide |
| Monitoring & Shaping | Live NIC throughput sparkline, Traffic Analysis Category Slots, 5-tier DSCP QoS (`Highest`..`Lowest`), `Favor Ping`, `FG Boost`, port-range rules |
| Diagnostics | `Calibrate Line` Bufferbloat grader (`A+`–`F`), Multi-Hop Ping breakdown (Hop 1 / Hop 2 / Target), 5-min Game Analyzer (Ping/CPU/Max-Core/GPU/RAM/BW), `spd` Console |
| Firewall & Rules | Expandable IPv4/IPv6 App -> Socket tree, Dedicated Blocked Apps section, Ask Mode outbound prompts, Custom Filters, Quotas, Cross-midnight Scheduler, `ipfilter.dat` blocklists, Permissions PIN |
| DNS & Wi-Fi | 9 built-in DNS presets + Windows 11 DoH templates, 5-probe multi-server latency/jitter benchmark, Wi-Fi signal inspector & 2.4/5/6 GHz spectrum crowding scorer |
| PC Hotspot | SoftAP sharing (Ethernet/Wi-Fi/VPN/USB), ZXing QR join card, ARP/MAC OUI device list, per-client firewall toggles, Boot/Wake auto-start, 1-click Windows ICS service repair |
| Remote & LAN | Opt-in HTTP Remote API + Phone/Tablet Web Skin (`:9845/`), opt-in Net-Talk LAN broadcast (`UDP 889`, `TTL=1`), Scroll-Lock keyboard LED indicator |
| Appearance | **Dark** (default), **Light**, or **System**; `CryoBlue` (`#2B88D8`) default border + 5 presets; English and Arabic with RTL |
| Storage | `%APPDATA%\CryoNet\settings.json` and `%APPDATA%\CryoNet\stats.json` |
| Network use | Ping/DNS/Line Calibration probes against configured hosts, optional GitHub Releases update checks, opt-in LAN Net-Talk / HTTP Remote UI |
| Installer | Per-user Inno Setup installers (`Full` Offline and `Lite`) + portable ZIPs with `.sha256` checksums |
| License | Apache License 2.0 |

## Feature tour

### Recent Highlights (`v0.0.100`)
- **Command Palette (`Ctrl+K`)**: Quick-action modal with running-app autocomplete (`cap`, `block`, `allow`, `lanonly`, `focus`, `snooze`, `dns`, `freeze`, `theme`, `trace`, `report`) and `Ctrl+Up/Down` history.
- **Tray Quick-Flyout & 6 Tray Icon Styles**: Left-click taskbar icon for a compact live graph, profile pills, `Focus 30m`, `Snooze 15m`, `Freeze`, and `Router vs ISP` status; switch between `Dual-Row Rate (Default)`, `Nordic Dark Dual-Row`, `Live Activity Bars`, `Live Mini-Sparkline`, `Live Latency (ms)`, and `Classic Icon`.
- **LAN-Only Mode, Known-MAC Guard & Live DNS Tail**: Block Internet WAN per app while keeping `LocalNetwork` open, detect unknown LAN MACs on ARP scan, and inspect/sinkhole `ipconfig /displaydns` domains in 1 click.
- **Router vs ISP Watchdog, Micro-DVR & ISP Support Report**: Dual-probe Gateway + WAN health diagnosis, auto-saved latency/loss snapshots with `Copy Proof`, 24×7 congestion heatmap, and 1-click printable HTML ISP diagnostic report.
- **Per-App Automation Bundles, Wi-Fi Signal Chart & Away Webhooks**: Boost/cap app groups on process launch (`OBS`, `CS2`, `Zoom`), track Wi-Fi signal % + link rate, and send opt-in `Discord`/`Slack`/`JSON` webhooks.

### Dashboard

The dashboard is a custom-drawn, resizable Cryo-family WPF window (`800×620`, `MinWidth="510"`, compact/wide layout toggle `⇄`, positioned above the taskbar notification area by default) organized into eight tabs: **Monitor**, **Game Analyzer**, **Apps & Tree**, **Filters & Quotas**, **Stats & Logs**, **DNS & Wi-Fi**, **Hotspot**, and **Settings** (including self-updates, RAM trimming, and About).

The shell uses the shared Cryo-family visual grammar: `#141414` dark surface, Default Cryo Blue `#2B88D8` window border (with Copper, Cyan, Emerald, Violet, and Crimson presets), Light and System theme support, flush underline tabs, and live English/Arabic RTL switching. Right below the tab bar sits a persistent global control strip for live unit selection (`Auto`, `B/s`, `KB/s`, `MB/s`) and one-click switches: **Blocker On**, **Limiter On**, **Priorities On**, **Favor Ping**, **FG Boost**, and **Ask Mode**.

### Monitor, Line Calibration, and Traffic Slots

The **Monitor** tab opens with a gradient connection hero showing the active internet adapter, link type, and live game ping badge, followed by three metric cards (**Download**, **Upload**, and **Game Ping** with jitter and packet loss %) and a dual-series live throughput sparkline with adaptive peak scaling.

- **Internet Connection Picker**: Switch between `Auto (Active Internet Connection)` and any physical adapter; internal NDIS filter shims, loopback, and QoS scheduler virtual interfaces are automatically filtered out.
- **Line Calibration + Bufferbloat (`Calibrate Line`)**: Measures idle baseline ping, maximum loaded Download Mbps, maximum loaded Upload Mbps, and ping spike under load to assign a Bufferbloat grade (`A+` through `F`). Saved calibration data drives dynamic `Favor Ping` background bandwidth caps as a configurable percentage (`FavorPingCapPercent`, default `80%`) of your real ISP throughput instead of fixed static limits.
- **Multi-Hop Ping Breakdown**: Concurrently probes TTL Hop 1 (Local Router), TTL Hop 2 (ISP Access/Aggregation), and Destination Server latency so you can isolate immediately whether latency spikes come from Wi-Fi/router congestion, ISP routing, or the game server itself.
- **Traffic Analysis Category Slots**: A color-coded live stacked breakdown bar splitting current bandwidth into six categories (**Gaming**, **VoIP**, **Streaming**, **Browser**, **P2P/Downloads**, and **System**) alongside percentages of your calibrated line capacity.

## Traffic shaping, line calibration, and Game Analyzer

The **Game Analyzer** tab concentrates packet prioritization, hardware/network bottleneck detection, TCP tuning, and the command console in one view:

### 5-Minute Game Analyzer

Captures a continuous 300-sample (`5-minute`) rolling ring tracking:

- **Ping & Jitter (ms)** to the configured ping target (`1.1.1.1`, `8.8.8.8`, or `9.9.9.9`).
- **Total CPU %** alongside **Max Single-Core CPU %** to catch single-thread game engine saturation even when overall CPU looks moderate.
- **GPU 3D Engine %** and **System RAM %**.
- **Total Internet Bandwidth** in Mbps.
- **Automatic Bottleneck Diagnosis**: Analyzes the correlated samples to flag network congestion, ISP/router bufferbloat, single-core CPU bottlenecks, GPU saturation, or memory pressure, and displays peer telemetry from other CryoNet machines on your LAN when **Net-Talk** (`UDP 889`, `TTL=1`) is enabled.

### Priority QoS, Favor Ping, and Port Rules

- **5-Tier DSCP Policy**: Assigns `Highest` (`DSCP 48`), `High` (`DSCP 46`), `Normal` (`DSCP 0`), `Low` (`DSCP 8`), or `Lowest` (`DSCP 2`) per application and applies Windows Policy-based QoS (`New-NetQosPolicy`) plus optional Download/Upload Kbps throttling (`MapThrottleKbpsToBitsPerSec`).
- **FG Boost (`ForegroundBoostEnabled`)**: Automatically elevates the currently focused foreground desktop application's network priority and restores it when focus shifts.
- **Favor Ping (`FavorPingMode`)**: Scales down background non-gaming traffic dynamically using your calibrated line ceiling to keep game ping flat during downloads or uploads.
- **Port & L7 Protocol Rules**: Define named priority rules using comma- and colon-separated port expressions such as `3478:3497,5060` or `80,443,1000:1010` for `UDP`, `TCP`, or `Any`.
- **IP Blocklist Loader (`ipfilter.dat` / ProtoWall)**: Parse and import standard `ipfilter.dat` / ProtoWall CIDR and IP-range blocklists into outbound firewall block rules.

### Windows TCP Stack Optimizer and Built-In `spd` Console

- **TCP Stack / RWIN / Path-MTU**: Inspects and tunes Windows `netsh int tcp` global parameters (Receive Window Auto-Tuning, Congestion Provider, ECN Capability, RSC), probes the optimal **Path-MTU** (`ping -f -l`), and offers an optional **Auto DNS Cache Refresh** loop warming active domain resolutions every 60 seconds.
- **Built-In `spd` Console (`SpdConsoleService`)**: Run diagnostics and adjust shaping state interactively from the Game Analyzer console bar or headlessly via `--cmd`:

  | Command | Action |
  | --- | --- |
  | `cons` | List active TCP/UDP applications, socket counts, and live Down/Up rates |
  | `pingstat` | Show ping target, current ping/jitter/loss, and calibrated Bufferbloat grade |
  | `netstat` | Display top active remote endpoints and open sockets per process |
  | `prio <app> <level>` | Update an application's QoS priority (`highest`..`lowest`) cleanly from CLI |
  | `mtu` | Run Path-MTU discovery probe against the ping target |
  | `trim` | Trigger immediate off-UI `MemoryTrimService` working-set compaction |
  | `flush` | Flush the Windows DNS resolver cache |
  | `icsrepair` | Repair and restart Windows `SharedAccess` + `icssvc` ICS services |
  | `calibrate` | Output current calibrated Download/Upload Mbps and Bufferbloat score |
  | `help` | List all console commands |

## Apps, firewall rules, and filters

### Apps & Tree

Lists active networked processes enumerated via native `iphlpapi.dll` (`GetExtendedTcpTable` / `GetExtendedUdpTable` for both IPv4 and IPv6), sorted highest live bandwidth first and filterable by **All**, **Online**, or **Blocked** plus live search by app name, executable path, or remote IP.

- **Dedicated Blocked Apps Section**: Any application with a `Block` rule is pinned to its own highlighted **Blocked Apps** section at the top of the list so blocked software is never buried under active traffic.
- **Non-Blocking Rule Actions**: Clicking **Block** or **Allow** updates state immediately in the UI and applies the underlying `New-NetFirewallRule` / `Remove-NetFirewallRule` script asynchronously on a background thread so the interface never freezes.
- **Expandable Sockets & Kill Connection**: Expand any application (`▶`/`▼`) to view individual local/remote endpoints, protocol, zone (`Internet` vs `LocalNetwork`), and per-socket rate; terminate an active TCP stream directly with native `SetTcpEntry` (`MIB_TCP_STATE_DELETE_TCB`).
- **Info View Drawer**: Selecting an application or socket opens the right-hand **Info View** panel displaying executable path, `FileVersionInfo` metadata, reverse DNS hostname, active In/Out Blocker/Limiter/Priority/Quota status badges, and a live selected-entity traffic chart.
- **Interactive Ask Mode (`BlockerPromptWindow`)**: When enabled in the global control bar, unruled outbound executables trigger a non-modal decision dialog displaying process path, remote endpoint, protocol, and zone, letting you choose **Allow**, **Block**, or **Snooze (10 min)** either **Permanent** or **Temporary (15 min)** scoped to `Any`, `Internet`, or `LocalNetwork`.

### Filters & Quotas

- **Custom Filters**: Build compound traffic rules matching executable/path patterns, domain names or suffixes, IP addresses or CIDR prefixes, port specifications, and traffic zones (`Any`, `Internet`, `LocalNetwork`) with independent `Allow`/`Block`, QoS tier, and Kbps caps.
- **Quotas (Data + Online Time Budgets)**: Configure MB data limits and/or active-minutes budgets across `Session`, `Daily`, or `Monthly` windows with configurable limit-reached actions (**Block**, **Limit** to target Kbps, or **Notify**).
- **Rule Scheduler**: Schedule automatic `Block`, `Allow`, or `Limit` rule transitions over defined `HH:mm`–`HH:mm` windows (including cross-midnight ranges such as `23:00`–`07:00`) and days of the week.
- **Permissions PIN Lock**: Hash-protect (`SHA-256`) firewall and rule mutations with a 4+ character PIN; locked sessions show a padlock badge in the titlebar and refuse rule edits until unlocked.

## Long-term stats, logs, and remote admin

The **Stats & Logs** tab provides three synchronized views:

- **Traffic Statistics**: Aggregated Download/Upload totals over **Last 24h**, **Today**, **This Month**, or **All Time**, broken down across **Top Apps**, **Top Remote IPs**, and **Top Ports** and persisted periodically + on clean exit to `%APPDATA%\CryoNet\stats.json`.
- **Connection History**: Cumulative per-app / remote endpoint byte and session table (up to 2,000 rows tracked in memory and persisted per session).
- **Connection Log**: Real-time bounded feed (latest 1,000 events) recording `Connected`, `Blocked`, `Allowed`, `Throttled`, `QuotaReached`, and `Killed` events with timestamps, remote endpoints, zone, and one-click CSV export.

In **Settings**, you can also enable the **HTTP Remote Admin API & Phone Web Skin** (`http://<LAN-IP>:9845/` by default, protected by optional API Bearer/header token) to inspect live throughput, blocked apps, and toggle rules from a phone, tablet, or secondary PC on the local network.

## DNS/DoH benchmark and Wi-Fi spectrum

The **DNS & Wi-Fi** tab combines fast resolver switching with wireless channel telemetry:

- **1-Click DNS/DoH Switcher**: Built-in presets for **Automatic (ISP / DHCP)**, **Cloudflare** (`1.1.1.1`), **Cloudflare Malware Block** (`1.1.1.2`), **Cloudflare Families** (`1.1.1.3`), **AdGuard DNS** (`94.140.14.14`), **Quad9** (`9.9.9.9`), **Google** (`8.8.8.8`), **OpenDNS** (`208.67.222.222`), and **CleanBrowsing** (`185.228.168.9`), plus **Enable DNS-over-HTTPS (Windows 11 DoH)** (`netsh dns add encryption`), **Flush DNS**, and custom Primary/Secondary DNS fields.
- **Check All DNS Benchmark**: Sends 5 ICMP probes per preset in parallel, scores average latency (ms), jitter (ms), and stability %, and highlights the lowest-latency stable resolver for your connection.
- **Wi-Fi Signal Inspector & Spectrum Recommender**: Queries native WLAN (`netsh wlan show interfaces` / `networks mode=bssid`) to display SSID, BSSID, radio PHY, channel, link rate, and RSSI %, scores overlapping co-channel interference across **2.4 GHz**, **5 GHz**, and **6 GHz** bands, and recommends the cleanest channels.

## PC Wi-Fi Hotspot

The **Hotspot** tab wraps Windows' built-in Mobile Hotspot / Tethering APIs into an operational router dashboard:

- **Source & Sharing Control**: Share an active Ethernet, Wi-Fi, VPN, or USB tether interface as a WPA2/WPA3 Wi-Fi hotspot (`Auto`, `2.4 GHz`, or `5 GHz` band), configurable SSID and passphrase (`CryoNet-Hotspot` default), and optional **AdGuard DNS ad & tracker blocking** applied to shared clients.
- **ZXing QR Join Card**: Generates an offline `WIFI:T:WPA;S:...;P:...;;` QR bitmap inside the window so phones and tablets can join without typing passwords.
- **Connected Devices Manager**: Inspects connected hotspot clients via live ARP/MAC lookup and offline OUI vendor resolution, displaying IP, MAC, hardware vendor, and per-client **Internet** / **Gaming QoS** controls.
- **Boot/Wake Survival & 1-Click ICS Repair**: Optional Windows boot/wake auto-restart for your hotspot (`PowerModeChanged` resume watcher + startup sync) and a dedicated **Repair ICS** action resetting and restarting `SharedAccess` and `icssvc` whenever Windows Internet Connection Sharing stalls.

## Tray, floating HUD, memory trim, and appearance

The tray icon is CryoNet's always-available control surface:

- **Dual-Row Dynamic Tray Badge (`32×32`)**: Displays live Download speed on an Ice Blue top band (`#8DD0FA`) and Upload speed on a Lime Green bottom band (`#C6D85D`) using reused GDI bitmaps and proper native `DestroyIcon` cleanup, hosted cleanly on a Win32 message-only window (`HWND_MESSAGE`, `-3`) so no ghost shell window appears in Alt-Tab or Task Manager's foreground window list.
- **Dark CryoTray Context Menu**: Custom-styled dark WPF tray menu displaying a live Download/Upload/Ping telemetry header, submenus for **Traffic Shaping** (`Favor Ping`, `FG Boost`, `Blocker`, `Limiter`, `Ask Mode`), **HUD Overlay** (`Show HUD`, `Click-Through`, `Auto Click-Through`, `Hide on Fullscreen`), and **Hotspot** (`Start`, `Stop`), plus quick entries for **Open Dashboard**, **Game Analyzer**, **Flush DNS**, **Trim App RAM**, **Check for Updates**, and **Exit CryoNet**.
- **Closing to Tray**: Clicking the title-bar **✕** hides CryoNet to the notification area without closing monitoring or firewall/hotspot watchers; choose **Exit CryoNet** in the tray menu to shut down cleanly and flush accumulated stats.
- **Floating HUD (`NetOverlayWindow`)**: Press `Ctrl+Alt+N` (or toggle from tray/Monitor) for an always-on-top live Up/Down + Ping bar. Supports click-through pass-through, **2-second hover auto-unlock** for easy dragging even when locked, and automatic hiding whenever a fullscreen game or video (`SHQueryUserNotificationState`) owns the screen.
- **Memory Trim (`MemoryTrimService`)**: Runs debounced off-UI garbage collection (`GC.Collect` compacting) + `SetProcessWorkingSetSize` when idle or minimized; can also be triggered manually from **Settings** or `spd trim`, and pauses cleanly during UI interaction.
- **Scroll-Lock Keyboard LED**: Optionally blinks your keyboard's Scroll-Lock LED (`keybd_event`) on high ping, high bandwidth spikes, or active traffic bursts.

## Updates

**Settings > Updates & Memory Trim** checks GitHub Releases for `ZerroDevs/CryoNet`:

- **Release channels**: **Stable** (latest non-prerelease release) or **Beta** (includes prereleases).
- **Progress, verification, and rollback**: Displays download percentage progress and release notes, supports cancellation mid-download, verifies the `.sha256` checksum asset before executing the installer, saves a SHA-256 verified rollback executable under `%LOCALAPPDATA%\CryoNet\Rollback`, and passes `--mark-update-applied` so the updated build shows a `Successfully updated from vX to vY!` banner in Settings.
- **Edition matching**: Automatically picks the **Full** setup (`CryoNet-Setup-<version>.exe`) when `coreclr.dll` is present in the app directory, or the **Lite** setup (`CryoNet-Setup-Lite-<version>.exe`) otherwise.

Manual verification example in PowerShell:

```powershell
Get-FileHash .\CryoNet-Setup-0.0.100.exe -Algorithm SHA256
```

## Install and run

### Installer

Download `CryoNet-Setup-<version>.exe` (**Offline Full**, self-contained .NET 10, zero extra downloads) or `CryoNet-Setup-Lite-<version>.exe` (**Lite**, smaller download; installs `.NET 10 Desktop Runtime x64` automatically if absent) from [GitHub Releases](https://github.com/ZerroDevs/CryoNet/releases), verify its `.sha256` checksum file, and run it.

The installer is per-user (`PrivilegesRequired=lowest`) and installs to:

```text
%LOCALAPPDATA%\Programs\CryoNet
```

It creates Start Menu and optional Desktop shortcuts (`desktopicon` task), compresses the installed directory via `compact.exe`, closes any running `CryoNet.exe` before updating files, and leaves `%APPDATA%\CryoNet` configuration and stats intact on uninstall.

### Portable zip

Download `CryoNet-<version>-win-x64.zip` (self-contained Offline Full) or `CryoNet-Lite-<version>-win-x64.zip` (framework-dependent Lite requiring `.NET 10 Desktop Runtime x64`), verify its `.sha256` checksum, extract the archive, and run `CryoNet.exe`. Portable archives bundle `VERSION`, `LICENSE`, and `NOTICE`.

### Requirements

- Windows 10 or Windows 11, x64.
- Administrator UAC prompt approved when applying Firewall rules, QoS policies, DNS/DoH templates, TCP tuning, or Windows Hotspot/ICS repair (passive monitoring runs without elevation).
- Internet access only for Update checks, DNS/ICMP probes, and Line Calibration; all UI features work offline on local LAN interfaces.

### First run

Launching `CryoNet.exe` creates a single-instance mutex (`Local\CryoNet.SingleInstance.v1`), places the live speed badge in the system tray, and opens the dashboard above the tray area. Enable or adjust your preferred adapter, DNS preset, and overlay behavior in **Monitor**, **DNS & Wi-Fi**, and **Settings**.

## Build from source

### Prerequisites

- Windows 10 / 11 x64.
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- Optional, for installers: [Inno Setup 6.3 or newer](https://jrsoftware.org/isdl.php). `build-installer.ps1` automatically checks standard install paths and can install Inno Setup via `winget` if missing.

### Build

```powershell
dotnet restore CryoNet.csproj
dotnet build CryoNet.csproj -c Release
```

The Release executable is written to:

```text
bin\Release\net10.0-windows\CryoNet.exe
```

### CLI & automation

Run `spd` diagnostics or control the PC Wi-Fi Hotspot directly from PowerShell or scripts without launching the GUI (`App.HandleCliArgs`):

```powershell
CryoNet.exe --cmd "pingstat"
CryoNet.exe --cmd "cons"
CryoNet.exe --cmd "prio game.exe high"
CryoNet.exe --hotspot start
CryoNet.exe --hotspot stop
CryoNet.exe --hotspot status
```

`--hotspot` commands output JSON payloads (`{ "ok": true, ... }`) suitable for automation scripts.

### Build the installer and portable zip

Run the one-step batch script to build, test, and package both `Full` and `Lite` variants:

```cmd
Build-CryoNet.cmd
```

Or invoke the PowerShell packager directly (`-Variant All | Full | Lite`):

```powershell
.\build-installer.ps1 -Variant All
```

Outputs are written to `Installer\Output\` and `release\` with matching `.sha256` files:

```text
Installer\Output\CryoNet-Setup-<version>.exe
Installer\Output\CryoNet-Setup-Lite-<version>.exe
release\CryoNet-<version>-win-x64.zip
release\CryoNet-Lite-<version>-win-x64.zip
```

### Versioning and releases

The root `VERSION` file stores three numeric parts (`0.0.100`). MSBuild reads it directly into `Version`, `AssemblyVersion`, `FileVersion`, and `InformationalVersion`, and `build-installer.ps1` injects it into `Installer\CryoNet.iss`. Release workflow `.github/workflows/release.yml` builds Release binaries, runs `CryoNet.Tests`, publishes `Full` and `Lite` artifacts, compiles Inno installers, generates `.sha256` checksums, and attaches assets when dispatched.

## Testing and diagnostics

CryoNet ships with a dependency-free verification suite (`Tests\CryoNet.Tests.csproj`) covering adapter shim filtering, bandwidth app sorting, DSCP QoS mapping, throttle bps math, deterministic firewall rule IDs, DNS stability/latency scoring, Wi-Fi QR escaping & ARP/OUI vendor parsing, Line Calibration Bufferbloat grading & dynamic `Favor Ping` ceiling math, Multi-Hop latency classification, Traffic Analysis slot classification, `spd` command execution, and updater version comparison, SHA-256 verification, and rollback backup restoration:

```powershell
dotnet build CryoNet.csproj -c Release
dotnet run --project Tests\CryoNet.Tests.csproj -c Release
```

Also verify `Strings.en.xaml` and `Strings.ar.xaml` maintain 100% key parity whenever editing localized UI strings.

## Data, privacy, and local files

CryoNet includes zero analytics, zero advertising, and zero cloud accounts. Bandwidth, connection logs, and rule sets remain strictly on the local machine unless you explicitly enable optional LAN/HTTP features or click Update:

- `%APPDATA%\CryoNet\settings.json`: application preferences, theme/border/language choices, hotspot config, per-app rules, custom filters, quotas, schedules, port rules, blocklists, and Permissions PIN SHA-256 hash.
- `%APPDATA%\CryoNet\stats.json`: persisted hourly Download/Upload counters and top Apps/IPs/Ports aggregates.
- `%LOCALAPPDATA%\CryoNet\Rollback\CryoNet.previous.exe`, `version.txt`, and `backup.json`: verified pre-update rollback backup and manifest.
- `%LOCALAPPDATA%\CryoNet\update-applied.json`: one-time update completion marker consumed at startup to display the `vX -> vY` upgrade banner.
- `%TEMP%\CryoNetUpdate\`: temporary downloaded installer assets and `.sha256` files during an update.

Optional network surfaces:

- **Update checks**: standard GitHub Releases HTTPS request to `https://api.github.com/repos/ZerroDevs/CryoNet/releases?per_page=10`.
- **Net-Talk** (`NetTalkEnabled`, off by default): broadcasts minimal telemetry packets to local subnet peers on `UDP 889` (`TTL=1`, never routed to the internet).
- **Remote Admin API / Phone Skin** (`RemoteAdminEnabled`, off by default): binds `HttpListener` locally on port `9845` (configurable), gated by user-set token when configured.

## Architecture

CryoNet runs as a single `.NET 10` WPF process orchestrated by `App.xaml.cs`, coordinating a 1-second dispatcher telemetry tick with background async execution for elevated system actions and network probes:

```text
CryoNet.exe
├── App.xaml.cs                         single-instance mutex, 1s telemetry loop, Ask Mode, tray/HUD/CLI lifecycle
├── Models/
│   ├── NetSettings.cs                  settings schema, themes/borders, calibration, rules, quotas, hotspot state
│   └── NetworkModels.cs                snapshot telemetry, AppNetworkEntry, socket rows, Game Analyzer & slot models
├── Services/
│   ├── NetworkMonitorService           adapter filtering, interface counters, iphlpapi IPv4/IPv6 process mapping
│   ├── FirewallAndQosService           async NetFirewallRule & DSCP NetQosPolicy enforcement, SetTcpEntry kill
│   ├── RuleSchedulerAndBlockerService  custom filters, data/time quotas, cross-midnight schedules, Ask Mode queue
│   ├── LineCalibrationService          loaded Download/Upload calibration, Bufferbloat A+..F grading
│   ├── TrafficAnalysisSlotService      6-slot bandwidth classification (Gaming/VoIP/Stream/Browser/P2P/System)
│   ├── GameAnalyzerService             5-minute (300-sample) Ping/CPU/Max-Core/GPU/RAM/BW ring & bottleneck diagnosis
│   ├── PingAndWifiService              ICMP ping/jitter, Multi-Hop TTL 1/2/Target probes, 2.4/5/6 GHz spectrum scan
│   ├── DnsService                      9 DNS/DoH presets, 5-probe benchmark, Windows 11 DoH netsh apply
│   ├── TcpTuningAndAdapterService      TCP RWIN/ECN/RSC inspection & tuning, Path-MTU probe, DNS warming
│   ├── SpdConsoleService               interactive & --cmd diagnostic console (cons, pingstat, netstat, prio, mtu...)
│   ├── IpBlocklistService              ipfilter.dat / ProtoWall CIDR range parser & blocklist sync
│   ├── HotspotService                  Windows SoftAP controller, ZXing QR generator, ARP/OUI clients, ICS repair
│   ├── TrafficHistoryAndStatsService   persistent hourly stats (%APPDATA%\CryoNet\stats.json), history, CSV logs
│   ├── RemoteAdminService              optional HTTP API + mobile Phone Web Skin on port 9845
│   ├── NetTalkService                  optional UDP 889 TTL=1 LAN peer telemetry broadcast/listener
│   ├── KeyboardLedService              optional Scroll-Lock LED network activity indicator
│   ├── TrayIconService                 HWND_MESSAGE tray host, dual-row 32x32 speed badge, dark WPF ContextMenu
│   ├── MemoryTrimService               debounced off-UI GC compaction & SetProcessWorkingSetSize trimmer
│   ├── UpdaterService (+ Backup/Status/Completion) GitHub Releases check, SHA-256 verification, rollback backup
│   └── Settings / Theme / Localization / GlobalHotkey JSON persistence, Dark/Light/System themes, EN/AR RTL, Ctrl+Alt+N
└── Views/
    ├── MainWindow                      8-tab dashboard + global control bar + Blocked Apps section + Info View drawer
    ├── NetOverlayWindow                always-on-top HUD overlay with click-through & fullscreen auto-hide
    └── BlockerPromptWindow             Ask Mode interactive Allow / Deny (Permanent or 15 min) zone prompt
```

Key design choices:

- **Zero WinForms & minimal native surface**: Tray icons run directly via Win32 `NOTIFYICONDATAW` on an `HWND_MESSAGE` (`-3`) native window; tray menus are native dark-themed WPF `ContextMenu` popups rather than white Win32 system menus.
- **Off-UI firewall and process work**: Windows Firewall and QoS PowerShell/COM operations run asynchronously off the WPF dispatcher thread so toggling **Block** / **Allow** never stalls UI responsiveness.
- **Adaptive formatting & clean cleanup**: All GDI handles (`GetHicon`) are immediately released with `DestroyIcon`, and idle RAM is periodically compacted via `MemoryTrimService`.

## Project layout

```text
CryoNet.csproj                  .NET 10 pure WPF project file and assembly/icon resources
VERSION                         semantic release version consumed by MSBuild and Inno Setup
LICENSE                         Apache License 2.0
NOTICE                          attribution and third-party notices (ZeroNuxi - ZerroDevs, ZXing.Net)
app.manifest                    asInvoker execution level and per-monitor DPI awareness
Build-CryoNet.cmd               one-click build, test suite, and Full + Lite installer packager
build-installer.ps1             PowerShell Full/Lite dotnet publish, ISCC compile, portable zip & SHA-256 generator
Installer/CryoNet.iss           per-user Inno Setup installer definition (Full Offline + Lite variants)
.github/workflows/release.yml   manual GitHub Actions Windows build, test, and asset packager
Models/                         settings and network/telemetry/rule/diagnostics data models
Services/                       monitoring, firewall/QoS, Game Analyzer, calibration, DNS, hotspot, tray, updater, trim
Resources/                      dark/light palette dictionaries, custom WPF control templates, English/Arabic XAML strings
Images/                         application icon assets (CryoNet.ico, CryoNet-Icon.png)
Views/                          MainWindow dashboard, NetOverlayWindow HUD, and BlockerPromptWindow Ask dialog
Tests/                          CryoNet.Tests verification runner
```

## Limitations

- **Windows only.** CryoNet relies on WPF, Win32 `iphlpapi.dll` socket tables, `netsh`, Windows Policy-based QoS (`New-NetQosPolicy`), Windows Firewall, and Windows Wi-Fi Hotspot (`SharedAccess` / `icssvc`).
- **Elevation needed for enforcement.** Standard launch lets you inspect traffic, run benchmarks, and monitor pings safely, while creating/removing firewall blocks, DSCP QoS rules, DNS/DoH settings, TCP tuning, or Hotspot/ICS changes triggers an on-demand elevation prompt.
- **Per-process rate estimation from OS counters.** Traffic monitoring reads live Windows TCP/UDP socket tables paired with NIC interface counters rather than installing a kernel NDIS filter driver; this keeps CryoNet safe against bootloops and driver signing issues while providing real-time per-app throughput visibility.
- **Wi-Fi Hotspot & 6 GHz scan depend on adapter hardware.** Starting a PC Wi-Fi Hotspot requires a Wi-Fi adapter that supports Hosted Network / Wi-Fi Direct SoftAP in Windows, and 6 GHz spectrum scanning requires a Wi-Fi 6E/7 adapter and driver.
- **HUD overlay and exclusive fullscreen.** DirectX/Vulkan exclusive fullscreen games can draw over any topmost desktop overlay; switch games to borderless windowed mode if you want the HUD visible mid-game.
- **Update integrity uses `.sha256` verification.** Downloaded setup executables are verified against the published `.sha256` release asset over HTTPS before launch.

## Troubleshooting

| Problem | What to check |
| --- | --- |
| Firewall Block/QoS/DNS rule did not apply | Approve the UAC elevation prompt when toggling a rule, DNS preset, or TCP tune setting. |
| Tray speed badge is hidden | Open Windows taskbar overflow (`^`) or Taskbar settings and enable **CryoNet** in the notification area. |
| HUD is invisible inside a game | Use borderless windowed mode instead of exclusive fullscreen, or uncheck fullscreen auto-hide in Settings. |
| Hotspot fails to start or connected devices get no internet | Click **Repair ICS** in the **Hotspot** tab to reset `SharedAccess` and `icssvc`, and ensure your chosen source internet adapter is active. |
| Wi-Fi spectrum scanner shows empty list | Confirm the system has an enabled Wi-Fi adapter and Windows Location permissions allow WLAN BSSID scans on Windows 11. |
| Update check fails | Verify internet connectivity to GitHub Releases or try manual download from the **Releases** button in Settings **About**. |
| Arabic layout looks misaligned | Re-select `العربية` in Settings Language to force a full resource dictionary and flow-direction refresh. |

## Security policy

Please report security issues responsibly and privately. See [SECURITY.md](SECURITY.md) for supported versions, vulnerability reporting steps, local secret/PIN handling, and scope notes.

## Contributing

Bug reports, localization updates, and focused pull requests are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) for build verification, theme/RTL localization conventions, and pull request requirements.

## License and attribution

CryoNet is licensed under the [Apache License, Version 2.0](LICENSE). See [NOTICE](NOTICE) for attribution and third-party notices.

Copyright 2026 ZeroNuxi - ZerroDevs.

The application was created by ZeroNuxi under the ZerroDevs organization. Redistributions and derivative works must retain the attribution notice in [NOTICE](NOTICE).
