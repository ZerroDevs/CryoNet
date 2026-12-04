using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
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

        public static AdapterConnectionOverview GetAdapterOverview(string? selectedAdapterId)
        {
            try
            {
                var nics = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => !NetworkMonitorService.IsVirtualOrFilterAdapter(n.Name, n.Description, n.NetworkInterfaceType))
                    .ToList();

                NetworkInterface? target = null;
                if (!string.IsNullOrWhiteSpace(selectedAdapterId))
                {
                    target = nics.FirstOrDefault(n => string.Equals(n.Id, selectedAdapterId, StringComparison.OrdinalIgnoreCase));
                }
                target ??= nics.FirstOrDefault(n =>
                    n.OperationalStatus == OperationalStatus.Up &&
                    n.GetIPProperties().GatewayAddresses.Any(g => !IPAddress.IsLoopback(g.Address)));
                target ??= nics.FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up);
                if (target == null) return new AdapterConnectionOverview();

                var ipProps = target.GetIPProperties();
                string v4 = ipProps.UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
                    ?.Address.ToString() ?? "-";
                string v6 = ipProps.UnicastAddresses
                    .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetworkV6 && !a.Address.IsIPv6LinkLocal)
                    ?.Address.ToString() ?? "-";
                string gw = ipProps.GatewayAddresses
                    .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString()
                    ?? ipProps.GatewayAddresses.FirstOrDefault()?.Address.ToString() ?? "-";
                string dns = string.Join(", ", ipProps.DnsAddresses
                    .Where(d => d.AddressFamily == AddressFamily.InterNetwork)
                    .Select(d => d.ToString())
                    .Distinct()
                    .Take(3));
                if (string.IsNullOrEmpty(dns)) dns = "-";

                long speedBps = target.Speed;
                string speedLabel = speedBps >= 1_000_000_000 ? $"{speedBps / 1_000_000_000.0:0.#} Gbps"
                    : speedBps >= 1_000_000 ? $"{speedBps / 1_000_000.0:0} Mbps"
                    : speedBps > 0 ? $"{speedBps / 1000.0:0} Kbps" : "-";

                int mtu = 1500;
                try
                {
                    var v4Props = ipProps.GetIPv4Properties();
                    if (v4Props != null && v4Props.Mtu > 0) mtu = v4Props.Mtu;
                }
                catch { }

                bool dhcp = false;
                try { dhcp = ipProps.GetIPv4Properties()?.IsDhcpEnabled ?? false; } catch { }

                string mac = BitConverter.ToString(target.GetPhysicalAddress().GetAddressBytes());
                string kind = target.NetworkInterfaceType switch
                {
                    NetworkInterfaceType.Wireless80211 => "Wi-Fi",
                    NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => "Ethernet",
                    _ => target.NetworkInterfaceType.ToString()
                };

                return new AdapterConnectionOverview
                {
                    AdapterId = target.Id,
                    Name = target.Name,
                    Description = target.Description,
                    KindLabel = kind,
                    StatusText = target.OperationalStatus == OperationalStatus.Up ? "Connected" : target.OperationalStatus.ToString(),
                    Ipv4Address = v4,
                    Ipv6Address = v6,
                    GatewayAddress = gw,
                    DnsServers = dns,
                    LinkSpeedLabel = speedLabel,
                    MacAddress = string.IsNullOrWhiteSpace(mac) ? "-" : mac,
                    MtuBytes = mtu,
                    DhcpEnabled = dhcp
                };
            }
            catch
            {
                return new AdapterConnectionOverview();
            }
        }

        public static Task<bool> ApplyTcpProfileAsync(TcpTuningProfile profile) => Task.Run(() =>
        {
            var sb = new StringBuilder();
            switch (profile)
            {
                case TcpTuningProfile.Gaming:
                    sb.AppendLine("netsh int tcp set global autotuninglevel=normal | Out-Null");
                    sb.AppendLine("netsh int tcp set global ecncapability=disabled | Out-Null");
                    sb.AppendLine("netsh int tcp set global rsc=disabled | Out-Null");
                    sb.AppendLine("Set-NetTCPSetting -SettingName InternetCustom -CongestionProvider CTCP -ErrorAction SilentlyContinue | Out-Null");
                    break;
                case TcpTuningProfile.Throughput:
                    sb.AppendLine("netsh int tcp set global autotuninglevel=experimental | Out-Null");
                    sb.AppendLine("netsh int tcp set global ecncapability=enabled | Out-Null");
                    sb.AppendLine("netsh int tcp set global rsc=enabled | Out-Null");
                    sb.AppendLine("Set-NetTCPSetting -SettingName InternetCustom -CongestionProvider CTCP -ErrorAction SilentlyContinue | Out-Null");
                    break;
                case TcpTuningProfile.Default:
                    sb.AppendLine("netsh int tcp set global autotuninglevel=normal | Out-Null");
                    sb.AppendLine("netsh int tcp set global ecncapability=disabled | Out-Null");
                    sb.AppendLine("netsh int tcp set global rsc=enabled | Out-Null");
                    sb.AppendLine("Set-NetTCPSetting -SettingName InternetCustom -CongestionProvider Cubic -ErrorAction SilentlyContinue | Out-Null");
                    break;
                default:
                    sb.AppendLine("netsh int tcp set global autotuninglevel=normal | Out-Null");
                    sb.AppendLine("netsh int tcp set global ecncapability=enabled | Out-Null");
                    sb.AppendLine("netsh int tcp set global rsc=enabled | Out-Null");
                    sb.AppendLine("Set-NetTCPSetting -SettingName InternetCustom -CongestionProvider CTCP -ErrorAction SilentlyContinue | Out-Null");
                    break;
            }
            return FirewallAndQosService.RunElevatedPowerShell(sb.ToString());
        });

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

        public static Task<bool> FlushDnsAndArpAsync() => Task.Run(() =>
            FirewallAndQosService.RunElevatedPowerShell("ipconfig /flushdns | Out-Null; arp -d * | Out-Null"));

        public static Task<bool> RenewDhcpAsync() => Task.Run(() =>
            FirewallAndQosService.RunElevatedPowerShell("ipconfig /release | Out-Null; ipconfig /renew | Out-Null"));

        public static Task<bool> ResetWinsockAsync() => Task.Run(() =>
            FirewallAndQosService.RunElevatedPowerShell("netsh winsock reset | Out-Null; netsh int ip reset | Out-Null"));

        public static Task<bool> RestartAdapterAsync(string adapterName) => Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(adapterName)) return false;
            string safe = adapterName.Replace("'", "''");
            return FirewallAndQosService.RunElevatedPowerShell($"Restart-NetAdapter -Name '{safe}' -Confirm:$false -ErrorAction Stop | Out-Null");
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
