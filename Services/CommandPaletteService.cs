using System;
using System.Collections.Generic;
using System.Linq;

namespace CryoNet.Services
{
    public enum PaletteActionKind
    {
        None,
        BlockApp,
        AllowApp,
        CapApp,
        FocusMinutes,
        DnsPreset,
        FreezeToggle,
        ThemeSwitch,
        TraceHost,
        SwitchTab,
        SnoozeRules,
        LanOnlyApp,
        ExportIspReport,
        RepairFlush,
        DiscoverMtu,
        ProbeRegions,
        ToggleSimpleMode,
        HotspotAction
    }

    public sealed class ParsedPaletteCommand
    {
        public PaletteActionKind Kind { get; init; }
        public string Target { get; init; } = "";
        public int NumericArg { get; init; }
        public bool BoolArg { get; init; }
    }

    public sealed class PaletteSuggestion
    {
        public string CommandText { get; init; } = "";
        public string Description { get; init; } = "";
    }

    public static class CommandPaletteService
    {
        public static IReadOnlyList<PaletteSuggestion> DefaultSuggestions { get; } = new[]
        {
            new PaletteSuggestion { CommandText = "focus 30", Description = "Lock Gaming QoS & boost foreground app for 30 min" },
            new PaletteSuggestion { CommandText = "snooze 15", Description = "Temporarily pause all blocks, caps & schedules for 15 min" },
            new PaletteSuggestion { CommandText = "lanonly chrome", Description = "Allow LocalNetwork only (block Internet WAN) for app" },
            new PaletteSuggestion { CommandText = "report", Description = "Export 1-click printable ISP Support Diagnostic HTML Report" },
            new PaletteSuggestion { CommandText = "repair", Description = "Flush DNS & ARP cache (1-click network repair)" },
            new PaletteSuggestion { CommandText = "mtu", Description = "Run Path MTU Discovery (eliminate fragmentation)" },
            new PaletteSuggestion { CommandText = "regions", Description = "Probe live RTT to EU, US East, Middle East & Asia game regions" },
            new PaletteSuggestion { CommandText = "simple", Description = "Switch to Simple Mode (clean essentials view)" },
            new PaletteSuggestion { CommandText = "pro", Description = "Switch to Pro Mode (all advanced tools)" },
            new PaletteSuggestion { CommandText = "freeze", Description = "Toggle Emergency Internet Freeze (Kill-Switch)" },
            new PaletteSuggestion { CommandText = "dns cloudflare", Description = "Switch active adapter DNS to Cloudflare (1.1.1.1)" },
            new PaletteSuggestion { CommandText = "dns quad9", Description = "Switch active adapter DNS to Quad9 (9.9.9.9)" },
            new PaletteSuggestion { CommandText = "dns dhcp", Description = "Restore automatic ISP / DHCP DNS" },
            new PaletteSuggestion { CommandText = "theme nord", Description = "Switch UI theme to Nordic Steel" },
            new PaletteSuggestion { CommandText = "theme dark", Description = "Switch UI theme to Obsidian Slate" },
            new PaletteSuggestion { CommandText = "theme cryotray", Description = "Switch UI theme to CryoTray Graphite & Copper" },
            new PaletteSuggestion { CommandText = "theme warmpaper", Description = "Switch UI theme to CryoTray Warm Paper (Light)" },
            new PaletteSuggestion { CommandText = "block chrome", Description = "Block outbound/inbound traffic for matching app" },
            new PaletteSuggestion { CommandText = "cap steam 500", Description = "Throttle matching app download/upload to KB/s" },
            new PaletteSuggestion { CommandText = "trace 1.1.1.1", Description = "Run Visual Traceroute to host on Monitor" },
            new PaletteSuggestion { CommandText = "tab apps", Description = "Jump to Apps & Tree" },
            new PaletteSuggestion { CommandText = "tab rules", Description = "Jump to Filters, Automation & Security" },
            new PaletteSuggestion { CommandText = "tab stats", Description = "Jump to Stats, Logs & 24x7 Heatmap" },
            new PaletteSuggestion { CommandText = "tab dns", Description = "Jump to DNS & Wi-Fi" },
            new PaletteSuggestion { CommandText = "hotspot start", Description = "Start Windows Mobile Hotspot" },
            new PaletteSuggestion { CommandText = "hotspot stop", Description = "Stop Windows Mobile Hotspot" },
            new PaletteSuggestion { CommandText = "hotspot repair", Description = "Repair Windows ICS (SharedAccess + icssvc)" },
        };

