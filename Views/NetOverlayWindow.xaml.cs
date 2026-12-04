using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using CryoNet.Models;
using CryoNet.Services;

namespace CryoNet.Views
{
    public partial class NetOverlayWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private bool _hoverUnlocked;
        private DateTime _hoverEnteredUtc;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        public NetOverlayWindow()
        {
            InitializeComponent();
            SourceInitialized += (_, _) => ApplyClickThrough();

            var s = SettingsService.Instance.Current;
            if (s.OverlaySnapCorner != "Free")
            {
                Loaded += (_, _) => ApplyCornerSnap(s.OverlaySnapCorner);
            }
            else if (s.OverlayLeft.HasValue && s.OverlayTop.HasValue)
            {
                Left = s.OverlayLeft.Value;
                Top = s.OverlayTop.Value;
                Loaded += (_, _) => ClampToVirtualScreen();
            }
            else
            {
                ResetPosition();
            }

            if (App.CurrentApp != null)
            {
                App.CurrentApp.TelemetryUpdated += OnTelemetryUpdated;
                UpdateFromSnapshot(App.CurrentApp.LatestSnapshot);
            }
        }

        public void ResetPosition()
        {
            var wa = SystemParameters.WorkArea;
            Left = wa.Left + 16;
            Top = wa.Top + 16;
        }

        public void ClampToVirtualScreen()
        {
            double vLeft = SystemParameters.VirtualScreenLeft;
            double vTop = SystemParameters.VirtualScreenTop;
            double vRight = vLeft + SystemParameters.VirtualScreenWidth;
            double vBottom = vTop + SystemParameters.VirtualScreenHeight;
            double w = ActualWidth > 20 ? ActualWidth : 190;
            double h = ActualHeight > 20 ? ActualHeight : 44;

            if (Left < vLeft) Left = vLeft + 8;
            if (Top < vTop) Top = vTop + 8;
            if (Left + w > vRight) Left = Math.Max(vLeft + 8, vRight - w - 8);
            if (Top + h > vBottom) Top = Math.Max(vTop + 8, vBottom - h - 8);
        }

        public void ApplyCornerSnap(string corner)
        {
            var wa = SystemParameters.WorkArea;
            double w = ActualWidth > 20 ? ActualWidth : 190;
            double h = ActualHeight > 20 ? ActualHeight : 46;
            switch (corner)
            {
                case "TopLeft":
                    Left = wa.Left + 14;
                    Top = wa.Top + 14;
                    break;
                case "TopRight":
                    Left = Math.Max(wa.Left + 14, wa.Right - w - 14);
                    Top = wa.Top + 14;
                    break;
                case "BottomRight":
                    Left = Math.Max(wa.Left + 14, wa.Right - w - 14);
                    Top = Math.Max(wa.Top + 14, wa.Bottom - h - 14);
                    break;
            }
            ClampToVirtualScreen();
        }

        public void ApplySettings()
        {
            var s = SettingsService.Instance.Current;
            Opacity = Math.Clamp(s.OverlayOpacity, 0.3, 1.0);
            bool showPing = s.OverlayShowPing || s.HudSkin == HudSkin.Gamer;
            var pingVis = showPing ? Visibility.Visible : Visibility.Collapsed;
            TxtPingSep.Visibility = s.HudSkin == HudSkin.Gamer ? Visibility.Collapsed : pingVis;
            TxtPing.Visibility = pingVis;

            bool isGamer = s.HudSkin == HudSkin.Gamer;
            var speedVis = isGamer ? Visibility.Collapsed : Visibility.Visible;
            TxtDownArrow.Visibility = speedVis;
            TxtDown.Visibility = speedVis;
            TxtUpArrow.Visibility = speedVis;
            TxtUp.Visibility = speedVis;
            TxtGamerMetrics.Visibility = isGamer ? Visibility.Visible : Visibility.Collapsed;
            HudSparklineCanvas.Visibility = s.OverlayShowSparkline ? Visibility.Visible : Visibility.Collapsed;
            RowHudSub.Visibility = s.HudSkin == HudSkin.Compact ? Visibility.Collapsed : Visibility.Visible;

            if (s.OverlaySnapCorner != "Free") ApplyCornerSnap(s.OverlaySnapCorner);
            else ClampToVirtualScreen();

            ApplyClickThrough();
            if (App.CurrentApp != null) UpdateFromSnapshot(App.CurrentApp.LatestSnapshot);
        }

