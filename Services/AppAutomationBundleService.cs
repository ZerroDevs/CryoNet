using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CryoNet.Models;

namespace CryoNet.Services
{
    public sealed class BundleEvaluationResult
    {
        public List<AppNetworkEntry> BoostApps { get; } = new();
        public List<(AppNetworkEntry App, int CapKbps)> CapApps { get; } = new();
        public List<string> RestoreExes { get; } = new();
        public List<string> ActiveBundleNames { get; } = new();
    }

    public sealed class AppAutomationBundleService
    {
        private readonly Dictionary<string, string> _appliedTempExes = new(StringComparer.OrdinalIgnoreCase);

        public static List<AppAutomationBundle> CreateSeedTemplates() => new()
        {
            new AppAutomationBundle
            {
                Name = "OBS Streaming Bundle",
                TriggerProcess = "obs64",
                BoostExesCsv = "obs64,discord",
                CapExesCsv = "steam,onedrive,qbittorrent",
                CapKbps = 250,
                Enabled = true
            },
            new AppAutomationBundle
            {
                Name = "CS2 Competitive Bundle",
                TriggerProcess = "cs2",
                BoostExesCsv = "cs2,discord",
                CapExesCsv = "steamwebhelper,onedrive,chrome",
                CapKbps = 200,
                Enabled = true
            },
            new AppAutomationBundle
            {
                Name = "Zoom / Teams Call Bundle",
                TriggerProcess = "zoom",
                BoostExesCsv = "zoom,ms-teams",
                CapExesCsv = "steam,epicgameslauncher,onedrive",
                CapKbps = 250,
                Enabled = true
            }
        };

        public BundleEvaluationResult EvaluateActiveBundles(NetSettings settings, IReadOnlyList<AppNetworkEntry> apps)
        {
            var result = new BundleEvaluationResult();
            var desiredExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var bundle in settings.AutomationBundles.Where(b => b.Enabled && !string.IsNullOrWhiteSpace(b.TriggerProcess)))
            {
                string trigger = Path.GetFileNameWithoutExtension(bundle.TriggerProcess.Trim());
                bool triggered = apps.Any(a =>
                    string.Equals(Path.GetFileNameWithoutExtension(a.ExePath), trigger, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a.AppName, trigger, StringComparison.OrdinalIgnoreCase));

                if (!triggered) continue;
                result.ActiveBundleNames.Add(bundle.Name);

                var boosts = SplitTokens(bundle.BoostExesCsv);
                var caps = SplitTokens(bundle.CapExesCsv);

                foreach (var app in apps)
                {
                    if (string.IsNullOrWhiteSpace(app.ExePath)) continue;
                    if (settings.AppRules.ContainsKey(app.ExePath)) continue;

                    string pName = Path.GetFileNameWithoutExtension(app.ExePath);
                    if (boosts.Contains(pName) || boosts.Contains(app.AppName))
                    {
                        desiredExes.Add(app.ExePath);
                        if (!_appliedTempExes.TryGetValue(app.ExePath, out var tag) || tag != "BOOST")
                        {
                            _appliedTempExes[app.ExePath] = "BOOST";
                            result.BoostApps.Add(app);
                        }
                    }
                    else if (caps.Contains(pName) || caps.Contains(app.AppName))
                    {
                        desiredExes.Add(app.ExePath);
                        string tagVal = $"CAP:{bundle.CapKbps}";
                        if (!_appliedTempExes.TryGetValue(app.ExePath, out var tag) || tag != tagVal)
                        {
                            _appliedTempExes[app.ExePath] = tagVal;
                            result.CapApps.Add((app, Math.Max(32, bundle.CapKbps)));
                        }
                    }
                }
            }

            foreach (string prevExe in _appliedTempExes.Keys.ToList())
            {
                if (!desiredExes.Contains(prevExe))
                {
                    _appliedTempExes.Remove(prevExe);
                    result.RestoreExes.Add(prevExe);
                }
            }

            return result;
        }

        private static HashSet<string> SplitTokens(string csv)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                set.Add(Path.GetFileNameWithoutExtension(raw));
            }
            return set;
        }
    }
}
