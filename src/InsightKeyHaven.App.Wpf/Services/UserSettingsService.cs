using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class UserSettings
{
    public int AutoLockMinutes { get; set; } = 15;
    public bool LockOnWindowsLock { get; set; } = true;
    public int ClipboardClearSeconds { get; set; } = 30;
    public bool StartWithWindows { get; set; }
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public string GlobalHotkey { get; set; } = "Ctrl+Alt+K";
    public string Theme { get; set; } = "Dark";
    public string UiScale { get; set; } = "100%";
    public bool AutoBackupOnExit { get; set; }
    public string Language { get; set; } = "en";
}

public sealed class UserSettingsService
{
    private readonly AppPaths _paths;
    private readonly bool _applySystemIntegration;
    private readonly string _settingsFilePath;
    private UserSettings _currentSettings;

    public event Action<UserSettings>? SettingsChanged;

    public UserSettings Current => _currentSettings;

    public UserSettingsService(AppPaths paths, bool applySystemIntegration = true)
    {
        _paths = paths;
        _applySystemIntegration = applySystemIntegration;
        _paths.EnsureDirectories();
        _settingsFilePath = Path.Combine(_paths.ConfigurationDirectory, "settings.json");
        _currentSettings = LoadSettings();
    }

    public UserSettings LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                var json = File.ReadAllText(_settingsFilePath);
                var loaded = JsonSerializer.Deserialize<UserSettings>(json);
                if (loaded != null)
                {
                    _currentSettings = loaded;
                    return _currentSettings;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load user settings: {ex.Message}");
        }

        _currentSettings = new UserSettings();
        return _currentSettings;
    }

    private static readonly JsonSerializerOptions s_writeOptions = new() { WriteIndented = true };

    public void SaveSettings(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _currentSettings = settings;

        try
        {
            var json = JsonSerializer.Serialize(settings, s_writeOptions);
            File.WriteAllText(_settingsFilePath, json);

            if (_applySystemIntegration) ApplySystemStartupRegistry(settings.StartWithWindows);
            SettingsChanged?.Invoke(settings);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save user settings: {ex.Message}");
        }
    }

    private static void ApplySystemStartupRegistry(bool startWithWindows)
    {
        try
        {
            const string runKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
            const string appName = "InsightKeyHaven";
            using var key = Registry.CurrentUser.OpenSubKey(runKeyPath, writable: true);
            if (key == null) return;

            var processPath = Environment.ProcessPath;
            if (startWithWindows && !string.IsNullOrEmpty(processPath))
            {
                key.SetValue(appName, $"\"{processPath}\" --minimized");
            }
            else
            {
                if (key.GetValue(appName) != null)
                {
                    key.DeleteValue(appName, throwOnMissingValue: false);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to update Windows startup registry: {ex.Message}");
        }
    }
}
