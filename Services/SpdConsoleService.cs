using System;
using System.Collections.Generic;
using System.Linq;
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
            Func<Task<string>>? calibrateAction = null,
            PingStatsSnapshot? pingStats = null,
            TrafficSlotSample? slots = null,
            Action? resetPingStatsAction = null,
            Action? rulesChangedAction = null)
        {
            string raw = (commandLine ?? "").Trim();
            if (raw.StartsWith("spd ", StringComparison.OrdinalIgnoreCase)) raw = raw[4..].Trim();
            if (string.IsNullOrEmpty(raw) || raw.Equals("help", StringComparison.OrdinalIgnoreCase) || raw == "?")
            {
                return "CryoNet spd Commands:\n" +
                       "  cons                      List top active TCP/UDP v4/v6 apps & rates\n" +
                       "  pingstat [-clear]         Ping RTT, Variance, Outage histogram & Multi-Hop\n" +
                       "  slots | classes           Show L7 traffic slot breakdown & top apps\n" +
                       "  filter [add|clear]        List, add, or clear firewall/QoS filter rules\n" +
                       "  budget                    Show active data & time budgets\n" +
                       "  profile <name>            Set profile (balanced|gaming|streaming|download)\n" +
                       "  trace [host]              Multi-hop path latency (TTL 1..8)\n" +
                       "  ip                        Show active adapter IPv4/IPv6/Gateway/DNS/MTU\n" +
                       "  netstat                   Show TCP segments, retransmits & MTU\n" +
                       "  prio <app> <tier>         Set priority (highest|high|normal|low|lowest)\n" +
                       "  mtu                       Probe optimal Path MTU\n" +
                       "  trim                      Force GC + Working-Set RAM trim now\n" +
                       "  flush                     Flush Windows DNS Resolver cache\n" +
                       "  icsrepair                 Restart Windows ICS (SharedAccess) service\n" +
                       "  calibrate                 Run Bufferbloat & Line Calibration test";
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
                    if (parts.Length >= 2 && parts[1].Equals("-clear", StringComparison.OrdinalIgnoreCase))
                    {
                        resetPingStatsAction?.Invoke();
                        return "Ping statistics & outage counters cleared.";
                    }

                    var hops = await PingAndWifiService.ProbeMultiHopAsync(settings.PingTarget).ConfigureAwait(false);
                    var sb = new StringBuilder();
                    sb.AppendLine($"Target: {settings.PingTarget} | Live: {snap.PingMs} ms · Jitter: {snap.JitterMs} ms · Loss: {snap.LossPercent}%");
                    if (pingStats != null && pingStats.Sent > 0)
                    {
                        sb.AppendLine($"Stats: Sent {pingStats.Sent} · Recv {pingStats.Received} ({pingStats.ReplyPercent}% reply) · Min/Avg/P95/Max: {pingStats.MinMs}/{pingStats.AvgMs}/{pingStats.P95Ms}/{pingStats.MaxMs} ms · Variance: {pingStats.VarianceMs} ms");
                        sb.AppendLine($"Outages: 1x={pingStats.Outages1} · 2-4x={pingStats.Outages2To4} · 5+={pingStats.Outages5Plus} · Longest Streak={pingStats.LongestOutageStreak}");
                    }
                    sb.AppendLine($"Hop 1 (Router): {hops.RouterHopIp} ({hops.RouterHopMs} ms) | Hop 2 (ISP): {hops.IspHopIp} ({hops.IspHopMs} ms) | Dest: {hops.TargetMs} ms");
                    sb.Append($"Verdict: {hops.Verdict}");
                    return sb.ToString();
                }

                case "slots":
                case "classes":
                {
                    var sl = slots ?? TrafficAnalysisSlotService.ComputeSnapshot(apps);
                    if (sl.TotalBps <= 0) return "No active traffic in slots right now.";
                    double t = sl.TotalBps;
                    return $"Traffic Analysis Slots (Total {NetworkMonitorService.FormatSpeed(t)}):\n" +
                           $"  Gaming:        {sl.GamingBps * 100 / t,5:0.0}%  {NetworkMonitorService.FormatSpeed(sl.GamingBps),-11} {sl.TopGamingApp}\n" +
                           $"  VoIP / Calls:  {sl.VoipBps * 100 / t,5:0.0}%  {NetworkMonitorService.FormatSpeed(sl.VoipBps),-11} {sl.TopVoipApp}\n" +
                           $"  Streaming:     {sl.StreamingBps * 100 / t,5:0.0}%  {NetworkMonitorService.FormatSpeed(sl.StreamingBps),-11} {sl.TopStreamingApp}\n" +
                           $"  Browser:       {sl.BrowserBps * 100 / t,5:0.0}%  {NetworkMonitorService.FormatSpeed(sl.BrowserBps),-11} {sl.TopBrowserApp}\n" +
                           $"  Cloud/Updates: {sl.CloudUpdatesBps * 100 / t,5:0.0}%  {NetworkMonitorService.FormatSpeed(sl.CloudUpdatesBps),-11} {sl.TopCloudApp}\n" +
                           $"  Mail/Remote:   {sl.MailRemoteBps * 100 / t,5:0.0}%  {NetworkMonitorService.FormatSpeed(sl.MailRemoteBps),-11}\n" +
                           $"  P2P/Downloads: {sl.P2pDownloadBps * 100 / t,5:0.0}%  {NetworkMonitorService.FormatSpeed(sl.P2pDownloadBps),-11} {sl.TopP2pApp}\n" +
                           $"  System/Other:  {sl.SystemOtherBps * 100 / t,5:0.0}%  {NetworkMonitorService.FormatSpeed(sl.SystemOtherBps),-11}";
                }

                case "filter":
                {
                    if (parts.Length >= 2 && parts[1].Equals("clear", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var f in settings.CustomFilters)
                        {
                            f.Enabled = false;
                            await FirewallAndQosService.ApplyFilterRuleAsync(f, settings).ConfigureAwait(false);
                        }
                        int removed = settings.CustomFilters.Count;
                        settings.CustomFilters.Clear();
                        SettingsService.Instance.Save(notify: false);
                        rulesChangedAction?.Invoke();
                        return $"Cleared {removed} custom filter(s).";
                    }

                    if (parts.Length >= 6 && parts[1].Equals("add", StringComparison.OrdinalIgnoreCase))
                    {
                        // filter add <name> <exe|*> <ports> <block|allow> [high|low|highest|lowest|normal]
                        string name = parts[2];
                        string exe = parts[3];
                        string ports = parts[4] == "*" ? "" : parts[4];
                        Enum.TryParse<NetRuleAction>(parts[5], ignoreCase: true, out var act);
                        var prio = NetPriorityLevel.Normal;
                        if (parts.Length >= 7) Enum.TryParse(parts[6], ignoreCase: true, out prio);

                        var rule = new CustomFilterRule
                        {
                            Name = name,
                            ExePattern = exe,
                            Ports = ports,
                            Action = act,
                            Priority = prio
                        };
                        settings.CustomFilters.Add(rule);
                        SettingsService.Instance.Save(notify: false);
                        rulesChangedAction?.Invoke();
                        await FirewallAndQosService.ApplyFilterRuleAsync(rule, settings).ConfigureAwait(false);
                        return $"Filter added: {rule.Name} ({rule.Action}, Prio={rule.Priority}, Ports={rule.Ports})";
                    }

                    if (settings.CustomFilters.Count == 0) return "No custom filters configured. Use 'filter add <name> <exe|*> <ports|*> <block|allow> [prio]'.";
                    var sb = new StringBuilder();
                    sb.AppendLine($"Custom Filters ({settings.CustomFilters.Count}):");
                    foreach (var f in settings.CustomFilters)
                    {
                        sb.AppendLine($"  [{(f.Enabled ? "ON" : "OFF")}] {f.Name,-18} {f.Action,-5} {f.Priority,-7} exe={f.ExePattern} ports={f.Ports} {f.Domains}{f.IpRanges}");
                    }
                    return sb.ToString().TrimEnd();
                }

                case "budget":
                {
                    if (settings.Quotas.Count == 0) return "No online data/time budgets configured.";
                    var sb = new StringBuilder();
                    sb.AppendLine($"Active Budgets ({settings.Quotas.Count}):");
                    foreach (var q in settings.Quotas)
                    {
                        double usedMb = q.UsedBytes / (1024.0 * 1024.0);
                        sb.AppendLine($"  {q.TargetAppName,-20} {q.Period,-7} {usedMb:0.1}/{q.LimitMb:0} MB · {q.UsedMinutes:0.0}/{q.LimitMinutes} min · {q.ActionOnReach} {(q.Triggered ? "[TRIGGERED]" : "")}");
                    }
                    return sb.ToString().TrimEnd();
                }

                case "profile":
                {
                    if (parts.Length < 2)
                    {
                        return $"Current Profile: {ShapingProfileService.DescribeProfile(settings.ActiveShapingProfile)}. Options: balanced, gaming, streaming, download.";
                    }
                    string p = parts[1].ToLowerInvariant();
                    ShapingProfile? parsed = p switch
                    {
                        "balanced" => ShapingProfile.Balanced,
                        "gaming" or "game" => ShapingProfile.Gaming,
                        "streaming" or "stream" => ShapingProfile.Streaming,
                        "download" or "maxdownload" or "max" => ShapingProfile.MaxDownload,
                        _ => null
                    };
                    if (parsed == null) return "Unknown profile. Use: balanced, gaming, streaming, download.";
                    await ShapingProfileService.ApplyProfileAndSyncAsync(settings, parsed.Value).ConfigureAwait(false);
                    rulesChangedAction?.Invoke();
                    return $"Shaping Profile set: {ShapingProfileService.DescribeProfile(parsed.Value)}";
                }

                case "trace":
                {
                    string target = parts.Length >= 2 ? parts[1] : settings.PingTarget;
                    var hops = await PingAndWifiService.TracePathAsync(target, 8).ConfigureAwait(false);
                    var sb = new StringBuilder();
                    sb.AppendLine($"Path Trace to {target} (TTL 1..{hops.Count}):");
                    foreach (var h in hops)
                    {
                        sb.AppendLine($"  Hop {h.HopNumber}: {(h.Responded ? $"{h.IpAddress,-16} {h.LatencyMs} ms" : "* (timeout)")}");
                    }
                    return sb.ToString().TrimEnd();
                }

                case "ip":
                {
                    var ov = await Task.Run(() => TcpTuningAndAdapterService.GetAdapterOverview(settings.SelectedAdapterId)).ConfigureAwait(false);
                    return $"Adapter: {ov.Name} ({ov.KindLabel} · {ov.StatusText} · {ov.LinkSpeedLabel})\n" +
                           $"IPv4: {ov.Ipv4Address} | Gateway: {ov.GatewayAddress} | DHCP: {(ov.DhcpEnabled ? "Yes" : "No")}\n" +
                           $"IPv6: {ov.Ipv6Address} | DNS: {ov.DnsServers} | MTU: {ov.MtuBytes} | MAC: {ov.MacAddress}";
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
                    rulesChangedAction?.Invoke();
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
