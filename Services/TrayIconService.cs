using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using CryoNet.Models;

namespace CryoNet.Services
{
    /// <summary>
    /// CryoTray-style merged dual-row 32x32 tray badge (Top: Download speed, Bottom: Upload speed)
    /// hosted on a message-only HWND_MESSAGE window + dark CryoTray-styled WPF ContextMenu.
    /// </summary>
    public sealed class TrayIconService : IDisposable
    {
        private const int IconSize = 32;
        private const int IconHalf = IconSize / 2;
        private const int WM_TRAYICON = 0x8001;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONUP = 0x0205;
        private const uint NIM_ADD = 0x00000000;
        private const uint NIM_MODIFY = 0x00000001;
        private const uint NIM_DELETE = 0x00000002;
        private const uint NIF_MESSAGE = 0x00000001;
        private const uint NIF_ICON = 0x00000002;
        private const uint NIF_TIP = 0x00000004;
        private const uint NIF_INFO = 0x00000010;
        private const uint NIIF_INFO = 0x00000001;
        private const uint NIIF_WARNING = 0x00000002;

        private static readonly Color DownBg = Color.FromRgb(0x8D, 0xD0, 0xFA);   // CryoTray Ice Blue
        private static readonly Color UpBg = Color.FromRgb(0xC6, 0xD8, 0x5D);     // CryoTray Lime Green
        private static readonly Color DividerColor = Color.FromRgb(0x1E, 0x1E, 0x1E);
        private static readonly Color BadgeInk = Color.FromRgb(0x14, 0x14, 0x14);

        private readonly HwndSource _source;
        private readonly uint _taskbarCreatedMsg;
        private IntPtr _fallbackIcon;
        private IntPtr _dynamicIcon;
        private bool _added;
        private double _lastDownBps;
        private double _lastUpBps;
        private readonly double[] _sparkDown = new double[16];
        private readonly double[] _sparkUp = new double[16];
        private Window? _menuHostWindow;
        private ContextMenu? _contextMenu;
        private string _lastRenderKey = "";

        public event Action? OpenRequested;
        public event Action? FlyoutRequested;
        public event Action<TrayBadgeMode>? TrayBadgeModeRequested;
        public event Action? OpenGameAnalyzerRequested;
        public event Action? ToggleOverlayRequested;
        public event Action? ToggleClickThroughRequested;
        public event Action? ToggleFavorPingRequested;
        public event Action? ToggleFgBoostRequested;
        public event Action? ToggleBlockerRequested;
        public event Action? ToggleLimiterRequested;
        public event Action<ShapingProfile>? ShapingProfileRequested;
        public event Action<HudSkin>? HudSkinRequested;
        public event Action? ToggleHotspotRequested;
        public event Action? ToggleKillSwitchRequested;
        public event Action? ToggleMiniDockRequested;
        public event Action? FlushDnsRequested;
        public event Action? CheckUpdatesRequested;
        public event Action? ExitRequested;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATAW
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public uint dwState;
            public uint dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public uint uTimeoutOrVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public uint dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
        private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr ExtractIcon(IntPtr hInst, string lpszExeFileName, int nIconIndex);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr CreateIconIndirect(ref ICONINFO piconinfo);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int DrawTextW(IntPtr hdc, string lpchText, int cchText, ref RECT lprc, uint format);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

        [DllImport("gdi32.dll")]
        private static extern int SetBkMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern uint SetTextColor(IntPtr hdc, uint color);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFontW(int cHeight, int cWidth, int cEscapement, int cOrientation, int cWeight,
            uint bItalic, uint bUnderline, uint bStrikeOut, uint iCharSet, uint iOutPrecision, uint iClipPrecision,
            uint iQuality, uint iPitchAndFamily, string pszFaceName);

        [DllImport("gdi32.dll")]
        private static extern bool GdiFlush();

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateBitmap(int nWidth, int nHeight, uint cPlanes, uint cBitsPerPel, IntPtr lpvBits);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr ho);

        public TrayIconService()
        {
            _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
            _source = new HwndSource(new HwndSourceParameters("CryoNetTraySink")
            {
                Width = 0,
                Height = 0,
                WindowStyle = 0,
                ParentWindow = new IntPtr(-3) // HWND_MESSAGE: zero taskbar/ghost window
            });
            _source.AddHook(WndProc);

            string? exe = Environment.ProcessPath;
            _fallbackIcon = !string.IsNullOrEmpty(exe) ? ExtractIcon(IntPtr.Zero, exe, 0) : IntPtr.Zero;
            IntPtr initial = RenderMergedBadge(0, 0);
            if (initial != IntPtr.Zero) _dynamicIcon = initial;
            AddIcon("CryoNet", initial != IntPtr.Zero ? initial : _fallbackIcon);
        }

