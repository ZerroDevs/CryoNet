using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class DnsService
    {
        public static IReadOnlyList<DnsPreset> Presets { get; } = new[]
        {
            new DnsPreset
            {
                Id = "dhcp",
                Name = "Automatic (ISP / DHCP)",
                Summary = "Restore router / ISP default DNS",
                Category = "Default"
            },
            new DnsPreset
            {
                Id = "cloudflare",
                Name = "Cloudflare (1.1.1.1)",
                Primary = "1.1.1.1",
                Secondary = "1.0.0.1",
                DohTemplate = "https://cloudflare-dns.com/dns-query",
                Summary = "Fastest global anycast DNS + DoH",
                Category = "Speed"
            },
            new DnsPreset
            {
                Id = "cf_malware",
                Name = "Cloudflare Malware Block (1.1.1.2)",
                Primary = "1.1.1.2",
                Secondary = "1.0.0.2",
                DohTemplate = "https://security.cloudflare-dns.com/dns-query",
                Summary = "Fast DNS + automatic malware/phishing block",
                Category = "Security"
            },
            new DnsPreset
            {
                Id = "cf_family",
                Name = "Cloudflare Families (1.1.1.3)",
                Primary = "1.1.1.3",
                Secondary = "1.0.0.3",
                DohTemplate = "https://family.cloudflare-dns.com/dns-query",
                Summary = "Blocks malware and adult content",
                Category = "Family"
            },
            new DnsPreset
            {
                Id = "adguard",
                Name = "AdGuard DNS (94.140.14.14)",
                Primary = "94.140.14.14",
                Secondary = "94.140.15.15",
                DohTemplate = "https://dns.adguard-dns.com/dns-query",
                Summary = "Network-wide ad, tracker & malware blocker",
                Category = "AdBlock"
            },
            new DnsPreset
            {
                Id = "quad9",
                Name = "Quad9 (9.9.9.9)",
                Primary = "9.9.9.9",
                Secondary = "149.112.112.112",
                DohTemplate = "https://dns.quad9.net/dns-query",
                Summary = "High-security threat intelligence + DoH",
                Category = "Security"
            },
            new DnsPreset
            {
                Id = "google",
                Name = "Google (8.8.8.8)",
                Primary = "8.8.8.8",
                Secondary = "8.8.4.4",
                DohTemplate = "https://dns.google/dns-query",
                Summary = "Reliable low-jitter global DNS + DoH",
                Category = "Speed"
            },
            new DnsPreset
            {
                Id = "opendns",
                Name = "OpenDNS (208.67.222.222)",
                Primary = "208.67.222.222",
                Secondary = "208.67.220.220",
                DohTemplate = "https://doh.opendns.com/dns-query",
                Summary = "Cisco OpenDNS security & filtering",
                Category = "Security"
            },
            new DnsPreset
            {
                Id = "cleanbrowsing",
                Name = "CleanBrowsing (185.228.168.9)",
                Primary = "185.228.168.9",
                Secondary = "185.228.169.9",
                DohTemplate = "https://doh.cleanbrowsing.org/doh/security-filter/",
                Summary = "Malware & phishing block for browsers",
                Category = "Security"
            }
        };

        public static string BuildApplyScript(string adapterName, DnsPreset preset, bool enableDoh)
        {
            string safeAdapter = adapterName.Replace("\"", "");
            var sb = new StringBuilder();
            if (preset.Id == "dhcp" || string.IsNullOrWhiteSpace(preset.Primary))
            {
                sb.AppendLine($"netsh interface ipv4 set dns name=\"{safeAdapter}\" source=dhcp | Out-Null");
            }
            else
            {
                sb.AppendLine($"netsh interface ipv4 set dns name=\"{safeAdapter}\" static {preset.Primary} primary | Out-Null");
                if (!string.IsNullOrWhiteSpace(preset.Secondary))
                {
                    sb.AppendLine($"netsh interface ipv4 add dns name=\"{safeAdapter}\" {preset.Secondary} index=2 | Out-Null");
                }

                if (enableDoh && !string.IsNullOrWhiteSpace(preset.DohTemplate))
                {
                    sb.AppendLine($"netsh dns add encryption server={preset.Primary} dohtemplate={preset.DohTemplate} autoupgrade=yes udpfallback=no | Out-Null");
                    if (!string.IsNullOrWhiteSpace(preset.Secondary))
                    {
                        sb.AppendLine($"netsh dns add encryption server={preset.Secondary} dohtemplate={preset.DohTemplate} autoupgrade=yes udpfallback=no | Out-Null");
                    }
                }
            }

            sb.AppendLine("ipconfig /flushdns | Out-Null");
            return sb.ToString();
        }

        public static async Task<DnsBenchmarkResult> CheckPresetLatencyAsync(DnsPreset preset, int probes = 5)
        {
            if (string.IsNullOrWhiteSpace(preset.Primary))
            {
                return new DnsBenchmarkResult { PresetId = preset.Id, Reachable = false };
            }

            var times = new List<int>(probes);
            for (int i = 0; i < probes; i++)
            {
                try
                {
                    using var p = new Ping();
                    var reply = await p.SendPingAsync(preset.Primary, 1200).ConfigureAwait(false);
                    if (reply.Status == IPStatus.Success)
                    {
                        times.Add((int)reply.RoundtripTime);
                    }
                }
                catch
                {
                }
            }

            return ComputeBenchmarkResult(preset.Id, times, probes);
        }

        internal static DnsBenchmarkResult ComputeBenchmarkResult(string presetId, IReadOnlyList<int> rtts, int totalProbes)
        {
            if (rtts.Count == 0 || totalProbes <= 0)
            {
                return new DnsBenchmarkResult { PresetId = presetId, Reachable = false, StabilityPercent = 0 };
            }

            int avg = (int)Math.Round(rtts.Average());
            int jitter = PingAndWifiService.ComputeJitter(rtts);
            double deliveryScore = rtts.Count * 100.0 / totalProbes;
            double jitterPenalty = Math.Min(35.0, jitter * 1.5);
            int stability = (int)Math.Clamp(Math.Round(deliveryScore - jitterPenalty), 0, 100);

            return new DnsBenchmarkResult
            {
                PresetId = presetId,
                Reachable = true,
                AvgMs = avg,
                JitterMs = jitter,
                StabilityPercent = stability
            };
        }

        public static async Task<List<DnsBenchmarkResult>> CheckAllDnsAsync()
        {
            var targets = Presets.Where(p => !string.IsNullOrEmpty(p.Primary)).ToList();
            var tasks = targets.Select(p => CheckPresetLatencyAsync(p, 5)).ToArray();
            var results = (await Task.WhenAll(tasks).ConfigureAwait(false)).ToList();

            var best = results
                .Where(r => r.Reachable)
                .OrderByDescending(r => r.StabilityPercent >= 80)
                .ThenBy(r => r.AvgMs)
                .ThenBy(r => r.JitterMs)
                .FirstOrDefault();
            if (best != null) best.IsBest = true;

            return results;
        }

        public static bool ApplyPreset(string adapterName, DnsPreset preset, bool enableDoh) =>
            FirewallAndQosService.RunElevatedPowerShell(BuildApplyScript(adapterName, preset, enableDoh));

        public static bool ApplyCustomDns(string adapterName, string primaryIp, string secondaryIp, bool enableDoh)
        {
            if (!IPAddress.TryParse((primaryIp ?? "").Trim(), out var p1)) return false;
            string p2 = IPAddress.TryParse((secondaryIp ?? "").Trim(), out var parsed2) ? parsed2.ToString() : "";
            var custom = new DnsPreset
            {
                Id = "custom",
                Name = "Custom DNS",
                Primary = p1.ToString(),
                Secondary = p2
            };
            return FirewallAndQosService.RunElevatedPowerShell(BuildApplyScript(adapterName, custom, enableDoh));
        }

        public static async Task<DnsLeakCheckResult> CheckDnsLeakAsync(string? adapterId = null)
        {
            var ov = await Task.Run(() => TcpTuningAndAdapterService.GetAdapterOverview(adapterId)).ConfigureAwait(false);
            string output = await Task.Run(() =>
            {
                try
                {
                    using var proc = Process.Start(new ProcessStartInfo
                    {
                        FileName = "nslookup",
                        Arguments = "-timeout=2 whoami.akamai.net",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    if (proc == null) return "";
                    string txt = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(3500);
                    return txt;
                }
                catch { return ""; }
            }).ConfigureAwait(false);

            return ParseNslookupWhoami(output, ov.DnsServers);
        }

        internal static DnsLeakCheckResult ParseNslookupWhoami(string nslookupOut, string adapterDns)
        {
            string observed = "-";
            string serverIp = "";
            bool afterName = false;
            foreach (string raw in (nslookupOut ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("Address:", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Addresses:", StringComparison.OrdinalIgnoreCase))
                {
                    string val = line.Split(':', 2)[1].Trim();
                    if (!afterName && string.IsNullOrEmpty(serverIp)) serverIp = val;
                    else if (afterName && IPAddress.TryParse(val, out _)) observed = val;
                }
                else if (line.Contains("whoami.akamai.net", StringComparison.OrdinalIgnoreCase))
                {
                    afterName = true;
                }
            }

            if (observed == "-" && !string.IsNullOrEmpty(serverIp)) observed = serverIp;

            bool knownPrivacy = Presets.Any(p => !string.IsNullOrEmpty(p.Primary) &&
                (adapterDns.Contains(p.Primary, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(observed, p.Primary, StringComparison.OrdinalIgnoreCase)));
            string orgHint = observed.StartsWith("1.1.", StringComparison.Ordinal) || observed.StartsWith("172.68.", StringComparison.Ordinal) ? "Cloudflare"
                : observed.StartsWith("8.8.", StringComparison.Ordinal) || observed.StartsWith("74.125.", StringComparison.Ordinal) ? "Google"
                : observed.StartsWith("9.9.", StringComparison.Ordinal) || observed.StartsWith("149.112.", StringComparison.Ordinal) ? "Quad9"
                : observed.StartsWith("94.140.", StringComparison.Ordinal) ? "AdGuard"
                : knownPrivacy ? "Configured Public DNS" : "Router / ISP Resolver";
            bool leaking = !knownPrivacy && !string.Equals(observed, "-", StringComparison.Ordinal);
            string summary = observed == "-"
                ? $"Adapter DNS: {adapterDns} · Unable to reach whoami.akamai.net"
                : $"Adapter DNS: {adapterDns} · Active Resolver: {observed} ({orgHint}) {(leaking ? "· ISP/Router DNS active" : "· Clean")}";

            return new DnsLeakCheckResult
            {
                ActiveAdapterDns = adapterDns,
                ObservedResolverIp = observed,
                ResolverOrgHint = orgHint,
                IsLeakingToIsp = leaking,
                Summary = summary
            };
        }

        public static bool FlushDnsCache() =>
            FirewallAndQosService.RunElevatedPowerShell("ipconfig /flushdns | Out-Null");

        public static bool ParseDohEncryptionOutput(string output, string dnsIp)
        {
            if (string.IsNullOrWhiteSpace(output) || string.IsNullOrWhiteSpace(dnsIp)) return false;
            bool sawIp = false;
            foreach (string raw in output.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Contains(dnsIp, StringComparison.OrdinalIgnoreCase)) sawIp = true;
                else if (string.IsNullOrWhiteSpace(line)) sawIp = false;

                if (sawIp && line.Contains("https://", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static Task<bool> IsDohActiveForIpAsync(string dnsIp) => Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(dnsIp)) return false;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = "dns show encryption",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                if (p == null) return false;
                string outText = p.StandardOutput.ReadToEnd();
                p.WaitForExit(4000);
                return ParseDohEncryptionOutput(outText, dnsIp.Trim());
            }
            catch
            {
                return false;
            }
        });

        public static async Task<(DnsPreset? Best, int BestMs, List<DnsBenchmarkResult> All)> SelectFastestDnsAsync()
        {
            var all = await CheckAllDnsAsync();
            var winner = all
                .Where(r => r.Reachable && r.AvgMs >= 0)
                .OrderBy(r => r.AvgMs)
                .FirstOrDefault();
            if (winner == null) return (null, -1, all);
            var preset = Presets.FirstOrDefault(p => p.Id == winner.PresetId);
            return (preset, winner.AvgMs, all);
        }
    }
}