        private void ApplyClickThrough()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            var s = SettingsService.Instance.Current;
            bool transparent = s.OverlayClickThrough || (s.OverlayAutoClickThrough && !_hoverUnlocked);
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            if (transparent)
                exStyle |= WS_EX_TRANSPARENT;
            else
                exStyle &= ~WS_EX_TRANSPARENT;

            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        private void UpdateFullscreenAndAutoClickThrough()
        {
            var s = SettingsService.Instance.Current;
            if (s.OverlayHideOnFullscreen)
            {
                IntPtr fg = GetForegroundWindow();
                var myHwnd = new WindowInteropHelper(this).Handle;
                bool hiddenForFs = false;
                if (fg != IntPtr.Zero && fg != myHwnd && GetWindowRect(fg, out var r))
                {
                    int w = r.Right - r.Left;
                    int h = r.Bottom - r.Top;
                    double sw = SystemParameters.PrimaryScreenWidth;
                    double sh = SystemParameters.PrimaryScreenHeight;
                    if (w >= sw - 2 && h >= sh - 2) hiddenForFs = true;
                }
                Visibility = hiddenForFs ? Visibility.Hidden : Visibility.Visible;
            }
            else if (Visibility != Visibility.Visible)
            {
                Visibility = Visibility.Visible;
            }

            if (s.OverlayAutoClickThrough && !s.OverlayClickThrough && GetCursorPos(out var pt))
            {
                bool inside = pt.X >= Left && pt.X <= Left + ActualWidth && pt.Y >= Top && pt.Y <= Top + ActualHeight;
                if (inside)
                {
                    if (_hoverEnteredUtc == default) _hoverEnteredUtc = DateTime.UtcNow;
                    if (!_hoverUnlocked && (DateTime.UtcNow - _hoverEnteredUtc).TotalSeconds >= 2.0)
                    {
                        _hoverUnlocked = true;
                        ApplyClickThrough();
                    }
                }
                else
                {
                    _hoverEnteredUtc = default;
                    if (_hoverUnlocked)
                    {
                        _hoverUnlocked = false;
                        ApplyClickThrough();
                    }
                }
            }
        }

        private void OnTelemetryUpdated(NetworkSnapshot snap, WifiStatusInfo _) =>
            Dispatcher.BeginInvoke(new Action(() =>
            {
                UpdateFullscreenAndAutoClickThrough();
                UpdateFromSnapshot(snap);
            }));

        private void UpdateFromSnapshot(NetworkSnapshot snap)
        {
            var s = SettingsService.Instance.Current;
            var unit = s.RateUnitMode;
            TxtDown.Text = NetworkMonitorService.FormatSpeed(snap.DownloadBytesPerSec, unit);
            TxtUp.Text = NetworkMonitorService.FormatSpeed(snap.UploadBytesPerSec, unit);
            UpdateHudFavorPingPill(s);
            TxtPing.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "timeout";

            if (s.OverlayShowSparkline && snap.DownloadHistory.Count > 1)
            {
                double[] dVals = snap.DownloadHistory.TakeLast(24).ToArray();
                double[] uVals = snap.UploadHistory.TakeLast(24).ToArray();
                double maxR = Math.Max(32 * 1024, Math.Max(dVals.Max(), uVals.Max()));
                double sw = HudSparklineCanvas.Width > 20 ? HudSparklineCanvas.Width : 168;
                double sh = HudSparklineCanvas.Height > 6 ? HudSparklineCanvas.Height : 16;
                var dPts = new System.Windows.Media.PointCollection(dVals.Length);
                var uPts = new System.Windows.Media.PointCollection(uVals.Length);
                for (int i = 0; i < dVals.Length; i++)
                {
                    double x = (i / (double)Math.Max(1, dVals.Length - 1)) * sw;
                    double dy = sh - (Math.Clamp(dVals[i] / maxR, 0, 1) * (sh - 2)) - 1;
                    double uy = sh - (Math.Clamp(uVals[i] / maxR, 0, 1) * (sh - 2)) - 1;
                    dPts.Add(new Point(x, dy));
                    uPts.Add(new Point(x, uy));
                }
                HudDownSpark.Points = dPts;
                HudUpSpark.Points = uPts;
            }

            if (s.HudSkin == HudSkin.Compact) return;

            var topApp = App.CurrentApp?.LatestApps.OrderByDescending(a => a.TotalBytesPerSec).FirstOrDefault();
            string topText = topApp != null && topApp.TotalBytesPerSec > 512
                ? $"{topApp.AppName} ({NetworkMonitorService.FormatSpeed(topApp.TotalBytesPerSec, unit)})"
                : "Line idle";
            string profileLabel = ShapingProfileService.DescribeProfile(s.ActiveShapingProfile);

            if (s.HudSkin == HudSkin.Detailed)
            {
                TxtHudSubLeft.Text = $"Jitter {snap.JitterMs} ms · Top: {topText}";
                TxtHudSubRight.Text = profileLabel;
            }
            if (s.HudSkin == HudSkin.Gamer)
            {
                TxtGamerMetrics.Text = $" · Jitter {snap.JitterMs} ms · Loss {snap.LossPercent}%";
                string grade = string.IsNullOrEmpty(s.BufferbloatGrade) ? "Uncalibrated" : $"Bloat {s.BufferbloatGrade}";
                TxtHudSubLeft.Text = $"{grade} · {topText}";
                TxtHudSubRight.Text = profileLabel;
            }
        }

