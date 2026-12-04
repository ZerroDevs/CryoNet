using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using CryoNet.Models;
using CryoNet.Services;
using Microsoft.Win32;

namespace CryoNet.Views
{
    public sealed class ConnRowVm
    {
        public string ConnectionKey { get; init; } = "";
        public string ProtoZoneLabel { get; init; } = "";
        public string RemoteLabel { get; init; } = "";
        public string SpeedLabel { get; init; } = "";
        public Visibility ListenBadgeVisibility { get; init; } = Visibility.Collapsed;
    }

    public sealed class NetProfileRowVm
    {
        public string Id { get; init; } = "";
        public string Title { get; init; } = "";
        public string Subtitle { get; init; } = "";
    }

    public sealed class AppNetRowVm : INotifyPropertyChanged
    {
        private string _downBadge = "";
        private string _upBadge = "";
        private string _metaText = "";
        private string _ruleBadges = "";
        private string _blockBtnText = "";
        private Style? _blockBtnStyle;
        private Brush _rowBorderBrush = Brushes.Transparent;
        private double _expandAngle;
        private Brush _expandStrokeBrush = Brushes.Gray;
        private Visibility _connectionsVisibility = Visibility.Collapsed;
        private ObservableCollection<ConnRowVm> _connections = new();
        private ImageSource? _appIcon;
        private int _priorityIndex;
        private int _throttleIndex;

        public string AppName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public ImageSource? AppIcon { get => _appIcon; set => SetField(ref _appIcon, value); }
        public string DownBadge { get => _downBadge; set => SetField(ref _downBadge, value); }
        public string UpBadge { get => _upBadge; set => SetField(ref _upBadge, value); }
        public string MetaText { get => _metaText; set => SetField(ref _metaText, value); }
        public string RuleBadges { get => _ruleBadges; set => SetField(ref _ruleBadges, value); }
        public string BlockBtnText { get => _blockBtnText; set => SetField(ref _blockBtnText, value); }
        public Style? BlockBtnStyle { get => _blockBtnStyle; set => SetField(ref _blockBtnStyle, value); }
        public Brush RowBorderBrush { get => _rowBorderBrush; set => SetField(ref _rowBorderBrush, value); }
        public double ExpandAngle { get => _expandAngle; set => SetField(ref _expandAngle, value); }
        public Brush ExpandStrokeBrush { get => _expandStrokeBrush; set => SetField(ref _expandStrokeBrush, value); }
        public Visibility ConnectionsVisibility { get => _connectionsVisibility; set => SetField(ref _connectionsVisibility, value); }
        public ObservableCollection<ConnRowVm> Connections => _connections;
        public int PriorityIndex { get => _priorityIndex; set => SetField(ref _priorityIndex, value); }
        public int ThrottleIndex { get => _throttleIndex; set => SetField(ref _throttleIndex, value); }

        public event PropertyChangedEventHandler? PropertyChanged;

        public void SyncConnections(IReadOnlyList<ConnRowVm> desired)
        {
            while (_connections.Count > desired.Count)
                _connections.RemoveAt(_connections.Count - 1);
            for (int i = 0; i < desired.Count; i++)
            {
                if (i < _connections.Count)
                {
                    var cur = _connections[i];
                    var nxt = desired[i];
                    if (cur.ConnectionKey != nxt.ConnectionKey || cur.ProtoZoneLabel != nxt.ProtoZoneLabel ||
                        cur.RemoteLabel != nxt.RemoteLabel || cur.SpeedLabel != nxt.SpeedLabel ||
                        cur.ListenBadgeVisibility != nxt.ListenBadgeVisibility)
                    {
                        _connections[i] = nxt;
                    }
                }
                else
                {
                    _connections.Add(desired[i]);
                }
            }
        }

        private void SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class RuleListRowVm
    {
        public string Id { get; init; } = "";
        public string Title { get; init; } = "";
        public string Summary { get; init; } = "";
        public string ToggleText { get; init; } = "";
        public double PercentUsed { get; init; }
    }

    public sealed class StatsEntityRowVm
    {
        public string Name { get; init; } = "";
        public string SubLabel { get; init; } = "";
        public string InText { get; init; } = "";
        public string OutText { get; init; } = "";
    }

    public sealed class ConnHistoryRowVm
    {
        public string Title { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public string DataText { get; init; } = "";
        public string TimeText { get; init; } = "";
    }

    public sealed class ConnLogRowVm
    {
        public string TimeDisplay { get; init; } = "";
        public string EventLabel { get; init; } = "";
        public Brush EventBg { get; init; } = Brushes.Transparent;
        public Brush EventFg { get; init; } = Brushes.White;
        public string AppName { get; init; } = "";
        public string Summary { get; init; } = "";
    }

    public sealed class NetTalkPeerRowVm
    {
        public string PeerLabel { get; init; } = "";
        public string SpeedSummary { get; init; } = "";
    }

    public sealed class DnsRowVm
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Summary { get; init; } = "";
        public string BenchmarkText { get; init; } = "";
        public Visibility BestVisibility { get; init; } = Visibility.Collapsed;
        public Brush RowBorderBrush { get; init; } = Brushes.Transparent;
    }

    public sealed class HotspotClientRowVm
    {
        public string RuleKey { get; init; } = "";
        public string IpAddress { get; init; } = "";
        public string MacAddress { get; init; } = "";
        public string Vendor { get; init; } = "";
        public string EndpointLabel { get; init; } = "";
        public string TrafficLabel { get; init; } = "";
        public Visibility TrafficVisibility { get; init; } = Visibility.Collapsed;
        public string InternetBtnText { get; init; } = "";
        public string GamingBtnText { get; init; } = "";
        public string TimerBtnText { get; init; } = "⏱";
        public string TimerToolTip { get; init; } = "Cycle timed access (15m / 30m / 1h / Off)";
        public bool IsTimerActive { get; init; }
        public string QuotaBtnText { get; init; } = "∞";
        public string QuotaToolTip { get; init; } = "Cycle session data quota (500 MB / 1 GB / 5 GB / Off)";
        public bool IsQuotaActive { get; init; }
        public string LimitKbps { get; init; } = "0";
    }

    public sealed class SavedHotspotDeviceRowVm
    {
        public string RuleKey { get; init; } = "";
        public string DisplayTitle { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public string InternetBtnText { get; init; } = "";
    }

    public sealed class LanDeviceRowVm
    {
        public string MacAddress { get; init; } = "";
        public string Title { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public string LatencyText { get; init; } = "";
    }

    public sealed class GameScorecardRowVm
    {
        public string Title { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public string PingSummary { get; init; } = "";
    }

    public partial class MainWindow : Window
    {
        private static readonly int[] ThrottlePresetsKbps = { 0, 250, 500, 1000, 2000, 5000 };
        private readonly Dictionary<string, DnsBenchmarkResult> _dnsBenchmarks = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _expandedExes = new(StringComparer.OrdinalIgnoreCase);

        private readonly ObservableCollection<AppNetRowVm> _activeAppsObs = new();
        private readonly ObservableCollection<AppNetRowVm> _blockedAppsObs = new();
        private List<AppNetworkEntry> _cachedApps = new();
        private string _selectedAppExe = "";
        private string _selectedConnKey = "";
        private bool _pinUnlocked = true;
        private bool _loading = true;
        private bool _syncingRows;
        private DateTime _lastAppsScrollUtc;
        private string? _editingFilterId;
        private string? _editingQuotaId;
        private string? _editingScheduleId;
        private readonly List<string> _spdHistory = new();
        private int _spdHistoryIdx = -1;
        private int _lastProbedMtu;
        private bool _hotspotRunning;
        private bool _hotspotBusy;
        private bool _hotspotPwdVisible;
        private bool _hotspotLimitDropdownOpen;
        private bool _loadingHotspotClients;
        private System.Windows.Threading.DispatcherTimer? _hotspotAutoRefreshTimer;
        private readonly Dictionary<string, (string Mac, string Ip)> _hotspotClientKeyMap = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _knownHotspotMacs = new(StringComparer.OrdinalIgnoreCase);
        private IReadOnlyList<(string Mac, string Host)>? _lastWinrtClients;
        private bool _applyingRule;
        private bool _isAppDropdownOpen;
        private UpdateInfo? _pendingUpdate;
        private System.Threading.CancellationTokenSource? _updateCts;
        private double[] _lastDownHist = Array.Empty<double>();
        private double[] _lastUpHist = Array.Empty<double>();
        private int[] _lastPingHist = Array.Empty<int>();
        private IReadOnlyList<GameAnalyzerSample> _lastGaSamples = Array.Empty<GameAnalyzerSample>();

        public MainWindow()
        {
            InitializeComponent();
            FlowDirection = LocalizationService.Instance.FlowDirection;
            SizeChanged += (_, _) => UpdateHeaderOverflow();
            StatsBarCanvas.SizeChanged += (_, _) => { if (TabStats.IsChecked == true && SubPanelTrafficStats.Visibility == Visibility.Visible) RenderStatsAndHistory(); };
            LstActiveApps.ItemsSource = _activeAppsObs;
            LstBlockedApps.ItemsSource = _blockedAppsObs;
            string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.100";
            TxtVersion.Text = $"v{ver}";
            TxtAboutVersion.Text = $"CryoNet v{ver}";

            RenderDnsList();
            LoadSettingsUi();
            RefreshHotspotQr();
            _ = LoadAdaptersAsync();

            if (App.CurrentApp != null)
            {
                App.CurrentApp.TelemetryUpdated += OnTelemetryUpdated;
                App.CurrentApp.RulesUpdatedExternally += () => Dispatcher.BeginInvoke(new Action(() =>
                {
                    RefreshAppsList();
                    RefreshRulesLists();
                }));
                if (!string.IsNullOrEmpty(App.CurrentApp.UpdatedFromToBanner))
                {
                    BannerUpdateSuccess.Visibility = Visibility.Visible;
                    TxtUpdateSuccessBanner.Text = App.CurrentApp.UpdatedFromToBanner;
                }
                UpdateTelemetryUi(App.CurrentApp.LatestSnapshot, App.CurrentApp.LatestWifi);
            }

            UpdateStatusService.Instance.Changed += () => Dispatcher.BeginInvoke(new Action(SyncUpdateStatusUi));
            SyncUpdateStatusUi();
            MemoryTrimService.ScheduleTrim(MemoryTrimService.LoadedDelayMs, skipIfRecentlyTrimmed: true);

            RefreshAppsList();
            RefreshRulesLists();
            RefreshNetProfilesList();
            _ = RefreshHotspotStateAsync();
            _loading = false;
        }

        public void PositionAboveTray()
        {
            var wa = SystemParameters.WorkArea;
            Left = Math.Max(wa.Left + 8, wa.Right - Width - 12);
            Top = Math.Max(wa.Top + 8, wa.Bottom - Height - 12);
        }

        public void PlayRevealAnimation()
        {
            var slide = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(95))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            RevealTransform.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        private async Task LoadAdaptersAsync()
        {
            var cached = App.CurrentApp?.LatestAdapters;
            var adapters = (cached != null && cached.Count > 0)
                ? cached
                : await Task.Run(NetworkMonitorService.GetAdapters);

            bool prevLoading = _loading;
            _loading = true;
            try
            {
                CmbAdapters.Items.Clear();
                CmbAdapters.Items.Add(new ComboBoxItem { Tag = "", Content = "Auto (Active Internet Connection)" });
                foreach (var a in adapters)
                {
                    CmbAdapters.Items.Add(new ComboBoxItem
                    {
                        Tag = a.Id,
                        Content = $"{a.Name} · {a.KindLabel} ({(a.IsUp ? "Up" : "Down")})"
                    });
                }

                SelectTag(CmbAdapters, SettingsService.Instance.Current.SelectedAdapterId);
            }
            finally
            {
                _loading = prevLoading;
            }
        }

        private void LoadSettingsUi()
        {
            var s = SettingsService.Instance.Current;
            _pinUnlocked = string.IsNullOrEmpty(s.PermissionsPinHash);
            UpdatePinBadgeUi();

            bool elevated = FirewallAndQosService.IsElevated();
            BannerElevation.Visibility = elevated ? Visibility.Collapsed : Visibility.Visible;
            TxtAdminBadge.Text = elevated ? "Admin · QoS Active" : "Standard Mode";
            TxtAdminBadge.Foreground = TryFindResource(elevated ? "SuccessBrush" : "DangerBrush") as Brush ?? Brushes.Gray;

            SelectTag(CmbShapingProfile, s.ActiveShapingProfile.ToString());
            SelectTag(CmbUnits, s.RateUnitMode.ToString());
            ChkBlockerOn.IsChecked = s.GlobalBlockerEnabled;
            ChkLimiterOn.IsChecked = s.GlobalLimiterEnabled;
            ChkPriorityOn.IsChecked = s.GlobalPriorityEnabled;
            ChkFavorPing.IsChecked = s.FavorPingMode;
            ChkFgBoost.IsChecked = s.ForegroundBoostEnabled;
            ChkAskMode.IsChecked = s.BlockerAskMode;
            SelectTag(CmbGlobalLimit, s.GlobalDownloadLimitKbps.ToString());
            SelectTag(CmbTcpProfile, s.TcpProfile.ToString());
            BtnFreezeToggle.Content = LocalizationService.Get(s.KillSwitchActive ? "Tb_Unfreeze" : "Tb_Freeze");

            ChkOverlayEnabled.IsChecked = s.OverlayEnabled;
            ChkOverlayClickThrough.IsChecked = s.OverlayClickThrough;
            ChkOverlayAutoClick.IsChecked = s.OverlayAutoClickThrough;
            ChkOverlayHideFs.IsChecked = s.OverlayHideOnFullscreen;
            ChkOverlayPing.IsChecked = s.OverlayShowPing;
            SelectTag(CmbHudSkin, s.HudSkin.ToString());
            SelectTag(CmbHudSnapCorner, s.OverlaySnapCorner);
            ChkOverlaySparkline.IsChecked = s.OverlayShowSparkline;
            SldHudOpacity.Value = Math.Clamp(s.OverlayOpacity, 0.35, 1.0);
            TxtHudOpacityPct.Text = $"{Math.Round(SldHudOpacity.Value * 100)}%";
            ChkDynamicTray.IsChecked = s.DynamicTrayIcon;
            SelectTag(CmbTrayBadgeMode, s.TrayBadgeMode.ToString());
            SelectTag(CmbTrayClickAction, s.TrayLeftClickAction.ToString());
            ChkNetTalk.IsChecked = s.NetTalkEnabled;
            ChkAutoDnsRefresh.IsChecked = s.AutoDnsRefreshEnabled;
            TxtCustomPingTarget.Text = s.PingTarget;
            SelectTag(CmbPingTarget, s.PingTarget is "1.1.1.1" or "8.8.8.8" or "9.9.9.9" ? s.PingTarget : "custom");
            TxtCustomDnsPrimary.Text = s.CustomDnsPrimary;
            TxtCustomDnsSecondary.Text = s.CustomDnsSecondary;
            ChkStartWithWindows.IsChecked = s.StartWithWindows || StartupAndAlertService.IsStartupEnabled();
            ChkAutoGaming.IsChecked = s.AutoGamingProfileEnabled;
            ChkSuppressBgGame.IsChecked = s.SuppressBgUpdatesInGame;
            ChkVpnKillSwitch.IsChecked = s.VpnKillSwitchEnabled;
            ChkSmartLagShield.IsChecked = s.SmartLagShieldEnabled;
            ChkFirstSeenGuard.IsChecked = s.FirstSeenGuardEnabled;
            ChkWinDivertRx.IsChecked = s.WinDivertEnabled;
            BtnInstallWinDivert.Content = WinDivertShaperService.IsDriverAvailable
                ? LocalizationService.Get("WinDivert_Ready")
                : LocalizationService.Get("WinDivert_Install");
            BtnInstallWinDivert.IsEnabled = !WinDivertShaperService.IsDriverAvailable;
            _ = RefreshDohStatusAsync();
            TxtIspCapGb.Text = s.IspMonthlyCapGb.ToString("0.#");
            TxtIspBillingDay.Text = s.IspBillingDay.ToString();
            ChkHostsEnabled.IsChecked = s.HostsBlockerEnabled;
            ChkHostsAds.IsChecked = s.HostsBlockAds;
            ChkHostsTelemetry.IsChecked = s.HostsBlockTelemetry;
            ChkAlertsEnabled.IsChecked = s.AlertsEnabled;
            PanelAlertTypes.IsEnabled = s.AlertsEnabled;
            ChkAlertQuota.IsChecked = s.AlertOnQuota;
            ChkAlertOutage.IsChecked = s.AlertOnOutage;
            ChkAlertHotspot.IsChecked = s.AlertOnHotspotJoin;
            ChkAlertUpdate.IsChecked = s.AlertOnUpdate;
            ChkWebhookAlerts.IsChecked = s.WebhookAlertsEnabled;
            TxtWebhookUrl.Text = s.WebhookUrl;
            SelectTag(CmbWebhookFormat, s.WebhookFormat);
            ChkWebhookIspRestored.IsChecked = s.WebhookNotifyIspRestored;
            ChkWebhookLanIntruder.IsChecked = s.WebhookNotifyLanIntruder;
            ChkMicroDvrEnabled.IsChecked = s.MicroDvrEnabled;
            ChkBurstGuardEnabled.IsChecked = s.BurstGuardEnabled;
            ChkNightlyMaxDl.IsChecked = s.NightlyMaxDlEnabled;
            if (CmbNightlyStartHour.Items.Count == 0)
            {
                for (int h = 0; h < 24; h++)
                {
                    CmbNightlyStartHour.Items.Add(new ComboBoxItem { Content = $"{h:00}:00", Tag = h });
                    CmbNightlyEndHour.Items.Add(new ComboBoxItem { Content = $"{h:00}:00", Tag = h });
                }
            }
            CmbNightlyStartHour.SelectedIndex = Math.Clamp(s.NightlyMaxDlStartHour, 0, 23);
            CmbNightlyEndHour.SelectedIndex = Math.Clamp(s.NightlyMaxDlEndHour, 0, 23);
            ChkIspAutoThrottle90.IsChecked = s.IspCapAutoThrottleEnabled;
            ChkTrayAlerts.IsChecked = s.TrayAlertsEnabled;
            SelectTag(CmbConnectionMedium, s.ConnectionMedium);
            TxtMtuStatus.Text = $"Recommended MTU ({s.ConnectionMedium}): {CfosPlusEngineService.GetRecommendedMtu(s.ConnectionMedium)} bytes";
            ApplySimpleProUi(s.SimpleUiMode);
            if (s.MainWindowWidth >= 600 && s.MainWindowWidth <= 2400) Width = s.MainWindowWidth;
            if (s.MainWindowHeight >= 480 && s.MainWindowHeight <= 1600) Height = s.MainWindowHeight;
            SetSidebarCollapsed(s.SidebarCollapsed);
            BannerOnboarding.Visibility = s.HasCompletedOnboarding ? Visibility.Collapsed : Visibility.Visible;
            if (!string.IsNullOrWhiteSpace(s.AutopilotLastGainSummary))
            {
                TxtAutopilotGain.Text = s.AutopilotLastGainSummary;
                BannerAutopilotGain.Visibility = Visibility.Visible;
            }
            SelectTag(CmbLedMode, s.KeyboardLedMode.ToString());
            SelectTag(CmbTheme, s.Theme);
            SelectTag(CmbAccent, s.AccentPreset);
            SelectTag(CmbBorder, s.BorderColorPreset);
            SelectTag(CmbLanguage, s.Language);

            TxtHotspotSsid.Text = s.HotspotSsid;
            TxtHotspotPassword.Text = s.HotspotPassword;
            PwdHotspotPassword.Password = s.HotspotPassword;
            SelectTag(CmbHotspotBand, s.HotspotBand.ToString());
            SelectTag(CmbHotspotMaxClients, Math.Clamp(s.HotspotMaxClients, 1, 12).ToString());
            SelectTag(CmbHotspotDns, s.HotspotAdBlockEnabled ? "adguard" : (string.IsNullOrWhiteSpace(s.HotspotDnsId) ? "dhcp" : s.HotspotDnsId));
            int gCap = s.HotspotGlobalCapKbps;
            bool gPreset = gCap is 0 or 5000 or 10000 or 20000 or 35000 or 50000;
            SelectTag(CmbHotspotGlobalCap, gPreset ? gCap.ToString() : "-1");
            ChkHotspotAdBlock.IsChecked = s.HotspotAdBlockEnabled;
            ChkHotspotGuestGuard.IsChecked = s.HotspotGuestGuardEnabled;
            ChkHotspotAutoStart.IsChecked = s.HotspotAutoStartOnBoot;

            ChkAutoCheckUpdates.IsChecked = s.AutoCheckUpdates;
            ChkAutoInstallUpdates.IsChecked = s.AutoInstallUpdates;
            ChkSaveRollback.IsChecked = s.SaveRollbackOnUpdate;
            SelectTag(CmbUpdateChannel, UpdaterService.NormalizeChannel(s.UpdateChannel));
            RefreshUpdateCacheAndRollbackUi();
            RefreshSettingsHealthPills();
            RefreshNetProfilesList();

            if (s.CalibratedDownloadKbps > 0)
            {
                TxtCalibrationSummary.Text = $"Calibrated: ↓ {s.CalibratedDownloadKbps / 1000.0:0.0} Mbps · ↑ {s.CalibratedUploadKbps / 1000.0:0.0} Mbps · Baseline {s.CalibratedBaselinePingMs} ms · Bufferbloat Grade {s.BufferbloatGrade}";
            }

            ChkRemoteAdmin.IsChecked = s.RemoteAdminEnabled;
            TxtRemotePort.Text = s.RemoteAdminPort.ToString();
            TxtRemoteToken.Text = s.RemoteAdminToken;
            UpdatePhoneSkinUrlLabel();
            _ = RefreshAdapterOverviewAsync();
            _ = RefreshTcpStackAsync();
        }

        private static void SelectTag(ComboBox cb, string tag)
        {
            foreach (ComboBoxItem item in cb.Items)
            {
                if (string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
                {
                    cb.SelectedItem = item;
                    return;
                }
            }
            if (cb.Items.Count > 0) cb.SelectedIndex = 0;
        }

        private bool RequireUnlockedPin()
        {
            if (_pinUnlocked || string.IsNullOrEmpty(SettingsService.Instance.Current.PermissionsPinHash)) return true;
            TxtFooterStatus.Text = "Locked by Permissions PIN · Unlock in Settings";
            MessageBox.Show(this, "Rule editing is locked by Permissions PIN. Enter your PIN in Settings -> Security.", "CryoNet Locked", MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        private void UpdatePinBadgeUi()
        {
            bool hasPin = !string.IsNullOrEmpty(SettingsService.Instance.Current.PermissionsPinHash);
            BtnPinLockBadge.Content = hasPin ? (_pinUnlocked ? "🔓 PIN" : "🔒 Locked") : "🔓";
        }

        private void OnTelemetryUpdated(NetworkSnapshot snap, WifiStatusInfo wifi) =>
            Dispatcher.BeginInvoke(new Action(() =>
            {
                UpdateTelemetryUi(snap, wifi);
                if (PanelGame.Visibility == Visibility.Visible)
                {
                    RenderGameAnalyzer();
                }
                else if (PanelApps.Visibility == Visibility.Visible && !_applyingRule && !_isAppDropdownOpen)
                {
                    RefreshAppsList();
                }
                else if (PanelStats.Visibility == Visibility.Visible && SubPanelConnLog.Visibility == Visibility.Visible)
                {
                    RenderConnLog();
                }
                else if (PanelRules.Visibility == Visibility.Visible)
                {
                    RefreshRulesLists();
                }
            }));

        private void UpdateTelemetryUi(NetworkSnapshot snap, WifiStatusInfo wifi)
        {
            var unit = SettingsService.Instance.Current.RateUnitMode;
            TxtRailDown.Text = NetworkMonitorService.FormatSpeed(snap.DownloadBytesPerSec, unit);
            TxtRailUp.Text = NetworkMonitorService.FormatSpeed(snap.UploadBytesPerSec, unit);
            TxtRailPing.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "--";
            bool frozen = SettingsService.Instance.Current.KillSwitchActive;
            TxtRailShield.Text = frozen ? "FROZEN" : "Live Guard";
            DotRailShield.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, frozen ? "DangerBrush" : "SuccessBrush");

            if (PanelMonitor.Visibility == Visibility.Visible)
            {
                TxtDownSpeed.Text = NetworkMonitorService.FormatSpeed(snap.DownloadBytesPerSec, unit);
                TxtUpSpeed.Text = NetworkMonitorService.FormatSpeed(snap.UploadBytesPerSec, unit);
                TxtDownTotal.Text = $"Session: {NetworkMonitorService.FormatBytes(snap.SessionDownloadedBytes)}";
                TxtUpTotal.Text = $"Session: {NetworkMonitorService.FormatBytes(snap.SessionUploadedBytes)}";
                TxtPingStat.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "Timeout";
                TxtHeroPingBadge.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "--";
                TxtJitterLoss.Text = $"Jitter {snap.JitterMs} ms · {snap.LossPercent}% loss";

                var adapters = App.CurrentApp?.LatestAdapters;
                var active = adapters?.FirstOrDefault(a => a.IsUp);
                TxtHeroConnection.Text = wifi.IsConnected
                    ? $"{wifi.Ssid} · Wi-Fi ({wifi.SignalPercent}%)"
                    : active != null ? $"{active.Name} · {active.KindLabel}" : "Monitoring network";
                TxtHeroSub.Text = active?.Description ?? "Monitoring active interface";

                RenderGraph(snap.DownloadHistory, snap.UploadHistory, snap.PingHistory);
                RenderTopHogsCard(unit);
                RenderWatchdogUi();
                RenderSpeedTestHistoryUi();
                RenderTrafficSlotsBar();
                UpdatePingHealthAndSpeedGuideUi();
                UpdateIspCapMonitorUi();
                UpdateLineUtilizationUi(snap);
            }

            if (PanelDns.Visibility == Visibility.Visible)
            {
                TxtWifiDetails.Text = wifi.IsConnected
                    ? $"SSID: {wifi.Ssid}  ·  Signal: {wifi.SignalPercent}%\nRadio: {wifi.RadioType}  ·  Channel: {wifi.Channel}\nSpeed: ↓ {wifi.ReceiveRateMbps} / ↑ {wifi.TransmitRateMbps}"
                    : LocalizationService.Get("Wifi_NotConnected");
                RenderWifiHistoryChart();
            }
        }

        private async Task RefreshAdapterOverviewAsync()
        {
            string selId = SettingsService.Instance.Current.SelectedAdapterId;
            var ov = await Task.Run(() => TcpTuningAndAdapterService.GetAdapterOverview(selId));
            TxtAdapterOverview.Text = $"IPv4: {ov.Ipv4Address} · Gateway: {ov.GatewayAddress} · DNS: {ov.DnsServers} · Link: {ov.LinkSpeedLabel} · MTU: {ov.MtuBytes}";
        }

        private void UpdateLineUtilizationUi(NetworkSnapshot snap)
        {
            var s = SettingsService.Instance.Current;
            if (s.CalibratedDownloadKbps <= 0 && s.CalibratedUploadKbps <= 0)
            {
                PnlLineUtilization.Visibility = Visibility.Collapsed;
                return;
            }
            PnlLineUtilization.Visibility = Visibility.Visible;
            double dlKbps = snap.DownloadBytesPerSec / 128.0;
            double ulKbps = snap.UploadBytesPerSec / 128.0;
            double dlPct = s.CalibratedDownloadKbps > 0 ? Math.Clamp((dlKbps / s.CalibratedDownloadKbps) * 100.0, 0, 100) : 0;
            double ulPct = s.CalibratedUploadKbps > 0 ? Math.Clamp((ulKbps / s.CalibratedUploadKbps) * 100.0, 0, 100) : 0;
            BarLineDlLoad.Value = dlPct;
            BarLineUlLoad.Value = ulPct;
            TxtLineDlPct.Text = $"DL {dlPct:0}% ({s.CalibratedDownloadKbps / 1000.0:0.#} Mbps)";
            TxtLineUlPct.Text = $"UL {ulPct:0}% ({s.CalibratedUploadKbps / 1000.0:0.#} Mbps)";
            if (App.CurrentApp?.WinDivert is { IsRunning: true } wd)
            {
                var (fast, shaped, dropped) = wd.GetTelemetrySnapshot();
                TxtWinDivertTelemetry.Text = $"Fast-Lane ACK: {fast}/s · Shaped: {shaped}/s · Dropped: {dropped:N0}";
                TxtWinDivertTelemetry.Visibility = Visibility.Visible;
            }
            else
            {
                TxtWinDivertTelemetry.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdatePingHealthAndSpeedGuideUi()
        {
            var ps = App.CurrentApp?.LatestPingStats;
            if (ps != null && ps.Sent > 0)
            {
                TxtPingHealthStats.Text =
                    $"Reply {ps.ReplyPercent}% ({ps.Received}/{ps.Sent}) · Min/Avg/P95/Max: {ps.MinMs}/{ps.AvgMs}/{ps.P95Ms}/{ps.MaxMs} ms · Variance: {ps.VarianceMs} ms · Outages: 1x={ps.Outages1}, 2-4x={ps.Outages2To4}, 5+={ps.Outages5Plus}";
            }
            var spikes = App.CurrentApp?.GetRecentLagSpikes();
            TxtRecentLagSpikes.Text = spikes == null || spikes.Count == 0
                ? "Recent spikes (>100 ms / loss): None"
                : "Recent spikes: " + string.Join(" · ", spikes.Take(5));

            var s = SettingsService.Instance.Current;
            bool step1 = FirewallAndQosService.IsElevated();
            bool step2 = ps == null || ps.Sent == 0 || ps.ReplyPercent >= 50;
            bool step3 = s.CalibratedDownloadKbps > 0;
            bool step4 = _lastProbedMtu > 0 || s.TcpProfile != TcpTuningProfile.Balanced;
            TxtSpeedGuideSummary.Text =
                $"Speed Guide: {(step1 ? "[OK]" : "[!]")} Admin QoS  ·  {(step2 ? "[OK]" : "[!]")} Ping Health (>=50%)  ·  {(step3 ? "[OK]" : "[ ]")} Line Calibrated  ·  {(step4 ? "[OK]" : "[ ]")} MTU/TCP Checked";
            if (App.CurrentApp?.FocusMode is { } focus)
            {
                BtnFocusToggle.Content = focus.IsActive ? $"Focus {focus.GetRemainingLabel()}" : "Focus";
            }
        }

        private void RenderGraph(IReadOnlyList<double> down, IReadOnlyList<double> up, IReadOnlyList<int>? ping = null)
        {
            _lastDownHist = down.ToArray();
            _lastUpHist = up.ToArray();
            _lastPingHist = ping?.ToArray() ?? Array.Empty<int>();
            if (PanelMonitor.Visibility != Visibility.Visible) return;
            double w = GraphCanvas.ActualWidth > 10 ? GraphCanvas.ActualWidth : 580;
            double h = GraphCanvas.ActualHeight > 10 ? GraphCanvas.ActualHeight : 120;
            double maxVal = Math.Max(64 * 1024, Math.Max(down.DefaultIfEmpty(0).Max(), up.DefaultIfEmpty(0).Max()));
            TxtGraphPeak.Text = $"Peak: {NetworkMonitorService.FormatSpeed(maxVal, SettingsService.Instance.Current.RateUnitMode)}";

            var dlPts = BuildPoints(down, w, h, maxVal);
            var ulPts = BuildPoints(up, w, h, maxVal);
            LineDownload.Points = dlPts;
            LineUpload.Points = ulPts;
            AreaDownload.Points = BuildAreaPoints(dlPts, h);
            AreaUpload.Points = BuildAreaPoints(ulPts, h);

            if (_lastPingHist.Length >= 2)
            {
                double maxPing = Math.Max(100, _lastPingHist.Max());
                LinePingOverlay.Points = BuildPoints(_lastPingHist.Select(p => (double)p).ToArray(), w, h, maxPing);
            }
        }

        private void RenderTopHogsCard(RateUnitMode unit)
        {
            var apps = App.CurrentApp?.LatestApps;
            var s = SettingsService.Instance.Current;
            var top = (apps ?? Array.Empty<AppNetworkEntry>())
                .Where(a => !string.IsNullOrWhiteSpace(a.ExePath) && a.TotalBytesPerSec > 0)
                .OrderByDescending(a => a.TotalBytesPerSec)
                .Take(3)
                .ToList();
            double topRate = Math.Max(1, top.FirstOrDefault()?.TotalBytesPerSec ?? 1);
            var rows = top.Select(a =>
            {
                bool blocked = s.AppRules.TryGetValue(a.ExePath, out var r) && r.Action == NetRuleAction.Block;
                return new
                {
                    a.AppName,
                    a.ExePath,
                    RateLabel = $"↓ {NetworkMonitorService.FormatSpeed(a.DownloadBytesPerSec, unit)} · ↑ {NetworkMonitorService.FormatSpeed(a.UploadBytesPerSec, unit)}",
                    PercentOfTop = Math.Clamp((a.TotalBytesPerSec / topRate) * 100.0, 4, 100),
                    BlockText = blocked ? "Allow" : "Block",
                    AppIcon = AppIconCacheService.GetSmallIcon(a.ExePath)
                };
            }).ToList();
            LstMonitorTopHogs.ItemsSource = rows;
            TxtEmptyTopHogs.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            var proto = NetworkMonitorService.ComputeProtocolShare(apps ?? Array.Empty<AppNetworkEntry>());
            int totalProto = Math.Max(1, proto.Tcp + proto.Udp + proto.Quic);
            ColProtoTcp.Width = new GridLength(Math.Max(0.1, proto.Tcp / (double)totalProto), GridUnitType.Star);
            ColProtoUdp.Width = new GridLength(proto.Udp / (double)totalProto, GridUnitType.Star);
            ColProtoQuic.Width = new GridLength(proto.Quic / (double)totalProto, GridUnitType.Star);
            TxtProtocolShareSummary.Text = $"TCP {proto.Tcp} · UDP {proto.Udp} · QUIC {proto.Quic}";

            var sn = App.CurrentApp?.RuleSnooze;
            BtnSnoozeToggle.Content = sn?.IsActive == true ? $"Snooze {sn.GetRemainingLabel()}" : "Snooze";

            var qd = CfosPlusEngineService.ComputeQueueDistribution(apps ?? Array.Empty<AppNetworkEntry>());
            ColQueueHigh.Width = new GridLength(Math.Max(0.05, qd.HighPct), GridUnitType.Star);
            ColQueueNormal.Width = new GridLength(Math.Max(0.05, qd.NormalPct), GridUnitType.Star);
            ColQueueLow.Width = new GridLength(Math.Max(0.0, qd.LowPct), GridUnitType.Star);
            TxtQueueSummary.Text = $"High {qd.HighPct}% · Normal {qd.NormalPct}% · Low {qd.LowPct}%";

            var appRef = App.CurrentApp;
            if (appRef != null)
            {
                var snap = appRef.LatestSnapshot;
                var diag = CfosPlusEngineService.DiagnoseLatencyAndGrade(
                    appRef.LatestPingStats.MinMs,
                    snap.PingMs,
                    snap.JitterMs,
                    snap.LossPercent,
                    appRef.GatewayWatchdog.CurrentState,
                    appRef.GatewayWatchdog.LastGatewayMs,
                    apps ?? Array.Empty<AppNetworkEntry>());
                TxtHealthGradeBadge.Text = diag.GradeLabel;
                TxtPingDiagnosis.Text = diag.DiagnosisText;
                _suspectHogExe = diag.SuspectApp?.ExePath ?? "";
                BtnCapSuspect.Visibility = !string.IsNullOrEmpty(_suspectHogExe) && diag.Grade is not ("A+" or "A")
                    ? Visibility.Visible
                    : Visibility.Collapsed;

                if (appRef.WinDivert.IsRunning)
                {
                    var wt = appRef.WinDivert.GetTelemetrySnapshot();
                    BtnPacketEnginePill.Content = $"Fast-Lane · {wt.FastLanePerSec} ACK/s";
                }
                else
                {
                    BtnPacketEnginePill.Content = WinDivertShaperService.IsDriverAvailable ? "WinDivert Ready" : "Windows QoS";
                }

                var lj = appRef.CfosPlusEngine.GetLossAndJitterWindow();
                TxtLossAlertBar.Text = lj.AlertActive
                    ? $"⚠ 60s Link Alert: {lj.LossPct}% Packet Loss · Peak Jitter {lj.PeakJitterMs} ms"
                    : $"60s Window: {lj.LossPct}% Packet Loss · Peak Jitter {lj.PeakJitterMs} ms";
                BannerLossAlert.SetResourceReference(Border.BackgroundProperty, lj.AlertActive ? "WarnBannerBgBrush" : "InsetBackgroundBrush");
                BannerLossAlert.SetResourceReference(Border.BorderBrushProperty, lj.AlertActive ? "WarnBannerBorderBrush" : "DividerBrush");
                TxtLossAlertBar.SetResourceReference(TextBlock.ForegroundProperty, lj.AlertActive ? "WarnBannerTextBrush" : "SuccessBrush");
            }
        }

        private string _suspectHogExe = "";

        private void ApplySimpleProUi(bool simple)
        {
            BtnSimpleProMode.Content = simple ? "Simple" : "Pro";
            var proVis = simple ? Visibility.Collapsed : Visibility.Visible;
            TabGame.Visibility = proVis;
            TabRules.Visibility = proVis;
            if (simple && (TabGame.IsChecked == true || TabRules.IsChecked == true))
            {
                TabMonitor.IsChecked = true;
            }
        }

        private void BtnSimpleProMode_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            s.SimpleUiMode = !s.SimpleUiMode;
            SettingsService.Instance.Save(notify: false);
            ApplySimpleProUi(s.SimpleUiMode);
            TxtFooterStatus.Text = s.SimpleUiMode ? "Simple Mode active — clean essentials view" : "Pro Mode active — all advanced tools visible";
        }

        private async void BtnCapSuspect_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_suspectHogExe)) return;
            var s = SettingsService.Instance.Current;
            if (!s.AppRules.TryGetValue(_suspectHogExe, out var rule))
            {
                rule = new AppNetworkRule { ExePath = _suspectHogExe, AppName = System.IO.Path.GetFileNameWithoutExtension(_suspectHogExe) };
                s.AppRules[_suspectHogExe] = rule;
            }
            rule.ThrottleKbps = 250;
            rule.UploadThrottleKbps = 128;
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: true);
            TxtFooterStatus.Text = $"Capped suspect hog {rule.AppName} to 250 KB/s";
        }

