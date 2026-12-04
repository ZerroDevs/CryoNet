using System;
using System.Runtime.InteropServices;
using System.Windows;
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
            if (s.OverlayLeft.HasValue && s.OverlayTop.HasValue)
            {
                Left = s.OverlayLeft.Value;
                Top = s.OverlayTop.Value;
            }
            else
            {
                var wa = SystemParameters.WorkArea;
                Left = wa.Left + 16;
                Top = wa.Top + 16;
            }

            if (App.CurrentApp != null)
            {
                App.CurrentApp.TelemetryUpdated += OnTelemetryUpdated;
                UpdateFromSnapshot(App.CurrentApp.LatestSnapshot);
            }
        }

        public void ApplySettings()
        {
            var s = SettingsService.Instance.Current;
            Opacity = Math.Clamp(s.OverlayOpacity, 0.3, 1.0);
            var pingVis = s.OverlayShowPing ? Visibility.Visible : Visibility.Collapsed;
            TxtPingSep.Visibility = pingVis;
            TxtPing.Visibility = pingVis;
            ApplyClickThrough();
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
            var unit = SettingsService.Instance.Current.RateUnitMode;
            TxtDown.Text = NetworkMonitorService.FormatSpeed(snap.DownloadBytesPerSec, unit);
            TxtUp.Text = NetworkMonitorService.FormatSpeed(snap.UploadBytesPerSec, unit);
            TxtPing.Text = snap.PingReachable ? $"{snap.PingMs} ms" : "timeout";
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
