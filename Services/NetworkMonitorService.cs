using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class NetworkMonitorService
    {
        private const int HistoryLength = 60;
        private const int AF_INET = 2;
        private const int AF_INET6 = 23;
        private const int TCP_TABLE_OWNER_PID_ALL = 5;
        private const int UDP_TABLE_OWNER_PID = 1;
        private const uint MIB_TCP_STATE_DELETE_TCB = 12;

        private sealed class PidIoSample
        {
            public ulong ReadBytes { get; set; }
            public ulong WriteBytes { get; set; }
            public DateTime SampledUtc { get; set; }
            public long CumulativeInBytes { get; set; }
            public long CumulativeOutBytes { get; set; }
        }

        private sealed class AppHistoryPair
        {
            public readonly Queue<double> Down = new();
            public readonly Queue<double> Up = new();
        }

        private static readonly ConcurrentDictionary<int, PidIoSample> PidIoSamples = new();
        private static readonly ConcurrentDictionary<string, DateTime> ConnectionOpenedUtc = new(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, string> ReverseDnsCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, byte> ReverseDnsPending = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, AppFileMetadata> MetadataCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, AppHistoryPair> AppHistory = new(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, string> DisplayDnsIpMap = new(StringComparer.OrdinalIgnoreCase);
        private static volatile IReadOnlyList<DnsCacheEntry> _lastDisplayDnsEntries = Array.Empty<DnsCacheEntry>();
        private static DateTime _lastDisplayDnsRefreshUtc = DateTime.MinValue;

        private readonly Queue<double> _downHistory = new();
        private readonly Queue<double> _upHistory = new();
        private readonly Queue<int> _pingHistory = new();
        private string _lastAdapterId = "";
        private long _prevRx;
        private long _prevTx;
        private DateTime _prevSampleUtc;
        private long _sessionRx;
        private long _sessionTx;

        public static string FormatSpeed(double bytesPerSec) => FormatSpeed(bytesPerSec, RateUnitMode.Auto);

        public static string FormatSpeed(double bytesPerSec, RateUnitMode unit)
        {
            switch (unit)
            {
                case RateUnitMode.Bytes:
                    return $"{bytesPerSec:0} B/s";
                case RateUnitMode.Kilobytes:
                    return $"{bytesPerSec / 1024.0:0.0} KB/s";
                case RateUnitMode.Megabytes:
                    return $"{bytesPerSec / (1024.0 * 1024.0):0.00} MB/s";
                default:
                    if (bytesPerSec < 1024) return $"{bytesPerSec:0} B/s";
                    double kb = bytesPerSec / 1024.0;
                    if (kb < 1024) return $"{kb:0.0} KB/s";
                    double mb = kb / 1024.0;
                    return $"{mb:0.00} MB/s";
            }
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return $"{kb:0.0} KB";
            double mb = kb / 1024.0;
            if (mb < 1024) return $"{mb:0.0} MB";
            return $"{mb / 1024.0:0.00} GB";
        }

        public static NetZone ClassifyZone(IPAddress ip)
        {
            if (ip == null || IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
                return NetZone.LocalNetwork;
            if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return NetZone.LocalNetwork;
                byte first = ip.GetAddressBytes()[0];
                if ((first & 0xFE) == 0xFC) return NetZone.LocalNetwork; // fc00::/7 ULA
                return NetZone.Internet;
            }
            byte[] b = ip.GetAddressBytes();
            if (b.Length == 4)
            {
                return ClassifyZone(BitConverter.ToUInt32(b, 0));
            }
            return NetZone.Internet;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);

        public static int GetForegroundPid()
        {
            try
            {
                IntPtr h = GetForegroundWindow();
                if (h == IntPtr.Zero) return 0;
                GetWindowThreadProcessId(h, out int pid);
                return pid;
            }
            catch
            {
                return 0;
            }
        }

        public static NetZone ClassifyZone(uint ipv4NetworkOrder)
        {
            byte b0 = (byte)(ipv4NetworkOrder & 0xFF);
            byte b1 = (byte)((ipv4NetworkOrder >> 8) & 0xFF);

            if (ipv4NetworkOrder == 0 || b0 == 127 || b0 == 10)
                return NetZone.LocalNetwork;
            if (b0 == 192 && b1 == 168)
                return NetZone.LocalNetwork;
            if (b0 == 172 && b1 >= 16 && b1 <= 31)
                return NetZone.LocalNetwork;
            if (b0 == 169 && b1 == 254)
                return NetZone.LocalNetwork;
            if (b0 >= 224 && b0 <= 239)
                return NetZone.LocalNetwork;

            return NetZone.Internet;
        }

        public static bool IsRiskyWanPort(int port, NetZone zone) =>
            zone == NetZone.Internet && port is 20 or 21 or 23 or 80 or 135 or 137 or 138 or 139 or 445 or 3389 or 4444 or 6667 or 8080;

        public static string DescribePort(int port) => port switch
        {
            0 => "Listen / Unbound",
            20 or 21 => "FTP [Plaintext]",
            22 => "SSH",
            23 => "Telnet [Plaintext]",
            25 or 465 or 587 => "SMTP Mail",
            53 or 853 => "DNS",
            67 or 68 => "DHCP",
            80 or 8080 => "HTTP [Plaintext]",
            123 => "NTP Time",
            135 => "RPC [Risky WAN]",
            137 or 138 or 139 => "NetBIOS [Risky WAN]",
            143 or 993 => "IMAP Mail",
            110 or 995 => "POP3 Mail",
            443 or 8443 => "HTTPS / TLS",
            445 => "SMB Share [Risky WAN]",
            1900 => "SSDP Discovery",
            3306 => "MySQL",
            3389 => "RDP Remote Desktop [WAN]",
            4444 or 6667 => "Suspicious Port",
            5353 => "mDNS",
            5432 => "PostgreSQL",
            6881 => "BitTorrent",
            >= 27000 and <= 27050 => "Steam / Source",
            >= 50000 and <= 50050 => "Voice / RTC",
            _ => $"Port {port}"
        };

        public static string DescribeTcpState(uint state) => state switch
        {
            1 => "CLOSED",
            2 => "LISTEN",
            3 => "SYN_SENT",
            4 => "SYN_RCVD",
            5 => "ESTABLISHED",
            6 => "FIN_WAIT1",
            7 => "FIN_WAIT2",
            8 => "CLOSE_WAIT",
            9 => "CLOSING",
            10 => "LAST_ACK",
            11 => "TIME_WAIT",
            12 => "DELETE_TCB",
            _ => $"STATE_{state}"
        };

        public static AppFileMetadata GetAppMetadata(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath))
            {
                return new AppFileMetadata();
            }

            return MetadataCache.GetOrAdd(exePath, path =>
            {
                try
                {
                    if (!System.IO.File.Exists(path)) return new AppFileMetadata { ExePath = path };
                    var info = FileVersionInfo.GetVersionInfo(path);
                    return new AppFileMetadata
                    {
                        ExePath = path,
                        FileDescription = info.FileDescription ?? "",
                        ProductName = info.ProductName ?? "",
                        ProductVersion = info.ProductVersion ?? "",
                        CompanyName = info.CompanyName ?? ""
                    };
                }
                catch
                {
                    return new AppFileMetadata { ExePath = path };
                }
            });
        }

        public static IReadOnlyList<DnsCacheEntry> GetDisplayDnsSnapshot(bool forceRefresh = false)
        {
            if (forceRefresh || (DateTime.UtcNow - _lastDisplayDnsRefreshUtc).TotalSeconds >= 10)
            {
                RefreshDisplayDnsCache();
            }
            return _lastDisplayDnsEntries;
        }

        public static void RefreshDisplayDnsCache()
        {
            _lastDisplayDnsRefreshUtc = DateTime.UtcNow;
            try
            {
                using var p = Process.Start(new ProcessStartInfo("ipconfig", "/displaydns")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                });
                if (p == null) return;
                string raw = p.StandardOutput.ReadToEnd();
                p.WaitForExit(2000);
                var entries = ParseDisplayDnsOutput(raw);
                _lastDisplayDnsEntries = entries;
                foreach (var e in entries)
                {
                    if (!string.IsNullOrEmpty(e.IpAddress) && !string.IsNullOrEmpty(e.Domain))
                    {
                        DisplayDnsIpMap[e.IpAddress] = e.Domain;
                    }
                }
            }
            catch { }
        }

        internal static List<DnsCacheEntry> ParseDisplayDnsOutput(string raw)
        {
            var list = new List<DnsCacheEntry>();
            if (string.IsNullOrWhiteSpace(raw)) return list;

            string curDomain = "";
            string curType = "";
            int curTtl = 0;

            foreach (string lineRaw in raw.Split('\n'))
            {
                string line = lineRaw.Trim();
                if (string.IsNullOrEmpty(line)) continue;

                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    if (!line.StartsWith("---", StringComparison.Ordinal) &&
                        !line.StartsWith("Windows IP", StringComparison.OrdinalIgnoreCase) &&
                        !line.Contains(' '))
                    {
                        curDomain = line;
                        curType = "";
                        curTtl = 0;
                    }
                    continue;
                }

                string key = line[..colon].Trim();
                string val = line[(colon + 1)..].Trim();
                if (key.Contains("Record Name", StringComparison.OrdinalIgnoreCase))
                {
                    curDomain = val;
                    curType = "";
                    curTtl = 0;
                }
                else if (key.Contains("Time To Live", StringComparison.OrdinalIgnoreCase))
                {
                    int.TryParse(val, out curTtl);
                }
                else if (key.Contains("Record Type", StringComparison.OrdinalIgnoreCase))
                {
                    curType = val == "1" ? "A" : val == "28" ? "AAAA" : val == "5" ? "CNAME" : val;
                }
                else if ((key.Contains("A (Host) Record", StringComparison.OrdinalIgnoreCase) ||
                          key.Contains("AAAA Record", StringComparison.OrdinalIgnoreCase)) &&
                         IPAddress.TryParse(val, out _) && !string.IsNullOrEmpty(curDomain))
                {
                    list.Add(new DnsCacheEntry
                    {
                        Domain = curDomain,
                        RecordType = string.IsNullOrEmpty(curType) ? "A" : curType,
                        IpAddress = val,
                        TtlSeconds = curTtl
                    });
                }
            }
            return list;
        }

        public static string GetCachedReverseDns(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip) || ip == "0.0.0.0") return "";
            if (DisplayDnsIpMap.TryGetValue(ip, out string? dnsHost) && !string.IsNullOrEmpty(dnsHost)) return dnsHost;
            if ((DateTime.UtcNow - _lastDisplayDnsRefreshUtc).TotalSeconds >= 12)
            {
                _lastDisplayDnsRefreshUtc = DateTime.UtcNow;
                _ = Task.Run(RefreshDisplayDnsCache);
            }
            if (ReverseDnsCache.TryGetValue(ip, out string? host)) return host;

            if (ReverseDnsCache.Count < 4096 && ReverseDnsPending.TryAdd(ip, 1))
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        using var cts = new CancellationTokenSource(1800);
                        var entry = await Dns.GetHostEntryAsync(ip, cts.Token);
                        ReverseDnsCache[ip] = string.IsNullOrWhiteSpace(entry.HostName) ? ip : entry.HostName;
                    }
                    catch
                    {
                        ReverseDnsCache[ip] = "";
                    }
                    finally
                    {
                        ReverseDnsPending.TryRemove(ip, out _);
                    }
                });
            }

            return "";
        }

        public static (IReadOnlyList<double> Down, IReadOnlyList<double> Up) GetAppHistory(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || !AppHistory.TryGetValue(key, out var pair))
            {
                return (Array.Empty<double>(), Array.Empty<double>());
            }

            lock (pair)
            {
                return (pair.Down.ToArray(), pair.Up.ToArray());
            }
        }

        internal static bool IsVirtualOrFilterAdapter(string name, string description, NetworkInterfaceType type)
        {
            if (type == NetworkInterfaceType.Loopback || type == NetworkInterfaceType.Tunnel)
            {
                return true;
            }

            string combined = $"{name} {description}";
            return combined.Contains("cFosSpeed", StringComparison.OrdinalIgnoreCase) ||
                   combined.Contains("QoS Packet Scheduler", StringComparison.OrdinalIgnoreCase) ||
                   combined.Contains("Lightweight Filter", StringComparison.OrdinalIgnoreCase) ||
                   combined.Contains("WFP 802.3", StringComparison.OrdinalIgnoreCase) ||
                   combined.Contains("WFP Native", StringComparison.OrdinalIgnoreCase) ||
                   combined.Contains("Kernel Debug", StringComparison.OrdinalIgnoreCase) ||
                   combined.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase) ||
                   combined.Contains("Teredo", StringComparison.OrdinalIgnoreCase);
        }

        public static List<NetworkAdapterItem> GetAdapters()
        {
            var list = new List<NetworkAdapterItem>();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (IsVirtualOrFilterAdapter(ni.Name, ni.Description, ni.NetworkInterfaceType))
                {
                    continue;
                }

                bool isWifi = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                bool isVpn = ni.Description.Contains("VPN", StringComparison.OrdinalIgnoreCase) ||
                             ni.Description.Contains("WireGuard", StringComparison.OrdinalIgnoreCase) ||
                             ni.Description.Contains("Tap", StringComparison.OrdinalIgnoreCase) ||
                             ni.Description.Contains("Speedify", StringComparison.OrdinalIgnoreCase);
                bool isUsb = ni.Description.Contains("Apple Mobile", StringComparison.OrdinalIgnoreCase) ||
                             ni.Description.Contains("RNDIS", StringComparison.OrdinalIgnoreCase) ||
                             ni.Description.Contains("USB", StringComparison.OrdinalIgnoreCase);

                string kind = isVpn ? "VPN" : isWifi ? "Wi-Fi" : isUsb ? "USB Tether" : "Wired";
                list.Add(new NetworkAdapterItem
                {
                    Id = ni.Id,
                    Name = ni.Name,
                    Description = ni.Description,
                    KindLabel = kind,
                    IsUp = ni.OperationalStatus == OperationalStatus.Up,
                    IsWifi = isWifi,
                    IsUsbTether = isUsb,
                    IsVpn = isVpn
                });
            }

            return list.OrderByDescending(a => a.IsUp).ThenBy(a => a.Name).ToList();
        }

        public NetworkSnapshot Sample(string? adapterId, int pingMs, int jitterMs, int lossPct, bool reachable)
        {
            var nics = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => !IsVirtualOrFilterAdapter(n.Name, n.Description, n.NetworkInterfaceType))
                .ToList();

            var target = !string.IsNullOrWhiteSpace(adapterId)
                ? nics.FirstOrDefault(n => string.Equals(n.Id, adapterId, StringComparison.OrdinalIgnoreCase))
                : null;
            target ??= nics.FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPv4Statistics().BytesReceived > 0)
                      ?? nics.FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up);

            double downRate = 0;
            double upRate = 0;
            DateTime now = DateTime.UtcNow;

            if (target != null)
            {
                var stats = target.GetIPv4Statistics();
                long rx = stats.BytesReceived;
                long tx = stats.BytesSent;

                if (_lastAdapterId == target.Id && _prevSampleUtc != default)
                {
                    double dt = Math.Max(0.25, (now - _prevSampleUtc).TotalSeconds);
                    long dRx = Math.Max(0, rx - _prevRx);
                    long dTx = Math.Max(0, tx - _prevTx);
                    downRate = dRx / dt;
                    upRate = dTx / dt;
                    _sessionRx += dRx;
                    _sessionTx += dTx;
                }

                _lastAdapterId = target.Id;
                _prevRx = rx;
                _prevTx = tx;
                _prevSampleUtc = now;
            }

            PushHistory(_downHistory, downRate);
            PushHistory(_upHistory, upRate);
            _pingHistory.Enqueue(reachable && pingMs > 0 ? pingMs : 0);
            while (_pingHistory.Count > HistoryLength) _pingHistory.Dequeue();

            return new NetworkSnapshot
            {
                DownloadBytesPerSec = downRate,
                UploadBytesPerSec = upRate,
                SessionDownloadedBytes = _sessionRx,
                SessionUploadedBytes = _sessionTx,
                DownloadHistory = _downHistory.ToArray(),
                UploadHistory = _upHistory.ToArray(),
                PingHistory = _pingHistory.ToArray(),
                PingMs = pingMs,
                JitterMs = jitterMs,
                LossPercent = lossPct,
                PingReachable = reachable
            };
        }

        public static (int Tcp, int Udp, int Quic) ComputeProtocolShare(IReadOnlyList<AppNetworkEntry> apps)
        {
            int tcp = 0, udp = 0, quic = 0;
            foreach (var app in apps)
            {
                if (app.Connections != null && app.Connections.Count > 0)
                {
                    foreach (var c in app.Connections)
                    {
                        if (string.Equals(c.Protocol, "TCP", StringComparison.OrdinalIgnoreCase)) tcp++;
                        else if (c.RemotePort == 443) quic++;
                        else udp++;
                    }
                }
                else
                {
                    tcp += app.TcpConnections;
                    udp += app.UdpSockets;
                }
            }
            return (tcp, udp, quic);
        }

        internal static void PushHistory(Queue<double> queue, double value, int capacity = HistoryLength)
        {
            queue.Enqueue(Math.Max(0, value));
            while (queue.Count > capacity) queue.Dequeue();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS lpIoCounters);

        public static List<AppNetworkEntry> GetActiveApps(
            IReadOnlyDictionary<string, AppNetworkRule> savedRules,
            IReadOnlyCollection<QuotaRule>? quotas = null,
            IReadOnlyCollection<RuleScheduleEntry>? schedules = null)
        {
            var rawTcpRows = ReadTcpRows();
            var rawTcp6Rows = ReadTcp6Rows();
            var rawUdpRows = ReadUdpRows();

            var tcpByPid = new Dictionary<int, List<TcpRowRaw>>();
            var tcp6ByPid = new Dictionary<int, List<Tcp6RowRaw>>();
            var udpByPid = new Dictionary<int, List<UdpRowRaw>>();

            foreach (var row in rawTcpRows)
            {
                if (row.OwningPid <= 4) continue;
                if (!tcpByPid.TryGetValue(row.OwningPid, out var list))
                {
                    list = new List<TcpRowRaw>();
                    tcpByPid[row.OwningPid] = list;
                }
                list.Add(row);
            }

            foreach (var row6 in rawTcp6Rows)
            {
                if (row6.OwningPid <= 4) continue;
                if (!tcp6ByPid.TryGetValue(row6.OwningPid, out var list6))
                {
                    list6 = new List<Tcp6RowRaw>();
                    tcp6ByPid[row6.OwningPid] = list6;
                }
                list6.Add(row6);
            }

            foreach (var row in rawUdpRows)
            {
                if (row.OwningPid <= 4) continue;
                if (!udpByPid.TryGetValue(row.OwningPid, out var list))
                {
                    list = new List<UdpRowRaw>();
                    udpByPid[row.OwningPid] = list;
                }
                list.Add(row);
            }

            var allPids = new HashSet<int>(tcpByPid.Keys);
            allPids.UnionWith(tcp6ByPid.Keys);
            allPids.UnionWith(udpByPid.Keys);

            var grouped = new Dictionary<string, GroupedAppAcc>(StringComparer.OrdinalIgnoreCase);
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            DateTime now = DateTime.UtcNow;

            foreach (int pid in allPids)
            {
                try
                {
                    using var proc = Process.GetProcessById(pid);
                    string exePath = "";
                    try { exePath = proc.MainModule?.FileName ?? ""; } catch { }
                    if (string.IsNullOrEmpty(exePath)) continue;

                    double downBps = 0;
                    double upBps = 0;
                    long cumInBytes = 0;
                    long cumOutBytes = 0;
                    if (GetProcessIoCounters(proc.Handle, out var io))
                    {
                        ulong read = io.ReadTransferCount;
                        ulong write = io.WriteTransferCount;
                        if (PidIoSamples.TryGetValue(pid, out var prev))
                        {
                            double dt = Math.Max(0.25, (now - prev.SampledUtc).TotalSeconds);
                            long dRead = read >= prev.ReadBytes ? (long)(read - prev.ReadBytes) : 0;
                            long dWrite = write >= prev.WriteBytes ? (long)(write - prev.WriteBytes) : 0;
                            downBps = dRead / dt;
                            upBps = dWrite / dt;
                            prev.CumulativeInBytes += dRead;
                            prev.CumulativeOutBytes += dWrite;
                            prev.ReadBytes = read;
                            prev.WriteBytes = write;
                            prev.SampledUtc = now;
                            cumInBytes = prev.CumulativeInBytes;
                            cumOutBytes = prev.CumulativeOutBytes;
                        }
                        else
                        {
                            PidIoSamples[pid] = new PidIoSample
                            {
                                ReadBytes = read,
                                WriteBytes = write,
                                SampledUtc = now
                            };
                        }
                    }

                    tcpByPid.TryGetValue(pid, out var tcpList);
                    tcp6ByPid.TryGetValue(pid, out var tcp6List);
                    udpByPid.TryGetValue(pid, out var udpList);
                    int tcpCount = (tcpList?.Count ?? 0) + (tcp6List?.Count ?? 0);
                    int udpCount = udpList?.Count ?? 0;

                    if (!grouped.TryGetValue(exePath, out var acc))
                    {
                        acc = new GroupedAppAcc
                        {
                            Pid = pid,
                            AppName = proc.ProcessName,
                            ExePath = exePath
                        };
                        grouped[exePath] = acc;
                    }

                    acc.Tcp += tcpCount;
                    acc.Udp += udpCount;
                    acc.DownBps += downBps;
                    acc.UpBps += upBps;
                    acc.SessionInBytes += cumInBytes;
                    acc.SessionOutBytes += cumOutBytes;

                    if (tcpList != null)
                    {
                        int establishedCount = Math.Max(1, tcpList.Count(r => r.State == 5 && r.RemoteAddr != 0));
                        foreach (var row in tcpList)
                        {
                            string localIp = new IPAddress(row.LocalAddr).ToString();
                            string remoteIp = new IPAddress(row.RemoteAddr).ToString();
                            string key = $"TCP|{exePath}|{localIp}:{row.LocalPort}->{remoteIp}:{row.RemotePort}";
                            seenKeys.Add(key);
                            DateTime opened = ConnectionOpenedUtc.GetOrAdd(key, _ => now);
                            if (string.IsNullOrEmpty(acc.Sample) && row.RemoteAddr != 0)
                            {
                                acc.Sample = $"{remoteIp}:{row.RemotePort}";
                            }

                            bool isEstab = row.State == 5 && row.RemoteAddr != 0;
                            double shareDown = isEstab ? downBps / establishedCount : 0;
                            double shareUp = isEstab ? upBps / establishedCount : 0;
                            var connZone = ClassifyZone(row.RemoteAddr);
                            acc.Connections.Add(new ConnectionDetailItem
                            {
                                ConnectionKey = key,
                                ProcessId = pid,
                                AppName = acc.AppName,
                                ExePath = exePath,
                                Protocol = "TCP",
                                LocalAddr = localIp,
                                LocalPort = row.LocalPort,
                                RemoteAddr = remoteIp,
                                RemotePort = row.RemotePort,
                                RemoteHost = row.RemoteAddr != 0 ? GetCachedReverseDns(remoteIp) : "",
                                GeoBadge = row.RemotePort > 0 ? GeoAsnService.ResolveBadge(remoteIp, connZone) : "",
                                PortDescription = DescribePort(row.RemotePort > 0 ? row.RemotePort : row.LocalPort),
                                TcpState = DescribeTcpState(row.State),
                                RawTcpState = (int)row.State,
                                RawLocalAddr = row.LocalAddr,
                                RawLocalPort = row.RawLocalPort,
                                RawRemoteAddr = row.RemoteAddr,
                                RawRemotePort = row.RawRemotePort,
                                Zone = connZone,
                                IsOutbound = row.RemotePort > 0,
                                OpenedUtc = opened,
                                DownloadBytesPerSec = shareDown,
                                UploadBytesPerSec = shareUp
                            });
                        }
                    }

                    if (tcp6List != null)
                    {
                        foreach (var r6 in tcp6List.Take(16))
                        {
                            string key6 = $"TCP6|{exePath}|[{r6.LocalIp}]:{r6.LocalPort}->[{r6.RemoteIp}]:{r6.RemotePort}";
                            seenKeys.Add(key6);
                            DateTime opened6 = ConnectionOpenedUtc.GetOrAdd(key6, _ => now);
                            if (string.IsNullOrEmpty(acc.Sample) && r6.RemotePort > 0)
                            {
                                acc.Sample = $"[{r6.RemoteIp}]:{r6.RemotePort}";
                            }
                            IPAddress.TryParse(r6.RemoteIp, out var rem6Addr);
                            var zone6 = ClassifyZone(rem6Addr ?? IPAddress.IPv6None);
                            acc.Connections.Add(new ConnectionDetailItem
                            {
                                ConnectionKey = key6,
                                ProcessId = pid,
                                AppName = acc.AppName,
                                ExePath = exePath,
                                Protocol = "TCP6",
                                LocalAddr = r6.LocalIp,
                                LocalPort = r6.LocalPort,
                                RemoteAddr = r6.RemoteIp,
                                RemotePort = r6.RemotePort,
                                RemoteHost = r6.RemotePort > 0 ? GetCachedReverseDns(r6.RemoteIp) : "",
                                GeoBadge = r6.RemotePort > 0 ? GeoAsnService.ResolveBadge(r6.RemoteIp, zone6) : "",
                                PortDescription = DescribePort(r6.RemotePort > 0 ? r6.RemotePort : r6.LocalPort),
                                TcpState = DescribeTcpState(r6.State),
                                RawTcpState = (int)r6.State,
                                Zone = zone6,
                                IsOutbound = r6.RemotePort > 0,
                                OpenedUtc = opened6
                            });
                        }
                    }

                    if (udpList != null)
                    {
                        foreach (var row in udpList.Take(8))
                        {
                            string localIp = new IPAddress(row.LocalAddr).ToString();
                            string key = $"UDP|{exePath}|{localIp}:{row.LocalPort}";
                            seenKeys.Add(key);
                            DateTime opened = ConnectionOpenedUtc.GetOrAdd(key, _ => now);
                            acc.Connections.Add(new ConnectionDetailItem
                            {
                                ConnectionKey = key,
                                ProcessId = pid,
                                AppName = acc.AppName,
                                ExePath = exePath,
                                Protocol = "UDP",
                                LocalAddr = localIp,
                                LocalPort = row.LocalPort,
                                RemoteAddr = "*",
                                RemotePort = 0,
                                PortDescription = DescribePort(row.LocalPort),
                                TcpState = "UDP",
                                Zone = NetZone.Any,
                                IsOutbound = false,
                                OpenedUtc = opened
                            });
                        }
                    }
                }
                catch
                {
                }
            }

            foreach (string staleKey in ConnectionOpenedUtc.Keys.ToArray())
            {
                if (!seenKeys.Contains(staleKey))
                {
                    ConnectionOpenedUtc.TryRemove(staleKey, out _);
                }
            }

            var entries = new List<AppNetworkEntry>(grouped.Count);
            foreach (var g in grouped.Values)
            {
                savedRules.TryGetValue(g.ExePath, out var rule);
                QuotaRule? quota = quotas?.FirstOrDefault(q => string.Equals(q.TargetExePath, g.ExePath, StringComparison.OrdinalIgnoreCase));
                bool hasSchedule = schedules?.Any(s => string.Equals(s.TargetExePath, g.ExePath, StringComparison.OrdinalIgnoreCase)) ?? false;

                var histPair = AppHistory.GetOrAdd(g.ExePath, _ => new AppHistoryPair());
                lock (histPair)
                {
                    PushHistory(histPair.Down, g.DownBps);
                    PushHistory(histPair.Up, g.UpBps);
                }

                entries.Add(new AppNetworkEntry
                {
                    ProcessId = g.Pid,
                    AppName = g.AppName,
                    ExePath = g.ExePath,
                    TcpConnections = g.Tcp,
                    UdpSockets = g.Udp,
                    DownloadBytesPerSec = g.DownBps,
                    UploadBytesPerSec = g.UpBps,
                    SessionBytes = g.SessionInBytes + g.SessionOutBytes,
                    SessionInBytes = g.SessionInBytes,
                    SessionOutBytes = g.SessionOutBytes,
                    RemoteSample = g.Sample,
                    RuleAction = rule?.Action ?? NetRuleAction.Allow,
                    Priority = rule?.Priority ?? NetPriorityLevel.Normal,
                    ThrottleKbps = rule?.ThrottleKbps ?? 0,
                    UploadThrottleKbps = rule?.UploadThrottleKbps ?? 0,
                    Zone = rule?.Zone ?? NetZone.Any,
                    HasQuota = quota != null && quota.Enabled,
                    QuotaTriggered = quota?.Triggered ?? false,
                    HasSchedule = hasSchedule,
                    Connections = g.Connections
                        .OrderByDescending(c => c.DownloadBytesPerSec + c.UploadBytesPerSec)
                        .ThenByDescending(c => c.RawTcpState == 5)
                        .Take(64)
                        .ToList()
                });
            }

            foreach (var rule in savedRules.Values)
            {
                if (string.IsNullOrEmpty(rule.ExePath) || grouped.ContainsKey(rule.ExePath)) continue;
                QuotaRule? quota = quotas?.FirstOrDefault(q => string.Equals(q.TargetExePath, rule.ExePath, StringComparison.OrdinalIgnoreCase));
                bool hasSchedule = schedules?.Any(s => string.Equals(s.TargetExePath, rule.ExePath, StringComparison.OrdinalIgnoreCase)) ?? false;
                entries.Add(new AppNetworkEntry
                {
                    ProcessId = 0,
                    AppName = string.IsNullOrEmpty(rule.AppName)
                        ? System.IO.Path.GetFileNameWithoutExtension(rule.ExePath)
                        : rule.AppName,
                    ExePath = rule.ExePath,
                    RuleAction = rule.Action,
                    Priority = rule.Priority,
                    ThrottleKbps = rule.ThrottleKbps,
                    UploadThrottleKbps = rule.UploadThrottleKbps,
                    Zone = rule.Zone,
                    HasQuota = quota != null && quota.Enabled,
                    QuotaTriggered = quota?.Triggered ?? false,
                    HasSchedule = hasSchedule
                });
            }

            return SortAppsByUsage(entries);
        }

        private sealed class GroupedAppAcc
        {
            public int Pid;
            public string AppName = "";
            public string ExePath = "";
            public int Tcp;
            public int Udp;
            public string Sample = "";
            public double DownBps;
            public double UpBps;
            public long SessionInBytes;
            public long SessionOutBytes;
            public readonly List<ConnectionDetailItem> Connections = new();
        }

        public static bool KillTcpConnection(ConnectionDetailItem conn)
        {
            if (conn == null || conn.Protocol != "TCP") return false;
            try
            {
                var row = new MIB_TCPROW
                {
                    dwState = MIB_TCP_STATE_DELETE_TCB,
                    dwLocalAddr = conn.RawLocalAddr,
                    dwLocalPort = conn.RawLocalPort,
                    dwRemoteAddr = conn.RawRemoteAddr,
                    dwRemotePort = conn.RawRemotePort
                };
                return SetTcpEntry(ref row) == 0;
            }
            catch
            {
                return false;
            }
        }

        public static int KillAppTcpConnections(AppNetworkEntry app)
        {
            if (app?.Connections == null) return 0;
            int killed = 0;
            foreach (var c in app.Connections)
            {
                if (c.Protocol == "TCP" && c.RawTcpState == 5 && KillTcpConnection(c))
                {
                    killed++;
                }
            }
            return killed;
        }

        internal static List<AppNetworkEntry> SortAppsByUsage(IEnumerable<AppNetworkEntry> entries) =>
            entries
                .OrderByDescending(e => e.TotalBytesPerSec >= 512 ? Math.Round(e.TotalBytesPerSec / 512.0) : 0)
                .ThenByDescending(e => e.SessionBytes)
                .ThenByDescending(e => e.TotalSockets)
                .ThenByDescending(e => e.RuleAction == NetRuleAction.Block)
                .ThenBy(e => e.AppName, StringComparer.OrdinalIgnoreCase)
                .ToList();

        public static void PruneTransientCaches()
        {
            if (ReverseDnsCache.Count > 384)
            {
                int drop = ReverseDnsCache.Count - 256;
                foreach (string key in ReverseDnsCache.Keys)
                {
                    if (drop-- <= 0) break;
                    ReverseDnsCache.TryRemove(key, out _);
                }
            }

            if (MetadataCache.Count > 256)
            {
                int drop = MetadataCache.Count - 160;
                foreach (string key in MetadataCache.Keys)
                {
                    if (drop-- <= 0) break;
                    MetadataCache.TryRemove(key, out _);
                }
            }

            DateTime cutoff = DateTime.UtcNow.AddMinutes(-30);
            foreach (var kv in ConnectionOpenedUtc)
            {
                if (kv.Value < cutoff) ConnectionOpenedUtc.TryRemove(kv.Key, out _);
            }

            if (PidIoSamples.Count > 128)
            {
                foreach (int pid in PidIoSamples.Keys)
                {
                    try
                    {
                        using var p = Process.GetProcessById(pid);
                        if (p.HasExited) PidIoSamples.TryRemove(pid, out _);
                    }
                    catch
                    {
                        PidIoSamples.TryRemove(pid, out _);
                    }
                }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCPROW
        {
            public uint dwState;
            public uint dwLocalAddr;
            public uint dwLocalPort;
            public uint dwRemoteAddr;
            public uint dwRemotePort;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCPROW_OWNER_PID
        {
            public uint dwState;
            public uint dwLocalAddr;
            public uint dwLocalPort;
            public uint dwRemoteAddr;
            public uint dwRemotePort;
            public int dwOwningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_UDPROW_OWNER_PID
        {
            public uint dwLocalAddr;
            public uint dwLocalPort;
            public int dwOwningPid;
        }

        private readonly record struct TcpRowRaw(
            int OwningPid,
            uint State,
            uint LocalAddr,
            int LocalPort,
            uint RawLocalPort,
            uint RemoteAddr,
            int RemotePort,
            uint RawRemotePort);

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCP6ROW_OWNER_PID
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] ucLocalAddr;
            public uint dwLocalScopeId;
            public uint dwLocalPort;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] ucRemoteAddr;
            public uint dwRemoteScopeId;
            public uint dwRemotePort;
            public uint dwState;
            public int dwOwningPid;
        }

        private readonly record struct Tcp6RowRaw(
            int OwningPid,
            uint State,
            string LocalIp,
            int LocalPort,
            string RemoteIp,
            int RemotePort);

        private readonly record struct UdpRowRaw(int OwningPid, uint LocalAddr, int LocalPort);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(IntPtr pTcpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedUdpTable(IntPtr pUdpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint SetTcpEntry(ref MIB_TCPROW pTcpRow);

        private static int NetworkPortToHost(uint raw) =>
            ((int)(raw & 0xFF) << 8) | (int)((raw >> 8) & 0xFF);

        private static List<TcpRowRaw> ReadTcpRows()
        {
            var result = new List<TcpRowRaw>();
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
            if (size <= 0) return result;

            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedTcpTable(buf, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0) == 0)
                {
                    int count = Marshal.ReadInt32(buf);
                    IntPtr rowPtr = IntPtr.Add(buf, 4);
                    int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();
                    for (int i = 0; i < count; i++)
                    {
                        var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                        result.Add(new TcpRowRaw(
                            row.dwOwningPid,
                            row.dwState,
                            row.dwLocalAddr,
                            NetworkPortToHost(row.dwLocalPort),
                            row.dwLocalPort,
                            row.dwRemoteAddr,
                            NetworkPortToHost(row.dwRemotePort),
                            row.dwRemotePort));
                        rowPtr = IntPtr.Add(rowPtr, rowSize);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }

            return result;
        }

        private static List<Tcp6RowRaw> ReadTcp6Rows()
        {
            var result = new List<Tcp6RowRaw>();
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, AF_INET6, TCP_TABLE_OWNER_PID_ALL, 0);
            if (size <= 0) return result;

            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedTcpTable(buf, ref size, false, AF_INET6, TCP_TABLE_OWNER_PID_ALL, 0) == 0)
                {
                    int count = Marshal.ReadInt32(buf);
                    IntPtr rowPtr = IntPtr.Add(buf, 4);
                    int rowSize = Marshal.SizeOf<MIB_TCP6ROW_OWNER_PID>();
                    for (int i = 0; i < count; i++)
                    {
                        var row = Marshal.PtrToStructure<MIB_TCP6ROW_OWNER_PID>(rowPtr);
                        string lIp = row.ucLocalAddr != null ? new IPAddress(row.ucLocalAddr).ToString() : "::";
                        string rIp = row.ucRemoteAddr != null ? new IPAddress(row.ucRemoteAddr).ToString() : "::";
                        result.Add(new Tcp6RowRaw(
                            row.dwOwningPid,
                            row.dwState,
                            lIp,
                            NetworkPortToHost(row.dwLocalPort),
                            rIp,
                            NetworkPortToHost(row.dwRemotePort)));
                        rowPtr = IntPtr.Add(rowPtr, rowSize);
                    }
                }
            }
            catch { }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }

            return result;
        }

        private static List<UdpRowRaw> ReadUdpRows()
        {
            var result = new List<UdpRowRaw>();
            int size = 0;
            GetExtendedUdpTable(IntPtr.Zero, ref size, false, AF_INET, UDP_TABLE_OWNER_PID, 0);
            if (size <= 0) return result;

            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedUdpTable(buf, ref size, false, AF_INET, UDP_TABLE_OWNER_PID, 0) == 0)
                {
                    int count = Marshal.ReadInt32(buf);
                    IntPtr rowPtr = IntPtr.Add(buf, 4);
                    int rowSize = Marshal.SizeOf<MIB_UDPROW_OWNER_PID>();
                    for (int i = 0; i < count; i++)
                    {
                        var row = Marshal.PtrToStructure<MIB_UDPROW_OWNER_PID>(rowPtr);
                        result.Add(new UdpRowRaw(row.dwOwningPid, row.dwLocalAddr, NetworkPortToHost(row.dwLocalPort)));
                        rowPtr = IntPtr.Add(rowPtr, rowSize);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }

            return result;
        }
    }
}
