# Security Policy

## Supported Versions

CryoNet actively maintains security fixes for the current `0.0.100` baseline and later releases:

| Version | Supported | Notes |
| :--- | :---: | :--- |
| `>= 0.0.100` / `main` | :white_check_mark: | Supported baseline release line |
| `< 0.0.100` | :x: | Unsupported pre-baseline builds |

Download official releases only from [CryoNet Releases](https://github.com/ZerroDevs/CryoNet/releases).

---

## Reporting a Vulnerability

**Do not report security vulnerabilities through public GitHub issues or pull requests.**

Report privately via one of these channels:
1. **GitHub Private Vulnerability Reporting (Preferred):** [CryoNet Security Advisories](https://github.com/ZerroDevs/CryoNet/security/advisories/new)
2. **Confidential Email:** `usamau32o@gmail.com` with `[CryoNet Security]` in the subject line.

---

## Threat Model & Privacy Boundaries

- **Privileges:** Standard user by default (`asInvoker` manifest). On-demand Administrator elevation (`runas`) is prompted only for system firewall/QoS, DNS/DoH, TCP stack, ICS repair, or SoftAP hotspot actions. CryoNet never installs an unsigned kernel driver.
- **Offline First & Zero Telemetry:** No accounts, analytics, or telemetry. Outbound HTTP/DNS traffic is strictly limited to user-requested ping targets, DNS/DoH servers, GitHub release/checksum checks, and opt-in Line Calibration tests.
- **Permissions PIN & Remote Admin API:** Remote HTTP administration & Phone Web Skin are disabled by default and require explicit user opt-in plus bearer token authentication (`X-CryoNet-Token`). Rule edits can be locked locally with a SHA-256 hashed Permissions PIN.
- **Update Integrity:** Self-updates require matching `.sha256` verification over HTTPS and save an integrity-verified rollback backup under `%LOCALAPPDATA%\CryoNet\Rollback\`.
