using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    }

    public sealed class AppNetRowVm
    {
        public string AppName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public string DownBadge { get; init; } = "";
        public string UpBadge { get; init; } = "";
        public string MetaText { get; init; } = "";
        public string RuleBadges { get; init; } = "";
        public string BlockBtnText { get; init; } = "";
        public Style? BlockBtnStyle { get; init; }
        public Brush RowBorderBrush { get; init; } = Brushes.Transparent;
        public string ExpandGlyph { get; init; } = "▶";
        public Visibility ConnectionsVisibility { get; init; } = Visibility.Collapsed;
        public List<ConnRowVm> Connections { get; init; } = new();
        public int PriorityIndex { get; set; }
        public int ThrottleIndex { get; set; }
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
        public string IpAddress { get; init; } = "";
        public string Vendor { get; init; } = "";
        public string EndpointLabel { get; init; } = "";
        public string InternetBtnText { get; init; } = "";
        public string GamingBtnText { get; init; } = "";
    }

    public partial class MainWindow : Window
    {
        private static readonly int[] ThrottlePresetsKbps = { 0, 250, 500, 1000, 2000, 5000 };
        private readonly Dictionary<string, DnsBenchmarkResult> _dnsBenchmarks = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _expandedExes = new(StringComparer.OrdinalIgnoreCase);

        private List<AppNetworkEntry> _cachedApps = new();
        private string _selectedAppExe = "";
        private string _selectedConnKey = "";
        private bool _pinUnlocked = true;
        private bool _loading = true;
        private bool _hotspotRunning;
        private bool _applyingRule;
        private bool _isAppDropdownOpen;
        private UpdateInfo? _pendingUpdate;
        private System.Threading.CancellationTokenSource? _updateCts;

        public MainWindow()
        {
            InitializeComponent();
            FlowDirection = LocalizationService.Instance.FlowDirection;
            string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.100";
            TxtVersion.Text = $"v{ver}";
            TxtAboutVersion.Text = $"CryoNet v{ver}";

            LoadAdapters();
            RenderDnsList();
            LoadSettingsUi();
            RefreshHotspotQr();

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
            if (SettingsService.Instance.Current.AutoTrimRam)
            {
                MemoryTrimService.ScheduleTrim(MemoryTrimService.LoadedDelayMs, skipIfRecentlyTrimmed: true);
            }

            RefreshAppsList();
            RefreshRulesLists();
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

        private void LoadAdapters()
        {
            var adapters = NetworkMonitorService.GetAdapters();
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

        private void LoadSettingsUi()
        {
            var s = SettingsService.Instance.Current;
            _pinUnlocked = string.IsNullOrEmpty(s.PermissionsPinHash);
            UpdatePinBadgeUi();

            SelectTag(CmbUnits, s.RateUnitMode.ToString());
            ChkBlockerOn.IsChecked = s.GlobalBlockerEnabled;
            ChkLimiterOn.IsChecked = s.GlobalLimiterEnabled;
            ChkPriorityOn.IsChecked = s.GlobalPriorityEnabled;
            ChkFavorPing.IsChecked = s.FavorPingMode;
            ChkFgBoost.IsChecked = s.ForegroundBoostEnabled;
            ChkAskMode.IsChecked = s.BlockerAskMode;
            SelectTag(CmbGlobalLimit, s.GlobalDownloadLimitKbps.ToString());

            ChkOverlayEnabled.IsChecked = s.OverlayEnabled;
            ChkOverlayClickThrough.IsChecked = s.OverlayClickThrough;
            ChkOverlayAutoClick.IsChecked = s.OverlayAutoClickThrough;
            ChkOverlayHideFs.IsChecked = s.OverlayHideOnFullscreen;
            ChkOverlayPing.IsChecked = s.OverlayShowPing;
            ChkDynamicTray.IsChecked = s.DynamicTrayIcon;
            ChkNetTalk.IsChecked = s.NetTalkEnabled;
            ChkAutoDnsRefresh.IsChecked = s.AutoDnsRefreshEnabled;
            SelectTag(CmbPingTarget, s.PingTarget);
            SelectTag(CmbLedMode, s.KeyboardLedMode.ToString());
            SelectTag(CmbTheme, s.Theme);
            SelectTag(CmbAccent, s.AccentPreset);
            SelectTag(CmbBorder, s.BorderColorPreset);
            SelectTag(CmbLanguage, s.Language);

            TxtHotspotSsid.Text = s.HotspotSsid;
            TxtHotspotPassword.Text = s.HotspotPassword;
            SelectTag(CmbHotspotBand, s.HotspotBand.ToString());
            ChkHotspotAdBlock.IsChecked = s.HotspotAdBlockEnabled;
            ChkHotspotAutoStart.IsChecked = s.HotspotAutoStartOnBoot;

            ChkAutoTrimRam.IsChecked = s.AutoTrimRam;
            SelectTag(CmbUpdateChannel, UpdaterService.NormalizeChannel(s.UpdateChannel));
            BtnRestoreRollback.Visibility = UpdaterService.IsBackupReady ? Visibility.Visible : Visibility.Collapsed;

            if (s.CalibratedDownloadKbps > 0)
            {
                TxtCalibrationSummary.Text = $"Calibrated: ↓ {s.CalibratedDownloadKbps / 1000.0:0.0} Mbps · ↑ {s.CalibratedUploadKbps / 1000.0:0.0} Mbps · Baseline {s.CalibratedBaselinePingMs} ms · Bufferbloat Grade {s.BufferbloatGrade}";
            }

            ChkRemoteAdmin.IsChecked = s.RemoteAdminEnabled;
            TxtRemotePort.Text = s.RemoteAdminPort.ToString();
            TxtRemoteToken.Text = s.RemoteAdminToken;
            UpdatePhoneSkinUrlLabel();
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
            TxtDownSpeed.Text = NetworkMonitorService.FormatSpeed(snap.DownloadBytesPerSec, unit);
            TxtUpSpeed.Text = NetworkMonitorService.FormatSpeed(snap.UploadBytesPerSec, unit);
            TxtDownTotal.Text = $"Session: {NetworkMonitorService.FormatBytes(snap.SessionDownloadedBytes)}";
            TxtUpTotal.Text = $"Session: {NetworkMonitorService.FormatBytes(snap.SessionUploadedBytes)}";
            TxtPingStat.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "Timeout";
            TxtHeroPingBadge.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "--";
            TxtJitterLoss.Text = $"Jitter {snap.JitterMs} ms · {snap.LossPercent}% loss";

            var adapters = NetworkMonitorService.GetAdapters();
            var active = adapters.FirstOrDefault(a => a.IsUp);
            TxtHeroConnection.Text = wifi.IsConnected
                ? $"{wifi.Ssid} · Wi-Fi ({wifi.SignalPercent}%)"
                : active != null ? $"{active.Name} · {active.KindLabel}" : "No active network";
            TxtHeroSub.Text = active?.Description ?? "Monitoring active interface";

            RenderGraph(snap.DownloadHistory, snap.UploadHistory);
            RenderTrafficSlotsBar();
            TxtRamFootprint.Text = $"RAM: {MemoryTrimService.CurrentWorkingSetMb:0.0} MB";

            TxtWifiDetails.Text = wifi.IsConnected
                ? $"SSID: {wifi.Ssid}  ·  Signal: {wifi.SignalPercent}%\nRadio: {wifi.RadioType}  ·  Channel: {wifi.Channel}\nSpeed: ↓ {wifi.ReceiveRateMbps} / ↑ {wifi.TransmitRateMbps}"
                : LocalizationService.Get("Wifi_NotConnected");
        }

        private void RenderGraph(IReadOnlyList<double> down, IReadOnlyList<double> up)
        {
            double w = GraphCanvas.ActualWidth > 10 ? GraphCanvas.ActualWidth : 680;
            double h = GraphCanvas.ActualHeight > 10 ? GraphCanvas.ActualHeight : 140;
            double maxVal = Math.Max(64 * 1024, Math.Max(down.DefaultIfEmpty(0).Max(), up.DefaultIfEmpty(0).Max()));
            TxtGraphPeak.Text = $"Peak: {NetworkMonitorService.FormatSpeed(maxVal, SettingsService.Instance.Current.RateUnitMode)}";

            LineDownload.Points = BuildPoints(down, w, h, maxVal);
            LineUpload.Points = BuildPoints(up, w, h, maxVal);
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
                BindFilteredApps();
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
            BindFilteredApps();
            UpdateInfoViewDrawer();
        }

        private void BindFilteredApps()
        {
            string q = TxtAppFilter.Text?.Trim() ?? "";
            TxtAppPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;

            var unit = SettingsService.Instance.Current.RateUnitMode;
            var blockStyle = TryFindResource("DangerBtn") as Style;
            var allowStyle = TryFindResource("SecondaryBtn") as Style;
            var selectedBorder = TryFindResource("AccentBrush") as Brush ?? Brushes.DeepSkyBlue;
            var normalBorder = TryFindResource("DividerBrush") as Brush ?? Brushes.Transparent;
            string txtBlock = LocalizationService.Get("Apps_Block");
            string txtAllow = LocalizationService.Get("Apps_Allow");

            bool onlyOnline = FltrAppsOnline.IsChecked == true;
            bool onlyBlocked = FltrAppsBlocked.IsChecked == true;

            var blockedList = new List<AppNetRowVm>();
            var activeList = new List<AppNetRowVm>();

            foreach (var app in _cachedApps)
            {
                if (onlyOnline && app.ProcessId == 0) continue;
                if (onlyBlocked && app.RuleAction != NetRuleAction.Block) continue;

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
                        ProtoZoneLabel = $"{c.Protocol} · {(c.Zone == NetZone.LocalNetwork ? "LAN" : "Net")}",
                        RemoteLabel = c.RemotePort > 0
                            ? $"{(string.IsNullOrEmpty(c.RemoteHost) ? c.RemoteAddr : c.RemoteHost)}:{c.RemotePort}"
                            : $"Local :{c.LocalPort} ({c.TcpState})",
                        SpeedLabel = c.DownloadBytesPerSec + c.UploadBytesPerSec > 0
                            ? $"↓{NetworkMonitorService.FormatSpeed(c.DownloadBytesPerSec, unit)}"
                            : c.TcpState
                    }).ToList()
                    : new List<ConnRowVm>();

                var vm = new AppNetRowVm
                {
                    AppName = app.AppName,
                    ExePath = app.ExePath,
                    DownBadge = $"↓ {NetworkMonitorService.FormatSpeed(app.DownloadBytesPerSec, unit)}",
                    UpBadge = $"↑ {NetworkMonitorService.FormatSpeed(app.UploadBytesPerSec, unit)}",
                    MetaText = string.IsNullOrEmpty(app.RemoteSample) ? $"{app.TcpConnections}T/{app.UdpSockets}U" : app.RemoteSample,
                    RuleBadges = string.Join(" ", badges),
                    BlockBtnText = blocked ? txtAllow : txtBlock,
                    BlockBtnStyle = blocked ? allowStyle : blockStyle,
                    RowBorderBrush = string.Equals(app.ExePath, _selectedAppExe, StringComparison.OrdinalIgnoreCase) ? selectedBorder : normalBorder,
                    ExpandGlyph = expanded ? "▼" : "▶",
                    ConnectionsVisibility = expanded && connRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed,
                    Connections = connRows,
                    PriorityIndex = (int)app.Priority,
                    ThrottleIndex = tIdx
                };

                if (blocked) blockedList.Add(vm);
                else activeList.Add(vm);
            }

            LstBlockedApps.ItemsSource = blockedList;
            PnlBlockedApps.Visibility = blockedList.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            TxtBlockedHeader.Text = $"{LocalizationService.Get("Apps_BlockedSection")} ({blockedList.Count})";
            LstActiveApps.ItemsSource = activeList;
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
                PnlInfoConnProps.Visibility = Visibility.Collapsed;
                return;
            }

            var meta = NetworkMonitorService.GetAppMetadata(app.ExePath);
            TxtInfoAppTitle.Text = string.IsNullOrWhiteSpace(meta.ProductName) ? app.AppName : meta.ProductName;
            TxtInfoAppSub.Text = app.ExePath;
            TxtInfoZoneTag.Text = $"Zone: {app.Zone}";
            TxtInfoProps.Text =
                $"Process: {app.AppName} (PID {app.ProcessId})\n" +
                $"Company: {(string.IsNullOrEmpty(meta.CompanyName) ? "Unknown" : meta.CompanyName)}\n" +
                $"Version: {(string.IsNullOrEmpty(meta.ProductVersion) ? "-" : meta.ProductVersion)}\n" +
                $"Sockets: {app.TcpConnections} TCP · {app.UdpSockets} UDP\n" +
                $"Session In/Out: ↓ {NetworkMonitorService.FormatBytes(app.SessionInBytes)} · ↑ {NetworkMonitorService.FormatBytes(app.SessionOutBytes)}";

            _loading = true;
            SelectTag(CmbInfoZone, app.Zone.ToString());
            _loading = false;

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
                BindFilteredApps();
                UpdateInfoViewDrawer();
            }
        }

        private void ConnRow_SelectClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (sender is FrameworkElement fe && fe.Tag is string key)
            {
                _selectedConnKey = key;
                UpdateInfoViewDrawer();
            }
        }

        private void BtnExpandApp_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (sender is Button btn && btn.Tag is string exe)
            {
                if (!_expandedExes.Add(exe)) _expandedExes.Remove(exe);
                BindFilteredApps();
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
                Title = $"{f.Name} · [{f.Action} · {f.Zone}]",
                Summary = $"Exe: {f.ExePattern} | Hosts/IP: {(string.IsNullOrEmpty(f.Domains) ? f.IpRanges : f.Domains + " " + f.IpRanges)} | Ports: {(string.IsNullOrEmpty(f.Ports) ? "Any" : f.Ports)} ({f.Protocol})",
                ToggleText = f.Enabled ? "Disable" : "Enable"
            }).ToList();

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

            LstPortPriorities.ItemsSource = s.PortPriorityRules.Select(p => new RuleListRowVm
            {
                Id = p.Id,
                Title = $"{p.Name} · [{p.Priority} · {p.Protocol}]",
                Summary = $"Ports: {p.PortSpec}"
            }).ToList();

            LstIpBlocklists.ItemsSource = s.IpBlocklists.Select(b => new RuleListRowVm
            {
                Id = b.Id,
                Title = $"{b.Name} · ({b.EntryCount} IP ranges)",
                Summary = b.FilePath,
                ToggleText = b.Enabled ? "Disable" : "Enable"
            }).ToList();

            LstSchedules.ItemsSource = s.Schedules.Select(sc => new RuleListRowVm
            {
                Id = sc.Id,
                Title = $"{sc.TargetAppName} ({sc.StartTime} - {sc.StopTime}) {(sc.ActiveNow ? "· ACTIVE" : "")}",
                Summary = $"Action: {sc.ActiveAction} {(sc.ActiveDownloadKbps > 0 ? sc.ActiveDownloadKbps + " KB/s" : "")} · Days: {sc.DaysCsv}",
                ToggleText = sc.Enabled ? "Pause" : "Resume"
            }).ToList();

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
            string proto = (CmbFilterProto.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Any";

            var filter = new CustomFilterRule
            {
                Name = string.IsNullOrWhiteSpace(TxtFilterName.Text) ? "Custom Filter" : TxtFilterName.Text.Trim(),
                ExePattern = string.IsNullOrWhiteSpace(TxtFilterExe.Text) ? "*" : TxtFilterExe.Text.Trim(),
                Domains = string.Join(",", domains),
                IpRanges = string.Join(",", ips),
                Ports = TxtFilterPorts.Text?.Trim() ?? "",
                Protocol = proto,
                Zone = zone,
                Action = act
            };

            var s = SettingsService.Instance.Current;
            s.CustomFilters.Add(filter);
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
            await FirewallAndQosService.ApplyFilterRuleAsync(filter, s);
            TxtFooterStatus.Text = $"Filter applied: {filter.Name}";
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

            SettingsService.Instance.Current.Quotas.Add(new QuotaRule
            {
                TargetExePath = appItem.Tag?.ToString() ?? "",
                TargetAppName = appItem.Content?.ToString() ?? "",
                LimitMb = mb,
                LimitMinutes = mins,
                Period = period,
                ActionOnReach = action
            });
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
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
            SettingsService.Instance.Current.Schedules.Add(new RuleScheduleEntry
            {
                TargetExePath = appItem.Tag?.ToString() ?? "",
                TargetAppName = appItem.Content?.ToString() ?? "",
                StartTime = TxtSchedStart.Text?.Trim() ?? "22:00",
                StopTime = TxtSchedStop.Text?.Trim() ?? "06:00",
                ActiveAction = tag == "Block" ? NetRuleAction.Block : NetRuleAction.Allow,
                ActiveDownloadKbps = tag == "Limit250" ? 250 : tag == "Limit500" ? 500 : 0
            });
            SettingsService.Instance.Save(notify: false);
            RefreshRulesLists();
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
            TxtStatsSummaryTotals.Text = $"Download: {NetworkMonitorService.FormatBytes(report.TotalIn)} · Upload: {NetworkMonitorService.FormatBytes(report.TotalOut)}";

            long totalBoth = Math.Max(1, report.TotalIn + report.TotalOut);
            double dlRatio = (double)report.TotalIn / totalBoth;
            ColDlShare.Width = new GridLength(Math.Max(0.05, dlRatio), GridUnitType.Star);
            ColUlShare.Width = new GridLength(Math.Max(0.05, 1.0 - dlRatio), GridUnitType.Star);

            StatsBarCanvas.Children.Clear();
            double cw = StatsBarCanvas.ActualWidth > 40 ? StatsBarCanvas.ActualWidth : 680;
            double ch = StatsBarCanvas.ActualHeight > 30 ? StatsBarCanvas.ActualHeight : 110;
            if (report.Buckets.Count > 0)
            {
                long maxBucket = Math.Max(1024, report.Buckets.Max(b => Math.Max(b.InternetInBytes + b.LocalInBytes, b.InternetOutBytes + b.LocalOutBytes)));
                double slotW = cw / Math.Max(1, report.Buckets.Count);
                double barW = Math.Max(4, slotW * 0.34);
                var dlBrush = TryFindResource("DownloadBrush") as Brush ?? Brushes.DeepSkyBlue;
                var ulBrush = TryFindResource("UploadBrush") as Brush ?? Brushes.YellowGreen;

                for (int i = 0; i < report.Buckets.Count; i++)
                {
                    var b = report.Buckets[i];
                    long inB = CurrentStatsScope() switch { StatsTrafficScope.Internet => b.InternetInBytes, StatsTrafficScope.Local => b.LocalInBytes, _ => b.InternetInBytes + b.LocalInBytes };
                    long outB = CurrentStatsScope() switch { StatsTrafficScope.Internet => b.InternetOutBytes, StatsTrafficScope.Local => b.LocalOutBytes, _ => b.InternetOutBytes + b.LocalOutBytes };

                    double hIn = Math.Max(2, (inB / (double)maxBucket) * (ch - 18));
                    double hOut = Math.Max(2, (outB / (double)maxBucket) * (ch - 18));

                    var rIn = new Rectangle { Width = barW, Height = hIn, Fill = dlBrush, RadiusX = 1.5, RadiusY = 1.5 };
                    Canvas.SetLeft(rIn, i * slotW + 2);
                    Canvas.SetTop(rIn, ch - hIn - 12);
                    StatsBarCanvas.Children.Add(rIn);

                    var rOut = new Rectangle { Width = barW, Height = hOut, Fill = ulBrush, RadiusX = 1.5, RadiusY = 1.5 };
                    Canvas.SetLeft(rOut, i * slotW + barW + 4);
                    Canvas.SetTop(rOut, ch - hOut - 12);
                    StatsBarCanvas.Children.Add(rOut);
                }
            }

            var entityList = EntIps.IsChecked == true ? report.Ips : EntPorts.IsChecked == true ? report.Ports : report.Apps;
            LstStatsEntities.ItemsSource = entityList.Select(x => new StatsEntityRowVm
            {
                Name = x.DisplayName,
                SubLabel = x.SubLabel,
                InText = $"↓ {NetworkMonitorService.FormatBytes(x.DataInBytes)}",
                OutText = $"↑ {NetworkMonitorService.FormatBytes(x.DataOutBytes)}"
            }).ToList();

            RenderConnHistory();
            RenderConnLog();
        }

        private void RenderConnHistory()
        {
            var statsSvc = App.CurrentApp?.StatsService;
            if (statsSvc == null) return;
            var rows = statsSvc.GetHistorySnapshot(CurrentStatsRange(), TxtHistorySearch.Text);
            LstConnHistory.ItemsSource = rows.Select(h => new ConnHistoryRowVm
            {
                Title = $"{h.AppName} → {h.RemoteAddr}:{h.RemotePort}",
                Subtitle = $"{h.Protocol} · {h.PortDescription} · {h.Zone}",
                DataText = $"↓ {NetworkMonitorService.FormatBytes(h.DataInBytes)} · ↑ {NetworkMonitorService.FormatBytes(h.DataOutBytes)}",
                TimeText = h.LastSeenUtc.ToLocalTime().ToString("MM-dd HH:mm:ss")
            }).ToList();
        }

        private void RenderConnLog()
        {
            var statsSvc = App.CurrentApp?.StatsService;
            if (statsSvc == null) return;
            var logs = statsSvc.GetLogsSnapshot(TxtLogSearch.Text);
            LstConnLog.ItemsSource = logs.Select(l => new ConnLogRowVm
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
        }

        private void StatsSub_Changed(object sender, RoutedEventArgs e)
        {
            if (SubPanelTrafficStats == null || SubPanelConnHistory == null || SubPanelConnLog == null) return;
            SubPanelTrafficStats.Visibility = SubBtnTrafficStats.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            SubPanelConnHistory.Visibility = SubBtnConnHistory.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            SubPanelConnLog.Visibility = SubBtnConnLog.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            RenderStatsAndHistory();
        }

        private void StatsRange_Changed(object sender, RoutedEventArgs e) { if (!_loading) RenderStatsAndHistory(); }
        private void StatsEntity_Changed(object sender, RoutedEventArgs e) { if (!_loading) RenderStatsAndHistory(); }
        private void CmbStatsScope_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (!_loading) RenderStatsAndHistory(); }
        private void BtnRefreshStats_Click(object sender, RoutedEventArgs e) => RenderStatsAndHistory();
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

        private async Task RefreshHotspotStateAsync()
        {
            var st = await HotspotService.QueryStatusAsync();
            _hotspotRunning = st.IsRunning;
            HotspotDot.Fill = new SolidColorBrush(st.IsRunning ? Color.FromRgb(0x22, 0xC5, 0x5E) : Color.FromRgb(0x88, 0x88, 0x88));
            TxtHotspotState.Text = st.IsRunning
                ? $"Sharing · {st.Ssid} ({st.ClientCount}/{st.MaxClientCount})"
                : "Hotspot Stopped";
            TxtHotspotMeta.Text = st.IsRunning
                ? $"Source: {st.SourceName} · Running {(int)st.Uptime.TotalMinutes} min"
                : "Share Ethernet, Wi-Fi, VPN, or USB tether + QR join";
            BtnToggleHotspot.Content = st.IsRunning
                ? LocalizationService.Get("Hs_Stop")
                : LocalizationService.Get("Hs_Start");
            RefreshHotspotClients();
        }

        private void RefreshHotspotClients()
        {
            var clients = HotspotService.GetConnectedClients(SettingsService.Instance.Current.HotspotClients);
            TxtNoClients.Visibility = clients.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            LstHotspotClients.ItemsSource = clients.Select(c => new HotspotClientRowVm
            {
                IpAddress = c.IpAddress,
                Vendor = c.Vendor,
                EndpointLabel = $"{c.IpAddress} · {c.MacAddress}",
                InternetBtnText = c.InternetAllowed ? "Internet: ON" : "Blocked",
                GamingBtnText = c.GamingMode ? "Gaming: ON" : "Gaming: OFF"
            }).ToList();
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
            BtnToggleHotspot.IsEnabled = false;
            try
            {
                if (_hotspotRunning)
                {
                    await HotspotService.StopHotspotAsync();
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
                        s.HotspotAdBlockEnabled);
                    TxtFooterStatus.Text = msg;
                    if (!ok) MessageBox.Show(this, msg, "CryoNet Hotspot", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                await RefreshHotspotStateAsync();
            }
            finally
            {
                BtnToggleHotspot.IsEnabled = true;
            }
        }

        private void HotspotField_Changed(object sender, TextChangedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            s.HotspotSsid = TxtHotspotSsid.Text;
            s.HotspotPassword = TxtHotspotPassword.Text;
            SettingsService.Instance.Save(notify: false);
            RefreshHotspotQr();
        }

        private void HotspotSetting_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            if (Enum.TryParse<HotspotBand>((CmbHotspotBand.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var b))
            {
                s.HotspotBand = b;
            }
            s.HotspotAdBlockEnabled = ChkHotspotAdBlock.IsChecked == true;
            s.HotspotAutoStartOnBoot = ChkHotspotAutoStart.IsChecked == true;
            SettingsService.Instance.Save(notify: false);
        }

        private async void BtnRepairIcs_Click(object sender, RoutedEventArgs e)
        {
            TxtFooterStatus.Text = "Restarting Windows ICS (SharedAccess + icssvc)...";
            var (ok, msg) = await HotspotService.RepairIcsServiceAsync();
            TxtFooterStatus.Text = msg;
            if (!ok) MessageBox.Show(this, msg, "CryoNet ICS Repair", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void BtnRefreshClients_Click(object sender, RoutedEventArgs e) => RefreshHotspotClients();

        private void BtnToggleClientInternet_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string ip) return;
            var s = SettingsService.Instance.Current;
            s.HotspotClients.TryGetValue(ip, out var rule);
            rule ??= new HotspotClientRule { IpAddress = ip };
            rule.InternetAllowed = !rule.InternetAllowed;
            if (HotspotService.ApplyClientRule(rule))
            {
                s.HotspotClients[ip] = rule;
                SettingsService.Instance.Save(notify: false);
                RefreshHotspotClients();
            }
        }

        private void BtnToggleClientGaming_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string ip) return;
            var s = SettingsService.Instance.Current;
            s.HotspotClients.TryGetValue(ip, out var rule);
            rule ??= new HotspotClientRule { IpAddress = ip };
            rule.GamingMode = !rule.GamingMode;
            if (HotspotService.ApplyClientRule(rule))
            {
                s.HotspotClients[ip] = rule;
                SettingsService.Instance.Save(notify: false);
                RefreshHotspotClients();
            }
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.OriginalSource is not Button)
            {
                try { DragMove(); } catch { }
            }
        }

        private void BtnToggleCompact_Click(object sender, RoutedEventArgs e)
        {
            if (Width > 620)
            {
                Width = 520;
                ColInfoView.Width = new GridLength(0);
            }
            else
            {
                Width = 800;
                ColInfoView.Width = new GridLength(280);
            }
            PositionAboveTray();
        }

        private void BtnMinimizeTray_Click(object sender, RoutedEventArgs e)
        {
            Hide();
            if (SettingsService.Instance.Current.AutoTrimRam)
            {
                MemoryTrimService.ScheduleTrim(MemoryTrimService.DefaultDelayMs, skipIfRecentlyTrimmed: true);
            }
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

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            if (PanelMonitor == null || PanelGame == null || PanelApps == null || PanelRules == null || PanelStats == null || PanelDns == null || PanelHotspot == null || PanelSettings == null) return;
            PanelMonitor.Visibility = TabMonitor.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelGame.Visibility = TabGame.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelApps.Visibility = TabApps.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelRules.Visibility = TabRules.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelStats.Visibility = TabStats.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelDns.Visibility = TabDns.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelHotspot.Visibility = TabHotspot.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelSettings.Visibility = TabSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            if (TabMonitor.IsChecked == true) _ = RefreshTcpStackAsync();
            if (TabGame.IsChecked == true) RenderGameAnalyzer();
            if (TabApps.IsChecked == true) RefreshAppsList();
            if (TabRules.IsChecked == true) RefreshRulesLists();
            if (TabStats.IsChecked == true) RenderStatsAndHistory();
            if (TabHotspot.IsChecked == true) _ = RefreshHotspotStateAsync();
        }

        // ==================== CFOSSPEED GAME ANALYZER, WIFI SPECTRUM, TCP & BACKUP ====================

        private void RenderGameAnalyzer()
        {
            var ga = App.CurrentApp?.GameAnalyzer;
            if (ga == null) return;

            var rep = ga.BuildReport();
            TxtGameDiag.Text = rep.Diagnosis;
            BannerGameDiag.Background = rep.Severity == "Critical" ? new SolidColorBrush(Color.FromRgb(0x3A, 0x16, 0x16))
                : rep.Severity == "Warn" ? new SolidColorBrush(Color.FromRgb(0x38, 0x29, 0x12))
                : new SolidColorBrush(Color.FromRgb(0x16, 0x29, 0x20));
            BannerGameDiag.BorderBrush = rep.Severity == "Critical" ? new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44))
                : rep.Severity == "Warn" ? new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B))
                : new SolidColorBrush(Color.FromRgb(0x2E, 0x6B, 0x47));

            var samples = rep.Samples;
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
        }

        private async Task RefreshTcpStackAsync()
        {
            var info = await Task.Run(() => TcpTuningAndAdapterService.ReadTcpStackAndStats());
            TxtTcpStackSummary.Text = $"Auto-Tuning (RWIN): {info.AutoTuningLevel} · Congestion: {info.CongestionProvider} · ECN: {info.EcnCapability} · RSC: {info.RscState} · MTU: {info.MtuBytes} · Retransmit: {info.RetransmitPercent}%";
        }

        private async void BtnOptimizeTcp_Click(object sender, RoutedEventArgs e)
        {
            TxtFooterStatus.Text = "Applying optimal Windows TCP / RWIN settings...";
            bool ok = await TcpTuningAndAdapterService.ApplyOptimalTcpStackAsync(enableEcn: true, experimentalRwin: false);
            await RefreshTcpStackAsync();
            TxtFooterStatus.Text = ok ? "Windows TCP Stack & RWIN optimized" : "Elevation cancelled or failed";
        }

        private async void BtnProbeMtu_Click(object sender, RoutedEventArgs e)
        {
            TxtFooterStatus.Text = "Probing optimal Path MTU...";
            int mtu = await TcpTuningAndAdapterService.ProbePathMtuAsync(SettingsService.Instance.Current.PingTarget);
            TxtFooterStatus.Text = $"Optimal Path MTU: {mtu} bytes";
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

        private void CfpsShapingToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading || !RequireUnlockedPin()) return;
            var s = SettingsService.Instance.Current;
            s.FavorPingMode = ChkFavorPing.IsChecked == true;
            s.ForegroundBoostEnabled = ChkFgBoost.IsChecked == true;
            SettingsService.Instance.Save(notify: false);
            TxtFooterStatus.Text = s.FavorPingMode ? "Low-Latency (Favor Ping) active" : "Favor Bandwidth active";
        }

        private void CfpsBehavior_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            s.OverlayAutoClickThrough = ChkOverlayAutoClick.IsChecked == true;
            s.OverlayHideOnFullscreen = ChkOverlayHideFs.IsChecked == true;
            s.NetTalkEnabled = ChkNetTalk.IsChecked == true;
            s.AutoDnsRefreshEnabled = ChkAutoDnsRefresh.IsChecked == true;
            s.AutoTrimRam = ChkAutoTrimRam.IsChecked == true;
            SettingsService.Instance.Save();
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
                ColSlotP2p.Width = new GridLength(1, GridUnitType.Star);
                ColSlotSys.Width = new GridLength(1, GridUnitType.Star);
                return;
            }
            double t = sl.TotalBps;
            ColSlotGame.Width = new GridLength(Math.Max(0.02, sl.GamingBps / t), GridUnitType.Star);
            ColSlotVoip.Width = new GridLength(Math.Max(0.02, sl.VoipBps / t), GridUnitType.Star);
            ColSlotStream.Width = new GridLength(Math.Max(0.02, sl.StreamingBps / t), GridUnitType.Star);
            ColSlotBrowser.Width = new GridLength(Math.Max(0.02, sl.BrowserBps / t), GridUnitType.Star);
            ColSlotP2p.Width = new GridLength(Math.Max(0.02, sl.P2pDownloadBps / t), GridUnitType.Star);
            ColSlotSys.Width = new GridLength(Math.Max(0.02, sl.SystemOtherBps / t), GridUnitType.Star);
            TxtSlotsLegend.Text = $"Game {sl.GamingBps * 100 / t:0}% · VoIP {sl.VoipBps * 100 / t:0}% · Web {sl.BrowserBps * 100 / t:0}% · DL {sl.P2pDownloadBps * 100 / t:0}%";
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
                SettingsService.Instance.Save(notify: false);
                TxtCalibrationSummary.Text = $"Calibrated: ↓ {res.DownloadMbps:0.0} Mbps · ↑ {res.UploadMbps:0.0} Mbps · Idle {res.IdlePingMs} ms · Bufferbloat Grade {res.BufferbloatGrade} (+{res.BufferbloatDeltaMs} ms)";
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
            if (e.Key == Key.Enter) await ExecuteSpdCommandAsync(TxtSpdInput.Text);
        }

        private async Task ExecuteSpdCommandAsync(string cmd)
        {
            if (App.CurrentApp == null) return;
            TxtSpdOutput.Text = await SpdConsoleService.ExecuteAsync(
                cmd,
                SettingsService.Instance.Current,
                App.CurrentApp.LatestApps,
                App.CurrentApp.LatestSnapshot);
        }

        private void BtnTrimRamNow_Click(object sender, RoutedEventArgs e)
        {
            double before = MemoryTrimService.CurrentWorkingSetMb;
            MemoryTrimService.TrimNow();
            double after = MemoryTrimService.CurrentWorkingSetMb;
            TxtRamFootprint.Text = $"RAM: {after:0.0} MB";
            TxtFooterStatus.Text = $"RAM trimmed ({before:0.0} MB -> {after:0.0} MB)";
        }

        private void BtnDismissUpdateBanner_Click(object sender, RoutedEventArgs e) => BannerUpdateSuccess.Visibility = Visibility.Collapsed;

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

        private void AppViewFilter_Changed(object sender, RoutedEventArgs e) { if (!_loading) BindFilteredApps(); }
        private void TxtAppFilter_TextChanged(object sender, TextChangedEventArgs e) => BindFilteredApps();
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
            if (_loading || _applyingRule || !RequireUnlockedPin() || sender is not ComboBox cb || cb.Tag is not string exe || cb.SelectedIndex < 0) return;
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
            if (_loading || _applyingRule || !RequireUnlockedPin() || sender is not ComboBox cb || cb.Tag is not string exe || cb.SelectedIndex < 0) return;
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

        private async void BtnFlushDns_Click(object sender, RoutedEventArgs e)
        {
            TxtFooterStatus.Text = "Flushing DNS cache...";
            bool ok = await Task.Run(DnsService.FlushDnsCache);
            TxtFooterStatus.Text = ok ? "DNS cache flushed" : "Flush failed";
        }

        private void CmbAdapters_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.SelectedAdapterId =
                (CmbAdapters.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
            SettingsService.Instance.Save(notify: false);
        }

        private void OverlaySetting_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var s = SettingsService.Instance.Current;
            s.OverlayEnabled = ChkOverlayEnabled.IsChecked == true;
            s.OverlayClickThrough = ChkOverlayClickThrough.IsChecked == true;
            s.OverlayShowPing = ChkOverlayPing.IsChecked == true;
            s.DynamicTrayIcon = ChkDynamicTray.IsChecked == true;
            SettingsService.Instance.Save();
        }

        private void CmbPingTarget_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.PingTarget =
                (CmbPingTarget.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "1.1.1.1";
            SettingsService.Instance.Save(notify: false);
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

        private void CmbLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            SettingsService.Instance.Current.Language =
                (CmbLanguage.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "English";
            SettingsService.Instance.Save();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (App.CurrentApp?.IsExiting != true)
            {
                e.Cancel = true;
                Hide();
                if (SettingsService.Instance.Current.AutoTrimRam)
                {
                    MemoryTrimService.ScheduleTrim(MemoryTrimService.DefaultDelayMs, skipIfRecentlyTrimmed: true);
                }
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
