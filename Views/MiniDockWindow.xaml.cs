using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CryoNet.Models;
using CryoNet.Services;

namespace CryoNet.Views
{
    public sealed class MiniDockAppRowVm
    {
        public string AppName { get; init; } = "";
        public string ExePath { get; init; } = "";
        public string RateLabel { get; init; } = "";
        public string BlockText { get; init; } = "Block";
        public System.Windows.Media.ImageSource? AppIcon { get; init; }
    }

    public partial class MiniDockWindow : Window
    {
        public MiniDockWindow()
        {
            InitializeComponent();
            SnapToEdge();
            if (App.CurrentApp != null)
            {
                App.CurrentApp.TelemetryUpdated += OnTelemetryUpdated;
                RefreshUi(App.CurrentApp.LatestSnapshot);
            }
        }

        public void SnapToEdge()
        {
            var wa = SystemParameters.WorkArea;
            var s = SettingsService.Instance.Current;
            Left = s.MiniDockRightSide ? Math.Max(wa.Left + 8, wa.Right - Width - 10) : wa.Left + 10;
            Top = wa.Top + Math.Max(16, (wa.Height - Height) / 2.0);
        }

        private void OnTelemetryUpdated(NetworkSnapshot snap, WifiStatusInfo _) =>
            Dispatcher.BeginInvoke(new Action(() => RefreshUi(snap)));

        private void RefreshUi(NetworkSnapshot snap)
        {
            var s = SettingsService.Instance.Current;
            var u = s.RateUnitMode;
            TxtDockDl.Text = $"↓ {NetworkMonitorService.FormatSpeed(snap.DownloadBytesPerSec, u)}";
            TxtDockUl.Text = $"↑ {NetworkMonitorService.FormatSpeed(snap.UploadBytesPerSec, u)}";
            TxtDockPing.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "TO";
            TxtDockProfile.Text = ShapingProfileService.DescribeProfile(s.ActiveShapingProfile);
            BtnDockKill.Content = s.KillSwitchActive ? "UNFREEZE Internet" : "Freeze Internet";
            if (App.CurrentApp?.FocusMode.IsActive == true)
            {
                TxtDockFocus.Text = $"Focus Reserve · {App.CurrentApp.FocusMode.GetRemainingLabel()}";
                TxtDockFocus.Visibility = Visibility.Visible;
            }
            else
            {
                TxtDockFocus.Visibility = Visibility.Collapsed;
            }

            var hs = HotspotService.LatestStatusSnapshot;
            if (hs.IsRunning)
            {
                int effMax = Math.Min(Math.Clamp(s.HotspotMaxClients, 1, 12), Math.Max(1, hs.MaxClientCount));
                TxtDockHotspot.Text = $"Hotspot · {hs.ClientCount}/{effMax}";
                TxtDockHotspot.Visibility = Visibility.Visible;
            }
            else
            {
                TxtDockHotspot.Visibility = Visibility.Collapsed;
            }

            var apps = (App.CurrentApp?.LatestApps ?? Array.Empty<AppNetworkEntry>()).Take(4).Select(a => new MiniDockAppRowVm
            {
                AppName = a.AppName,
                ExePath = a.ExePath,
                RateLabel = $"↓ {NetworkMonitorService.FormatSpeed(a.DownloadBytesPerSec, u)} · ↑ {NetworkMonitorService.FormatSpeed(a.UploadBytesPerSec, u)}",
                BlockText = a.RuleAction == NetRuleAction.Block ? "Allow" : "Block",
                AppIcon = AppIconCacheService.GetSmallIcon(a.ExePath)
            }).ToList();
            LstDockApps.ItemsSource = apps;
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.OriginalSource is not Button)
            {
                try { DragMove(); } catch { }
            }
        }

        private void BtnOpenMain_Click(object sender, RoutedEventArgs e) => App.CurrentApp?.ShowMainWindow();

        private void BtnHideDock_Click(object sender, RoutedEventArgs e)
        {
            SettingsService.Instance.Current.MiniDockEnabled = false;
            SettingsService.Instance.Save();
        }

        private async void BtnDockBlock_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string exe) return;
            var s = SettingsService.Instance.Current;
            s.AppRules.TryGetValue(exe, out var rule);
            rule ??= new AppNetworkRule { ExePath = exe, AppName = System.IO.Path.GetFileNameWithoutExtension(exe) };
            rule.Action = rule.Action == NetRuleAction.Block ? NetRuleAction.Allow : NetRuleAction.Block;
            if (await FirewallAndQosService.ApplyRuleAsync(rule, s, includeQos: false))
            {
                s.AppRules[exe] = rule;
                SettingsService.Instance.Save();
            }
        }

        private void BtnDockKill_Click(object sender, RoutedEventArgs e) => _ = App.CurrentApp?.ToggleKillSwitchAsync();

        protected override void OnClosed(EventArgs e)
        {
            if (App.CurrentApp != null) App.CurrentApp.TelemetryUpdated -= OnTelemetryUpdated;
            base.OnClosed(e);
        }
    }
}
