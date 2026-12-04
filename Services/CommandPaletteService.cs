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
        SwitchTab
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
        };

        public static List<PaletteSuggestion> FilterSuggestions(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return DefaultSuggestions.ToList();
            string q = query.Trim();
            return DefaultSuggestions
                .Where(s => s.CommandText.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                            s.Description.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToList();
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
                default:
                    return new ParsedPaletteCommand { Kind = PaletteActionKind.None };
            }
        }
    }
}