        private async void BtnAutopilotOptimize_Click(object sender, RoutedEventArgs e)
        {
            BtnAutopilotOptimize.IsEnabled = false;
            try
            {
                var s = SettingsService.Instance.Current;
                int beforeLoaded = App.CurrentApp?.LatestSnapshot.PingMs ?? 0;
                string beforeGrade = TxtHealthGradeBadge.Text.Split(' ')[0];

                TxtFooterStatus.Text = "Autopilot: Discovering Path MTU...";
                int mtu = await CfosPlusEngineService.DiscoverPathMtuAsync(s.PingTarget);
                TxtMtuStatus.Text = $"Discovered optimal Path MTU: {mtu} bytes";

                TxtFooterStatus.Text = "Autopilot: Running quick line calibration...";
                var cal = await LineCalibrationService.RunCalibrationAsync(s.PingTarget);
                if (cal.DownloadMbps > 0)
                {
                    s.CalibratedDownloadKbps = (int)Math.Round(cal.DownloadMbps * 1000);
                    s.CalibratedUploadKbps = (int)Math.Round(cal.UploadMbps * 1000);
                }
                s.AdaptiveBufferbloatEnabled = true;
                s.FavorPingMode = true;
                s.ForegroundBoostEnabled = true;
                if (WinDivertShaperService.IsDriverAvailable) s.WinDivertEnabled = true;

                int loadedMax = Math.Max(cal.LoadedDownloadPingMs, cal.LoadedUploadPingMs);
                int afterLoaded = loadedMax > 0 ? loadedMax : beforeLoaded;
                string afterGrade = string.IsNullOrWhiteSpace(cal.BufferbloatGrade) ? beforeGrade : cal.BufferbloatGrade;
                s.AutopilotBeforeLoadedPingMs = beforeLoaded;
                s.AutopilotAfterLoadedPingMs = afterLoaded;
                s.AutopilotBeforeGrade = beforeGrade;
                s.AutopilotAfterGrade = afterGrade;
                s.AutopilotLastGainSummary = CfosPlusEngineService.FormatAutopilotGainSummary(beforeLoaded, afterLoaded, beforeGrade, afterGrade);
                TxtAutopilotGain.Text = s.AutopilotLastGainSummary;
                BannerAutopilotGain.Visibility = Visibility.Visible;

                SettingsService.Instance.Save();
                await FirewallAndQosService.ApplyFavorPingCeilingAsync(s);
                TxtFooterStatus.Text = $"Autopilot ready: MTU {mtu} · Line {cal.DownloadMbps:0.#}/{cal.UploadMbps:0.#} Mbps · Bufferbloat Guard ON";
            }
            finally
            {
                BtnAutopilotOptimize.IsEnabled = true;
            }
        }

        private async void BtnPacketEnginePill_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            BtnPacketEnginePill.IsEnabled = false;
            try
            {
                if (!WinDivertShaperService.IsDriverAvailable)
                {
                    TxtFooterStatus.Text = "Downloading SHA-256 verified WinDivert 2.2 driver...";
                    var dl = await WinDivertShaperService.DownloadAndInstallDriverAsync();
                    TxtFooterStatus.Text = dl.Detail;
                    if (!dl.Ok) return;
                }
                s.WinDivertEnabled = !s.WinDivertEnabled;
                ChkWinDivertRx.IsChecked = s.WinDivertEnabled;
                SettingsService.Instance.Save();
                if (s.WinDivertEnabled) App.CurrentApp?.WinDivert.Start();
                else App.CurrentApp?.WinDivert.Stop();
                TxtFooterStatus.Text = s.WinDivertEnabled
                    ? "WinDivert ACK/SYN/DNS Fast-Lane armed!"
                    : "WinDivert Fast-Lane paused (Windows QoS active)";
            }
            finally
            {
                BtnPacketEnginePill.IsEnabled = true;
            }
        }

        private void BtnOnboardingSkip_Click(object sender, RoutedEventArgs e)
        {
            SettingsService.Instance.Current.HasCompletedOnboarding = true;
            SettingsService.Instance.Save(notify: false);
            BannerOnboarding.Visibility = Visibility.Collapsed;
        }

        private void BtnOnbSimple_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            s.SimpleUiMode = true;
            SettingsService.Instance.Save(notify: false);
            ApplySimpleProUi(true);
            TxtFooterStatus.Text = "Simple Mode selected — click Optimize & Finish next!";
        }

        private async void BtnOnboardingFinish_Click(object sender, RoutedEventArgs e)
        {
            SettingsService.Instance.Current.HasCompletedOnboarding = true;
            SettingsService.Instance.Save(notify: false);
            BannerOnboarding.Visibility = Visibility.Collapsed;
            await Task.Run(() => { });
            BtnAutopilotOptimize_Click(sender, e);
        }

        private async void BtnProbeRegions_Click(object sender, RoutedEventArgs e)
        {
            BtnProbeRegions.IsEnabled = false;
            TxtRegionEmpty.Text = "Probing EU, US East, Middle East & Asia...";
            TxtRegionEmpty.Visibility = Visibility.Visible;
            try
            {
                var results = await CfosPlusEngineService.ProbeGamingRegionsAsync();
                LstGamingRegions.ItemsSource = results;
                TxtRegionEmpty.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            finally
            {
                BtnProbeRegions.IsEnabled = true;
            }
        }

        private async void BtnRowQuickBoost_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string exe || string.IsNullOrWhiteSpace(exe)) return;
            var s = SettingsService.Instance.Current;
            if (!s.AppRules.TryGetValue(exe, out var rule))
            {
                rule = new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
                s.AppRules[exe] = rule;
            }
            rule.Action = NetRuleAction.Allow;
            rule.Priority = NetPriorityLevel.High;
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: true);
            TxtFooterStatus.Text = $"{rule.AppName}: Boosted to High DSCP Priority";
            _ = RefreshAppsListAsync();
        }

