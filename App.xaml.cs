using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using CryoNet.Models;
using CryoNet.Services;
using CryoNet.Views;

namespace CryoNet
{
    public partial class App : Application
    {
        public static App? CurrentApp { get; private set; }
        public bool IsExiting => _exiting;

        private readonly NetworkMonitorService _monitor = new();
        private readonly PingAndWifiService _pingWifi = new();
        private TrayIconService? _tray;
        private MainWindow? _mainWindow;
        private NetOverlayWindow? _overlay;
        private MiniDockWindow? _miniDock;
        private TrayFlyoutWindow? _flyout;
        private DispatcherTimer? _sampleTimer;
        private Mutex? _singleInstance;
        private bool _exiting;
        private bool _promptOpen;
        private int _pingMs;
        private int _jitterMs;
        private int _lossPct;
        private bool _pingOk;
        private int _tickCount;
        private int _sampling;
        private int _pingInFlight;

        private string _lastBoostedFgExe = "";
        private bool _autoGameActive;
        private ShapingProfile _autoGamePrevProfile = ShapingProfile.Balanced;
        private DateTime _lastGameSeenUtc;
        private readonly HashSet<string> _knownHotspotMacs = new(StringComparer.OrdinalIgnoreCase);
        private bool _hotspotMacsSeeded;
        private string _lastMatchedNetKey = "";
        private readonly Dictionary<string, int> _dlBreachCounts = new(StringComparer.OrdinalIgnoreCase);
        private bool _prevVpnUp;
        private bool _vpnKillEngaged;
        private WatchdogState _prevWatchdogState = WatchdogState.Healthy;
        private int _lastGatewayPingMs;
        private bool _lastGatewayOk;

        public LagMicroDvrService LagMicroDvr { get; } = new();
        public AppAutomationBundleService AutomationBundles { get; } = new();
        public GatewayWatchdogService GatewayWatchdog { get; } = new();
        public SpeedTestHistoryService SpeedTestHistory { get; } = new();
        public SecurityRadarService SecurityRadar { get; } = new();
        public CfosPlusEngineService CfosPlusEngine { get; } = new();
        public RuleSnoozeService RuleSnooze { get; } = new();
        public FocusModeService FocusMode { get; } = new();
        public SmartLagShieldService SmartLagShield { get; } = new();
        public GameSessionScorecardService GameScorecards { get; } = new();
        public WinDivertShaperService WinDivert { get; } = new();
        public TrafficHistoryAndStatsService StatsService { get; } = new();
        public BlockerPromptService BlockerPrompt { get; } = new();
        public RemoteAdminService RemoteAdmin { get; } = new();
        public GameAnalyzerService GameAnalyzer { get; } = new();
        public NetTalkService NetTalk { get; } = new();
        public KeyboardLedService KeyboardLed { get; } = new();
        public IReadOnlyList<AppNetworkEntry> LatestApps { get; private set; } = Array.Empty<AppNetworkEntry>();
        public IReadOnlyList<NetworkAdapterItem> LatestAdapters { get; private set; } = Array.Empty<NetworkAdapterItem>();
        public NetworkSnapshot LatestSnapshot { get; private set; } = new();
        public PingStatsSnapshot LatestPingStats { get; private set; } = new();
        public WifiStatusInfo LatestWifi { get; private set; } = new();
        public TrafficSlotSample LatestSlots { get; private set; } = new();
        public void ResetPingStats()
        {
            _pingWifi.ResetStats();
            LatestPingStats = _pingWifi.GetStatsSnapshot();
        }
        public string? UpdatedFromToBanner { get; private set; }
        private readonly List<string> _recentLagSpikes = new();
        private DateTime _lastLagSpikeRecordedUtc = DateTime.MinValue;
        public IReadOnlyList<string> GetRecentLagSpikes()
        {
            lock (_recentLagSpikes) return _recentLagSpikes.ToList();
        }
        public event Action<NetworkSnapshot, WifiStatusInfo>? TelemetryUpdated;
        public event Action? RulesUpdatedExternally;

