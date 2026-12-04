# CryoNet — Complete Feature Matrix (v0.0.100)

## 1. Monitor, HUD Skins, Chart Tooltips & Automation
- **Theme-Aware Snappable Floating HUD (`Ctrl+Alt+N`):** Matches Dark & Light theme palettes dynamically, supports `Compact`, `Detailed`, and `Gamer` skins, **Corner Snap** (`Free`, `TopLeft`, `TopRight`, `BottomRight`), multi-monitor bounds clamping, 24-sample **mini live sparkline**, right-click ContextMenu, opacity slider, 2s hover unlock, and fullscreen auto-hide.
- **Interactive Chart Crosshair Tooltips:** Hovering the Monitor traffic graph or Game Analyzer charts tracks a live cursor showing exact time offset, DL/UL speeds, Ping, CPU %, and GPU %.
- **Start with Windows (`--minimized`) & Auto-Gaming Switcher:** Elevated Scheduled Task (`CryoNet_AutoStart`) / HKCU Run fallback, plus automatic `Balanced` -> `Gaming` promotion while games run.
- **Desktop Tray Balloon Alerts & Keyboard Shortcuts:** Cooldown-gated `NIF_INFO` alerts (Quotas 80%/100%, 3+ Ping Outages, Hotspot Joins, Updates) plus `Ctrl+1..8`, `Ctrl+F`, and `Esc` tray shortcuts.
- **Connection Overview, Repair, Multi-Hop, Matrix & 8-Slot L7:** Adapter IPv4/Gateway/DNS/MTU + Copy IP, `Renew DHCP`/`Restart Adapter`/`Reset Winsock`, 8-region Game Server Ping Matrix, Line Calibration (`A+`..`F`), Ping Outage histogram, and 8 L7 slots.
- **Silent Automatic RAM Optimizer (`MemoryTrimService`):** Background self-tuning compaction, transient cache pruning (`ReverseDnsCache`, `PidIoSamples`, `AppIconCacheService`), adaptive tray (`20 MB`) / active (`40 MB`) idle monitor, and working-set trim with zero UI clutter.

## 2. Apps Tree, Signer & RDAP Inspector, Filters, Stats CSV & Security
- **Apps & Tree UX:** Cached real `.exe` icons, **All | Online | Listening | Blocked** chips, Sort selector (`Rate`, `Session`, `Name`, `Listen`), `LISTEN` socket badges, right-click ContextMenus, and split **DL Cap (Watch + Auto-Block)** / **UL Limit (QoS Enforced)** controls.
- **Authenticode Signer & IP RDAP Inspector:** Info View verifies PE/Catalog digital signatures (`Signed` vs `Unsigned` warning) and provides 1-click IP WHOIS/ASN/Country CIDR lookup (`RDAP`) + 1-click **Block Remote IP**.
- **Rules, Budgets, Schedules & Reports:** Inline Edit/Cancel for Filters/Quotas/Schedules, filter reordering (`▲`/`▼`), Rule Templates, `ipfilter.dat` blocklists, Interactive Ask Mode, Hourly CSV export (`ExportHourlyCsvReport`), and SHA-256 PIN lock.

## 3. DNS/DoH, Location Auto-Profiles, LAN Scanner & Hotspot
- **Custom DNS, Leak Check & Wi-Fi Spectrum (`2.4 / 5 / 6 GHz`):** 9 DNS/DoH presets, Custom IPv4 DNS inputs, resolver leak check (`whoami.akamai.net`), and nearby BSSID channel crowding recommender.
- **Network Location Auto-Profiles (SSID / Gateway):** Automatically switch Shaping Profile, Ask Mode, and Public Share Shield (`TCP 135,139,445` LAN block) when joining saved Wi-Fi SSIDs or gateways.
- **PC Wi-Fi Hotspot & LAN Subnet Scanner:** SoftAP starter, QR join, ARP + parallel subnet scan with OUI vendors, per-device controls, and Windows ICS Repair.

## 4. Settings, Full Update Lifecycle, Crash Diagnostics & Signed Installers
- **CryoUtils-Style Settings & About/Updates UI:** Status health pills strip, 2-column appearance/HUD/security cards, full updater card (`AutoCheckUpdates`, `AutoInstallUpdates`, `SaveRollbackOnUpdate`, `Stable`/`Beta` channel, `Last checked`, `Clear Cache`, Rollback `Restore` & `Delete Backup`), crash logger (`crash.log`), and 1-click **Export Diagnostics (.zip)**.
- **Full & Lite Inno Installers (`Build-CryoNet.cmd`):** Optional `signtool` Authenticode hook (`CRYONET_SIGN_THUMBPRINT`), `--cmd ip` smoke check, portable ZIPs, and `.sha256` manifests.
