using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class FirewallAndQosService
    {
        internal const string InternetIpv4Ranges =
            "1.0.0.0-9.255.255.255,11.0.0.0-126.255.255.255,128.0.0.0-169.253.255.255,169.255.0.0-172.15.255.255,172.32.0.0-192.167.255.255,192.169.0.0-223.255.255.255";

        public static bool IsElevated()
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static string BuildRuleId(string key)
        {
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key.Trim().ToLowerInvariant()));
            return Convert.ToHexString(hash)[..12];
        }

        public static int MapPriorityToDscp(NetPriorityLevel priority) => priority switch
        {
            NetPriorityLevel.Highest => 48,
            NetPriorityLevel.High => 46,
            NetPriorityLevel.Low => 8,
            NetPriorityLevel.Lowest => 2,
            _ => 0
        };

        public static List<(int Start, int End)> ParsePortExpression(string expr)
        {
            var result = new List<(int, int)>();
            if (string.IsNullOrWhiteSpace(expr)) return result;

            foreach (string token in expr.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int sep = token.IndexOfAny(new[] { ':', '-' });
                if (sep > 0)
                {
                    if (int.TryParse(token[..sep], out int a) && int.TryParse(token[(sep + 1)..], out int b))
                    {
                        int lo = Math.Clamp(Math.Min(a, b), 1, 65535);
                        int hi = Math.Clamp(Math.Max(a, b), 1, 65535);
                        result.Add((lo, hi));
                    }
                }
                else if (int.TryParse(token, out int p) && p is >= 1 and <= 65535)
                {
                    result.Add((p, p));
                }
            }

            return result;
        }

        public static long MapThrottleKbpsToBitsPerSec(int kbps) =>
            kbps > 0 ? kbps * 8000L : 0L;

        public static Task<bool> ApplyRuleAsync(AppNetworkRule rule, bool includeQos = false) =>
            Task.Run(() => ApplyRule(rule, includeQos, blockerEnabled: true, limiterEnabled: true, priorityEnabled: true));

        public static Task<bool> ApplyRuleAsync(AppNetworkRule rule, NetSettings settings, bool includeQos = false) =>
            Task.Run(() => ApplyRule(
                rule,
                includeQos,
                settings.GlobalBlockerEnabled,
                settings.GlobalLimiterEnabled,
                settings.GlobalPriorityEnabled));

        public static bool ApplyRule(
            AppNetworkRule rule,
            bool includeQos = true,
            bool blockerEnabled = true,
            bool limiterEnabled = true,
            bool priorityEnabled = true)
        {
            if (string.IsNullOrWhiteSpace(rule.ExePath))
            {
                return false;
            }

            string id = BuildRuleId(rule.ExePath);
            string fwOut = $"CryoNet_Block_Out_{id}";
            string fwIn = $"CryoNet_Block_In_{id}";
            string qosName = $"CryoNet_QoS_{id}";

            bool shouldBlock = rule.Enabled && blockerEnabled && rule.Action == NetRuleAction.Block;
            NetPriorityLevel effPriority = (rule.Enabled && priorityEnabled) ? rule.Priority : NetPriorityLevel.Normal;
            int effThrottle = (rule.Enabled && limiterEnabled)
                ? (rule.UploadThrottleKbps > 0 ? rule.UploadThrottleKbps : rule.ThrottleKbps)
                : 0;
            string remoteScope = rule.Zone switch
            {
                NetZone.LocalNetwork => " remoteip=localsubnet",
                NetZone.Internet => $" remoteip={InternetIpv4Ranges}",
                _ => ""
            };

            if (!includeQos && effPriority == NetPriorityLevel.Normal && effThrottle == 0)
            {
                var cmd = new StringBuilder();
                cmd.Append($"netsh advfirewall firewall delete rule name=\"{fwOut}\" >nul 2>&1 & netsh advfirewall firewall delete rule name=\"{fwIn}\" >nul 2>&1");
                if (shouldBlock)
                {
                    if (rule.Direction is NetRuleDirection.Both or NetRuleDirection.Outbound)
                        cmd.Append($" & netsh advfirewall firewall add rule name=\"{fwOut}\" dir=out action=block program=\"{rule.ExePath}\"{remoteScope} enable=yes >nul");
                    if (rule.Direction is NetRuleDirection.Both or NetRuleDirection.Inbound)
                        cmd.Append($" & netsh advfirewall firewall add rule name=\"{fwIn}\" dir=in action=block program=\"{rule.ExePath}\"{remoteScope} enable=yes >nul");
                }
                return RunElevatedCmd(cmd.ToString());
            }

            string exeFile = Path.GetFileName(rule.ExePath).Replace("'", "''");
            var sb = new StringBuilder();
            sb.AppendLine($"netsh advfirewall firewall delete rule name=\"{fwOut}\" > $null 2>&1");
            sb.AppendLine($"netsh advfirewall firewall delete rule name=\"{fwIn}\" > $null 2>&1");
            sb.AppendLine($"Remove-NetQosPolicy -Name '{qosName}' -Confirm:$false -ErrorAction SilentlyContinue");

            if (shouldBlock)
            {
                if (rule.Direction is NetRuleDirection.Both or NetRuleDirection.Outbound)
                    sb.AppendLine($"netsh advfirewall firewall add rule name=\"{fwOut}\" dir=out action=block program=\"{rule.ExePath}\"{remoteScope} enable=yes | Out-Null");
                if (rule.Direction is NetRuleDirection.Both or NetRuleDirection.Inbound)
                    sb.AppendLine($"netsh advfirewall firewall add rule name=\"{fwIn}\" dir=in action=block program=\"{rule.ExePath}\"{remoteScope} enable=yes | Out-Null");
            }
            else if (effPriority != NetPriorityLevel.Normal || effThrottle > 0)
            {
                int dscp = MapPriorityToDscp(effPriority);
                long bps = MapThrottleKbpsToBitsPerSec(effThrottle);
                var cmd = $"New-NetQosPolicy -Name '{qosName}' -AppPathNameMatchCondition '{exeFile}'";
                if (dscp > 0) cmd += $" -DSCPAction {dscp}";
                if (bps > 0) cmd += $" -ThrottleRateActionBitsPerSecond {bps}";
                sb.AppendLine(cmd + " -ErrorAction SilentlyContinue | Out-Null");
            }

            return RunElevatedPowerShell(sb.ToString());
        }

        public static Task<bool> ApplyFilterRuleAsync(CustomFilterRule filter, NetSettings settings) =>
            Task.Run(() => ApplyFilterRule(filter, settings));

        public static bool ApplyFilterRule(CustomFilterRule filter, NetSettings settings)
        {
            string id = BuildRuleId("filter_" + filter.Id);
            string fwOut = $"CryoNet_Filter_Out_{id}";
            string fwIn = $"CryoNet_Filter_In_{id}";
            string qosName = $"CryoNet_Filter_QoS_{id}";

            var sb = new StringBuilder();
            sb.AppendLine($"netsh advfirewall firewall delete rule name=\"{fwOut}\" > $null 2>&1");
            sb.AppendLine($"netsh advfirewall firewall delete rule name=\"{fwIn}\" > $null 2>&1");
            sb.AppendLine($"Remove-NetQosPolicy -Name '{qosName}' -Confirm:$false -ErrorAction SilentlyContinue");

            if (!filter.Enabled)
            {
                return RunElevatedPowerShell(sb.ToString());
            }

            var ips = new List<string>();
            if (!string.IsNullOrWhiteSpace(filter.IpRanges))
            {
                ips.AddRange(filter.IpRanges.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            }

            if (!string.IsNullOrWhiteSpace(filter.Domains))
            {
                foreach (string domain in filter.Domains.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    try
                    {
                        var addrs = Dns.GetHostAddresses(domain)
                            .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                            .Select(a => a.ToString());
                        ips.AddRange(addrs);
                    }
                    catch { }
                }
            }

            string remoteIpArg = ips.Count > 0
                ? $" remoteip=\"{string.Join(",", ips.Distinct())}\""
                : filter.Zone switch
                {
                    NetZone.LocalNetwork => " remoteip=localsubnet",
                    NetZone.Internet => $" remoteip={InternetIpv4Ranges}",
                    _ => ""
                };

            string proto = filter.Protocol.ToUpperInvariant() is "TCP" or "UDP" ? filter.Protocol.ToLowerInvariant() : "any";
            string portArg = (!string.IsNullOrWhiteSpace(filter.Ports) && proto != "any")
                ? $" protocol={proto} remoteport=\"{filter.Ports.Trim()}\""
                : proto != "any" ? $" protocol={proto}" : "";
            string progArg = (!string.IsNullOrWhiteSpace(filter.ExePattern) && filter.ExePattern != "*")
                ? $" program=\"{filter.ExePattern.Trim()}\""
                : "";

            if (settings.GlobalBlockerEnabled && filter.Action == NetRuleAction.Block)
            {
                if (filter.Direction is NetRuleDirection.Both or NetRuleDirection.Outbound)
                    sb.AppendLine($"netsh advfirewall firewall add rule name=\"{fwOut}\" dir=out action=block{progArg}{remoteIpArg}{portArg} enable=yes | Out-Null");
                if (filter.Direction is NetRuleDirection.Both or NetRuleDirection.Inbound)
                    sb.AppendLine($"netsh advfirewall firewall add rule name=\"{fwIn}\" dir=in action=block{progArg}{remoteIpArg}{portArg} enable=yes | Out-Null");
            }

            int throttle = filter.UploadLimitKbps > 0 ? filter.UploadLimitKbps : filter.DownloadLimitKbps;
            if ((settings.GlobalLimiterEnabled && throttle > 0) ||
                (settings.GlobalPriorityEnabled && filter.Priority != NetPriorityLevel.Normal))
            {
                var cmd = new StringBuilder($"New-NetQosPolicy -Name '{qosName}'");
                if (!string.IsNullOrWhiteSpace(filter.ExePattern) && filter.ExePattern != "*")
                    cmd.Append($" -AppPathNameMatchCondition '{Path.GetFileName(filter.ExePattern).Replace("'", "''")}'");
                else
                    cmd.Append(" -Default");
                if (settings.GlobalPriorityEnabled && filter.Priority != NetPriorityLevel.Normal)
                    cmd.Append($" -DSCPAction {MapPriorityToDscp(filter.Priority)}");
                if (settings.GlobalLimiterEnabled && throttle > 0)
                    cmd.Append($" -ThrottleRateActionBitsPerSecond {MapThrottleKbpsToBitsPerSec(throttle)}");
                sb.AppendLine(cmd + " -ErrorAction SilentlyContinue | Out-Null");
            }

            return RunElevatedPowerShell(sb.ToString());
        }

        public static Task<bool> ApplyGlobalLimitAsync(int kbps, bool enabled) => Task.Run(() =>
        {
            const string policy = "CryoNet_Global_Limit";
            var sb = new StringBuilder();
            sb.AppendLine($"Remove-NetQosPolicy -Name '{policy}' -Confirm:$false -ErrorAction SilentlyContinue");
            if (enabled && kbps > 0)
            {
                long bps = MapThrottleKbpsToBitsPerSec(kbps);
                sb.AppendLine($"New-NetQosPolicy -Name '{policy}' -Default -ThrottleRateActionBitsPerSecond {bps} -ErrorAction SilentlyContinue | Out-Null");
            }
            return RunElevatedPowerShell(sb.ToString());
        });

        public static Task<bool> ApplyFavorPingCeilingAsync(NetSettings settings) => Task.Run(() =>
        {
            const string policy = "CryoNet_FavorPing_Cap";
            int capKbps = LineCalibrationService.ComputeFavorPingCapKbps(settings);
            var sb = new StringBuilder();
            sb.AppendLine($"Remove-NetQosPolicy -Name '{policy}' -Confirm:$false -ErrorAction SilentlyContinue");
            if (settings.FavorPingMode && settings.GlobalLimiterEnabled && capKbps > 0)
            {
                long bps = MapThrottleKbpsToBitsPerSec(capKbps);
                sb.AppendLine($"New-NetQosPolicy -Name '{policy}' -Default -ThrottleRateActionBitsPerSecond {bps} -ErrorAction SilentlyContinue | Out-Null");
            }
            return RunElevatedPowerShell(sb.ToString());
        });

        public static Task<bool> ClearTemporaryQosAsync(string exePath) => Task.Run(() =>
        {
            if (string.IsNullOrWhiteSpace(exePath)) return true;
            string qosName = $"CryoNet_QoS_{BuildRuleId(exePath)}";
            return RunElevatedPowerShell($"Remove-NetQosPolicy -Name '{qosName}' -Confirm:$false -ErrorAction SilentlyContinue");
        });

        public static Task<bool> ApplyPortPriorityRulesAsync(NetSettings settings) => Task.Run(() =>
        {
            var sb = new StringBuilder();
            sb.AppendLine("Get-NetQosPolicy -Name 'CryoNet_Port_*' -ErrorAction SilentlyContinue | Remove-NetQosPolicy -Confirm:$false -ErrorAction SilentlyContinue");

            if (settings.GlobalPriorityEnabled)
            {
                foreach (var rule in settings.PortPriorityRules.Where(p => p.Enabled && p.Priority != NetPriorityLevel.Normal))
                {
                    int dscp = MapPriorityToDscp(rule.Priority);
                    if (dscp <= 0) continue;
                    var ranges = ParsePortExpression(rule.PortSpec);
                    int idx = 0;
                    foreach (var (sPort, ePort) in ranges)
                    {
                        idx++;
                        string name = $"CryoNet_Port_{BuildRuleId(rule.Id)}_{idx}";
                        string proto = rule.Protocol.Equals("TCP", StringComparison.OrdinalIgnoreCase) ? "TCP"
                            : rule.Protocol.Equals("UDP", StringComparison.OrdinalIgnoreCase) ? "UDP"
                            : "Both";
                        string portMatch = sPort == ePort
                            ? $"-IPDstPortMatchCondition {sPort}"
                            : $"-IPDstPortStartMatchCondition {sPort} -IPDstPortEndMatchCondition {ePort}";
                        sb.AppendLine($"New-NetQosPolicy -Name '{name}' -IPProtocolMatchCondition {proto} {portMatch} -DSCPAction {dscp} -ErrorAction SilentlyContinue | Out-Null");
                    }
                }
            }

            return RunElevatedPowerShell(sb.ToString());
        });

        public static Task<bool> SyncAllRulesAsync(NetSettings settings) => Task.Run(() =>
        {
            bool ok = true;
            foreach (var r in settings.AppRules.Values)
            {
                ok &= ApplyRule(r, includeQos: true, settings.GlobalBlockerEnabled, settings.GlobalLimiterEnabled, settings.GlobalPriorityEnabled);
            }
            foreach (var f in settings.CustomFilters)
            {
                ok &= ApplyFilterRule(f, settings);
            }
            return ok;
        });

        private static bool RunElevatedCmd(string commandLine)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c {commandLine}",
                    UseShellExecute = !IsElevated(),
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                if (!IsElevated()) psi.Verb = "runas";

                using var proc = Process.Start(psi);
                if (proc == null) return false;
                proc.WaitForExit(10000);
                return proc.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool RunElevatedPowerShell(string script)
        {
            string tempScript = Path.Combine(
                Path.GetTempPath(),
                "CryoNet",
                $"apply_{Guid.NewGuid():N}.ps1");
            Directory.CreateDirectory(Path.GetDirectoryName(tempScript)!);
            File.WriteAllText(tempScript, script, Encoding.UTF8);

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{tempScript}\"",
                    UseShellExecute = !IsElevated(),
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                if (!IsElevated()) psi.Verb = "runas";

                using var proc = Process.Start(psi);
                if (proc == null) return false;
                proc.WaitForExit(15000);
                return proc.ExitCode == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { File.Delete(tempScript); } catch { }
            }
        }
    }
}