        private NOTIFYICONDATAW BuildData(uint flags, IntPtr hIcon, string tip) => new()
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _source.Handle,
            uID = 1,
            uFlags = flags,
            uCallbackMessage = WM_TRAYICON,
            hIcon = hIcon,
            szTip = tip.Length > 127 ? tip[..127] : tip,
            szInfo = "",
            szInfoTitle = ""
        };

        private void AddIcon(string tip, IntPtr hIcon)
        {
            var data = BuildData(NIF_MESSAGE | NIF_ICON | NIF_TIP, hIcon, tip);
            _added = Shell_NotifyIconW(NIM_ADD, ref data);
        }

        public void UpdateLiveStatus(
            double downBps,
            double upBps,
            string tooltip,
            bool dynamicIconEnabled,
            TrayBadgeMode mode = TrayBadgeMode.SpeedDualRow,
            int pingMs = 0)
        {
            _lastDownBps = downBps;
            _lastUpBps = upBps;
            Array.Copy(_sparkDown, 1, _sparkDown, 0, _sparkDown.Length - 1);
            Array.Copy(_sparkUp, 1, _sparkUp, 0, _sparkUp.Length - 1);
            _sparkDown[^1] = downBps;
            _sparkUp[^1] = upBps;
            if (!_added)
            {
                AddIcon(tooltip, _dynamicIcon != IntPtr.Zero ? _dynamicIcon : _fallbackIcon);
                if (!_added) return;
            }

            string renderKey = mode == TrayBadgeMode.MiniSparkline
                ? ""
                : $"{(int)mode}|{dynamicIconEnabled}|{FormatCompactRate(downBps)}|{FormatCompactRate(upBps)}|{pingMs}|{tooltip}";
            if (!string.IsNullOrEmpty(renderKey) && string.Equals(renderKey, _lastRenderKey, StringComparison.Ordinal))
            {
                return;
            }
            _lastRenderKey = renderKey;

            IntPtr nextDynamic = IntPtr.Zero;
            if (dynamicIconEnabled && mode != TrayBadgeMode.ClassicIcon)
            {
                nextDynamic = RenderBadgeForMode(mode, downBps, upBps, pingMs, _sparkDown, _sparkUp);
            }
            IntPtr iconToUse = nextDynamic != IntPtr.Zero ? nextDynamic : _fallbackIcon;
            var data = BuildData(NIF_TIP | (iconToUse != IntPtr.Zero ? NIF_ICON : 0), iconToUse, tooltip);
            Shell_NotifyIconW(NIM_MODIFY, ref data);

            if (nextDynamic != IntPtr.Zero)
            {
                if (_dynamicIcon != IntPtr.Zero) DestroyIcon(_dynamicIcon);
                _dynamicIcon = nextDynamic;
            }
        }

        public void ShowNotification(string title, string message, bool isWarning = false)
        {
            if (!_added || string.IsNullOrWhiteSpace(message)) return;
            var data = new NOTIFYICONDATAW
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
                hWnd = _source.Handle,
                uID = 1,
                uFlags = NIF_INFO,
                szTip = "",
                szInfoTitle = (title ?? "CryoNet").Length > 63 ? title![..63] : (title ?? "CryoNet"),
                szInfo = message.Length > 255 ? message[..255] : message,
                dwInfoFlags = isWarning ? NIIF_WARNING : NIIF_INFO
            };
            Shell_NotifyIconW(NIM_MODIFY, ref data);
        }

        private static unsafe IntPtr RenderMergedBadge(double downBps, double upBps)
        {
            IntPtr hdc = IntPtr.Zero;
            IntPtr hbmColor = IntPtr.Zero;
            IntPtr hbmMask = IntPtr.Zero;
            IntPtr font = IntPtr.Zero;
            try
            {
                hdc = CreateCompatibleDC(IntPtr.Zero);
                if (hdc == IntPtr.Zero) return IntPtr.Zero;

                var bmi = new BITMAPINFO
                {
                    biSize = Marshal.SizeOf<BITMAPINFO>(),
                    biWidth = IconSize,
                    biHeight = -IconSize,
                    biPlanes = 1,
                    biBitCount = 32
                };
                hbmColor = CreateDIBSection(hdc, ref bmi, 0, out IntPtr pBits, IntPtr.Zero, 0);
                if (hbmColor == IntPtr.Zero || pBits == IntPtr.Zero) return IntPtr.Zero;
                hbmMask = CreateBitmap(IconSize, IconSize, 1, 1, IntPtr.Zero);

                uint* pixels = (uint*)pBits;
                uint topPixel = ToOpaqueBgra(DownBg);
                uint divPixel = ToOpaqueBgra(DividerColor);
                uint botPixel = ToOpaqueBgra(UpBg);

                int dividerRow = IconHalf - 1;
                for (int y = 0; y < IconSize; y++)
                {
                    uint rowPixel = y < dividerRow ? topPixel : (y == dividerRow ? divPixel : botPixel);
                    int offset = y * IconSize;
                    for (int x = 0; x < IconSize; x++) pixels[offset + x] = rowPixel;
                }

                string downText = FormatCompactRate(downBps);
                string upText = FormatCompactRate(upBps);
                font = CreateFontW(-13, 0, 0, 0, 700, 0, 0, 0, 0, 0, 0, 4, 0, "Segoe UI");

                IntPtr prevBmp = SelectObject(hdc, hbmColor);
                IntPtr prevFont = font != IntPtr.Zero ? SelectObject(hdc, font) : IntPtr.Zero;
                try
                {
                    SetBkMode(hdc, 1);
                    SetTextColor(hdc, (uint)(BadgeInk.R | (BadgeInk.G << 8) | (BadgeInk.B << 16)));
                    var rTop = new RECT { Left = 0, Top = 0, Right = IconSize, Bottom = dividerRow };
                    var rBot = new RECT { Left = 0, Top = IconHalf, Right = IconSize, Bottom = IconSize };
                    DrawTextW(hdc, downText, downText.Length, ref rTop, 0x0825);
                    DrawTextW(hdc, upText, upText.Length, ref rBot, 0x0825);
                    GdiFlush();
                }
                finally
                {
                    if (prevFont != IntPtr.Zero) SelectObject(hdc, prevFont);
                    SelectObject(hdc, prevBmp);
                }

                ApplyRoundedMask(pixels);

                var ii = new ICONINFO { fIcon = true, hbmMask = hbmMask, hbmColor = hbmColor };
                return CreateIconIndirect(ref ii);
            }
            catch
            {
                return IntPtr.Zero;
            }
            finally
            {
                if (font != IntPtr.Zero) DeleteObject(font);
                if (hbmColor != IntPtr.Zero) DeleteObject(hbmColor);
                if (hbmMask != IntPtr.Zero) DeleteObject(hbmMask);
                if (hdc != IntPtr.Zero) DeleteDC(hdc);
            }
        }

        public static IntPtr RenderBadgeForMode(
            TrayBadgeMode mode,
            double downBps,
            double upBps,
            int pingMs,
            double[]? sparkDown = null,
            double[]? sparkUp = null)
        {
            return mode switch
            {
                TrayBadgeMode.SpeedDualRowDark => RenderDarkDualRowBadge(downBps, upBps),
                TrayBadgeMode.ActivityBars => RenderActivityBarsBadge(downBps, upBps),
                TrayBadgeMode.MiniSparkline => RenderMiniSparklineBadge(sparkDown ?? Array.Empty<double>(), sparkUp ?? Array.Empty<double>()),
                TrayBadgeMode.LivePingMs => RenderPingBadge(pingMs),
                _ => RenderMergedBadge(downBps, upBps)
            };
        }

        private static unsafe void ApplyRoundedMask(uint* pixels)
        {
            const double Radius = 5.0;
            const double InnerMin = Radius;
            const double InnerMax = IconSize - Radius;
            for (int y = 0; y < IconSize; y++)
            {
                int rowOffset = y * IconSize;
                double py = y + 0.5;
                bool yBand = py < InnerMin || py > InnerMax;
                double cy = py < InnerMin ? InnerMin : (py > InnerMax ? InnerMax : py);
                for (int x = 0; x < IconSize; x++)
                {
                    int idx = rowOffset + x;
                    double px = x + 0.5;
                    if (!yBand || (px >= InnerMin && px <= InnerMax))
                    {
                        pixels[idx] |= 0xFF000000u;
                        continue;
                    }

                    double cx = px < InnerMin ? InnerMin : InnerMax;
                    double dist = Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    if (dist >= Radius)
                    {
                        pixels[idx] = 0u;
                    }
                    else if (dist > Radius - 1.0)
                    {
                        double cov = Radius - dist;
                        uint rgb = pixels[idx];
                        byte a = (byte)Math.Round(255.0 * cov);
                        byte r = (byte)Math.Round(((rgb >> 16) & 0xFF) * cov);
                        byte g = (byte)Math.Round(((rgb >> 8) & 0xFF) * cov);
                        byte b = (byte)Math.Round((rgb & 0xFF) * cov);
                        pixels[idx] = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
                    }
                    else
                    {
                        pixels[idx] |= 0xFF000000u;
                    }
                }
            }
        }

        private static unsafe IntPtr RenderDarkDualRowBadge(double downBps, double upBps)
        {
            IntPtr hdc = IntPtr.Zero, hbmColor = IntPtr.Zero, hbmMask = IntPtr.Zero, font = IntPtr.Zero;
            try
            {
                hdc = CreateCompatibleDC(IntPtr.Zero);
                if (hdc == IntPtr.Zero) return IntPtr.Zero;
                var bmi = new BITMAPINFO { biSize = Marshal.SizeOf<BITMAPINFO>(), biWidth = IconSize, biHeight = -IconSize, biPlanes = 1, biBitCount = 32 };
                hbmColor = CreateDIBSection(hdc, ref bmi, 0, out IntPtr pBits, IntPtr.Zero, 0);
                if (hbmColor == IntPtr.Zero || pBits == IntPtr.Zero) return IntPtr.Zero;
                hbmMask = CreateBitmap(IconSize, IconSize, 1, 1, IntPtr.Zero);

                uint* pixels = (uint*)pBits;
                uint topPixel = ToOpaqueBgra(Color.FromRgb(0x16, 0x20, 0x32));
                uint divPixel = ToOpaqueBgra(Color.FromRgb(0x28, 0x35, 0x48));
                uint botPixel = ToOpaqueBgra(Color.FromRgb(0x0F, 0x17, 0x2A));
                int dividerRow = IconHalf - 1;
                for (int y = 0; y < IconSize; y++)
                {
                    uint rowPixel = y < dividerRow ? topPixel : (y == dividerRow ? divPixel : botPixel);
                    int offset = y * IconSize;
                    for (int x = 0; x < IconSize; x++) pixels[offset + x] = rowPixel;
                }

                string downText = FormatCompactRate(downBps);
                string upText = FormatCompactRate(upBps);
                font = CreateFontW(-13, 0, 0, 0, 700, 0, 0, 0, 0, 0, 0, 4, 0, "Segoe UI");
                IntPtr prevBmp = SelectObject(hdc, hbmColor);
                IntPtr prevFont = font != IntPtr.Zero ? SelectObject(hdc, font) : IntPtr.Zero;
                try
                {
                    SetBkMode(hdc, 1);
                    var rTop = new RECT { Left = 0, Top = 0, Right = IconSize, Bottom = dividerRow };
                    var rBot = new RECT { Left = 0, Top = IconHalf, Right = IconSize, Bottom = IconSize };
                    SetTextColor(hdc, 0x00F8BD38u); // #38BDF8 (BGR: F8 BD 38)
                    DrawTextW(hdc, downText, downText.Length, ref rTop, 0x0825);
                    SetTextColor(hdc, 0x00FA8BA7u); // #A78BFA (BGR: FA 8B A7)
                    DrawTextW(hdc, upText, upText.Length, ref rBot, 0x0825);
                    GdiFlush();
                }
                finally
                {
                    if (prevFont != IntPtr.Zero) SelectObject(hdc, prevFont);
                    SelectObject(hdc, prevBmp);
                }
                ApplyRoundedMask(pixels);
                var ii = new ICONINFO { fIcon = true, hbmMask = hbmMask, hbmColor = hbmColor };
                return CreateIconIndirect(ref ii);
            }
            catch { return IntPtr.Zero; }
            finally
            {
                if (font != IntPtr.Zero) DeleteObject(font);
                if (hbmColor != IntPtr.Zero) DeleteObject(hbmColor);
                if (hbmMask != IntPtr.Zero) DeleteObject(hbmMask);
                if (hdc != IntPtr.Zero) DeleteDC(hdc);
            }
        }

        private static unsafe IntPtr RenderActivityBarsBadge(double downBps, double upBps)
        {
            IntPtr hdc = IntPtr.Zero, hbmColor = IntPtr.Zero, hbmMask = IntPtr.Zero;
            try
            {
                hdc = CreateCompatibleDC(IntPtr.Zero);
                if (hdc == IntPtr.Zero) return IntPtr.Zero;
                var bmi = new BITMAPINFO { biSize = Marshal.SizeOf<BITMAPINFO>(), biWidth = IconSize, biHeight = -IconSize, biPlanes = 1, biBitCount = 32 };
                hbmColor = CreateDIBSection(hdc, ref bmi, 0, out IntPtr pBits, IntPtr.Zero, 0);
                if (hbmColor == IntPtr.Zero || pBits == IntPtr.Zero) return IntPtr.Zero;
                hbmMask = CreateBitmap(IconSize, IconSize, 1, 1, IntPtr.Zero);

                uint* pixels = (uint*)pBits;
                uint bg = ToOpaqueBgra(Color.FromRgb(0x0F, 0x17, 0x2A));
                uint track = ToOpaqueBgra(Color.FromRgb(0x1E, 0x29, 0x3B));
                uint dlColor = ToOpaqueBgra(Color.FromRgb(0x38, 0xBD, 0xF8));
                uint ulColor = ToOpaqueBgra(Color.FromRgb(0xA7, 0x8B, 0xFA));
                for (int i = 0; i < IconSize * IconSize; i++) pixels[i] = bg;

                double dlRatio = downBps <= 10 ? 0.08 : Math.Clamp(Math.Log10(1.0 + downBps / 1024.0) / 4.2, 0.12, 1.0);
                double ulRatio = upBps <= 10 ? 0.08 : Math.Clamp(Math.Log10(1.0 + upBps / 1024.0) / 4.2, 0.12, 1.0);
                int maxH = IconSize - 8;
                int dlFillTop = (IconSize - 4) - (int)Math.Round(dlRatio * maxH);
                int ulFillTop = (IconSize - 4) - (int)Math.Round(ulRatio * maxH);

                for (int y = 4; y < IconSize - 4; y++)
                {
                    int row = y * IconSize;
                    for (int x = 5; x <= 13; x++) pixels[row + x] = y >= dlFillTop ? dlColor : track;
                    for (int x = 18; x <= 26; x++) pixels[row + x] = y >= ulFillTop ? ulColor : track;
                }

                ApplyRoundedMask(pixels);
                var ii = new ICONINFO { fIcon = true, hbmMask = hbmMask, hbmColor = hbmColor };
                return CreateIconIndirect(ref ii);
            }
            catch { return IntPtr.Zero; }
            finally
            {
                if (hbmColor != IntPtr.Zero) DeleteObject(hbmColor);
                if (hbmMask != IntPtr.Zero) DeleteObject(hbmMask);
                if (hdc != IntPtr.Zero) DeleteDC(hdc);
            }
        }

        private static unsafe IntPtr RenderMiniSparklineBadge(double[] downHist, double[] upHist)
        {
            IntPtr hdc = IntPtr.Zero, hbmColor = IntPtr.Zero, hbmMask = IntPtr.Zero;
            try
            {
                hdc = CreateCompatibleDC(IntPtr.Zero);
                if (hdc == IntPtr.Zero) return IntPtr.Zero;
                var bmi = new BITMAPINFO { biSize = Marshal.SizeOf<BITMAPINFO>(), biWidth = IconSize, biHeight = -IconSize, biPlanes = 1, biBitCount = 32 };
                hbmColor = CreateDIBSection(hdc, ref bmi, 0, out IntPtr pBits, IntPtr.Zero, 0);
                if (hbmColor == IntPtr.Zero || pBits == IntPtr.Zero) return IntPtr.Zero;
                hbmMask = CreateBitmap(IconSize, IconSize, 1, 1, IntPtr.Zero);

                uint* pixels = (uint*)pBits;
                uint bg = ToOpaqueBgra(Color.FromRgb(0x0F, 0x17, 0x2A));
                uint grid = ToOpaqueBgra(Color.FromRgb(0x1E, 0x29, 0x3B));
                uint dlColor = ToOpaqueBgra(Color.FromRgb(0x38, 0xBD, 0xF8));
                uint ulColor = ToOpaqueBgra(Color.FromRgb(0xA7, 0x8B, 0xFA));
                for (int i = 0; i < IconSize * IconSize; i++) pixels[i] = bg;
                for (int x = 3; x < IconSize - 3; x++) pixels[(IconHalf * IconSize) + x] = grid;

                double maxVal = 32 * 1024;
                for (int i = 0; i < downHist.Length; i++) maxVal = Math.Max(maxVal, downHist[i]);
                for (int i = 0; i < upHist.Length; i++) maxVal = Math.Max(maxVal, upHist[i]);

                int cols = Math.Min(13, Math.Max(downHist.Length, upHist.Length));
                for (int c = 0; c < cols; c++)
                {
                    int x0 = 3 + c * 2;
                    double dVal = c < downHist.Length ? downHist[downHist.Length - cols + c] : 0;
                    double uVal = c < upHist.Length ? upHist[upHist.Length - cols + c] : 0;
                    int dH = Math.Max(1, (int)Math.Round(Math.Clamp(dVal / maxVal, 0, 1) * 12));
                    int uH = Math.Max(1, (int)Math.Round(Math.Clamp(uVal / maxVal, 0, 1) * 10));
                    for (int y = IconSize - 4; y >= IconSize - 4 - dH && y >= 4; y--)
                    {
                        pixels[y * IconSize + x0] = dlColor;
                    }
                    for (int y = IconSize - 4; y >= IconSize - 4 - uH && y >= 4; y--)
                    {
                        pixels[y * IconSize + x0 + 1] = ulColor;
                    }
                }

                ApplyRoundedMask(pixels);
                var ii = new ICONINFO { fIcon = true, hbmMask = hbmMask, hbmColor = hbmColor };
                return CreateIconIndirect(ref ii);
            }
            catch { return IntPtr.Zero; }
            finally
            {
                if (hbmColor != IntPtr.Zero) DeleteObject(hbmColor);
                if (hbmMask != IntPtr.Zero) DeleteObject(hbmMask);
                if (hdc != IntPtr.Zero) DeleteDC(hdc);
            }
        }

        private static uint ToOpaqueBgra(Color c) =>
            0xFF000000u | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;

        internal static string FormatCompactRate(double bytesPerSec)
        {
            double kb = bytesPerSec / 1024.0;
            if (kb < 1) return "0K";
            if (kb < 1000) return $"{(int)Math.Round(kb)}K";
            double mb = kb / 1024.0;
            return mb < 10 ? $"{mb:0.0}M" : $"{(int)Math.Round(mb)}M";
        }

        private static unsafe IntPtr RenderPingBadge(int pingMs)
        {
            IntPtr hdc = IntPtr.Zero, hbmColor = IntPtr.Zero, hbmMask = IntPtr.Zero, font = IntPtr.Zero;
            try
            {
                hdc = CreateCompatibleDC(IntPtr.Zero);
                if (hdc == IntPtr.Zero) return IntPtr.Zero;
                var bmi = new BITMAPINFO { biSize = Marshal.SizeOf<BITMAPINFO>(), biWidth = IconSize, biHeight = -IconSize, biPlanes = 1, biBitCount = 32 };
                hbmColor = CreateDIBSection(hdc, ref bmi, 0, out IntPtr pBits, IntPtr.Zero, 0);
                if (hbmColor == IntPtr.Zero || pBits == IntPtr.Zero) return IntPtr.Zero;
                hbmMask = CreateBitmap(IconSize, IconSize, 1, 1, IntPtr.Zero);

                Color bg = pingMs <= 0 || pingMs >= 150 ? Color.FromRgb(0xEF, 0x44, 0x44)
                    : pingMs >= 75 ? Color.FromRgb(0xF5, 0x9E, 0x0B)
                    : Color.FromRgb(0x22, 0xC5, 0x5E);
                uint pixel = ToOpaqueBgra(bg);
                uint* pixels = (uint*)pBits;
                for (int i = 0; i < IconSize * IconSize; i++) pixels[i] = pixel;

                string txt = pingMs > 0 ? Math.Min(999, pingMs).ToString() : "--";
                font = CreateFontW(-15, 0, 0, 0, 700, 0, 0, 0, 0, 0, 0, 4, 0, "Segoe UI");
                IntPtr prevBmp = SelectObject(hdc, hbmColor);
                IntPtr prevFont = font != IntPtr.Zero ? SelectObject(hdc, font) : IntPtr.Zero;
                try
                {
                    SetBkMode(hdc, 1);
                    SetTextColor(hdc, (uint)(BadgeInk.R | (BadgeInk.G << 8) | (BadgeInk.B << 16)));
                    var rect = new RECT { Left = 0, Top = 0, Right = IconSize, Bottom = IconSize };
                    DrawTextW(hdc, txt, txt.Length, ref rect, 0x0825);
                    GdiFlush();
                }
                finally
                {
                    if (prevFont != IntPtr.Zero) SelectObject(hdc, prevFont);
                    SelectObject(hdc, prevBmp);
                }

                var ii = new ICONINFO { fIcon = true, hbmMask = hbmMask, hbmColor = hbmColor };
                return CreateIconIndirect(ref ii);
            }
            catch { return IntPtr.Zero; }
            finally
            {
                if (font != IntPtr.Zero) DeleteObject(font);
                if (hbmColor != IntPtr.Zero) DeleteObject(hbmColor);
                if (hbmMask != IntPtr.Zero) DeleteObject(hbmMask);
                if (hdc != IntPtr.Zero) DeleteDC(hdc);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if ((uint)msg == _taskbarCreatedMsg && _taskbarCreatedMsg != 0)
            {
                AddIcon("CryoNet", _dynamicIcon != IntPtr.Zero ? _dynamicIcon : _fallbackIcon);
                handled = true;
                return IntPtr.Zero;
            }

            if (msg == WM_TRAYICON)
            {
                int mouseMsg = lParam.ToInt32() & 0xFFFF;
                if (mouseMsg == WM_LBUTTONUP)
                {
                    var clickAction = SettingsService.Instance.Current.TrayLeftClickAction;
                    if (clickAction == TrayLeftClickAction.OpenMainWindow)
                    {
                        OpenRequested?.Invoke();
                    }
                    else if (clickAction == TrayLeftClickAction.ToggleMiniDock)
                    {
                        ToggleMiniDockRequested?.Invoke();
                    }
                    else
                    {
                        (FlyoutRequested ?? OpenRequested)?.Invoke();
                    }
                    handled = true;
                }
                else if (mouseMsg == WM_RBUTTONUP)
                {
                    ShowContextMenu();
                    handled = true;
                }
            }

            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private void ShowContextMenu()
        {
            MemoryTrimService.PauseForInteraction(TimeSpan.FromSeconds(2));
            var s = SettingsService.Instance.Current;

            if (_menuHostWindow == null)
            {
                _menuHostWindow = new Window
                {
                    Width = 1,
                    Height = 1,
                    Left = -10000,
                    Top = -10000,
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false,
                    ShowActivated = true,
                    AllowsTransparency = true,
                    Background = Brushes.Transparent,
                    Topmost = true
                };
            }

            if (GetCursorPos(out var pt))
            {
                var dpi = VisualTreeHelper.GetDpi(_menuHostWindow);
                _menuHostWindow.Left = pt.X / dpi.DpiScaleX;
                _menuHostWindow.Top = pt.Y / dpi.DpiScaleY;
            }
            if (!_menuHostWindow.IsVisible) _menuHostWindow.Show();
            IntPtr hostHwnd = new WindowInteropHelper(_menuHostWindow).Handle;
            if (hostHwnd != IntPtr.Zero) SetForegroundWindow(hostHwnd);

            var menu = new ContextMenu();
            if (Application.Current?.Resources != null)
            {
                menu.Resources.MergedDictionaries.Add(Application.Current.Resources);
            }

            int ping = App.CurrentApp?.LatestSnapshot.PingMs ?? 0;
            var ov = TcpTuningAndAdapterService.GetAdapterOverview(s.SelectedAdapterId);
            var mHeader = new MenuItem
            {
                Header = $"CryoNet · ↓{NetworkMonitorService.FormatSpeed(_lastDownBps, s.RateUnitMode)} ↑{NetworkMonitorService.FormatSpeed(_lastUpBps, s.RateUnitMode)} · {ping}ms",
                IsEnabled = false
            };
            var mCopyIp = new MenuItem { Header = $"IP: {ov.Ipv4Address} (Copy)" };
            mCopyIp.Click += (_, _) =>
            {
                try { if (!string.IsNullOrEmpty(ov.Ipv4Address) && ov.Ipv4Address != "-") Clipboard.SetText(ov.Ipv4Address); } catch { }
            };

            var mOpen = new MenuItem { Header = LocalizationService.Get("Tray_Open"), FontWeight = FontWeights.SemiBold };
            mOpen.Click += (_, _) => OpenRequested?.Invoke();

            var mFlyout = new MenuItem { Header = "Open Quick-Flyout" };
            mFlyout.Click += (_, _) => FlyoutRequested?.Invoke();

            var mTrayStyle = new MenuItem { Header = "Tray Icon Style" };
            var styleOptions = new (TrayBadgeMode Mode, string Label)[]
            {
                (TrayBadgeMode.SpeedDualRow, "Dual-Row Rate (Default)"),
                (TrayBadgeMode.SpeedDualRowDark, "Nordic Dark Dual-Row"),
                (TrayBadgeMode.ActivityBars, "Live Activity Bars"),
                (TrayBadgeMode.MiniSparkline, "Live Mini-Sparkline"),
                (TrayBadgeMode.LivePingMs, "Live Latency (ms)"),
                (TrayBadgeMode.ClassicIcon, "Classic CryoNet Icon")
            };
            foreach (var opt in styleOptions)
            {
                var stItem = new MenuItem { Header = opt.Label, IsCheckable = true, IsChecked = s.TrayBadgeMode == opt.Mode };
                TrayBadgeMode chosen = opt.Mode;
                stItem.Click += (_, _) => TrayBadgeModeRequested?.Invoke(chosen);
                mTrayStyle.Items.Add(stItem);
            }

            var mGame = new MenuItem { Header = "Game Analyzer (5m)" };
            mGame.Click += (_, _) => OpenGameAnalyzerRequested?.Invoke();

            var mShaping = new MenuItem { Header = "Traffic Shaping" };
            var mProfiles = new MenuItem { Header = "Shaping Profile" };
            foreach (var desc in ShapingProfileService.Profiles)
            {
                var pItem = new MenuItem { Header = desc.Title, IsCheckable = true, IsChecked = s.ActiveShapingProfile == desc.Profile };
                ShapingProfile chosen = desc.Profile;
                pItem.Click += (_, _) => ShapingProfileRequested?.Invoke(chosen);
                mProfiles.Items.Add(pItem);
            }
            var mBlocker = new MenuItem { Header = "Blocker On", IsCheckable = true, IsChecked = s.GlobalBlockerEnabled };
            mBlocker.Click += (_, _) => ToggleBlockerRequested?.Invoke();
            var mLimiter = new MenuItem { Header = "Limiter On", IsCheckable = true, IsChecked = s.GlobalLimiterEnabled };
            mLimiter.Click += (_, _) => ToggleLimiterRequested?.Invoke();
            var mFavorPing = new MenuItem { Header = "Favor Ping (Low-Latency)", IsCheckable = true, IsChecked = s.FavorPingMode };
            mFavorPing.Click += (_, _) => ToggleFavorPingRequested?.Invoke();
            var mFgBoost = new MenuItem { Header = "Foreground Window Boost", IsCheckable = true, IsChecked = s.ForegroundBoostEnabled };
            mFgBoost.Click += (_, _) => ToggleFgBoostRequested?.Invoke();
            mShaping.Items.Add(mProfiles);
            mShaping.Items.Add(new Separator());
            mShaping.Items.Add(mBlocker);
            mShaping.Items.Add(mLimiter);
            mShaping.Items.Add(new Separator());
            mShaping.Items.Add(mFavorPing);
            mShaping.Items.Add(mFgBoost);

            var mHud = new MenuItem { Header = "HUD Overlay" };
            var mHudShow = new MenuItem { Header = LocalizationService.Get("Tray_ToggleOverlay"), IsCheckable = true, IsChecked = s.OverlayEnabled };
            mHudShow.Click += (_, _) => ToggleOverlayRequested?.Invoke();
            var mHudClick = new MenuItem { Header = "Click-Through Lock", IsCheckable = true, IsChecked = s.OverlayClickThrough };
            mHudClick.Click += (_, _) => ToggleClickThroughRequested?.Invoke();
            var mHudSkin = new MenuItem { Header = "HUD Skin" };
            foreach (HudSkin sk in Enum.GetValues<HudSkin>())
            {
                var skItem = new MenuItem { Header = sk.ToString(), IsCheckable = true, IsChecked = s.HudSkin == sk };
                HudSkin chosen = sk;
                skItem.Click += (_, _) => HudSkinRequested?.Invoke(chosen);
                mHudSkin.Items.Add(skItem);
            }
            mHud.Items.Add(mHudShow);
            mHud.Items.Add(mHudClick);
            mHud.Items.Add(mHudSkin);

            var hs = HotspotService.LatestStatusSnapshot;
            string hsHeader;
            if (hs.IsRunning)
            {
                var hsTraffic = HotspotForwardShaper.Instance.GetTotalTrafficSummary();
                string rateText = (hsTraffic.TotalDlBps > 0 || hsTraffic.TotalUlBps > 0)
                    ? $" · ↓ {FormatCompactRate(hsTraffic.TotalDlBps)} ↑ {FormatCompactRate(hsTraffic.TotalUlBps)}"
                    : "";
                hsHeader = $"Stop Hotspot ({hs.ClientCount}/{hs.MaxClientCount}{rateText})";
            }
            else
            {
                hsHeader = "Start Hotspot";
            }
            var mHotspot = new MenuItem { Header = hsHeader };
            mHotspot.Click += (_, _) => ToggleHotspotRequested?.Invoke();

            var mDock = new MenuItem { Header = "Mini-Dock Edge Bar", IsCheckable = true, IsChecked = s.MiniDockEnabled };
            mDock.Click += (_, _) => ToggleMiniDockRequested?.Invoke();

            var mKill = new MenuItem { Header = "Emergency Internet Freeze", IsCheckable = true, IsChecked = s.KillSwitchActive };
            mKill.Click += (_, _) => ToggleKillSwitchRequested?.Invoke();

            var mFlush = new MenuItem { Header = LocalizationService.Get("Tray_FlushDns") };
            mFlush.Click += (_, _) => FlushDnsRequested?.Invoke();

            var mUpdates = new MenuItem { Header = LocalizationService.Get("Tray_CheckUpdates") };
            mUpdates.Click += (_, _) => CheckUpdatesRequested?.Invoke();

            var mExit = new MenuItem { Header = LocalizationService.Get("Tray_Exit") };
            mExit.Click += (_, _) => ExitRequested?.Invoke();

            menu.Items.Add(mHeader);
            menu.Items.Add(mCopyIp);
            menu.Items.Add(new Separator());
            menu.Items.Add(mOpen);
            menu.Items.Add(mFlyout);
            menu.Items.Add(mTrayStyle);
            menu.Items.Add(mGame);
            menu.Items.Add(mShaping);
            menu.Items.Add(mHud);
            menu.Items.Add(mDock);
            menu.Items.Add(mHotspot);
            menu.Items.Add(mKill);
            menu.Items.Add(new Separator());
            menu.Items.Add(mFlush);
            menu.Items.Add(mUpdates);
            menu.Items.Add(new Separator());
            menu.Items.Add(mExit);

            menu.Closed += (_, _) => { try { _menuHostWindow?.Hide(); } catch { } };
            _contextMenu = menu;
            menu.PlacementTarget = _menuHostWindow;
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        public void Dispose()
        {
            if (_added)
            {
                var data = BuildData(0, IntPtr.Zero, "");
                Shell_NotifyIconW(NIM_DELETE, ref data);
                _added = false;
            }

            try { _menuHostWindow?.Close(); } catch { }
            if (_dynamicIcon != IntPtr.Zero) DestroyIcon(_dynamicIcon);
            if (_fallbackIcon != IntPtr.Zero) DestroyIcon(_fallbackIcon);
            _source.RemoveHook(WndProc);
            _source.Dispose();
        }
    }
}
