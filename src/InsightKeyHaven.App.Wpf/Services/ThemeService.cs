using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace InsightKeyHaven.App.Wpf.Services;

public static class ThemeService
{
    public static string CurrentTheme { get; private set; } = "Dark";
    public static bool IsLight => string.Equals(CurrentTheme, "Light", StringComparison.OrdinalIgnoreCase);

    public static void ApplyTheme(string? themeName)
    {
        string target = string.Equals(themeName, "Light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark";
        CurrentTheme = target;

        var app = Application.Current;
        if (app == null) return;

        try
        {
            string uriStr = target == "Light" ? "Themes/Colors.Light.xaml" : "Themes/Colors.xaml";
            var nextDict = new ResourceDictionary { Source = new Uri(uriStr, UriKind.Relative) };

            var merged = app.Resources.MergedDictionaries;
            var existing = merged.FirstOrDefault(d =>
                d.Source != null &&
                (d.Source.OriginalString.Contains("Colors.xaml", StringComparison.OrdinalIgnoreCase) ||
                 d.Source.OriginalString.Contains("Colors.Light.xaml", StringComparison.OrdinalIgnoreCase)));

            if (existing != null)
            {
                int idx = merged.IndexOf(existing);
                merged[idx] = nextDict;
            }
            else
            {
                merged.Insert(0, nextDict);
            }

            // Update live SolidColorBrush instances so StaticResource bindings also reflect the theme
            foreach (var key in nextDict.Keys)
            {
                if (nextDict[key] is SolidColorBrush newBrush &&
                    app.Resources[key] is SolidColorBrush liveBrush &&
                    !liveBrush.IsFrozen)
                {
                    liveBrush.Color = newBrush.Color;
                }
            }
        }
        catch
        {
        }
    }
}
