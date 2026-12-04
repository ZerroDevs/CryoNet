# CryoNet — Function & Service Registry

## Services
- `MemoryTrimService`: `ScheduleTrim`, `StartIdleMonitor`, `ShouldTrimAdaptiveWorkingSet`, `PauseForInteraction`, `TrimNow`, `Cancel` (invisible background engine with LOH `CompactOnce`, pre-trim cache pruning, `20 MB` tray / `40 MB` active idle thresholds, `EmptyWorkingSet` + `SetProcessWorkingSetSizeEx`)
- `SecurityAndDiagnosticsService`: `GetExecutableSignature` (Win32 `WinVerifyTrust` + `CryptQueryObject`), `LookupIpRdapAsync`, `ParseRdapJson`, `LogUnhandledException`, `CreateDiagnosticsBundle`
- `NetworkProfileMatcherService`: `FindMatchingProfile`, `ApplyMatchedProfileAsync` (Wi-Fi SSID / gateway auto-profiles + Public Share Shield)
- `StartupAndAlertService`: `BuildStartupCommand`, `ApplyStartup`, `IsStartupEnabled`, `CanEmitAlert`, `ResetAlertCooldownsForTest`
- `AppIconCacheService`: `GetSmallIcon`, `PruneIfOversized`
- `ShapingProfileService`: `Profiles`, `ApplyProfileSettings`, `ApplyProfileAndSyncAsync`, `DescribeProfile`
- `TrayIconService`: dark WPF tray ContextMenu (profiles, HUD skin, Copy IP, hotspot, DNS, Check for Updates), dual-row 32x32 speed badge (`DownBg=#8DD0FA`, `UpBg=#C6D85D`), `ShowNotification` (`NIF_INFO` desktop balloons)
- `UpdaterService` / `UpdateCompletionService` / `UpdateBackupService` / `UpdateStatusService`: `CheckAsync`, `DownloadAsync`, `ApplyUpdate`, `RestoreBackup`, `DeleteBackup`, `ClearDownloadCache`, `GetDownloadCacheBytes`, `RecordPending`, `MarkApplied`, `ReadPending`, `CreateVerifiedBackup`
- `LineCalibrationService`: `GradeBufferbloat`, `ComputeFavorPingCapKbps`, `RunCalibrationAsync`
- `TrafficAnalysisSlotService`: `ClassifyApp`, `ComputeSnapshot`, `IsLikelyGameProcess`
- `SpdConsoleService`: `ExecuteAsync` (`cons`, `pingstat [-clear]`, `slots`/`classes`, `filter [add|clear]`, `budget`, `profile`, `trace`, `ip`, `netstat`, `prio`, `mtu`, `trim`, `flush`, `icsrepair`, `calibrate`, `help`)
- `HotspotService`: `StartHotspotAsync`, `StopHotspotAsync`, `RepairIcsServiceAsync`, `GetConnectedClients`, `RenderWifiQrBitmap`, `ScanLanDevicesAsync`, `ParseLanArpDevices`
- `PingAndWifiService`: `ProbePingAsync`, `GetStatsSnapshot`, `ResetStats`, `ComputeVariance`, `TracePathAsync`, `ProbeMultiHopAsync`, `ClassifyHopLatency`, `ScanNearbyBssids`, `ScoreWifiChannels`, `GameServerTargets`, `ProbeGameMatrixAsync`
- `DnsService`: `Presets`, `ApplyPreset`, `ApplyCustomDns`, `CheckDnsLeakAsync`, `ParseNslookupWhoami`, `FlushDnsCache`, `BenchmarkAllAsync`
- `TcpTuningAndAdapterService`: `GetAdapterOverview`, `ReadTcpStackAndStats`, `ApplyTcpProfileAsync`, `ApplyOptimalTcpStackAsync`, `ProbePathMtuAsync`, `SetAdapterMtuAsync`, `RefreshActiveDomainsAsync`, `RenewDhcpAsync`, `RestartAdapterAsync`, `ResetWinsockAsync`
- `TrafficHistoryAndStatsService`: `IngestSample`, `GetStatsReport`, `GetHistorySnapshot`, `GetLogsSnapshot`, `ExportLogsCsv`, `ExportHourlyCsvReport`, `EvaluateQuotas`
- `FirewallAndQosService`: `ApplyRuleAsync`, `ApplyFilterRuleAsync`, `ApplyGlobalLimitAsync`, `ApplyFavorPingCeilingAsync`, `ClearTemporaryQosAsync`, `ApplyPortPriorityRulesAsync`, `SyncAllRulesAsync`
- `KeyboardLedService` & `RemoteAdminService` & `NetworkMonitorService` (`PruneTransientCaches`) & `GameAnalyzerService` & `IpBlocklistService` & `NetTalkService` & `RuleSchedulerService` & `PermissionsPinService` & `BlockerPromptService` & `GlobalHotkeyService` & `ThemeService` & `LocalizationService` & `SettingsService`
