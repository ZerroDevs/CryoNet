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
    public static class TcpTuningAndAdapterService
    {
        public static TcpStackInfo ReadTcpStackAndStats(string? adapterName = null)
        {
            string tcpGlobal = RunCapture("netsh", "interface tcp show global");
            var parsed = ParseTcpGlobalOutput(tcpGlobal);

            long segsSent = 0;
            long segsRetrans = 0;
            try
            {
                var tcpStats = IPGlobalProperties.GetIPGlobalProperties().GetTcpIPv4Statistics();
                segsSent = tcpStats.SegmentsSent;
                segsRetrans = tcpStats.SegmentsResent;
            }
            catch { }

            int mtu = 1500;
            string subIfaces = RunCapture("netsh", "interface ipv4 show subinterfaces");
            foreach (string raw in subIfaces.Split('\n'))
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(adapterName) && line.Contains("connected", StringComparison.OrdinalIgnoreCase) && !line.Contains("Loopback", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 1 && int.TryParse(parts[0], out int m)) { mtu = m; break; }
                }
                else if (!string.IsNullOrEmpty(adapterName) && line.Contains(adapterName, StringComparison.OrdinalIgnoreCase))
                {
                    var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 1 && int.TryParse(parts[0], out int m)) { mtu = m; break; }
                }
            }

            return new TcpStackInfo
            {
                AutoTuningLevel = parsed.AutoTuning,
                CongestionProvider = parsed.Congestion,
                EcnCapability = parsed.Ecn,
                RscState = parsed.Rsc,
                MtuBytes = mtu,
                TcpSegmentsSent = segsSent,
                TcpSegmentsRetransmitted = segsRetrans
            };
        }

        internal static (string AutoTuning, string Congestion, string Ecn, string Rsc) ParseTcpGlobalOutput(string output)
        {
            string auto = "normal", cong = "cubic", ecn = "disabled", rsc = "enabled";
            foreach (string raw in output.Split('\n'))
            {
                int idx = raw.IndexOf(':');
                if (idx <= 0) continue;
                string k = raw[..idx].Trim().ToLowerInvariant();
                string v = raw[(idx + 1)..].Trim();
                if (k.Contains("auto-tuning")) auto = v;
                else if (k.Contains("congestion")) cong = v;
                else if (k.Contains("ecn")) ecn = v;
                else if (k.Contains("receive segment coalescing")) rsc = v;
            }
            return (auto, cong, ecn, rsc);
        }

        public static Task<bool> ApplyOptimalTcpStackAsync(bool enableEcn, bool experimentalRwin) => Task.Run(() =>
        {
            string tune = experimentalRwin ? "experimental" : "normal";
            string ecn = enableEcn ? "enabled" : "disabled";
            var sb = new StringBuilder();
            sb.AppendLine($"netsh int tcp set global autotuninglevel={tune} | Out-Null");
            sb.AppendLine($"netsh int tcp set global ecncapability={ecn} | Out-Null");
            sb.AppendLine("netsh int tcp set global rsc=enabled | Out-Null");
            sb.AppendLine("Set-NetTCPSetting -SettingName InternetCustom -CongestionProvider CTCP -ErrorAction SilentlyContinue | Out-Null");
            return FirewallAndQosService.RunElevatedPowerShell(sb.ToString());
        });

        public static Task<int> ProbePathMtuAsync(string target = "1.1.1.1") => Task.Run(() =>
        {
            int lo = 1200, hi = 1472; // IP + ICMP header = 28 bytes (1472 + 28 = 1500)
            int bestPayload = 1464;
            try
            {
                using var ping = new Ping();
                var opts = new PingOptions(64, dontFragment: true);
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2;
                    byte[] payload = new byte[mid];
                    var reply = ping.Send(target, 900, payload, opts);
                    if (reply.Status == IPStatus.Success)
                    {
                        bestPayload = mid;
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }
            }
            catch { }
            return bestPayload + 28;
        });

        public static Task<bool> SetAdapterMtuAsync(string adapterName, int mtuBytes) => Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(adapterName) || mtuBytes < 576 || mtuBytes > 1500) return false;
            string safe = adapterName.Replace("\"", "");
            return FirewallAndQosService.RunElevatedPowerShell(
                $"netsh interface ipv4 set subinterface \"{safe}\" mtu={mtuBytes} store=persistent | Out-Null");
        });

        public static async Task<int> RefreshActiveDomainsAsync(IEnumerable<string> hosts)
        {
            int refreshed = 0;
            foreach (string h in hosts.Where(x => !string.IsNullOrWhiteSpace(x) && !IPAddress.TryParse(x, out _)).Distinct(StringComparer.OrdinalIgnoreCase).Take(12))
            {
                try
                {
                    await Dns.GetHostAddressesAsync(h).ConfigureAwait(false);
                    refreshed++;
                }
                catch { }
            }
            return refreshed;
        }

        private static string RunCapture(string fileName, string args)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = args,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                if (p == null) return "";
                string outStr = p.StandardOutput.ReadToEnd();
                p.WaitForExit(3000);
                return outStr;
            }
            catch
            {
                return "";
            }
        }
    }
}
