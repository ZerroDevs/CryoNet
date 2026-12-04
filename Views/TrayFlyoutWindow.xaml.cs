using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CryoNet.Models;
using CryoNet.Services;

namespace CryoNet.Views
{
    public sealed class FlyoutAppItem
    {
        public string AppName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public string RateLabel { get; init; } = "";
        public string BlockText { get; init; } = "Block";
        public ImageSource? AppIcon { get; init; }
    }

    public partial class TrayFlyoutWindow : Window
    {
        private DateTime _shownUtc = DateTime.MinValue;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        public TrayFlyoutWindow()
        {
            InitializeComponent();
        }

        public void ShowAboveTray()
        {
            var area = SystemParameters.WorkArea;
            if (GetCursorPos(out var pt))
            {
                IntPtr hMon = MonitorFromPoint(pt, 2 /* MONITOR_DEFAULTTONEAREST */);
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (hMon != IntPtr.Zero && GetMonitorInfo(hMon, ref mi))
                {
                    var dpi = VisualTreeHelper.GetDpi(this);
                    double sx = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
                    double sy = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;
                    double wLeft = mi.rcWork.Left / sx;
                    double wTop = mi.rcWork.Top / sy;
                    double wRight = mi.rcWork.Right / sx;
                    double wBottom = mi.rcWork.Bottom / sy;
                    double curX = pt.X / sx;
                    Left = Math.Clamp(curX - Width / 2.0, wLeft + 8, wRight - Width - 10);
                    Top = Math.Max(wTop + 8, wBottom - Height - 10);
                }
                else
                {
                    Left = area.Right - Width - 10;
                    Top = area.Bottom - Height - 10;
                }
            }
            else
            {
                Left = area.Right - Width - 10;
                Top = area.Bottom - Height - 10;
            }
            _shownUtc = DateTime.UtcNow;
            Show();
            Activate();
        }

