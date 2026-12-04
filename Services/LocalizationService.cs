using System;
using System.Windows;

namespace CryoNet.Services
{
    public sealed class LocalizationService
    {
        public static LocalizationService Instance { get; } = new();

        public FlowDirection FlowDirection { get; private set; } = FlowDirection.LeftToRight;
        public event Action? LanguageChanged;

        public void Apply(string language)
        {
            bool isArabic = string.Equals(language, "العربية", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(language, "ar", StringComparison.OrdinalIgnoreCase);

            FlowDirection = isArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            string dictPath = isArabic ? "Resources/Strings.ar.xaml" : "Resources/Strings.en.xaml";

            var app = Application.Current;
            if (app != null)
            {
                var merged = app.Resources.MergedDictionaries;
                for (int i = merged.Count - 1; i >= 0; i--)
                {
                    string? src = merged[i].Source?.OriginalString;
                    if (src != null && (src.Contains("Strings.en.xaml", StringComparison.OrdinalIgnoreCase) ||
                                        src.Contains("Strings.ar.xaml", StringComparison.OrdinalIgnoreCase)))
                    {
                        merged.RemoveAt(i);
                    }
                }

                merged.Add(new ResourceDictionary { Source = new Uri(dictPath, UriKind.Relative) });
                foreach (Window win in app.Windows)
                {
                    win.FlowDirection = FlowDirection;
                }
            }

            LanguageChanged?.Invoke();
        }

        public static string Get(string key) =>
            Application.Current?.TryFindResource(key) is string s ? s : key;

        public static string Format(string key, params object[] args) =>
            string.Format(Get(key), args);
    }
}
