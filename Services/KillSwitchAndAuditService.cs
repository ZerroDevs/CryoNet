using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class KillSwitchAndAuditService
    {
        private const string KillOutName = "CryoNet_KillSwitch_Out";
        private const string KillInName = "CryoNet_KillSwitch_In";
        private static readonly string[] VpnMarkers =
            { "wireguard", "openvpn", "tap-windows", "wintun", "tun", "nordlynx", "proton", "mullvad", "tailscale", "zerotier", "cisco anyconnect", "fortinet" };

        public static string BuildKillSwitchCommand(bool enable)
        {
            var sb = new StringBuilder();
            sb.Append($"netsh advfirewall firewall delete rule name=\"{KillOutName}\" & ");
            sb.Append($"netsh advfirewall firewall delete rule name=\"{KillInName}\"");
            if (enable)
            {
                string ranges = FirewallAndQosService.InternetIpv4Ranges;
                sb.Append($" & netsh advfirewall firewall add rule name=\"{KillOutName}\" dir=out action=block remoteip=\"{ranges}\" enable=yes profile=any");
                sb.Append($" & netsh advfirewall firewall add rule name=\"{KillInName}\" dir=in action=block remoteip=\"{ranges}\" enable=yes profile=any");
            }
            return sb.ToString();
        }

        public static Task<bool> ApplyKillSwitchAsync(bool enable) => Task.Run(() =>
        {
            string script = enable
                ? $"Remove-NetFirewallRule -DisplayName '{KillOutName}','{KillInName}' -ErrorAction SilentlyContinue; " +
                  $"New-NetFirewallRule -DisplayName '{KillOutName}' -Direction Outbound -Action Block -RemoteAddress ('{FirewallAndQosService.InternetIpv4Ranges}'.Split(',')) -Profile Any -ErrorAction SilentlyContinue | Out-Null; " +
                  $"New-NetFirewallRule -DisplayName '{KillInName}' -Direction Inbound -Action Block -RemoteAddress ('{FirewallAndQosService.InternetIpv4Ranges}'.Split(',')) -Profile Any -ErrorAction SilentlyContinue | Out-Null"
                : $"Remove-NetFirewallRule -DisplayName '{KillOutName}','{KillInName}' -ErrorAction SilentlyContinue";
            return FirewallAndQosService.RunElevatedPowerShell(script);
        });

        public static (bool VpnPresent, bool VpnUp, string VpnName) DetectVpnState(IReadOnlyList<NetworkAdapterItem> adapters)
        {
            if (adapters == null || adapters.Count == 0) return (false, false, "");
            var vpn = adapters.FirstOrDefault(a =>
                VpnMarkers.Any(m => a.Name.Contains(m, StringComparison.OrdinalIgnoreCase) ||
                                    a.Description.Contains(m, StringComparison.OrdinalIgnoreCase)) ||
                a.KindLabel.Contains("VPN", StringComparison.OrdinalIgnoreCase));

            if (vpn == null) return (false, false, "");
            return (true, vpn.IsUp, vpn.Name);
        }

        public static bool? EvaluateVpnDropTransition(bool armEnabled, bool previousVpnUp, bool currentVpnUp)
        {
            if (!armEnabled) return null;
            if (previousVpnUp && !currentVpnUp) return true;   // trigger kill switch
            if (!previousVpnUp && currentVpnUp) return false;  // restore connectivity
            return null;
        }

        public static async Task<List<FirewallAuditEntry>> AuditFirewallConflictsAsync(NetSettings settings)
        {
            string psOut = await Task.Run(() =>
            {
                try
                {
                    string cmd =
                        "Get-NetFirewallRule -Enabled True -ErrorAction SilentlyContinue | ForEach-Object { " +
                        "$app = ($_ | Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue).Program; " +
                        "\"$($_.DisplayName)|$($_.Direction)|$($_.Action)|$app\" }";
                    using var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -Command \"{cmd}\"")
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    });
                    if (p == null) return "";
                    string raw = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(8000);
                    return raw;
                }
                catch { return ""; }
            }).ConfigureAwait(false);

            return ParseFirewallAuditOutput(psOut, settings);
        }

        internal static List<FirewallAuditEntry> ParseFirewallAuditOutput(string output, NetSettings settings)
        {
            var findings = new List<FirewallAuditEntry>();
            if (string.IsNullOrWhiteSpace(output)) return findings;

            var expectedRuleIds = new HashSet<string>(
                settings.AppRules.Keys.Select(FirewallAndQosService.BuildRuleId),
                StringComparer.OrdinalIgnoreCase);
            var expectedFilterIds = new HashSet<string>(
                settings.CustomFilters.Select(f => f.Id),
                StringComparer.OrdinalIgnoreCase);

            foreach (string raw in output.Split('\n'))
            {
                var parts = raw.Trim().Split('|');
                if (parts.Length < 4) continue;
                string name = parts[0].Trim();
                string dir = parts[1].Trim();
                string action = parts[2].Trim();
                string prog = parts[3].Trim();

                if (name.StartsWith("CryoNet_Block_", StringComparison.OrdinalIgnoreCase))
                {
                    int lastUs = name.LastIndexOf('_');
                    string id = lastUs >= 0 ? name[(lastUs + 1)..] : "";
                    if (!expectedRuleIds.Contains(id))
                    {
                        findings.Add(new FirewallAuditEntry { RuleName = name, Direction = dir, Action = action, Program = prog, IssueType = "Orphaned CryoNet Rule" });
                    }
                    continue;
                }

                if (name.StartsWith("CryoNet_Filter_", StringComparison.OrdinalIgnoreCase))
                {
                    string id = name["CryoNet_Filter_".Length..];
                    if (!expectedFilterIds.Contains(id))
                    {
                        findings.Add(new FirewallAuditEntry { RuleName = name, Direction = dir, Action = action, Program = prog, IssueType = "Orphaned Filter Rule" });
                    }
                    continue;
                }

                if (!name.StartsWith("CryoNet", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(prog) && prog != "*" &&
                    settings.AppRules.ContainsKey(prog))
                {
                    findings.Add(new FirewallAuditEntry { RuleName = name, Direction = dir, Action = action, Program = prog, IssueType = "Overlapping External Rule" });
                }
            }
            return findings;
        }

        public static Task<bool> CleanupOrphanedCryoNetRulesAsync(IEnumerable<string> orphanedNames) => Task.Run(() =>
        {
            var safe = orphanedNames.Where(n => n.StartsWith("CryoNet_", StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
            if (safe.Count == 0) return true;
            var sb = new StringBuilder();
            foreach (string n in safe)
            {
                sb.AppendLine($"Remove-NetFirewallRule -DisplayName '{n.Replace("'", "''")}' -ErrorAction SilentlyContinue");
            }
            return FirewallAndQosService.RunElevatedPowerShell(sb.ToString());
        });
    }
}
