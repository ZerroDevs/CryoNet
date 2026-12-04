using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class ShapingProfileDescription
    {
        public ShapingProfile Profile { get; init; }
        public string Title { get; init; } = "";
        public string Summary { get; init; } = "";
    }

    /// <summary>
    /// Applies high-level user-friendly Traffic Shaping profiles inspired by cFosSpeed workflows.
    /// </summary>
    public static class ShapingProfileService
    {
        public static IReadOnlyList<ShapingProfileDescription> Profiles { get; } = new[]
        {
            new ShapingProfileDescription
            {
                Profile = ShapingProfile.Balanced,
                Title = "Balanced",
                Summary = "Standard priority weights with full line bandwidth."
            },
            new ShapingProfileDescription
            {
                Profile = ShapingProfile.Gaming,
                Title = "Gaming Low-Latency",
                Summary = "Favor Ping + Foreground Boost + Highest DSCP for games & VoIP."
            },
            new ShapingProfileDescription
            {
                Profile = ShapingProfile.Streaming,
                Title = "Streaming & Calls",
                Summary = "Prioritizes video calls & live streams with steady upload pacing."
            },
            new ShapingProfileDescription
            {
                Profile = ShapingProfile.MaxDownload,
                Title = "Max Download",
                Summary = "Disables latency throttling to maximize bulk download throughput."
            }
        };

        public static string ApplyProfileSettings(NetSettings settings, ShapingProfile profile)
        {
            settings.ActiveShapingProfile = profile;
            switch (profile)
            {
                case ShapingProfile.Gaming:
                    settings.GlobalPriorityEnabled = true;
                    settings.FavorPingMode = true;
                    settings.ForegroundBoostEnabled = true;
                    EnsurePortPresets(settings, prioritizeGaming: true, prioritizeVoip: true);
                    break;
                case ShapingProfile.Streaming:
                    settings.GlobalPriorityEnabled = true;
                    settings.FavorPingMode = true;
                    settings.ForegroundBoostEnabled = false;
                    EnsurePortPresets(settings, prioritizeGaming: false, prioritizeVoip: true);
                    break;
                case ShapingProfile.MaxDownload:
                    settings.FavorPingMode = false;
                    settings.ForegroundBoostEnabled = false;
                    break;
                default:
                    settings.FavorPingMode = false;
                    settings.ForegroundBoostEnabled = false;
                    break;
            }
            return DescribeProfile(profile);
        }

        public static async Task ApplyProfileAndSyncAsync(NetSettings settings, ShapingProfile profile)
        {
            ApplyProfileSettings(settings, profile);
            SettingsService.Instance.Save();
            await FirewallAndQosService.ApplyFavorPingCeilingAsync(settings).ConfigureAwait(false);
            await FirewallAndQosService.ApplyPortPriorityRulesAsync(settings).ConfigureAwait(false);
        }

        public static string DescribeProfile(ShapingProfile profile) =>
            Profiles.FirstOrDefault(p => p.Profile == profile)?.Title ?? profile.ToString();

        private static void EnsurePortPresets(NetSettings settings, bool prioritizeGaming, bool prioritizeVoip)
        {
            void Upsert(string name, string proto, string ports, NetPriorityLevel prio)
            {
                var existing = settings.PortPriorityRules.FirstOrDefault(p =>
                    string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
                if (existing == null)
                {
                    settings.PortPriorityRules.Add(new NetPortPresetRule
                    {
                        Name = name,
                        Protocol = proto,
                        PortSpec = ports,
                        Priority = prio,
                        Enabled = true
                    });
                }
                else
                {
                    existing.Priority = prio;
                    existing.Enabled = true;
                }
            }

            Upsert("DNS Lookups", "UDP", "53,853", NetPriorityLevel.Highest);
            if (prioritizeVoip) Upsert("VoIP / Discord / Teams", "UDP", "3478:3497,50000:50050", NetPriorityLevel.High);
            if (prioritizeGaming) Upsert("Steam / Source Games", "UDP", "27000:27050", NetPriorityLevel.High);
        }
    }
}
