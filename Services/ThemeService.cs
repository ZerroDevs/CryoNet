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

        public static event Action? ThemeChanged;

        public static void Apply(string theme, string accentPreset = "CryoBlue", string borderPreset = "Copper")
        {
            bool isDark = ResolveIsDark(theme);
            string dictPath = isDark ? "Resources/ColorsDark.xaml" : "Resources/ColorsLight.xaml";

            var app = Application.Current;
            if (app == null) return;

            var merged = app.Resources.MergedDictionaries;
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
            if (string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase)) return true;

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
