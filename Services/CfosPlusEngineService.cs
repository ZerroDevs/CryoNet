using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public enum PacketQueueTier
    {
        High,
        Normal,
        Low
    }

    public sealed class QueueDistributionSnapshot
    {
        public int HighPct { get; init; }
        public int NormalPct { get; init; }
        public int LowPct { get; init; }
        public int HighSockets { get; init; }
        public int NormalSockets { get; init; }
        public int LowSockets { get; init; }
    }

    public sealed class LatencyDiagnosisResult
    {
        public string Grade { get; init; } = "A+";
        public string GradeLabel { get; init; } = "A+ Gaming Ready";
        public string DiagnosisText { get; init; } = "Connection clean — low latency & zero bloat";
        public AppNetworkEntry? SuspectApp { get; init; }
    }

    public sealed class EndpointProbeResult
    {
        public string IpAddress { get; init; } = "";
        public int AvgMs { get; init; }
        public int JitterMs { get; init; }
        public int LossPct { get; init; }
        public string GeoBadge { get; init; } = "";
        public string Summary => LossPct >= 100
            ? $"{IpAddress} ({GeoBadge}) · Timeout (100% loss)"
            : $"{IpAddress} ({GeoBadge}) · RTT {AvgMs} ms · Jitter {JitterMs} ms · Loss {LossPct}%";
    }

    public sealed class CfosPlusEngineService
    {
        private DateTime _lastBloatTriggerUtc = DateTime.MinValue;
        private bool _nightlyActive;
        private ShapingProfile _preNightProfile = ShapingProfile.Balanced;
        private readonly Dictionary<string, (Queue<double> Down, Queue<double> Up, long SessionBytes)> _appHistory = new(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<(bool Reachable, int JitterMs)> _pingWindow = new();
        private readonly object _telemetryLock = new();

        public bool IsBufferbloatCeilingActive { get; private set; }
        public int ActiveCeilingKbps { get; private set; }

        public static PacketQueueTier ClassifySocketTier(string appName, string protocol, int remotePort)
        {
            string app = (appName ?? "").Trim().ToLowerInvariant();
            string proto = (protocol ?? "").Trim().ToUpperInvariant();

            if (remotePort is 53 or 123 or >= 3478 and <= 3497 ||
                app is "discord" or "teamspeak" or "ts3client_win64" or "zoom" or "cs2" or "valorant" or "fortniteclient-win64-shipping")
            {
                return PacketQueueTier.High;
            }
            if (proto == "UDP" && remotePort != 443 && remotePort > 1024 && remotePort < 65000 &&
                !app.Contains("torrent") && !app.Contains("steam"))
            {
                return PacketQueueTier.High;
            }
            if (app.Contains("torrent") || app is "steam" or "onedrive" or "epicgameslauncher" or "battlenet" or "deliveryoptimization" ||
                remotePort is >= 6881 and <= 6999)
            {
                return PacketQueueTier.Low;
            }
            return PacketQueueTier.Normal;
        }

        public static QueueDistributionSnapshot ComputeQueueDistribution(IReadOnlyList<AppNetworkEntry> apps)
        {
            int hi = 0, norm = 0, lo = 0;
            foreach (var a in apps)
            {
                if (a.Connections != null && a.Connections.Count > 0)
                {
                    foreach (var c in a.Connections)
                    {
                        switch (ClassifySocketTier(a.AppName, c.Protocol, c.RemotePort))
                        {
                            case PacketQueueTier.High: hi++; break;
                            case PacketQueueTier.Low: lo++; break;
                            default: norm++; break;
                        }
                    }
                }
                else
                {
                    var tier = ClassifySocketTier(a.AppName, "TCP", 443);
                    int cnt = Math.Max(1, a.TotalSockets);
                    if (tier == PacketQueueTier.High) hi += cnt;
                    else if (tier == PacketQueueTier.Low) lo += cnt;
                    else norm += cnt;
                }
            }
            int total = Math.Max(1, hi + norm + lo);
            int hiPct = (int)Math.Round(hi * 100.0 / total);
            int loPct = (int)Math.Round(lo * 100.0 / total);
            int normPct = Math.Max(0, 100 - hiPct - loPct);
            return new QueueDistributionSnapshot
            {
                HighPct = hiPct,
                NormalPct = normPct,
                LowPct = loPct,
                HighSockets = hi,
                NormalSockets = norm,
                LowSockets = lo
            };
        }

        public (bool Changed, int CeilingKbps) EvaluateBufferbloat(
            NetSettings settings,
            int idlePingMs,
            int livePingMs,
            double dlBps,
            double ulBps,
            DateTime nowUtc)
        {
            if (!settings.AdaptiveBufferbloatEnabled || settings.CalibratedDownloadKbps <= 0)
            {
                if (IsBufferbloatCeilingActive)
                {
                    IsBufferbloatCeilingActive = false;
                    ActiveCeilingKbps = 0;
                    return (true, 0);
                }
                return (false, 0);
            }

            bool heavyTraffic = dlBps + ulBps > 512 * 1024;
            int baseline = idlePingMs > 0 ? idlePingMs : 20;
            bool bloatSpike = heavyTraffic && livePingMs > 0 && (livePingMs - baseline) > 25;

            if (bloatSpike)
            {
                _lastBloatTriggerUtc = nowUtc;
                int cap = Math.Max(256, (int)Math.Round(settings.CalibratedDownloadKbps * 0.88));
                if (!IsBufferbloatCeilingActive || ActiveCeilingKbps != cap)
                {
                    IsBufferbloatCeilingActive = true;
                    ActiveCeilingKbps = cap;
                    return (true, cap);
                }
                return (false, cap);
            }

            if (IsBufferbloatCeilingActive && (nowUtc - _lastBloatTriggerUtc).TotalSeconds >= 12)
            {
                IsBufferbloatCeilingActive = false;
                ActiveCeilingKbps = 0;
                return (true, 0);
            }

            return (false, ActiveCeilingKbps);
        }

        public static LatencyDiagnosisResult DiagnoseLatencyAndGrade(
            int idlePingMs,
            int livePingMs,
            int jitterMs,
            int lossPct,
            WatchdogState wdState,
            int gatewayPingMs,
            IReadOnlyList<AppNetworkEntry> apps)
        {
            int baseline = idlePingMs > 0 ? idlePingMs : 22;
            int delta = livePingMs > 0 ? Math.Max(0, livePingMs - baseline) : 0;
            if (lossPct >= 5) delta = Math.Max(delta, 160);
            else if (jitterMs >= 20) delta = Math.Max(delta, 40);

            string grade = LineCalibrationService.GradeBufferbloat(delta);
            string gradeLabel = grade switch
            {
                "A+" => "A+ Gaming Ready",
                "A" => "A Low Latency",
                "B" => "B Mild Bloat",
                "C" => "C Moderate Lag",
                "D" => "D Saturated",
                _ => "F Severe Lag / Loss"
            };

            var topHog = apps
                .Where(a => !string.IsNullOrWhiteSpace(a.ExePath) && a.TotalBytesPerSec > 256 * 1024)
                .OrderByDescending(a => a.TotalBytesPerSec)
                .FirstOrDefault();

            string diag;
            if (wdState == WatchdogState.LocalRouterLag)
            {
                diag = $"Local Wi-Fi / Router Hop 1 lag ({gatewayPingMs} ms) — move closer or use Ethernet";
            }
            else if (topHog != null && delta > 20)
            {
                diag = $"Lag likely from {topHog.AppName} ({NetworkMonitorService.FormatSpeed(topHog.TotalBytesPerSec, RateUnitMode.Auto)})";
            }
            else if (wdState == WatchdogState.IspUpstreamIssue)
            {
                diag = $"ISP upstream spike (Router {gatewayPingMs} ms healthy · WAN {(livePingMs > 0 ? $"{livePingMs} ms" : "Timeout")})";
            }
            else if (delta <= 15 && lossPct == 0)
            {
                diag = "Connection clean — low latency & zero bufferbloat";
            }
            else
            {
                diag = $"Ping +{delta} ms above baseline · Jitter {jitterMs} ms";
            }

            return new LatencyDiagnosisResult
            {
                Grade = grade,
                GradeLabel = gradeLabel,
                DiagnosisText = diag,
                SuspectApp = topHog
            };
        }

        public static int GetRecommendedMtu(string medium) => (medium ?? "Auto").Trim().ToLowerInvariant() switch
        {
            "pppoe" => 1492,
            "5g" or "vpn" or "lte" => 1420,
            _ => 1500
        };

        public static async Task<int> DiscoverPathMtuAsync(string targetHost = "1.1.1.1")
        {
            string host = string.IsNullOrWhiteSpace(targetHost) ? "1.1.1.1" : targetHost.Trim();
            return await Task.Run(() =>
            {
                int low = 1200, high = 1472, bestPayload = 1464;
                while (low <= high)
                {
                    int mid = (low + high) / 2;
                    bool ok = TryNoFragmentPing(host, mid);
                    if (ok)
                    {
                        bestPayload = mid;
                        low = mid + 4;
                    }
                    else
                    {
                        high = mid - 4;
                    }
                }
                return bestPayload + 28;
            });
        }

        private static bool TryNoFragmentPing(string host, int payloadBytes)
        {
            try
            {
                using var p = new Ping();
                var buf = new byte[payloadBytes];
                var opts = new PingOptions(64, dontFragment: true);
                var reply = p.Send(host, 900, buf, opts);
                return reply?.Status == IPStatus.Success;
            }
            catch { return false; }
        }

        public static async Task<EndpointProbeResult> ProbeEndpointAsync(string ipAddress)
        {
            string ip = (ipAddress ?? "").Trim();
            string geo = GeoAsnService.ResolveBadge(ip, NetZone.Internet);
            return await Task.Run(() =>
            {
                var rtts = new List<int>();
                int sent = 5, lost = 0;
                using var p = new Ping();
                for (int i = 0; i < sent; i++)
                {
                    try
                    {
                        var r = p.Send(ip, 1000);
                        if (r?.Status == IPStatus.Success) rtts.Add((int)r.RoundtripTime);
                        else lost++;
                    }
                    catch { lost++; }
                }
                int avg = rtts.Count > 0 ? (int)Math.Round(rtts.Average()) : 0;
                int jitter = rtts.Count > 1 ? (int)Math.Round(rtts.Zip(rtts.Skip(1), (a, b) => Math.Abs(a - b)).Average()) : 0;
                return new EndpointProbeResult
                {
                    IpAddress = ip,
                    AvgMs = avg,
                    JitterMs = jitter,
                    LossPct = (int)Math.Round(lost * 100.0 / sent),
                    GeoBadge = geo
                };
            });
        }

        public sealed class GamingRegionTarget
        {
            public string RegionName { get; init; } = "";
            public string ProbeHost { get; init; } = "";
            public int PingMs { get; set; }
            public bool Reachable { get; set; }
            public string Severity { get; set; } = "Good";
            public string StatusLabel => Reachable ? $"{RegionName}: {PingMs} ms" : $"{RegionName}: Timeout";
        }

        public static IReadOnlyList<(string RegionName, string ProbeHost)> GamingRegions { get; } = new[]
        {
            ("EU West", "1.1.1.1"),
            ("EU Central", "9.9.9.9"),
            ("US East", "208.67.222.222"),
            ("Middle East", "8.8.4.4"),
            ("Asia", "8.8.8.8")
        };

        public static string ClassifyRegionSeverity(int pingMs, bool ok)
        {
            if (!ok || pingMs <= 0) return "High";
            if (pingMs < 50) return "Good";
            if (pingMs < 110) return "Warn";
            return "High";
        }

        public static async Task<List<GamingRegionTarget>> ProbeGamingRegionsAsync()
        {
            var tasks = GamingRegions.Select(async r =>
            {
                int rtt = 0;
                bool ok = false;
                await Task.Run(() =>
                {
                    try
                    {
                        using var p = new Ping();
                        var rep = p.Send(r.ProbeHost, 1200);
                        if (rep?.Status == IPStatus.Success)
                        {
                            rtt = (int)rep.RoundtripTime;
                            ok = true;
                        }
                    }
                    catch { }
                });
                return new GamingRegionTarget
                {
                    RegionName = r.RegionName,
                    ProbeHost = r.ProbeHost,
                    PingMs = rtt,
                    Reachable = ok,
                    Severity = ClassifyRegionSeverity(rtt, ok)
                };
            });
            return (await Task.WhenAll(tasks)).ToList();
        }

        public static string FormatAutopilotGainSummary(int beforeLoadedMs, int afterLoadedMs, string beforeGrade, string afterGrade)
        {
            if (beforeLoadedMs <= 0 && afterLoadedMs <= 0)
                return $"Grade {afterGrade} · Autopilot tuned";
            if (beforeLoadedMs > 0 && afterLoadedMs > 0 && afterLoadedMs < beforeLoadedMs)
            {
                int pct = (int)Math.Round((beforeLoadedMs - afterLoadedMs) * 100.0 / beforeLoadedMs);
                return $"Loaded Ping: {beforeLoadedMs} ms -> {afterLoadedMs} ms (-{pct}%) · Grade {beforeGrade} -> {afterGrade}";
            }
            return $"Loaded Ping: {afterLoadedMs} ms · Grade {afterGrade}";
        }

        public void RecordAppBandwidthSamples(IReadOnlyList<AppNetworkEntry> apps)
        {
            lock (_telemetryLock)
            {
                foreach (var app in apps)
                {
                    if (string.IsNullOrWhiteSpace(app.ExePath)) continue;
                    if (!_appHistory.TryGetValue(app.ExePath, out var entry))
                    {
                        entry = (new Queue<double>(), new Queue<double>(), 0L);
                    }
                    entry.Down.Enqueue(app.DownloadBytesPerSec);
                    entry.Up.Enqueue(app.UploadBytesPerSec);
                    while (entry.Down.Count > 60) entry.Down.Dequeue();
                    while (entry.Up.Count > 60) entry.Up.Dequeue();
                    entry.SessionBytes += (long)Math.Max(0, app.TotalBytesPerSec);
                    _appHistory[app.ExePath] = entry;
                }
            }
        }

        public (double[] DownHistory, double[] UpHistory, long SessionBytes) GetAppHistory(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return (Array.Empty<double>(), Array.Empty<double>(), 0L);
            lock (_telemetryLock)
            {
                if (_appHistory.TryGetValue(exePath, out var entry))
                {
                    return (entry.Down.ToArray(), entry.Up.ToArray(), entry.SessionBytes);
                }
            }
            return (Array.Empty<double>(), Array.Empty<double>(), 0L);
        }

        public void RecordPingWindowSample(bool reachable, int jitterMs)
        {
            lock (_telemetryLock)
            {
                _pingWindow.Enqueue((reachable, Math.Max(0, jitterMs)));
                while (_pingWindow.Count > 60) _pingWindow.Dequeue();
            }
        }

        public (int LossPct, int PeakJitterMs, bool AlertActive) GetLossAndJitterWindow()
        {
            lock (_telemetryLock)
            {
                if (_pingWindow.Count == 0) return (0, 0, false);
                int lost = _pingWindow.Count(x => !x.Reachable);
                int lossPct = (int)Math.Round(lost * 100.0 / _pingWindow.Count);
                int peakJitter = _pingWindow.Max(x => x.JitterMs);
                return (lossPct, peakJitter, lossPct >= 2 || peakJitter >= 35);
            }
        }

        public static bool IsNightlyOffPeakWindow(DateTime localNow, int startHour = 1, int endHour = 7)
        {
            int h = localNow.Hour;
            int s = Math.Clamp(startHour, 0, 23);
            int e = Math.Clamp(endHour, 0, 23);
            if (s == e) return false;
            return s < e ? (h >= s && h < e) : (h >= s || h < e);
        }

        public (bool Changed, ShapingProfile TargetProfile) EvaluateNightlyMaxDl(NetSettings settings, DateTime localNow)
        {
            if (!settings.NightlyMaxDlEnabled)
            {
                if (_nightlyActive)
                {
                    _nightlyActive = false;
                    return (true, _preNightProfile);
                }
                return (false, settings.ActiveShapingProfile);
            }

            bool inWindow = IsNightlyOffPeakWindow(localNow, settings.NightlyMaxDlStartHour, settings.NightlyMaxDlEndHour);
            if (inWindow && !_nightlyActive)
            {
                _preNightProfile = settings.ActiveShapingProfile;
                _nightlyActive = true;
                return (true, ShapingProfile.MaxDownload);
            }
            if (!inWindow && _nightlyActive)
            {
                _nightlyActive = false;
                return (true, _preNightProfile);
            }
            return (false, settings.ActiveShapingProfile);
        }
    }
}
