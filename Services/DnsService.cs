using System;
using System.Collections.Generic;
using System.Linq;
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

        public static bool FlushDnsCache() =>
            FirewallAndQosService.RunElevatedPowerShell("ipconfig /flushdns | Out-Null");
    }
}