        public void UpdateTelemetry(
            NetworkSnapshot snap,
            IReadOnlyList<AppNetworkEntry> apps,
            NetSettings settings,
            FocusModeService focus)
        {
            var unit = settings.RateUnitMode;
            TxtFlyoutDown.Text = NetworkMonitorService.FormatSpeed(snap.DownloadBytesPerSec, unit);
            TxtFlyoutUp.Text = NetworkMonitorService.FormatSpeed(snap.UploadBytesPerSec, unit);
            TxtFlyoutPing.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "-- ms";

            RenderSparkline(snap.DownloadHistory, snap.UploadHistory);

            RadFlyBalanced.IsChecked = settings.ActiveShapingProfile == ShapingProfile.Balanced;
            RadFlyGaming.IsChecked = settings.ActiveShapingProfile == ShapingProfile.Gaming;
            RadFlyStreaming.IsChecked = settings.ActiveShapingProfile == ShapingProfile.Streaming;
            RadFlyMaxDl.IsChecked = settings.ActiveShapingProfile == ShapingProfile.MaxDownload;

            BtnFlyFreeze.Content = settings.KillSwitchActive ? "Unfreeze" : "Freeze";
            BtnFlyFocus.Content = focus.IsActive ? $"Focus {focus.GetRemainingLabel()}" : "Focus 30m";
            var snooze = App.CurrentApp?.RuleSnooze;
            BtnFlySnooze.Content = snooze?.IsActive == true ? $"Snooze {snooze.GetRemainingLabel()}" : "Snooze 15m";
            var wd = App.CurrentApp?.GatewayWatchdog;
            if (wd != null)
            {
                TxtFlyoutWatchdog.Text = wd.LastDiagnosis;
                TxtFlyoutWatchdog.SetResourceReference(TextBlock.ForegroundProperty, wd.CurrentState == WatchdogState.Healthy ? "SuccessBrush" : "WarnBannerTextBrush");
            }

            var activeHogs = apps
                .Where(a => !string.IsNullOrWhiteSpace(a.ExePath) && a.TotalBytesPerSec > 0)
                .OrderByDescending(a => a.TotalBytesPerSec)
                .Take(3)
                .ToList();
            if (activeHogs.Count == 0)
            {
                activeHogs = apps
                    .Where(a => !string.IsNullOrWhiteSpace(a.ExePath) && a.TotalSockets > 0)
                    .OrderByDescending(a => a.TotalSockets)
                    .Take(3)
                    .ToList();
            }

            var top = activeHogs
                .Select(a =>
                {
                    bool isBlocked = settings.AppRules.TryGetValue(a.ExePath, out var r) && r.Action == NetRuleAction.Block;
                    return new FlyoutAppItem
                    {
                        AppName = a.AppName,
                        ExePath = a.ExePath,
                        RateLabel = $"↓ {NetworkMonitorService.FormatSpeed(a.DownloadBytesPerSec, unit)} · ↑ {NetworkMonitorService.FormatSpeed(a.UploadBytesPerSec, unit)}",
                        BlockText = isBlocked ? "Allow" : "Block",
                        AppIcon = AppIconCacheService.GetSmallIcon(a.ExePath)
                    };
                })
                .ToList();
            LstFlyoutApps.ItemsSource = top;
            TxtFlyoutEmpty.Visibility = top.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RenderSparkline(IReadOnlyList<double> down, IReadOnlyList<double> up)
        {
            double w = 274;
            double h = 34;
            var dSlice = down.TakeLast(24).ToArray();
            var uSlice = up.TakeLast(24).ToArray();
            double maxVal = Math.Max(32 * 1024, Math.Max(dSlice.DefaultIfEmpty(0).Max(), uSlice.DefaultIfEmpty(0).Max()));
            FlyoutDownLine.Points = BuildPts(dSlice, w, h, maxVal);
            FlyoutUpLine.Points = BuildPts(uSlice, w, h, maxVal);
        }

        private static PointCollection BuildPts(double[] vals, double w, double h, double maxVal)
        {
            var pts = new PointCollection();
            if (vals.Length < 2) return pts;
            for (int i = 0; i < vals.Length; i++)
            {
                double x = (i / (double)(vals.Length - 1)) * w;
                double y = h - 3 - Math.Clamp(vals[i] / maxVal, 0, 1) * (h - 6);
                pts.Add(new Point(x, y));
            }
            return pts;
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            if ((DateTime.UtcNow - _shownUtc).TotalMilliseconds > 250)
            {
                Hide();
            }
        }

        private void BtnOpenMain_Click(object sender, RoutedEventArgs e)
        {
            Hide();
            App.CurrentApp?.ShowMainWindow();
        }

        private async void BtnFlySnooze_Click(object sender, RoutedEventArgs e)
        {
            var app = App.CurrentApp;
            if (app == null) return;
            var s = SettingsService.Instance.Current;
            if (app.RuleSnooze.IsActive) app.RuleSnooze.Cancel(s);
            else app.RuleSnooze.Activate(s, 15);
            SettingsService.Instance.Save();
            await FirewallAndQosService.SyncAllRulesAsync(s);
            BtnFlySnooze.Content = app.RuleSnooze.IsActive ? $"Snooze {app.RuleSnooze.GetRemainingLabel()}" : "Snooze 15m";
            app.NotifyRulesUpdated();
        }

        private async void FlyProfile_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag && Enum.TryParse<ShapingProfile>(tag, out var profile))
            {
                await ShapingProfileService.ApplyProfileAndSyncAsync(SettingsService.Instance.Current, profile);
                App.CurrentApp?.NotifyRulesUpdated();
            }
        }

        private async void BtnFlyCap_Click(object sender, RoutedEventArgs e)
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
            App.CurrentApp?.NotifyRulesUpdated();
        }

        private async void BtnFlyBlock_Click(object sender, RoutedEventArgs e)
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
            App.CurrentApp?.NotifyRulesUpdated();
        }

        private async void BtnFlyFocus_Click(object sender, RoutedEventArgs e)
        {
            var app = App.CurrentApp;
            if (app == null) return;
            await app.ToggleFocusReserveAsync(30);
        }

        private async void BtnFlyFreeze_Click(object sender, RoutedEventArgs e)
        {
            var app = App.CurrentApp;
            if (app == null) return;
            await app.ToggleKillSwitchAsync();
        }
    }
}
