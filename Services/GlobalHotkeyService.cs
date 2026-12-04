using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace CryoNet.Services
{
    public sealed class GlobalHotkeyService : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HotkeyIdOverlay = 0x434E; // 'CN'
        private const int HotkeyIdKillSwitch = 0x434B; // 'CK'
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;

        public static GlobalHotkeyService Instance { get; } = new();

        private HwndSource? _source;
        private bool _registered;
        private bool _killRegistered;

        public event Action? OverlayToggleTriggered;
        public event Action? KillSwitchTriggered;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public bool RegisterKillSwitchHotkey()
        {
            EnsureSource();
            if (_source == null) return false;
            if (_killRegistered)
            {
                UnregisterHotKey(_source.Handle, HotkeyIdKillSwitch);
                _killRegistered = false;
            }
            _killRegistered = RegisterHotKey(_source.Handle, HotkeyIdKillSwitch, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 0x4B); // 'K'
            return _killRegistered;
        }

        public bool RegisterOverlayHotkey(string modifiers, string keyName)
        {
            EnsureSource();
            if (_source == null) return false;

            if (_registered)
            {
                UnregisterHotKey(_source.Handle, HotkeyIdOverlay);
                _registered = false;
            }

            uint mods = MOD_NOREPEAT;
            if (modifiers.Contains("Ctrl", StringComparison.OrdinalIgnoreCase)) mods |= MOD_CONTROL;
            if (modifiers.Contains("Alt", StringComparison.OrdinalIgnoreCase)) mods |= MOD_ALT;
            if (modifiers.Contains("Shift", StringComparison.OrdinalIgnoreCase)) mods |= MOD_SHIFT;

            uint vk = keyName.Trim().ToUpperInvariant() switch
            {
                "N" => 0x4E,
                "O" => 0x4F,
                "P" => 0x50,
                _ => 0x4E
            };

            _registered = RegisterHotKey(_source.Handle, HotkeyIdOverlay, mods, vk);
            return _registered;
        }

        private void EnsureSource()
        {
            if (_source != null) return;
            _source = new HwndSource(new HwndSourceParameters("CryoNetHotkeySink")
            {
                Width = 0,
                Height = 0,
                WindowStyle = 0,
                ParentWindow = new IntPtr(-3) // HWND_MESSAGE: zero taskbar/ghost window
            });
            _source.AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HotkeyIdOverlay)
                {
                    OverlayToggleTriggered?.Invoke();
                    handled = true;
                }
                else if (id == HotkeyIdKillSwitch)
                {
                    KillSwitchTriggered?.Invoke();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_source != null)
            {
                if (_registered)
                {
                    UnregisterHotKey(_source.Handle, HotkeyIdOverlay);
                    _registered = false;
                }
                if (_killRegistered)
                {
                    UnregisterHotKey(_source.Handle, HotkeyIdKillSwitch);
                    _killRegistered = false;
                }
                _source.RemoveHook(WndProc);
                _source.Dispose();
                _source = null;
            }
        }
    }
}
