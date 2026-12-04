using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CryoNet.Services
{
    public static class AppIconCacheService
    {
        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_SMALLICON = 0x000000001;

        private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFOW
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfoW(string pszPath, uint dwFileAttributes, ref SHFILEINFOW psfi, uint cbSizeFileInfo, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static ImageSource? GetSmallIcon(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return null;
            return Cache.GetOrAdd(exePath, ExtractSmallIcon);
        }

        public static void Clear() => Cache.Clear();

        public static void PruneIfOversized(int maxEntries = 128)
        {
            if (Cache.Count <= maxEntries) return;
            int toRemove = Cache.Count - maxEntries;
            foreach (var key in Cache.Keys)
            {
                if (toRemove-- <= 0) break;
                Cache.TryRemove(key, out _);
            }
        }

        private static ImageSource? ExtractSmallIcon(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var info = new SHFILEINFOW();
                IntPtr res = SHGetFileInfoW(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFOW>(), SHGFI_ICON | SHGFI_SMALLICON);
                if (res == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;

                try
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(16, 16));
                    src.Freeze();
                    return src;
                }
                finally
                {
                    DestroyIcon(info.hIcon);
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
