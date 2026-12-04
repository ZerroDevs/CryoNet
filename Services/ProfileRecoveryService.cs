using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class CryoNetProfileBundle
    {
        public int SchemaVersion { get; set; } = 1;
        public DateTime ExportedUtc { get; set; } = DateTime.UtcNow;
        public NetSettings? Settings { get; set; }
    }

    public static class ProfileRecoveryService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public static void ExportProfileBundle(NetSettings settings, string filePath)
        {
            var bundle = new CryoNetProfileBundle
            {
                SchemaVersion = 1,
                ExportedUtc = DateTime.UtcNow,
                Settings = settings
            };
            string json = JsonSerializer.Serialize(bundle, JsonOptions);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            File.WriteAllText(filePath, json, Encoding.UTF8);
        }

        public static (bool Ok, NetSettings? Settings, string Message) ImportProfileBundle(string filePath)
        {
            try
            {
                if (!File.Exists(filePath)) return (false, null, "Backup file not found.");
                string json = File.ReadAllText(filePath, Encoding.UTF8);
                var bundle = JsonSerializer.Deserialize<CryoNetProfileBundle>(json, JsonOptions);
                if (bundle?.Settings != null && bundle.SchemaVersion >= 1)
                {
                    return (true, bundle.Settings, $"Imported CryoNet profile (exported {bundle.ExportedUtc:yyyy-MM-dd}).");
                }

                // Fallback: allow raw NetSettings JSON exported from settings.json
                var raw = JsonSerializer.Deserialize<NetSettings>(json, JsonOptions);
                if (raw != null)
                {
                    return (true, raw, "Imported raw CryoNet settings JSON.");
                }

                return (false, null, "Unrecognized CryoNet backup format.");
            }
            catch (Exception ex)
            {
                return (false, null, $"Import failed: {ex.Message}");
            }
        }

        public static string BuildPanicRecoveryScript(IEnumerable<string> activeAdapterNames)
        {
            var sb = new StringBuilder();
            sb.AppendLine("netsh advfirewall firewall delete rule name=\"CryoNet_KillSwitch_Out\" | Out-Null");
            sb.AppendLine("netsh advfirewall firewall delete rule name=\"CryoNet_KillSwitch_In\" | Out-Null");
            sb.AppendLine("Get-NetFirewallRule -DisplayName 'CryoNet*' -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue");
            sb.AppendLine("Get-NetQosPolicy -Name 'CryoNet_*' -ErrorAction SilentlyContinue | Remove-NetQosPolicy -Confirm:$false -ErrorAction SilentlyContinue");
            foreach (string rawName in activeAdapterNames.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string safe = rawName.Replace("\"", "");
                sb.AppendLine($"netsh interface ipv4 set dns name=\"{safe}\" source=dhcp | Out-Null");
            }
            sb.AppendLine("ipconfig /flushdns | Out-Null");
            return sb.ToString();
        }

        public static Task<bool> RunPanicRecoveryAsync(
            NetSettings settings,
            IReadOnlyList<NetworkAdapterItem> adapters,
            WinDivertShaperService? winDivert = null) => Task.Run(() =>
        {
            try { winDivert?.Stop(); } catch { }
            settings.KillSwitchActive = false;
            settings.VpnKillSwitchEnabled = false;
            settings.HostsBlockerEnabled = false;
            settings.SmartLagShieldEnabled = false;
            settings.FavorPingMode = false;
            settings.GlobalDownloadLimitKbps = 0;
            settings.GlobalUploadLimitKbps = 0;

            try { HostsBlockerService.RestoreHostsBackup(); } catch { }

            string script = BuildPanicRecoveryScript(adapters.Select(a => a.Name));
            bool ok = FirewallAndQosService.RunElevatedPowerShell(script);
            SettingsService.Instance.Save(notify: false);
            return ok;
        });
    }
}
