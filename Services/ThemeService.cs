using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace CryoNet.Services
{
    public static class ThemeService
    {
        public static IReadOnlyDictionary<string, string> AccentPresets { get; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CryoBlue"] = "#2B88D8",
                ["Cyan"] = "#06B6D4",
                ["Emerald"] = "#10B981",
                ["Violet"] = "#8B5CF6",
                ["Amber"] = "#F59E0B",
                ["Rose"] = "#F43F5E"
            };

        public static IReadOnlyDictionary<string, string> BorderPresets { get; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Copper"] = "#C26A47",   // CryoTray signature warm copper border
                ["CryoBlue"] = "#2B88D8",
                ["Cyan"] = "#06B6D4",
                ["Emerald"] = "#10B981",
                ["Violet"] = "#8B5CF6",
                ["Crimson"] = "#E11D48"
            };

        private static readonly Dictionary<string, Dictionary<string, string>> ThemeSurfaceOverrides =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["CryoTray"] = new()
                {
                    ["WindowBackgroundBrush"] = "#141414",
                    ["TitleBarBackgroundBrush"] = "#141414",
                    ["SidebarBackgroundBrush"] = "#181818",
                    ["SidebarActiveBgBrush"] = "#2A1F1A",
                    ["HeaderBackgroundBrush"] = "#1B1B1B",
                    ["SegmentBgBrush"] = "#121212",
                    ["CardBackgroundBrush"] = "#242424",
                    ["CardAltBackgroundBrush"] = "#262626",
                    ["InsetBackgroundBrush"] = "#121212",
                    ["ChartBackgroundBrush"] = "#0D0D0D",
                    ["ChartGridBrush"] = "#2A2A2A",
                    ["InputBackgroundBrush"] = "#1E1E1E",
                    ["InputBorderBrush"] = "#4A4A4A",
                    ["HoverBackgroundBrush"] = "#2D2D2D",
                    ["DividerBrush"] = "#2B2B2B",
                    ["BorderStrongBrush"] = "#3D3D3D",
                },
                ["CryoUtils"] = new()
                {
                    ["WindowBackgroundBrush"] = "#141414",
                    ["TitleBarBackgroundBrush"] = "#141414",
                    ["SidebarBackgroundBrush"] = "#1B1B1B",
                    ["SidebarActiveBgBrush"] = "#1E3A4A",
                    ["HeaderBackgroundBrush"] = "#1B1B1B",
                    ["SegmentBgBrush"] = "#121212",
                    ["CardBackgroundBrush"] = "#242424",
                    ["CardAltBackgroundBrush"] = "#262626",
                    ["InsetBackgroundBrush"] = "#121212",
                    ["ChartBackgroundBrush"] = "#0D0D0D",
                    ["ChartGridBrush"] = "#262626",
                    ["InputBackgroundBrush"] = "#1E1E1E",
                    ["InputBorderBrush"] = "#4A4A4A",
                    ["HoverBackgroundBrush"] = "#2A2A2A",
                    ["DividerBrush"] = "#2A2A2A",
                    ["BorderStrongBrush"] = "#383838",
                },
                ["Midnight"] = new()
                {
                    ["WindowBackgroundBrush"] = "#05070D",
                    ["TitleBarBackgroundBrush"] = "#070A13",
                    ["SidebarBackgroundBrush"] = "#090E1A",
                    ["SidebarActiveBgBrush"] = "#162440",
                    ["HeaderBackgroundBrush"] = "#0A101E",
                    ["SegmentBgBrush"] = "#070B14",
                    ["CardBackgroundBrush"] = "#101729",
                    ["CardAltBackgroundBrush"] = "#141D33",
                    ["InsetBackgroundBrush"] = "#080C16",
                    ["ChartBackgroundBrush"] = "#04060B",
                    ["ChartGridBrush"] = "#18223A",
                    ["InputBackgroundBrush"] = "#0B1120",
                    ["InputBorderBrush"] = "#283757",
                    ["HoverBackgroundBrush"] = "#182238",
                    ["DividerBrush"] = "#182238",
                    ["BorderStrongBrush"] = "#2A3958",
                },
                ["Nord"] = new()
                {
                    ["WindowBackgroundBrush"] = "#191E28",
                    ["TitleBarBackgroundBrush"] = "#1C222D",
                    ["SidebarBackgroundBrush"] = "#202734",
                    ["SidebarActiveBgBrush"] = "#2E3A4E",
                    ["HeaderBackgroundBrush"] = "#222936",
                    ["SegmentBgBrush"] = "#181D27",
                    ["CardBackgroundBrush"] = "#252E3D",
                    ["CardAltBackgroundBrush"] = "#293344",
                    ["InsetBackgroundBrush"] = "#1D2430",
                    ["ChartBackgroundBrush"] = "#141922",
                    ["ChartGridBrush"] = "#2D3748",
                    ["InputBackgroundBrush"] = "#1E2532",
                    ["InputBorderBrush"] = "#3E4C63",
                    ["HoverBackgroundBrush"] = "#2E384A",
                    ["DividerBrush"] = "#2E384A",
                    ["BorderStrongBrush"] = "#435168",
                },
                ["WarmPaper"] = new()
                {
                    ["WindowBackgroundBrush"] = "#F5F3EF",
                    ["TitleBarBackgroundBrush"] = "#F5F3EF",
                    ["SidebarBackgroundBrush"] = "#EDEAE4",
                    ["SidebarActiveBgBrush"] = "#E2DCD2",
                    ["HeaderBackgroundBrush"] = "#EDEAE4",
                    ["SegmentBgBrush"] = "#E4DFD6",
                    ["CardBackgroundBrush"] = "#FAF8F4",
                    ["CardAltBackgroundBrush"] = "#F1EDE6",
                    ["InsetBackgroundBrush"] = "#EFECE5",
                    ["ChartBackgroundBrush"] = "#FBF9F5",
                    ["ChartGridBrush"] = "#DDD7CD",
                    ["InputBackgroundBrush"] = "#FFFFFF",
                    ["InputBorderBrush"] = "#B9B1A5",
                    ["HoverBackgroundBrush"] = "#E8E4DC",
                    ["DividerBrush"] = "#DDD7CD",
                    ["BorderStrongBrush"] = "#C4BCB0",
                    ["TextTitleBrush"] = "#2A2723",
                    ["TextPrimaryBrush"] = "#1C1A17",
                    ["TextSecondaryBrush"] = "#5C564D",
                    ["TextMutedBrush"] = "#7D776D",
                },
            };

        private static readonly HashSet<string> AllOverrideKeys = BuildAllOverrideKeys();
        private static ResourceDictionary? _activeOverrideDict;

        private static HashSet<string> BuildAllOverrideKeys()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var dict in ThemeSurfaceOverrides.Values)
            {
                foreach (string k in dict.Keys) set.Add(k);
            }
            return set;
        }

        public static event Action? ThemeChanged;

        public static void Apply(string theme, string accentPreset = "CryoBlue", string borderPreset = "Copper")
        {
            bool isDark = ResolveIsDark(theme);
            string dictPath = isDark ? "Resources/ColorsDark.xaml" : "Resources/ColorsLight.xaml";

            var app = Application.Current;
            if (app == null) return;

            var merged = app.Resources.MergedDictionaries;
            if (_activeOverrideDict != null)
            {
                merged.Remove(_activeOverrideDict);
                _activeOverrideDict = null;
            }
            foreach (string k in AllOverrideKeys)
            {
                if (app.Resources.Contains(k)) app.Resources.Remove(k);
            }

            for (int i = merged.Count - 1; i >= 0; i--)
            {
                string? src = merged[i].Source?.OriginalString;
                if (src != null && (src.Contains("ColorsDark.xaml", StringComparison.OrdinalIgnoreCase) ||
                                    src.Contains("ColorsLight.xaml", StringComparison.OrdinalIgnoreCase)))
                {
                    merged.RemoveAt(i);
                }
            }

            merged.Add(new ResourceDictionary { Source = new Uri(dictPath, UriKind.Relative) });

            if (!string.IsNullOrWhiteSpace(theme) && ThemeSurfaceOverrides.TryGetValue(theme, out var overrides))
            {
                var overrideDict = new ResourceDictionary();
                foreach (var kv in overrides)
                {
                    var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(kv.Value));
                    b.Freeze();
                    overrideDict[kv.Key] = b;
                }
                _activeOverrideDict = overrideDict;
                merged.Add(overrideDict);
            }

            string accentHex = AccentPresets.TryGetValue(accentPreset ?? "CryoBlue", out string? foundA) ? foundA : "#2B88D8";
            var accentBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accentHex));
            accentBrush.Freeze();
            app.Resources["AccentBrush"] = accentBrush;
            app.Resources["AccentTextBrush"] = accentBrush;

            string borderHex = BorderPresets.TryGetValue(borderPreset ?? "Copper", out string? foundB) ? foundB : "#C26A47";
            var borderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(borderHex));
            borderBrush.Freeze();
            app.Resources["WindowBorderBrush"] = borderBrush;

            ThemeChanged?.Invoke();
        }

        private static bool ResolveIsDark(string theme)
        {
            if (string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(theme, "WarmPaper", StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(theme, "CryoTray", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(theme, "CryoUtils", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(theme, "Midnight", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(theme, "Nord", StringComparison.OrdinalIgnoreCase)) return true;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                if (key?.GetValue("AppsUseLightTheme") is int val) return val == 0;
            }
            catch
            {
            }

            return true;
        }
    }
}