        private void UpdateHudFavorPingPill(NetSettings s)
        {
            BtnHudFavorPing.Visibility = !s.OverlayClickThrough ? Visibility.Visible : Visibility.Collapsed;
            BtnHudFavorPing.Background = new System.Windows.Media.SolidColorBrush(s.FavorPingMode ? System.Windows.Media.Color.FromArgb(0x28, 0x22, 0xC5, 0x5E) : System.Windows.Media.Color.FromRgb(0x1E, 0x29, 0x3B));
            TxtHudFavorPing.Foreground = new System.Windows.Media.SolidColorBrush(s.FavorPingMode ? System.Windows.Media.Color.FromRgb(0x4A, 0xDE, 0x80) : System.Windows.Media.Color.FromRgb(0x94, 0xA3, 0xB8));
        }

        private async void BtnHudFavorPing_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            e.Handled = true;
            var s = SettingsService.Instance.Current;
            s.FavorPingMode = !s.FavorPingMode;
            SettingsService.Instance.Save(notify: false);
            UpdateHudFavorPingPill(s);
            await FirewallAndQosService.ApplyFavorPingCeilingAsync(s);
            App.CurrentApp?.NotifyRulesUpdated();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (SettingsService.Instance.Current.OverlayClickThrough) return;
            if (e.ChangedButton == MouseButton.Left)
            {
                try
                {
                    DragMove();
                    SettingsService.Instance.Current.OverlayLeft = Left;
                    SettingsService.Instance.Current.OverlayTop = Top;
                    SettingsService.Instance.Save(notify: false);
                }
                catch
                {
                }
            }
        }

        private void Window_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            var s = SettingsService.Instance.Current;
            var menu = new ContextMenu();
            if (Application.Current?.Resources != null)
                menu.Resources.MergedDictionaries.Add(Application.Current.Resources);

            var mOpen = new MenuItem { Header = "Open CryoNet" };
            mOpen.Click += (_, _) => App.CurrentApp?.ShowMainWindow();

            var mSkins = new MenuItem { Header = "HUD Skin" };
            foreach (HudSkin skin in Enum.GetValues<HudSkin>())
            {
                var item = new MenuItem
                {
                    Header = skin.ToString(),
                    IsCheckable = true,
                    IsChecked = s.HudSkin == skin
                };
                HudSkin chosen = skin;
                item.Click += (_, _) =>
                {
                    s.HudSkin = chosen;
                    SettingsService.Instance.Save();
                };
                mSkins.Items.Add(item);
            }

            var mPing = new MenuItem { Header = "Show Ping", IsCheckable = true, IsChecked = s.OverlayShowPing };
            mPing.Click += (_, _) => { s.OverlayShowPing = !s.OverlayShowPing; SettingsService.Instance.Save(); };

            var mSpark = new MenuItem { Header = "Mini Sparkline", IsCheckable = true, IsChecked = s.OverlayShowSparkline };
            mSpark.Click += (_, _) => { s.OverlayShowSparkline = !s.OverlayShowSparkline; SettingsService.Instance.Save(); };

            var mSnap = new MenuItem { Header = "Snap Corner" };
            foreach (string c in new[] { "Free", "TopLeft", "TopRight", "BottomRight" })
            {
                string chosen = c;
                var cItem = new MenuItem { Header = chosen, IsCheckable = true, IsChecked = s.OverlaySnapCorner == chosen };
                cItem.Click += (_, _) => { s.OverlaySnapCorner = chosen; SettingsService.Instance.Save(); };
                mSnap.Items.Add(cItem);
            }

            var mLock = new MenuItem { Header = "Click-Through Lock", IsCheckable = true, IsChecked = s.OverlayClickThrough };
            mLock.Click += (_, _) => { s.OverlayClickThrough = !s.OverlayClickThrough; SettingsService.Instance.Save(); };

            var mReset = new MenuItem { Header = "Reset HUD Position" };
            mReset.Click += (_, _) =>
            {
                s.OverlaySnapCorner = "Free";
                ResetPosition();
                s.OverlayLeft = Left;
                s.OverlayTop = Top;
                SettingsService.Instance.Save(notify: false);
            };

            var mHide = new MenuItem { Header = "Hide HUD" };
            mHide.Click += (_, _) => { s.OverlayEnabled = false; SettingsService.Instance.Save(); };

            menu.Items.Add(mOpen);
            menu.Items.Add(mSkins);
            menu.Items.Add(mSnap);
            menu.Items.Add(new Separator());
            menu.Items.Add(mPing);
            menu.Items.Add(mSpark);
            menu.Items.Add(mLock);
            menu.Items.Add(mReset);
            menu.Items.Add(new Separator());
            menu.Items.Add(mHide);

            menu.PlacementTarget = this;
            menu.IsOpen = true;
            e.Handled = true;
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
