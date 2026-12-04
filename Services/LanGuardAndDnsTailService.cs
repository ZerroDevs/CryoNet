using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class DnsTailEntry
    {
        public string Domain { get; init; } = "";
        public string RecordType { get; init; } = "A";
        public int TtlSeconds { get; init; }
        public string TargetIp { get; init; } = "";
        public bool IsTelemetry { get; init; }
        public string Summary => $"{RecordType} · {TargetIp} · TTL {TtlSeconds}s{(IsTelemetry ? " · [Telemetry/Ad]" : "")}";
    }

    public static class LanGuardAndDnsTailService
    {
        private static readonly string[] TelemetryKeywords =
        {
            "telemetry", "metrics", "analytics", "doubleclick", "adservice",
            "pagead", "scorecardresearch", "app-measurement", "vortex.data", "ads."
        };

        public static bool IsTelemetryOrAdDomain(string domain)
        {
            if (string.IsNullOrWhiteSpace(domain)) return false;
            string d = domain.Trim().ToLowerInvariant();
            return TelemetryKeywords.Any(k => d.Contains(k, StringComparison.OrdinalIgnoreCase));
        }

        public static string NormalizeMac(string mac)
        {
            return new string((mac ?? "")
                .Where(c => Uri.IsHexDigit(c))
                .Select(char.ToUpperInvariant)
                .ToArray());
        }

        public static List<LanDeviceEntry> FindUnknownMacs(
            IReadOnlyList<string> trustedMacs,
            IReadOnlyList<LanDeviceEntry> scannedDevices)
        {
            if (trustedMacs == null || trustedMacs.Count == 0 || scannedDevices == null || scannedDevices.Count == 0)
                return new List<LanDeviceEntry>();

            var trustedSet = new HashSet<string>(
                trustedMacs.Select(NormalizeMac).Where(m => m.Length == 12),
                StringComparer.OrdinalIgnoreCase);

            return scannedDevices
                .Where(d =>
                {
                    string norm = NormalizeMac(d.MacAddress);
                    return norm.Length == 12 && !trustedSet.Contains(norm);
                })
                .ToList();
        }

        public static async Task<List<DnsTailEntry>> FetchDisplayDnsTailAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo("ipconfig", "/displaydns")
                    {
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var proc = Process.Start(psi);
                    if (proc == null) return new List<DnsTailEntry>();
                    string output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(3500);
                    return ParseDisplayDnsTail(output);
                }
                catch
                {
                    return new List<DnsTailEntry>();
                }
            });
        }

        public static List<DnsTailEntry> ParseDisplayDnsTail(string ipconfigOutput)
        {
            var list = new List<DnsTailEntry>();
            if (string.IsNullOrWhiteSpace(ipconfigOutput)) return list;

            string currentDomain = "";
            string currentType = "A";
            int currentTtl = 0;
            string currentTarget = "";

            void Commit()
            {
                if (!string.IsNullOrWhiteSpace(currentDomain) && !string.IsNullOrWhiteSpace(currentTarget))
                {
                    if (!list.Any(x => x.Domain.Equals(currentDomain, StringComparison.OrdinalIgnoreCase)))
                    {
                        list.Add(new DnsTailEntry
                        {
                            Domain = currentDomain,
                            RecordType = currentType,
                            TtlSeconds = currentTtl,
                            TargetIp = currentTarget,
                            IsTelemetry = IsTelemetryOrAdDomain(currentDomain)
                        });
                    }
                }
                currentType = "A";
                currentTtl = 0;
                currentTarget = "";
            }

            foreach (var raw in ipconfigOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = raw.Trim();
                if (line.StartsWith("Record Name", StringComparison.OrdinalIgnoreCase))
                {
                    Commit();
                    int idx = line.IndexOf(':');
                    if (idx >= 0) currentDomain = line[(idx + 1)..].Trim();
                }
                else if (line.StartsWith("Record Type", StringComparison.OrdinalIgnoreCase))
                {
                    int idx = line.IndexOf(':');
                    if (idx >= 0)
                    {
                        string val = line[(idx + 1)..].Trim();
                        currentType = val switch { "1" => "A", "28" => "AAAA", "5" => "CNAME", _ => val };
                    }
                }
                else if (line.StartsWith("Time To Live", StringComparison.OrdinalIgnoreCase))
                {
                    int idx = line.IndexOf(':');
                    if (idx >= 0 && int.TryParse(line[(idx + 1)..].Trim(), out int ttl)) currentTtl = ttl;
                }
                else if (line.StartsWith("A (Host) Record", StringComparison.OrdinalIgnoreCase) ||
                         line.StartsWith("AAAA Record", StringComparison.OrdinalIgnoreCase) ||
                         line.StartsWith("CNAME Record", StringComparison.OrdinalIgnoreCase))
                {
                    int idx = line.IndexOf(':');
                    if (idx >= 0) currentTarget = line[(idx + 1)..].Trim();
                }
            }
            Commit();
            return list.Take(60).ToList();
        }
    }
}
