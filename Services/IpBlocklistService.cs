using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class IpBlocklistService
    {
        public readonly record struct IpRange(uint StartHostOrder, uint EndHostOrder);

        public static List<IpRange> ParseFile(string filePath)
        {
            if (!File.Exists(filePath)) return new List<IpRange>();
            return ParseLines(File.ReadLines(filePath));
        }

        public static List<IpRange> ParseLines(IEnumerable<string> lines)
        {
            var raw = new List<IpRange>();
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#') || line.StartsWith(';')) continue;

                // ProtoWall/PeerGuardian format: Description:A.B.C.D-E.F.G.H
                int colon = line.LastIndexOf(':');
                string rangePart = colon >= 0 ? line[(colon + 1)..].Trim() : line;

                // eMule format: A.B.C.D - E.F.G.H , Description
                int comma = rangePart.IndexOf(',');
                if (comma > 0) rangePart = rangePart[..comma].Trim();

                int dash = rangePart.IndexOf('-');
                if (dash <= 0) continue;

                string sStr = rangePart[..dash].Trim();
                string eStr = rangePart[(dash + 1)..].Trim();

                if (IPAddress.TryParse(sStr, out var sIp) &&
                    IPAddress.TryParse(eStr, out var eIp) &&
                    sIp.AddressFamily == AddressFamily.InterNetwork &&
                    eIp.AddressFamily == AddressFamily.InterNetwork)
                {
                    uint sVal = ToHostUint(sIp);
                    uint eVal = ToHostUint(eIp);
                    raw.Add(new IpRange(Math.Min(sVal, eVal), Math.Max(sVal, eVal)));
                }
            }

            return MergeRanges(raw);
        }

        public static List<IpRange> MergeRanges(List<IpRange> ranges)
        {
            if (ranges.Count <= 1) return ranges;
            ranges.Sort((a, b) => a.StartHostOrder.CompareTo(b.StartHostOrder));
            var merged = new List<IpRange> { ranges[0] };
            for (int i = 1; i < ranges.Count; i++)
            {
                var last = merged[^1];
                var cur = ranges[i];
                if (cur.StartHostOrder <= last.EndHostOrder || cur.StartHostOrder == last.EndHostOrder + 1)
                {
                    merged[^1] = new IpRange(last.StartHostOrder, Math.Max(last.EndHostOrder, cur.EndHostOrder));
                }
                else
                {
                    merged.Add(cur);
                }
            }
            return merged;
        }

        public static string FormatRange(IpRange r) =>
            $"{FromHostUint(r.StartHostOrder)}-{FromHostUint(r.EndHostOrder)}";

        private static uint ToHostUint(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        private static string FromHostUint(uint val) =>
            $"{(val >> 24) & 0xFF}.{(val >> 16) & 0xFF}.{(val >> 8) & 0xFF}.{val & 0xFF}";

        public static Task<bool> ApplyBlocklistToFirewallAsync(IpBlocklistSource source) => Task.Run(() =>
        {
            string id = FirewallAndQosService.BuildRuleId("iplist_" + source.Id);
            string baseName = $"CryoNet_IPList_{id}";
            var sb = new StringBuilder();
            sb.AppendLine($"Get-NetFirewallRule -DisplayName '{baseName}*' -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue");

            if (!source.Enabled || !File.Exists(source.FilePath))
            {
                return FirewallAndQosService.RunElevatedPowerShell(sb.ToString());
            }

            var ranges = ParseFile(source.FilePath);
            source.EntryCount = ranges.Count;
            if (ranges.Count == 0)
            {
                return FirewallAndQosService.RunElevatedPowerShell(sb.ToString());
            }

            // Netsh/Windows Firewall allows batching comma-separated remoteip ranges efficiently in chunks of 100
            int chunkIdx = 0;
            foreach (var chunk in ranges.Take(1000).Chunk(100))
            {
                chunkIdx++;
                string list = string.Join(",", chunk.Select(FormatRange));
                sb.AppendLine($"netsh advfirewall firewall add rule name=\"{baseName}_{chunkIdx}\" dir=out action=block remoteip=\"{list}\" enable=yes | Out-Null");
            }

            return FirewallAndQosService.RunElevatedPowerShell(sb.ToString());
        });
    }
}
