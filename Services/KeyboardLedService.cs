using System;
using System.Runtime.InteropServices;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class KeyboardLedService : IDisposable
    {
        private const byte VK_SCROLL = 0x91;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        private int _tick;

        public void Update(KeyboardLedMode mode, int pingMs, double totalBps, int activeConnections, int varianceMs = 0)
        {
            if (mode == KeyboardLedMode.Off)
            {
                EnsureScrollLock(false);
                return;
            }

            _tick++;
            int metric = varianceMs > 0 ? varianceMs : Math.Max(0, pingMs - 30);
            bool desired = mode switch
            {
                // cFosSpeed variance brackets: 0-15ms Off, 16-127ms Slow, 128-511ms Fast, 512+ Solid
                KeyboardLedMode.Ping => metric >= 512 ? true
                    : metric >= 128 ? (_tick % 2 == 0)
                    : metric >= 16 ? (_tick % 4 == 0)
                    : false,
                KeyboardLedMode.Speed => totalBps > 5_000_000 || (totalBps > 500_000 && _tick % 2 == 0),
                KeyboardLedMode.Connections => activeConnections > 0 && (_tick % 3 == 0),
                _ => false
            };

            EnsureScrollLock(desired);
        }

        private static void EnsureScrollLock(bool targetState)
        {
            try
            {
                bool current = (GetKeyState(VK_SCROLL) & 1) != 0;
                if (current == targetState) return;
                keybd_event(VK_SCROLL, 0x45, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
                keybd_event(VK_SCROLL, 0x45, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
            }
            catch { }
        }

        public void Dispose() => EnsureScrollLock(false);
    }
}
