# CryoNet — Function & Service Registry

## Services
- `KillSwitchAndAuditService`: `BuildKillSwitchCommand`, `ApplyKillSwitchAsync`, `DetectVpnState`, `EvaluateVpnDropTransition`, `AuditFirewallConflictsAsync`, `ParseFirewallAuditOutput`, `CleanupOrphanedCryoNetRulesAsync`
- `HostsBlockerService`: `BuildManagedHostsContent`, `ApplyHostsRulesAsync`, `RestoreHostsBackup`, `TelemetryDomains`, `AdTrackerDomains`
- `WinDivertShaperService`: `IsDriverAvailable`, `UpdatePortLimits`, `Start`, `Stop`, `ExtractDestPort`, `DownloadAndInstallDriverAsync`
- `GameSessionScorecardService`: `BeginOrTickSession`, `CompleteSessionIfValid`, `GetRecentScorecards`, `SuppressBackgroundUpdatersAsync`
- `SecurityAndDiagnosticsService`: `ComputeFileSha256`, `EvaluateHashGuard`, `GetExecutableSignature`, `LookupIpRdapAsync`, `ParseRdapJson`, `LogUnhandledException`, `CreateDiagnosticsBundle`
- `MemoryTrimService`: `ScheduleTrim`, `StartIdleMonitor`, `ShouldTrimAdaptiveWorkingSet`, `PauseForInteraction`, `TrimNow`, `Cancel`
- `NetworkMonitorService`: `GetDisplayDnsSnapshot`, `RefreshDisplayDnsCache`, `ParseDisplayDnsOutput`, `GetCachedReverseDns`, `GetActiveApps`, `SortAppsByUsage`, `PruneTransientCaches`
- `PingAndWifiService`: `RunVisualTracerouteAsync`, `ParseTracertHops`, `RunDualStackTestAsync`, `ProbeGameMatrixAsync`, `ProbePingAsync`, `GetStatsSnapshot`, `ResetStats`, `TracePathAsync`, `ProbeMultiHopAsync`, `ScanNearbyBssids`, `ScoreWifiChannels`
- `HotspotService`: `StartHotspotAsync`, `StopHotspotAsync`, `RepairIcsServiceAsync`, `GetConnectedClients`, `RenderWifiQrBitmap`, `ScanLanDevicesAsync`, `ParseLanArpDevices`, `BuildWakeOnLanPacket`, `SendWakeOnLan`
- `LineCalibrationService`: `RunCalibrationAsync`, `RunMultiStreamSpeedTestAsync`, `GradeBufferbloat`, `ComputeFavorPingCapKbps`
- `TrafficHistoryAndStatsService`: `IngestSample`, `GetStatsReport`, `GetProtocolBreakdown`, `ComputeBillingCycleUsageBytes`, `StartTimelineRecording`, `StopTimelineRecording`, `ExportTimeline`, `ExportHourlyCsvReport`, `EvaluateQuotas`
- `RemoteAdminService`: `/`, `/api/status`, `/api/apps`, `/api/rules`, `/api/profile/set`, `/api/rules/set`, `/api/hotspot/toggle`, `/api/dns/flush`, `/api/dns/set`, `/api/killswitch/toggle`
- `TrayIconService`: `UpdateLiveStatus` (`SpeedDualRow` / `LivePingMs` / `ClassicIcon`), `ShowNotification`, WPF ContextMenu
- `GlobalHotkeyService`: `RegisterOverlayHotkey` (`Ctrl+Alt+N`), `RegisterKillSwitchHotkey` (`Ctrl+Alt+K`)
- Plus `NetworkProfileMatcherService`, `StartupAndAlertService`, `AppIconCacheService`, `ShapingProfileService`, `SpdConsoleService`, `UpdaterService` / `UpdateCompletionService` / `UpdateBackupService` / `UpdateStatusService`, `TrafficAnalysisSlotService`, `DnsService`, `TcpTuningAndAdapterService`, `FirewallAndQosService`, `KeyboardLedService`, `GameAnalyzerService`, `IpBlocklistService`, `NetTalkService`, `RuleSchedulerService`, `PermissionsPinService`, `BlockerPromptService`, `ThemeService`, `LocalizationService`, `SettingsService`
