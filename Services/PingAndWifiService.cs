using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class WifiTelemetrySample
    {
        public int SignalPercent { get; init; }
        public double RxMbps { get; init; }
        public double TxMbps { get; init; }
    }

    public sealed class PingAndWifiService
    {
        private readonly object _gate = new();
        private readonly Queue<int> _samples = new();
        private readonly Queue<int> _longSamples = new();
        private readonly Queue<WifiTelemetrySample> _wifiHistory = new();
        private int _sent;
        private int _received;
        private int _lost;
        private int _lastMs;
        private int _minMs = int.MaxValue;
        private int _maxMs;
        private int _outages1;
        private int _outages2To4;
        private int _outages5Plus;
        private int _curOutageStreak;
        private int _longestOutageStreak;

        public void RecordWifiSample(WifiStatusInfo wifi)
        {
            var sample = new WifiTelemetrySample
            {
                SignalPercent = wifi.IsConnected ? Math.Clamp(wifi.SignalPercent, 0, 100) : 0,
                RxMbps = wifi.IsConnected ? ParseMbps(wifi.ReceiveRateMbps) : 0,
                TxMbps = wifi.IsConnected ? ParseMbps(wifi.TransmitRateMbps) : 0
            };
            lock (_gate)
            {
                _wifiHistory.Enqueue(sample);
                while (_wifiHistory.Count > 60) _wifiHistory.Dequeue();
            }
        }

        public List<WifiTelemetrySample> GetWifiHistory()
        {
            lock (_gate) return _wifiHistory.ToList();
        }

        private static double ParseMbps(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            var num = new string(text.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray());
            return double.TryParse(num, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : 0;
        }

        public async Task<(int PingMs, int JitterMs, int LossPercent, bool Reachable)> ProbePingAsync(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) host = "1.1.1.1";
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(host.Trim(), 1500).ConfigureAwait(false);
                if (reply.Status == IPStatus.Success)
                {
                    int ms = (int)Math.Clamp(reply.RoundtripTime, 0, 9999);
                    lock (_gate)
                    {
                        _sent++;
                        _received++;
                        _lastMs = ms;
                        if (ms < _minMs) _minMs = ms;
                        if (ms > _maxMs) _maxMs = ms;
                        CommitOutageStreakLocked();

                        _samples.Enqueue(ms);
                        while (_samples.Count > 20) _samples.Dequeue();
                        _longSamples.Enqueue(ms);
                        while (_longSamples.Count > 120) _longSamples.Dequeue();

                        int jitter = ComputeJitter(_samples);
                        int loss = _sent > 0 ? (int)Math.Round(_lost * 100.0 / _sent) : 0;
                        return (ms, jitter, loss, true);
                    }
                }
            }
            catch
            {
            }

            lock (_gate)
            {
                _sent++;
                _lost++;
                _curOutageStreak++;
                if (_curOutageStreak > _longestOutageStreak) _longestOutageStreak = _curOutageStreak;
                int failLoss = _sent > 0 ? (int)Math.Round(_lost * 100.0 / _sent) : 100;
                return (0, ComputeJitter(_samples), failLoss, false);
            }
        }

        private void CommitOutageStreakLocked()
        {
            if (_curOutageStreak <= 0) return;
            if (_curOutageStreak == 1) _outages1++;
            else if (_curOutageStreak <= 4) _outages2To4++;
            else _outages5Plus++;
            _curOutageStreak = 0;
        }

        public PingStatsSnapshot GetStatsSnapshot()
        {
            lock (_gate)
            {
                var arr = _longSamples.ToArray();
                int avg = arr.Length > 0 ? (int)Math.Round(arr.Average()) : 0;
                int p95 = 0;
                if (arr.Length > 0)
                {
                    Array.Sort(arr);
                    int idx = Math.Clamp((int)Math.Ceiling(arr.Length * 0.95) - 1, 0, arr.Length - 1);
                    p95 = arr[idx];
                }

                int o1 = _outages1;
                int o24 = _outages2To4;
                int o5 = _outages5Plus;
                if (_curOutageStreak == 1) o1++;
                else if (_curOutageStreak is >= 2 and <= 4) o24++;
                else if (_curOutageStreak >= 5) o5++;

                return new PingStatsSnapshot
                {
                    Sent = _sent,
                    Received = _received,
                    LastMs = _lastMs,
                    MinMs = _received > 0 ? _minMs : 0,
                    AvgMs = avg,
                    P95Ms = p95,
                    MaxMs = _maxMs,
                    JitterMs = ComputeJitter(_samples),
                    VarianceMs = ComputeVariance(_longSamples),
                    Outages1 = o1,
                    Outages2To4 = o24,
                    Outages5Plus = o5,
                    CurrentOutageStreak = _curOutageStreak,
                    LongestOutageStreak = _longestOutageStreak
                };
            }
        }

        public void ResetStats()
        {
            lock (_gate)
            {
                _samples.Clear();
                _longSamples.Clear();
                _sent = 0;
                _received = 0;
                _lost = 0;
                _lastMs = 0;
                _minMs = int.MaxValue;
                _maxMs = 0;
                _outages1 = 0;
                _outages2To4 = 0;
                _outages5Plus = 0;
                _curOutageStreak = 0;
                _longestOutageStreak = 0;
            }
        }

        internal static int ComputeVariance(IEnumerable<int> samples)
        {
            var list = samples.ToList();
            if (list.Count < 2) return 0;
            double mean = list.Average();
            double sumSq = 0;
            foreach (int v in list)
            {
                double d = v - mean;
                sumSq += d * d;
            }
            return (int)Math.Round(Math.Sqrt(sumSq / list.Count));
        }

        public static async Task<List<TraceHopEntry>> TracePathAsync(string targetHost, int maxHops = 8)
        {
            string host = string.IsNullOrWhiteSpace(targetHost) ? "1.1.1.1" : targetHost.Trim();
            maxHops = Math.Clamp(maxHops, 2, 16);
            var tasks = new List<Task<TraceHopEntry>>(maxHops);
            for (int ttl = 1; ttl <= maxHops; ttl++)
            {
                int hop = ttl;
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        using var ping = new Ping();
                        var opts = new PingOptions(hop, true);
                        var sw = Stopwatch.StartNew();
                        var reply = await ping.SendPingAsync(host, 1200, new byte[32], opts).ConfigureAwait(false);
                        sw.Stop();
                        if (reply.Status == IPStatus.TtlExpired || reply.Status == IPStatus.Success)
                        {
                            int ms = (int)Math.Max(1, reply.Status == IPStatus.Success ? reply.RoundtripTime : sw.ElapsedMilliseconds);
                            return new TraceHopEntry
                            {
                                HopNumber = hop,
                                IpAddress = reply.Address?.ToString() ?? "*",
                                LatencyMs = ms,
                                Responded = true
                            };
                        }
                    }
                    catch { }
                    return new TraceHopEntry { HopNumber = hop, IpAddress = "*", LatencyMs = 0, Responded = false };
                }));
            }

            var results = await Task.WhenAll(tasks).ConfigureAwait(false);
            var list = new List<TraceHopEntry>();
            foreach (var r in results.OrderBy(x => x.HopNumber))
            {
                list.Add(r);
                if (r.Responded && string.Equals(r.IpAddress, host, StringComparison.OrdinalIgnoreCase)) break;
            }
            return list;
        }

        internal static int ComputeJitter(IEnumerable<int> samples)
        {
            var list = samples.ToList();
            if (list.Count < 2) return 0;

            double sumDiff = 0;
            for (int i = 1; i < list.Count; i++)
            {
                sumDiff += Math.Abs(list[i] - list[i - 1]);
            }

            return (int)Math.Round(sumDiff / (list.Count - 1));
        }

        public static async Task<MultiHopPingResult> ProbeMultiHopAsync(string targetHost)
        {
            string host = string.IsNullOrWhiteSpace(targetHost) ? "1.1.1.1" : targetHost.Trim();

            async Task<(string Ip, int Ms)> ProbeHop(int ttl)
            {
                try
                {
                    using var ping = new Ping();
                    var opts = new PingOptions(ttl, true);
                    var sw = Stopwatch.StartNew();
                    var reply = await ping.SendPingAsync(host, 1200, new byte[32], opts).ConfigureAwait(false);
                    sw.Stop();
                    if (reply.Status == IPStatus.TtlExpired || reply.Status == IPStatus.Success)
                    {
                        int ms = (int)Math.Max(1, reply.Status == IPStatus.Success ? reply.RoundtripTime : sw.ElapsedMilliseconds);
                        return (reply.Address?.ToString() ?? "*", ms);
                    }
                }
                catch { }
                return ("*", 0);
            }

            var t1 = ProbeHop(1);
            var t2 = ProbeHop(2);
            var t3 = ProbeHop(64);
            await Task.WhenAll(t1, t2, t3).ConfigureAwait(false);

            var r1 = t1.Result;
            var r2 = t2.Result;
            var r3 = t3.Result;

            string verdict = ClassifyHopLatency(r1.Ms, r2.Ms, r3.Ms);
            return new MultiHopPingResult
            {
                RouterHopIp = r1.Ip,
                RouterHopMs = r1.Ms,
                IspHopIp = r2.Ip,
                IspHopMs = r2.Ms,
                TargetIp = r3.Ip == "*" ? host : r3.Ip,
                TargetMs = r3.Ms,
                Verdict = verdict
            };
        }

        internal static string ClassifyHopLatency(int routerMs, int ispMs, int targetMs)
        {
            if (routerMs > 20) return $"High local router/Wi-Fi lag ({routerMs} ms at Hop 1). Move closer to router or use Ethernet.";
            if (ispMs > 45 && routerMs <= 15) return $"ISP first-hop congestion ({ispMs} ms at Hop 2).";
            if (targetMs > 100 && ispMs > 0 && ispMs < 40) return $"Remote game/target server distance or backbone lag ({targetMs} ms).";
            return $"Healthy path (Router {routerMs} ms · ISP {ispMs} ms · Target {targetMs} ms).";
        }

        public static WifiStatusInfo ReadWifiStatus()
        {
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = "wlan show interfaces",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                if (proc == null) return new WifiStatusInfo();
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(3000);
                return ParseWlanOutput(output);
            }
            catch
            {
                return new WifiStatusInfo();
            }
        }

        internal static WifiStatusInfo ParseWlanOutput(string output)
        {
            if (string.IsNullOrWhiteSpace(output)) return new WifiStatusInfo();

            string iface = "";
            string state = "";
            string ssid = "";
            int signal = 0;
            string radio = "";
            string channel = "";
            string rx = "";
            string tx = "";

            foreach (string raw in output.Split('\n'))
            {
                int colon = raw.IndexOf(':');
                if (colon <= 0) continue;
                string key = raw[..colon].Trim();
                string val = raw[(colon + 1)..].Trim();

                if (key.Equals("Name", StringComparison.OrdinalIgnoreCase)) iface = val;
                else if (key.Equals("State", StringComparison.OrdinalIgnoreCase)) state = val;
                else if (key.Equals("SSID", StringComparison.OrdinalIgnoreCase)) ssid = val;
                else if (key.Equals("Radio type", StringComparison.OrdinalIgnoreCase)) radio = val;
                else if (key.Equals("Channel", StringComparison.OrdinalIgnoreCase)) channel = val;
                else if (key.StartsWith("Receive rate", StringComparison.OrdinalIgnoreCase)) rx = val;
                else if (key.StartsWith("Transmit rate", StringComparison.OrdinalIgnoreCase)) tx = val;
                else if (key.Equals("Signal", StringComparison.OrdinalIgnoreCase))
                {
                    string num = val.TrimEnd('%', ' ');
                    int.TryParse(num, out signal);
                }
            }

            return new WifiStatusInfo
            {
                IsConnected = state.Equals("connected", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(ssid),
                InterfaceName = iface,
                Ssid = ssid,
                SignalPercent = signal,
                RadioType = radio,
                Channel = channel,
                ReceiveRateMbps = rx,
                TransmitRateMbps = tx
            };
        }

        public static List<WifiBssEntry> ScanNearbyBssids()
        {
            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = "wlan show networks mode=bssid",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                if (proc == null) return new List<WifiBssEntry>();
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(3500);
                return ParseWlanBssOutput(output);
            }
            catch
            {
                return new List<WifiBssEntry>();
            }
        }

        internal static List<WifiBssEntry> ParseWlanBssOutput(string output)
        {
            var list = new List<WifiBssEntry>();
            if (string.IsNullOrWhiteSpace(output)) return list;

            string curSsid = "";
            string curBssid = "";
            int curSig = 0;
            int curChan = 0;

            void Flush()
            {
                if (!string.IsNullOrEmpty(curBssid) && curChan > 0)
                {
                    string band = curChan <= 14 ? "2.4 GHz" : curChan <= 177 ? "5 GHz" : "6 GHz";
                    int rssi = -100 + Math.Clamp(curSig, 0, 100) / 2;
                    list.Add(new WifiBssEntry
                    {
                        Ssid = string.IsNullOrEmpty(curSsid) ? "(Hidden)" : curSsid,
                        Bssid = curBssid,
                        SignalPercent = curSig,
                        RssiDbm = rssi,
                        Channel = curChan,
                        Band = band
                    });
                }
                curBssid = "";
                curSig = 0;
                curChan = 0;
            }

            foreach (string raw in output.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("SSID ", StringComparison.OrdinalIgnoreCase))
                {
                    Flush();
                    int c = line.IndexOf(':');
                    curSsid = c > 0 ? line[(c + 1)..].Trim() : "";
                }
                else if (line.StartsWith("BSSID ", StringComparison.OrdinalIgnoreCase))
                {
                    Flush();
                    int c = line.IndexOf(':');
                    curBssid = c > 0 ? line[(c + 1)..].Trim() : "";
                }
                else if (line.StartsWith("Signal", StringComparison.OrdinalIgnoreCase))
                {
                    int c = line.IndexOf(':');
                    if (c > 0) int.TryParse(line[(c + 1)..].Trim().TrimEnd('%'), out curSig);
                }
                else if (line.StartsWith("Channel", StringComparison.OrdinalIgnoreCase))
                {
                    int c = line.IndexOf(':');
                    if (c > 0) int.TryParse(line[(c + 1)..].Trim(), out curChan);
                }
            }
            Flush();
            return list;
        }

        public static List<WifiChannelScore> ScoreWifiChannels(
            IReadOnlyList<WifiBssEntry> bssList,
            string band,
            int currentChannel = 0)
        {
            int[] channels = band switch
            {
                "5 GHz" => new[] { 36, 40, 44, 48, 52, 56, 60, 64, 100, 104, 108, 112, 116, 132, 136, 140, 149, 153, 157, 161, 165 },
                "6 GHz" => new[] { 1, 5, 9, 13, 17, 21, 33, 37, 49, 53 },
                _ => new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 }
            };

            var rawScores = new List<(int Chan, int Count, int PeakSig, int Score)>();
            foreach (int ch in channels)
            {
                int direct = 0;
                int overlapScore = 0;
                int peakSig = 0;
                foreach (var ap in bssList.Where(b => b.Band == band))
                {
                    int dist = Math.Abs(ap.Channel - ch);
                    if (dist == 0)
                    {
                        direct++;
                        overlapScore += 40 + ap.SignalPercent;
                        peakSig = Math.Max(peakSig, ap.SignalPercent);
                    }
                    else if (band == "2.4 GHz" && dist <= 2)
                    {
                        overlapScore += (3 - dist) * (15 + ap.SignalPercent / 3);
                    }
                }
                rawScores.Add((ch, direct, peakSig, overlapScore));
            }

            // On 2.4 GHz prefer standard non-overlapping channels (1, 6, 11) when tied
            int minScore = rawScores.Min(s => s.Score);
            int recChan = band == "2.4 GHz"
                ? rawScores.Where(s => s.Chan is 1 or 6 or 11).OrderBy(s => s.Score).First().Chan
                : rawScores.OrderBy(s => s.Score).First().Chan;

            if (rawScores.Where(s => s.Score == minScore).Any(s => band != "2.4 GHz" && s.Chan == currentChannel))
            {
                recChan = currentChannel;
            }

            return rawScores.Select(s => new WifiChannelScore
            {
                Band = band,
                Channel = s.Chan,
                NetworkCount = s.Count,
                PeakSignalPercent = s.PeakSig,
                CrowdingScore = s.Score,
                IsRecommended = s.Chan == recChan,
                IsCurrent = s.Chan == currentChannel
            }).ToList();
        }

        public static IReadOnlyList<(string Region, string Name, string Host)> GameServerTargets { get; } = new[]
        {
            ("EU West", "Valve / EU Frankfurt", "155.133.248.34"),
            ("EU North", "Valve / EU Stockholm", "155.133.252.34"),
            ("Middle East", "Middle East / Dubai", "155.133.235.34"),
            ("US East", "North America East", "208.78.164.34"),
            ("Asia", "Singapore / Asia", "103.10.124.34"),
            ("Anycast", "Cloudflare Edge (1.1.1.1)", "1.1.1.1"),
            ("Anycast", "Google Edge (8.8.8.8)", "8.8.8.8"),
            ("Anycast", "Discord / Quad9 (9.9.9.9)", "9.9.9.9")
        };

        public static async Task<List<GameServerPingEntry>> ProbeGameMatrixAsync()
        {
            var tasks = GameServerTargets.Select(async t =>
            {
                var rtts = new List<int>(3);
                using var ping = new Ping();
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        var reply = await ping.SendPingAsync(t.Host, 1200).ConfigureAwait(false);
                        if (reply.Status == IPStatus.Success) rtts.Add((int)reply.RoundtripTime);
                    }
                    catch { }
                }

                return new GameServerPingEntry
                {
                    Region = t.Region,
                    Name = t.Name,
                    Host = t.Host,
                    Reachable = rtts.Count > 0,
                    LatencyMs = rtts.Count > 0 ? (int)Math.Round(rtts.Average()) : 0
                };
            });

            var results = await Task.WhenAll(tasks).ConfigureAwait(false);
            return results
                .OrderByDescending(r => r.Reachable)
                .ThenBy(r => r.LatencyMs)
                .ToList();
        }

        public static async Task<List<VisualTraceHopEntry>> RunVisualTracerouteAsync(string targetHost, int maxHops = 18)
        {
            string host = string.IsNullOrWhiteSpace(targetHost) ? "1.1.1.1" : targetHost.Trim();
            string tracertOut = await Task.Run(() =>
            {
                try
                {
                    using var p = Process.Start(new ProcessStartInfo("tracert", $"-d -w 400 -h {Math.Clamp(maxHops, 4, 30)} {host}")
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    });
                    if (p == null) return "";
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(14000);
                    return o;
                }
                catch { return ""; }
            }).ConfigureAwait(false);

            var hops = ParseTracertHops(tracertOut);
            var probeTasks = hops.Select(async h =>
            {
                if (h.IpAddress == "*" || !System.Net.IPAddress.TryParse(h.IpAddress, out _))
                {
                    return new VisualTraceHopEntry
                    {
                        HopNumber = h.HopNumber,
                        IpAddress = "*",
                        LossPercent = 100
                    };
                }

                var rtts = new List<int>(5);
                int lost = 0;
                using var ping = new Ping();
                for (int i = 0; i < 5; i++)
                {
                    try
                    {
                        var r = await ping.SendPingAsync(h.IpAddress, 900).ConfigureAwait(false);
                        if (r.Status == IPStatus.Success) rtts.Add((int)r.RoundtripTime);
                        else lost++;
                    }
                    catch { lost++; }
                }

                return new VisualTraceHopEntry
                {
                    HopNumber = h.HopNumber,
                    IpAddress = h.IpAddress,
                    HostName = NetworkMonitorService.GetCachedReverseDns(h.IpAddress),
                    MinMs = rtts.Count > 0 ? rtts.Min() : 0,
                    AvgMs = rtts.Count > 0 ? (int)Math.Round(rtts.Average()) : 0,
                    MaxMs = rtts.Count > 0 ? rtts.Max() : 0,
                    LossPercent = (int)Math.Round((lost / 5.0) * 100.0)
                };
            });

            var finalHops = await Task.WhenAll(probeTasks).ConfigureAwait(false);
            return finalHops.OrderBy(x => x.HopNumber).ToList();
        }

        internal static List<TraceHopEntry> ParseTracertHops(string tracertOutput)
        {
            var hops = new List<TraceHopEntry>();
            if (string.IsNullOrWhiteSpace(tracertOutput)) return hops;

            foreach (string raw in tracertOutput.Split('\n'))
            {
                string line = raw.Trim();
                var tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 4 || !int.TryParse(tokens[0], out int hopNum) || hopNum <= 0) continue;

                string foundIp = tokens.Skip(1)
                    .Select(t => t.Trim('[', ']'))
                    .FirstOrDefault(t => (t.Contains('.') || t.Contains(':')) && System.Net.IPAddress.TryParse(t, out _)) ?? "*";
                int firstMs = 0;
                foreach (string tok in tokens)
                {
                    if (tok.EndsWith("ms", StringComparison.OrdinalIgnoreCase) && int.TryParse(tok[..^2].TrimStart('<'), out int ms))
                    {
                        firstMs = Math.Max(1, ms);
                        break;
                    }
                }
                hops.Add(new TraceHopEntry
                {
                    HopNumber = hopNum,
                    IpAddress = foundIp,
                    LatencyMs = firstMs,
                    Responded = foundIp != "*"
                });
            }
            return hops;
        }

        public static async Task<DualStackTestResult> RunDualStackTestAsync()
        {
            static async Task<(bool Ok, int Ms)> ProbeOne(string ip)
            {
                try
                {
                    using var p = new Ping();
                    var r = await p.SendPingAsync(ip, 1500).ConfigureAwait(false);
                    return r.Status == IPStatus.Success ? (true, (int)r.RoundtripTime) : (false, 0);
                }
                catch { return (false, 0); }
            }

            var v4Task = ProbeOne("1.1.1.1");
            var v6Task = ProbeOne("2606:4700:4700::1111");
            var port53Task = Task.Run(() =>
            {
                try
                {
                    using var p = Process.Start(new ProcessStartInfo("nslookup", "whoami.akamai.net 1.1.1.1")
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    });
                    if (p == null) return false;
                    string outText = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3500);
                    var res = DnsService.ParseNslookupWhoami(outText, "1.1.1.1");
                    return res.IsLeakingToIsp;
                }
                catch { return false; }
            });

            await Task.WhenAll(v4Task, v6Task, port53Task).ConfigureAwait(false);
            var v4 = v4Task.Result;
            var v6 = v6Task.Result;
            bool hijacked = port53Task.Result;

            string v4Text = v4.Ok ? $"IPv4: {v4.Ms} ms" : "IPv4: Timeout";
            string v6Text = v6.Ok ? $"IPv6: {v6.Ms} ms" : "IPv6: Disabled/Timeout";
            string hijackText = hijacked ? "⚠ Port 53 Hijacked!" : "Port 53 Clean";
            return new DualStackTestResult
            {
                Ipv4Reachable = v4.Ok,
                Ipv4Ms = v4.Ms,
                Ipv6Reachable = v6.Ok,
                Ipv6Ms = v6.Ms,
                Port53Hijacked = hijacked,
                Summary = $"{v4Text} · {v6Text} · {hijackText}"
            };
        }
    }
}
