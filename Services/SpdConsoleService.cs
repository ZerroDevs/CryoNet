using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class SpdConsoleService
    {
        public static async Task<string> ExecuteAsync(
            string commandLine,
            NetSettings settings,
            IReadOnlyList<AppNetworkEntry> apps,
            NetworkSnapshot snap,
            Func<Task<string>>? calibrateAction = null)
        {
            string raw = (commandLine ?? "").Trim();
            if (raw.StartsWith("spd ", StringComparison.OrdinalIgnoreCase)) raw = raw[4..].Trim();
            if (string.IsNullOrEmpty(raw) || raw.Equals("help", StringComparison.OrdinalIgnoreCase) || raw == "?")
            {
                return "CryoNet spd Commands:\n" +
                       "  cons               List top active TCP/UDP v4/v6 apps & rates\n" +
                       "  pingstat           Show Ping, Jitter, Loss & Multi-Hop status\n" +
                       "  netstat            Show TCP segments, retransmits & MTU\n" +
                       "  prio <app> <tier>  Set priority (highest|high|normal|low|lowest)\n" +
                       "  mtu                Probe optimal Path MTU\n" +
                       "  trim               Force GC + Working-Set RAM trim now\n" +
                       "  flush              Flush Windows DNS Resolver cache\n" +
                       "  icsrepair          Restart Windows ICS (SharedAccess) service\n" +
                       "  calibrate          Run Bufferbloat & Line Calibration test";
            }

            string[] parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string verb = parts[0].ToLowerInvariant();

            switch (verb)
            {
                case "cons":
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"Active Apps ({apps.Count}) | ↓ {NetworkMonitorService.FormatSpeed(snap.DownloadBytesPerSec)} · ↑ {NetworkMonitorService.FormatSpeed(snap.UploadBytesPerSec)}");
                    foreach (var a in apps.Take(15))
                    {
                        sb.AppendLine($"  {a.AppName,-22} {a.RuleAction,-6} {a.Priority,-8} ↓{NetworkMonitorService.FormatSpeed(a.DownloadBytesPerSec),-10} ↑{NetworkMonitorService.FormatSpeed(a.UploadBytesPerSec),-10} {a.RemoteSample}");
                    }
                    return sb.ToString().TrimEnd();
                }

                case "pingstat":
                {
                    var hops = await PingAndWifiService.ProbeMultiHopAsync(settings.PingTarget).ConfigureAwait(false);
                    return $"Target: {settings.PingTarget} | Live: {snap.PingMs} ms · Jitter: {snap.JitterMs} ms · Loss: {snap.LossPercent}%\n" +
                           $"Hop 1 (Router): {hops.RouterHopIp} ({hops.RouterHopMs} ms) | Hop 2 (ISP): {hops.IspHopIp} ({hops.IspHopMs} ms) | Dest: {hops.TargetMs} ms\n" +
                           $"Verdict: {hops.Verdict}";
                }

                case "netstat":
                {
                    var tcp = await Task.Run(() => TcpTuningAndAdapterService.ReadTcpStackAndStats()).ConfigureAwait(false);
                    return $"AutoTuning: {tcp.AutoTuningLevel} | Congestion: {tcp.CongestionProvider} | ECN: {tcp.EcnCapability} | RSC: {tcp.RscState}\n" +
                           $"MTU: {tcp.MtuBytes} | Segments Sent: {tcp.TcpSegmentsSent} | Retransmitted: {tcp.TcpSegmentsRetransmitted} ({tcp.RetransmitPercent}%)";
                }

                case "prio" when parts.Length >= 3:
                {
                    string target = parts[1];
                    if (!Enum.TryParse<NetPriorityLevel>(parts[2], ignoreCase: true, out var level))
                        return "Unknown priority. Use: highest, high, normal, low, lowest.";

                    var match = apps.FirstOrDefault(a => a.AppName.Contains(target, StringComparison.OrdinalIgnoreCase) || a.ExePath.Contains(target, StringComparison.OrdinalIgnoreCase));
                    if (match == null) return $"No active app matching '{target}'.";

                    if (!settings.AppRules.TryGetValue(match.ExePath, out var rule))
                    {
                        rule = new AppNetworkRule { ExePath = match.ExePath, AppName = match.AppName };
                    }
                    rule.Priority = level;
                    settings.AppRules[match.ExePath] = rule;
                    SettingsService.Instance.Save(notify: false);
                    bool ok = await FirewallAndQosService.ApplyRuleAsync(rule, settings, includeQos: true).ConfigureAwait(false);
                    return ok ? $"Priority set: {match.AppName} -> {level}" : "QoS update requires elevation or failed.";
                }

                case "mtu":
                {
                    int mtu = await TcpTuningAndAdapterService.ProbePathMtuAsync(settings.PingTarget).ConfigureAwait(false);
                    return $"Probed Optimal Path MTU to {settings.PingTarget}: {mtu} bytes.";
                }

                case "trim":
                {
                    double before = MemoryTrimService.CurrentWorkingSetMb;
                    MemoryTrimService.TrimNow();
                    double after = MemoryTrimService.CurrentWorkingSetMb;
                    return $"RAM trimmed: {before} MB -> {after} MB.";
                }

                case "flush":
                {
                    bool ok = await Task.Run(DnsService.FlushDnsCache).ConfigureAwait(false);
                    return ok ? "DNS Resolver cache flushed." : "DNS flush failed.";
                }

                case "icsrepair":
                {
                    var (ok, msg) = await HotspotService.RepairIcsServiceAsync().ConfigureAwait(false);
                    return ok ? $"ICS Repaired: {msg}" : $"ICS Repair failed: {msg}";
                }

                case "calibrate":
                {
                    if (calibrateAction != null) return await calibrateAction().ConfigureAwait(false);
                    var res = await LineCalibrationService.RunCalibrationAsync(settings.PingTarget).ConfigureAwait(false);
                    return $"Download {res.DownloadMbps} Mbps · Upload {res.UploadMbps} Mbps · Idle {res.IdlePingMs} ms · Bufferbloat Grade {res.BufferbloatGrade} (+{res.BufferbloatDeltaMs} ms)";
                }

                default:
                    return $"Unknown spd command '{verb}'. Type 'help' for commands.";
            }
        }
    }
}
