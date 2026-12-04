using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class HostsBlockerService
    {
        public const string BeginMarker = "# BEGIN CRYONET HOSTS";
        public const string EndMarker = "# END CRYONET HOSTS";

        public static string SystemHostsPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");

        public static string BackupHostsPath => SystemHostsPath + ".cryonet.bak";

        public static IReadOnlyList<string> TelemetryDomains { get; } = new[]
        {
            "vortex.data.microsoft.com",
            "vortex-win.data.microsoft.com",
            "telecommand.telemetry.microsoft.com",
            "telemetry.microsoft.com",
            "watson.telemetry.microsoft.com",
            "settings-win.data.microsoft.com",
            "oca.telemetry.microsoft.com"
        };

        public static IReadOnlyList<string> AdTrackerDomains { get; } = new[]
        {
            "doubleclick.net",
            "adservice.google.com",
            "pagead2.googlesyndication.com",
            "google-analytics.com",
            "analytics.tiktok.com",
            "pixel.facebook.com",
            "ads-api.twitter.com",
            "scorecardresearch.com"
        };

        public static string BuildManagedHostsContent(string existingHosts, NetSettings settings)
        {
            var preserved = new List<string>();
            bool insideBlock = false;
            foreach (string raw in (existingHosts ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string trimmed = raw.Trim();
                if (string.Equals(trimmed, BeginMarker, StringComparison.OrdinalIgnoreCase))
                {
                    insideBlock = true;
                    continue;
                }
                if (string.Equals(trimmed, EndMarker, StringComparison.OrdinalIgnoreCase))
                {
                    insideBlock = false;
                    continue;
                }
                if (!insideBlock) preserved.Add(raw);
            }

            while (preserved.Count > 0 && string.IsNullOrWhiteSpace(preserved[^1]))
                preserved.RemoveAt(preserved.Count - 1);

            if (!settings.HostsBlockerEnabled)
            {
                return string.Join(Environment.NewLine, preserved) + Environment.NewLine;
            }

            var domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (settings.HostsBlockTelemetry)
            {
                foreach (string d in TelemetryDomains) domains.Add(d);
            }
            if (settings.HostsBlockAds)
            {
                foreach (string d in AdTrackerDomains) domains.Add(d);
            }
            foreach (string custom in settings.CustomBlockedDomains)
            {
                string clean = (custom ?? "").Trim().ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(clean) && !clean.Contains(' ') && clean.Contains('.'))
                    domains.Add(clean);
            }

            if (domains.Count > 0)
            {
                if (preserved.Count > 0) preserved.Add("");
                preserved.Add(BeginMarker);
                foreach (string d in domains.OrderBy(x => x, StringComparer.Ordinal))
                {
                    preserved.Add($"0.0.0.0 {d}");
                }
                preserved.Add(EndMarker);
            }

            return string.Join(Environment.NewLine, preserved) + Environment.NewLine;
        }

        public static Task<(bool Ok, string Detail)> ApplyHostsRulesAsync(NetSettings settings) => Task.Run(() =>
        {
            try
            {
                string hostsPath = SystemHostsPath;
                string existing = File.Exists(hostsPath) ? File.ReadAllText(hostsPath, Encoding.UTF8) : "";
                if (!File.Exists(BackupHostsPath) && File.Exists(hostsPath))
                {
                    File.Copy(hostsPath, BackupHostsPath, overwrite: false);
                }

                string updated = BuildManagedHostsContent(existing, settings);
                File.WriteAllText(hostsPath, updated, Encoding.UTF8);
                DnsService.FlushDnsCache();
                int count = settings.HostsBlockerEnabled
                    ? updated.Split('\n').Count(l => l.StartsWith("0.0.0.0 ", StringComparison.Ordinal))
                    : 0;
                return (true, settings.HostsBlockerEnabled
                    ? $"Hosts blocker active ({count} blocked domains)"
                    : "Hosts blocker disabled cleanly");
            }
            catch (UnauthorizedAccessException)
            {
                return (false, "Administrator permission required to modify system hosts file");
            }
            catch (Exception ex)
            {
                return (false, $"Hosts error: {ex.Message}");
            }
        });

        public static bool RestoreHostsBackup()
        {
            try
            {
                if (!File.Exists(BackupHostsPath)) return false;
                File.Copy(BackupHostsPath, SystemHostsPath, overwrite: true);
                DnsService.FlushDnsCache();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
