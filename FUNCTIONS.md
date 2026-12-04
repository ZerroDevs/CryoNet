# CryoNet — Function & Service Registry

## Services
- `KillSwitchAndAuditService`: `BuildKillSwitchCommand`, `ApplyKillSwitchAsync`, `DetectVpnState`, `EvaluateVpnDropTransition`, `AuditFirewallConflictsAsync`, `ParseFirewallAuditOutput`, `CleanupOrphanedCryoNetRulesAsync`
- `HostsBlockerService`: `BuildManagedHostsContent`, `ApplyHostsRulesAsync`, `RestoreHostsBackup`, `TelemetryDomains`, `AdTrackerDomains`
- `WinDivertShaperService`: `IsDriverAvailable`, `UpdatePortLimits`, `BuildAppPortLimits`, `Start`, `Stop`, `ExtractDestPort`, `DownloadAndInstallDriverAsync`
- `HotspotForwardShaper`: `ApplyClientLimits`, `GetDeviceTrafficSnapshot`, `GetTotalTrafficSummary`, `ResetTrafficCounters`, `ExtractIpv4Addresses`, `Stop`
- `GameSessionScorecardService`: `BeginOrTickSession`, `CompleteSessionIfValid`, `GetRecentScorecards`, `SuppressBackgroundUpdatersAsync`
- `SecurityAndDiagnosticsService`: `ComputeFileSha256`, `EvaluateHashGuard`, `GetExecutableSignature`, `LookupIpRdapAsync`, `ParseRdapJson`, `LogUnhandledException`, `CreateDiagnosticsBundle`
- `MemoryTrimService`: `ScheduleTrim`, `StartIdleMonitor`, `ShouldTrimAdaptiveWorkingSet`, `PauseForInteraction`, `TrimNow`, `Cancel`
- `NetworkMonitorService`: `GetDisplayDnsSnapshot`, `RefreshDisplayDnsCache`, `ParseDisplayDnsOutput`, `GetCachedReverseDns`, `GetActiveApps`, `SortAppsByUsage`, `PruneTransientCaches`
- `PingAndWifiService`: `RunVisualTracerouteAsync`, `ParseTracertHops`, `RunDualStackTestAsync`, `ProbeGameMatrixAsync`, `ProbePingAsync`, `GetStatsSnapshot`, `ResetStats`, `TracePathAsync`, `ProbeMultiHopAsync`, `ScanNearbyBssids`, `ScoreWifiChannels`
- `HotspotService`: `QueryStatusAsync`, `StartHotspotAsync`, `StopHotspotAsync`, `RepairIcsServiceAsync`, `GetConnectedClients`, `GetConnectedClientsAsync`, `FindClientRule`, `ApplyClientRule`, `EnforceExpiredDeviceTimers`, `ApplyJoinPolicies`, `EnforceDeviceDataQuotas`, `RecordActivity`, `GetActivitySnapshot`, `ClearActivityLog`, `IsRandomizedMac`, `ParseMdnsPtrResponse`, `RenderWifiQrBitmap`, `ScanLanDevicesAsync`, `ParseLanArpDevices`, `BuildWakeOnLanPacket`, `SendWakeOnLan`
- `CommandPaletteService`: `FilterSuggestions`, `ParseCommand` (supports `block`, `allow`, `cap`, `focus`, `dns`, `freeze`/`unfreeze`, `theme`, `trace`, `tab`, `snooze`, `lanonly`, `report`, `repair`, `mtu`, `regions`, `simple`/`pro`, `hotspot start/stop/repair`)
- `LineCalibrationService`: `RunCalibrationAsync`, `RunMultiStreamSpeedTestAsync`, `GradeBufferbloat`, `ComputeFavorPingCapKbps`
- `TrafficHistoryAndStatsService`: `IngestSample`, `GetStatsReport`, `GetProtocolBreakdown`, `ComputeBillingCycleUsageBytes`, `StartTimelineRecording`, `StopTimelineRecording`, `ExportTimeline`, `ExportHourlyCsvReport`, `EvaluateQuotas`
- `RemoteAdminService`: `/`, `/api/status`, `/api/apps`, `/api/rules`, `/api/profile/set`, `/api/rules/set`, `/api/hotspot/toggle`, `/api/dns/flush`, `/api/dns/set`, `/api/killswitch/toggle`
- `TrayIconService`: `UpdateLiveStatus` (`SpeedDualRow` / `LivePingMs` / `ClassicIcon`), `ShowNotification`, WPF ContextMenu
- `GlobalHotkeyService`: `RegisterOverlayHotkey` (`Ctrl+Alt+N`), `RegisterKillSwitchHotkey` (`Ctrl+Alt+K`)
- Plus `NetworkProfileMatcherService`, `StartupAndAlertService`, `AppIconCacheService`, `ShapingProfileService`, `SpdConsoleService`, `UpdaterService` / `UpdateCompletionService` / `UpdateBackupService` / `UpdateStatusService`, `TrafficAnalysisSlotService`, `DnsService`, `TcpTuningAndAdapterService`, `FirewallAndQosService`, `KeyboardLedService`, `GameAnalyzerService`, `IpBlocklistService`, `NetTalkService`, `RuleSchedulerService`, `PermissionsPinService`, `BlockerPromptService`, `ThemeService`, `LocalizationService`, `SettingsService`