        public static List<PaletteSuggestion> FilterSuggestions(
            string query,
            IReadOnlyList<string>? activeAppNames = null,
            IReadOnlyList<string>? recentCommands = null)
        {
            string q = (query ?? "").Trim();
            var results = new List<PaletteSuggestion>();

            if (string.IsNullOrEmpty(q))
            {
                if (recentCommands != null)
                {
                    foreach (var cmd in recentCommands.Where(c => !string.IsNullOrWhiteSpace(c)).Take(4))
                    {
                        results.Add(new PaletteSuggestion { CommandText = cmd, Description = "Recent command" });
                    }
                }
                foreach (var s in DefaultSuggestions)
                {
                    if (!results.Any(r => r.CommandText.Equals(s.CommandText, StringComparison.OrdinalIgnoreCase)))
                        results.Add(s);
                }
                return results;
            }

            if (activeAppNames != null && activeAppNames.Count > 0)
            {
                string lower = q.ToLowerInvariant();
                string? verb = lower.StartsWith("cap ") ? "cap"
                    : lower.StartsWith("block ") ? "block"
                    : lower.StartsWith("allow ") ? "allow"
                    : null;
                if (verb != null)
                {
                    string appFrag = q[(verb.Length + 1)..].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
                    foreach (var app in activeAppNames
                        .Where(a => !string.IsNullOrWhiteSpace(a))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Where(a => string.IsNullOrEmpty(appFrag) || a.Contains(appFrag, StringComparison.OrdinalIgnoreCase))
                        .Take(6))
                    {
                        string cmdText = verb == "cap" ? $"cap {app} 250" : $"{verb} {app}";
                        string desc = verb == "cap"
                            ? $"Throttle running app {app} to 250 KB/s"
                            : $"{(verb == "block" ? "Block" : "Allow")} running app {app}";
                        results.Add(new PaletteSuggestion { CommandText = cmdText, Description = desc });
                    }
                }
            }

            foreach (var s in DefaultSuggestions
                .Where(s => s.CommandText.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                            s.Description.Contains(q, StringComparison.OrdinalIgnoreCase)))
            {
                if (!results.Any(r => r.CommandText.Equals(s.CommandText, StringComparison.OrdinalIgnoreCase)))
                    results.Add(s);
            }
            return results;
        }

        public static ParsedPaletteCommand ParseCommand(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return new ParsedPaletteCommand { Kind = PaletteActionKind.None };
            var parts = input.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return new ParsedPaletteCommand { Kind = PaletteActionKind.None };

            string verb = parts[0].ToLowerInvariant();
            string arg1 = parts.Length > 1 ? parts[1].Trim() : "";
            string arg2 = parts.Length > 2 ? parts[2].Trim() : "";

            switch (verb)
            {
                case "block" when !string.IsNullOrEmpty(arg1):
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.BlockApp, Target = arg1 };
                case "allow" when !string.IsNullOrEmpty(arg1):
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.AllowApp, Target = arg1 };
                case "cap" when !string.IsNullOrEmpty(arg1):
                    int kbps = int.TryParse(arg2, out int k) ? Math.Max(32, k) : 250;
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.CapApp, Target = arg1, NumericArg = kbps };
                case "focus":
                    int mins = int.TryParse(arg1, out int m) ? Math.Clamp(m, 1, 240) : 30;
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.FocusMinutes, NumericArg = mins };
                case "dns" when !string.IsNullOrEmpty(arg1):
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.DnsPreset, Target = arg1.ToLowerInvariant() };
                case "freeze":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.FreezeToggle, BoolArg = true };
                case "unfreeze":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.FreezeToggle, BoolArg = false };
                case "theme" when !string.IsNullOrEmpty(arg1):
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.ThemeSwitch, Target = arg1.ToLowerInvariant() };
                case "trace":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.TraceHost, Target = string.IsNullOrEmpty(arg1) ? "1.1.1.1" : arg1 };
                case "tab" when !string.IsNullOrEmpty(arg1):
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.SwitchTab, Target = arg1.ToLowerInvariant() };
                case "snooze":
                    int sMins = int.TryParse(arg1, out int sm) ? Math.Clamp(sm, 1, 180) : 15;
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.SnoozeRules, NumericArg = sMins };
                case "lanonly" when !string.IsNullOrEmpty(arg1):
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.LanOnlyApp, Target = arg1 };
                case "report":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.ExportIspReport };
                case "repair":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.RepairFlush };
                case "mtu":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.DiscoverMtu };
                case "regions":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.ProbeRegions };
                case "simple":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.ToggleSimpleMode, BoolArg = true };
                case "pro":
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.ToggleSimpleMode, BoolArg = false };
                case "hotspot":
                    string hArg = arg1.ToLowerInvariant();
                    if (hArg is "start" or "on")
                        return new ParsedPaletteCommand { Kind = PaletteActionKind.HotspotAction, Target = "start" };
                    if (hArg is "stop" or "off")
                        return new ParsedPaletteCommand { Kind = PaletteActionKind.HotspotAction, Target = "stop" };
                    if (hArg is "repair" or "ics")
                        return new ParsedPaletteCommand { Kind = PaletteActionKind.HotspotAction, Target = "repair" };
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.SwitchTab, Target = "hotspot" };
                default:
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.None };
            }
        }
    }
}
