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
        private DispatcherTimer? _sampleTimer;
        private Mutex? _singleInstance;
        private bool _exiting;
        private bool _promptOpen;
        private int _pingMs;
        private int _jitterMs;
        private int _lossPct;
        private bool _pingOk;
        private int _tickCount;

        private string _lastBoostedFgExe = "";

        public TrafficHistoryAndStatsService StatsService { get; } = new();
        public BlockerPromptService BlockerPrompt { get; } = new();
        public RemoteAdminService RemoteAdmin { get; } = new();
        public GameAnalyzerService GameAnalyzer { get; } = new();
        public NetTalkService NetTalk { get; } = new();
        public KeyboardLedService KeyboardLed { get; } = new();
        public IReadOnlyList<AppNetworkEntry> LatestApps { get; private set; } = Array.Empty<AppNetworkEntry>();
        public NetworkSnapshot LatestSnapshot { get; private set; } = new();
        public WifiStatusInfo LatestWifi { get; private set; } = new();
        public TrafficSlotSample LatestSlots { get; private set; } = new();
        public string? UpdatedFromToBanner { get; private set; }
        public event Action<NetworkSnapshot, WifiStatusInfo>? TelemetryUpdated;
        public event Action? RulesUpdatedExternally;

        public App()
        {
            CurrentApp = this;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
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
            });
            _tray.ToggleFgBoostRequested += () => Dispatcher.BeginInvoke(() =>
            {
                var cur = SettingsService.Instance.Current;
                cur.ForegroundBoostEnabled = !cur.ForegroundBoostEnabled;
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
            });
            _tray.FlushDnsRequested += () => DnsService.FlushDnsCache();
            _tray.TrimRamRequested += () => _ = Task.Run(MemoryTrimService.TrimNow);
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
            GlobalHotkeyService.Instance.RegisterOverlayHotkey(s.OverlayHotkeyModifiers, s.OverlayHotkeyKey);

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
                    blockerOn = SettingsService.Instance.Current.GlobalBlockerEnabled,
                    limiterOn = SettingsService.Instance.Current.GlobalLimiterEnabled,
                    prioritiesOn = SettingsService.Instance.Current.GlobalPriorityEnabled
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
                });

            SyncRemoteAdmin();
            SyncNetTalk();
            ShowMainWindow();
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
            _tickCount++;
            var s = SettingsService.Instance.Current;

            if (_tickCount % 2 == 1)
            {
                var ping = await _pingWifi.ProbePingAsync(s.PingTarget);
                _pingMs = ping.PingMs;
                _jitterMs = ping.JitterMs;
                _lossPct = ping.LossPercent;
                _pingOk = ping.Reachable;
            }

            if (_tickCount % 5 == 1)
            {
                LatestWifi = await Task.Run(PingAndWifiService.ReadWifiStatus);
            }

            LatestSnapshot = _monitor.Sample(s.SelectedAdapterId, _pingMs, _jitterMs, _lossPct, _pingOk);

            bool needDetailedApps = (_mainWindow?.IsVisible ?? false) || StatsService.IsLoggingEnabled || s.Quotas.Count > 0 || s.BlockerAskMode || s.ForegroundBoostEnabled || _tickCount % 3 == 1;
            if (needDetailedApps)
            {
                LatestApps = await Task.Run(() => NetworkMonitorService.GetActiveApps(s.AppRules, s.Quotas, s.Schedules));
                LatestSlots = TrafficAnalysisSlotService.ComputeSnapshot(LatestApps);
                StatsService.IngestSample(LatestApps, DateTime.UtcNow, 1.0);

                var topHog = LatestApps.OrderByDescending(a => a.TotalBytesPerSec).FirstOrDefault();
                GameAnalyzer.RecordSample(
                    _pingMs,
                    _jitterMs,
                    LatestSnapshot.DownloadBytesPerSec,
                    LatestSnapshot.UploadBytesPerSec,
                    topHog != null && topHog.TotalBytesPerSec > 50_000 ? topHog.AppName : "");

                if (s.ForegroundBoostEnabled && s.GlobalPriorityEnabled && _tickCount % 3 == 1)
                {
                    int fgPid = NetworkMonitorService.GetForegroundPid();
                    var fgApp = LatestApps.FirstOrDefault(a => a.ProcessId == fgPid && a.DownloadBytesPerSec < 5_000_000);
                    string targetExe = fgApp?.ExePath ?? "";
                    if (!string.Equals(targetExe, _lastBoostedFgExe, StringComparison.OrdinalIgnoreCase))
                    {
                        _lastBoostedFgExe = targetExe;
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

                if (s.AutoDnsRefreshEnabled && _tickCount % 60 == 5)
                {
                    var hosts = LatestApps.SelectMany(a => a.Connections).Select(c => c.RemoteHost);
                    _ = TcpTuningAndAdapterService.RefreshActiveDomainsAsync(hosts);
                }

                var hitQuotas = StatsService.EvaluateQuotas(s, LatestApps, DateTime.UtcNow);
                foreach (var q in hitQuotas)
                {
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

                if (_tickCount % 10 == 1 && s.Schedules.Count > 0)
                {
                    var schedChanges = RuleSchedulerService.EvaluateSchedules(s, DateTime.Now);
                    if (schedChanges.Count > 0)
                    {
                        SettingsService.Instance.Save();
                        foreach (var r in schedChanges) _ = FirewallAndQosService.ApplyRuleAsync(r, s, includeQos: true);
                    }
                }

                if (!_promptOpen && s.BlockerAskMode)
                {
                    var candidate = BlockerPrompt.FindNextUnruledOutbound(s, LatestApps, DateTime.UtcNow);
                    if (candidate != null)
                    {
                        _promptOpen = true;
                        _ = Dispatcher.BeginInvoke(() => ShowBlockerPrompt(candidate));
                    }
                }
            }

            if (s.NetTalkEnabled)
            {
                NetTalk.BroadcastStatus(LatestSnapshot.DownloadBytesPerSec, LatestSnapshot.UploadBytesPerSec, _pingMs, s.FavorPingMode);
            }

            KeyboardLed.Update(
                s.KeyboardLedMode,
                _pingMs,
                LatestSnapshot.DownloadBytesPerSec + LatestSnapshot.UploadBytesPerSec,
                LatestApps.Sum(a => a.TotalSockets));

            string tip = $"CryoNet · ↓ {NetworkMonitorService.FormatSpeed(LatestSnapshot.DownloadBytesPerSec, s.RateUnitMode)} · ↑ {NetworkMonitorService.FormatSpeed(LatestSnapshot.UploadBytesPerSec, s.RateUnitMode)}";
            _tray?.UpdateLiveStatus(
                LatestSnapshot.DownloadBytesPerSec,
                LatestSnapshot.UploadBytesPerSec,
                tip,
                s.DynamicTrayIcon);
            TelemetryUpdated?.Invoke(LatestSnapshot, LatestWifi);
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
            SyncRemoteAdmin();
            SyncNetTalk();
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
            RemoteAdmin.Dispose();
            NetTalk.Dispose();
            KeyboardLed.Dispose();
            _overlay?.Close();
            _mainWindow?.Close();
            _tray?.Dispose();
            GlobalHotkeyService.Instance.Dispose();
            _singleInstance?.Dispose();
            Shutdown();
        }
    }
}
