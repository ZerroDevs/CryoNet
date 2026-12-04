# CryoNet — Complete Feature Matrix (v0.0.100)

## 1. Monitor, HUD Skins, Mini-Dock, SpeedTest & Visual Route Diagnostics
- **Theme-Aware Snappable HUD (`Ctrl+Alt+N`) & Vertical Mini-Dock Mode:** Floating pill (`Compact`/`Detailed`/`Gamer`) with Corner Snap & mini sparkline, plus toggleable vertical **Mini-Dock** edge widget showing top live apps, speeds, and instant Block/Freeze controls.
- **Multi-Stream SpeedTest, Visual Traceroute & ISP Monthly Cap:** Concurrent multi-connection HTTPS SpeedTest with Bufferbloat grade (`A+`–`F`), hop-by-hop **Visual Traceroute** (`Min/Avg/Max/Loss%`), Game Server Ping Matrix, Global **Monthly ISP Billing Cap** gauge (custom billing cycle day), and 1-click **Network Repair** (`Renew DHCP`, `Restart Adapter`, `Reset Winsock`).
- **Quick Help Legend (`F1`), Chart Crosshairs & Tray Badge Modes:** `F1` shortcut/badge cheat sheet, Monitor & Game Analyzer hover tooltips, and `SpeedDualRow` / `LivePingMs` / `ClassicIcon` tray icon modes.

## 2. Security, Leak Protection & Firewall Auditing
- **Emergency Internet Freeze (`Ctrl+Alt+K`) & VPN Drop Kill-Switch:** Instant non-LAN firewall freeze button + automated tunnel-drop kill switch for WireGuard/OpenVPN/TAP adapters.
- **Binary Tamper Watch (`Hash Guard`), Authenticode & RDAP Inspector:** SHA-256 binary integrity monitoring (auto-blocks tampered `.exe`), signature trust badges in Info View, and 1-click IP RDAP lookup + Block IP.
- **Firewall Conflict Auditor & Windows `hosts` Blocker:** Audits conflicting third-party or orphaned `CryoNet_*` firewall rules with 1-click cleanup, plus reversible fenced `hosts` blocker (`hosts.cryonet.bak`) for Telemetry, Ads, and custom domains.

## 3. Apps Tree, Forward DNS Correlation & Packet Shaper
- **Forward `/displaydns` Matching & Live Cache Viewer:** Correlates resolved CDN domains before PTR fallback; exposes live `/displaydns` entries in **DNS & Wi-Fi**.
- **Optional `WinDivert` RX Shaper + UL QoS Enforced:** Opt-in SHA-256-verified packet-level RX shaper (`WinDivert 2.2`) paired with existing Windows `NetQoS` Upload priority and sustained Download Watch auto-blocking.
- **Inline Edit/Reorder Rules, Quotas, Schedules & Shortcuts:** Full edit/cancel/move ordering, `Ctrl+1..8`, `Ctrl+F`, `Esc`, and Ask Mode prompts.

## 4. Gaming Scorecards, Protocol Stats, Timeline Recorder & Phone Skin v2
- **Post-Game Network Scorecards & Background Update Suppressor:** Auto-records `Min/Avg/P95 Ping`, `Loss %`, and top background bandwidth user per game session (`scorecards.json`), with optional `BITS`/`dosvc` suppression while gaming.
- **Protocol Breakdown, Flow Timeline Recorder & CSV Exports:** `HTTPS (443)`/`HTTP (80)`/`QUIC`/`DNS`/`SSH/RDP`/`LAN SMB` breakdown, live socket flow recorder (`Export CSV/JSON`), and 7-day hourly CSV export.
- **LAN Devices Scanner, Custom Aliases, Wake-on-LAN (`WoL`) & Location Auto-Profiles:** ARP + ping sweep, custom MAC aliases, 1-click UDP port 9 `WoL`, new-MAC alerts, and Wi-Fi SSID/gateway automatic rule switching.
- **Phone Web Skin v2 & Redesigned CryoUtils Settings/Updates:** HTML5 `<canvas>` mobile sparkline + Hotspot/DNS/Kill-Switch remote actions, status health pills, full update & rollback center, crash diagnostics ZIP, invisible adaptive `MemoryTrimService`, and `EN`/`AR` RTL (`155` keys each).
