# CryoNet — Function & Service Registry

## Services
- `TrayIconService`: dark WPF tray ContextMenu, dual-row 32x32 speed badge (`DownBg=#8DD0FA`, `UpBg=#C6D85D`)
- `MemoryTrimService`: `ScheduleTrim`, `PauseForInteraction`, `TrimNow`, `Cancel`, `CurrentWorkingSetMb`
- `UpdaterService` / `UpdateCompletionService` / `UpdateBackupService` / `UpdateStatusService`: `CheckAsync`, `DownloadAsync`, `ApplyUpdate`, `RestoreBackup`, `RecordPending`, `MarkApplied`, `ReadPending`, `CreateVerifiedBackup`
- `LineCalibrationService`: `GradeBufferbloat`, `ComputeFavorPingCapKbps`, `RunCalibrationAsync`
- `TrafficAnalysisSlotService`: `ClassifyApp`, `ComputeSnapshot`
- `SpdConsoleService`: `ExecuteAsync` (`cons`, `pingstat`, `netstat`, `prio`, `mtu`, `trim`, `flush`, `icsrepair`, `calibrate`, `help`)
- `HotspotService`: `StartHotspotAsync`, `StopHotspotAsync`, `RepairIcsServiceAsync`, `GetConnectedClients`, `RenderWifiQrBitmap`
- `PingAndWifiService`: `ProbePingAsync`, `ProbeMultiHopAsync`, `ClassifyHopLatency`, `ScanNearbyBssids`, `ScoreWifiChannels`
- Plus `NetworkMonitorService`, `FirewallAndQosService`, `GameAnalyzerService`, `TcpTuningAndAdapterService`, `IpBlocklistService`, `NetTalkService`, `KeyboardLedService`, `RemoteAdminService`, `TrafficHistoryAndStatsService`, `RuleSchedulerService`, `PermissionsPinService`, `BlockerPromptService`, `DnsService`, `GlobalHotkeyService`, `ThemeService`, `LocalizationService`, `SettingsService`