        private async void BtnRowQuickCap_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string exe || string.IsNullOrWhiteSpace(exe)) return;
            var s = SettingsService.Instance.Current;
            if (!s.AppRules.TryGetValue(exe, out var rule))
            {
                rule = new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
                s.AppRules[exe] = rule;
            }
            rule.Action = NetRuleAction.Allow;
            rule.ThrottleKbps = rule.ThrottleKbps == 250 ? 0 : 250;
            rule.UploadThrottleKbps = rule.ThrottleKbps > 0 ? 128 : 0;
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: true);
            TxtFooterStatus.Text = rule.ThrottleKbps > 0 ? $"{rule.AppName}: Capped to 250 KB/s" : $"{rule.AppName}: Speed cap removed";
            _ = RefreshAppsListAsync();
        }

        private async void BtnRowQuickLan_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string exe || string.IsNullOrWhiteSpace(exe)) return;
            var s = SettingsService.Instance.Current;
            if (!s.AppRules.TryGetValue(exe, out var rule))
            {
                rule = new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
                s.AppRules[exe] = rule;
            }
            bool wasLanOnly = rule.Action == NetRuleAction.Block && rule.Zone == NetZone.Internet;
            rule.Action = wasLanOnly ? NetRuleAction.Allow : NetRuleAction.Block;
            rule.Zone = wasLanOnly ? NetZone.Any : NetZone.Internet;
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: false);
            TxtFooterStatus.Text = wasLanOnly ? $"{rule.AppName}: Internet access restored" : $"{rule.AppName}: LAN-Only active (WAN blocked)";
            _ = RefreshAppsListAsync();
        }

        private async void BtnScenarioCard_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string tag || !Enum.TryParse<ShapingProfile>(tag == "Calls" ? "Streaming" : tag, out var profile)) return;
            var s = SettingsService.Instance.Current;
            if (tag == "Gaming") { s.FavorPingMode = true; s.ForegroundBoostEnabled = true; s.AdaptiveBufferbloatEnabled = true; }
            else if (tag == "Calls") { s.FavorPingMode = true; s.BurstGuardEnabled = true; ChkBurstGuardEnabled.IsChecked = true; }
            else if (tag == "MaxDownload") { s.FavorPingMode = false; s.AdaptiveBufferbloatEnabled = false; }
            await ShapingProfileService.ApplyProfileAndSyncAsync(s, profile);
            SettingsService.Instance.Save();
            TxtFooterStatus.Text = $"Scenario applied: {tag}";
        }

        private async void BtnSnoozeToggle_Click(object sender, RoutedEventArgs e)
        {
            await ToggleSnoozeMinutesAsync(15);
        }

        private async Task ToggleSnoozeMinutesAsync(int minutes)
        {
            var app = App.CurrentApp;
            if (app == null) return;
            var s = SettingsService.Instance.Current;
            if (app.RuleSnooze.IsActive)
            {
                app.RuleSnooze.Cancel(s);
                TxtFooterStatus.Text = "Rule Snooze ended — blocks, caps & schedules resumed";
            }
            else
            {
                app.RuleSnooze.Activate(s, minutes);
                TxtFooterStatus.Text = $"Rule Snooze active ({minutes}m) — blocks, caps & schedules paused";
            }
            SettingsService.Instance.Save();
            await FirewallAndQosService.SyncAllRulesAsync(s);
            BtnSnoozeToggle.Content = app.RuleSnooze.IsActive ? $"Snooze {app.RuleSnooze.GetRemainingLabel()}" : "Snooze";
            _ = RefreshAppsListAsync();
        }

        private async void BtnFocusToggle_Click(object sender, RoutedEventArgs e)
        {
            if (App.CurrentApp == null) return;
            await App.CurrentApp.ToggleFocusReserveAsync(30);
            var f = App.CurrentApp.FocusMode;
            BtnFocusToggle.Content = f.IsActive ? $"Focus {f.GetRemainingLabel()}" : "Focus";
            TxtFooterStatus.Text = f.IsActive ? "Timed Focus Reserve active (30m) — Gaming QoS locked" : "Focus Reserve ended";
        }

        private void RenderWatchdogUi()
        {
            var wd = App.CurrentApp?.GatewayWatchdog;
            if (wd == null) return;
            TxtWatchdogStatus.Text = $"Watchdog: {wd.LastDiagnosis}";
            string brushKey = wd.CurrentState switch
            {
                WatchdogState.LocalRouterLag => "WarnBannerTextBrush",
                WatchdogState.IspUpstreamIssue => "DangerBrush",
                _ => "SuccessBrush"
            };
            TxtWatchdogStatus.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        }

        private void RenderSpeedTestHistoryUi()
        {
            var recs = App.CurrentApp?.SpeedTestHistory.GetRecords().Take(6).ToList() ?? new List<SpeedTestRecord>();
            LstSpeedTestHistory.ItemsSource = recs;
            TxtEmptySpeedHistory.Visibility = recs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnClearSpeedHistory_Click(object sender, RoutedEventArgs e)
        {
            App.CurrentApp?.SpeedTestHistory.Clear();
            RenderSpeedTestHistoryUi();
        }

        private async void BtnMonitorHogCap_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not string exe || string.IsNullOrWhiteSpace(exe)) return;
            var s = SettingsService.Instance.Current;
            if (!s.AppRules.TryGetValue(exe, out var rule))
            {
                rule = new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
                s.AppRules[exe] = rule;
            }
            rule.Action = NetRuleAction.Allow;
            rule.ThrottleKbps = 250;
            rule.UploadThrottleKbps = 250;
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: true);
            TxtFooterStatus.Text = $"Capped {rule.AppName} to 250 KB/s";
        }

        private async void BtnMonitorHogBlock_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not string exe || string.IsNullOrWhiteSpace(exe)) return;
            var s = SettingsService.Instance.Current;
            if (!s.AppRules.TryGetValue(exe, out var rule))
            {
                rule = new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
                s.AppRules[exe] = rule;
            }
            rule.Action = rule.Action == NetRuleAction.Block ? NetRuleAction.Allow : NetRuleAction.Block;
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: false);
            TxtFooterStatus.Text = $"{rule.AppName}: {rule.Action}";
        }

        private void GraphGrid_MouseMove(object sender, MouseEventArgs e)
        {
            if (_lastDownHist.Length < 2) return;
            double w = GraphCanvas.ActualWidth > 10 ? GraphCanvas.ActualWidth : 580;
            double h = GraphCanvas.ActualHeight > 10 ? GraphCanvas.ActualHeight : 120;
            double x = Math.Clamp(e.GetPosition(GraphCanvas).X, 0, w);
            int idx = Math.Clamp((int)Math.Round((x / Math.Max(1, w)) * (_lastDownHist.Length - 1)), 0, _lastDownHist.Length - 1);
            int secAgo = (_lastDownHist.Length - 1) - idx;
            var unit = SettingsService.Instance.Current.RateUnitMode;
            MonitorCrosshair.X1 = x;
            MonitorCrosshair.X2 = x;
            MonitorCrosshair.Y2 = h;
            MonitorCrosshair.Visibility = Visibility.Visible;
            double dl = _lastDownHist[idx];
            double ul = idx < _lastUpHist.Length ? _lastUpHist[idx] : 0;
            int pg = idx < _lastPingHist.Length ? _lastPingHist[idx] : 0;
            TxtMonitorTooltip.Text = $"{(secAgo == 0 ? "Now" : $"-{secAgo}s")}  ·  ↓ {NetworkMonitorService.FormatSpeed(dl, unit)}  ·  ↑ {NetworkMonitorService.FormatSpeed(ul, unit)}  ·  {pg} ms";
            MonitorTooltipBox.Visibility = Visibility.Visible;
        }

        private void GraphGrid_MouseLeave(object sender, MouseEventArgs e)
        {
            MonitorCrosshair.Visibility = Visibility.Collapsed;
            MonitorTooltipBox.Visibility = Visibility.Collapsed;
        }

        private static PointCollection BuildAreaPoints(PointCollection linePts, double h)
        {
            var poly = new PointCollection();
            if (linePts.Count < 2) return poly;
            foreach (var p in linePts) poly.Add(p);
            poly.Add(new Point(linePts[^1].X, h - 2));
            poly.Add(new Point(linePts[0].X, h - 2));
            return poly;
        }

        private static PointCollection BuildPoints(IReadOnlyList<double> values, double w, double h, double maxVal)
        {
            var pts = new PointCollection();
            if (values.Count == 0) return pts;
            double step = values.Count > 1 ? w / (values.Count - 1) : w;
            for (int i = 0; i < values.Count; i++)
            {
                double x = i * step;
                double ratio = Math.Clamp(values[i] / maxVal, 0, 1);
                double y = h - 4 - ratio * (h - 10);
                pts.Add(new Point(x, y));
            }
            return pts;
        }

        // ==================== APPS & CONNECTIONS TREE + INFO VIEW ====================

        private void RefreshAppsList()
        {
            var latest = App.CurrentApp?.LatestApps;
            if (latest != null && latest.Count > 0)
            {
                _cachedApps = latest.ToList();
                BindFilteredApps(forceReorder: false);
                UpdateInfoViewDrawer();
                return;
            }
            _ = RefreshAppsListAsync();
        }

        private async Task RefreshAppsListAsync()
        {
            var s = SettingsService.Instance.Current;
            var rulesSnapshot = new Dictionary<string, AppNetworkRule>(s.AppRules, StringComparer.OrdinalIgnoreCase);
            var scanned = await Task.Run(() => NetworkMonitorService.GetActiveApps(rulesSnapshot, s.Quotas, s.Schedules));
            _cachedApps = scanned;
            BindFilteredApps(forceReorder: true);
            UpdateInfoViewDrawer();
        }

        private void AppsTreeScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (Math.Abs(e.VerticalChange) > 0.1) _lastAppsScrollUtc = DateTime.UtcNow;
        }

        private void BindFilteredApps(bool forceReorder = false)
        {
            string q = TxtAppFilter.Text?.Trim() ?? "";
            TxtAppPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;

            var unit = SettingsService.Instance.Current.RateUnitMode;
            var blockStyle = TryFindResource("DangerBtn") as Style;
            var allowStyle = TryFindResource("SecondaryBtn") as Style;
            var selectedBorder = TryFindResource("AccentBrush") as Brush ?? Brushes.DeepSkyBlue;
            var normalBorder = TryFindResource("DividerBrush") as Brush ?? Brushes.Transparent;
            var secondaryStroke = TryFindResource("TextSecondaryBrush") as Brush ?? Brushes.Gray;
            string txtBlock = LocalizationService.Get("Apps_Block");
            string txtAllow = LocalizationService.Get("Apps_Allow");

            bool onlyOnline = FltrAppsOnline.IsChecked == true;
            bool onlyListening = FltrAppsListening.IsChecked == true;
            bool onlyBlocked = FltrAppsBlocked.IsChecked == true;
            bool onlyBoosted = FltrAppsBoosted.IsChecked == true;
            bool onlyLanOnly = FltrAppsLanOnly.IsChecked == true;
            var curRules = SettingsService.Instance.Current.AppRules;
            string sortMode = (CmbAppSort?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Rate";

            IEnumerable<AppNetworkEntry> orderedApps = sortMode switch
            {
                "Session" => _cachedApps.OrderByDescending(a => a.SessionBytes).ThenBy(a => a.AppName, StringComparer.OrdinalIgnoreCase),
                "Name" => _cachedApps.OrderBy(a => a.AppName, StringComparer.OrdinalIgnoreCase),
                "Listen" => _cachedApps.OrderByDescending(a => a.Connections.Any(c => c.RawTcpState == 2)).ThenByDescending(a => a.TotalBytesPerSec),
                _ => _cachedApps
            };

            var blockedList = new List<(AppNetRowVm Row, List<ConnRowVm> Conns)>();
            var activeList = new List<(AppNetRowVm Row, List<ConnRowVm> Conns)>();

            foreach (var app in orderedApps)
            {
                if (onlyOnline && app.ProcessId == 0) continue;
                if (onlyListening && !app.Connections.Any(c => c.RawTcpState == 2)) continue;
                if (onlyBlocked && app.RuleAction != NetRuleAction.Block) continue;
                if (onlyBoosted && !(curRules.TryGetValue(app.ExePath, out var br) && br.Priority is (NetPriorityLevel.High or NetPriorityLevel.Highest))) continue;
                if (onlyLanOnly && !(curRules.TryGetValue(app.ExePath, out var lr) && lr.Action == NetRuleAction.Block && lr.Zone == NetZone.Internet)) continue;

                if (!string.IsNullOrEmpty(q) &&
                    !app.AppName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !app.ExePath.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !app.RemoteSample.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                    !app.Connections.Any(c => c.RemoteAddr.Contains(q, StringComparison.OrdinalIgnoreCase) || c.RemoteHost.Contains(q, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                bool blocked = app.RuleAction == NetRuleAction.Block;
                int tIdx = Array.IndexOf(ThrottlePresetsKbps, app.ThrottleKbps);
                if (tIdx < 0) tIdx = 0;

                var badges = new List<string>();
                if (blocked) badges.Add("[B]");
                if (app.ThrottleKbps > 0) badges.Add($"[L:{app.ThrottleKbps}K]");
                if (app.Priority != NetPriorityLevel.Normal) badges.Add($"[{app.Priority}]");
                if (app.HasQuota) badges.Add(app.QuotaTriggered ? "[Q!]" : "[Q]");
                if (app.HasSchedule) badges.Add("[S]");

                bool expanded = _expandedExes.Contains(app.ExePath);
                var connRows = expanded
                    ? app.Connections.Take(20).Select(c => new ConnRowVm
                    {
                        ConnectionKey = c.ConnectionKey,
                        ProtoZoneLabel = string.IsNullOrEmpty(c.GeoBadge)
                            ? $"{c.Protocol} · {(c.Zone == NetZone.LocalNetwork ? "LAN" : "Net")}"
                            : $"{c.Protocol} · {c.GeoBadge}",
                        RemoteLabel = c.RemotePort > 0
                            ? $"{(string.IsNullOrEmpty(c.RemoteHost) ? c.RemoteAddr : c.RemoteHost)}:{c.RemotePort}"
                            : $"Local :{c.LocalPort} ({c.TcpState})",
                        SpeedLabel = c.DownloadBytesPerSec + c.UploadBytesPerSec > 0
                            ? $"↓{NetworkMonitorService.FormatSpeed(c.DownloadBytesPerSec, unit)}"
                            : c.TcpState,
                        ListenBadgeVisibility = c.RawTcpState == 2 ? Visibility.Visible : Visibility.Collapsed
                    }).ToList()
                    : new List<ConnRowVm>();

                var vm = new AppNetRowVm
                {
                    AppName = app.AppName,
                    ExePath = app.ExePath,
                    AppIcon = AppIconCacheService.GetSmallIcon(app.ExePath),
                    DownBadge = $"↓ {NetworkMonitorService.FormatSpeed(app.DownloadBytesPerSec, unit)}",
                    UpBadge = $"↑ {NetworkMonitorService.FormatSpeed(app.UploadBytesPerSec, unit)}",
                    MetaText = string.IsNullOrEmpty(app.RemoteSample) ? $"{app.TcpConnections}T/{app.UdpSockets}U" : app.RemoteSample,
                    RuleBadges = string.Join(" ", badges),
                    BlockBtnText = blocked ? txtAllow : txtBlock,
                    BlockBtnStyle = blocked ? allowStyle : blockStyle,
                    RowBorderBrush = string.Equals(app.ExePath, _selectedAppExe, StringComparison.OrdinalIgnoreCase) ? selectedBorder : normalBorder,
                    ExpandAngle = expanded ? 90.0 : 0.0,
                    ExpandStrokeBrush = expanded ? selectedBorder : secondaryStroke,
                    ConnectionsVisibility = expanded && connRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed,
                    PriorityIndex = (int)app.Priority,
                    ThrottleIndex = tIdx
                };

                if (blocked) blockedList.Add((vm, connRows));
                else activeList.Add((vm, connRows));
            }

            bool pauseReorder = !forceReorder &&
                                (AppsTreeScroll.IsMouseOver ||
                                 _isAppDropdownOpen ||
                                 (DateTime.UtcNow - _lastAppsScrollUtc).TotalSeconds < 2.2);

            _syncingRows = true;
            try
            {
                SyncAppsCollection(_blockedAppsObs, blockedList, pauseReorder: forceReorder ? false : pauseReorder);
                SyncAppsCollection(_activeAppsObs, activeList, pauseReorder);
            }
            finally
            {
                _syncingRows = false;
            }

            PnlBlockedApps.Visibility = _blockedAppsObs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            TxtBlockedHeader.Text = $"{LocalizationService.Get("Apps_BlockedSection")} ({_blockedAppsObs.Count})";
            TxtEmptyApps.Visibility = _activeAppsObs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            int tcpCount = 0, udpCount = 0;
            foreach (var a in _cachedApps)
            {
                foreach (var c in a.Connections)
                {
                    if (string.Equals(c.Protocol, "UDP", StringComparison.OrdinalIgnoreCase)) udpCount++;
                    else tcpCount++;
                }
            }
            TxtAppsSocketSummary.Text = $"TCP: {tcpCount} · UDP: {udpCount}";
        }

        private static void SyncAppsCollection(
            ObservableCollection<AppNetRowVm> target,
            List<(AppNetRowVm Row, List<ConnRowVm> Conns)> desired,
            bool pauseReorder)
        {
            var desiredMap = new Dictionary<string, (AppNetRowVm Row, List<ConnRowVm> Conns)>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in desired) desiredMap[item.Row.ExePath] = item;

            if (pauseReorder)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var existing in target)
                {
                    if (desiredMap.TryGetValue(existing.ExePath, out var match))
                    {
                        ApplyRowValues(existing, match.Row, match.Conns);
                    }
                    seen.Add(existing.ExePath);
                }

                foreach (var item in desired)
                {
                    if (seen.Add(item.Row.ExePath))
                    {
                        item.Row.SyncConnections(item.Conns);
                        target.Add(item.Row);
                    }
                }
                return;
            }

            for (int i = target.Count - 1; i >= 0; i--)
            {
                if (!desiredMap.ContainsKey(target[i].ExePath))
                {
                    target.RemoveAt(i);
                }
            }

            for (int i = 0; i < desired.Count; i++)
            {
                var (src, conns) = desired[i];
                int curIdx = -1;
                for (int j = 0; j < target.Count; j++)
                {
                    if (string.Equals(target[j].ExePath, src.ExePath, StringComparison.OrdinalIgnoreCase))
                    {
                        curIdx = j;
                        break;
                    }
                }

                if (curIdx >= 0)
                {
                    var existing = target[curIdx];
                    ApplyRowValues(existing, src, conns);
                    if (curIdx != i) target.Move(curIdx, i);
                }
                else
                {
                    src.SyncConnections(conns);
                    target.Insert(i, src);
                }
            }
        }

        private static void ApplyRowValues(AppNetRowVm dst, AppNetRowVm src, List<ConnRowVm> conns)
        {
            dst.AppIcon ??= src.AppIcon;
            dst.DownBadge = src.DownBadge;
            dst.UpBadge = src.UpBadge;
            dst.MetaText = src.MetaText;
            dst.RuleBadges = src.RuleBadges;
            dst.BlockBtnText = src.BlockBtnText;
            dst.BlockBtnStyle = src.BlockBtnStyle;
            dst.RowBorderBrush = src.RowBorderBrush;
            dst.ExpandAngle = src.ExpandAngle;
            dst.ExpandStrokeBrush = src.ExpandStrokeBrush;
            dst.ConnectionsVisibility = src.ConnectionsVisibility;
            dst.PriorityIndex = src.PriorityIndex;
            dst.ThrottleIndex = src.ThrottleIndex;
            if (src.ConnectionsVisibility == Visibility.Visible)
                dst.SyncConnections(conns);
            else if (dst.Connections.Count > 0)
                dst.Connections.Clear();
        }

        private void UpdateInfoViewDrawer()
        {
            var unit = SettingsService.Instance.Current.RateUnitMode;
            if (string.IsNullOrEmpty(_selectedAppExe) && _cachedApps.Count > 0)
            {
                _selectedAppExe = _cachedApps[0].ExePath;
            }

            var app = _cachedApps.FirstOrDefault(a => string.Equals(a.ExePath, _selectedAppExe, StringComparison.OrdinalIgnoreCase));
            if (app == null)
            {
                TxtInfoAppTitle.Text = "Select an app";
                TxtInfoProps.Text = "No active entity selected.";
                PnlInfoSigner.Visibility = Visibility.Collapsed;
                PnlInfoConnProps.Visibility = Visibility.Collapsed;
                return;
            }

            var meta = NetworkMonitorService.GetAppMetadata(app.ExePath);
            string title = string.IsNullOrWhiteSpace(meta.ProductName) ? app.AppName : meta.ProductName;
            if (TxtInfoAppTitle.Text != title) TxtInfoAppTitle.Text = title;
            if (TxtInfoAppSub.Text != app.ExePath) TxtInfoAppSub.Text = app.ExePath;
            string zTag = $"Zone: {app.Zone}";
            if (TxtInfoZoneTag.Text != zTag) TxtInfoZoneTag.Text = zTag;

            var sig = SecurityAndDiagnosticsService.GetExecutableSignature(app.ExePath);
            PnlInfoSigner.Visibility = Visibility.Visible;
            TxtInfoSigner.Text = sig.BadgeText;
            TxtInfoSigner.SetResourceReference(TextBlock.ForegroundProperty, sig.IsTrusted ? "SuccessBrush" : "WarnBannerTextBrush");

            string propsText =
                $"Process: {app.AppName} (PID {app.ProcessId})\n" +
                $"Company: {(string.IsNullOrEmpty(meta.CompanyName) ? "Unknown" : meta.CompanyName)}\n" +
                $"Version: {(string.IsNullOrEmpty(meta.ProductVersion) ? "-" : meta.ProductVersion)}\n" +
                $"Sockets: {app.TcpConnections} TCP · {app.UdpSockets} UDP\n" +
                $"Session In/Out: ↓ {NetworkMonitorService.FormatBytes(app.SessionInBytes)} · ↑ {NetworkMonitorService.FormatBytes(app.SessionOutBytes)}";
            if (TxtInfoProps.Text != propsText) TxtInfoProps.Text = propsText;

            bool guardChecked = SettingsService.Instance.Current.AppRules.TryGetValue(app.ExePath, out var curRule) && curRule.EnforceHashGuard;
            _loading = true;
            ChkInfoHashGuard.IsChecked = guardChecked;
            _loading = false;

            string curZoneTag = (CmbInfoZone.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            string curDlTag = (CmbInfoDownloadLimit.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            string curUlTag = (CmbInfoUploadLimit.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            string targetDl = app.ThrottleKbps.ToString();
            string targetUl = app.UploadThrottleKbps.ToString();
            if (!string.Equals(curZoneTag, app.Zone.ToString(), StringComparison.OrdinalIgnoreCase) ||
                curDlTag != targetDl || curUlTag != targetUl)
            {
                _loading = true;
                SelectTag(CmbInfoZone, app.Zone.ToString());
                SelectTag(CmbInfoDownloadLimit, targetDl);
                SelectTag(CmbInfoUploadLimit, targetUl);
                _loading = false;
            }

            var conn = !string.IsNullOrEmpty(_selectedConnKey)
                ? app.Connections.FirstOrDefault(c => c.ConnectionKey == _selectedConnKey)
                : app.Connections.FirstOrDefault(c => c.RemotePort > 0);

            if (conn != null)
            {
                PnlInfoConnProps.Visibility = Visibility.Visible;
                TxtInfoConnProps.Text =
                    $"Connection: {conn.Protocol} ({conn.TcpState})\n" +
                    $"Local: {conn.LocalAddr}:{conn.LocalPort}\n" +
                    $"Remote: {conn.RemoteAddr}:{conn.RemotePort}\n" +
                    $"Host: {(string.IsNullOrEmpty(conn.RemoteHost) ? "Unresolved" : conn.RemoteHost)}\n" +
                    $"Service: {conn.PortDescription} · {conn.Zone}";
            }
            else
            {
                PnlInfoConnProps.Visibility = Visibility.Collapsed;
            }

            var (downHist, upHist) = NetworkMonitorService.GetAppHistory(app.ExePath);
            var appRing = App.CurrentApp?.CfosPlusEngine.GetAppHistory(app.ExePath) ?? (Array.Empty<double>(), Array.Empty<double>(), 0L);
            if (downHist.Count < 2 && appRing.DownHistory.Length >= 2)
            {
                downHist = appRing.DownHistory;
                upHist = appRing.UpHistory;
            }
            double sessionMb = appRing.SessionBytes / (1024.0 * 1024.0);
            TxtInfoChartTitle.Text = sessionMb >= 0.05 ? $"60s Traffic · {sessionMb:0.0} MB" : LocalizationService.Get("Info_TrafficChart");
            if (PanelApps.Visibility != Visibility.Visible) return;
            double w = InfoChartCanvas.ActualWidth > 10 ? InfoChartCanvas.ActualWidth : 240;
            double h = InfoChartCanvas.ActualHeight > 10 ? InfoChartCanvas.ActualHeight : 88;
            double peak = Math.Max(1024, Math.Max(downHist.DefaultIfEmpty(0).Max(), upHist.DefaultIfEmpty(0).Max()));
            TxtInfoChartPeak.Text = NetworkMonitorService.FormatSpeed(peak, unit);
            InfoLineDown.Points = BuildPoints(downHist, w, h, peak);
            InfoLineUp.Points = BuildPoints(upHist, w, h, peak);
        }

        private void AppCard_SelectClick(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is Button || e.OriginalSource is ComboBox) return;
            if (sender is FrameworkElement fe && fe.Tag is string exe)
            {
                _selectedAppExe = exe;
                _selectedConnKey = "";
                BindFilteredApps(forceReorder: false);
                UpdateInfoViewDrawer();
            }
        }

        private void ConnRow_SelectClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (sender is FrameworkElement fe && fe.Tag is string key)
            {
                _selectedConnKey = key;
                TxtInfoRdap.Visibility = Visibility.Collapsed;
                UpdateInfoViewDrawer();
            }
        }

        private void CtxAppInspect_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string exe)
            {
                _selectedAppExe = exe;
                _selectedConnKey = "";
                TxtInfoRdap.Visibility = Visibility.Collapsed;
                BindFilteredApps(forceReorder: false);
                UpdateInfoViewDrawer();
            }
        }

        private void CtxAppCopyPath_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string exe && !string.IsNullOrWhiteSpace(exe))
            {
                try { Clipboard.SetText(exe); TxtFooterStatus.Text = "Executable path copied"; } catch { }
            }
        }

        private void CtxAppOpenFolder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string exe && !string.IsNullOrWhiteSpace(exe))
            {
                try
                {
                    if (System.IO.File.Exists(exe))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"/select,\"{exe}\"") { UseShellExecute = true });
                }
                catch { }
            }
        }

        private async void CtxAppKillTcp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string exe)
            {
                var app = _cachedApps.FirstOrDefault(a => string.Equals(a.ExePath, exe, StringComparison.OrdinalIgnoreCase));
                if (app != null)
                {
                    int killed = await Task.Run(() => NetworkMonitorService.KillAppTcpConnections(app));
                    TxtFooterStatus.Text = $"Closed {killed} TCP socket(s) for {app.AppName}";
                    await RefreshAppsListAsync();
                }
            }
        }

        private ConnectionDetailItem? FindConnByKey(string key) =>
            _cachedApps.SelectMany(a => a.Connections).FirstOrDefault(c => c.ConnectionKey == key);

        private void CtxConnCopyRemote_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is string key)
            {
                var conn = FindConnByKey(key);
                if (conn != null)
                {
                    string endpoint = conn.RemotePort > 0 ? $"{conn.RemoteAddr}:{conn.RemotePort}" : $"Local :{conn.LocalPort}";
                    try { Clipboard.SetText(endpoint); TxtFooterStatus.Text = $"Copied {endpoint}"; } catch { }
                }
            }
        }

        private void CtxConnLookupRdap_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string key)
            {
                _selectedConnKey = key;
                UpdateInfoViewDrawer();
                BtnInfoLookupRdap_Click(sender, e);
            }
        }

        private void CtxConnBlockIp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem mi && mi.Tag is string key)
            {
                _selectedConnKey = key;
                UpdateInfoViewDrawer();
                BtnInfoBlockRemoteIp_Click(sender, e);
            }
        }

        private async void CtxConnPrioritizePort_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem mi || mi.Tag is not string key) return;
            var conn = _cachedApps.SelectMany(a => a.Connections).FirstOrDefault(c => c.ConnectionKey == key);
            if (conn == null || conn.RemotePort <= 0) return;
            var s = SettingsService.Instance.Current;
            s.PortPriorityRules.Add(new NetPortPresetRule
            {
                Name = $"{conn.AppName} {conn.Protocol}:{conn.RemotePort}",
                Protocol = conn.Protocol,
                PortSpec = conn.RemotePort.ToString(),
                Priority = NetPriorityLevel.High,
                Enabled = true
            });
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyPortPriorityRulesAsync(s);
            TxtFooterStatus.Text = $"Prioritized port {conn.Protocol}:{conn.RemotePort} (High DSCP)";
        }

        private async void CtxConnBlockPort_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not MenuItem mi || mi.Tag is not string key) return;
            var conn = _cachedApps.SelectMany(a => a.Connections).FirstOrDefault(c => c.ConnectionKey == key);
            if (conn == null || conn.RemotePort <= 0) return;
            var s = SettingsService.Instance.Current;
            var filter = new CustomFilterRule
            {
                Name = $"Block {conn.Protocol}:{conn.RemotePort}",
                Protocol = conn.Protocol,
                Ports = conn.RemotePort.ToString(),
                Action = NetRuleAction.Block,
                Enabled = true
            };
            s.CustomFilters.Add(filter);
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyFilterRuleAsync(filter, s);
            TxtFooterStatus.Text = $"Blocked port {conn.Protocol}:{conn.RemotePort}";
        }

        private async void BtnInfoLookupRdap_Click(object sender, RoutedEventArgs e)
        {
            var app = _cachedApps.FirstOrDefault(a => string.Equals(a.ExePath, _selectedAppExe, StringComparison.OrdinalIgnoreCase));
            var conn = (!string.IsNullOrEmpty(_selectedConnKey)
                ? app?.Connections.FirstOrDefault(c => c.ConnectionKey == _selectedConnKey)
                : app?.Connections.FirstOrDefault(c => c.RemotePort > 0));
            if (conn == null || string.IsNullOrEmpty(conn.RemoteAddr)) return;

            BtnInfoLookupRdap.IsEnabled = false;
            TxtInfoRdap.Visibility = Visibility.Visible;
            TxtInfoRdap.Text = $"Looking up {conn.RemoteAddr} via RDAP...";
            try
            {
                var info = await SecurityAndDiagnosticsService.LookupIpRdapAsync(conn.RemoteAddr);
                TxtInfoRdap.Text = $"Owner: {info.Summary}";
            }
            finally
            {
                BtnInfoLookupRdap.IsEnabled = true;
            }
        }

        private async void BtnInfoProbeEndpoint_Click(object sender, RoutedEventArgs e)
        {
            var app = _cachedApps.FirstOrDefault(a => string.Equals(a.ExePath, _selectedAppExe, StringComparison.OrdinalIgnoreCase));
            var conn = (!string.IsNullOrEmpty(_selectedConnKey)
                ? app?.Connections.FirstOrDefault(c => c.ConnectionKey == _selectedConnKey)
                : app?.Connections.FirstOrDefault(c => c.RemotePort > 0));
            if (conn == null || string.IsNullOrEmpty(conn.RemoteAddr)) return;

            BtnInfoProbeEndpoint.IsEnabled = false;
            TxtInfoRdap.Visibility = Visibility.Visible;
            TxtInfoRdap.Text = $"Probing 5x RTT to {conn.RemoteAddr}...";
            try
            {
                var res = await CfosPlusEngineService.ProbeEndpointAsync(conn.RemoteAddr);
                TxtInfoRdap.Text = res.Summary;
            }
            finally
            {
                BtnInfoProbeEndpoint.IsEnabled = true;
            }
        }

        private async void BtnInfoBlockRemoteIp_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            var app = _cachedApps.FirstOrDefault(a => string.Equals(a.ExePath, _selectedAppExe, StringComparison.OrdinalIgnoreCase));
            var conn = (!string.IsNullOrEmpty(_selectedConnKey)
                ? app?.Connections.FirstOrDefault(c => c.ConnectionKey == _selectedConnKey)
                : app?.Connections.FirstOrDefault(c => c.RemotePort > 0));
            if (conn == null || string.IsNullOrWhiteSpace(conn.RemoteAddr) || conn.RemoteAddr is "0.0.0.0" or "::" or "*")
            {
                TxtFooterStatus.Text = "Select an outbound remote IP first";
                return;
            }

            var s = SettingsService.Instance.Current;
            var rule = new CustomFilterRule
            {
                Name = $"Block IP {conn.RemoteAddr}",
                ExePattern = "*",
                IpRanges = conn.RemoteAddr,
                Action = NetRuleAction.Block,
                Direction = NetRuleDirection.Both,
                Enabled = true
            };
            s.CustomFilters.Insert(0, rule);
            SettingsService.Instance.Save(notify: false);
            bool ok = await FirewallAndQosService.ApplyFilterRuleAsync(rule, s);
            RefreshRulesLists();
            TxtFooterStatus.Text = ok ? $"Blocked IP {conn.RemoteAddr}" : "Block IP saved (Admin needed for FW rule)";
        }

        private void BtnExpandApp_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (sender is Button btn && btn.Tag is string exe)
            {
                if (!_expandedExes.Add(exe)) _expandedExes.Remove(exe);
                BindFilteredApps(forceReorder: false);
            }
        }

        private void BtnKillConn_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (!RequireUnlockedPin()) return;
            if (sender is not Button btn || btn.Tag is not string key) return;
            var conn = _cachedApps.SelectMany(a => a.Connections).FirstOrDefault(c => c.ConnectionKey == key);
            if (conn == null) return;
            bool ok = NetworkMonitorService.KillTcpConnection(conn);
            TxtFooterStatus.Text = ok ? $"Closed {conn.RemoteAddr}:{conn.RemotePort}" : "Kill requires elevation or connection already closed";
            _ = RefreshAppsListAsync();
        }

        private void BtnInfoKillAllTcp_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            var app = _cachedApps.FirstOrDefault(a => string.Equals(a.ExePath, _selectedAppExe, StringComparison.OrdinalIgnoreCase));
            if (app == null) return;
            int count = NetworkMonitorService.KillAppTcpConnections(app);
            TxtFooterStatus.Text = $"Killed {count} TCP connections for {app.AppName}";
            _ = RefreshAppsListAsync();
        }

        private async void CmbInfoZone_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || string.IsNullOrEmpty(_selectedAppExe) || !RequireUnlockedPin()) return;
            if (!Enum.TryParse<NetZone>((CmbInfoZone.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var zone)) return;

            var s = SettingsService.Instance.Current;
            s.AppRules.TryGetValue(_selectedAppExe, out var rule);
            rule ??= new AppNetworkRule { ExePath = _selectedAppExe, AppName = System.IO.Path.GetFileNameWithoutExtension(_selectedAppExe) };
            rule.Zone = zone;
            s.AppRules[_selectedAppExe] = rule;
            SettingsService.Instance.Save(notify: false);
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: false);
            UpdateInfoViewDrawer();
        }

        private async void CmbInfoSplitLimit_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || string.IsNullOrEmpty(_selectedAppExe) || !RequireUnlockedPin()) return;
            int.TryParse((CmbInfoDownloadLimit.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int dlKbps);
            int.TryParse((CmbInfoUploadLimit.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int ulKbps);

            var s = SettingsService.Instance.Current;
            s.AppRules.TryGetValue(_selectedAppExe, out var rule);
            rule ??= new AppNetworkRule { ExePath = _selectedAppExe, AppName = System.IO.Path.GetFileNameWithoutExtension(_selectedAppExe) };
            rule.ThrottleKbps = Math.Max(0, dlKbps);
            rule.UploadThrottleKbps = Math.Max(0, ulKbps);
            s.AppRules[_selectedAppExe] = rule;
            SettingsService.Instance.Save(notify: false);
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: true);
            TxtFooterStatus.Text = $"{rule.AppName}: DL {(dlKbps > 0 ? dlKbps + "K" : "∞")} · UL {(ulKbps > 0 ? ulKbps + "K" : "∞")}";
            _ = RefreshAppsListAsync();
        }

        private async void BtnInfoLanOnly_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_selectedAppExe) || !RequireUnlockedPin()) return;
            var s = SettingsService.Instance.Current;
            s.AppRules.TryGetValue(_selectedAppExe, out var rule);
            rule ??= new AppNetworkRule { ExePath = _selectedAppExe, AppName = System.IO.Path.GetFileNameWithoutExtension(_selectedAppExe) };
            bool isLanOnly = rule.Action == NetRuleAction.Block && rule.Zone == NetZone.Internet;
            if (isLanOnly)
            {
                rule.Action = NetRuleAction.Allow;
                rule.Zone = NetZone.Any;
            }
            else
            {
                rule.Action = NetRuleAction.Block;
                rule.Zone = NetZone.Internet;
            }
            if (await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: false))
            {
                s.AppRules[_selectedAppExe] = rule;
                SettingsService.Instance.Save();
                TxtFooterStatus.Text = isLanOnly
                    ? $"{rule.AppName}: Internet access restored"
                    : $"{rule.AppName}: LAN-Only active (WAN blocked)";
                _ = RefreshAppsListAsync();
            }
        }

        private void BtnInfoToStats_Click(object sender, RoutedEventArgs e)
        {
            TabStats.IsChecked = true;
            SubBtnTrafficStats.IsChecked = true;
        }

        private void BtnInfoToHistory_Click(object sender, RoutedEventArgs e)
        {
            TabStats.IsChecked = true;
            SubBtnConnHistory.IsChecked = true;
            TxtHistorySearch.Text = System.IO.Path.GetFileNameWithoutExtension(_selectedAppExe);
        }

        private void BtnInfoAddQuota_Click(object sender, RoutedEventArgs e)
        {
            TabRules.IsChecked = true;
            foreach (ComboBoxItem item in CmbQuotaApp.Items)
            {
                if (string.Equals(item.Tag?.ToString(), _selectedAppExe, StringComparison.OrdinalIgnoreCase))
                {
                    CmbQuotaApp.SelectedItem = item;
                    break;
                }
            }
        }

        // ==================== FILTERS, QUOTAS & SCHEDULER ====================

        private void RefreshRulesLists()
        {
            var s = SettingsService.Instance.Current;

            LstCustomFilters.ItemsSource = s.CustomFilters.Select(f => new RuleListRowVm
            {
                Id = f.Id,
                Title = $"{f.Name} · [{f.Action} · {f.Priority} · {f.Zone}]",
                Summary = $"Exe: {f.ExePattern} | Hosts/IP: {(string.IsNullOrEmpty(f.Domains) ? f.IpRanges : f.Domains + " " + f.IpRanges)} | Ports: {(string.IsNullOrEmpty(f.Ports) ? "Any" : f.Ports)} ({f.Protocol}){(f.DownloadLimitKbps > 0 ? $" · Cap {f.DownloadLimitKbps} KB/s" : "")}",
                ToggleText = f.Enabled ? "Disable" : "Enable"
            }).ToList();
            TxtEmptyFilters.Visibility = s.CustomFilters.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            LstQuotas.ItemsSource = s.Quotas.Select(q =>
            {
                double capBytes = Math.Max(1, q.LimitMb * 1024.0 * 1024.0);
                double pctBytes = q.LimitMb > 0 ? Math.Min(100, (q.UsedBytes / capBytes) * 100.0) : 0;
                double pctTime = q.LimitMinutes > 0 ? Math.Min(100, (q.UsedMinutes / q.LimitMinutes) * 100.0) : 0;
                string timeBadge = q.LimitMinutes > 0 ? $" · {q.UsedMinutes:0.0}/{q.LimitMinutes} min" : "";
                return new RuleListRowVm
                {
                    Id = q.Id,
                    Title = $"{q.TargetAppName} · {NetworkMonitorService.FormatBytes(q.UsedBytes)} / {q.LimitMb:0.#} MB{timeBadge}",
                    Summary = $"{q.Period} · Action on reach: {q.ActionOnReach} · {(q.Triggered ? "TRIGGERED" : "Tracking")}",
                    PercentUsed = Math.Max(pctBytes, pctTime)
                };
            }).ToList();
            TxtEmptyQuotas.Visibility = s.Quotas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            LstPortPriorities.ItemsSource = s.PortPriorityRules.Select(p => new RuleListRowVm
            {
                Id = p.Id,
                Title = $"{p.Name} · [{p.Priority} · {p.Protocol}]",
                Summary = $"Ports: {p.PortSpec}"
            }).ToList();
            TxtEmptyPorts.Visibility = s.PortPriorityRules.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            LstIpBlocklists.ItemsSource = s.IpBlocklists.Select(b => new RuleListRowVm
            {
                Id = b.Id,
                Title = $"{b.Name} · ({b.EntryCount} IP ranges)",
                Summary = b.FilePath,
                ToggleText = b.Enabled ? "Disable" : "Enable"
            }).ToList();
            TxtEmptyBlocklists.Visibility = s.IpBlocklists.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            LstSchedules.ItemsSource = s.Schedules.Select(sc => new RuleListRowVm
            {
                Id = sc.Id,
                Title = $"{sc.TargetAppName} ({sc.StartTime} - {sc.StopTime}) {(sc.ActiveNow ? "· ACTIVE" : "")}",
                Summary = $"Action: {sc.ActiveAction} {(sc.ActiveDownloadKbps > 0 ? sc.ActiveDownloadKbps + " KB/s" : "")} · Days: {sc.DaysCsv}",
                ToggleText = sc.Enabled ? "Pause" : "Resume"
            }).ToList();
            TxtEmptySchedules.Visibility = s.Schedules.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            SyncRuleTargetCombos();
        }

        private void SyncRuleTargetCombos()
        {
            string prevQ = (CmbQuotaApp.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            string prevS = (CmbSchedApp.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";

            var candidates = _cachedApps
                .Where(a => !string.IsNullOrEmpty(a.ExePath))
                .Select(a => (a.ExePath, a.AppName))
                .DistinctBy(x => x.ExePath, StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x.AppName)
                .ToList();

            CmbQuotaApp.Items.Clear();
            CmbSchedApp.Items.Clear();
            foreach (var c in candidates)
            {
                CmbQuotaApp.Items.Add(new ComboBoxItem { Tag = c.ExePath, Content = c.AppName });
                CmbSchedApp.Items.Add(new ComboBoxItem { Tag = c.ExePath, Content = c.AppName });
            }

            if (!string.IsNullOrEmpty(prevQ)) SelectTag(CmbQuotaApp, prevQ);
            else if (CmbQuotaApp.Items.Count > 0) CmbQuotaApp.SelectedIndex = 0;

            if (!string.IsNullOrEmpty(prevS)) SelectTag(CmbSchedApp, prevS);
            else if (CmbSchedApp.Items.Count > 0) CmbSchedApp.SelectedIndex = 0;
        }

        private async void BtnAddFilter_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            var rawTargets = (TxtFilterDomainsIps.Text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var domains = new List<string>();
            var ips = new List<string>();
            foreach (var t in rawTargets)
            {
                if (System.Net.IPAddress.TryParse(t.Split('/')[0], out _)) ips.Add(t);
                else domains.Add(t);
            }

            Enum.TryParse<NetRuleAction>((CmbFilterAction.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var act);
            Enum.TryParse<NetZone>((CmbFilterZone.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var zone);
            Enum.TryParse<NetPriorityLevel>((CmbFilterPrio.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var prio);
            int.TryParse(TxtFilterLimitKbps.Text?.Trim(), out int limitKbps);
            if (limitKbps < 0) limitKbps = 0;
            string proto = (CmbFilterProto.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Any";

            var s = SettingsService.Instance.Current;
            CustomFilterRule filter;
            if (!string.IsNullOrEmpty(_editingFilterId))
            {
                filter = s.CustomFilters.FirstOrDefault(x => x.Id == _editingFilterId) ?? new CustomFilterRule();
                filter.Name = string.IsNullOrWhiteSpace(TxtFilterName.Text) ? "Custom Filter" : TxtFilterName.Text.Trim();
                filter.ExePattern = string.IsNullOrWhiteSpace(TxtFilterExe.Text) ? "*" : TxtFilterExe.Text.Trim();
                filter.Domains = string.Join(",", domains);
                filter.IpRanges = string.Join(",", ips);
                filter.Ports = TxtFilterPorts.Text?.Trim() ?? "";
                filter.Protocol = proto;
                filter.Zone = zone;
                filter.Action = act;
                filter.Priority = prio;
                filter.DownloadLimitKbps = limitKbps;
                if (!s.CustomFilters.Contains(filter)) s.CustomFilters.Add(filter);
                CancelFilterEditUi();
            }
            else
            {
                filter = new CustomFilterRule
                {
                    Name = string.IsNullOrWhiteSpace(TxtFilterName.Text) ? "Custom Filter" : TxtFilterName.Text.Trim(),
                    ExePattern = string.IsNullOrWhiteSpace(TxtFilterExe.Text) ? "*" : TxtFilterExe.Text.Trim(),
                    Domains = string.Join(",", domains),
                    IpRanges = string.Join(",", ips),
                    Ports = TxtFilterPorts.Text?.Trim() ?? "",
                    Protocol = proto,
                    Zone = zone,
                    Action = act,
                    Priority = prio,
                    DownloadLimitKbps = limitKbps
                };
                s.CustomFilters.Add(filter);
            }
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
            await FirewallAndQosService.ApplyFilterRuleAsync(filter, s);
            TxtFooterStatus.Text = $"Filter applied: {filter.Name}";
        }

        private void BtnEditFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            var f = SettingsService.Instance.Current.CustomFilters.FirstOrDefault(x => x.Id == id);
            if (f == null) return;
            _editingFilterId = f.Id;
            TxtFilterName.Text = f.Name;
            TxtFilterExe.Text = f.ExePattern;
            TxtFilterDomainsIps.Text = string.Join(",", new[] { f.Domains, f.IpRanges }.Where(x => !string.IsNullOrWhiteSpace(x)));
            TxtFilterPorts.Text = f.Ports;
            SelectTag(CmbFilterAction, f.Action.ToString());
            SelectTag(CmbFilterZone, f.Zone.ToString());
            SelectTag(CmbFilterProto, f.Protocol);
            SelectTag(CmbFilterPrio, f.Priority.ToString());
            TxtFilterLimitKbps.Text = f.DownloadLimitKbps.ToString();
            BtnAddFilter.Content = "Save Filter";
            BtnCancelEditFilter.Visibility = Visibility.Visible;
        }

        private void BtnCancelEditFilter_Click(object sender, RoutedEventArgs e) => CancelFilterEditUi();

        private void CancelFilterEditUi()
        {
            _editingFilterId = null;
            BtnAddFilter.Content = "+ Add Filter Rule";
            BtnCancelEditFilter.Visibility = Visibility.Collapsed;
        }

        private void BtnMoveFilterUp_Click(object sender, RoutedEventArgs e) => MoveCustomFilter(sender, -1);
        private void BtnMoveFilterDown_Click(object sender, RoutedEventArgs e) => MoveCustomFilter(sender, +1);

        private void MoveCustomFilter(object sender, int delta)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            var list = SettingsService.Instance.Current.CustomFilters;
            int idx = list.FindIndex(x => x.Id == id);
            int next = idx + delta;
            if (idx < 0 || next < 0 || next >= list.Count) return;
            (list[idx], list[next]) = (list[next], list[idx]);
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
            TxtFooterStatus.Text = $"Moved filter '{list[next].Name}' {(delta < 0 ? "up" : "down")}";
        }

        private async void BtnPresetRule_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string preset) return;
            var s = SettingsService.Instance.Current;
            switch (preset)
            {
                case "Gaming":
                    s.PortPriorityRules.Add(new NetPortPresetRule { Name = "Gaming UDP Ports", Protocol = "UDP", PortSpec = "3074,25565,27000:27050", Priority = NetPriorityLevel.Highest });
                    SettingsService.Instance.Save(notify: false);
                    RefreshRulesLists();
                    await FirewallAndQosService.ApplyPortPriorityRulesAsync(s);
                    TxtFooterStatus.Text = "Added Gaming UDP priority rule";
                    break;
                case "Voip":
                    s.PortPriorityRules.Add(new NetPortPresetRule { Name = "Voice & Video Calls", Protocol = "UDP", PortSpec = "3478:3497,5060,50000:50050", Priority = NetPriorityLevel.High });
                    SettingsService.Instance.Save(notify: false);
                    RefreshRulesLists();
                    await FirewallAndQosService.ApplyPortPriorityRulesAsync(s);
                    TxtFooterStatus.Text = "Added Voice & Video Calls priority rule";
                    break;
                case "CapUpdates":
                    {
                        var f = new CustomFilterRule
                        {
                            Name = "Cap Windows Update",
                            ExePattern = "UsoClient.exe",
                            Action = NetRuleAction.Allow,
                            Priority = NetPriorityLevel.Lowest,
                            DownloadLimitKbps = 1024
                        };
                        s.CustomFilters.Add(f);
                        SettingsService.Instance.Save(notify: false);
                        RefreshRulesLists();
                        await FirewallAndQosService.ApplyFilterRuleAsync(f, s);
                        TxtFooterStatus.Text = "Capped Windows Update at 1 MB/s";
                        break;
                    }
                case "Telemetry":
                    {
                        var f = new CustomFilterRule
                        {
                            Name = "Block Telemetry Hosts",
                            ExePattern = "*",
                            Domains = "vortex.data.microsoft.com,telemetry.microsoft.com",
                            Protocol = "TCP",
                            Ports = "443",
                            Zone = NetZone.Internet,
                            Action = NetRuleAction.Block
                        };
                        s.CustomFilters.Add(f);
                        SettingsService.Instance.Save(notify: false);
                        RefreshRulesLists();
                        await FirewallAndQosService.ApplyFilterRuleAsync(f, s);
                        TxtFooterStatus.Text = "Added telemetry block filter";
                        break;
                    }
            }
        }

        private void BtnExportRules_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { FileName = $"CryoNet_Rules_{DateTime.Now:yyyyMMdd}.json", Filter = "JSON (*.json)|*.json" };
            if (dlg.ShowDialog() != true) return;
            var s = SettingsService.Instance.Current;
            var bundle = new { s.AppRules, s.CustomFilters, s.PortPriorityRules, s.Quotas, s.Schedules };
            System.IO.File.WriteAllText(dlg.FileName, System.Text.Json.JsonSerializer.Serialize(bundle, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            TxtFooterStatus.Text = "Exported firewall & QoS rules";
        }

        private async void BtnImportRules_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
            if (dlg.ShowDialog() != true) return;
            try
            {
                var loaded = System.Text.Json.JsonSerializer.Deserialize<NetSettings>(System.IO.File.ReadAllText(dlg.FileName));
                if (loaded == null) return;
                var s = SettingsService.Instance.Current;
                foreach (var kv in loaded.AppRules) s.AppRules[kv.Key] = kv.Value;
                if (loaded.CustomFilters.Count > 0) s.CustomFilters.AddRange(loaded.CustomFilters);
                if (loaded.PortPriorityRules.Count > 0) s.PortPriorityRules.AddRange(loaded.PortPriorityRules);
                if (loaded.Quotas.Count > 0) s.Quotas.AddRange(loaded.Quotas);
                if (loaded.Schedules.Count > 0) s.Schedules.AddRange(loaded.Schedules);
                SettingsService.Instance.Save(notify: false);
                RefreshRulesLists();
                await FirewallAndQosService.SyncAllRulesAsync(s);
                await FirewallAndQosService.ApplyPortPriorityRulesAsync(s);
                TxtFooterStatus.Text = "Imported & applied rules";
            }
            catch (Exception ex)
            {
                TxtFooterStatus.Text = $"Import error: {ex.Message}";
            }
        }

        private async void BtnToggleFilter_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            var s = SettingsService.Instance.Current;
            var f = s.CustomFilters.FirstOrDefault(x => x.Id == id);
            if (f == null) return;
            f.Enabled = !f.Enabled;
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
            await FirewallAndQosService.ApplyFilterRuleAsync(f, s);
        }

        private async void BtnDeleteFilter_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            var s = SettingsService.Instance.Current;
            var f = s.CustomFilters.FirstOrDefault(x => x.Id == id);
            if (f == null) return;
            f.Enabled = false;
            await FirewallAndQosService.ApplyFilterRuleAsync(f, s);
            s.CustomFilters.Remove(f);
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
        }

        private void BtnAddQuota_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || CmbQuotaApp.SelectedItem is not ComboBoxItem appItem) return;
            if (!double.TryParse(TxtQuotaMb.Text, out double mb) || mb < 0) mb = 500;
            if (!int.TryParse(TxtQuotaMins.Text, out int mins) || mins < 0) mins = 0;
            Enum.TryParse<QuotaPeriod>((CmbQuotaPeriod.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var period);
            Enum.TryParse<QuotaAction>((CmbQuotaAction.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var action);

            var s = SettingsService.Instance.Current;
            if (!string.IsNullOrEmpty(_editingQuotaId))
            {
                var q = s.Quotas.FirstOrDefault(x => x.Id == _editingQuotaId);
                if (q != null)
                {
                    q.TargetExePath = appItem.Tag?.ToString() ?? "";
                    q.TargetAppName = appItem.Content?.ToString() ?? "";
                    q.LimitMb = mb;
                    q.LimitMinutes = mins;
                    q.Period = period;
                    q.ActionOnReach = action;
                }
                CancelQuotaEditUi();
            }
            else
            {
                s.Quotas.Add(new QuotaRule
                {
                    TargetExePath = appItem.Tag?.ToString() ?? "",
                    TargetAppName = appItem.Content?.ToString() ?? "",
                    LimitMb = mb,
                    LimitMinutes = mins,
                    Period = period,
                    ActionOnReach = action
                });
            }
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
        }

        private void BtnEditQuota_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            var q = SettingsService.Instance.Current.Quotas.FirstOrDefault(x => x.Id == id);
            if (q == null) return;
            _editingQuotaId = q.Id;
            SelectTag(CmbQuotaApp, q.TargetExePath);
            TxtQuotaMb.Text = q.LimitMb.ToString("0.##");
            TxtQuotaMins.Text = q.LimitMinutes.ToString();
            SelectTag(CmbQuotaPeriod, q.Period.ToString());
            SelectTag(CmbQuotaAction, q.ActionOnReach.ToString());
            BtnAddQuota.Content = "Save Budget";
            BtnCancelEditQuota.Visibility = Visibility.Visible;
        }

        private void BtnCancelEditQuota_Click(object sender, RoutedEventArgs e) => CancelQuotaEditUi();

        private void CancelQuotaEditUi()
        {
            _editingQuotaId = null;
            BtnAddQuota.Content = "+ Add Budget";
            BtnCancelEditQuota.Visibility = Visibility.Collapsed;
        }

        private async void BtnAddPortPriority_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            string spec = TxtPortSpec.Text?.Trim() ?? "";
            if (string.IsNullOrEmpty(spec)) return;
            string proto = (CmbPortProto.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Any";
            Enum.TryParse<NetPriorityLevel>((CmbPortPrio.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var prio);

            var s = SettingsService.Instance.Current;
            s.PortPriorityRules.Add(new NetPortPresetRule
            {
                Name = string.IsNullOrWhiteSpace(TxtPortName.Text) ? $"Ports {spec}" : TxtPortName.Text.Trim(),
                Protocol = proto,
                PortSpec = spec,
                Priority = prio
            });
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
            await FirewallAndQosService.ApplyPortPriorityRulesAsync(s);
            TxtFooterStatus.Text = $"Port rule applied: {spec}";
        }

        private async void BtnSeedPortPresets_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            var s = SettingsService.Instance.Current;
            if (s.PortPriorityRules.Count == 0)
            {
                s.PortPriorityRules.Add(new NetPortPresetRule { Name = "DNS Lookups", Protocol = "UDP", PortSpec = "53,853", Priority = NetPriorityLevel.Highest });
                s.PortPriorityRules.Add(new NetPortPresetRule { Name = "VoIP / Discord / Teams", Protocol = "UDP", PortSpec = "3478:3497,50000:50050", Priority = NetPriorityLevel.High });
                s.PortPriorityRules.Add(new NetPortPresetRule { Name = "Steam / Source Games", Protocol = "UDP", PortSpec = "27000:27050", Priority = NetPriorityLevel.High });
                SettingsService.Instance.Save(notify: false);
                RefreshRulesLists();
                await FirewallAndQosService.ApplyPortPriorityRulesAsync(s);
                TxtFooterStatus.Text = "Seeded Gaming/VoIP/DNS port priorities";
            }
        }

        private async void BtnPresetProtocol_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string kind) return;
            var preset = kind switch
            {
                "voice" => new NetPortPresetRule { Name = "Voice / Discord (RT)", Protocol = "UDP", PortSpec = "3478:3497,50000:50099", Priority = NetPriorityLevel.Highest },
                "cloud" => new NetPortPresetRule { Name = "Cloud Gaming (GFN/Parsec)", Protocol = "UDP", PortSpec = "47998:48010,49003:49006", Priority = NetPriorityLevel.Highest },
                _ => new NetPortPresetRule { Name = "Bulk Downloads / P2P", Protocol = "Any", PortSpec = "6881:6999,51413", Priority = NetPriorityLevel.Lowest }
            };
            var s = SettingsService.Instance.Current;
            if (!s.PortPriorityRules.Any(p => p.Name.Equals(preset.Name, StringComparison.OrdinalIgnoreCase)))
            {
                s.PortPriorityRules.Add(preset);
                SettingsService.Instance.Save(notify: false);
                RefreshRulesLists();
                await FirewallAndQosService.ApplyPortPriorityRulesAsync(s);
                TxtFooterStatus.Text = $"Applied cFosSpeed protocol preset: {preset.Name}";
            }
            else
            {
                TxtFooterStatus.Text = $"Preset already active: {preset.Name}";
            }
        }

        private async void BtnDeletePortPriority_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            var s = SettingsService.Instance.Current;
            s.PortPriorityRules.RemoveAll(p => p.Id == id);
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
            await FirewallAndQosService.ApplyPortPriorityRulesAsync(s);
        }

        private async void BtnImportIpList_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            var dlg = new OpenFileDialog
            {
                Title = "Select ProtoWall / eMule ipfilter.dat File",
                Filter = "IP Blocklists (*.dat;*.p2p;*.txt)|*.dat;*.p2p;*.txt|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog() != true) return;

            var ranges = await Task.Run(() => IpBlocklistService.ParseFile(dlg.FileName));
            var src = new IpBlocklistSource
            {
                Name = System.IO.Path.GetFileName(dlg.FileName),
                FilePath = dlg.FileName,
                Enabled = true,
                EntryCount = ranges.Count
            };
            SettingsService.Instance.Current.IpBlocklists.Add(src);
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
            TxtFooterStatus.Text = $"Loaded {ranges.Count} IP ranges, applying firewall...";
            await IpBlocklistService.ApplyBlocklistToFirewallAsync(src);
            TxtFooterStatus.Text = $"IP Blocklist active: {src.Name} ({ranges.Count} ranges)";
        }

        private async void BtnToggleIpList_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            var src = SettingsService.Instance.Current.IpBlocklists.FirstOrDefault(b => b.Id == id);
            if (src == null) return;
            src.Enabled = !src.Enabled;
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
            await IpBlocklistService.ApplyBlocklistToFirewallAsync(src);
        }

        private async void BtnDeleteIpList_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            var s = SettingsService.Instance.Current;
            var src = s.IpBlocklists.FirstOrDefault(b => b.Id == id);
            if (src == null) return;
            src.Enabled = false;
            await IpBlocklistService.ApplyBlocklistToFirewallAsync(src);
            s.IpBlocklists.Remove(src);
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
        }

        private void BtnResetQuota_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            var q = SettingsService.Instance.Current.Quotas.FirstOrDefault(x => x.Id == id);
            if (q == null) return;
            q.UsedBytes = 0;
            q.Triggered = false;
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
        }

        private void BtnDeleteQuota_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            SettingsService.Instance.Current.Quotas.RemoveAll(x => x.Id == id);
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
        }

        private void BtnAddSchedule_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || CmbSchedApp.SelectedItem is not ComboBoxItem appItem) return;
            string tag = (CmbSchedAction.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Block";
            var s = SettingsService.Instance.Current;
            if (!string.IsNullOrEmpty(_editingScheduleId))
            {
                var sc = s.Schedules.FirstOrDefault(x => x.Id == _editingScheduleId);
                if (sc != null)
                {
                    sc.TargetExePath = appItem.Tag?.ToString() ?? "";
                    sc.TargetAppName = appItem.Content?.ToString() ?? "";
                    sc.StartTime = TxtSchedStart.Text?.Trim() ?? "22:00";
                    sc.StopTime = TxtSchedStop.Text?.Trim() ?? "06:00";
                    sc.ActiveAction = tag == "Block" ? NetRuleAction.Block : NetRuleAction.Allow;
                    sc.ActiveDownloadKbps = tag == "Limit250" ? 250 : tag == "Limit500" ? 500 : 0;
                }
                CancelScheduleEditUi();
            }
            else
            {
                s.Schedules.Add(new RuleScheduleEntry
                {
                    TargetExePath = appItem.Tag?.ToString() ?? "",
                    TargetAppName = appItem.Content?.ToString() ?? "",
                    StartTime = TxtSchedStart.Text?.Trim() ?? "22:00",
                    StopTime = TxtSchedStop.Text?.Trim() ?? "06:00",
                    ActiveAction = tag == "Block" ? NetRuleAction.Block : NetRuleAction.Allow,
                    ActiveDownloadKbps = tag == "Limit250" ? 250 : tag == "Limit500" ? 500 : 0
                });
            }
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
        }

        private void BtnEditSchedule_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            var sc = SettingsService.Instance.Current.Schedules.FirstOrDefault(x => x.Id == id);
            if (sc == null) return;
            _editingScheduleId = sc.Id;
            SelectTag(CmbSchedApp, sc.TargetExePath);
            TxtSchedStart.Text = sc.StartTime;
            TxtSchedStop.Text = sc.StopTime;
            string actTag = sc.ActiveAction == NetRuleAction.Block ? "Block" : sc.ActiveDownloadKbps >= 500 ? "Limit500" : "Limit250";
            SelectTag(CmbSchedAction, actTag);
            BtnAddSchedule.Content = "Save Schedule";
            BtnCancelEditSchedule.Visibility = Visibility.Visible;
        }

        private void BtnCancelEditSchedule_Click(object sender, RoutedEventArgs e) => CancelScheduleEditUi();

        private void CancelScheduleEditUi()
        {
            _editingScheduleId = null;
            BtnAddSchedule.Content = "+ Add Schedule";
            BtnCancelEditSchedule.Visibility = Visibility.Collapsed;
        }

        private void BtnToggleSchedule_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            var sc = SettingsService.Instance.Current.Schedules.FirstOrDefault(x => x.Id == id);
            if (sc == null) return;
            sc.Enabled = !sc.Enabled;
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
        }

        private void BtnDeleteSchedule_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string id) return;
            SettingsService.Instance.Current.Schedules.RemoveAll(x => x.Id == id);
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
        }

        // ==================== LONG-TERM STATS, HISTORY & REALTIME LOG ====================

        private StatsTimeRange CurrentStatsRange() =>
            RngToday.IsChecked == true ? StatsTimeRange.Today :
            RngMonth.IsChecked == true ? StatsTimeRange.ThisMonth :
            RngAll.IsChecked == true ? StatsTimeRange.AllTime : StatsTimeRange.Last24Hours;

        private StatsTrafficScope CurrentStatsScope()
        {
            string tag = (CmbStatsScope.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";
            return Enum.TryParse<StatsTrafficScope>(tag, out var sc) ? sc : StatsTrafficScope.All;
        }

        private void RenderStatsAndHistory()
        {
            var statsSvc = App.CurrentApp?.StatsService;
            if (statsSvc == null) return;

            var report = statsSvc.GetStatsReport(CurrentStatsRange(), CurrentStatsScope());
            long totalBoth = Math.Max(1, report.TotalIn + report.TotalOut);
            double dlRatio = (double)report.TotalIn / totalBoth;
            int dlPct = (int)Math.Round(dlRatio * 100.0);
            int ulPct = 100 - dlPct;
            TxtStatsSummaryTotals.Text = $"↓ {NetworkMonitorService.FormatBytes(report.TotalIn)} ({dlPct}%) · ↑ {NetworkMonitorService.FormatBytes(report.TotalOut)} ({ulPct}%)";
            ColDlShare.Width = new GridLength(Math.Max(0.05, dlRatio), GridUnitType.Star);
            ColUlShare.Width = new GridLength(Math.Max(0.05, 1.0 - dlRatio), GridUnitType.Star);

            StatsBarCanvas.Children.Clear();
            double cw = StatsBarCanvas.ActualWidth > 40 ? StatsBarCanvas.ActualWidth : 680;
            double ch = StatsBarCanvas.ActualHeight > 30 ? StatsBarCanvas.ActualHeight : 118;
            if (report.Buckets.Count > 0)
            {
                long maxBucket = Math.Max(1024, report.Buckets.Max(b => Math.Max(b.InternetInBytes + b.LocalInBytes, b.InternetOutBytes + b.LocalOutBytes)));
                var divBrush = TryFindResource("DividerBrush") as Brush ?? Brushes.Gray;
                var mutedBrush = TryFindResource("TextMutedBrush") as Brush ?? Brushes.Gray;
                var dlBrush = TryFindResource("DownloadBrush") as Brush ?? Brushes.DeepSkyBlue;
                var ulBrush = TryFindResource("UploadBrush") as Brush ?? Brushes.YellowGreen;

                double plotTop = 18;
                double plotBottom = ch - 18;
                double plotH = Math.Max(24, plotBottom - plotTop);

                foreach (double frac in new[] { 0.25, 0.5, 0.75 })
                {
                    double gy = plotBottom - frac * plotH;
                    var gl = new Line { X1 = 0, X2 = cw, Y1 = gy, Y2 = gy, Stroke = divBrush, StrokeThickness = 0.8, StrokeDashArray = new DoubleCollection { 3, 3 }, Opacity = 0.6 };
                    StatsBarCanvas.Children.Add(gl);
                }

                var peakLbl = new TextBlock { Text = $"Peak: {NetworkMonitorService.FormatBytes(maxBucket)}", Foreground = mutedBrush, FontSize = 9, FontFamily = new FontFamily("Consolas") };
                Canvas.SetLeft(peakLbl, 2);
                Canvas.SetTop(peakLbl, 1);
                StatsBarCanvas.Children.Add(peakLbl);

                int count = report.Buckets.Count;
                double slotW = cw / Math.Max(1, count);
                double barW = Math.Clamp(slotW * 0.24, 5, 18);
                double pairW = barW * 2 + 3;
                int labelStep = count > 14 ? Math.Max(1, count / 10) : 1;
                var range = CurrentStatsRange();

                for (int i = 0; i < count; i++)
                {
                    var b = report.Buckets[i];
                    long inB = CurrentStatsScope() switch { StatsTrafficScope.Internet => b.InternetInBytes, StatsTrafficScope.Local => b.LocalInBytes, _ => b.InternetInBytes + b.LocalInBytes };
                    long outB = CurrentStatsScope() switch { StatsTrafficScope.Internet => b.InternetOutBytes, StatsTrafficScope.Local => b.LocalOutBytes, _ => b.InternetOutBytes + b.LocalOutBytes };

                    double hIn = Math.Max(2, (inB / (double)maxBucket) * plotH);
                    double hOut = Math.Max(2, (outB / (double)maxBucket) * plotH);
                    double gx = i * slotW + Math.Max(2, (slotW - pairW) / 2.0);
                    string tLbl = b.HourKey.Length >= 13
                        ? (range is StatsTimeRange.Last24Hours or StatsTimeRange.Today ? $"{b.HourKey.Substring(11, 2)}:00" : b.HourKey.Substring(5, 5))
                        : b.HourKey;
                    string tipText = $"{tLbl}\n↓ {NetworkMonitorService.FormatBytes(inB)} · ↑ {NetworkMonitorService.FormatBytes(outB)}";

                    var rIn = new Rectangle { Width = barW, Height = hIn, Fill = dlBrush, RadiusX = 3, RadiusY = 3, ToolTip = tipText };
                    Canvas.SetLeft(rIn, gx);
                    Canvas.SetTop(rIn, plotBottom - hIn);
                    StatsBarCanvas.Children.Add(rIn);

                    var rOut = new Rectangle { Width = barW, Height = hOut, Fill = ulBrush, RadiusX = 3, RadiusY = 3, ToolTip = tipText };
                    Canvas.SetLeft(rOut, gx + barW + 3);
                    Canvas.SetTop(rOut, plotBottom - hOut);
                    StatsBarCanvas.Children.Add(rOut);

                    if (i % labelStep == 0)
                    {
                        var xLbl = new TextBlock { Text = tLbl, Foreground = mutedBrush, FontSize = 9.5, FontFamily = new FontFamily("Consolas") };
                        Canvas.SetLeft(xLbl, Math.Max(0, gx + pairW / 2.0 - 15));
                        Canvas.SetTop(xLbl, plotBottom + 2);
                        StatsBarCanvas.Children.Add(xLbl);
                    }
                }
            }

            var entityList = EntProtocols.IsChecked == true
                ? App.CurrentApp!.StatsService.GetProtocolBreakdown().Select(p => new EntityTrafficAggregate
                {
                    DisplayName = p.ProtocolGroup,
                    SubLabel = $"{p.SharePercent:0.0}% share",
                    DataInBytes = p.InboundBytes,
                    DataOutBytes = p.OutboundBytes
                }).ToList()
                : EntIps.IsChecked == true ? report.Ips : EntPorts.IsChecked == true ? report.Ports : report.Apps;
            var mappedEntities = entityList.Select(x => new StatsEntityRowVm
            {
                Name = x.DisplayName,
                SubLabel = x.SubLabel,
                InText = $"↓ {NetworkMonitorService.FormatBytes(x.DataInBytes)}",
                OutText = $"↑ {NetworkMonitorService.FormatBytes(x.DataOutBytes)}"
            }).ToList();
            LstStatsEntities.ItemsSource = mappedEntities;
            TxtEmptyStats.Visibility = mappedEntities.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            RenderConnHistory();
            RenderConnLog();
        }

        private void RenderConnHistory()
        {
            var statsSvc = App.CurrentApp?.StatsService;
            if (statsSvc == null) return;
            TxtHistoryPlaceholder.Visibility = string.IsNullOrEmpty(TxtHistorySearch.Text) ? Visibility.Visible : Visibility.Collapsed;
            var rows = statsSvc.GetHistorySnapshot(CurrentStatsRange(), TxtHistorySearch.Text);
            var mapped = rows.Take(100).Select(h => new ConnHistoryRowVm
            {
                Title = $"{h.AppName} → {h.RemoteAddr}:{h.RemotePort}",
                Subtitle = $"{h.Protocol} · {h.PortDescription} · {h.Zone}",
                DataText = $"↓ {NetworkMonitorService.FormatBytes(h.DataInBytes)} · ↑ {NetworkMonitorService.FormatBytes(h.DataOutBytes)}",
                TimeText = h.LastSeenUtc.ToLocalTime().ToString("MM-dd HH:mm:ss")
            }).ToList();
            LstConnHistory.ItemsSource = mapped;
            TxtEmptyHistory.Visibility = mapped.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RenderConnLog()
        {
            var statsSvc = App.CurrentApp?.StatsService;
            if (statsSvc == null) return;
            TxtLogPlaceholder.Visibility = string.IsNullOrEmpty(TxtLogSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
            var logs = statsSvc.GetLogsSnapshot(TxtLogSearch.Text);
            var mapped = logs.Take(100).Select(l => new ConnLogRowVm
            {
                TimeDisplay = l.TimeDisplay,
                EventLabel = l.EventType.ToString().ToUpperInvariant(),
                EventBg = l.EventType == ConnectionLogEventType.Blocked ? new SolidColorBrush(Color.FromRgb(0x7F, 0x1D, 0x1D))
                    : l.EventType == ConnectionLogEventType.QuotaHit ? new SolidColorBrush(Color.FromRgb(0x7C, 0x2D, 0x12))
                    : new SolidColorBrush(Color.FromRgb(0x1B, 0x4B, 0x2A)),
                EventFg = Brushes.White,
                AppName = l.AppName,
                Summary = $"{l.Protocol} {l.RemoteEndpoint} {(string.IsNullOrEmpty(l.RemoteHost) ? "" : "(" + l.RemoteHost + ")")} · {l.Details}"
            }).ToList();
            LstConnLog.ItemsSource = mapped;
            TxtEmptyLog.Visibility = mapped.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void StatsSub_Changed(object sender, RoutedEventArgs e)
        {
            if (SubPanelTrafficStats == null || SubPanelConnHistory == null || SubPanelConnLog == null || SubPanelHeatmap == null) return;
            SubPanelTrafficStats.Visibility = SubBtnTrafficStats.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            SubPanelConnHistory.Visibility = SubBtnConnHistory.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            SubPanelConnLog.Visibility = SubBtnConnLog.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            SubPanelHeatmap.Visibility = SubBtnHeatmap.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            if (SubBtnHeatmap.IsChecked == true) RenderHeatmapUi();
            else RenderStatsAndHistory();
        }

        private void RenderHeatmapUi()
        {
            var stats = App.CurrentApp?.StatsService;
            if (stats == null) return;
            var cells = stats.BuildWeeklyHeatmap(DateTime.Now).Select(c => new
            {
                c.TooltipText,
                CellBg = new SolidColorBrush(c.Intensity switch
                {
                    0 => Color.FromRgb(0x16, 0x20, 0x32),
                    1 => Color.FromRgb(0x1E, 0x3A, 0x5F),
                    2 => Color.FromRgb(0x02, 0x84, 0xC7),
                    3 => Color.FromRgb(0x0E, 0xA5, 0xE9),
                    _ => Color.FromRgb(0x38, 0xBD, 0xF8)
                })
            }).ToList();
            LstHeatmapCells.ItemsSource = cells;
            RefreshMicroDvrUi();
        }

        private void RefreshMicroDvrUi()
        {
            var incidents = App.CurrentApp?.LagMicroDvr.GetIncidents() ?? Array.Empty<IncidentSnapshot>();
            LstMicroDvrIncidents.ItemsSource = incidents;
            TxtEmptyIncidents.Visibility = incidents.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnClearIncidents_Click(object sender, RoutedEventArgs e)
        {
            App.CurrentApp?.LagMicroDvr.ClearIncidents();
            RefreshMicroDvrUi();
        }

        private void BtnCopyIncidentProof_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            var inc = App.CurrentApp?.LagMicroDvr.GetIncidents().FirstOrDefault(x => x.Id == id);
            if (inc == null) return;
            string summary = $"[CryoNet Micro-DVR {inc.TimeDisplay}] {inc.TriggerReason} | {inc.PathDisplay} | Top Hogs: {inc.TopHogsSummary}";
            try { Clipboard.SetText(summary); } catch { }
            TxtFooterStatus.Text = "Copied Micro-DVR incident proof to clipboard";
        }

        private void BtnExportIspReport_Click(object sender, RoutedEventArgs e)
        {
            ExportIspSupportReport();
        }

        private void ExportIspSupportReport()
        {
            var app = App.CurrentApp;
            if (app == null) return;
            var s = SettingsService.Instance.Current;
            var ov = TcpTuningAndAdapterService.GetAdapterOverview(s.SelectedAdapterId);
            string adapterSummary = $"{ov.Name} ({ov.Ipv4Address})";
            string html = IspSupportReportService.BuildHtmlReport(
                adapterSummary,
                app.GatewayWatchdog.LastDiagnosis,
                app.LagMicroDvr.GetIncidents(),
                app.GatewayWatchdog.GetEventsSnapshot(),
                app.SpeedTestHistory.GetRecords(),
                TxtVisualTraceResult.Text);

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "HTML Report (*.html)|*.html",
                FileName = $"CryoNet-ISP-Report-{DateTime.Now:yyyyMMdd-HHmm}.html"
            };
            if (dlg.ShowDialog() == true)
            {
                System.IO.File.WriteAllText(dlg.FileName, html);
                TxtFooterStatus.Text = $"Saved ISP Support Report: {System.IO.Path.GetFileName(dlg.FileName)}";
            }
        }

        private void StatsRange_Changed(object sender, RoutedEventArgs e) { if (!_loading) RenderStatsAndHistory(); }
        private void StatsEntity_Changed(object sender, RoutedEventArgs e) { if (!_loading) RenderStatsAndHistory(); }
        private void CmbStatsScope_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (!_loading) RenderStatsAndHistory(); }
        private void BtnRefreshStats_Click(object sender, RoutedEventArgs e) => RenderStatsAndHistory();

        private void BtnExportStatsCsv_Click(object sender, RoutedEventArgs e)
        {
            var stats = App.CurrentApp?.StatsService;
            if (stats == null) return;
            var dlg = new SaveFileDialog
            {
                Filter = "CSV Report (*.csv)|*.csv",
                FileName = $"CryoNet-Traffic-{DateTime.Now:yyyyMMdd}.csv"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                stats.ExportHourlyCsvReport(dlg.FileName, days: 7);
                TxtFooterStatus.Text = "Exported hourly traffic CSV report";
            }
            catch (Exception ex)
            {
                TxtFooterStatus.Text = $"CSV export error: {ex.Message}";
            }
        }
        private void BtnRefreshHistory_Click(object sender, RoutedEventArgs e) => RenderConnHistory();
        private void TxtHistorySearch_TextChanged(object sender, TextChangedEventArgs e) => RenderConnHistory();
        private void TxtLogSearch_TextChanged(object sender, TextChangedEventArgs e) => RenderConnLog();

        private void BtnToggleLogPause_Click(object sender, RoutedEventArgs e)
        {
            var svc = App.CurrentApp?.StatsService;
            if (svc == null) return;
            svc.IsLoggingEnabled = !svc.IsLoggingEnabled;
            BtnToggleLogPause.Content = svc.IsLoggingEnabled ? "Pause" : "Resume";
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            App.CurrentApp?.StatsService.ClearLogs();
            RenderConnLog();
        }

        private void BtnExportLogCsv_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                FileName = $"CryoNet_Log_{DateTime.Now:yyyyMMdd_HHmm}.csv",
                Filter = "CSV Files (*.csv)|*.csv"
            };
            if (dlg.ShowDialog() == true)
            {
                App.CurrentApp?.StatsService.ExportLogsCsv(dlg.FileName);
                TxtFooterStatus.Text = $"Exported log CSV";
            }
        }

        // ==================== TOOLBAR, GLOBAL LIMIT, PIN & REMOTE ADMIN ====================

        private void CmbUnits_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (Enum.TryParse<RateUnitMode>((CmbUnits.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var mode))
            {
                SettingsService.Instance.Current.RateUnitMode = mode;
                SettingsService.Instance.Save(notify: false);
                BindFilteredApps();
            }
        }

        private async void GlobalToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            if (!RequireUnlockedPin())
            {
                LoadSettingsUi();
                return;
            }
            var s = SettingsService.Instance.Current;
            s.GlobalBlockerEnabled = ChkBlockerOn.IsChecked == true;
            s.GlobalLimiterEnabled = ChkLimiterOn.IsChecked == true;
            s.GlobalPriorityEnabled = ChkPriorityOn.IsChecked == true;
            s.BlockerAskMode = ChkAskMode.IsChecked == true;
            SettingsService.Instance.Save(notify: false);
            await FirewallAndQosService.SyncAllRulesAsync(s);
            TxtFooterStatus.Text = "Global rule switches updated";
        }

        private async void CmbGlobalLimit_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (!RequireUnlockedPin()) return;
            if (int.TryParse((CmbGlobalLimit.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int kbps))
            {
                var s = SettingsService.Instance.Current;
                s.GlobalDownloadLimitKbps = kbps;
                SettingsService.Instance.Save(notify: false);
                await FirewallAndQosService.ApplyGlobalLimitAsync(kbps, s.GlobalLimiterEnabled);
                TxtFooterStatus.Text = kbps > 0 ? $"Global limit: {kbps} KB/s" : "Global limit: Unlimited";
            }
        }

        private void BtnPinLockBadge_Click(object sender, RoutedEventArgs e)
        {
            TabSettings.IsChecked = true;
            TxtNewPin.Focus();
        }

        private void BtnSetPin_Click(object sender, RoutedEventArgs e)
        {
            string pin = TxtNewPin.Text?.Trim() ?? "";
            if (string.IsNullOrEmpty(pin)) return;

            var s = SettingsService.Instance.Current;
            if (string.IsNullOrEmpty(s.PermissionsPinHash))
            {
                s.PermissionsPinHash = PermissionsPinService.HashPin(pin);
                _pinUnlocked = true;
                SettingsService.Instance.Save(notify: false);
                TxtFooterStatus.Text = "Permissions PIN configured";
            }
            else if (PermissionsPinService.VerifyPin(s, pin))
            {
                _pinUnlocked = !_pinUnlocked;
                TxtFooterStatus.Text = _pinUnlocked ? "PIN unlocked" : "PIN locked";
            }
            else
            {
                TxtFooterStatus.Text = "Incorrect PIN";
            }
            TxtNewPin.Clear();
            UpdatePinBadgeUi();
        }

        private void BtnClearPin_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            SettingsService.Instance.Current.PermissionsPinHash = "";
            _pinUnlocked = true;
            SettingsService.Instance.Save(notify: false);
            UpdatePinBadgeUi();
            TxtFooterStatus.Text = "Permissions PIN cleared";
        }

        private void RemoteAdminSetting_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            ApplyRemoteAdminFromUi();
        }

        private void BtnApplyRemoteApi_Click(object sender, RoutedEventArgs e) => ApplyRemoteAdminFromUi();

        private void ApplyRemoteAdminFromUi()
        {
            var s = SettingsService.Instance.Current;
            s.RemoteAdminEnabled = ChkRemoteAdmin.IsChecked == true;
            if (int.TryParse(TxtRemotePort.Text, out int port) && port >= 1024 && port <= 65535) s.RemoteAdminPort = port;
            s.RemoteAdminToken = TxtRemoteToken.Text?.Trim() ?? "";
            SettingsService.Instance.Save();
            UpdatePhoneSkinUrlLabel();
            var svc = App.CurrentApp?.RemoteAdmin;
            TxtFooterStatus.Text = s.RemoteAdminEnabled
                ? (svc?.IsRunning == true ? $"Remote API listening on :{s.RemoteAdminPort}" : $"Remote API error: {svc?.LastError}")
                : "Remote API stopped";
        }

        private async void BtnQueryRemoteHost_Click(object sender, RoutedEventArgs e)
        {
            TxtRemoteOutput.Visibility = Visibility.Visible;
            try
            {
                string json = await RemoteAdminService.FetchRemoteJsonAsync(TxtRemoteConnectUrl.Text, "/api/status", TxtRemoteToken.Text);
                TxtRemoteOutput.Text = json;
            }
            catch (Exception ex)
            {
                TxtRemoteOutput.Text = $"Error: {ex.Message}";
            }
        }

        // ==================== DNS, HOTSPOT & EXISTING HANDLERS ====================

        private void RenderDnsList()
        {
            var greenBorder = new SolidColorBrush(Color.FromRgb(0x3F, 0xAE, 0x5A));
            var subtleBorder = TryFindResource("DividerBrush") as Brush ?? Brushes.Transparent;

            var rows = new List<DnsRowVm>();
            foreach (var p in DnsService.Presets)
            {
                _dnsBenchmarks.TryGetValue(p.Id, out var bench);
                rows.Add(new DnsRowVm
                {
                    Id = p.Id,
                    Name = p.Name,
                    Summary = p.Summary,
                    BenchmarkText = bench != null ? bench.DisplaySummary : "",
                    BestVisibility = bench?.IsBest == true ? Visibility.Visible : Visibility.Collapsed,
                    RowBorderBrush = bench?.IsBest == true ? greenBorder : subtleBorder
                });
            }

            LstDnsPresets.ItemsSource = rows;
        }

        private async Task RefreshDohStatusAsync()
        {
            try
            {
                string primaryIp = SettingsService.Instance.Current.CustomDnsPrimary;
                if (string.IsNullOrWhiteSpace(primaryIp)) primaryIp = "1.1.1.1";
                bool active = await DnsService.IsDohActiveForIpAsync(primaryIp);
                TxtDohStatus.Text = active ? "DoH Encrypted ✓" : "Plaintext UDP 53";
                PillDohStatus.SetResourceReference(Border.BackgroundProperty, active ? "SuccessBannerBgBrush" : "WarnBannerBgBrush");
                PillDohStatus.SetResourceReference(Border.BorderBrushProperty, active ? "SuccessBannerBorderBrush" : "WarnBannerBorderBrush");
                TxtDohStatus.SetResourceReference(TextBlock.ForegroundProperty, active ? "SuccessBannerTextBrush" : "WarnBannerTextBrush");
            }
            catch { }
        }

        private async void BtnAutoBestDns_Click(object sender, RoutedEventArgs e)
        {
            BtnAutoBestDns.IsEnabled = false;
            TxtFooterStatus.Text = "Probing DNS servers to select fastest...";
            try
            {
                var (best, bestMs, all) = await DnsService.SelectFastestDnsAsync();
                _dnsBenchmarks.Clear();
                foreach (var r in all) _dnsBenchmarks[r.PresetId] = r;
                RenderDnsList();

                if (best == null)
                {
                    TxtFooterStatus.Text = "No reachable DNS presets responded";
                    return;
                }

                var adapters = NetworkMonitorService.GetAdapters();
                string selId = SettingsService.Instance.Current.SelectedAdapterId;
                var adapter = (!string.IsNullOrEmpty(selId) ? adapters.FirstOrDefault(a => a.Id == selId) : null)
                              ?? adapters.FirstOrDefault(a => a.IsUp);
                if (adapter == null)
                {
                    TxtFooterStatus.Text = "No active network adapter found";
                    return;
                }

                bool doh = ChkEnableDoh.IsChecked == true;
                bool ok = await Task.Run(() => DnsService.ApplyPreset(adapter.Name, best, doh));
                if (ok)
                {
                    var s = SettingsService.Instance.Current;
                    s.CustomDnsPrimary = best.Primary;
                    s.CustomDnsSecondary = best.Secondary;
                    SettingsService.Instance.Save(notify: false);
                    TxtCustomDnsPrimary.Text = best.Primary;
                    TxtCustomDnsSecondary.Text = best.Secondary;
                    await RefreshDohStatusAsync();
                    TxtFooterStatus.Text = $"Applied fastest DNS: {best.Name} ({bestMs} ms)";
                }
                else
                {
                    TxtFooterStatus.Text = $"Failed to apply {best.Name} (Admin required)";
                }
            }
            finally
            {
                BtnAutoBestDns.IsEnabled = true;
            }
        }

        private async void BtnCheckAllDns_Click(object sender, RoutedEventArgs e)
        {
            BtnCheckAllDns.IsEnabled = false;
            TxtFooterStatus.Text = "Benchmarking all DNS servers (5 probes)...";
            try
            {
                var results = await DnsService.CheckAllDnsAsync();
                _dnsBenchmarks.Clear();
                foreach (var r in results) _dnsBenchmarks[r.PresetId] = r;
                RenderDnsList();
                var best = results.FirstOrDefault(r => r.IsBest);
                TxtFooterStatus.Text = best != null
                    ? $"Fastest: {DnsService.Presets.First(p => p.Id == best.PresetId).Name} ({best.AvgMs} ms)"
                    : "DNS benchmark finished";
            }
            finally
            {
                BtnCheckAllDns.IsEnabled = true;
            }
        }

        private async void BtnTestDns_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            var preset = DnsService.Presets.FirstOrDefault(p => p.Id == id);
            if (preset == null) return;
            var res = await DnsService.CheckPresetLatencyAsync(preset, 5);
            _dnsBenchmarks[id] = res;
            RenderDnsList();
        }

        private void StartHotspotAutoRefreshTimer()
        {
            if (_hotspotAutoRefreshTimer == null)
            {
                _hotspotAutoRefreshTimer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(5)
                };
                _hotspotAutoRefreshTimer.Tick += async (_, _) =>
                {
                    if (_hotspotBusy || _hotspotLimitDropdownOpen || !IsVisible || WindowState == WindowState.Minimized || PanelHotspot.Visibility != Visibility.Visible || !_hotspotRunning) return;
                    _hotspotBusy = true;
                    try { await RefreshHotspotStateAsync(); }
                    catch { }
                    finally { _hotspotBusy = false; }
                };
            }
            if (!_hotspotAutoRefreshTimer.IsEnabled) _hotspotAutoRefreshTimer.Start();
        }

        public Task RefreshHotspotFromTrayAsync() => RefreshHotspotStateAsync();

        public void OpenAppsTab()
        {
            if (TabApps != null) TabApps.IsChecked = true;
        }

        private async Task RefreshHotspotStateAsync()
        {
            var st = await HotspotService.QueryStatusAsync();
            _hotspotRunning = st.IsRunning;
            var s = SettingsService.Instance.Current;
            int effectiveMax = Math.Min(Math.Clamp(s.HotspotMaxClients, 1, 12), Math.Max(1, st.MaxClientCount));

            HotspotDot.Fill = new SolidColorBrush(st.IsRunning ? Color.FromRgb(0x22, 0xC5, 0x5E) : Color.FromRgb(0x88, 0x88, 0x88));
            TxtHotspotState.Text = st.IsRunning
                ? $"Sharing · {st.Ssid} ({st.ClientCount}/{effectiveMax})"
                : "Hotspot Stopped";
            TxtHotspotMeta.Text = st.IsRunning
                ? $"Source: {st.SourceName} · Running {(int)st.Uptime.TotalMinutes} min"
                : "Share Ethernet, Wi-Fi, VPN, or USB tether + QR join";
            BtnToggleHotspot.Content = st.IsRunning
                ? LocalizationService.Get("Hs_Stop")
                : LocalizationService.Get("Hs_Start");
            BtnToggleHotspot.Style = TryFindResource(st.IsRunning ? "DangerBtn" : "PrimaryBtn") as Style;

            PnlSidebarHotspotPill.Visibility = st.IsRunning ? Visibility.Visible : Visibility.Collapsed;
            TxtSidebarHotspotCount.Text = $"{st.ClientCount}/{effectiveMax}";
            TxtSidebarHotspotCount.Visibility = ColSidebar.Width.Value <= 100 ? Visibility.Collapsed : Visibility.Visible;
            if (!st.IsRunning) _knownHotspotMacs.Clear();

            _lastWinrtClients = st.ConnectedClients;
            await RefreshHotspotClientsAsync(st.ConnectedClients, st.IsRunning);
            RefreshHotspotActivityUi();
            RefreshSavedHotspotDevicesUi();
        }

        private async Task RefreshHotspotClientsAsync(IReadOnlyList<(string Mac, string Host)>? winrtClients = null, bool? hotspotRunning = null)
        {
            var savedRules = SettingsService.Instance.Current.HotspotClients;
            var expiredRules = HotspotService.EnforceExpiredDeviceTimers(savedRules);
            if (expiredRules.Count > 0)
            {
                foreach (var exp in expiredRules) HotspotService.ApplyClientRule(exp);
                SettingsService.Instance.Save(notify: false);
                TxtFooterStatus.Text = $"{expiredRules.Count} device timer(s) expired — access blocked";
                App.CurrentApp?.ShowTrayNotification("CryoNet Hotspot", TxtFooterStatus.Text, isWarning: true);
            }

            var clients = await HotspotService.GetConnectedClientsAsync(savedRules, winrtClients ?? _lastWinrtClients);

            bool isRunning = hotspotRunning ?? _hotspotRunning;
            if (isRunning && clients.Count > 0)
            {
                var (newlyBlocked, newlyJoined) = HotspotService.ApplyJoinPolicies(clients, SettingsService.Instance.Current, _knownHotspotMacs);
                if (newlyBlocked.Count > 0)
                {
                    foreach (var br in newlyBlocked) HotspotService.ApplyClientRule(br);
                    SettingsService.Instance.Save(notify: false);
                    TxtFooterStatus.Text = $"Guest Guard / Max limit auto-blocked: {string.Join(", ", newlyJoined)}";
                    App.CurrentApp?.ShowTrayNotification("CryoNet Hotspot Guard", TxtFooterStatus.Text, isWarning: true);
                }
                else if (newlyJoined.Count > 0)
                {
                    TxtFooterStatus.Text = $"Hotspot device joined: {string.Join(", ", newlyJoined)}";
                    App.CurrentApp?.ShowTrayNotification("CryoNet Hotspot", TxtFooterStatus.Text);
                }
            }
            if (isRunning && clients.Count > 0)
            {
                HotspotForwardShaper.Instance.ApplyClientLimits(
                    savedRules,
                    clients.Select(c => c.IpAddress),
                    SettingsService.Instance.Current.HotspotGlobalCapKbps);
            }
            else if (!isRunning)
            {
                HotspotForwardShaper.Instance.Stop();
            }
            UpdateShaperStatusBadge(isRunning);

            var trafficMap = HotspotForwardShaper.Instance.GetDeviceTrafficSnapshot();
            var quotaExceeded = isRunning ? HotspotService.EnforceDeviceDataQuotas(savedRules, trafficMap) : new List<HotspotClientRule>();
            if (quotaExceeded.Count > 0)
            {
                foreach (var q in quotaExceeded) HotspotService.ApplyClientRule(q);
                HotspotForwardShaper.Instance.ApplyClientLimits(savedRules, clients.Select(c => c.IpAddress), SettingsService.Instance.Current.HotspotGlobalCapKbps);
                SettingsService.Instance.Save(notify: false);
                TxtFooterStatus.Text = $"{quotaExceeded.Count} device(s) hit data quota — access blocked";
                App.CurrentApp?.ShowTrayNotification("CryoNet Hotspot Quota", TxtFooterStatus.Text, isWarning: true);
                foreach (var q in quotaExceeded)
                {
                    var match = clients.FirstOrDefault(c => c.IpAddress == q.IpAddress);
                    if (match != null) match.InternetAllowed = false;
                }
            }
            long sumDl = 0, sumUl = 0, sumTotal = 0;
            foreach (var v in trafficMap.Values)
            {
                sumDl += v.DlBps;
                sumUl += v.UlBps;
                sumTotal += v.SessionTotalBytes;
            }
            if (isRunning && (sumDl > 0 || sumUl > 0 || sumTotal > 0))
            {
                TxtHotspotTotalTraffic.Text = $"↓ {FormatBytesRate(sumDl)}  ↑ {FormatBytesRate(sumUl)} · Session {FormatTotalBytes(sumTotal)}";
                TxtHotspotTotalTraffic.Visibility = Visibility.Visible;
                BtnResetHotspotStats.Visibility = Visibility.Visible;
            }
            else
            {
                TxtHotspotTotalTraffic.Visibility = Visibility.Collapsed;
                BtnResetHotspotStats.Visibility = Visibility.Collapsed;
            }

            TxtNoClients.Visibility = clients.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _loadingHotspotClients = true;
            try
            {
                _hotspotClientKeyMap.Clear();
                DateTime nowUtc = DateTime.UtcNow;
                LstHotspotClients.ItemsSource = clients.Select(c =>
                {
                    string normMac = LanGuardAndDnsTailService.NormalizeMac(c.MacAddress);
                    string ruleKey = normMac.Length == 12 ? normMac : c.IpAddress;
                    _hotspotClientKeyMap[ruleKey] = (c.MacAddress, c.IpAddress);

                    var rule = HotspotService.FindClientRule(savedRules, c.MacAddress, c.IpAddress);
                    if (rule != null && !string.IsNullOrWhiteSpace(c.IpAddress) && c.IpAddress != "Connected" && rule.IpAddress != c.IpAddress)
                    {
                        rule.IpAddress = c.IpAddress;
                        if (string.IsNullOrWhiteSpace(rule.MacAddress)) rule.MacAddress = c.MacAddress;
                    }

                    bool hasCustom = !string.IsNullOrWhiteSpace(rule?.CustomName);
                    bool hasHost = !string.IsNullOrWhiteSpace(c.HostName)
                        && !c.HostName.Equals(c.IpAddress, StringComparison.OrdinalIgnoreCase)
                        && !c.HostName.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
                        && !c.HostName.Equals("Connected", StringComparison.OrdinalIgnoreCase);
                    bool hasKnownVendor = !string.IsNullOrWhiteSpace(c.Vendor)
                        && !c.Vendor.Equals("Connected Device", StringComparison.OrdinalIgnoreCase)
                        && !c.Vendor.Equals("Unknown", StringComparison.OrdinalIgnoreCase);

                    string baseTitle = hasHost
                        ? (hasKnownVendor ? $"{c.HostName} · {c.Vendor}" : c.HostName)
                        : (hasKnownVendor ? c.Vendor : (HotspotService.IsRandomizedMac(c.MacAddress) ? "Mobile / Private MAC" : "Connected Device"));
                    string title = hasCustom ? $"{rule!.CustomName} ({baseTitle})" : baseTitle;

                    int dlKbps = rule?.DownloadLimitKbps ?? 0;
                    int ulKbps = rule?.UploadLimitKbps ?? 0;
                    string capSuffix = "";
                    if (dlKbps > 0 || ulKbps > 0)
                    {
                        capSuffix = dlKbps == ulKbps
                            ? $" · Cap {dlKbps / 1000.0:0.##} Mbps"
                            : $" · Cap ↓{dlKbps / 1000.0:0.##}/↑{ulKbps / 1000.0:0.##} Mbps";
                    }

                    bool isPreset = dlKbps == ulKbps && (dlKbps is 0 or 1000 or 2000 or 5000 or 10000 or 25000 or 50000);
                    string limitTag = isPreset ? dlKbps.ToString() : "-1";

                    string timerText = "⏱";
                    string timerTip = "Cycle timed access (15m / 30m / 1h / Off)";
                    bool timerActive = false;
                    if (rule?.AccessExpiresUtc is DateTime exp && exp > nowUtc)
                    {
                        int mins = Math.Max(1, (int)Math.Ceiling((exp - nowUtc).TotalMinutes));
                        timerText = $"⏱ {mins}m";
                        timerTip = $"Timed access: {mins} min remaining (click to cycle)";
                        timerActive = true;
                    }

                    long qMb = rule?.SessionQuotaMb ?? 0;
                    string quotaText = qMb switch
                    {
                        >= 1000 => $"{qMb / 1000}G",
                        > 0 => $"{qMb}M",
                        _ => "∞"
                    };
                    bool quotaActive = qMb > 0;
                    long usedBytes = trafficMap.TryGetValue(c.IpAddress, out var tfQ) ? tfQ.SessionTotalBytes : 0;
                    string quotaTip = quotaActive
                        ? $"Session quota: {(qMb >= 1000 ? $"{qMb / 1000} GB" : $"{qMb} MB")} ({FormatTotalBytes(usedBytes)} used)"
                        : "Cycle session data quota (500 MB / 1 GB / 5 GB / Off)";

                    string trafficText = "";
                    Visibility trafficVis = Visibility.Collapsed;
                    if (trafficMap.TryGetValue(c.IpAddress, out var tf) && (tf.DlBps > 0 || tf.UlBps > 0 || tf.SessionTotalBytes > 0))
                    {
                        trafficText = $"↓ {FormatBytesRate(tf.DlBps)}  ↑ {FormatBytesRate(tf.UlBps)} · Session {FormatTotalBytes(tf.SessionTotalBytes)}";
                        trafficVis = Visibility.Visible;
                    }

                    return new HotspotClientRowVm
                    {
                        RuleKey = ruleKey,
                        IpAddress = c.IpAddress,
                        MacAddress = c.MacAddress,
                        Vendor = title,
                        EndpointLabel = $"{c.IpAddress} · {c.MacAddress}{capSuffix}",
                        TrafficLabel = trafficText,
                        TrafficVisibility = trafficVis,
                        InternetBtnText = c.InternetAllowed ? "Internet: ON" : "Blocked",
                        GamingBtnText = c.GamingMode ? "Gaming: ON" : "Gaming: OFF",
                        TimerBtnText = timerText,
                        TimerToolTip = timerTip,
                        IsTimerActive = timerActive,
                        QuotaBtnText = quotaText,
                        QuotaToolTip = quotaTip,
                        IsQuotaActive = quotaActive,
                        LimitKbps = limitTag
                    };
                }).ToList();
            }
            finally
            {
                _loadingHotspotClients = false;
            }
        }

        private void UpdateShaperStatusBadge(bool hotspotRunning)
        {
            var shaper = HotspotForwardShaper.Instance;
            if (!hotspotRunning)
            {
                TxtShaperBadge.Text = "Shaper: Idle";
                TxtShaperBadge.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
                PnlShaperBadge.Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
                PnlShaperBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
                return;
            }
            if (shaper.IsRunning && shaper.HasActiveLimits)
            {
                TxtShaperBadge.Text = "Shaper: Active";
                TxtShaperBadge.Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80));
                PnlShaperBadge.Background = new SolidColorBrush(Color.FromRgb(0x14, 0x33, 0x22));
                PnlShaperBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
            }
            else if (shaper.IsRunning)
            {
                TxtShaperBadge.Text = "Shaper: Monitoring";
                TxtShaperBadge.Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
                PnlShaperBadge.Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x29, 0x3A));
                PnlShaperBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7));
            }
            else if (!FirewallAndQosService.IsElevated() && shaper.HasActiveLimits)
            {
                TxtShaperBadge.Text = "Shaper: Needs Admin";
                TxtShaperBadge.Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
                PnlShaperBadge.Background = new SolidColorBrush(Color.FromRgb(0x3B, 0x28, 0x10));
                PnlShaperBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x06));
            }
            else
            {
                TxtShaperBadge.Text = WinDivertShaperService.IsDriverAvailable ? "Shaper: Ready" : "Shaper: No Driver";
                TxtShaperBadge.Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
                PnlShaperBadge.Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
                PnlShaperBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            }
        }

        private static string FormatBytesRate(long bps)
        {
            if (bps < 1024) return $"{bps} B/s";
            if (bps < 1024 * 1024) return $"{bps / 1024.0:F0} KB/s";
            return $"{bps / (1024.0 * 1024.0):F2} MB/s";
        }

        private static string FormatTotalBytes(long bytes)
        {
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F0} KB";
            if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):F1} MB";
            return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
        }

        private void RefreshHotspotQr()
        {
            try
            {
                ImgHotspotQr.Source = HotspotService.RenderWifiQrBitmap(TxtHotspotSsid.Text, TxtHotspotPassword.Text);
            }
            catch { }
        }

        private async void BtnToggleHotspot_Click(object sender, RoutedEventArgs e)
        {
            _hotspotBusy = true;
            BtnToggleHotspot.IsEnabled = false;
            BtnRepairIcs.IsEnabled = false;
            bool stopping = _hotspotRunning;
            HotspotDot.Fill = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
            TxtHotspotState.Text = stopping ? "Turning off Hotspot..." : "Starting Hotspot...";
            BtnToggleHotspot.Content = stopping ? "Stopping..." : "Starting...";
            TxtHotspotProgressStep.Text = stopping
                ? "Preparing hotspot shutdown..."
                : "Preparing hotspot configuration...";
            TxtHotspotProgressNext.Text = stopping
                ? "Preparing: Stop Wi-Fi Direct access point"
                : "Preparing: Validate internet connection & SSID";
            PnlHotspotProgress.Visibility = Visibility.Visible;

            void OnProgress(string payload)
            {
                var parts = payload.Split('|', 2);
                string step = parts[0].Trim();
                string next = parts.Length > 1 ? parts[1].Trim() : "";
                Dispatcher.InvokeAsync(() =>
                {
                    if (!string.IsNullOrWhiteSpace(step)) TxtHotspotProgressStep.Text = step;
                    TxtHotspotProgressNext.Text = next;
                });
            }

            try
            {
                if (stopping)
                {
                    await HotspotService.StopHotspotAsync(OnProgress);
                    TxtFooterStatus.Text = "Hotspot stopped";
                }
                else
                {
                    var s = SettingsService.Instance.Current;
                    var (ok, msg) = await HotspotService.StartHotspotAsync(
                        s.HotspotSsid,
                        s.HotspotPassword,
                        s.HotspotBand,
                        s.HotspotDnsId,
                        s.HotspotAdBlockEnabled,
                        OnProgress);
                    TxtFooterStatus.Text = msg;
                    if (!ok) MessageBox.Show(this, msg, "CryoNet Hotspot", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                await RefreshHotspotStateAsync();
            }
            finally
            {
                PnlHotspotProgress.Visibility = Visibility.Collapsed;
                BtnRepairIcs.IsEnabled = true;
                BtnToggleHotspot.IsEnabled = true;
                _hotspotBusy = false;
            }
        }

        private void HotspotField_Changed(object sender, TextChangedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            s.HotspotSsid = TxtHotspotSsid.Text;
            s.HotspotPassword = TxtHotspotPassword.Text;
            if (PwdHotspotPassword.Password != s.HotspotPassword)
                PwdHotspotPassword.Password = s.HotspotPassword;
            SettingsService.Instance.Save(notify: false);
            RefreshHotspotQr();
        }

        private void HotspotPwd_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading || _hotspotPwdVisible) return;
            var s = SettingsService.Instance.Current;
            s.HotspotPassword = PwdHotspotPassword.Password;
            if (TxtHotspotPassword.Text != s.HotspotPassword)
                TxtHotspotPassword.Text = s.HotspotPassword;
            SettingsService.Instance.Save(notify: false);
            RefreshHotspotQr();
        }

        private void BtnToggleHotspotPwd_Click(object sender, RoutedEventArgs e)
        {
            _hotspotPwdVisible = !_hotspotPwdVisible;
            if (_hotspotPwdVisible)
            {
                TxtHotspotPassword.Text = PwdHotspotPassword.Password;
                PwdHotspotPassword.Visibility = Visibility.Collapsed;
                TxtHotspotPassword.Visibility = Visibility.Visible;
                IconHotspotPwdEye.Data = System.Windows.Media.Geometry.Parse(
                    "M11.83,9L15,12.16C15,12.11 15,12.05 15,12A3,3 0 0,0 12,9C11.94,9 11.89,9 11.83,9M7.53,9.8L9.08,11.35C9.03,11.56 9,11.77 9,12A3,3 0 0,0 12,15C12.22,15 12.44,14.97 12.65,14.92L14.2,16.47C13.53,16.8 12.79,17 12,17A5,5 0 0,1 7,12C7,11.21 7.2,10.47 7.53,9.8M2,4.27L4.28,6.55L4.73,7C3.08,8.3 1.78,10 1,12C2.73,16.39 7,19.5 12,19.5C13.55,19.5 15.03,19.2 16.38,18.66L16.81,19.08L19.73,22L21,20.73L3.27,3M12,7A5,5 0 0,1 17,12C17,12.64 16.87,13.26 16.64,13.82L19.57,16.75C21.07,15.5 22.27,13.86 23,12C21.27,7.61 17,4.5 12,4.5C10.6,4.5 9.26,4.75 8,5.2L10.17,7.35C10.74,7.13 11.35,7 12,7Z");
            }
            else
            {
                PwdHotspotPassword.Password = TxtHotspotPassword.Text;
                TxtHotspotPassword.Visibility = Visibility.Collapsed;
                PwdHotspotPassword.Visibility = Visibility.Visible;
                IconHotspotPwdEye.Data = System.Windows.Media.Geometry.Parse(
                    "M12,4.5C7,4.5 2.73,7.61 1,12C2.73,16.39 7,19.5 12,19.5C17,19.5 21.27,16.39 23,12C21.27,7.61 17,4.5 12,4.5M12,17A5,5 0 0,1 7,12A5,5 0 0,1 12,7A5,5 0 0,1 17,12A5,5 0 0,1 12,17M12,9A3,3 0 0,0 9,12A3,3 0 0,0 12,15A3,3 0 0,0 15,12A3,3 0 0,0 12,9Z");
            }
        }

        private void BtnCopyHotspotCreds_Click(object sender, RoutedEventArgs e)
        {
            string ssid = TxtHotspotSsid.Text;
            string pwd = _hotspotPwdVisible ? TxtHotspotPassword.Text : PwdHotspotPassword.Password;
            try
            {
                Clipboard.SetText($"SSID: {ssid}\r\nPassword: {pwd}");
                TxtFooterStatus.Text = $"Copied Hotspot credentials ({ssid}) to clipboard";
            }
            catch { }
        }

        private void BtnCopyHotspotPass_Click(object sender, RoutedEventArgs e)
        {
            string pwd = _hotspotPwdVisible ? TxtHotspotPassword.Text : PwdHotspotPassword.Password;
            try
            {
                Clipboard.SetText(pwd);
                TxtFooterStatus.Text = "Copied Hotspot password to clipboard";
            }
            catch { }
        }

        private void HotspotSetting_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            if (Enum.TryParse<HotspotBand>((CmbHotspotBand.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var b))
            {
                s.HotspotBand = b;
            }
            if (int.TryParse((CmbHotspotMaxClients.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int maxClients))
            {
                s.HotspotMaxClients = Math.Clamp(maxClients, 1, 12);
            }
            s.HotspotAdBlockEnabled = ChkHotspotAdBlock.IsChecked == true;
            if (s.HotspotAdBlockEnabled)
            {
                s.HotspotDnsId = "adguard";
                _loading = true;
                SelectTag(CmbHotspotDns, "adguard");
                _loading = false;
            }
            s.HotspotGuestGuardEnabled = ChkHotspotGuestGuard.IsChecked == true;
            s.HotspotAutoStartOnBoot = ChkHotspotAutoStart.IsChecked == true;
            SettingsService.Instance.Save(notify: false);
            if (_hotspotRunning) _ = RefreshHotspotStateAsync();
        }

        private void CmbHotspotDns_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            string dnsId = (CmbHotspotDns.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "adguard";
            var s = SettingsService.Instance.Current;
            s.HotspotDnsId = dnsId;
            s.HotspotAdBlockEnabled = dnsId.Equals("adguard", StringComparison.OrdinalIgnoreCase);
            _loading = true;
            ChkHotspotAdBlock.IsChecked = s.HotspotAdBlockEnabled;
            _loading = false;
            SettingsService.Instance.Save(notify: false);
            TxtFooterStatus.Text = $"Hotspot DNS set to {dnsId} (applies on next Start)";
        }

        private async void CmbHotspotGlobalCap_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (CmbHotspotGlobalCap.SelectedValue is not string valStr || !int.TryParse(valStr, out int capKbps)) return;
            var s = SettingsService.Instance.Current;
            if (capKbps == -1)
            {
                var custom = PromptCustomDeviceCap(s.HotspotGlobalCapKbps, s.HotspotGlobalCapKbps);
                if (custom == null)
                {
                    _loading = true;
                    bool isP = s.HotspotGlobalCapKbps is 0 or 5000 or 10000 or 20000 or 35000 or 50000;
                    SelectTag(CmbHotspotGlobalCap, isP ? s.HotspotGlobalCapKbps.ToString() : "-1");
                    _loading = false;
                    return;
                }
                capKbps = custom.Value.DlKbps > 0 ? custom.Value.DlKbps : custom.Value.UlKbps;
            }
            s.HotspotGlobalCapKbps = Math.Max(0, capKbps);
            SettingsService.Instance.Save(notify: false);

            if (s.HotspotGlobalCapKbps > 0 && !WinDivertShaperService.IsDriverAvailable)
            {
                TxtFooterStatus.Text = "Installing WinDivert driver for Global Hotspot cap...";
                await WinDivertShaperService.DownloadAndInstallDriverAsync();
            }

            if (_hotspotRunning) await RefreshHotspotClientsAsync();
            TxtFooterStatus.Text = s.HotspotGlobalCapKbps > 0
                ? $"Global Hotspot guest cap: {s.HotspotGlobalCapKbps / 1000.0:0.##} Mbps"
                : "Global Hotspot guest cap disabled";
        }

        private async void BtnClientQuota_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string ruleKey) return;
            var rule = GetOrCreateStickyRule(ruleKey);
            long nextMb = rule.SessionQuotaMb switch
            {
                0 => 500,
                500 => 1000,
                1000 => 5000,
                _ => 0
            };
            rule.SessionQuotaMb = nextMb;
            SettingsService.Instance.Save(notify: false);
            TxtFooterStatus.Text = nextMb > 0
                ? $"Data quota set for {rule.IpAddress}: {(nextMb >= 1000 ? $"{nextMb / 1000} GB" : $"{nextMb} MB")}"
                : $"Data quota cleared for {rule.IpAddress}";
            await RefreshHotspotClientsAsync();
        }

        private void RefreshHotspotActivityUi()
        {
            var log = HotspotService.GetActivitySnapshot();
            TxtNoHotspotActivity.Visibility = log.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            LstHotspotActivity.ItemsSource = log;
        }

        private void BtnClearHotspotActivity_Click(object sender, RoutedEventArgs e)
        {
            HotspotService.ClearActivityLog();
            RefreshHotspotActivityUi();
        }

        private void RefreshSavedHotspotDevicesUi()
        {
            var rules = SettingsService.Instance.Current.HotspotClients;
            var rows = rules.Select(kv =>
            {
                var r = kv.Value;
                string title = !string.IsNullOrWhiteSpace(r.CustomName) ? r.CustomName
                    : (!string.IsNullOrWhiteSpace(r.MacAddress) ? r.MacAddress : kv.Key);
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(r.MacAddress)) parts.Add(r.MacAddress);
                if (!string.IsNullOrWhiteSpace(r.IpAddress)) parts.Add(r.IpAddress);
                if (r.DownloadLimitKbps > 0 || r.UploadLimitKbps > 0)
                    parts.Add($"Cap ↓{r.DownloadLimitKbps / 1000.0:0.##}/↑{r.UploadLimitKbps / 1000.0:0.##}M");
                if (r.SessionQuotaMb > 0)
                    parts.Add(r.SessionQuotaMb >= 1000 ? $"Quota {r.SessionQuotaMb / 1000}G" : $"Quota {r.SessionQuotaMb}M");
                if (r.GamingMode) parts.Add("Gaming");
                return new SavedHotspotDeviceRowVm
                {
                    RuleKey = kv.Key,
                    DisplayTitle = title,
                    Subtitle = parts.Count > 0 ? string.Join(" · ", parts) : kv.Key,
                    InternetBtnText = r.InternetAllowed ? "Internet: ON" : "Blocked"
                };
            }).ToList();
            TxtNoSavedHotspotDevices.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            LstSavedHotspotDevices.ItemsSource = rows;
        }

        private async void BtnRenameSavedClient_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string key) return;
            if (!SettingsService.Instance.Current.HotspotClients.TryGetValue(key, out var rule)) return;
            string? entered = PromptClientNickname(rule.CustomName);
            if (entered == null) return;
            rule.CustomName = entered.Trim();
            SettingsService.Instance.Save(notify: false);
            RefreshSavedHotspotDevicesUi();
            if (_hotspotRunning) await RefreshHotspotClientsAsync();
        }

        private async void BtnToggleSavedClientInternet_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string key) return;
            if (!SettingsService.Instance.Current.HotspotClients.TryGetValue(key, out var rule)) return;
            rule.InternetAllowed = !rule.InternetAllowed;
            HotspotService.ApplyClientRule(rule);
            SettingsService.Instance.Save(notify: false);
            RefreshSavedHotspotDevicesUi();
            if (_hotspotRunning) await RefreshHotspotClientsAsync();
        }

        private async void BtnForgetSavedClient_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string key) return;
            var s = SettingsService.Instance.Current;
            if (s.HotspotClients.TryGetValue(key, out var rule))
            {
                rule.InternetAllowed = true;
                rule.GamingMode = false;
                HotspotService.ApplyClientRule(rule);
                s.HotspotClients.Remove(key);
                SettingsService.Instance.Save(notify: false);
            }
            RefreshSavedHotspotDevicesUi();
            if (_hotspotRunning) await RefreshHotspotClientsAsync();
        }

        private async void BtnClearSavedHotspotDevices_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            foreach (var r in s.HotspotClients.Values)
            {
                r.InternetAllowed = true;
                r.GamingMode = false;
                HotspotService.ApplyClientRule(r);
            }
            s.HotspotClients.Clear();
            SettingsService.Instance.Save(notify: false);
            RefreshSavedHotspotDevicesUi();
            if (_hotspotRunning) await RefreshHotspotClientsAsync();
        }

        private async void BtnResetHotspotStats_Click(object sender, RoutedEventArgs e)
        {
            HotspotForwardShaper.Instance.ResetTrafficCounters();
            TxtFooterStatus.Text = "Hotspot session traffic counters reset";
            await RefreshHotspotClientsAsync();
        }

        private void EndpointLabel_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is not TextBlock tb || tb.Tag is not string ruleKey) return;
            if (_hotspotClientKeyMap.TryGetValue(ruleKey, out var info))
            {
                try
                {
                    Clipboard.SetText($"{info.Ip} {info.Mac}");
                    TxtFooterStatus.Text = $"Copied device endpoint ({info.Ip} · {info.Mac})";
                }
                catch { }
            }
        }

        private async void BtnRepairIcs_Click(object sender, RoutedEventArgs e)
        {
            _hotspotBusy = true;
            BtnRepairIcs.IsEnabled = false;
            BtnToggleHotspot.IsEnabled = false;
            TxtHotspotProgressStep.Text = "Preparing Windows ICS service repair...";
            TxtHotspotProgressNext.Text = "Preparing: Stop SharedAccess & restart icssvc";
            PnlHotspotProgress.Visibility = Visibility.Visible;
            TxtFooterStatus.Text = "Restarting Windows ICS (SharedAccess + icssvc)...";

            void OnProgress(string payload)
            {
                var parts = payload.Split('|', 2);
                string step = parts[0].Trim();
                string next = parts.Length > 1 ? parts[1].Trim() : "";
                Dispatcher.InvokeAsync(() =>
                {
                    if (!string.IsNullOrWhiteSpace(step)) TxtHotspotProgressStep.Text = step;
                    TxtHotspotProgressNext.Text = next;
                });
            }

            try
            {
                var (ok, msg) = await HotspotService.RepairIcsServiceAsync(OnProgress);
                TxtFooterStatus.Text = msg;
                if (!ok) MessageBox.Show(this, msg, "CryoNet ICS Repair", MessageBoxButton.OK, MessageBoxImage.Warning);
                await RefreshHotspotStateAsync();
            }
            finally
            {
                PnlHotspotProgress.Visibility = Visibility.Collapsed;
                BtnRepairIcs.IsEnabled = true;
                BtnToggleHotspot.IsEnabled = true;
                _hotspotBusy = false;
            }
        }

        private HotspotClientRule GetOrCreateStickyRule(string ruleKey)
        {
            var s = SettingsService.Instance.Current;
            _hotspotClientKeyMap.TryGetValue(ruleKey, out var info);
            string mac = info.Mac ?? "";
            string ip = info.Ip ?? ruleKey;
            var existing = HotspotService.FindClientRule(s.HotspotClients, mac, ip);
            if (existing != null)
            {
                if (!string.IsNullOrWhiteSpace(ip) && ip != "Connected") existing.IpAddress = ip;
                if (!string.IsNullOrWhiteSpace(mac)) existing.MacAddress = mac;
                s.HotspotClients[ruleKey] = existing;
                return existing;
            }
            var created = new HotspotClientRule { MacAddress = mac, IpAddress = ip };
            s.HotspotClients[ruleKey] = created;
            return created;
        }

        private async void BtnRenameClient_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string ruleKey) return;
            var rule = GetOrCreateStickyRule(ruleKey);
            string? entered = PromptClientNickname(rule.CustomName);
            if (entered == null) return;
            rule.CustomName = entered.Trim();
            SettingsService.Instance.Save(notify: false);
            await RefreshHotspotClientsAsync();
        }

        private string? PromptClientNickname(string current)
        {
            var dlg = new Window
            {
                Title = "Device Nickname",
                Width = 360,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent
            };

            var shell = new Border
            {
                Background = TryFindResource("CardBackgroundBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(0x14, 0x1B, 0x26)),
                BorderBrush = TryFindResource("DividerBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 14, 16, 16)
            };

            var root = new StackPanel();
            var header = new Border { Margin = new Thickness(0, 0, 0, 10), Background = Brushes.Transparent };
            header.Child = new TextBlock
            {
                Text = "Rename Connected Device",
                Foreground = TryFindResource("TextPrimaryBrush") as Brush ?? Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            header.MouseLeftButtonDown += (_, _) => { try { dlg.DragMove(); } catch { } };
            root.Children.Add(header);

            root.Children.Add(new TextBlock
            {
                Text = "Custom nickname (leave blank to restore detected name):",
                Foreground = TryFindResource("TextMutedBrush") as Brush ?? Brushes.LightGray,
                FontSize = 10.5,
                Margin = new Thickness(0, 0, 0, 6)
            });

            var tb = new TextBox
            {
                Text = current ?? "",
                Height = 32,
                Padding = new Thickness(8, 0, 8, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 11.5,
                Background = TryFindResource("InputBackgroundBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)),
                Foreground = TryFindResource("TextPrimaryBrush") as Brush ?? Brushes.White,
                BorderBrush = TryFindResource("InputBorderBrush") as Brush ?? Brushes.Gray
            };
            root.Children.Add(tb);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            string? result = null;
            var btnOk = new Button { Content = "Save", MinWidth = 76, Padding = new Thickness(12, 5, 12, 5), IsDefault = true, Style = TryFindResource("PrimaryBtn") as Style };
            var btnCancel = new Button { Content = "Cancel", MinWidth = 76, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0), IsCancel = true, Style = TryFindResource("SecondaryBtn") as Style };
            btnOk.Click += (_, _) => { result = tb.Text; dlg.DialogResult = true; };
            btns.Children.Add(btnCancel);
            btns.Children.Add(btnOk);
            root.Children.Add(btns);

            shell.Child = root;
            dlg.Content = shell;
            dlg.Loaded += (_, _) => { tb.Focus(); tb.SelectAll(); };
            return dlg.ShowDialog() == true ? result : null;
        }

        private async void BtnRefreshClients_Click(object sender, RoutedEventArgs e)
        {
            BtnRefreshHotspotClients.IsEnabled = false;
            BtnRefreshHotspotClients.Content = "Refreshing...";
            PnlClientsLoading.Visibility = Visibility.Visible;
            TxtNoClients.Visibility = Visibility.Collapsed;
            try
            {
                await RefreshHotspotStateAsync();
            }
            finally
            {
                PnlClientsLoading.Visibility = Visibility.Collapsed;
                BtnRefreshHotspotClients.Content = LocalizationService.Get("Apps_Refresh");
                BtnRefreshHotspotClients.IsEnabled = true;
            }
        }

        private async void BtnToggleClientInternet_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string ruleKey) return;
            var s = SettingsService.Instance.Current;
            var rule = GetOrCreateStickyRule(ruleKey);
            rule.InternetAllowed = !rule.InternetAllowed;
            if (HotspotService.ApplyClientRule(rule))
            {
                SettingsService.Instance.Save(notify: false);
                if (!rule.InternetAllowed && !WinDivertShaperService.IsDriverAvailable)
                {
                    await WinDivertShaperService.DownloadAndInstallDriverAsync();
                }
                await RefreshHotspotClientsAsync();
            }
        }

        private void CmbClientLimit_DropDownOpened(object? sender, EventArgs e) => _hotspotLimitDropdownOpen = true;

        private void CmbClientLimit_DropDownClosed(object? sender, EventArgs e) => _hotspotLimitDropdownOpen = false;

        private async void CmbClientLimit_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingHotspotClients) return;
            if (sender is not ComboBox cb || cb.Tag is not string ruleKey || cb.SelectedValue is not string valStr) return;
            if (!int.TryParse(valStr, out int limitKbps)) return;

            var rule = GetOrCreateStickyRule(ruleKey);
            int dlKbps = limitKbps;
            int ulKbps = limitKbps;
            if (limitKbps == -1)
            {
                var custom = PromptCustomDeviceCap(rule.DownloadLimitKbps, rule.UploadLimitKbps);
                if (custom == null)
                {
                    await RefreshHotspotClientsAsync();
                    return;
                }
                dlKbps = custom.Value.DlKbps;
                ulKbps = custom.Value.UlKbps;
            }
            else if (rule.DownloadLimitKbps == dlKbps && rule.UploadLimitKbps == ulKbps)
            {
                return;
            }

            rule.DownloadLimitKbps = dlKbps;
            rule.UploadLimitKbps = ulKbps;
            SettingsService.Instance.Save(notify: false);

            if ((dlKbps > 0 || ulKbps > 0) && !WinDivertShaperService.IsDriverAvailable)
            {
                TxtFooterStatus.Text = "Installing WinDivert packet shaper for per-device speed limit...";
                var dl = await WinDivertShaperService.DownloadAndInstallDriverAsync();
                if (!dl.Ok)
                {
                    MessageBox.Show(this, $"WinDivert driver failed to install:\n{dl.Detail}", "CryoNet Hotspot Limit", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }

            await RefreshHotspotClientsAsync();
            bool shaped = HotspotForwardShaper.Instance.IsRunning;
            if ((dlKbps > 0 || ulKbps > 0) && !shaped && !FirewallAndQosService.IsElevated())
            {
                MessageBox.Show(this, "Per-device speed limits require running CryoNet as Administrator.", "CryoNet Hotspot Limit", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            string label = string.IsNullOrWhiteSpace(rule.IpAddress) ? ruleKey : rule.IpAddress;
            TxtFooterStatus.Text = (dlKbps > 0 || ulKbps > 0)
                ? (shaped
                    ? $"Device {label} capped (↓{dlKbps / 1000.0:0.##} / ↑{ulKbps / 1000.0:0.##} Mbps)"
                    : $"Saved {label} cap — WinDivert err {HotspotForwardShaper.Instance.LastWin32Error}")
                : $"Device {label} speed limit removed";
        }

        private async void BtnClientTimer_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string ruleKey) return;
            var rule = GetOrCreateStickyRule(ruleKey);
            DateTime now = DateTime.UtcNow;
            double remMins = rule.AccessExpiresUtc.HasValue ? (rule.AccessExpiresUtc.Value - now).TotalMinutes : 0;

            int nextMins = remMins switch
            {
                <= 0 => 15,
                <= 15 => 30,
                <= 30 => 60,
                _ => 0
            };

            if (nextMins > 0)
            {
                rule.AccessExpiresUtc = now.AddMinutes(nextMins);
                rule.InternetAllowed = true;
                HotspotService.ApplyClientRule(rule);
                TxtFooterStatus.Text = $"Timed access: {rule.IpAddress} allowed for {nextMins} min";
            }
            else
            {
                rule.AccessExpiresUtc = null;
                TxtFooterStatus.Text = $"Timed access cleared for {rule.IpAddress}";
            }
            SettingsService.Instance.Save(notify: false);
            await RefreshHotspotClientsAsync();
        }

        private (int DlKbps, int UlKbps)? PromptCustomDeviceCap(int curDlKbps, int curUlKbps)
        {
            var dlg = new Window
            {
                Title = "Custom Device Limit",
                Width = 340,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent
            };

            var shell = new Border
            {
                Background = TryFindResource("CardBackgroundBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(0x14, 0x1B, 0x26)),
                BorderBrush = TryFindResource("DividerBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 14, 16, 16)
            };

            var root = new StackPanel();
            var header = new Border { Margin = new Thickness(0, 0, 0, 10), Background = Brushes.Transparent };
            header.Child = new TextBlock
            {
                Text = "Custom Device Speed Limit (Mbps)",
                Foreground = TryFindResource("TextPrimaryBrush") as Brush ?? Brushes.White,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            };
            header.MouseLeftButtonDown += (_, _) => { try { dlg.DragMove(); } catch { } };
            root.Children.Add(header);

            TextBox MakeBox(double mbps) => new TextBox
            {
                Text = mbps > 0 ? mbps.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "0",
                Height = 30,
                Padding = new Thickness(8, 0, 8, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 11.5,
                Background = TryFindResource("InputBackgroundBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)),
                Foreground = TryFindResource("TextPrimaryBrush") as Brush ?? Brushes.White,
                BorderBrush = TryFindResource("InputBorderBrush") as Brush ?? Brushes.Gray
            };

            root.Children.Add(new TextBlock { Text = "Download Limit (Mbps, 0 = Unlimited):", Foreground = TryFindResource("TextMutedBrush") as Brush ?? Brushes.LightGray, FontSize = 10.5, Margin = new Thickness(0, 0, 0, 4) });
            var tbDl = MakeBox(curDlKbps / 1000.0);
            root.Children.Add(tbDl);

            root.Children.Add(new TextBlock { Text = "Upload Limit (Mbps, 0 = Unlimited):", Foreground = TryFindResource("TextMutedBrush") as Brush ?? Brushes.LightGray, FontSize = 10.5, Margin = new Thickness(0, 8, 0, 4) });
            var tbUl = MakeBox(curUlKbps / 1000.0);
            root.Children.Add(tbUl);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            (int Dl, int Ul)? result = null;
            var btnCancel = new Button { Content = "Cancel", MinWidth = 76, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0), IsCancel = true, Style = TryFindResource("SecondaryBtn") as Style };
            var btnOk = new Button { Content = "Apply", MinWidth = 76, Padding = new Thickness(12, 5, 12, 5), IsDefault = true, Style = TryFindResource("PrimaryBtn") as Style };
            btnOk.Click += (_, _) =>
            {
                double.TryParse(tbDl.Text.Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double dlM);
                double.TryParse(tbUl.Text.Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double ulM);
                result = ((int)Math.Max(0, Math.Round(dlM * 1000)), (int)Math.Max(0, Math.Round(ulM * 1000)));
                dlg.DialogResult = true;
            };
            btns.Children.Add(btnCancel);
            btns.Children.Add(btnOk);
            root.Children.Add(btns);

            shell.Child = root;
            dlg.Content = shell;
            dlg.Loaded += (_, _) => { tbDl.Focus(); tbDl.SelectAll(); };
            return dlg.ShowDialog() == true ? result : null;
        }

        private async void BtnToggleClientGaming_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string ruleKey) return;
            var rule = GetOrCreateStickyRule(ruleKey);
            rule.GamingMode = !rule.GamingMode;
            if (HotspotService.ApplyClientRule(rule))
            {
                SettingsService.Instance.Save(notify: false);
                await RefreshHotspotClientsAsync();
            }
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.OriginalSource is not Button)
            {
                try { DragMove(); } catch { }
            }
        }

        private void SetSidebarCollapsed(bool collapsed)
        {
            ColSidebar.Width = new GridLength(collapsed ? 60 : 196);
            PnlSidebarHeader.Padding = collapsed ? new Thickness(7, 0, 6, 0) : new Thickness(10, 0, 10, 0);
            ImgSidebarLogo.Visibility = Visibility.Visible;
            ImgSidebarLogo.Width = collapsed ? 16 : 22;
            ImgSidebarLogo.Height = collapsed ? 16 : 22;
            ImgSidebarLogo.Margin = collapsed ? new Thickness(0, 0, 2, 0) : new Thickness(2, 0, 8, 0);
            PnlSidebarBrand.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;

            // Keep Live Guard telemetry visible in compact mini-card mode
            PnlSidebarTelemetry.Visibility = Visibility.Visible;
            PnlSidebarTelemetry.Padding = collapsed ? new Thickness(4, 6, 4, 6) : new Thickness(10, 8, 10, 8);
            PnlSidebarTelemetry.Margin = collapsed ? new Thickness(5, 6, 5, 10) : new Thickness(8, 6, 8, 10);
            TxtRailShield.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            TxtRailDlLabel.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            TxtRailUlLabel.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            TxtRailPing.FontSize = collapsed ? 9.5 : 10;
            TxtRailDown.FontSize = collapsed ? 9 : 10.5;
            TxtRailUp.FontSize = collapsed ? 9 : 10.5;
            TxtRailDown.HorizontalAlignment = collapsed ? HorizontalAlignment.Center : HorizontalAlignment.Right;
            TxtRailUp.HorizontalAlignment = collapsed ? HorizontalAlignment.Center : HorizontalAlignment.Right;
            if (TxtSidebarHotspotCount != null)
            {
                TxtSidebarHotspotCount.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
                PnlSidebarHotspotPill.Padding = collapsed ? new Thickness(3) : new Thickness(6, 2, 6, 2);
                PnlSidebarHotspotPill.Margin = collapsed ? new Thickness(0, 0, 5, 0) : new Thickness(0, 0, 8, 0);
            }
            if (!_loading)
            {
                SettingsService.Instance.Current.SidebarCollapsed = collapsed;
                SettingsService.Instance.Save(notify: false);
            }
        }

        private void BtnToggleSidebar_Click(object sender, RoutedEventArgs e)
        {
            bool collapsing = ColSidebar.Width.Value > 100;
            SetSidebarCollapsed(collapsing);
        }

        private void BtnToggleCompact_Click(object sender, RoutedEventArgs e)
        {
            if (Width > 760)
            {
                Width = 660;
                SetSidebarCollapsed(true);
                ColInfoView.Width = new GridLength(0);
            }
            else
            {
                Width = 980;
                SetSidebarCollapsed(false);
                ColInfoView.Width = new GridLength(250);
            }
            PositionAboveTray();
            UpdateHeaderOverflow();
        }

        private void UpdateHeaderOverflow()
        {
            bool compact = ActualWidth < 920 || Width < 920;
            var normalVis = compact ? Visibility.Collapsed : Visibility.Visible;
            BtnDockHeader.Visibility = normalVis;
            BtnHelpHeader.Visibility = normalVis;
            BtnHudHeader.Visibility = normalVis;
            BtnHeaderOverflow.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnHeaderOverflow_Click(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu();
            if (Application.Current?.Resources != null)
            {
                menu.Resources.MergedDictionaries.Add(Application.Current.Resources);
            }
            var mDock = new MenuItem { Header = "Toggle Mini-Dock Edge Bar" };
            mDock.Click += (_, _) => BtnToggleDock_Click(sender, e);
            var mHud = new MenuItem { Header = "Toggle Floating HUD Overlay" };
            mHud.Click += (_, _) => BtnToggleOverlay_Click(sender, e);
            var mHelp = new MenuItem { Header = "Quick Help & Shortcuts (F1)" };
            mHelp.Click += (_, _) => BtnShowHelp_Click(sender, e);
            menu.Items.Add(mDock);
            menu.Items.Add(mHud);
            menu.Items.Add(new Separator());
            menu.Items.Add(mHelp);
            menu.PlacementTarget = BtnHeaderOverflow;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private void BtnMinimizeTray_Click(object sender, RoutedEventArgs e)
        {
            Hide();
            MemoryTrimService.ScheduleTrim(MemoryTrimService.DefaultDelayMs, skipIfRecentlyTrimmed: true);
        }

        public void SelectGameAnalyzerTab()
        {
            TabGame.IsChecked = true;
            RenderGameAnalyzer();
        }

        public void OpenSettingsAndCheckUpdate()
        {
            TabSettings.IsChecked = true;
            BtnCheckUpdates_Click(BtnCheckUpdates, new RoutedEventArgs());
        }
        private void BtnToggleOverlay_Click(object sender, RoutedEventArgs e) => App.CurrentApp?.ToggleOverlay();

        private void SubTabRules_Checked(object sender, RoutedEventArgs e)
        {
            if (PnlRulesFiltersGroup == null || PnlRulesQuotasGroup == null || PnlRulesSecurityGroup == null || PnlRulesPortsGroup == null) return;
            bool showFilters = SubTabRulesFilters.IsChecked == true;
            bool showQuotas = SubTabRulesQuotas.IsChecked == true;
            bool showSec = SubTabRulesSecurity.IsChecked == true;
            PnlRulesFiltersGroup.Visibility = showFilters ? Visibility.Visible : Visibility.Collapsed;
            PnlRulesQuotasGroup.Visibility = showQuotas ? Visibility.Visible : Visibility.Collapsed;
            PnlRulesPortsGroup.Visibility = showQuotas ? Visibility.Visible : Visibility.Collapsed;
            if (showQuotas) RefreshAutomationBundlesUi();
            PnlRulesSecurityGroup.Visibility = showSec ? Visibility.Visible : Visibility.Collapsed;
            if (showSec) RefreshSecurityRadar();
        }

        private void RefreshSecurityRadar()
        {
            var items = App.CurrentApp?.SecurityRadar.GetSnapshot() ?? new List<SecurityAlertItem>();
            LstSecurityRadar.ItemsSource = items;
            TxtEmptyRadar.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnClearRadar_Click(object sender, RoutedEventArgs e)
        {
            App.CurrentApp?.SecurityRadar.Clear();
            RefreshSecurityRadar();
        }

        private async void BtnRadarTrust_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not string exe || string.IsNullOrWhiteSpace(exe)) return;
            var s = SettingsService.Instance.Current;
            s.KnownSeenExes.Add(exe);
            if (!s.AppRules.ContainsKey(exe))
            {
                s.AppRules[exe] = new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe), Action = NetRuleAction.Allow };
            }
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyRuleAsync(s.AppRules[exe], s, includeQos: false);
            TxtFooterStatus.Text = $"Trusted {System.IO.Path.GetFileName(exe)}";
        }

        private async void BtnRadarBlock_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not string exe || string.IsNullOrWhiteSpace(exe)) return;
            var s = SettingsService.Instance.Current;
            var rule = new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe), Action = NetRuleAction.Block };
            s.AppRules[exe] = rule;
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: false);
            TxtFooterStatus.Text = $"Blocked {rule.AppName}";
        }

        private async void BtnAuditUpnp_Click(object sender, RoutedEventArgs e)
        {
            BtnAuditUpnp.IsEnabled = false;
            TxtUpnpSummary.Text = "Probing router SSDP / UPnP IGD & local listening ports...";
            try
            {
                var apps = App.CurrentApp?.LatestApps ?? Array.Empty<AppNetworkEntry>();
                var res = await UpnpAuditorService.AuditRouterAndLocalSocketsAsync(apps);
                TxtUpnpSummary.Text = res.Summary;
                LstUpnpMappings.ItemsSource = res.Mappings;
            }
            finally
            {
                BtnAuditUpnp.IsEnabled = true;
            }
        }

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            if (PanelMonitor == null || PanelGame == null || PanelApps == null || PanelRules == null || PanelStats == null || PanelDns == null || PanelHotspot == null || PanelSettings == null) return;
            if (sender is RadioButton rb && rb.Content is string title && TxtActivePageTitle != null)
            {
                TxtActivePageTitle.Text = title;
            }
            PanelMonitor.Visibility = TabMonitor.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelGame.Visibility = TabGame.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelApps.Visibility = TabApps.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelRules.Visibility = TabRules.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelStats.Visibility = TabStats.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelDns.Visibility = TabDns.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelHotspot.Visibility = TabHotspot.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelSettings.Visibility = TabSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            if (TabMonitor.IsChecked == true)
            {
                if (App.CurrentApp != null) UpdateTelemetryUi(App.CurrentApp.LatestSnapshot, App.CurrentApp.LatestWifi);
                _ = RefreshTcpStackAsync();
            }
            if (TabGame.IsChecked == true) Dispatcher.BeginInvoke(new Action(RenderGameAnalyzer));
            if (TabApps.IsChecked == true) Dispatcher.BeginInvoke(new Action(RefreshAppsList));
            else { _activeAppsObs.Clear(); _blockedAppsObs.Clear(); }

            if (TabRules.IsChecked == true) Dispatcher.BeginInvoke(new Action(RefreshRulesLists));
            if (TabStats.IsChecked == true) Dispatcher.BeginInvoke(new Action(RenderStatsAndHistory));
            else
            {
                LstConnHistory.ItemsSource = null;
                LstConnLog.ItemsSource = null;
                LstStatsEntities.ItemsSource = null;
            }

            if (TabDns.IsChecked == true && App.CurrentApp != null) UpdateTelemetryUi(App.CurrentApp.LatestSnapshot, App.CurrentApp.LatestWifi);
            else LstDisplayDnsCache.ItemsSource = null;

            if (TabHotspot.IsChecked == true)
            {
                _ = RefreshHotspotStateAsync();
                StartHotspotAutoRefreshTimer();
            }
            else
            {
                _hotspotAutoRefreshTimer?.Stop();
                LstHotspotActivity.ItemsSource = null;
                LstSavedHotspotDevices.ItemsSource = null;
            }
            if (TabSettings.IsChecked == true)
            {
                RefreshSettingsHealthPills();
                RefreshUpdateCacheAndRollbackUi();
                if (App.CurrentApp != null) UpdateTelemetryUi(App.CurrentApp.LatestSnapshot, App.CurrentApp.LatestWifi);
            }
        }

        // ==================== GAME ANALYZER, WIFI SPECTRUM, TCP & BACKUP ====================

        private void RenderGameAnalyzer()
        {
            var ga = App.CurrentApp?.GameAnalyzer;
            if (ga == null) return;

            var rep = ga.BuildReport();
            TxtGameDiag.Text = rep.Diagnosis;
            string bgKey = rep.Severity == "Critical" ? "DangerBannerBgBrush" : rep.Severity == "Warn" ? "WarnBannerBgBrush" : "SuccessBannerBgBrush";
            string bdKey = rep.Severity == "Critical" ? "DangerBannerBorderBrush" : rep.Severity == "Warn" ? "WarnBannerBorderBrush" : "SuccessBannerBorderBrush";
            BannerGameDiag.Background = TryFindResource(bgKey) as Brush ?? Brushes.Transparent;
            BannerGameDiag.BorderBrush = TryFindResource(bdKey) as Brush ?? Brushes.Transparent;

            var samples = rep.Samples;
            _lastGaSamples = samples;
            if (samples.Count > 0)
            {
                var last = samples[^1];
                TxtGaPing.Text = $"{last.PingMs} ms";
                TxtGaCpu.Text = $"Total {last.CpuPercent:0}% · Core {last.MaxCorePercent:0}%";
                TxtGaGpuRam.Text = $"GPU {last.GpuPercent:0}% · RAM {last.RamPercent:0}%";
                TxtGaNet.Text = $"↓{NetworkMonitorService.FormatSpeed(last.InternetDownBps)} ↑{NetworkMonitorService.FormatSpeed(last.InternetUpBps)}";

                double pw = GaPingCanvas.ActualWidth > 10 ? GaPingCanvas.ActualWidth : 320;
                double ph = GaPingCanvas.ActualHeight > 10 ? GaPingCanvas.ActualHeight : 88;
                GaPingLine.Points = BuildPoints(samples.Select(x => (double)x.PingMs).ToArray(), pw, ph, Math.Max(100, samples.Max(x => x.PingMs)));
                GaCpuLine.Points = BuildPoints(samples.Select(x => x.CpuPercent).ToArray(), pw, ph, 100);
                GaCoreLine.Points = BuildPoints(samples.Select(x => x.MaxCorePercent).ToArray(), pw, ph, 100);
                GaGpuLine.Points = BuildPoints(samples.Select(x => x.GpuPercent).ToArray(), pw, ph, 100);
                GaRamLine.Points = BuildPoints(samples.Select(x => x.RamPercent).ToArray(), pw, ph, 100);
                double maxNet = Math.Max(64 * 1024, samples.Max(x => Math.Max(x.InternetDownBps, x.InternetUpBps)));
                GaNetDownLine.Points = BuildPoints(samples.Select(x => x.InternetDownBps).ToArray(), pw, ph, maxNet);
                GaNetUpLine.Points = BuildPoints(samples.Select(x => x.InternetUpBps).ToArray(), pw, ph, maxNet);
            }

            var nt = App.CurrentApp?.NetTalk;
            var peers = nt?.GetActivePeers() ?? new List<NetTalkPeer>();
            TxtNetTalkStatus.Text = SettingsService.Instance.Current.NetTalkEnabled
                ? $"Active · {peers.Count} LAN peer(s)"
                : "Disabled (Enable in Settings)";
            LstNetTalkPeers.ItemsSource = peers.Select(p => new NetTalkPeerRowVm
            {
                PeerLabel = $"{p.MachineName} ({p.IpAddress}) · Ping {p.PingMs} ms {(p.FavorPing ? "· FavorPing" : "")}",
                SpeedSummary = $"↓ {NetworkMonitorService.FormatSpeed(p.DownBps)} · ↑ {NetworkMonitorService.FormatSpeed(p.UpBps)}"
            }).ToList();
            TxtEmptyNetTalk.Visibility = peers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            var cards = App.CurrentApp?.GameScorecards.GetRecentScorecards() ?? new List<GameSessionScorecard>();
            LstGameScorecards.ItemsSource = cards.Take(8).Select(c => new GameScorecardRowVm
            {
                Title = $"{c.GameName} · {c.DurationMinutes:0.0} min",
                Subtitle = $"{c.StartedUtc.ToLocalTime():MM-dd HH:mm} · Loss {c.LossPercent:0.#}% ({c.OutageCount} outages) · Top BG: {c.TopBgApp}",
                PingSummary = $"Min/Avg/P95: {c.MinPingMs}/{c.AvgPingMs}/{c.P95PingMs} ms"
            }).ToList();
            TxtEmptyScorecards.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateIspCapMonitorUi()
        {
            var s = SettingsService.Instance.Current;
            if (s.IspMonthlyCapGb <= 0 || App.CurrentApp == null)
            {
                PnlMonitorIspCap.Visibility = Visibility.Collapsed;
                return;
            }
            long usedBytes = App.CurrentApp.StatsService.ComputeBillingCycleUsageBytes(s.IspBillingDay, DateTime.Now);
            double usedGb = usedBytes / (1024.0 * 1024.0 * 1024.0);
            double pct = Math.Clamp((usedGb / Math.Max(0.1, s.IspMonthlyCapGb)) * 100.0, 0, 100);
            PnlMonitorIspCap.Visibility = Visibility.Visible;
            PrgIspCap.Value = pct;
            TxtIspCapSummary.Text = $"{usedGb:0.2} GB / {s.IspMonthlyCapGb:0.#} GB ({pct:0}% · Day {s.IspBillingDay})";
        }

        private async Task RefreshTcpStackAsync()
        {
            var info = await Task.Run(() => TcpTuningAndAdapterService.ReadTcpStackAndStats());
            TxtTcpStackSummary.Text = $"Auto-Tuning (RWIN): {info.AutoTuningLevel} · Congestion: {info.CongestionProvider} · ECN: {info.EcnCapability} · RSC: {info.RscState} · MTU: {info.MtuBytes} · Retransmit: {info.RetransmitPercent}%";
        }

        private async void BtnOptimizeTcp_Click(object sender, RoutedEventArgs e)
        {
            if (!Enum.TryParse<TcpTuningProfile>((CmbTcpProfile.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var profile))
                profile = TcpTuningProfile.Balanced;
            var s = SettingsService.Instance.Current;
            s.TcpProfile = profile;
            SettingsService.Instance.Save(notify: false);
            TxtFooterStatus.Text = $"Applying TCP profile ({profile})...";
            bool ok = await TcpTuningAndAdapterService.ApplyTcpProfileAsync(profile);
            await RefreshTcpStackAsync();
            UpdatePingHealthAndSpeedGuideUi();
            TxtFooterStatus.Text = ok ? $"TCP Profile applied: {profile}" : "Elevation cancelled or failed";
        }

        private async void BtnProbeMtu_Click(object sender, RoutedEventArgs e)
        {
            TxtFooterStatus.Text = "Probing optimal Path MTU...";
            int mtu = await TcpTuningAndAdapterService.ProbePathMtuAsync(SettingsService.Instance.Current.PingTarget);
            _lastProbedMtu = mtu;
            BtnApplyMtu.IsEnabled = mtu >= 576 && mtu <= 1500;
            BtnApplyMtu.Content = $"Apply MTU ({mtu})";
            UpdatePingHealthAndSpeedGuideUi();
            TxtFooterStatus.Text = $"Optimal Path MTU: {mtu} bytes";
        }

        private async void BtnApplyMtu_Click(object sender, RoutedEventArgs e)
        {
            if (_lastProbedMtu < 576 || _lastProbedMtu > 1500) return;
            var ov = TcpTuningAndAdapterService.GetAdapterOverview(SettingsService.Instance.Current.SelectedAdapterId);
            if (string.IsNullOrWhiteSpace(ov.Name)) return;
            bool ok = await TcpTuningAndAdapterService.SetAdapterMtuAsync(ov.Name, _lastProbedMtu);
            await RefreshTcpStackAsync();
            await RefreshAdapterOverviewAsync();
            TxtFooterStatus.Text = ok ? $"Applied MTU {_lastProbedMtu} to {ov.Name}" : "MTU apply requires Admin or was cancelled";
        }

        private async void BtnScanWifiSpectrum_Click(object sender, RoutedEventArgs e)
        {
            TxtWifiRecommendation.Text = "Scanning nearby Wi-Fi BSSIDs...";
            var bssids = await Task.Run(PingAndWifiService.ScanNearbyBssids);
            string band = (CmbWifiBandScan.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "2.4 GHz";
            int.TryParse(App.CurrentApp?.LatestWifi.Channel, out int curChan);
            var scores = PingAndWifiService.ScoreWifiChannels(bssids, band, curChan);
            var best = scores.FirstOrDefault(s => s.IsRecommended);

            TxtWifiRecommendation.Text = bssids.Count == 0
                ? "No Wi-Fi BSSIDs detected (Wired PC or Location permission needed for WLAN scan)."
                : $"Found {bssids.Count} APs · Recommended {band} channel: Ch {best?.Channel} (overlap score {best?.CrowdingScore})";

            WifiSpectrumCanvas.Children.Clear();
            double cw = WifiSpectrumCanvas.ActualWidth > 30 ? WifiSpectrumCanvas.ActualWidth : 660;
            double ch = WifiSpectrumCanvas.ActualHeight > 20 ? WifiSpectrumCanvas.ActualHeight : 80;
            int maxScore = Math.Max(50, scores.Max(s => s.CrowdingScore));
            double slot = cw / Math.Max(1, scores.Count);

            for (int i = 0; i < scores.Count; i++)
            {
                var s = scores[i];
                double barH = Math.Max(4, (s.CrowdingScore / (double)maxScore) * (ch - 20));
                Brush fill = s.IsRecommended ? new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E))
                    : s.IsCurrent ? new SolidColorBrush(Color.FromRgb(0x2B, 0x88, 0xD8))
                    : new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
                var rect = new Rectangle { Width = Math.Max(8, slot - 6), Height = barH, Fill = fill, RadiusX = 2, RadiusY = 2 };
                Canvas.SetLeft(rect, i * slot + 3);
                Canvas.SetTop(rect, ch - barH - 16);
                WifiSpectrumCanvas.Children.Add(rect);

                var lbl = new TextBlock { Text = s.Channel.ToString(), Foreground = Brushes.LightGray, FontSize = 8.5 };
                Canvas.SetLeft(lbl, i * slot + 3);
                Canvas.SetTop(lbl, ch - 13);
                WifiSpectrumCanvas.Children.Add(lbl);
            }
        }

        private void CmbWifiBandScan_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_loading && PanelDns.Visibility == Visibility.Visible) BtnScanWifiSpectrum_Click(sender, e);
        }

        private async void CmbShapingProfile_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || !RequireUnlockedPin()) return;
            if (!Enum.TryParse<ShapingProfile>((CmbShapingProfile.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var prof)) return;
            var s = SettingsService.Instance.Current;
            await ShapingProfileService.ApplyProfileAndSyncAsync(s, prof);
            _loading = true;
            ChkFavorPing.IsChecked = s.FavorPingMode;
            ChkFgBoost.IsChecked = s.ForegroundBoostEnabled;
            ChkPriorityOn.IsChecked = s.GlobalPriorityEnabled;
            _loading = false;
            RefreshRulesLists();
            TxtFooterStatus.Text = $"Profile active: {ShapingProfileService.DescribeProfile(prof)}";
        }

        private void BtnBoostGamingSlots_Click(object sender, RoutedEventArgs e)
        {
            SelectTag(CmbShapingProfile, ShapingProfile.Gaming.ToString());
        }

        private void BtnCopyAdapterIp_Click(object sender, RoutedEventArgs e)
        {
            var ov = TcpTuningAndAdapterService.GetAdapterOverview(SettingsService.Instance.Current.SelectedAdapterId);
            if (!string.IsNullOrEmpty(ov.Ipv4Address) && ov.Ipv4Address != "-")
            {
                Clipboard.SetText(ov.Ipv4Address);
                TxtFooterStatus.Text = $"Copied IPv4: {ov.Ipv4Address}";
            }
        }

        private void BtnResetPingStats_Click(object sender, RoutedEventArgs e)
        {
            App.CurrentApp?.ResetPingStats();
            TxtPingHealthStats.Text = "Reply 100% · Min/Avg/P95/Max: -- · Variance: 0 ms · Outages: 1x=0 · 2-4x=0 · 5+=0";
            TxtFooterStatus.Text = "Ping health counters cleared";
        }

        private void BtnRestartAsAdmin_Click(object sender, RoutedEventArgs e)
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });
                App.CurrentApp?.ExitApp();
            }
            catch
            {
                TxtFooterStatus.Text = "Admin elevation cancelled";
            }
        }

        private void CfpsShapingToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading || !RequireUnlockedPin()) return;
            var s = SettingsService.Instance.Current;
            s.FavorPingMode = ChkFavorPing.IsChecked == true;
            s.ForegroundBoostEnabled = ChkFgBoost.IsChecked == true;
            SettingsService.Instance.Save(notify: false);
            _ = FirewallAndQosService.ApplyFavorPingCeilingAsync(s);
            TxtFooterStatus.Text = s.FavorPingMode ? "Low-Latency (Favor Ping) active" : "Favor Bandwidth active";
        }

        private void GaCharts_MouseMove(object sender, MouseEventArgs e)
        {
            if (_lastGaSamples.Count < 2) return;
            var grid = sender as FrameworkElement;
            double w = grid?.ActualWidth ?? 580;
            double x = Math.Clamp(e.GetPosition(grid).X, 0, w);
            int idx = Math.Clamp((int)Math.Round((x / Math.Max(1, w)) * (_lastGaSamples.Count - 1)), 0, _lastGaSamples.Count - 1);
            var pt = _lastGaSamples[idx];
            int secAgo = (_lastGaSamples.Count - 1) - idx;
            TxtGaTooltip.Text = $"{(secAgo == 0 ? "Now" : $"-{secAgo}s")}  ·  Ping {pt.PingMs} ms  ·  CPU {pt.CpuPercent:0}% (Core {pt.MaxCorePercent:0}%)  ·  GPU {pt.GpuPercent:0}%  ·  DL {NetworkMonitorService.FormatSpeed(pt.InternetDownBps)}";
            BannerGaHover.Visibility = Visibility.Visible;
        }

        private void GaCharts_MouseLeave(object sender, MouseEventArgs e)
        {
            BannerGaHover.Visibility = Visibility.Collapsed;
        }

        private void CfpsBehavior_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            s.OverlayAutoClickThrough = ChkOverlayAutoClick.IsChecked == true;
            s.OverlayHideOnFullscreen = ChkOverlayHideFs.IsChecked == true;
            s.NetTalkEnabled = ChkNetTalk.IsChecked == true;
            s.TrayAlertsEnabled = ChkTrayAlerts.IsChecked == true;
            s.AutoDnsRefreshEnabled = ChkAutoDnsRefresh.IsChecked == true;
            s.AutoGamingProfileEnabled = ChkAutoGaming.IsChecked == true;
            s.SuppressBgUpdatesInGame = ChkSuppressBgGame.IsChecked == true;
            s.VpnKillSwitchEnabled = ChkVpnKillSwitch.IsChecked == true;
            s.SmartLagShieldEnabled = ChkSmartLagShield.IsChecked == true;
            s.FirstSeenGuardEnabled = ChkFirstSeenGuard.IsChecked == true;
            s.WinDivertEnabled = ChkWinDivertRx.IsChecked == true;
            s.AlertsEnabled = ChkAlertsEnabled.IsChecked == true;
            PanelAlertTypes.IsEnabled = s.AlertsEnabled;
            s.AlertOnQuota = ChkAlertQuota.IsChecked == true;
            s.AlertOnOutage = ChkAlertOutage.IsChecked == true;
            s.AlertOnHotspotJoin = ChkAlertHotspot.IsChecked == true;
            s.AlertOnUpdate = ChkAlertUpdate.IsChecked == true;
            s.WebhookAlertsEnabled = ChkWebhookAlerts.IsChecked == true;
            s.WebhookUrl = TxtWebhookUrl.Text.Trim();
            if (CmbWebhookFormat.SelectedItem is ComboBoxItem wf && wf.Tag is string fmt) s.WebhookFormat = fmt;
            s.WebhookNotifyIspRestored = ChkWebhookIspRestored.IsChecked == true;
            s.WebhookNotifyLanIntruder = ChkWebhookLanIntruder.IsChecked == true;
            s.MicroDvrEnabled = ChkMicroDvrEnabled.IsChecked == true;
            s.BurstGuardEnabled = ChkBurstGuardEnabled.IsChecked == true;
            s.NightlyMaxDlEnabled = ChkNightlyMaxDl.IsChecked == true;
            if (CmbNightlyStartHour.SelectedItem is ComboBoxItem ns && ns.Tag is int sh) s.NightlyMaxDlStartHour = sh;
            if (CmbNightlyEndHour.SelectedItem is ComboBoxItem ne && ne.Tag is int eh) s.NightlyMaxDlEndHour = eh;
            s.IspCapAutoThrottleEnabled = ChkIspAutoThrottle90.IsChecked == true;
            SettingsService.Instance.Save();
            RefreshSettingsHealthPills();
        }

        private void RenderWifiHistoryChart()
        {
            if (PanelDns.Visibility != Visibility.Visible) return;
            var hist = App.CurrentApp?.GetWifiHistory();
            bool wifiUp = App.CurrentApp?.LatestWifi?.IsConnected == true;
            if (!wifiUp || hist == null || hist.Count < 2)
            {
                LineWifiSignal.Points = new PointCollection();
                LineWifiRate.Points = new PointCollection();
                TxtWifiChartEmpty.Text = !wifiUp ? "Ethernet active — Wi-Fi chart idle" : "Collecting Wi-Fi signal samples...";
                TxtWifiChartEmpty.Visibility = Visibility.Visible;
                return;
            }
            TxtWifiChartEmpty.Visibility = Visibility.Collapsed;
            double w = WifiHistoryCanvas.ActualWidth > 10 ? WifiHistoryCanvas.ActualWidth : 540;
            double h = WifiHistoryCanvas.ActualHeight > 10 ? WifiHistoryCanvas.ActualHeight : 44;
            LineWifiSignal.Points = BuildPoints(hist.Select(x => (double)x.SignalPercent).ToArray(), w, h, 100);
            double maxRate = Math.Max(100, hist.Max(x => Math.Max(x.RxMbps, x.TxMbps)));
            LineWifiRate.Points = BuildPoints(hist.Select(x => x.RxMbps).ToArray(), w, h, maxRate);
        }

        private List<DnsTailEntry> _latestDnsTail = new();

        private async void BtnRefreshDnsTail_Click(object sender, RoutedEventArgs e)
        {
            _latestDnsTail = await LanGuardAndDnsTailService.FetchDisplayDnsTailAsync();
            ApplyDnsTailFilter();
        }

        private void TxtDnsTailSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            TxtDnsTailPlaceholder.Visibility = string.IsNullOrEmpty(TxtDnsTailSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
            ApplyDnsTailFilter();
        }

        private void ApplyDnsTailFilter()
        {
            string q = (TxtDnsTailSearch.Text ?? "").Trim();
            var filtered = string.IsNullOrEmpty(q)
                ? _latestDnsTail
                : _latestDnsTail.Where(d => d.Domain.Contains(q, StringComparison.OrdinalIgnoreCase) || d.Summary.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            LstDnsTail.ItemsSource = filtered;
            TxtEmptyDnsTail.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void BtnSinkholeDomain_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string domain || string.IsNullOrWhiteSpace(domain)) return;
            var s = SettingsService.Instance.Current;
            string dom = domain.Trim().ToLowerInvariant();
            if (!s.CustomBlockedDomains.Contains(dom, StringComparer.OrdinalIgnoreCase))
                s.CustomBlockedDomains.Add(dom);
            s.HostsBlockerEnabled = true;
            _loading = true; ChkHostsEnabled.IsChecked = true; _loading = false;
            SettingsService.Instance.Save(notify: false);
            var res = await HostsBlockerService.ApplyHostsRulesAsync(s);
            TxtFooterStatus.Text = $"Sinkholed {dom} · {res.Detail}";
        }

        private void BtnCommandPalette_Click(object sender, RoutedEventArgs e) => OpenCommandPalette();

        private void OpenCommandPalette()
        {
            var win = new CommandPaletteWindow { Owner = this };
            if (win.ShowDialog() == true && !string.IsNullOrWhiteSpace(win.ExecutedCommandText))
            {
                _ = ExecutePaletteCommandAsync(win.ExecutedCommandText);
            }
        }

        private async Task ExecutePaletteCommandAsync(string raw)
        {
            var cmd = CommandPaletteService.ParseCommand(raw);
            var s = SettingsService.Instance.Current;
            switch (cmd.Kind)
            {
                case PaletteActionKind.BlockApp:
                case PaletteActionKind.AllowApp:
                case PaletteActionKind.CapApp:
                case PaletteActionKind.LanOnlyApp:
                    var apps = App.CurrentApp?.LatestApps ?? Array.Empty<AppNetworkEntry>();
                    var match = apps.FirstOrDefault(a => a.AppName.Contains(cmd.Target, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(a.ExePath));
                    if (match == null) { TxtFooterStatus.Text = $"Palette: app '{cmd.Target}' not active"; return; }
                    if (!s.AppRules.TryGetValue(match.ExePath, out var rule))
                    {
                        rule = new AppNetworkRule { ExePath = match.ExePath, AppName = match.AppName };
                        s.AppRules[match.ExePath] = rule;
                    }
                    if (cmd.Kind == PaletteActionKind.BlockApp) { rule.Action = NetRuleAction.Block; rule.Zone = NetZone.Any; }
                    else if (cmd.Kind == PaletteActionKind.AllowApp) { rule.Action = NetRuleAction.Allow; rule.Zone = NetZone.Any; }
                    else if (cmd.Kind == PaletteActionKind.LanOnlyApp) { rule.Action = NetRuleAction.Block; rule.Zone = NetZone.Internet; }
                    else { rule.Action = NetRuleAction.Allow; rule.ThrottleKbps = cmd.NumericArg; rule.UploadThrottleKbps = cmd.NumericArg; }
                    SettingsService.Instance.Save();
                    await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: cmd.Kind == PaletteActionKind.CapApp);
                    TxtFooterStatus.Text = $"Palette: {cmd.Kind} -> {match.AppName}";
                    break;
                case PaletteActionKind.SnoozeRules:
                    await ToggleSnoozeMinutesAsync(cmd.NumericArg);
                    break;
                case PaletteActionKind.ExportIspReport:
                    ExportIspSupportReport();
                    break;
                case PaletteActionKind.RepairFlush:
                    bool flushed = await TcpTuningAndAdapterService.FlushDnsAndArpAsync();
                    TxtFooterStatus.Text = flushed ? "Palette: Flushed DNS & ARP cache" : "DNS & ARP flush requires Admin";
                    break;
                case PaletteActionKind.DiscoverMtu:
                    TabDns.IsChecked = true;
                    BtnDiscoverMtu_Click(this, new RoutedEventArgs());
                    break;
                case PaletteActionKind.ProbeRegions:
                    TabGame.IsChecked = true;
                    BtnProbeRegions_Click(this, new RoutedEventArgs());
                    break;
                case PaletteActionKind.ToggleSimpleMode:
                    s.SimpleUiMode = cmd.BoolArg;
                    SettingsService.Instance.Save(notify: false);
                    ApplySimpleProUi(s.SimpleUiMode);
                    TxtFooterStatus.Text = s.SimpleUiMode ? "Palette: Simple Mode" : "Palette: Pro Mode";
                    break;
                case PaletteActionKind.FocusMinutes:
                    if (App.CurrentApp != null) await App.CurrentApp.ToggleFocusReserveAsync(cmd.NumericArg);
                    TxtFooterStatus.Text = $"Palette: Focus {cmd.NumericArg}m toggled";
                    break;
                case PaletteActionKind.DnsPreset:
                    var preset = DnsService.Presets.FirstOrDefault(p => p.Id.Contains(cmd.Target, StringComparison.OrdinalIgnoreCase) || p.Name.Contains(cmd.Target, StringComparison.OrdinalIgnoreCase));
                    var nic = NetworkMonitorService.GetAdapters().FirstOrDefault(a => a.IsUp);
                    if (preset != null && nic != null)
                    {
                        bool ok = await Task.Run(() => DnsService.ApplyPreset(nic.Name, preset, ChkEnableDoh.IsChecked == true));
                        TxtFooterStatus.Text = ok ? $"Palette: DNS -> {preset.Name}" : "DNS change requires Admin";
                    }
                    break;
                case PaletteActionKind.FreezeToggle:
                    if (App.CurrentApp != null) await App.CurrentApp.ToggleKillSwitchAsync(cmd.BoolArg);
                    BtnFreezeToggle.Content = LocalizationService.Get(s.KillSwitchActive ? "Tb_Unfreeze" : "Tb_Freeze");
                    break;
                case PaletteActionKind.ThemeSwitch:
                    string th = cmd.Target switch
                    {
                        "nord" => "Nord",
                        "dark" => "Dark",
                        "cryotray" => "CryoTray",
                        "cryoutils" => "CryoUtils",
                        "midnight" => "Midnight",
                        "warmpaper" => "WarmPaper",
                        "light" => "Light",
                        _ => "Nord"
                    };
                    s.Theme = th;
                    SettingsService.Instance.Save();
                    ThemeService.Apply(th, s.AccentPreset, s.BorderColorPreset);
                    SelectTag(CmbTheme, th);
                    TxtFooterStatus.Text = $"Palette: Theme -> {th}";
                    break;
                case PaletteActionKind.TraceHost:
                    TabMonitor.IsChecked = true;
                    TxtVisualTraceResult.Visibility = Visibility.Visible;
                    var hops = await PingAndWifiService.RunVisualTracerouteAsync(cmd.Target);
                    TxtVisualTraceResult.Text = string.Join(Environment.NewLine, hops.Select(h => $"{h.HopNumber,2}. {h.IpAddress,-15} | {h.AvgMs}ms"));
                    break;
                case PaletteActionKind.SwitchTab:
                    if (cmd.Target.StartsWith("mon")) TabMonitor.IsChecked = true;
                    else if (cmd.Target.StartsWith("gam")) TabGame.IsChecked = true;
                    else if (cmd.Target.StartsWith("app")) TabApps.IsChecked = true;
                    else if (cmd.Target.StartsWith("rul") || cmd.Target.StartsWith("fil")) TabRules.IsChecked = true;
                    else if (cmd.Target.StartsWith("sta")) TabStats.IsChecked = true;
                    else if (cmd.Target.StartsWith("dns") || cmd.Target.StartsWith("wif")) TabDns.IsChecked = true;
                    else if (cmd.Target.StartsWith("hot")) TabHotspot.IsChecked = true;
                    else if (cmd.Target.StartsWith("set")) TabSettings.IsChecked = true;
                    break;
                case PaletteActionKind.HotspotAction:
                    TabHotspot.IsChecked = true;
                    if (cmd.Target == "repair") BtnRepairIcs_Click(this, new RoutedEventArgs());
                    else if (cmd.Target == "start" && !_hotspotRunning) BtnToggleHotspot_Click(this, new RoutedEventArgs());
                    else if (cmd.Target == "stop" && _hotspotRunning) BtnToggleHotspot_Click(this, new RoutedEventArgs());
                    break;
            }
        }

        private async void BtnTestWebhook_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            s.WebhookUrl = TxtWebhookUrl.Text.Trim();
            SettingsService.Instance.Save(notify: false);
            var res = await WebhookAlertService.SendAlertAsync(s, "test_webhook", "Test Alert", "CryoNet Away-Mode Webhook Ready", "Test alert from CryoNet Settings.", bypassCooldown: true);
            TxtFooterStatus.Text = res.Ok ? "Webhook test delivered ✓" : $"Webhook test failed: {res.Detail}";
        }

        private void BtnSeedBundles_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            foreach (var tpl in AppAutomationBundleService.CreateSeedTemplates())
            {
                if (!s.AutomationBundles.Any(b => b.TriggerProcess.Equals(tpl.TriggerProcess, StringComparison.OrdinalIgnoreCase)))
                {
                    s.AutomationBundles.Add(tpl);
                }
            }
            SettingsService.Instance.Save();
            RefreshAutomationBundlesUi();
            TxtFooterStatus.Text = "Seeded OBS, CS2 & Zoom automation bundles";
        }

        private void BtnAddBundle_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            int cap = int.TryParse(TxtBundleCapKbps.Text, out int c) ? Math.Max(32, c) : 250;
            s.AutomationBundles.Add(new AppAutomationBundle
            {
                Name = string.IsNullOrWhiteSpace(TxtBundleName.Text) ? "Custom Bundle" : TxtBundleName.Text.Trim(),
                TriggerProcess = TxtBundleTrigger.Text.Trim(),
                BoostExesCsv = TxtBundleBoost.Text.Trim(),
                CapExesCsv = TxtBundleCap.Text.Trim(),
                CapKbps = cap,
                Enabled = true
            });
            SettingsService.Instance.Save();
            RefreshAutomationBundlesUi();
        }

        private void BtnToggleBundle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not string id) return;
            var item = SettingsService.Instance.Current.AutomationBundles.FirstOrDefault(x => x.Id == id);
            if (item == null) return;
            item.Enabled = !item.Enabled;
            SettingsService.Instance.Save();
            RefreshAutomationBundlesUi();
        }

        private void BtnDeleteBundle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button b || b.Tag is not string id) return;
            SettingsService.Instance.Current.AutomationBundles.RemoveAll(x => x.Id == id);
            SettingsService.Instance.Save();
            RefreshAutomationBundlesUi();
        }

        private void RefreshAutomationBundlesUi()
        {
            var runningNames = (App.CurrentApp?.LatestApps ?? Array.Empty<AppNetworkEntry>())
                .Select(a => a.AppName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n)
                .ToList();
            CmbBundleRunningApp.ItemsSource = runningNames;

            var list = SettingsService.Instance.Current.AutomationBundles;
            LstAutomationBundles.ItemsSource = list.Select(b => new
            {
                b.Id,
                Title = $"{b.Name} (Trigger: {b.TriggerProcess})",
                Summary = $"Boost: {b.BoostExesCsv} · Cap ({b.CapKbps}K): {b.CapExesCsv}",
                ToggleText = b.Enabled ? "Disable" : "Enable"
            }).ToList();
            TxtEmptyBundles.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void CmbBundleRunningApp_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbBundleRunningApp.SelectedItem is string appName && !string.IsNullOrWhiteSpace(appName))
            {
                TxtBundleTrigger.Text = appName;
            }
        }

        private void BtnBrowseBundleExe_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Executables (*.exe)|*.exe|All Files (*.*)|*.*",
                Title = "Select Trigger Executable"
            };
            if (dlg.ShowDialog() == true)
            {
                TxtBundleTrigger.Text = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
            }
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                RadioButton? targetTab = e.Key switch
                {
                    Key.D1 or Key.NumPad1 => TabMonitor,
                    Key.D2 or Key.NumPad2 => TabGame,
                    Key.D3 or Key.NumPad3 => TabApps,
                    Key.D4 or Key.NumPad4 => TabRules,
                    Key.D5 or Key.NumPad5 => TabStats,
                    Key.D6 or Key.NumPad6 => TabDns,
                    Key.D7 or Key.NumPad7 => TabHotspot,
                    Key.D8 or Key.NumPad8 => TabSettings,
                    _ => null
                };
                if (e.Key == Key.K)
                {
                    OpenCommandPalette();
                    e.Handled = true;
                    return;
                }
                if (targetTab != null)
                {
                    targetTab.IsChecked = true;
                    e.Handled = true;
                    return;
                }
                if (e.Key == Key.F)
                {
                    if (PanelApps.Visibility == Visibility.Visible)
                    {
                        TxtAppFilter.Focus();
                        TxtAppFilter.SelectAll();
                        e.Handled = true;
                    }
                    else if (PanelStats.Visibility == Visibility.Visible && SubPanelConnHistory.Visibility == Visibility.Visible)
                    {
                        TxtHistorySearch.Focus();
                        TxtHistorySearch.SelectAll();
                        e.Handled = true;
                    }
                    else if (PanelStats.Visibility == Visibility.Visible && SubPanelConnLog.Visibility == Visibility.Visible)
                    {
                        TxtLogSearch.Focus();
                        TxtLogSearch.SelectAll();
                        e.Handled = true;
                    }
                }
            }
            else if (e.Key == Key.F1 && Keyboard.Modifiers == ModifierKeys.None)
            {
                BtnShowHelp_Click(sender, e);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && !_isAppDropdownOpen)
            {
                Hide();
                e.Handled = true;
            }
        }

        private async void BtnKillSwitch_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin() || App.CurrentApp == null) return;
            await App.CurrentApp.ToggleKillSwitchAsync();
            bool active = SettingsService.Instance.Current.KillSwitchActive;
            BtnFreezeToggle.Content = LocalizationService.Get(active ? "Tb_Unfreeze" : "Tb_Freeze");
            TxtFooterStatus.Text = active ? "Emergency Internet Freeze ACTIVE (Ctrl+Alt+K)" : "Internet traffic unfrozen";
        }

        private void BtnToggleDock_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            s.MiniDockEnabled = !s.MiniDockEnabled;
            SettingsService.Instance.Save();
        }

        private void BtnShowHelp_Click(object sender, RoutedEventArgs e)
        {
            var win = new HelpShortcutsWindow { Owner = this };
            win.ShowDialog();
        }

        private async void BtnSpeedTest_Click(object sender, RoutedEventArgs e)
        {
            BtnSpeedTest.IsEnabled = false;
            var status = new Progress<string>(msg => TxtCalibrationSummary.Text = msg);
            try
            {
                var res = await LineCalibrationService.RunMultiStreamSpeedTestAsync(SettingsService.Instance.Current.PingTarget, streams: 4, status);
                var s = SettingsService.Instance.Current;
                s.CalibratedDownloadKbps = Math.Max(128, res.DownloadMbps * 1000.0);
                s.CalibratedUploadKbps = Math.Max(64, res.UploadMbps * 1000.0);
                s.CalibratedBaselinePingMs = res.IdlePingMs;
                s.BufferbloatGrade = res.BufferbloatGrade;
                SaveCalibrationForActiveAdapter(s);
                SettingsService.Instance.Save(notify: false);
                TxtCalibrationSummary.Text = $"Multi-Stream SpeedTest: ↓ {res.DownloadMbps:0.0} Mbps · ↑ {res.UploadMbps:0.0} Mbps · Idle {res.IdlePingMs}ms -> Loaded +{res.BufferbloatDeltaMs}ms (Grade {res.BufferbloatGrade})";
                App.CurrentApp?.SpeedTestHistory.AddRecord(new SpeedTestRecord
                {
                    DownloadMbps = res.DownloadMbps,
                    UploadMbps = res.UploadMbps,
                    IdlePingMs = res.IdlePingMs,
                    LoadedPingMs = Math.Max(res.IdlePingMs, res.IdlePingMs + res.BufferbloatDeltaMs),
                    BufferbloatGrade = res.BufferbloatGrade,
                    ModeLabel = "Multi-Stream"
                });
                RenderSpeedTestHistoryUi();
                UpdatePingHealthAndSpeedGuideUi();
            }
            finally
            {
                BtnSpeedTest.IsEnabled = true;
            }
        }

        private async void BtnVisualTrace_Click(object sender, RoutedEventArgs e)
        {
            BtnVisualTrace.IsEnabled = false;
            TxtVisualTraceResult.Visibility = Visibility.Visible;
            TxtVisualTraceResult.Text = $"Tracing route to {SettingsService.Instance.Current.PingTarget} + probing hops...";
            try
            {
                var hops = await PingAndWifiService.RunVisualTracerouteAsync(SettingsService.Instance.Current.PingTarget);
                TxtVisualTraceResult.Text = hops.Count == 0
                    ? "Traceroute returned no reachable hops."
                    : string.Join(Environment.NewLine, hops.Select(h =>
                        $"{h.HopNumber,2}. {h.IpAddress,-15} {(string.IsNullOrEmpty(h.HostName) ? "" : h.HostName + " ")}| Min/Avg/Max {h.MinMs}/{h.AvgMs}/{h.MaxMs}ms · Loss {h.LossPercent}%"));
            }
            finally
            {
                BtnVisualTrace.IsEnabled = true;
            }
        }

        private List<string> _lastOrphanedFwNames = new();

        private async void BtnAuditFirewall_Click(object sender, RoutedEventArgs e)
        {
            TxtFwAuditResult.Visibility = Visibility.Visible;
            TxtFwAuditResult.Text = "Auditing Windows Firewall rules...";
            var issues = await KillSwitchAndAuditService.AuditFirewallConflictsAsync(SettingsService.Instance.Current);
            _lastOrphanedFwNames = issues.Where(i => i.IssueType.StartsWith("Orphaned", StringComparison.Ordinal)).Select(i => i.RuleName).ToList();
            BtnCleanOrphans.Visibility = _lastOrphanedFwNames.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            TxtFwAuditResult.Text = issues.Count == 0
                ? "Firewall audit clean: zero conflicts or orphaned CryoNet rules found."
                : string.Join(Environment.NewLine, issues.Take(8).Select(i => $"[{i.IssueType}] {i.RuleName} ({i.Direction}/{i.Action})"));
        }

        private async void BtnCleanOrphans_Click(object sender, RoutedEventArgs e)
        {
            if (_lastOrphanedFwNames.Count == 0) return;
            bool ok = await KillSwitchAndAuditService.CleanupOrphanedCryoNetRulesAsync(_lastOrphanedFwNames);
            TxtFooterStatus.Text = ok ? $"Removed {_lastOrphanedFwNames.Count} orphaned rule(s)" : "Cleanup requires Admin permission";
            BtnAuditFirewall_Click(sender, e);
        }

        private async void HostsToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading || !RequireUnlockedPin()) return;
            var s = SettingsService.Instance.Current;
            s.HostsBlockerEnabled = ChkHostsEnabled.IsChecked == true;
            s.HostsBlockAds = ChkHostsAds.IsChecked == true;
            s.HostsBlockTelemetry = ChkHostsTelemetry.IsChecked == true;
            SettingsService.Instance.Save(notify: false);
            var res = await HostsBlockerService.ApplyHostsRulesAsync(s);
            TxtFooterStatus.Text = res.Detail;
        }

        private async void BtnAddCustomHostsDomain_Click(object sender, RoutedEventArgs e)
        {
            string dom = TxtCustomHostsDomain.Text.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(dom) || dom.Contains(' ') || !dom.Contains('.'))
            {
                TxtFooterStatus.Text = "Enter valid domain (e.g. ads.example.com)";
                return;
            }
            var s = SettingsService.Instance.Current;
            if (!s.CustomBlockedDomains.Contains(dom, StringComparer.OrdinalIgnoreCase))
                s.CustomBlockedDomains.Add(dom);
            s.HostsBlockerEnabled = true;
            _loading = true; ChkHostsEnabled.IsChecked = true; _loading = false;
            SettingsService.Instance.Save(notify: false);
            TxtCustomHostsDomain.Text = "";
            var res = await HostsBlockerService.ApplyHostsRulesAsync(s);
            TxtFooterStatus.Text = res.Detail;
        }

        private void BtnRestoreHosts_Click(object sender, RoutedEventArgs e)
        {
            bool ok = HostsBlockerService.RestoreHostsBackup();
            TxtFooterStatus.Text = ok ? "Restored original Windows hosts backup" : "No backup found or Admin required";
        }

        private void ChkInfoHashGuard_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading || !RequireUnlockedPin() || string.IsNullOrEmpty(_selectedAppExe)) return;
            var s = SettingsService.Instance.Current;
            s.AppRules.TryGetValue(_selectedAppExe, out var rule);
            rule ??= new AppNetworkRule { ExePath = _selectedAppExe, AppName = System.IO.Path.GetFileNameWithoutExtension(_selectedAppExe) };
            rule.EnforceHashGuard = ChkInfoHashGuard.IsChecked == true;
            if (rule.EnforceHashGuard && string.IsNullOrEmpty(rule.Sha256Hash))
            {
                rule.Sha256Hash = SecurityAndDiagnosticsService.ComputeFileSha256(_selectedAppExe);
            }
            s.AppRules[_selectedAppExe] = rule;
            SettingsService.Instance.Save(notify: false);
            TxtFooterStatus.Text = rule.EnforceHashGuard ? $"Hash Guard armed for {rule.AppName}" : $"Hash Guard disabled for {rule.AppName}";
        }

        private void BtnRecordTimeline_Click(object sender, RoutedEventArgs e)
        {
            var stats = App.CurrentApp?.StatsService;
            if (stats == null) return;
            if (!stats.IsRecordingTimeline)
            {
                stats.StartTimelineRecording();
                BtnRecordTimeline.Content = LocalizationService.Get("Stats_StopFlow");
                BtnExportTimeline.Visibility = Visibility.Collapsed;
                TxtFooterStatus.Text = "Recording live socket timeline...";
            }
            else
            {
                var captured = stats.StopTimelineRecording();
                BtnRecordTimeline.Content = LocalizationService.Get("Stats_RecordFlow");
                BtnExportTimeline.Visibility = captured.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                TxtFooterStatus.Text = $"Captured {captured.Count} connection flow(s)";
            }
        }

        private void BtnExportTimeline_Click(object sender, RoutedEventArgs e)
        {
            var stats = App.CurrentApp?.StatsService;
            if (stats == null) return;
            var dlg = new SaveFileDialog
            {
                Filter = "CSV Timeline (*.csv)|*.csv|JSON Timeline (*.json)|*.json",
                FileName = $"CryoNet-Flows-{DateTime.Now:yyyyMMdd-HHmm}.csv"
            };
            if (dlg.ShowDialog() != true) return;
            stats.ExportTimeline(dlg.FileName);
            TxtFooterStatus.Text = "Exported recorded connection timeline";
        }

        private async void BtnDualStackTest_Click(object sender, RoutedEventArgs e)
        {
            BtnDualStackTest.IsEnabled = false;
            TxtDnsLeakResult.Text = "Testing IPv4, IPv6, and DNS port 53 integrity...";
            TxtDnsLeakResult.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            try
            {
                var res = await PingAndWifiService.RunDualStackTestAsync();
                TxtDnsLeakResult.Text = res.Summary;
                TxtDnsLeakResult.SetResourceReference(TextBlock.ForegroundProperty, res.Port53Hijacked ? "DangerBrush" : "SuccessBrush");
            }
            finally
            {
                BtnDualStackTest.IsEnabled = true;
            }
        }

        private async void BtnRefreshDisplayDns_Click(object sender, RoutedEventArgs e)
        {
            var list = await Task.Run(() => NetworkMonitorService.GetDisplayDnsSnapshot(forceRefresh: true));
            LstDisplayDnsCache.ItemsSource = list.Take(24).Select(x => $"{x.Domain} ({x.RecordType}) -> {x.IpAddress} [TTL {x.TtlSeconds}s]").ToList();
        }

        private void BtnRenameLanDevice_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string mac || string.IsNullOrWhiteSpace(mac)) return;
            string current = SettingsService.Instance.Current.LanDeviceAliases.TryGetValue(mac, out var al) ? al : "";
            string next = Microsoft.VisualBasic.Interaction.InputBox($"Alias for MAC {mac}:", "CryoNet LAN Device Alias", current);
            if (!string.IsNullOrWhiteSpace(next))
            {
                SettingsService.Instance.Current.LanDeviceAliases[mac] = next.Trim();
                SettingsService.Instance.Save(notify: false);
                BtnScanLanDevices_Click(sender, e);
            }
        }

        private void BtnWakeLanDevice_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string mac || string.IsNullOrWhiteSpace(mac)) return;
            bool ok = HotspotService.SendWakeOnLan(mac);
            TxtFooterStatus.Text = ok ? $"Sent Wake-on-LAN magic packet to {mac}" : $"WoL failed for {mac}";
        }

        private void CmbTrayBadgeMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (Enum.TryParse<TrayBadgeMode>((CmbTrayBadgeMode.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var mode))
            {
                SettingsService.Instance.Current.TrayBadgeMode = mode;
                SettingsService.Instance.Save();
            }
        }

        private void CmbTrayClickAction_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (Enum.TryParse<TrayLeftClickAction>((CmbTrayClickAction.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var action))
            {
                SettingsService.Instance.Current.TrayLeftClickAction = action;
                SettingsService.Instance.Save();
            }
        }

        private void BtnSaveIspCap_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            if (double.TryParse(TxtIspCapGb.Text.Trim(), out double gb) && gb >= 0) s.IspMonthlyCapGb = gb;
            if (int.TryParse(TxtIspBillingDay.Text.Trim(), out int day)) s.IspBillingDay = Math.Clamp(day, 1, 28);
            SettingsService.Instance.Save(notify: false);
            UpdateIspCapMonitorUi();
            TxtFooterStatus.Text = s.IspMonthlyCapGb > 0 ? $"ISP Monthly Cap: {s.IspMonthlyCapGb:0.#} GB (Day {s.IspBillingDay})" : "ISP Monthly Cap disabled";
        }

        private async void BtnInstallWinDivert_Click(object sender, RoutedEventArgs e)
        {
            BtnInstallWinDivert.IsEnabled = false;
            TxtFooterStatus.Text = LocalizationService.Get("WinDivert_Downloading");
            var res = await WinDivertShaperService.DownloadAndInstallDriverAsync();
            BtnInstallWinDivert.Content = LocalizationService.Get(res.Ok ? "WinDivert_Ready" : "WinDivert_Retry");
            BtnInstallWinDivert.IsEnabled = !res.Ok;
            TxtFooterStatus.Text = res.Detail;
        }

        private async void BtnGamePingMatrix_Click(object sender, RoutedEventArgs e)
        {
            BtnGamePingMatrix.IsEnabled = false;
            TxtGameMatrixResult.Visibility = Visibility.Visible;
            TxtGameMatrixResult.Text = "Pinging game server regions...";
            try
            {
                var results = await PingAndWifiService.ProbeGameMatrixAsync();
                TxtGameMatrixResult.Text = string.Join(Environment.NewLine,
                    results.Select(r => $"{r.Region,-3} · {r.Name,-17} {(r.Reachable ? $"{r.LatencyMs} ms" : "Timeout")} ({r.Host})"));
            }
            finally
            {
                BtnGamePingMatrix.IsEnabled = true;
            }
        }

        private async void BtnRenewDhcp_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            TxtFooterStatus.Text = "Renewing DHCP IP lease...";
            bool ok = await TcpTuningAndAdapterService.RenewDhcpAsync();
            await RefreshAdapterOverviewAsync();
            TxtFooterStatus.Text = ok ? "DHCP lease renewed" : "DHCP renew failed or timed out";
        }

        private async void BtnRestartAdapter_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            var ov = TcpTuningAndAdapterService.GetAdapterOverview(SettingsService.Instance.Current.SelectedAdapterId);
            if (string.IsNullOrWhiteSpace(ov.Name)) return;
            TxtFooterStatus.Text = $"Restarting adapter {ov.Name}...";
            bool ok = await TcpTuningAndAdapterService.RestartAdapterAsync(ov.Name);
            await RefreshAdapterOverviewAsync();
            TxtFooterStatus.Text = ok ? $"Adapter restarted: {ov.Name}" : "Adapter restart requires Admin or failed";
        }

        private async void BtnResetWinsock_Click(object sender, RoutedEventArgs e)
        {
            if (!RequireUnlockedPin()) return;
            if (MessageBox.Show("Reset Windows Winsock catalog? A PC restart may be needed afterward.",
                "CryoNet Network Repair", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            TxtFooterStatus.Text = "Resetting Winsock catalog...";
            bool ok = await TcpTuningAndAdapterService.ResetWinsockAsync();
            TxtFooterStatus.Text = ok ? "Winsock reset complete (reboot recommended)" : "Winsock reset requires Admin or failed";
        }

        private void RenderTrafficSlotsBar()
        {
            var sl = App.CurrentApp?.LatestSlots;
            if (sl == null || sl.TotalBps <= 0)
            {
                ColSlotGame.Width = new GridLength(1, GridUnitType.Star);
                ColSlotVoip.Width = new GridLength(1, GridUnitType.Star);
                ColSlotStream.Width = new GridLength(1, GridUnitType.Star);
                ColSlotBrowser.Width = new GridLength(1, GridUnitType.Star);
                ColSlotCloud.Width = new GridLength(1, GridUnitType.Star);
                ColSlotMail.Width = new GridLength(1, GridUnitType.Star);
                ColSlotP2p.Width = new GridLength(1, GridUnitType.Star);
                ColSlotSys.Width = new GridLength(1, GridUnitType.Star);
                TxtSlotsDetail.Text = "Waiting for active app traffic...";
                return;
            }
            double t = sl.TotalBps;
            ColSlotGame.Width = new GridLength(Math.Max(0.02, sl.GamingBps / t), GridUnitType.Star);
            ColSlotVoip.Width = new GridLength(Math.Max(0.02, sl.VoipBps / t), GridUnitType.Star);
            ColSlotStream.Width = new GridLength(Math.Max(0.02, sl.StreamingBps / t), GridUnitType.Star);
            ColSlotBrowser.Width = new GridLength(Math.Max(0.02, sl.BrowserBps / t), GridUnitType.Star);
            ColSlotCloud.Width = new GridLength(Math.Max(0.02, sl.CloudUpdatesBps / t), GridUnitType.Star);
            ColSlotMail.Width = new GridLength(Math.Max(0.02, sl.MailRemoteBps / t), GridUnitType.Star);
            ColSlotP2p.Width = new GridLength(Math.Max(0.02, sl.P2pDownloadBps / t), GridUnitType.Star);
            ColSlotSys.Width = new GridLength(Math.Max(0.02, sl.SystemOtherBps / t), GridUnitType.Star);

            var unit = SettingsService.Instance.Current.RateUnitMode;
            TxtSlotsLegend.Text = $"Game {sl.GamingBps * 100 / t:0}% · VoIP {sl.VoipBps * 100 / t:0}% · Web {sl.BrowserBps * 100 / t:0}% · DL {sl.P2pDownloadBps * 100 / t:0}%";
            var parts = new List<string>();
            if (sl.GamingBps > 0) parts.Add($"Gaming {NetworkMonitorService.FormatSpeed(sl.GamingBps, unit)} ({sl.TopGamingApp})");
            if (sl.VoipBps > 0) parts.Add($"VoIP {NetworkMonitorService.FormatSpeed(sl.VoipBps, unit)} ({sl.TopVoipApp})");
            if (sl.StreamingBps > 0) parts.Add($"Stream {NetworkMonitorService.FormatSpeed(sl.StreamingBps, unit)} ({sl.TopStreamingApp})");
            if (sl.BrowserBps > 0) parts.Add($"Web {NetworkMonitorService.FormatSpeed(sl.BrowserBps, unit)} ({sl.TopBrowserApp})");
            if (sl.CloudUpdatesBps > 0) parts.Add($"Cloud/Updates {NetworkMonitorService.FormatSpeed(sl.CloudUpdatesBps, unit)}");
            if (sl.P2pDownloadBps > 0) parts.Add($"P2P/DL {NetworkMonitorService.FormatSpeed(sl.P2pDownloadBps, unit)} ({sl.TopP2pApp})");
            if (sl.SystemOtherBps > 0 && parts.Count < 4) parts.Add($"System {NetworkMonitorService.FormatSpeed(sl.SystemOtherBps, unit)}");
            TxtSlotsDetail.Text = parts.Count > 0 ? string.Join(" · ", parts) : "Idle";
        }

        private static void SaveCalibrationForActiveAdapter(NetSettings s)
        {
            string key = string.IsNullOrWhiteSpace(s.SelectedAdapterId) ? "__default__" : s.SelectedAdapterId;
            s.AdapterCalibrations[key] = new AdapterCalibrationEntry
            {
                DownloadKbps = s.CalibratedDownloadKbps,
                UploadKbps = s.CalibratedUploadKbps,
                BaselinePingMs = s.CalibratedBaselinePingMs,
                BufferbloatGrade = s.BufferbloatGrade
            };
        }

        private void BtnResetCalibration_Click(object sender, RoutedEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            s.CalibratedDownloadKbps = 0;
            s.CalibratedUploadKbps = 0;
            s.CalibratedBaselinePingMs = 0;
            s.BufferbloatGrade = "";
            string key = string.IsNullOrWhiteSpace(s.SelectedAdapterId) ? "__default__" : s.SelectedAdapterId;
            s.AdapterCalibrations.Remove(key);
            SettingsService.Instance.Save();
            TxtCalibrationSummary.Text = "Calibration cleared. Run Calibrate Line & Bufferbloat when ready.";
            PnlLineUtilization.Visibility = Visibility.Collapsed;
            UpdatePingHealthAndSpeedGuideUi();
            TxtFooterStatus.Text = "Line calibration cleared";
        }

        private async void BtnCalibrateLine_Click(object sender, RoutedEventArgs e)
        {
            BtnCalibrateLine.IsEnabled = false;
            var s = SettingsService.Instance.Current;
            var prog = new Progress<string>(msg => TxtCalibrationSummary.Text = msg);
            try
            {
                var res = await LineCalibrationService.RunCalibrationAsync(s.PingTarget, prog);
                s.CalibratedDownloadKbps = Math.Round(res.DownloadMbps * 1000.0);
                s.CalibratedUploadKbps = Math.Round(res.UploadMbps * 1000.0);
                s.CalibratedBaselinePingMs = res.IdlePingMs;
                s.BufferbloatGrade = res.BufferbloatGrade;
                SaveCalibrationForActiveAdapter(s);
                SettingsService.Instance.Save(notify: false);
                TxtCalibrationSummary.Text = $"Calibrated: ↓ {res.DownloadMbps:0.0} Mbps · ↑ {res.UploadMbps:0.0} Mbps · Idle {res.IdlePingMs} ms · Bufferbloat Grade {res.BufferbloatGrade} (+{res.BufferbloatDeltaMs} ms)";
                App.CurrentApp?.SpeedTestHistory.AddRecord(new SpeedTestRecord
                {
                    DownloadMbps = res.DownloadMbps,
                    UploadMbps = res.UploadMbps,
                    IdlePingMs = res.IdlePingMs,
                    LoadedPingMs = Math.Max(res.IdlePingMs, res.IdlePingMs + res.BufferbloatDeltaMs),
                    BufferbloatGrade = res.BufferbloatGrade,
                    ModeLabel = "Calibration"
                });
                RenderSpeedTestHistoryUi();
                TxtFooterStatus.Text = $"Bufferbloat Grade {res.BufferbloatGrade} · Favor Ping ceiling {LineCalibrationService.ComputeFavorPingCapKbps(s)} KB/s";
            }
            finally
            {
                BtnCalibrateLine.IsEnabled = true;
            }
        }

        private async void BtnProbeMultiHop_Click(object sender, RoutedEventArgs e)
        {
            BtnProbeMultiHop.IsEnabled = false;
            TxtMultiHopSummary.Text = "Probing TTL Hop 1 (Router), Hop 2 (ISP) and Target...";
            try
            {
                var res = await PingAndWifiService.ProbeMultiHopAsync(SettingsService.Instance.Current.PingTarget);
                TxtMultiHopSummary.Text = res.Verdict;
            }
            finally
            {
                BtnProbeMultiHop.IsEnabled = true;
            }
        }

        private async void BtnRunSpd_Click(object sender, RoutedEventArgs e) => await ExecuteSpdCommandAsync(TxtSpdInput.Text);
        private async void BtnSpdQuick_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string cmd)
            {
                TxtSpdInput.Text = cmd;
                await ExecuteSpdCommandAsync(cmd);
            }
        }
        private async void TxtSpdInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await ExecuteSpdCommandAsync(TxtSpdInput.Text);
            }
            else if (e.Key == Key.Up && _spdHistory.Count > 0)
            {
                e.Handled = true;
                if (_spdHistoryIdx < 0) _spdHistoryIdx = _spdHistory.Count - 1;
                else _spdHistoryIdx = Math.Max(0, _spdHistoryIdx - 1);
                TxtSpdInput.Text = _spdHistory[_spdHistoryIdx];
                TxtSpdInput.CaretIndex = TxtSpdInput.Text.Length;
            }
            else if (e.Key == Key.Down && _spdHistory.Count > 0 && _spdHistoryIdx >= 0)
            {
                e.Handled = true;
                _spdHistoryIdx++;
                if (_spdHistoryIdx >= _spdHistory.Count)
                {
                    _spdHistoryIdx = -1;
                    TxtSpdInput.Text = "";
                }
                else
                {
                    TxtSpdInput.Text = _spdHistory[_spdHistoryIdx];
                    TxtSpdInput.CaretIndex = TxtSpdInput.Text.Length;
                }
            }
        }

        private async Task ExecuteSpdCommandAsync(string cmd)
        {
            if (App.CurrentApp == null) return;
            string trimmed = (cmd ?? "").Trim();
            if (!string.IsNullOrEmpty(trimmed) && (_spdHistory.Count == 0 || _spdHistory[^1] != trimmed))
            {
                _spdHistory.Add(trimmed);
                if (_spdHistory.Count > 40) _spdHistory.RemoveAt(0);
            }
            _spdHistoryIdx = -1;

            TxtSpdOutput.Text = await SpdConsoleService.ExecuteAsync(
                trimmed,
                SettingsService.Instance.Current,
                App.CurrentApp.LatestApps,
                App.CurrentApp.LatestSnapshot,
                calibrateAction: null,
                pingStats: App.CurrentApp.LatestPingStats,
                slots: App.CurrentApp.LatestSlots,
                resetPingStatsAction: App.CurrentApp.ResetPingStats,
                rulesChangedAction: () => Dispatcher.BeginInvoke(new Action(() =>
                {
                    LoadSettingsUi();
                    RefreshRulesLists();
                })));
        }

        private void BtnDismissUpdateBanner_Click(object sender, RoutedEventArgs e) => BannerUpdateSuccess.Visibility = Visibility.Collapsed;

        private void UpdatePrefs_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            s.AutoCheckUpdates = ChkAutoCheckUpdates.IsChecked == true;
            s.AutoInstallUpdates = ChkAutoInstallUpdates.IsChecked == true;
            s.SaveRollbackOnUpdate = ChkSaveRollback.IsChecked == true;
            SettingsService.Instance.Save(notify: false);
        }

        private void CmbUpdateChannel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.UpdateChannel =
                (CmbUpdateChannel.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Stable";
            SettingsService.Instance.Save(notify: false);
        }

        private void SyncUpdateStatusUi()
        {
            var st = UpdateStatusService.Instance;
            TxtUpdateStatusDetail.Text = st.Outcome switch
            {
                UpdateCheckOutcome.Available => $"Update v{st.Version} available ({st.Detail})",
                UpdateCheckOutcome.UpToDate => $"Up to date (v{UpdaterService.CurrentVersion})",
                UpdateCheckOutcome.RateLimited => st.Detail,
                UpdateCheckOutcome.Failed => $"Check note: {st.Detail}",
                _ => $"Current v{UpdaterService.CurrentVersion} · ZerroDevs/CryoNet"
            };
            TxtLastChecked.Text = st.LastCheckedUtc.HasValue
                ? $"Last checked: {st.LastCheckedUtc.Value.ToLocalTime():yyyy-MM-dd HH:mm}"
                : "Last checked: Never";
            RefreshUpdateCacheAndRollbackUi();
        }

        private void RefreshUpdateCacheAndRollbackUi()
        {
            long cached = UpdaterService.GetDownloadCacheBytes();
            BtnClearUpdateCache.Visibility = cached > 0 ? Visibility.Visible : Visibility.Collapsed;
            BtnClearUpdateCache.ToolTip = $"Delete {cached / (1024.0 * 1024.0):0.1} MB of cached update installers";

            bool ready = UpdaterService.IsBackupReady;
            string? bVer = UpdaterService.BackupVersion;
            TxtRollbackStatus.Text = ready
                ? $"Rollback ready: v{bVer ?? "previous"}"
                : "No rollback backup saved";
            BtnRestoreRollback.IsEnabled = ready;
            BtnDeleteBackup.IsEnabled = ready;
        }

        private void RefreshSettingsHealthPills()
        {
            var s = SettingsService.Instance.Current;
            bool startOn = s.StartWithWindows || StartupAndAlertService.IsStartupEnabled();
            bool elevated = FirewallAndQosService.IsElevated();

            TxtPillStartup.Text = startOn
                ? (StartupAndAlertService.IsElevated() ? "Startup: Admin Task" : "Startup: Registry")
                : "Startup: Off";
            TxtPillAdmin.Text = elevated ? "QoS: Admin Active" : "QoS: Standard Mode";
            TxtPillFirewall.Text = s.BlockerAskMode ? "Firewall: Ask Mode" : "Firewall: Silent";
            TxtPillAutoGame.Text = s.AutoGamingProfileEnabled ? "Auto-Game: On" : "Auto-Game: Off";
        }

        private void BtnClearUpdateCache_Click(object sender, RoutedEventArgs e)
        {
            int n = UpdaterService.ClearDownloadCache();
            RefreshUpdateCacheAndRollbackUi();
            TxtFooterStatus.Text = $"Cleared {n} cached installer file(s)";
        }

        private void BtnDeleteBackup_Click(object sender, RoutedEventArgs e)
        {
            UpdaterService.DeleteBackup();
            RefreshUpdateCacheAndRollbackUi();
            TxtFooterStatus.Text = "Rollback backup removed";
        }

        private void BtnExportProfile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "CryoNet Profile (*.json)|*.json",
                FileName = $"CryoNet-Profile-{DateTime.Now:yyyyMMdd}.json"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                ProfileRecoveryService.ExportProfileBundle(SettingsService.Instance.Current, dlg.FileName);
                TxtFooterStatus.Text = $"Exported CryoNet profile to {System.IO.Path.GetFileName(dlg.FileName)}";
            }
            catch (Exception ex)
            {
                TxtFooterStatus.Text = $"Export failed: {ex.Message}";
            }
        }

        private async void BtnImportProfile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "CryoNet Profile (*.json)|*.json" };
            if (dlg.ShowDialog() != true) return;
            var res = ProfileRecoveryService.ImportProfileBundle(dlg.FileName);
            if (!res.Ok || res.Settings == null)
            {
                TxtFooterStatus.Text = res.Message;
                return;
            }
            SettingsService.Instance.ReplaceAll(res.Settings);
            await FirewallAndQosService.SyncAllRulesAsync(SettingsService.Instance.Current);
            LoadSettingsUi();
            RefreshRulesLists();
            TxtFooterStatus.Text = res.Message;
        }

        private async void BtnPanicRecovery_Click(object sender, RoutedEventArgs e)
        {
            var confirm = MessageBox.Show(
                "Reset all CryoNet firewall rules, QoS caps, kill-switches, hosts blocks, and restore DHCP DNS?",
                "CryoNet Safe Panic Recovery",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            var app = App.CurrentApp;
            var adapters = app?.LatestAdapters ?? Array.Empty<NetworkAdapterItem>();
            bool ok = await ProfileRecoveryService.RunPanicRecoveryAsync(SettingsService.Instance.Current, adapters, app?.WinDivert);
            LoadSettingsUi();
            BtnFreezeToggle.Content = LocalizationService.Get("Tb_Freeze");
            await RefreshDohStatusAsync();
            TxtFooterStatus.Text = ok
                ? "Safe Panic Recovery completed — firewall, QoS, hosts & DHCP restored"
                : "Panic Recovery ran (some actions require Administrator elevation)";
        }

        private void BtnExportDiagnostics_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "Diagnostics Bundle (*.zip)|*.zip",
                FileName = $"CryoNet-Diagnostics-{DateTime.Now:yyyyMMdd-HHmm}.zip"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                SecurityAndDiagnosticsService.CreateDiagnosticsBundle(
                    dlg.FileName,
                    SettingsService.Instance.Current,
                    App.CurrentApp?.StatsService,
                    SettingsService.Instance.Current.SelectedAdapterId);
                TxtFooterStatus.Text = "Exported redacted diagnostics ZIP";
            }
            catch (Exception ex)
            {
                TxtFooterStatus.Text = $"Diagnostics export error: {ex.Message}";
            }
        }

        private void RefreshNetProfilesList()
        {
            var list = SettingsService.Instance.Current.NetworkProfiles;
            LstNetProfiles.ItemsSource = list.Select(p => new NetProfileRowVm
            {
                Id = p.Id,
                Title = $"{p.Name} ({p.MatchKey})",
                Subtitle = $"Profile: {p.ShapingProfile}{(p.EnableAskMode ? " · Ask Mode" : "")}{(p.BlockLocalNetworkShares ? " · Share Shield" : "")}"
            }).ToList();
        }

        private void BtnUseCurrentNetKey_Click(object sender, RoutedEventArgs e)
        {
            var wifi = App.CurrentApp?.LatestWifi;
            if (wifi != null && wifi.IsConnected && !string.IsNullOrWhiteSpace(wifi.Ssid))
            {
                TxtNetProfileKey.Text = wifi.Ssid;
                if (string.IsNullOrWhiteSpace(TxtNetProfileName.Text)) TxtNetProfileName.Text = wifi.Ssid;
                return;
            }
            var ov = TcpTuningAndAdapterService.GetAdapterOverview(SettingsService.Instance.Current.SelectedAdapterId);
            if (!string.IsNullOrWhiteSpace(ov.GatewayAddress) && ov.GatewayAddress != "-")
            {
                TxtNetProfileKey.Text = ov.GatewayAddress;
                if (string.IsNullOrWhiteSpace(TxtNetProfileName.Text)) TxtNetProfileName.Text = ov.Name;
            }
        }

        private void BtnAddNetProfile_Click(object sender, RoutedEventArgs e)
        {
            string name = TxtNetProfileName.Text.Trim();
            string key = TxtNetProfileKey.Text.Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                TxtFooterStatus.Text = "Enter Wi-Fi SSID or Gateway IP first";
                return;
            }
            if (!Enum.TryParse<ShapingProfile>((CmbNetProfileShaping.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var sp))
                sp = ShapingProfile.Balanced;

            var s = SettingsService.Instance.Current;
            s.NetworkProfiles.Add(new NetworkLocationProfile
            {
                Name = string.IsNullOrWhiteSpace(name) ? key : name,
                MatchKey = key,
                ShapingProfile = sp,
                EnableAskMode = ChkNetProfileAsk.IsChecked == true,
                BlockLocalNetworkShares = ChkNetProfileBlockLan.IsChecked == true
            });
            SettingsService.Instance.Save(notify: false);
            TxtNetProfileName.Text = "";
            TxtNetProfileKey.Text = "";
            RefreshNetProfilesList();
            TxtFooterStatus.Text = $"Saved network profile for '{key}'";
        }

        private void BtnDeleteNetProfile_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            var s = SettingsService.Instance.Current;
            s.NetworkProfiles.RemoveAll(p => p.Id == id);
            SettingsService.Instance.Save(notify: false);
            RefreshNetProfilesList();
        }

        private async void BtnCheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            BtnCheckUpdates.IsEnabled = false;
            TxtUpdateStatusDetail.Text = "Checking GitHub Releases...";
            try
            {
                string ch = SettingsService.Instance.Current.UpdateChannel;
                var info = await UpdaterService.CheckAsync(ch);
                _pendingUpdate = info;
                if (info != null)
                {
                    UpdateStatusService.Instance.Record(UpdateCheckOutcome.Available, info.VersionString, info.Name);
                    BtnInstallUpdate.Content = $"Update v{UpdaterService.CurrentVersion} -> v{info.VersionString}";
                    BtnInstallUpdate.Visibility = Visibility.Visible;
                    TxtReleaseNotes.Text = string.IsNullOrWhiteSpace(info.Notes) ? $"CryoNet v{info.VersionString}" : info.Notes;
                    TxtReleaseNotes.Visibility = Visibility.Visible;
                }
                else
                {
                    UpdateStatusService.Instance.Record(UpdateCheckOutcome.UpToDate, UpdaterService.CurrentVersion, "Up to date");
                    BtnInstallUpdate.Visibility = Visibility.Collapsed;
                    TxtReleaseNotes.Visibility = Visibility.Collapsed;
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
            finally
            {
                BtnCheckUpdates.IsEnabled = true;
            }
        }

        private async void BtnInstallUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingUpdate == null) return;
            _updateCts = new System.Threading.CancellationTokenSource();
            BtnInstallUpdate.IsEnabled = false;
            BtnCancelUpdate.Visibility = Visibility.Visible;
            PrgUpdateDownload.Visibility = Visibility.Visible;
            PrgUpdateDownload.Value = 0;
            try
            {
                var prog = new Progress<double>(pct => PrgUpdateDownload.Value = pct * 100.0);
                TxtUpdateStatusDetail.Text = $"Downloading v{_pendingUpdate.VersionString} installer + SHA-256...";
                string installer = await UpdaterService.DownloadAsync(_pendingUpdate, prog, _updateCts.Token);
                TxtUpdateStatusDetail.Text = $"Installing v{_pendingUpdate.VersionString}...";
                UpdaterService.ApplyUpdate(installer, _pendingUpdate.VersionString);
            }
            catch (OperationCanceledException)
            {
                TxtUpdateStatusDetail.Text = "Update cancelled";
            }
            catch (Exception ex)
            {
                TxtUpdateStatusDetail.Text = $"Update error: {ex.Message}";
            }
            finally
            {
                BtnInstallUpdate.IsEnabled = true;
                BtnCancelUpdate.Visibility = Visibility.Collapsed;
                PrgUpdateDownload.Visibility = Visibility.Collapsed;
                _updateCts?.Dispose();
                _updateCts = null;
            }
        }

        private void BtnCancelUpdate_Click(object sender, RoutedEventArgs e) => _updateCts?.Cancel();

        private void BtnRestoreRollback_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                UpdaterService.RestoreBackup();
            }
            catch (Exception ex)
            {
                TxtUpdateStatusDetail.Text = ex.Message;
            }
        }

        private void BtnOpenRepo_Click(object sender, RoutedEventArgs e)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/ZerroDevs/CryoNet") { UseShellExecute = true }); } catch { }
        }

        private void BtnOpenReleases_Click(object sender, RoutedEventArgs e)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/ZerroDevs/CryoNet/releases") { UseShellExecute = true }); } catch { }
        }

        private void CmbLedMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (Enum.TryParse<KeyboardLedMode>((CmbLedMode.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var mode))
            {
                SettingsService.Instance.Current.KeyboardLedMode = mode;
                SettingsService.Instance.Save(notify: false);
            }
        }

        private void UpdatePhoneSkinUrlLabel()
        {
            var s = SettingsService.Instance.Current;
            TxtPhoneSkinUrl.Text = s.RemoteAdminEnabled
                ? $"Phone Web Skin Live: http://{Environment.MachineName}:{s.RemoteAdminPort}/ (or LAN PC IP)"
                : "Phone Web Skin URL: Enable Remote API below to open live monitor on phone/tablet";
        }

        private void BtnBackupSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { FileName = $"CryoNet_Backup_{DateTime.Now:yyyyMMdd}.json", Filter = "JSON (*.json)|*.json" };
            if (dlg.ShowDialog() == true)
            {
                string json = System.Text.Json.JsonSerializer.Serialize(SettingsService.Instance.Current, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(dlg.FileName, json);
                TxtFooterStatus.Text = "Settings & rules backup exported";
            }
        }

        private void BtnRestoreSettings_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
            if (dlg.ShowDialog() != true) return;
            try
            {
                string json = System.IO.File.ReadAllText(dlg.FileName);
                var loaded = System.Text.Json.JsonSerializer.Deserialize<NetSettings>(json);
                if (loaded != null)
                {
                    var cur = SettingsService.Instance.Current;
                    cur.AppRules = loaded.AppRules;
                    cur.CustomFilters = loaded.CustomFilters;
                    cur.Quotas = loaded.Quotas;
                    cur.Schedules = loaded.Schedules;
                    cur.PortPriorityRules = loaded.PortPriorityRules;
                    cur.IpBlocklists = loaded.IpBlocklists;
                    SettingsService.Instance.Save();
                    LoadSettingsUi();
                    RefreshRulesLists();
                    TxtFooterStatus.Text = "Settings backup restored";
                }
            }
            catch (Exception ex)
            {
                TxtFooterStatus.Text = $"Restore error: {ex.Message}";
            }
        }

        private void AppViewFilter_Changed(object sender, RoutedEventArgs e) { if (!_loading) BindFilteredApps(forceReorder: true); }
        private void TxtAppFilter_TextChanged(object sender, TextChangedEventArgs e) => BindFilteredApps(forceReorder: true);
        private void BtnRefreshApps_Click(object sender, RoutedEventArgs e) => _ = RefreshAppsListAsync();
        private void CmbApp_DropDownOpened(object? sender, EventArgs e) => _isAppDropdownOpen = true;
        private void CmbApp_DropDownClosed(object? sender, EventArgs e) => _isAppDropdownOpen = false;

        private async void BtnToggleBlockApp_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (!RequireUnlockedPin() || sender is not Button btn || btn.Tag is not string exe || _applyingRule) return;
            _applyingRule = true;
            btn.IsEnabled = false;
            try
            {
                var s = SettingsService.Instance.Current;
                s.AppRules.TryGetValue(exe, out var rule);
                rule ??= new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
                rule.Action = rule.Action == NetRuleAction.Block ? NetRuleAction.Allow : NetRuleAction.Block;

                TxtFooterStatus.Text = $"{rule.AppName}: applying...";
                bool ok = await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: false);
                if (ok)
                {
                    s.AppRules[exe] = rule;
                    SettingsService.Instance.Save(notify: false);
                    TxtFooterStatus.Text = $"{rule.AppName}: {rule.Action}";
                    App.CurrentApp?.StatsService.RecordLog(new ConnectionLogEntry
                    {
                        EventType = rule.Action == NetRuleAction.Block ? ConnectionLogEventType.Blocked : ConnectionLogEventType.Allowed,
                        AppName = rule.AppName,
                        ExePath = exe,
                        Zone = rule.Zone,
                        Details = $"Manual rule: {rule.Action}"
                    });
                    await RefreshAppsListAsync();
                }
                else
                {
                    TxtFooterStatus.Text = "Elevation cancelled or failed";
                }
            }
            finally
            {
                btn.IsEnabled = true;
                _applyingRule = false;
            }
        }

        private async void CmbAppPriority_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || _syncingRows || _applyingRule || !RequireUnlockedPin() || sender is not ComboBox cb || cb.Tag is not string exe || cb.SelectedIndex < 0) return;
            var s = SettingsService.Instance.Current;
            s.AppRules.TryGetValue(exe, out var rule);
            rule ??= new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
            var target = (NetPriorityLevel)cb.SelectedIndex;
            if (rule.Priority == target) return;

            _applyingRule = true;
            _isAppDropdownOpen = false;
            rule.Priority = target;
            TxtFooterStatus.Text = $"{rule.AppName}: setting priority...";
            try
            {
                if (await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: true))
                {
                    s.AppRules[exe] = rule;
                    SettingsService.Instance.Save(notify: false);
                    TxtFooterStatus.Text = $"{rule.AppName}: {rule.Priority} priority";
                }
            }
            finally
            {
                _applyingRule = false;
            }
        }

        private async void CmbAppThrottle_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading || _syncingRows || _applyingRule || !RequireUnlockedPin() || sender is not ComboBox cb || cb.Tag is not string exe || cb.SelectedIndex < 0) return;
            int kbps = ThrottlePresetsKbps[Math.Clamp(cb.SelectedIndex, 0, ThrottlePresetsKbps.Length - 1)];
            var s = SettingsService.Instance.Current;
            s.AppRules.TryGetValue(exe, out var rule);
            rule ??= new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
            if (rule.ThrottleKbps == kbps) return;

            _applyingRule = true;
            _isAppDropdownOpen = false;
            rule.ThrottleKbps = kbps;
            TxtFooterStatus.Text = $"{rule.AppName}: setting limit...";
            try
            {
                if (await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: true))
                {
                    s.AppRules[exe] = rule;
                    SettingsService.Instance.Save(notify: false);
                    TxtFooterStatus.Text = kbps > 0 ? $"{rule.AppName}: limit {kbps} KB/s" : $"{rule.AppName}: unlimited";
                }
            }
            finally
            {
                _applyingRule = false;
            }
        }

        private async void BtnApplyDns_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            var preset = DnsService.Presets.FirstOrDefault(p => p.Id == id);
            if (preset == null) return;

            var adapters = NetworkMonitorService.GetAdapters();
            string selId = SettingsService.Instance.Current.SelectedAdapterId;
            var adapter = (!string.IsNullOrEmpty(selId) ? adapters.FirstOrDefault(a => a.Id == selId) : null)
                          ?? adapters.FirstOrDefault(a => a.IsUp);
            if (adapter == null) return;

            btn.IsEnabled = false;
            bool enableDoh = ChkEnableDoh.IsChecked == true;
            TxtFooterStatus.Text = $"Applying {preset.Name}...";
            try
            {
                bool ok = await Task.Run(() => DnsService.ApplyPreset(adapter.Name, preset, enableDoh));
                TxtFooterStatus.Text = ok ? $"DNS: {preset.Name}" : "DNS change cancelled";
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnApplyCustomDns_Click(object sender, RoutedEventArgs e)
        {
            string primary = TxtCustomDnsPrimary.Text.Trim();
            string secondary = TxtCustomDnsSecondary.Text.Trim();
            if (!System.Net.IPAddress.TryParse(primary, out var pIp) || pIp.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                TxtFooterStatus.Text = "Enter a valid primary IPv4 DNS address";
                return;
            }
            if (!string.IsNullOrEmpty(secondary) &&
                (!System.Net.IPAddress.TryParse(secondary, out var sIp) || sIp.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork))
            {
                TxtFooterStatus.Text = "Secondary DNS must be a valid IPv4 address";
                return;
            }

            var adapters = NetworkMonitorService.GetAdapters();
            string selId = SettingsService.Instance.Current.SelectedAdapterId;
            var adapter = (!string.IsNullOrEmpty(selId) ? adapters.FirstOrDefault(a => a.Id == selId) : null)
                          ?? adapters.FirstOrDefault(a => a.IsUp);
            if (adapter == null) return;

            bool enableDoh = ChkEnableDoh.IsChecked == true;
            var st = SettingsService.Instance.Current;
            st.CustomDnsPrimary = primary;
            st.CustomDnsSecondary = secondary;
            SettingsService.Instance.Save(notify: false);

            TxtFooterStatus.Text = $"Applying custom DNS {primary}...";
            bool ok = await Task.Run(() => DnsService.ApplyCustomDns(adapter.Name, primary, secondary, enableDoh));
            await RefreshAdapterOverviewAsync();
            TxtFooterStatus.Text = ok ? $"Custom DNS applied: {primary}" : "DNS change cancelled or failed";
        }

        private async void BtnCheckDnsLeak_Click(object sender, RoutedEventArgs e)
        {
            BtnCheckDnsLeak.IsEnabled = false;
            TxtDnsLeakResult.Text = "Checking active DNS resolver...";
            TxtDnsLeakResult.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            try
            {
                var res = await DnsService.CheckDnsLeakAsync(SettingsService.Instance.Current.SelectedAdapterId);
                TxtDnsLeakResult.Text = res.Summary;
                TxtDnsLeakResult.SetResourceReference(TextBlock.ForegroundProperty,
                    res.IsLeakingToIsp ? "DangerBrush" : "SuccessBrush");
            }
            finally
            {
                BtnCheckDnsLeak.IsEnabled = true;
            }
        }

        private async void BtnScanLanDevices_Click(object sender, RoutedEventArgs e)
        {
            BtnScanLanDevices.IsEnabled = false;
            TxtLanScanStatus.Text = "Scanning local router subnet (ARP + ping)...";
            try
            {
                var devices = await HotspotService.ScanLanDevicesAsync(SettingsService.Instance.Current.SelectedAdapterId);
                var s = SettingsService.Instance.Current;
                int intruders = 0;
                if (devices.Count > 0 && s.KnownLanMacs.Count == 0)
                {
                    foreach (var d in devices) s.KnownLanMacs.Add(d.MacAddress);
                    SettingsService.Instance.Save(notify: false);
                }
                else if (devices.Count > 0)
                {
                    intruders = LanGuardAndDnsTailService.FindUnknownMacs(s.KnownLanMacs, devices).Count;
                }

                var trustedSet = new HashSet<string>(s.KnownLanMacs.Select(LanGuardAndDnsTailService.NormalizeMac), StringComparer.OrdinalIgnoreCase);
                LstLanDevices.ItemsSource = devices.Select(d =>
                {
                    string alias = s.LanDeviceAliases.TryGetValue(d.MacAddress, out var al) && !string.IsNullOrWhiteSpace(al) ? al + " · " : "";
                    bool isUnknown = trustedSet.Count > 0 && !trustedSet.Contains(LanGuardAndDnsTailService.NormalizeMac(d.MacAddress));
                    string unkTag = isUnknown ? "[UNKNOWN] " : "";
                    return new LanDeviceRowVm
                    {
                        MacAddress = d.MacAddress,
                        Title = $"{unkTag}{alias}{d.IpAddress}{(d.IsGateway ? " (Gateway)" : "")}{(string.IsNullOrEmpty(d.HostName) ? "" : " · " + d.HostName)}",
                        Subtitle = $"{d.MacAddress} · {d.Vendor}",
                        LatencyText = d.LatencyMs > 0 ? $"{d.LatencyMs} ms" : "ARP"
                    };
                }).ToList();
                TxtLanScanStatus.Text = devices.Count == 0
                    ? "No active LAN devices found on this subnet."
                    : $"Found {devices.Count} LAN device(s)" + (intruders > 0 ? $" · {intruders} NEW device(s) detected!" : ".");
            }
            finally
            {
                BtnScanLanDevices.IsEnabled = true;
            }
        }

        private async void BtnFlushDns_Click(object sender, RoutedEventArgs e)
        {
            TxtFooterStatus.Text = "Flushing DNS cache...";
            bool ok = await Task.Run(DnsService.FlushDnsCache);
            TxtFooterStatus.Text = ok ? "DNS cache flushed" : "Flush failed";
        }

        private void CmbAdapters_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            s.SelectedAdapterId = (CmbAdapters.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            string key = string.IsNullOrWhiteSpace(s.SelectedAdapterId) ? "__default__" : s.SelectedAdapterId;
            if (s.AdapterCalibrations.TryGetValue(key, out var cal))
            {
                s.CalibratedDownloadKbps = cal.DownloadKbps;
                s.CalibratedUploadKbps = cal.UploadKbps;
                s.CalibratedBaselinePingMs = cal.BaselinePingMs;
                s.BufferbloatGrade = cal.BufferbloatGrade;
                TxtCalibrationSummary.Text = $"Restored adapter calibration: ↓ {cal.DownloadKbps / 1000.0:0.0} Mbps · ↑ {cal.UploadKbps / 1000.0:0.0} Mbps · Grade {cal.BufferbloatGrade}";
            }
            else
            {
                s.CalibratedDownloadKbps = 0;
                s.CalibratedUploadKbps = 0;
                s.CalibratedBaselinePingMs = 0;
                s.BufferbloatGrade = "";
                PnlLineUtilization.Visibility = Visibility.Collapsed;
                TxtCalibrationSummary.Text = "No saved calibration for this adapter.";
            }
            SettingsService.Instance.Save(notify: false);
            UpdatePingHealthAndSpeedGuideUi();
            _ = RefreshAdapterOverviewAsync();
            _ = RefreshTcpStackAsync();
        }

        private void CmbHudSkin_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (Enum.TryParse<HudSkin>((CmbHudSkin.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var skin))
            {
                SettingsService.Instance.Current.HudSkin = skin;
                SettingsService.Instance.Save();
            }
        }

        private void SldHudOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            double v = Math.Clamp(SldHudOpacity.Value, 0.35, 1.0);
            TxtHudOpacityPct.Text = $"{Math.Round(v * 100)}%";
            SettingsService.Instance.Current.OverlayOpacity = v;
            SettingsService.Instance.Save();
        }

        private void CmbHudSnapCorner_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.OverlaySnapCorner =
                (CmbHudSnapCorner.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Free";
            SettingsService.Instance.Save();
        }

        private void OverlaySetting_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            s.OverlayEnabled = ChkOverlayEnabled.IsChecked == true;
            s.OverlayClickThrough = ChkOverlayClickThrough.IsChecked == true;
            s.OverlayShowPing = ChkOverlayPing.IsChecked == true;
            s.OverlayShowSparkline = ChkOverlaySparkline.IsChecked == true;
            s.DynamicTrayIcon = ChkDynamicTray.IsChecked == true;
            SettingsService.Instance.Save();
        }

        private void CmbPingTarget_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            string tag = (CmbPingTarget.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "1.1.1.1";
            if (tag == "custom")
            {
                TxtCustomPingTarget.Focus();
                return;
            }
            SettingsService.Instance.Current.PingTarget = tag;
            _loading = true;
            TxtCustomPingTarget.Text = tag;
            _loading = false;
            SettingsService.Instance.Save(notify: false);
        }

        private void BtnApplyCustomPingTarget_Click(object sender, RoutedEventArgs e)
        {
            string host = TxtCustomPingTarget.Text.Trim();
            if (string.IsNullOrWhiteSpace(host) || host.Any(char.IsWhiteSpace))
            {
                TxtFooterStatus.Text = "Enter a valid IP or domain name";
                return;
            }
            var s = SettingsService.Instance.Current;
            s.PingTarget = host;
            if (!s.CustomPingTargets.Contains(host, StringComparer.OrdinalIgnoreCase))
                s.CustomPingTargets.Add(host);
            SettingsService.Instance.Save(notify: false);
            App.CurrentApp?.ResetPingStats();
            _loading = true;
            SelectTag(CmbPingTarget, host is "1.1.1.1" or "8.8.8.8" or "9.9.9.9" ? host : "custom");
            _loading = false;
            TxtFooterStatus.Text = $"Ping target set: {host}";
        }

        private void StartupToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            bool enabled = ChkStartWithWindows.IsChecked == true;
            var res = StartupAndAlertService.ApplyStartup(enabled, minimized: true);
            var s = SettingsService.Instance.Current;
            s.StartWithWindows = res.Ok ? enabled : StartupAndAlertService.IsStartupEnabled();
            s.StartMinimized = true;
            if (!res.Ok)
            {
                _loading = true;
                ChkStartWithWindows.IsChecked = s.StartWithWindows;
                _loading = false;
            }
            SettingsService.Instance.Save(notify: false);
            TxtFooterStatus.Text = res.Detail;
        }

        private void CmbTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.Theme =
                (CmbTheme.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Dark";
            SettingsService.Instance.Save();
        }

        private void CmbAccent_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.AccentPreset =
                (CmbAccent.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "CryoBlue";
            SettingsService.Instance.Save();
        }

        private void CmbBorder_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.BorderColorPreset =
                (CmbBorder.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "CryoBlue";
            SettingsService.Instance.Save();
        }

        private async void BtnTrustLanDevices_Click(object sender, RoutedEventArgs e)
        {
            BtnTrustLanDevices.IsEnabled = false;
            try
            {
                var devices = await HotspotService.ScanLanDevicesAsync(SettingsService.Instance.Current.SelectedAdapterId);
                var s = SettingsService.Instance.Current;
                int added = 0;
                foreach (var d in devices)
                {
                    if (!string.IsNullOrWhiteSpace(d.MacAddress) && !s.KnownLanMacs.Contains(d.MacAddress, StringComparer.OrdinalIgnoreCase))
                    {
                        s.KnownLanMacs.Add(d.MacAddress);
                        added++;
                    }
                }
                SettingsService.Instance.Save(notify: false);
                TxtLanScanStatus.Text = $"Trusted {s.KnownLanMacs.Count} LAN MAC(s) (+{added} new). Unknown future MACs will trigger Security Radar.";
                BtnScanLanDevices_Click(sender, e);
            }
            finally
            {
                BtnTrustLanDevices.IsEnabled = true;
            }
        }

        private void TxtSettingsSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            string q = (TxtSettingsSearch.Text ?? "").Trim();
            TxtSettingsSearchPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
            int childIdx = 0;
            foreach (UIElement child in PanelSettingsCards.Children)
            {
                // Keep search bar (0), health pills (1), and update banner (2) untouched
                if (childIdx++ < 3) continue;
                if (string.IsNullOrEmpty(q))
                {
                    child.Visibility = Visibility.Visible;
                    continue;
                }
                var sb = new System.Text.StringBuilder();
                CollectUiStrings(child, sb);
                child.Visibility = sb.ToString().Contains(q, StringComparison.OrdinalIgnoreCase)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        private static void CollectUiStrings(DependencyObject root, System.Text.StringBuilder sb)
        {
            if (root is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text)) sb.Append(' ').Append(tb.Text);
            else if (root is ContentControl cc && cc.Content is string s && !string.IsNullOrWhiteSpace(s)) sb.Append(' ').Append(s);
            int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                CollectUiStrings(System.Windows.Media.VisualTreeHelper.GetChild(root, i), sb);
            }
        }

        private async void BtnRepairFlush_Click(object sender, RoutedEventArgs e)
        {
            TxtRepairStatus.Text = "Flushing DNS & ARP cache...";
            bool ok = await TcpTuningAndAdapterService.FlushDnsAndArpAsync();
            TxtRepairStatus.Text = ok ? "DNS & ARP cache flushed cleanly" : "Flush requires Admin rights";
        }

        private async void BtnRepairDhcp_Click(object sender, RoutedEventArgs e)
        {
            TxtRepairStatus.Text = "Renewing DHCP IP lease...";
            bool ok = await TcpTuningAndAdapterService.RenewDhcpAsync();
            TxtRepairStatus.Text = ok ? "DHCP lease renewed cleanly" : "DHCP renew requires Admin rights";
        }

        private async void BtnRepairWinsock_Click(object sender, RoutedEventArgs e)
        {
            TxtRepairStatus.Text = "Resetting Winsock & TCP/IP stack...";
            bool ok = await TcpTuningAndAdapterService.ResetWinsockAsync();
            TxtRepairStatus.Text = ok ? "Winsock/TCP reset complete (reboot recommended)" : "Winsock reset requires Admin rights";
        }

        private async void BtnRepairRestartNic_Click(object sender, RoutedEventArgs e)
        {
            var ov = TcpTuningAndAdapterService.GetAdapterOverview(SettingsService.Instance.Current.SelectedAdapterId);
            TxtRepairStatus.Text = $"Restarting {ov.Name}...";
            bool ok = await TcpTuningAndAdapterService.RestartAdapterAsync(ov.Name);
            TxtRepairStatus.Text = ok ? $"Adapter {ov.Name} restarted" : "Adapter restart requires Admin rights";
        }

        private async void BtnDiscoverMtu_Click(object sender, RoutedEventArgs e)
        {
            BtnDiscoverMtu.IsEnabled = false;
            TxtMtuStatus.Text = "Probing non-fragmenting Path MTU...";
            try
            {
                int mtu = await CfosPlusEngineService.DiscoverPathMtuAsync(SettingsService.Instance.Current.PingTarget);
                TxtMtuStatus.Text = $"Optimal Path MTU: {mtu} bytes (zero IP fragmentation)";
                TxtFooterStatus.Text = $"Path MTU detected: {mtu} bytes";
            }
            finally
            {
                BtnDiscoverMtu.IsEnabled = true;
            }
        }

        private void CmbConnectionMedium_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            if (CmbConnectionMedium.SelectedItem is ComboBoxItem item && item.Tag is string med)
            {
                SettingsService.Instance.Current.ConnectionMedium = med;
                SettingsService.Instance.Save(notify: false);
                TxtMtuStatus.Text = $"Recommended MTU ({med}): {CfosPlusEngineService.GetRecommendedMtu(med)} bytes";
            }
        }

        private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.Language =
                (CmbLanguage.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "English";
            SettingsService.Instance.Save();
        }

        private void ReleaseHeavyVisualsOnHide()
        {
            try
            {
                _activeAppsObs.Clear();
                _blockedAppsObs.Clear();
                LstConnHistory.ItemsSource = null;
                LstConnLog.ItemsSource = null;
                LstDisplayDnsCache.ItemsSource = null;
                LstStatsEntities.ItemsSource = null;
                LstHotspotActivity.ItemsSource = null;
                LstSavedHotspotDevices.ItemsSource = null;
                AppIconCacheService.Clear();
            }
            catch { }
        }

        private void RestoreActiveTabOnShow()
        {
            if (TabApps.IsChecked == true) Dispatcher.BeginInvoke(new Action(RefreshAppsList));
            else if (TabStats.IsChecked == true) Dispatcher.BeginInvoke(new Action(RenderStatsAndHistory));
            else if (TabHotspot.IsChecked == true) _ = RefreshHotspotStateAsync();
            else if (TabRules.IsChecked == true) Dispatcher.BeginInvoke(new Action(RefreshRulesLists));
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == IsVisibleProperty && e.NewValue is true && IsLoaded)
            {
                RestoreActiveTabOnShow();
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (Width >= 600 && Height >= 480)
            {
                SettingsService.Instance.Current.MainWindowWidth = Width;
                SettingsService.Instance.Current.MainWindowHeight = Height;
                SettingsService.Instance.Save(notify: false);
            }
            if (App.CurrentApp?.IsExiting != true)
            {
                e.Cancel = true;
                Hide();
                ReleaseHeavyVisualsOnHide();
                MemoryTrimService.ScheduleTrim(1200, skipIfRecentlyTrimmed: false);
                return;
            }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            if (App.CurrentApp != null)
            {
                App.CurrentApp.TelemetryUpdated -= OnTelemetryUpdated;
            }
            base.OnClosed(e);
        }
    }
}