        public App()
        {
            CurrentApp = this;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += (_, ex) =>
            {
                SecurityAndDiagnosticsService.LogUnhandledException("Dispatcher", ex.Exception);
                ex.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
                SecurityAndDiagnosticsService.LogUnhandledException("AppDomain", ex.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (_, ex) =>
            {
                SecurityAndDiagnosticsService.LogUnhandledException("UnobservedTask", ex.Exception);
                ex.SetObserved();
            };

            base.OnStartup(e);
            try
            {
                System.Windows.Media.Animation.Timeline.DesiredFrameRateProperty.OverrideMetadata(
                    typeof(System.Windows.Media.Animation.Timeline),
                    new FrameworkPropertyMetadata { DefaultValue = 30 });
            }
            catch { }
            if (HandleCliArgs(e.Args))
            {
                return;
            }

            _singleInstance = new Mutex(true, @"Local\CryoNet.SingleInstance.v1", out bool createdNew);
            if (!createdNew)
            {
                Shutdown();
                return;
            }

            var s = SettingsService.Instance.Current;
            ThemeService.Apply(s.Theme, s.AccentPreset, s.BorderColorPreset);
            LocalizationService.Instance.Apply(s.Language);
            UpdateStatusService.Instance.Restore(s);
            SettingsService.Instance.SettingsChanged += ApplySettings;

            var completed = UpdateCompletionService.ReadPending(UpdaterService.CurrentVersion);
            if (completed != null)
            {
                UpdatedFromToBanner = $"Successfully updated from v{completed.FromVersion} to v{completed.ToVersion}!";
                UpdateCompletionService.Clear();
            }

            _tray = new TrayIconService();
            _tray.OpenRequested += () => Dispatcher.BeginInvoke(new Action(ShowMainWindow));
            _tray.FlyoutRequested += () => Dispatcher.BeginInvoke(new Action(ToggleTrayFlyout));
            _tray.TrayBadgeModeRequested += mode => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.TrayBadgeMode = mode;
                SettingsService.Instance.Save();
                _tray?.UpdateLiveStatus(
                    LatestSnapshot.DownloadBytesPerSec,
                    LatestSnapshot.UploadBytesPerSec,
                    $"CryoNet · DL {NetworkMonitorService.FormatSpeed(LatestSnapshot.DownloadBytesPerSec, cur.RateUnitMode)}",
                    cur.DynamicTrayIcon,
                    cur.TrayBadgeMode,
                    LatestSnapshot.PingMs);
            });
            _tray.OpenGameAnalyzerRequested += () => Dispatcher.BeginInvoke(() => { ShowMainWindow(); _mainWindow?.SelectGameAnalyzerTab(); });
            _tray.ToggleOverlayRequested += () => Dispatcher.BeginInvoke(new Action(ToggleOverlay));
            _tray.ToggleClickThroughRequested += () => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.OverlayClickThrough = !cur.OverlayClickThrough;
                SettingsService.Instance.Save();
            });
            _tray.ToggleFavorPingRequested += () => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.FavorPingMode = !cur.FavorPingMode;
                SettingsService.Instance.Save();
                _ = FirewallAndQosService.ApplyFavorPingCeilingAsync(cur);
            });
            _tray.ToggleFgBoostRequested += () => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.ForegroundBoostEnabled = !cur.ForegroundBoostEnabled;
                if (!cur.ForegroundBoostEnabled && !string.IsNullOrEmpty(_lastBoostedFgExe) && !cur.AppRules.ContainsKey(_lastBoostedFgExe))
                {
                    string prev = _lastBoostedFgExe;
                    _lastBoostedFgExe = "";
                    _ = FirewallAndQosService.ClearTemporaryQosAsync(prev);
                }
                SettingsService.Instance.Save();
            });
            _tray.ShapingProfileRequested += profile => Dispatcher.BeginInvoke(async () =>
            {
                await ShapingProfileService.ApplyProfileAndSyncAsync(SettingsService.Instance.Current, profile);
                RulesUpdatedExternally?.Invoke();
            });
            _tray.HudSkinRequested += skin => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.HudSkin = skin;
                SettingsService.Instance.Save();
            });
            _tray.ToggleBlockerRequested += () => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.GlobalBlockerEnabled = !cur.GlobalBlockerEnabled;
                SettingsService.Instance.Save();
                _ = FirewallAndQosService.SyncAllRulesAsync(cur);
            });
            _tray.ToggleLimiterRequested += () => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.GlobalLimiterEnabled = !cur.GlobalLimiterEnabled;
                SettingsService.Instance.Save();
                _ = FirewallAndQosService.SyncAllRulesAsync(cur);
            });
            _tray.ToggleHotspotRequested += () => Dispatcher.BeginInvoke(async () =>
            {
                var st = await HotspotService.QueryStatusAsync();
                var cur = SettingsService.Instance.Current;
                if (st.IsRunning) await HotspotService.StopHotspotAsync();
                else await HotspotService.StartHotspotAsync(cur.HotspotSsid, cur.HotspotPassword, cur.HotspotBand, cur.HotspotDnsId, cur.HotspotAdBlockEnabled);
                if (_mainWindow != null) await _mainWindow.RefreshHotspotFromTrayAsync();
            });
            _tray.ToggleKillSwitchRequested += () => Dispatcher.BeginInvoke(() => _ = ToggleKillSwitchAsync());
            _tray.ToggleMiniDockRequested += () => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.MiniDockEnabled = !cur.MiniDockEnabled;
                SettingsService.Instance.Save();
            });
            _tray.FlushDnsRequested += () => DnsService.FlushDnsCache();
            _tray.CheckUpdatesRequested += () => Dispatcher.BeginInvoke(() => { ShowMainWindow(); _mainWindow?.OpenSettingsAndCheckUpdate(); });
            _tray.ExitRequested += () => Dispatcher.BeginInvoke(new Action(ExitApp));

            Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
            if (s.HotspotAutoStartOnBoot)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(8000);
                    if (!_exiting && SettingsService.Instance.Current.HotspotAutoStartOnBoot)
                    {
                        var st = await HotspotService.QueryStatusAsync();
                        if (!st.IsRunning)
                        {
                            var cur = SettingsService.Instance.Current;
                            await HotspotService.StartHotspotAsync(cur.HotspotSsid, cur.HotspotPassword, cur.HotspotBand, cur.HotspotDnsId, cur.HotspotAdBlockEnabled);
                        }
                    }
                });
            }

            if (s.AutoCheckUpdates)
            {
                _ = CheckForUpdatesOnStartupAsync(s.UpdateChannel);
            }

            GlobalHotkeyService.Instance.OverlayToggleTriggered += () =>
                Dispatcher.BeginInvoke(new Action(ToggleOverlay));
            GlobalHotkeyService.Instance.KillSwitchTriggered += () =>
                Dispatcher.BeginInvoke(() => _ = ToggleKillSwitchAsync());
            GlobalHotkeyService.Instance.RegisterOverlayHotkey(s.OverlayHotkeyModifiers, s.OverlayHotkeyKey);
            GlobalHotkeyService.Instance.RegisterKillSwitchHotkey();

            _sampleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _sampleTimer.Tick += async (_, _) => await SampleTickAsync();
            _sampleTimer.Start();

            RemoteAdmin.ConfigureCallbacks(
                () => new
                {
                    machine = Environment.MachineName,
                    downloadBps = LatestSnapshot.DownloadBytesPerSec,
                    uploadBps = LatestSnapshot.UploadBytesPerSec,
                    pingMs = LatestSnapshot.PingMs,
                    jitterMs = LatestSnapshot.JitterMs,
                    lossPercent = LatestSnapshot.LossPercent,
                    varianceMs = LatestPingStats.VarianceMs,
                    replyPercent = LatestPingStats.ReplyPercent,
                    shapingProfile = SettingsService.Instance.Current.ActiveShapingProfile.ToString(),
                    bufferbloatGrade = SettingsService.Instance.Current.BufferbloatGrade,
                    killSwitchActive = SettingsService.Instance.Current.KillSwitchActive,
                    blockerOn = SettingsService.Instance.Current.GlobalBlockerEnabled,
                    limiterOn = SettingsService.Instance.Current.GlobalLimiterEnabled,
                    prioritiesOn = SettingsService.Instance.Current.GlobalPriorityEnabled,
                    slots = new
                    {
                        gaming = LatestSlots.GamingBps,
                        voip = LatestSlots.VoipBps,
                        streaming = LatestSlots.StreamingBps,
                        browser = LatestSlots.BrowserBps,
                        cloud = LatestSlots.CloudUpdatesBps,
                        p2p = LatestSlots.P2pDownloadBps
                    }
                },
                () => LatestApps.Select(a => new
                {
                    a.AppName,
                    a.ExePath,
                    a.DownloadBytesPerSec,
                    a.UploadBytesPerSec,
                    a.SessionBytes,
                    action = a.RuleAction.ToString(),
                    priority = a.Priority.ToString(),
                    a.ThrottleKbps
                }).ToList(),
                () => SettingsService.Instance.Current,
                rule =>
                {
                    var cur = SettingsService.Instance.Current;
                    cur.AppRules[rule.ExePath] = rule;
                    SettingsService.Instance.Save();
                    _ = FirewallAndQosService.ApplyRuleAsync(rule, cur, includeQos: true);
                    Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                },
                async () =>
                {
                    var st = await HotspotService.QueryStatusAsync();
                    var cur = SettingsService.Instance.Current;
                    if (st.IsRunning) return await HotspotService.StopHotspotAsync();
                    var r = await HotspotService.StartHotspotAsync(cur.HotspotSsid, cur.HotspotPassword, cur.HotspotBand, cur.HotspotDnsId, cur.HotspotAdBlockEnabled);
                    return r.Ok;
                },
                async enable => await ToggleKillSwitchAsync(enable));

            SyncRemoteAdmin();
            SyncNetTalk();
            SyncMiniDock();
            if (s.WinDivertEnabled) WinDivert.Start();
            MemoryTrimService.StartIdleMonitor(
                () => !_exiting,
                () => _mainWindow is not { IsVisible: true },
                () =>
                {
                    NetworkMonitorService.PruneTransientCaches();
                    AppIconCacheService.PruneIfOversized(_mainWindow is not { IsVisible: true } ? 0 : 48);
                });

            bool startMinimized = e.Args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
            if (!startMinimized) ShowMainWindow();
            else MemoryTrimService.ScheduleTrim(MemoryTrimService.LoadedDelayMs);
            SyncOverlay();
            _ = SampleTickAsync();
        }

        private async Task CheckForUpdatesOnStartupAsync(string channel)
        {
            try
            {
                await Task.Delay(4000).ConfigureAwait(false);
                var info = await UpdaterService.CheckAsync(channel).ConfigureAwait(false);
                if (info != null)
                {
                    UpdateStatusService.Instance.Record(UpdateCheckOutcome.Available, info.VersionString, info.Name);
                    var cur = SettingsService.Instance.Current;
                    if (cur.AutoInstallUpdates && info.HasAsset)
                    {
                        try
                        {
                            string installer = await UpdaterService.DownloadAsync(info, progress: null).ConfigureAwait(false);
                            _ = Dispatcher.BeginInvoke(() => UpdaterService.ApplyUpdate(installer, info.VersionString));
                            return;
                        }
                        catch (Exception ex)
                        {
                            SecurityAndDiagnosticsService.LogUnhandledException("AutoInstallUpdate", ex);
                        }
                    }
                    if (cur.AlertsEnabled && cur.AlertOnUpdate && StartupAndAlertService.CanEmitAlert("upd_" + info.VersionString, TimeSpan.FromHours(12), DateTime.UtcNow))
                    {
                        _ = Dispatcher.BeginInvoke(() => _tray?.ShowNotification("CryoNet Update Ready", $"CryoNet v{info.VersionString} is available in Settings."));
                    }
                }
                else
                {
                    UpdateStatusService.Instance.Record(UpdateCheckOutcome.UpToDate, UpdaterService.CurrentVersion, "Up to date");
                }
            }
            catch (UpdateRateLimitException ex)
            {
                UpdateStatusService.Instance.Record(UpdateCheckOutcome.RateLimited, UpdaterService.CurrentVersion, ex.Message);
            }
            catch (Exception ex)
            {
                UpdateStatusService.Instance.Record(UpdateCheckOutcome.Failed, UpdaterService.CurrentVersion, ex.Message);
            }
        }

        private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Resume && SettingsService.Instance.Current.HotspotAutoStartOnBoot)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(5000);
                    var cur = SettingsService.Instance.Current;
                    var st = await HotspotService.QueryStatusAsync();
                    if (!st.IsRunning && cur.HotspotAutoStartOnBoot)
                    {
                        await HotspotService.StartHotspotAsync(cur.HotspotSsid, cur.HotspotPassword, cur.HotspotBand, cur.HotspotDnsId, cur.HotspotAdBlockEnabled);
                    }
                });
            }
        }

        private bool HandleCliArgs(string[] args)
        {
            int markIdx = Array.FindIndex(args, a => string.Equals(a, "--mark-update-applied", StringComparison.OrdinalIgnoreCase));
            if (markIdx >= 0 && markIdx + 1 < args.Length)
            {
                UpdateCompletionService.MarkApplied(args[markIdx + 1].Trim());
            }

            int cmdIdx = Array.FindIndex(args, a => string.Equals(a, "--cmd", StringComparison.OrdinalIgnoreCase));
            if (cmdIdx >= 0 && cmdIdx + 1 < args.Length)
            {
                var s0 = SettingsService.Instance.Current;
                var apps = NetworkMonitorService.GetActiveApps(s0.AppRules, s0.Quotas, s0.Schedules);
                var snap = _monitor.Sample(s0.SelectedAdapterId, 0, 0, 0, true);
                string output = SpdConsoleService.ExecuteAsync(args[cmdIdx + 1], s0, apps, snap).GetAwaiter().GetResult();
                Console.WriteLine(output);
                Shutdown(0);
                return true;
            }

            int idx = Array.FindIndex(args, a => string.Equals(a, "--hotspot", StringComparison.OrdinalIgnoreCase));
            if (idx < 0 || idx + 1 >= args.Length) return false;

            string verb = args[idx + 1].Trim().ToLowerInvariant();
            var s = SettingsService.Instance.Current;
            try
            {
                if (verb == "start")
                {
                    var res = HotspotService.StartHotspotAsync(
                        s.HotspotSsid, s.HotspotPassword, s.HotspotBand, s.HotspotDnsId, s.HotspotAdBlockEnabled)
                        .GetAwaiter().GetResult();
                    Console.WriteLine(JsonSerializer.Serialize(new { ok = res.Ok, message = res.Message, ssid = s.HotspotSsid }));
                    Shutdown(res.Ok ? 0 : 1);
                    return true;
                }

                if (verb == "stop")
                {
                    bool ok = HotspotService.StopHotspotAsync().GetAwaiter().GetResult();
                    Console.WriteLine(JsonSerializer.Serialize(new { ok }));
                    Shutdown(ok ? 0 : 1);
                    return true;
                }

                if (verb == "status")
                {
                    var st = HotspotService.QueryStatusAsync().GetAwaiter().GetResult();
                    Console.WriteLine(JsonSerializer.Serialize(st));
                    Shutdown(0);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(JsonSerializer.Serialize(new { ok = false, error = ex.Message }));
                Shutdown(1);
                return true;
            }

            return false;
        }

        private async Task SampleTickAsync()
        {
            if (_exiting) return;
            if (Interlocked.Exchange(ref _sampling, 1) == 1) return;

            try
            {
                _tickCount++;
                int tick = _tickCount;
                var s = SettingsService.Instance.Current;
                bool mainVisible = _mainWindow?.IsVisible == true && _mainWindow.WindowState != WindowState.Minimized;
                bool uiActive = mainVisible || (_overlay?.IsVisible == true) || (_miniDock?.IsVisible == true) || (_flyout?.IsVisible == true);
                var desiredInterval = TimeSpan.FromSeconds(uiActive ? 1 : 3);
                if (_sampleTimer != null && _sampleTimer.Interval != desiredInterval)
                {
                    _sampleTimer.Interval = desiredInterval;
                }

                // Fire ping probe independently on background so ICMP latency/timeout never stalls NIC/app sampling.
                if (tick % 2 == 1 && Interlocked.CompareExchange(ref _pingInFlight, 1, 0) == 0)
                {
                    string target = s.PingTarget;
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            var ping = await _pingWifi.ProbePingAsync(target).ConfigureAwait(false);
                            _pingMs = ping.PingMs;
                            _jitterMs = ping.JitterMs;
                            _lossPct = ping.LossPercent;
                            _pingOk = ping.Reachable;
                            LatestPingStats = _pingWifi.GetStatsSnapshot();
                        }
                        finally
                        {
                            Volatile.Write(ref _pingInFlight, 0);
                        }
                    });
                }

                if (tick % 2 == 0)
                {
                    if (_pingOk && _pingMs > 0) StatsService.RecordPingSample(DateTime.UtcNow, _pingMs);
                    if (uiActive || s.WebhookNotifyIspRestored || s.MicroDvrEnabled)
                    {
                        int wMs = _pingMs;
                        bool wOk = _pingOk;
                        _ = Task.Run(async () =>
                        {
                            string? gwIp = GatewayWatchdogService.GetDefaultGatewayIp();
                            if (!string.IsNullOrWhiteSpace(gwIp))
                            {
                                var gw = await GatewayWatchdogService.ProbeGatewayAsync(gwIp);
                                _lastGatewayPingMs = gw.PingMs;
                                _lastGatewayOk = gw.Ok;
                                var wdState = GatewayWatchdog.EvaluateDualProbe(gw.PingMs, gw.Ok, wMs, wOk, DateTime.UtcNow);
                                if (_prevWatchdogState == WatchdogState.IspUpstreamIssue && wdState == WatchdogState.Healthy && s.WebhookNotifyIspRestored)
                                {
                                    _ = WebhookAlertService.SendAlertAsync(s, "wh_isp_restored", "ISP Restored", "WAN connectivity recovered", $"Router {gw.PingMs} ms · WAN {wMs} ms");
                                }
                                _prevWatchdogState = wdState;
                            }
                        });
                    }
                }

                bool needDetailedApps = uiActive || StatsService.IsLoggingEnabled || s.Quotas.Count > 0 || s.BlockerAskMode || s.ForegroundBoostEnabled || s.WinDivertEnabled;
                bool refreshWifiAndAdapters = uiActive ? (tick == 1 || tick % 5 == 1) : (tick == 1 || tick % 15 == 1);
                var rulesSnapshot = new Dictionary<string, AppNetworkRule>(s.AppRules, StringComparer.OrdinalIgnoreCase);

                await Task.Run(() =>
                {
                    if (refreshWifiAndAdapters)
                    {
                        LatestAdapters = NetworkMonitorService.GetAdapters();
                        LatestWifi = PingAndWifiService.ReadWifiStatus();
                        _pingWifi.RecordWifiSample(LatestWifi);
                    }

                    LatestSnapshot = _monitor.Sample(s.SelectedAdapterId, _pingMs, _jitterMs, _lossPct, _pingOk);
                    CfosPlusEngine.RecordPingWindowSample(_pingOk, _jitterMs);
                    if ((!_pingOk || _pingMs > 100 || _lossPct >= 5) && (DateTime.UtcNow - _lastLagSpikeRecordedUtc).TotalSeconds >= 5)
                    {
                        _lastLagSpikeRecordedUtc = DateTime.UtcNow;
                        string spikeMsg = !_pingOk
                            ? $"[{DateTime.Now:HH:mm:ss}] Timeout ({_lossPct}% loss)"
                            : $"[{DateTime.Now:HH:mm:ss}] {_pingMs} ms (Jitter {_jitterMs} ms)";
                        lock (_recentLagSpikes)
                        {
                            _recentLagSpikes.Insert(0, spikeMsg);
                            if (_recentLagSpikes.Count > 10) _recentLagSpikes.RemoveRange(10, _recentLagSpikes.Count - 10);
                        }
                    }

                    if (!needDetailedApps) return;

                    var apps = NetworkMonitorService.GetActiveApps(rulesSnapshot, s.Quotas, s.Schedules);
                    LatestApps = apps;
                    if (WinDivert.IsRunning)
                    {
                        WinDivert.UpdatePortLimits(WinDivertShaperService.BuildAppPortLimits(s, apps));
                    }
                    CfosPlusEngine.RecordAppBandwidthSamples(apps);
                    LagMicroDvr.EvaluateAndRecord(s.MicroDvrEnabled, s.MicroDvrThresholdMs, _lastGatewayPingMs, _lastGatewayOk, _pingMs, _pingOk, LatestWifi.SignalPercent, apps);
                    LatestSlots = TrafficAnalysisSlotService.ComputeSnapshot(apps);
                    StatsService.IngestSample(apps, DateTime.UtcNow, 1.0);

                    var topHog = apps.OrderByDescending(a => a.TotalBytesPerSec).FirstOrDefault();
                    GameAnalyzer.RecordSample(
                        _pingMs,
                        _jitterMs,
                        LatestSnapshot.DownloadBytesPerSec,
                        LatestSnapshot.UploadBytesPerSec,
                        topHog != null && topHog.TotalBytesPerSec > 50_000 ? topHog.AppName : "");

                    if (s.NetTalkEnabled)
                    {
                        NetTalk.BroadcastStatus(LatestSnapshot.DownloadBytesPerSec, LatestSnapshot.UploadBytesPerSec, _pingMs, s.FavorPingMode);
                    }

                    KeyboardLed.Update(
                        s.KeyboardLedMode,
                        _pingMs,
                        LatestSnapshot.DownloadBytesPerSec + LatestSnapshot.UploadBytesPerSec,
                        apps.Sum(a => a.TotalSockets),
                        LatestPingStats.VarianceMs);
                }).ConfigureAwait(true);

                if (_exiting) return;

                if (needDetailedApps)
                {
                    if (s.ForegroundBoostEnabled && s.GlobalPriorityEnabled && tick % 3 == 1)
                    {
                        int fgPid = NetworkMonitorService.GetForegroundPid();
                        var fgApp = LatestApps.FirstOrDefault(a => a.ProcessId == fgPid && a.DownloadBytesPerSec < 5_000_000);
                        string targetExe = fgApp?.ExePath ?? "";
                        if (!string.Equals(targetExe, _lastBoostedFgExe, StringComparison.OrdinalIgnoreCase))
                        {
                            string prevExe = _lastBoostedFgExe;
                            _lastBoostedFgExe = targetExe;
                            if (!string.IsNullOrEmpty(prevExe) && !s.AppRules.ContainsKey(prevExe))
                            {
                                _ = FirewallAndQosService.ClearTemporaryQosAsync(prevExe);
                            }
                            if (!string.IsNullOrEmpty(targetExe) && !s.AppRules.ContainsKey(targetExe))
                            {
                                var tempRule = new AppNetworkRule
                                {
                                    ExePath = targetExe,
                                    AppName = fgApp!.AppName,
                                    Priority = NetPriorityLevel.High
                                };
                                _ = FirewallAndQosService.ApplyRuleAsync(tempRule, s, includeQos: true);
                            }
                        }
                    }

                    if (tick % 3 == 1 && s.AutomationBundles.Count > 0)
                    {
                        var bundleEval = AutomationBundles.EvaluateActiveBundles(s, LatestApps);
                        foreach (var appBoost in bundleEval.BoostApps)
                        {
                            var rBoost = new AppNetworkRule { ExePath = appBoost.ExePath, AppName = appBoost.AppName, Priority = NetPriorityLevel.Highest };
                            _ = FirewallAndQosService.ApplyRuleAsync(rBoost, s, includeQos: true);
                        }
                        foreach (var (appCap, capKbps) in bundleEval.CapApps)
                        {
                            var rCap = new AppNetworkRule { ExePath = appCap.ExePath, AppName = appCap.AppName, Priority = NetPriorityLevel.Low, UploadThrottleKbps = capKbps };
                            _ = FirewallAndQosService.ApplyRuleAsync(rCap, s, includeQos: true);
                        }
                        foreach (string restoreExe in bundleEval.RestoreExes)
                        {
                            if (!s.AppRules.ContainsKey(restoreExe)) _ = FirewallAndQosService.ClearTemporaryQosAsync(restoreExe);
                        }
                    }

                    if (s.AutoGamingProfileEnabled && tick % 3 == 1)
                    {
                        int fgPid = NetworkMonitorService.GetForegroundPid();
                        bool isGame = TrafficAnalysisSlotService.IsLikelyGameProcess(fgPid, LatestApps);
                        var fgGame = isGame ? LatestApps.FirstOrDefault(a => a.ProcessId == fgPid) : null;
                        if (isGame && fgGame != null)
                        {
                            _lastGameSeenUtc = DateTime.UtcNow;
                            var bgApp = LatestApps.FirstOrDefault(a => a.ProcessId != fgPid && a.TotalBytesPerSec > 20_000)?.AppName ?? "";
                            GameScorecards.BeginOrTickSession(fgGame.AppName, fgGame.ExePath, _pingMs, _pingOk, bgApp);
                            if (!_autoGameActive && s.ActiveShapingProfile != ShapingProfile.Gaming)
                            {
                                _autoGamePrevProfile = s.ActiveShapingProfile;
                                _autoGameActive = true;
                                _ = ShapingProfileService.ApplyProfileAndSyncAsync(s, ShapingProfile.Gaming);
                                if (s.SuppressBgUpdatesInGame) _ = GameSessionScorecardService.SuppressBackgroundUpdatersAsync(true);
                                _ = Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                            }
                        }
                        else if (_autoGameActive && (DateTime.UtcNow - _lastGameSeenUtc).TotalSeconds >= 15)
                        {
                            _autoGameActive = false;
                            var revert = _autoGamePrevProfile;
                            GameScorecards.CompleteSessionIfValid(DateTime.UtcNow);
                            _ = ShapingProfileService.ApplyProfileAndSyncAsync(s, revert);
                            if (s.SuppressBgUpdatesInGame) _ = GameSessionScorecardService.SuppressBackgroundUpdatersAsync(false);
                            _ = Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                        }
                    }

                    if (s.VpnKillSwitchEnabled && tick % 3 == 2)
                    {
                        var vpn = KillSwitchAndAuditService.DetectVpnState(LatestAdapters);
                        bool? transition = KillSwitchAndAuditService.EvaluateVpnDropTransition(s.VpnKillSwitchEnabled, _prevVpnUp, vpn.VpnUp);
                        if (vpn.VpnPresent) _prevVpnUp = vpn.VpnUp;
                        if (transition == true && !_vpnKillEngaged)
                        {
                            _vpnKillEngaged = true;
                            _ = ToggleKillSwitchAsync(true);
                            if (s.AlertsEnabled) _tray?.ShowNotification("VPN Kill-Switch Triggered", $"VPN tunnel '{vpn.VpnName}' disconnected — internet frozen.", isWarning: true);
                        }
                        else if (transition == false && _vpnKillEngaged)
                        {
                            _vpnKillEngaged = false;
                            _ = ToggleKillSwitchAsync(false);
                            if (s.AlertsEnabled) _tray?.ShowNotification("VPN Restored", $"VPN tunnel '{vpn.VpnName}' online — internet unfrozen.");
                        }
                    }

                    if (tick % 4 == 0)
                    {
                        SecurityRadar.ScanRiskySockets(s, LatestApps, DateTime.UtcNow);
                    }

                    if (FocusMode.CheckExpired(s, DateTime.UtcNow))
                    {
                        _ = ShapingProfileService.ApplyProfileAndSyncAsync(s, FocusMode.PreviousProfile);
                        if (s.AlertsEnabled) _tray?.ShowNotification("Focus Reserve Ended", $"Restored {FocusMode.PreviousProfile} profile.");
                        _ = Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                    }

                    if (RuleSnooze.CheckExpired(s, DateTime.UtcNow))
                    {
                        SettingsService.Instance.Save();
                        _ = FirewallAndQosService.SyncAllRulesAsync(s);
                        if (s.AlertsEnabled) _tray?.ShowNotification("Rule Snooze Ended", "Blocks, caps, and schedules resumed.");
                        _ = Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                    }

                    if (tick % 3 == 2 && s.BurstGuardEnabled)
                    {
                        int fgPidBurst = NetworkMonitorService.GetForegroundPid();
                        var bgEval = RuleSnooze.EvaluateBurstGuard(s, LatestApps, fgPidBurst, _autoGameActive);
                        foreach (var hog in bgEval.HogsToCap)
                        {
                            var capRule = new AppNetworkRule
                            {
                                ExePath = hog.ExePath,
                                AppName = hog.AppName,
                                ThrottleKbps = 250,
                                UploadThrottleKbps = 128,
                                Priority = NetPriorityLevel.Low
                            };
                            _ = FirewallAndQosService.ApplyRuleAsync(capRule, s, includeQos: true);
                        }
                        foreach (var exe in bgEval.ExesToRestore)
                        {
                            _ = FirewallAndQosService.ClearTemporaryQosAsync(exe);
                        }
                    }

                    if (tick % 2 == 1 && s.AdaptiveBufferbloatEnabled && !RuleSnooze.IsActive)
                    {
                        var bb = CfosPlusEngine.EvaluateBufferbloat(
                            s,
                            LatestPingStats.MinMs,
                            _pingMs,
                            LatestSnapshot.DownloadBytesPerSec,
                            LatestSnapshot.UploadBytesPerSec,
                            DateTime.UtcNow);
                        if (bb.Changed)
                        {
                            int targetCap = bb.CeilingKbps > 0 ? bb.CeilingKbps : s.GlobalDownloadLimitKbps;
                            _ = FirewallAndQosService.ApplyGlobalLimitAsync(targetCap, bb.CeilingKbps > 0 || s.GlobalLimiterEnabled);
                        }
                    }

                    SmartLagShield.UpdatePingSample(_pingMs, _pingOk);
                    if (tick % 2 == 1 && (s.SmartLagShieldEnabled || SmartLagShield.ActiveThrottledExes.Count > 0))
                    {
                        int fgPidLag = NetworkMonitorService.GetForegroundPid();
                        var lagEval = SmartLagShield.EvaluateHogs(s, LatestApps, fgPidLag, _pingMs, _jitterMs, _autoGameActive, DateTime.UtcNow);
                        foreach (var hog in lagEval.HogsToThrottle)
                        {
                            var capRule = new AppNetworkRule
                            {
                                ExePath = hog.ExePath,
                                AppName = hog.AppName,
                                Priority = NetPriorityLevel.Lowest,
                                UploadThrottleKbps = Math.Max(32, s.SmartLagShieldCapKbps)
                            };
                            _ = FirewallAndQosService.ApplyRuleAsync(capRule, s, includeQos: true);
                        }
                        foreach (string restoreExe in lagEval.ExesToRestore)
                        {
                            if (!s.AppRules.ContainsKey(restoreExe))
                            {
                                _ = FirewallAndQosService.ClearTemporaryQosAsync(restoreExe);
                            }
                        }
                    }

                    if (s.WinDivertEnabled && tick % 2 == 0)
                    {
                        var portCaps = new Dictionary<int, int>();
                        var lagSet = SmartLagShield.ActiveThrottledExes.ToHashSet(StringComparer.OrdinalIgnoreCase);
                        foreach (var app in LatestApps)
                        {
                            int capKbps = 0;
                            if (s.AppRules.TryGetValue(app.ExePath, out var r) && r.Enabled && r.ThrottleKbps > 0)
                            {
                                capKbps = r.ThrottleKbps;
                            }
                            else if (lagSet.Contains(app.ExePath))
                            {
                                capKbps = Math.Max(32, s.SmartLagShieldCapKbps);
                            }
                            if (capKbps > 0)
                            {
                                foreach (var c in app.Connections)
                                {
                                    if (c.LocalPort > 0) portCaps[c.LocalPort] = capKbps;
                                }
                            }
                        }
                        WinDivert.UpdatePortLimits(portCaps);
                        if (!WinDivert.IsRunning && WinDivertShaperService.IsDriverAvailable) WinDivert.Start();
                    }

                    if (tick % 30 == 4 && s.AppRules.Count > 0)
                    {
                        foreach (var r in s.AppRules.Values.Where(x => x.EnforceHashGuard && x.Action == NetRuleAction.Allow && !string.IsNullOrEmpty(x.Sha256Hash)))
                        {
                            var guard = SecurityAndDiagnosticsService.EvaluateHashGuard(r);
                            if (guard.Tampered && StartupAndAlertService.CanEmitAlert("tamper_" + r.ExePath, TimeSpan.FromMinutes(15), DateTime.UtcNow))
                            {
                                r.Action = NetRuleAction.Block;
                                SettingsService.Instance.Save(notify: false);
                                _ = FirewallAndQosService.ApplyRuleAsync(r, s, includeQos: false);
                                SecurityRadar.RecordEvent("tamper_" + r.ExePath, TimeSpan.FromMinutes(15), RadarSeverity.Critical, "Tamper Guard", $"{r.AppName} binary changed", $"SHA-256 mismatch detected at {r.ExePath}", r.ExePath);
                                _ = WebhookAlertService.SendAlertAsync(s, "wh_tamper_" + r.ExePath, "Tamper Alert", $"{r.AppName} binary changed", $"SHA-256 mismatch at {r.ExePath}");
                                if (s.AlertsEnabled) _tray?.ShowNotification("CryoNet Hash Guard Alert", $"{r.AppName} executable changed on disk — outbound blocked.", isWarning: true);
                                _ = Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                            }
                        }
                    }

                    if (tick % 30 == 2)
                    {
                        var nm = CfosPlusEngine.EvaluateNightlyMaxDl(s, DateTime.Now);
                        if (nm.Changed)
                        {
                            _ = ShapingProfileService.ApplyProfileAndSyncAsync(s, nm.TargetProfile);
                            if (s.AlertsEnabled) _tray?.ShowNotification("CryoNet Nightly Off-Peak", $"Switched shaping profile to {nm.TargetProfile}.");
                            _ = Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                        }
                    }

                    if (s.LanIntruderAlertEnabled && s.KnownLanMacs.Count > 0 && tick % 30 == 12)
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                var scanned = await HotspotService.ScanLanDevicesAsync(s.SelectedAdapterId);
                                foreach (var d in LanGuardAndDnsTailService.FindUnknownMacs(s.KnownLanMacs, scanned))
                                {
                                    if (SecurityRadar.RecordEvent("lan_mac_" + d.MacAddress, TimeSpan.FromMinutes(30), RadarSeverity.Warning, "Unknown LAN MAC", $"{d.IpAddress} ({d.Vendor})", $"Untrusted MAC {d.MacAddress} joined LAN"))
                                    {
                                        if (s.WebhookNotifyLanIntruder)
                                        {
                                            _ = WebhookAlertService.SendAlertAsync(s, "wh_lan_" + d.MacAddress, "Unknown LAN MAC", $"{d.IpAddress} ({d.Vendor})", $"Untrusted MAC {d.MacAddress} detected on local network");
                                        }
                                        if (s.AlertsEnabled)
                                        {
                                            _tray?.ShowNotification("CryoNet LAN Intruder Alert", $"Unknown MAC {d.MacAddress} ({d.IpAddress}) joined your LAN.", isWarning: true);
                                        }
                                    }
                                }
                            }
                            catch { }
                        });
                    }

                    if (s.IspMonthlyCapGb > 0 && tick % 30 == 7)
                    {
                        long usedBytes = StatsService.ComputeBillingCycleUsageBytes(s.IspBillingDay, DateTime.Now);
                        double capBytes = s.IspMonthlyCapGb * 1024.0 * 1024.0 * 1024.0;
                        double pct = (usedBytes / Math.Max(1.0, capBytes)) * 100.0;
                        if (pct >= 90 && s.IspCapAutoThrottleEnabled && s.ActiveShapingProfile != ShapingProfile.Balanced &&
                            StartupAndAlertService.CanEmitAlert("ispcap90_" + DateTime.Now.ToString("yyyy-MM"), TimeSpan.FromHours(24), DateTime.UtcNow))
                        {
                            _ = ShapingProfileService.ApplyProfileAndSyncAsync(s, ShapingProfile.Balanced);
                            _tray?.ShowNotification("ISP Cap 90% Auto-Throttle", "Switched shaping profile to Balanced to conserve monthly data.", isWarning: true);
                            _ = Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                        }
                        else if (pct >= 80 && StartupAndAlertService.CanEmitAlert("ispcap_" + DateTime.Now.ToString("yyyy-MM"), TimeSpan.FromHours(12), DateTime.UtcNow))
                        {
                            _tray?.ShowNotification("ISP Monthly Cap Warning", $"Reached {pct:0}% of {s.IspMonthlyCapGb:0.#} GB monthly billing cap.", isWarning: true);
                        }
                    }

                    if (s.AutoDnsRefreshEnabled && tick % 60 == 5)
                    {
                        var hosts = LatestApps.SelectMany(a => a.Connections).Select(c => c.RemoteHost);
                        _ = TcpTuningAndAdapterService.RefreshActiveDomainsAsync(hosts);
                    }

                    var nowUtc = DateTime.UtcNow;
                    if (s.AlertsEnabled && s.AlertOnQuota)
                    {
                        foreach (var q in s.Quotas.Where(x => x.Enabled && !x.Triggered && x.LimitMb > 0))
                        {
                            double pct = (q.UsedBytes / (q.LimitMb * 1024.0 * 1024.0)) * 100.0;
                            if (pct >= 80 && pct < 100 && StartupAndAlertService.CanEmitAlert("q80_" + q.Id, TimeSpan.FromHours(6), nowUtc))
                            {
                                _tray?.ShowNotification("CryoNet Data Budget Warning", $"{q.TargetAppName} reached {pct:0}% of {q.LimitMb:0.#} MB budget.", isWarning: true);
                            }
                        }
                    }

                    var hitQuotas = StatsService.EvaluateQuotas(s, LatestApps, nowUtc);
                    foreach (var q in hitQuotas)
                    {
                        if (s.AlertsEnabled && s.AlertOnQuota && StartupAndAlertService.CanEmitAlert("q100_" + q.Id, TimeSpan.FromMinutes(15), nowUtc))
                        {
                            _tray?.ShowNotification("CryoNet Budget Limit Reached", $"{q.TargetAppName} hit limit ({q.ActionOnReach}).", isWarning: true);
                        }
                        if (q.ActionOnReach == QuotaAction.Notify || string.IsNullOrEmpty(q.TargetExePath)) continue;
                        if (!s.AppRules.TryGetValue(q.TargetExePath, out var r))
                        {
                            r = new AppNetworkRule { ExePath = q.TargetExePath, AppName = q.TargetAppName };
                            s.AppRules[q.TargetExePath] = r;
                        }
                        if (q.ActionOnReach == QuotaAction.Block) r.Action = NetRuleAction.Block;
                        else if (q.ActionOnReach == QuotaAction.Limit) r.ThrottleKbps = Math.Max(16, q.ThrottleKbpsOnReach);
                        SettingsService.Instance.Save();
                        _ = FirewallAndQosService.ApplyRuleAsync(r, s, includeQos: true);
                    }

                    if (s.AlertsEnabled && s.AlertOnOutage && LatestPingStats.CurrentOutageStreak >= 3 &&
                        StartupAndAlertService.CanEmitAlert("ping_outage", TimeSpan.FromMinutes(3), nowUtc))
                    {
                        _ = WebhookAlertService.SendAlertAsync(s, "wh_outage", "ISP Outage", $"Ping timeout to {s.PingTarget}", $"{LatestPingStats.CurrentOutageStreak} consecutive ICMP timeouts.");
                        _tray?.ShowNotification("CryoNet Ping Outage", $"{LatestPingStats.CurrentOutageStreak} consecutive ping timeouts to {s.PingTarget}.", isWarning: true);
                    }

                    if (s.AlertsEnabled && s.AlertOnHotspotJoin && tick % 10 == 2)
                    {
                        _ = Task.Run(() =>
                        {
                            var clients = HotspotService.GetConnectedClients(s.HotspotClients);
                            if (!_hotspotMacsSeeded)
                            {
                                foreach (var c in clients) _knownHotspotMacs.Add(c.MacAddress);
                                _hotspotMacsSeeded = true;
                                return;
                            }
                            foreach (var c in clients)
                            {
                                if (_knownHotspotMacs.Add(c.MacAddress) && StartupAndAlertService.CanEmitAlert("hs_" + c.MacAddress, TimeSpan.FromMinutes(2), DateTime.UtcNow))
                                {
                                    Dispatcher.BeginInvoke(() => _tray?.ShowNotification("Hotspot Device Connected", $"{c.Vendor} ({c.IpAddress}) joined your hotspot."));
                                }
                            }
                        });
                    }

                    if (tick % 10 == 3 && s.NetworkProfiles.Count > 0)
                    {
                        var ov = TcpTuningAndAdapterService.GetAdapterOverview(s.SelectedAdapterId);
                        string? ssid = LatestWifi.IsConnected ? LatestWifi.Ssid : null;
                        string keyNow = $"{ssid}|{ov.GatewayAddress}|{s.SelectedAdapterId}";
                        if (!string.Equals(keyNow, _lastMatchedNetKey, StringComparison.OrdinalIgnoreCase))
                        {
                            _lastMatchedNetKey = keyNow;
                            var matched = NetworkProfileMatcherService.FindMatchingProfile(s.NetworkProfiles, ssid, ov.GatewayAddress, s.SelectedAdapterId);
                            if (matched != null)
                            {
                                _ = Task.Run(async () =>
                                {
                                    string msg = await NetworkProfileMatcherService.ApplyMatchedProfileAsync(s, matched, ov.Name).ConfigureAwait(false);
                                    _ = Dispatcher.BeginInvoke(() =>
                                    {
                                        RulesUpdatedExternally?.Invoke();
                                        if (s.AlertsEnabled) _tray?.ShowNotification("Network Profile Active", msg);
                                    });
                                });
                            }
                        }
                    }

                    if (s.GlobalLimiterEnabled && s.GlobalBlockerEnabled && s.AppRules.Count > 0)
                    {
                        foreach (var app in LatestApps)
                        {
                            if (s.AppRules.TryGetValue(app.ExePath, out var r) && r.Enabled && r.Action == NetRuleAction.Allow && r.ThrottleKbps > 0)
                            {
                                double capBytesSec = r.ThrottleKbps * 1024.0 * 1.15;
                                if (app.DownloadBytesPerSec > capBytesSec)
                                {
                                    int hits = _dlBreachCounts.TryGetValue(app.ExePath, out int c) ? c + 1 : 1;
                                    _dlBreachCounts[app.ExePath] = hits;
                                    if (hits >= 4)
                                    {
                                        _dlBreachCounts[app.ExePath] = 0;
                                        r.Action = NetRuleAction.Block;
                                        SettingsService.Instance.Save(notify: false);
                                        _ = FirewallAndQosService.ApplyRuleAsync(r, s, includeQos: false);
                                        StatsService.RecordLog(new ConnectionLogEntry
                                        {
                                            EventType = ConnectionLogEventType.Blocked,
                                            AppName = r.AppName,
                                            ExePath = r.ExePath,
                                            Details = $"DL Cap watch ({r.ThrottleKbps} KB/s sustained overshoot)"
                                        });
                                        if (s.AlertsEnabled) _tray?.ShowNotification("Download Cap Triggered", $"{r.AppName} exceeded {r.ThrottleKbps} KB/s DL cap and was blocked.", isWarning: true);
                                        _ = Dispatcher.BeginInvoke(() => RulesUpdatedExternally?.Invoke());
                                    }
                                }
                                else
                                {
                                    _dlBreachCounts[app.ExePath] = 0;
                                }
                            }
                        }
                    }

                    if (tick % 10 == 1 && s.Schedules.Count > 0)
                    {
                        var schedChanges = RuleSchedulerService.EvaluateSchedules(s, DateTime.Now);
                        if (schedChanges.Count > 0)
                        {
                            SettingsService.Instance.Save();
                            foreach (var r in schedChanges) _ = FirewallAndQosService.ApplyRuleAsync(r, s, includeQos: true);
                        }
                    }

                    if (!_promptOpen && (s.BlockerAskMode || s.FirstSeenGuardEnabled))
                    {
                        var candidate = s.BlockerAskMode
                            ? BlockerPrompt.FindNextUnruledOutbound(s, LatestApps, DateTime.UtcNow)
                            : null;
                        candidate ??= BlockerPrompt.FindFirstSeenOutbound(s, LatestApps, DateTime.UtcNow);
                        if (candidate != null)
                        {
                            SecurityRadar.RecordEvent("seen_" + candidate.ExePath, TimeSpan.FromMinutes(10), RadarSeverity.Info, "First-Seen App", $"{candidate.AppName} outbound", $"First external connection to {candidate.RemoteAddr}:{candidate.RemotePort}", candidate.ExePath, $"{candidate.RemoteAddr}:{candidate.RemotePort}");
                            _promptOpen = true;
                            _ = Dispatcher.BeginInvoke(() => ShowBlockerPrompt(candidate));
                        }
                    }
                }

                var diagTip = CfosPlusEngineService.DiagnoseLatencyAndGrade(
                    LatestPingStats.MinMs,
                    LatestSnapshot.PingMs,
                    LatestSnapshot.JitterMs,
                    LatestSnapshot.LossPercent,
                    GatewayWatchdog.CurrentState,
                    GatewayWatchdog.LastGatewayMs,
                    LatestApps);
                var tipExtras = new List<string> { $"[{diagTip.Grade}]" };
                if (FocusMode.IsActive) tipExtras.Add($"Focus {FocusMode.GetRemainingLabel()}");
                if (RuleSnooze.IsActive) tipExtras.Add($"Snooze {RuleSnooze.GetRemainingLabel()}");
                if (WinDivert.IsRunning) tipExtras.Add("FL");
                string tip = $"CryoNet {string.Join(" · ", tipExtras)} | ↓ {NetworkMonitorService.FormatSpeed(LatestSnapshot.DownloadBytesPerSec, s.RateUnitMode)} ↑ {NetworkMonitorService.FormatSpeed(LatestSnapshot.UploadBytesPerSec, s.RateUnitMode)}";
                if (tip.Length > 127) tip = tip[..127];
                _tray?.UpdateLiveStatus(
                    LatestSnapshot.DownloadBytesPerSec,
                    LatestSnapshot.UploadBytesPerSec,
                    tip,
                    s.DynamicTrayIcon,
                    s.TrayBadgeMode,
                    LatestSnapshot.PingMs);
                if (uiActive)
                {
                    TelemetryUpdated?.Invoke(LatestSnapshot, LatestWifi);
                }
                if (_flyout != null && _flyout.IsVisible)
                {
                    _flyout.UpdateTelemetry(LatestSnapshot, LatestApps, s, FocusMode);
                }
            }
            finally
            {
                Volatile.Write(ref _sampling, 0);
            }
        }

        private void ShowBlockerPrompt(ConnectionDetailItem conn)
        {
            try
            {
                var win = new BlockerPromptWindow(conn);
                win.ShowDialog();
                var s = SettingsService.Instance.Current;
                if (win.Decision is BlockerPromptDecision.Allow or BlockerPromptDecision.Deny)
                {
                    var rule = new AppNetworkRule
                    {
                        ExePath = conn.ExePath,
                        AppName = conn.AppName,
                        Action = win.Decision == BlockerPromptDecision.Deny ? NetRuleAction.Block : NetRuleAction.Allow,
                        Zone = win.SelectedZone,
                        IsTemporary = win.IsTemporary,
                        ExpiresUtc = win.IsTemporary ? DateTime.UtcNow.AddMinutes(15) : null
                    };
                    s.AppRules[conn.ExePath] = rule;
                    s.KnownSeenExes.Add(conn.ExePath);
                    SettingsService.Instance.Save();
                    _ = FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: false);
                    StatsService.RecordLog(new ConnectionLogEntry
                    {
                        EventType = win.Decision == BlockerPromptDecision.Deny ? ConnectionLogEventType.Blocked : ConnectionLogEventType.Allowed,
                        AppName = conn.AppName,
                        ExePath = conn.ExePath,
                        Protocol = conn.Protocol,
                        RemoteEndpoint = $"{conn.RemoteAddr}:{conn.RemotePort}",
                        Zone = win.SelectedZone,
                        Details = win.IsTemporary ? "Ask decision (15 min)" : "Ask decision (Permanent)"
                    });
                    RulesUpdatedExternally?.Invoke();
                }
                else
                {
                    BlockerPrompt.SnoozeExe(conn.ExePath, TimeSpan.FromMinutes(10));
                }
            }
            catch { }
            finally
            {
                _promptOpen = false;
            }
        }

        public void SyncRemoteAdmin()
        {
            var s = SettingsService.Instance.Current;
            if (s.RemoteAdminEnabled)
            {
                if (!RemoteAdmin.IsRunning) RemoteAdmin.Start(s.RemoteAdminPort, s.RemoteAdminToken);
            }
            else if (RemoteAdmin.IsRunning)
            {
                RemoteAdmin.Stop();
            }
        }

        public void SyncNetTalk()
        {
            var s = SettingsService.Instance.Current;
            if (s.NetTalkEnabled)
            {
                NetTalk.Start(s.NetTalkPort);
            }
            else if (NetTalk.IsRunning)
            {
                NetTalk.Stop();
            }
        }

        private void ApplySettings()
        {
            var s = SettingsService.Instance.Current;
            ThemeService.Apply(s.Theme, s.AccentPreset, s.BorderColorPreset);
            LocalizationService.Instance.Apply(s.Language);
            GlobalHotkeyService.Instance.RegisterOverlayHotkey(s.OverlayHotkeyModifiers, s.OverlayHotkeyKey);
            SyncOverlay();
            SyncMiniDock();
            SyncRemoteAdmin();
            SyncNetTalk();
            if (s.WinDivertEnabled) WinDivert.Start();
            else WinDivert.Stop();
        }

        public async Task<bool> ToggleKillSwitchAsync(bool? forceState = null)
        {
            var s = SettingsService.Instance.Current;
            bool next = forceState ?? !s.KillSwitchActive;
            bool ok = await KillSwitchAndAuditService.ApplyKillSwitchAsync(next);
            if (ok || !FirewallAndQosService.IsElevated())
            {
                s.KillSwitchActive = ok ? next : false;
                SettingsService.Instance.Save(notify: false);
                RulesUpdatedExternally?.Invoke();
                if (s.AlertsEnabled) _tray?.ShowNotification("CryoNet Emergency Freeze", s.KillSwitchActive ? "Non-LAN internet traffic frozen." : "Internet access restored.", isWarning: s.KillSwitchActive);
            }
            return ok;
        }

        public void SyncMiniDock()
        {
            var s = SettingsService.Instance.Current;
            if (s.MiniDockEnabled)
            {
                if (_miniDock == null)
                {
                    _miniDock = new MiniDockWindow();
                    _miniDock.Closed += (_, _) => _miniDock = null;
                }
                _miniDock.SnapToEdge();
                if (!_miniDock.IsVisible) _miniDock.Show();
            }
            else
            {
                _miniDock?.Close();
                _miniDock = null;
            }
        }

        public void ShowTrayNotification(string title, string message, bool isWarning = false)
        {
            if (!SettingsService.Instance.Current.TrayAlertsEnabled) return;
            Dispatcher.BeginInvoke(() => _tray?.ShowNotification(title, message, isWarning));
        }

        public void ShowMainWindow()
        {
            if (_exiting) return;
            if (_mainWindow == null)
            {
                _mainWindow = new MainWindow();
                _mainWindow.Closed += (_, _) => _mainWindow = null;
            }

            if (!_mainWindow.IsVisible)
            {
                _mainWindow.PositionAboveTray();
                _mainWindow.Show();
                _mainWindow.PlayRevealAnimation();
            }

            _mainWindow.Activate();
        }

        public IReadOnlyList<WifiTelemetrySample> GetWifiHistory() => _pingWifi.GetWifiHistory();

        public void NotifyRulesUpdated() => RulesUpdatedExternally?.Invoke();

        public async Task ToggleFocusReserveAsync(int minutes = 30)
        {
            var s = SettingsService.Instance.Current;
            if (FocusMode.IsActive)
            {
                var prev = FocusMode.PreviousProfile;
                FocusMode.Deactivate(s);
                await ShapingProfileService.ApplyProfileAndSyncAsync(s, prev);
            }
            else
            {
                int fgPid = NetworkMonitorService.GetForegroundPid();
                var fg = LatestApps.FirstOrDefault(a => a.ProcessId == fgPid);
                FocusMode.Activate(s, minutes, fg?.AppName ?? "Foreground App", fg?.ExePath ?? "");
                await ShapingProfileService.ApplyProfileAndSyncAsync(s, ShapingProfile.Gaming);
                if (fg != null && !string.IsNullOrWhiteSpace(fg.ExePath) && !s.AppRules.ContainsKey(fg.ExePath))
                {
                    var boost = new AppNetworkRule { ExePath = fg.ExePath, AppName = fg.AppName, Priority = NetPriorityLevel.Highest };
                    await FirewallAndQosService.ApplyRuleAsync(boost, s, includeQos: true);
                }
            }
            RulesUpdatedExternally?.Invoke();
        }

        public void ToggleTrayFlyout()
        {
            if (_flyout == null)
            {
                _flyout = new TrayFlyoutWindow();
                _flyout.Closed += (_, _) => _flyout = null;
            }
            if (_flyout.IsVisible)
            {
                _flyout.Hide();
                return;
            }
            _flyout.UpdateTelemetry(LatestSnapshot, LatestApps, SettingsService.Instance.Current, FocusMode);
            _flyout.ShowAboveTray();
        }

        public void ToggleOverlay()
        {
            var s = SettingsService.Instance.Current;
            s.OverlayEnabled = !s.OverlayEnabled;
            SettingsService.Instance.Save();
        }

        public void SyncOverlay()
        {
            var s = SettingsService.Instance.Current;
            if (s.OverlayEnabled)
            {
                if (_overlay == null)
                {
                    _overlay = new NetOverlayWindow();
                    _overlay.Closed += (_, _) => _overlay = null;
                }
                _overlay.ApplySettings();
                if (!_overlay.IsVisible) _overlay.Show();
            }
            else
            {
                _overlay?.Close();
                _overlay = null;
            }
        }

        public void ExitApp()
        {
            _exiting = true;
            _sampleTimer?.Stop();
            MemoryTrimService.Cancel(shuttingDown: true);
            try { Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged; } catch { }
            StatsService.FlushStatsIfDue(force: true);
            if (HotspotService.IsSessionActive)
            {
                try { HotspotService.StopHotspotAsync().Wait(2500); } catch { }
            }
            try { _tray?.Dispose(); _tray = null; } catch { }
            RemoteAdmin.Dispose();
            NetTalk.Dispose();
            WinDivert.Dispose();
            HotspotForwardShaper.Instance.Stop();
            KeyboardLed.Dispose();
            try { _miniDock?.Close(); } catch { }
            try { _flyout?.Close(); } catch { }
            try { _overlay?.Close(); } catch { }
            try { _mainWindow?.Close(); } catch { }
            GlobalHotkeyService.Instance.Dispose();
            _singleInstance?.Dispose();
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (HotspotService.IsSessionActive)
            {
                try { HotspotService.StopHotspotAsync().Wait(2500); } catch { }
            }
            try { _tray?.Dispose(); _tray = null; } catch { }
            base.OnExit(e);
        }
    }
}
