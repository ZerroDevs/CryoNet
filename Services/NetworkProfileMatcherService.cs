using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public static class NetworkProfileMatcherService
    {
        public static NetworkLocationProfile? FindMatchingProfile(
            IEnumerable<NetworkLocationProfile> profiles,
            string? wifiSsid,
            string? gatewayIp,
            string? adapterId)
        {
            if (profiles == null) return null;
            var candidates = new[] { wifiSsid, gatewayIp, adapterId }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!.Trim())
                .ToArray();

            if (candidates.Length == 0) return null;

            foreach (var p in profiles)
            {
                if (!p.Enabled || string.IsNullOrWhiteSpace(p.MatchKey)) continue;
                string key = p.MatchKey.Trim();
                if (candidates.Any(c => string.Equals(c, key, StringComparison.OrdinalIgnoreCase)))
                    return p;
            }
            return null;
        }

        public static async Task<string> ApplyMatchedProfileAsync(
            NetSettings settings,
            NetworkLocationProfile profile,
            string? adapterName)
        {
            settings.BlockerAskMode = profile.EnableAskMode;
            await ShapingProfileService.ApplyProfileAndSyncAsync(settings, profile.ShapingProfile).ConfigureAwait(false);

            if (profile.BlockLocalNetworkShares)
            {
                EnsurePublicShareFilter(settings, enabled: true);
            }

            if (!string.IsNullOrWhiteSpace(profile.DnsPresetId) && !string.IsNullOrWhiteSpace(adapterName))
            {
                var preset = DnsService.Presets.FirstOrDefault(p =>
                    string.Equals(p.Id, profile.DnsPresetId, StringComparison.OrdinalIgnoreCase));
                if (preset != null)
                {
                    DnsService.ApplyPreset(adapterName, preset, enableDoh: true);
                }
            }

            SettingsService.Instance.Save(notify: false);
            return $"Applied network profile '{profile.Name}' ({profile.ShapingProfile})";
        }

        private static void EnsurePublicShareFilter(NetSettings settings, bool enabled)
        {
            const string id = "sys_pubshare";
            var existing = settings.CustomFilters.FirstOrDefault(f => f.Id == id);
            if (existing == null && enabled)
            {
                var rule = new CustomFilterRule
                {
                    Id = id,
                    Name = "Public Wi-Fi SMB/RPC Shield (445,139)",
                    Protocol = "TCP",
                    Ports = "135,139,445",
                    Zone = NetZone.LocalNetwork,
                    Direction = NetRuleDirection.Inbound,
                    Action = NetRuleAction.Block,
                    Enabled = true
                };
                settings.CustomFilters.Insert(0, rule);
                _ = FirewallAndQosService.ApplyFilterRuleAsync(rule, settings);
            }
            else if (existing != null)
            {
                existing.Enabled = enabled;
                _ = FirewallAndQosService.ApplyFilterRuleAsync(existing, settings);
            }
        }
    }
}
