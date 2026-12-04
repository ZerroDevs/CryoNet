using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    /// <summary>
    /// Optional WinDivert packet-level RX shaper and ACK prioritizer.
    /// Runs safely offline unless WinDivert.dll + WinDivert64.sys are present and armed in Settings.
    /// </summary>
    public sealed class WinDivertShaperService : IDisposable
    {
        private const int LayerNetwork = 0;
        internal const int LayerNetworkForward = 1;
        private const uint FlagDefault = 0;
        private const string WinDivertUrl = "https://github.com/basil00/WinDivert/releases/download/v2.2.2/WinDivert-2.2.2-A.zip";
        private const string ExpectedZipSha256 = "63cb41763bb4b20f600b6de04e991a9c2be73279e317d4d82f237b150c5f3f15";

        private readonly ConcurrentDictionary<int, int> _localPortLimitKbps = new();
        private readonly ConcurrentDictionary<int, TokenBucket> _buckets = new();
        private CancellationTokenSource? _cts;
        private Task? _loopTask;
        private IntPtr _handle = IntPtr.Zero;
        private long _fastLaneTotal;
        private long _shapedTotal;
        private long _droppedTotal;
        private long _lastFastSnapshot;
        private long _lastShapedSnapshot;
        private DateTime _lastSnapshotUtc = DateTime.UtcNow;

        public bool IsRunning => _handle != IntPtr.Zero && _loopTask is { IsCompleted: false };
        public static string DriverDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CryoNet",
            "WinDivert");

        public static bool IsDriverAvailable =>
            (File.Exists(Path.Combine(AppContext.BaseDirectory, "WinDivert.dll")) &&
             File.Exists(Path.Combine(AppContext.BaseDirectory, "WinDivert64.sys"))) ||
            (File.Exists(Path.Combine(DriverDirectory, "WinDivert.dll")) &&
             File.Exists(Path.Combine(DriverDirectory, "WinDivert64.sys")));

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDIVERT_ADDRESS
        {
            public long Timestamp;
            public uint LayerEventFlags;
            public uint Reserved2;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
            public byte[] Data;
        }

        [DllImport("WinDivert.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "WinDivertOpen", SetLastError = true)]
        internal static extern IntPtr WinDivertOpen([MarshalAs(UnmanagedType.LPStr)] string filter, int layer, short priority, ulong flags);

        [DllImport("WinDivert.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "WinDivertRecv", SetLastError = true)]
        private static extern bool WinDivertRecv(IntPtr handle, byte[] pPacket, uint packetLen, out uint readLen, ref WINDIVERT_ADDRESS pAddr);

        [DllImport("WinDivert.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "WinDivertSend", SetLastError = true)]
        private static extern bool WinDivertSend(IntPtr handle, byte[] pPacket, uint packetLen, out uint writeLen, ref WINDIVERT_ADDRESS pAddr);

        [DllImport("WinDivert.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "WinDivertClose", SetLastError = true)]
        internal static extern bool WinDivertClose(IntPtr handle);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern bool SetDllDirectoryW(string lpPathName);

        [StructLayout(LayoutKind.Sequential)]
        internal struct WinDivertAddr
        {
            public long Timestamp;
            public uint LayerEventFlags;
            public uint Reserved2;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
            public byte[] Data;
        }

        [DllImport("WinDivert.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "WinDivertRecv", SetLastError = true)]
        internal static extern bool WinDivertRecvAddr(IntPtr handle, byte[] pPacket, uint packetLen, out uint readLen, ref WinDivertAddr pAddr);

        [DllImport("WinDivert.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "WinDivertSend", SetLastError = true)]
        internal static extern bool WinDivertSendAddr(IntPtr handle, byte[] pPacket, uint packetLen, out uint writeLen, ref WinDivertAddr pAddr);

        public void UpdatePortLimits(IReadOnlyDictionary<int, int> portToKbps)
        {
            _localPortLimitKbps.Clear();
            if (portToKbps == null) return;
            foreach (var kv in portToKbps)
            {
                if (kv.Key > 0 && kv.Value > 0) _localPortLimitKbps[kv.Key] = kv.Value;
            }
        }

        public static Dictionary<int, int> BuildAppPortLimits(NetSettings settings, IReadOnlyList<AppNetworkEntry> apps)
        {
            var map = new Dictionary<int, int>();
            if (apps == null || apps.Count == 0) return map;

            foreach (var app in apps)
            {
                if (string.IsNullOrWhiteSpace(app.ExePath) || app.Connections == null || app.Connections.Count == 0) continue;
                settings.AppRules.TryGetValue(app.ExePath, out var rule);
                int capKbps = rule?.ThrottleKbps ?? 0;
                bool isLowRule = rule != null && (rule.Priority == NetPriorityLevel.Low || rule.Priority == NetPriorityLevel.Lowest);
                bool isLowTier = settings.FavorPingMode && CfosPlusEngineService.ClassifySocketTier(app.AppName, "TCP", 443) == PacketQueueTier.Low;

                if (capKbps <= 0 && (isLowRule || isLowTier)) capKbps = 500;
                if (capKbps <= 0) continue;

                foreach (var c in app.Connections)
                {
                    if (c.LocalPort > 0) map[c.LocalPort] = capKbps;
                }
            }
            return map;
        }

        public bool Start()
        {
            if (IsRunning) return true;
            if (!IsDriverAvailable || !FirewallAndQosService.IsElevated()) return false;

            try
            {
                if (File.Exists(Path.Combine(DriverDirectory, "WinDivert.dll")))
                    SetDllDirectoryW(DriverDirectory);

                _handle = WinDivertOpen("inbound and (tcp or udp) and tcp.PayloadLength > 0", LayerNetwork, 0, FlagDefault);
                if (_handle == IntPtr.Zero || _handle == new IntPtr(-1))
                {
                    _handle = IntPtr.Zero;
                    return false;
                }

                _cts = new CancellationTokenSource();
                _loopTask = Task.Run(() => PacketLoop(_cts.Token), _cts.Token);
                return true;
            }
            catch
            {
                Stop();
                return false;
            }
        }

        private void PacketLoop(CancellationToken ct)
        {
            byte[] buf = new byte[65536];
            var addr = new WINDIVERT_ADDRESS { Data = new byte[64] };
            while (!ct.IsCancellationRequested && _handle != IntPtr.Zero)
            {
                try
                {
                    if (!WinDivertRecv(_handle, buf, (uint)buf.Length, out uint len, ref addr)) break;
                    ClassifyPacket(buf, (int)len, out int dstPort, out bool isFastLane);
                    if (isFastLane)
                    {
                        Interlocked.Increment(ref _fastLaneTotal);
                    }
                    else if (dstPort > 0 && _localPortLimitKbps.TryGetValue(dstPort, out int kbps) && kbps > 0)
                    {
                        Interlocked.Increment(ref _shapedTotal);
                        var bucket = _buckets.GetOrAdd(dstPort, _ => new TokenBucket());
                        if (!bucket.ConsumeOrDrop((int)len, kbps * 1024L))
                        {
                            Interlocked.Increment(ref _droppedTotal);
                            // Drop excess RX packet so TCP shrinks receive window cleanly
                            continue;
                        }
                    }
                    WinDivertSend(_handle, buf, len, out _, ref addr);
                }
                catch { break; }
            }
        }

        public (int FastLanePerSec, int ShapedPerSec, long DroppedTotal) GetTelemetrySnapshot()
        {
            var now = DateTime.UtcNow;
            double secs = Math.Max(0.25, (now - _lastSnapshotUtc).TotalSeconds);
            long fNow = Interlocked.Read(ref _fastLaneTotal);
            long sNow = Interlocked.Read(ref _shapedTotal);
            int fRate = (int)Math.Round(Math.Max(0, fNow - _lastFastSnapshot) / secs);
            int sRate = (int)Math.Round(Math.Max(0, sNow - _lastShapedSnapshot) / secs);
            _lastFastSnapshot = fNow;
            _lastShapedSnapshot = sNow;
            _lastSnapshotUtc = now;
            return (fRate, sRate, Interlocked.Read(ref _droppedTotal));
        }

        internal static void ClassifyPacket(byte[] packet, int length, out int dstPort, out bool isFastLane)
        {
            dstPort = 0;
            isFastLane = false;
            if (packet == null || length < 20) return;

            int version = (packet[0] >> 4) & 0xF;
            int ipHeaderLen = version == 4 ? (packet[0] & 0xF) * 4 : (version == 6 ? 40 : 0);
            if (ipHeaderLen <= 0 || length < ipHeaderLen) return;
            byte proto = version == 4 ? packet[9] : packet[6];

            // ICMP / ICMPv6 always fast-laned
            if (proto == 1 || proto == 58)
            {
                isFastLane = true;
                return;
            }

            if (length < ipHeaderLen + 4) return;
            int srcPort = (packet[ipHeaderLen] << 8) | packet[ipHeaderLen + 1];
            dstPort = (packet[ipHeaderLen + 2] << 8) | packet[ipHeaderLen + 3];

            // DNS (53) & NTP (123) UDP fast-laned
            if (proto == 17 && (dstPort == 53 || srcPort == 53 || dstPort == 123 || srcPort == 123))
            {
                isFastLane = true;
                return;
            }

            // Pure TCP ACKs (<= 64B, no PSH/payload) & SYN/SYN-ACK fast-laned
            if (proto == 6 && length >= ipHeaderLen + 14)
            {
                byte flags = packet[ipHeaderLen + 13];
                bool isSyn = (flags & 0x02) != 0;
                bool isAckOnly = (flags & 0x10) != 0 && (flags & 0x08) == 0 && length <= 64;
                if (isSyn || isAckOnly)
                {
                    isFastLane = true;
                }
            }
        }

        internal static int ExtractDestPort(byte[] packet, int length)
        {
            if (packet == null || length < 24) return 0;
            int version = (packet[0] >> 4) & 0xF;
            int ipHeaderLen = version == 4 ? (packet[0] & 0xF) * 4 : (version == 6 ? 40 : 0);
            if (ipHeaderLen <= 0 || length < ipHeaderLen + 4) return 0;
            byte proto = version == 4 ? packet[9] : packet[6];
            if (proto != 6 && proto != 17) return 0;
            return (packet[ipHeaderLen + 2] << 8) | packet[ipHeaderLen + 3];
        }

        public static async Task<(bool Ok, string Detail)> DownloadAndInstallDriverAsync()
        {
            try
            {
                Directory.CreateDirectory(DriverDirectory);
                string zipPath = Path.Combine(DriverDirectory, "windivert.zip");
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                byte[] zipBytes = await http.GetByteArrayAsync(WinDivertUrl).ConfigureAwait(false);
                string sha = Convert.ToHexString(SHA256.HashData(zipBytes)).ToLowerInvariant();
                if (!string.Equals(sha, ExpectedZipSha256, StringComparison.OrdinalIgnoreCase))
                    return (false, "WinDivert ZIP SHA-256 verification failed");

                await File.WriteAllBytesAsync(zipPath, zipBytes).ConfigureAwait(false);
                using (var arch = ZipFile.OpenRead(zipPath))
                {
                    foreach (var entry in arch.Entries)
                    {
                        if (entry.FullName.Contains("/x64/", StringComparison.OrdinalIgnoreCase) &&
                            (entry.Name.Equals("WinDivert.dll", StringComparison.OrdinalIgnoreCase) ||
                             entry.Name.Equals("WinDivert64.sys", StringComparison.OrdinalIgnoreCase)))
                        {
                            entry.ExtractToFile(Path.Combine(DriverDirectory, entry.Name), overwrite: true);
                        }
                    }
                }
                try { File.Delete(zipPath); } catch { }
                return IsDriverAvailable
                    ? (true, "WinDivert 2.2 driver installed cleanly")
                    : (false, "WinDivert files missing after extract");
            }
            catch (Exception ex)
            {
                return (false, $"WinDivert download error: {ex.Message}");
            }
        }

        public void Stop()
        {
            _cts?.Cancel();
            if (_handle != IntPtr.Zero)
            {
                try { WinDivertClose(_handle); } catch { }
                _handle = IntPtr.Zero;
            }
            _cts?.Dispose();
            _cts = null;
        }

        public void Dispose() => Stop();

        internal sealed class TokenBucket
        {
            private double _tokens;
            private long _lastTicks = Stopwatch.GetTimestamp();

            public bool ConsumeOrDrop(int bytes, long bytesPerSec)
            {
                lock (this)
                {
                    long now = Stopwatch.GetTimestamp();
                    double dt = (now - _lastTicks) / (double)Stopwatch.Frequency;
                    _lastTicks = now;
                    double maxBurst = Math.Max(bytes * 2, bytesPerSec * 0.25);
                    _tokens = Math.Min(maxBurst, _tokens + dt * bytesPerSec);
                    if (_tokens >= bytes)
                    {
                        _tokens -= bytes;
                        return true;
                    }
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// Per-device WinDivert LayerNetworkForward shaper for Windows Mobile Hotspot (ICS) clients.
    /// Throttles forwarded IPv4 download and upload traffic per client IP.
    /// </summary>
    public sealed class HotspotForwardShaper : IDisposable
    {
        public static HotspotForwardShaper Instance { get; } = new();

        private sealed class DeviceTrafficCounter
        {
            public long DlBytes;
            public long UlBytes;
            public long LastDlBytes;
            public long LastUlBytes;
        }

        private readonly ConcurrentDictionary<uint, (int DlKbps, int UlKbps, bool Blocked)> _ipLimits = new();
        private readonly ConcurrentDictionary<uint, DeviceTrafficCounter> _counters = new();
        private readonly ConcurrentDictionary<(uint Ip, bool IsDl), WinDivertShaperService.TokenBucket> _buckets = new();
        private readonly WinDivertShaperService.TokenBucket _globalDlBucket = new();
        private readonly WinDivertShaperService.TokenBucket _globalUlBucket = new();
        private int _globalCapKbps;
        private CancellationTokenSource? _cts;
        private Task? _loopTaskFwd;
        private Task? _loopTaskNet;
        private IntPtr _handleFwd = IntPtr.Zero;
        private IntPtr _handleNet = IntPtr.Zero;
        private string _activeFilter = "";
        private DateTime _lastTrafficSnapshotUtc = DateTime.UtcNow;
        public int LastWin32Error { get; private set; }
        public bool HasActiveLimits => !_ipLimits.IsEmpty || _globalCapKbps > 0;

        public bool IsRunning =>
            (_handleFwd != IntPtr.Zero && _loopTaskFwd is { IsCompleted: false }) ||
            (_handleNet != IntPtr.Zero && _loopTaskNet is { IsCompleted: false });

        internal static uint IpToUInt(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        internal static string UIntToIp(uint val) =>
            $"{(val >> 24) & 0xFF}.{(val >> 16) & 0xFF}.{(val >> 8) & 0xFF}.{val & 0xFF}";

        public bool ApplyClientLimits(
            IReadOnlyDictionary<string, HotspotClientRule>? rules,
            IEnumerable<string>? monitorIps = null,
            int globalCapKbps = 0)
        {
            _globalCapKbps = Math.Max(0, globalCapKbps);
            _ipLimits.Clear();
            var ipSet = new HashSet<string>(StringComparer.Ordinal);
            if (rules != null)
            {
                foreach (var kv in rules)
                {
                    var r = kv.Value;
                    if (r == null) continue;
                    bool blocked = !r.InternetAllowed;
                    if (!blocked && r.DownloadLimitKbps <= 0 && r.UploadLimitKbps <= 0) continue;
                    if (IPAddress.TryParse(r.IpAddress, out var ip) &&
                        ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        uint key = IpToUInt(ip);
                        _ipLimits[key] = (r.DownloadLimitKbps, r.UploadLimitKbps, blocked);
                        _counters.GetOrAdd(key, _ => new DeviceTrafficCounter());
                        ipSet.Add(ip.ToString());
                    }
                }
            }

            if (monitorIps != null)
            {
                foreach (string rawIp in monitorIps)
                {
                    if (IPAddress.TryParse(rawIp, out var ip) &&
                        ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        uint key = IpToUInt(ip);
                        _counters.GetOrAdd(key, _ => new DeviceTrafficCounter());
                        ipSet.Add(ip.ToString());
                    }
                }
            }

            if (ipSet.Count == 0)
            {
                Stop();
                return true;
            }

            var ipClauses = ipSet
                .OrderBy(x => x, StringComparer.Ordinal)
                .Select(ipStr => $"ip.DstAddr == {ipStr} or ip.SrcAddr == {ipStr}");
            string filter = $"ip and ({string.Join(" or ", ipClauses)})";
            return EnsureStarted(filter);
        }

        public Dictionary<string, (long DlBps, long UlBps, long SessionTotalBytes)> GetDeviceTrafficSnapshot()
        {
            var result = new Dictionary<string, (long, long, long)>(StringComparer.OrdinalIgnoreCase);
            var now = DateTime.UtcNow;
            double secs = Math.Max(0.25, (now - _lastTrafficSnapshotUtc).TotalSeconds);
            _lastTrafficSnapshotUtc = now;

            foreach (var kv in _counters)
            {
                var c = kv.Value;
                long dl = Interlocked.Read(ref c.DlBytes);
                long ul = Interlocked.Read(ref c.UlBytes);
                long dlDelta = Math.Max(0, dl - c.LastDlBytes);
                long ulDelta = Math.Max(0, ul - c.LastUlBytes);
                c.LastDlBytes = dl;
                c.LastUlBytes = ul;
                long dlBps = (long)Math.Round(dlDelta / secs);
                long ulBps = (long)Math.Round(ulDelta / secs);
                result[UIntToIp(kv.Key)] = (dlBps, ulBps, dl + ul);
            }
            return result;
        }

        public (long TotalDlBps, long TotalUlBps, long TotalSessionBytes) GetTotalTrafficSummary()
        {
            var snap = GetDeviceTrafficSnapshot();
            long dl = 0, ul = 0, total = 0;
            foreach (var v in snap.Values)
            {
                dl += v.DlBps;
                ul += v.UlBps;
                total += v.SessionTotalBytes;
            }
            return (dl, ul, total);
        }

        public void ResetTrafficCounters()
        {
            foreach (var c in _counters.Values)
            {
                Interlocked.Exchange(ref c.DlBytes, 0);
                Interlocked.Exchange(ref c.UlBytes, 0);
                c.LastDlBytes = 0;
                c.LastUlBytes = 0;
            }
            _lastTrafficSnapshotUtc = DateTime.UtcNow;
        }

        private bool EnsureStarted(string filter)
        {
            if (IsRunning && string.Equals(_activeFilter, filter, StringComparison.Ordinal)) return true;
            if (IsRunning) Stop(keepCounters: true);
            if (!WinDivertShaperService.IsDriverAvailable || !FirewallAndQosService.IsElevated()) return false;
            try
            {
                if (File.Exists(Path.Combine(WinDivertShaperService.DriverDirectory, "WinDivert.dll")))
                    WinDivertShaperService.SetDllDirectoryW(WinDivertShaperService.DriverDirectory);

                LastWin32Error = 0;
                _cts = new CancellationTokenSource();

                IntPtr hFwd = WinDivertShaperService.WinDivertOpen(filter, WinDivertShaperService.LayerNetworkForward, 100, 0);
                if (hFwd != IntPtr.Zero && hFwd != new IntPtr(-1))
                {
                    _handleFwd = hFwd;
                }
                else
                {
                    LastWin32Error = Marshal.GetLastWin32Error();
                }

                IntPtr hNet = WinDivertShaperService.WinDivertOpen(filter, 0, 101, 0);
                if (hNet != IntPtr.Zero && hNet != new IntPtr(-1))
                {
                    _handleNet = hNet;
                }
                else if (LastWin32Error == 0)
                {
                    LastWin32Error = Marshal.GetLastWin32Error();
                }

                if (_handleFwd != IntPtr.Zero)
                    _loopTaskFwd = Task.Run(() => PacketLoop(_handleFwd, countTraffic: true, _cts.Token), _cts.Token);
                if (_handleNet != IntPtr.Zero)
                    _loopTaskNet = Task.Run(() => PacketLoop(_handleNet, countTraffic: _handleFwd == IntPtr.Zero, _cts.Token), _cts.Token);

                if (_handleFwd == IntPtr.Zero && _handleNet == IntPtr.Zero)
                {
                    _cts.Dispose();
                    _cts = null;
                    return false;
                }

                _activeFilter = filter;
                return true;
            }
            catch
            {
                Stop();
                return false;
            }
        }

        private void PacketLoop(IntPtr handle, bool countTraffic, CancellationToken ct)
        {
            byte[] buf = new byte[65536];
            var addr = new WinDivertShaperService.WinDivertAddr { Data = new byte[64] };
            while (!ct.IsCancellationRequested && handle != IntPtr.Zero)
            {
                try
                {
                    if (!WinDivertShaperService.WinDivertRecvAddr(handle, buf, (uint)buf.Length, out uint len, ref addr)) break;
                    if (ExtractIpv4Addresses(buf, (int)len, out uint srcIp, out uint dstIp))
                    {
                        if (_ipLimits.TryGetValue(dstIp, out var dlRule))
                        {
                            if (dlRule.Blocked) continue;
                            if (dlRule.DlKbps > 0)
                            {
                                var bucket = _buckets.GetOrAdd((dstIp, true), _ => new WinDivertShaperService.TokenBucket());
                                if (!bucket.ConsumeOrDrop((int)len, dlRule.DlKbps * 128L)) continue;
                            }
                        }
                        if (_globalCapKbps > 0 && _counters.ContainsKey(dstIp))
                        {
                            if (!_globalDlBucket.ConsumeOrDrop((int)len, _globalCapKbps * 128L)) continue;
                        }
                        if (_ipLimits.TryGetValue(srcIp, out var ulRule))
                        {
                            if (ulRule.Blocked) continue;
                            if (ulRule.UlKbps > 0)
                            {
                                var bucket = _buckets.GetOrAdd((srcIp, false), _ => new WinDivertShaperService.TokenBucket());
                                if (!bucket.ConsumeOrDrop((int)len, ulRule.UlKbps * 128L)) continue;
                            }
                        }
                        if (_globalCapKbps > 0 && _counters.ContainsKey(srcIp))
                        {
                            if (!_globalUlBucket.ConsumeOrDrop((int)len, _globalCapKbps * 128L)) continue;
                        }
                        if (countTraffic)
                        {
                            if (_counters.TryGetValue(dstIp, out var dlC)) Interlocked.Add(ref dlC.DlBytes, len);
                            if (_counters.TryGetValue(srcIp, out var ulC)) Interlocked.Add(ref ulC.UlBytes, len);
                        }
                    }
                    WinDivertShaperService.WinDivertSendAddr(handle, buf, len, out _, ref addr);
                }
                catch { break; }
            }
        }

        internal static bool ExtractIpv4Addresses(byte[] packet, int length, out uint srcIp, out uint dstIp)
        {
            srcIp = 0;
            dstIp = 0;
            if (packet == null || length < 20 || ((packet[0] >> 4) & 0xF) != 4) return false;
            srcIp = ((uint)packet[12] << 24) | ((uint)packet[13] << 16) | ((uint)packet[14] << 8) | packet[15];
            dstIp = ((uint)packet[16] << 24) | ((uint)packet[17] << 16) | ((uint)packet[18] << 8) | packet[19];
            return true;
        }

        public void Stop(bool keepCounters = false)
        {
            _cts?.Cancel();
            if (_handleFwd != IntPtr.Zero)
            {
                try { WinDivertShaperService.WinDivertClose(_handleFwd); } catch { }
                _handleFwd = IntPtr.Zero;
            }
            if (_handleNet != IntPtr.Zero)
            {
                try { WinDivertShaperService.WinDivertClose(_handleNet); } catch { }
                _handleNet = IntPtr.Zero;
            }
            _cts?.Dispose();
            _cts = null;
            _activeFilter = "";
            _buckets.Clear();
            if (!keepCounters) _counters.Clear();
        }

        public void Dispose() => Stop();
    }
}
