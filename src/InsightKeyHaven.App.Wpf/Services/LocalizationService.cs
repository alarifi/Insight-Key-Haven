using System;
using System.Linq;
using System.Windows;

namespace InsightKeyHaven.App.Wpf.Services;

public static class LocalizationService
{
    public static event Action<string>? LanguageChanged;

    public static string CurrentLanguage { get; private set; } = "en";
    public static bool IsArabic => string.Equals(CurrentLanguage, "ar", StringComparison.OrdinalIgnoreCase);

    public static string T(string english, string arabic) => IsArabic ? arabic : english;

    public static void ApplyLanguage(string? languageCode)
    {
        string lang = string.Equals(languageCode, "ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";
        CurrentLanguage = lang;

        var app = Application.Current;
        if (app == null) return;

        try
        {
            var merged = app.Resources.MergedDictionaries;
            var existing = merged.FirstOrDefault(d =>
                d.Source != null &&
                (d.Source.OriginalString.Contains("Strings.en.xaml", StringComparison.OrdinalIgnoreCase) ||
                 d.Source.OriginalString.Contains("Strings.ar.xaml", StringComparison.OrdinalIgnoreCase)));

            var nextDict = new ResourceDictionary
            {
                Source = new Uri($"Themes/Strings.{lang}.xaml", UriKind.Relative)
            };

            if (existing != null)
            {
                int idx = merged.IndexOf(existing);
                merged[idx] = nextDict;
            }
            else
            {
                merged.Add(nextDict);
            }

            if (app.MainWindow != null)
            {
                app.MainWindow.FlowDirection = lang == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            }
        }
        catch
        {
        }

        LanguageChanged?.Invoke(lang);
    }
}
