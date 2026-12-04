# Contributing to CryoNet

Thank you for contributing to **CryoNet** by **ZeroNuxi** under **ZerroDevs**.

## Guiding Principles

1. **Zero kernel-driver risks**: Keep firewall/QoS/TCP optimization in standard Windows user-mode APIs (`netsh advfirewall`, `New-NetQosPolicy`, `iphlpapi.dll`, `netsh int tcp`).
2. **Offline-first privacy**: Zero hidden telemetry, ads, or analytics.
3. **CryoTray / CryoUtils visual language**: Flat dark `#141414` surfaces, CryoBlue (`#2B88D8`) default border, theme tokens (`ColorsDark.xaml` / `ColorsLight.xaml`), and custom dark controls (`Controls.xaml`).
4. **Full EN / AR localization**: Every user-facing string belongs in both `Resources/Strings.en.xaml` and `Resources/Strings.ar.xaml` with matching keys (`EN == AR`).
5. **No WinForms / SkiaSharp**: Pure WPF + Win32 P/Invoke (`HWND_MESSAGE` tray & hotkey sinks).

## Prerequisites

- Windows 10 / 11 (x64)
- .NET 10 SDK (`10.0.x`)
- Optional: Inno Setup 6.3+ for `Build-CryoNet.cmd` / `build-installer.ps1`

## Build & Verify

```powershell
dotnet build CryoNet.csproj -c Release
dotnet run --project Tests\CryoNet.Tests.csproj -c Release
```

To package Full Offline + Lite installers & portable ZIPs cleanly:

```powershell
.\build-installer.ps1 -Variant All
```
