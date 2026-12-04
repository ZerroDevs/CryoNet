using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class PingAndWifiService
    {
        private readonly Queue<int> _samples = new();
        private int _sent;
        private int _lost;

        public async Task<(int PingMs, int JitterMs, int LossPercent, bool Reachable)> ProbePingAsync(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) host = "1.1.1.1";
            _sent++;
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(host.Trim(), 1500).ConfigureAwait(false);
                if (reply.Status == IPStatus.Success)
                {
                    int ms = (int)Math.Clamp(reply.RoundtripTime, 0, 9999);
                    _samples.Enqueue(ms);
                    while (_samples.Count > 20) _samples.Dequeue();

                    int jitter = ComputeJitter(_samples);
                    int loss = _sent > 0 ? (int)Math.Round(_lost * 100.0 / _sent) : 0;
                    return (ms, jitter, loss, true);
                }
            }
            catch
            {
            }

            _lost++;
            int failLoss = _sent > 0 ? (int)Math.Round(_lost * 100.0 / _sent) : 100;
            return (0, ComputeJitter(_samples), failLoss, false);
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
    }
}
