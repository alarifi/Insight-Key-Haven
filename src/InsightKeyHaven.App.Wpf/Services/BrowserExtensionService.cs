using System;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Win32;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class BrowserExtensionService
{
    private static readonly JsonSerializerOptions s_jsonOptions = new() { WriteIndented = true };
    private readonly AppPaths _paths;

    public const string HostName = "com.insight.keyhaven";

    public BrowserExtensionService(AppPaths paths)
    {
        _paths = paths;
    }

    public static string GetNativeHostDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var hostDir = Path.Combine(localAppData, "InsightKeyHaven", "NativeHost");
        Directory.CreateDirectory(hostDir);
        return hostDir;
    }

    public static string GetManifestFilePath()
    {
        return Path.Combine(GetNativeHostDirectory(), $"{HostName}.json");
    }

    public static bool IsRegistered()
    {
        try
        {
            var manifestPath = GetManifestFilePath();
            if (!File.Exists(manifestPath)) return false;

            const string chromeKey = $@"Software\Google\Chrome\NativeMessagingHosts\{HostName}";
            using var key = Registry.CurrentUser.OpenSubKey(chromeKey);
            return key != null;
        }
        catch
        {
            return false;
        }
    }

    public void RegisterHost(string? customExePath = null, string? extensionId = null)
    {
        var hostDir = GetNativeHostDirectory();
        var baseDir = AppContext.BaseDirectory;

        // Deploy binary files to NativeHost directory to guarantee 100% pure ASCII path on C: drive
        var filesToCopy = Directory.EnumerateFiles(baseDir, "*", SearchOption.TopDirectoryOnly)
            .Where(path => Path.GetExtension(path).Equals(".dll", StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(path) is "InsightKeyHaven.exe" or "InsightKeyHaven.runtimeconfig.json" or "InsightKeyHaven.deps.json")
            .Select(Path.GetFileName).OfType<string>().ToArray();

        foreach (var file in filesToCopy)
        {
            var src = Path.Combine(baseDir, file);
            if (File.Exists(src))
            {
                try { File.Copy(src, Path.Combine(hostDir, file), overwrite: true); } catch { }
            }
        }

        var runtimesSrc = Path.Combine(baseDir, "runtimes");
        if (Directory.Exists(runtimesSrc))
        {
            CopyDirectory(runtimesSrc, Path.Combine(hostDir, "runtimes"));
        }

        var manifestPath = GetManifestFilePath();

        // Chromium native messaging strictly forbids wildcards (*) in allowed_origins.
        // It requires explicit extension IDs.
        var origins = new System.Collections.Generic.List<string>
        {
            "edge-extension://njbheeagbmedpeapcppihmmeofgiofae/",
            "chrome-extension://njbheeagbmedpeapcppihmmeofgiofae/",
            "chrome-extension://ldeenecanipgokbphlnkeadpkmlgphem/",
            "edge-extension://ldeenecanipgokbphlnkeadpkmlgphem/",
            "edge-extension://blmgfadcdnjdpjpoockgipjlmjpnidgm/",
            "chrome-extension://blmgfadcdnjdpjpoockgipjlmjpnidgm/"
        };

        if (!string.IsNullOrWhiteSpace(extensionId))
        {
            var cleanId = extensionId.Trim().Trim('/').ToLowerInvariant();
            var chromeOrigin = $"chrome-extension://{cleanId}/";
            var edgeOrigin = $"edge-extension://{cleanId}/";
            if (!origins.Contains(chromeOrigin)) origins.Add(chromeOrigin);
            if (!origins.Contains(edgeOrigin)) origins.Add(edgeOrigin);
        }

        // Use relative path: "InsightKeyHaven.exe" inside the same folder as the manifest.
        // This eliminates any encoding, special character, or path length issues in Chromium.
        var manifestData = new
        {
            name = HostName,
            description = "Insight KeyHaven Native Messaging Host for Chromium & Edge",
            path = "InsightKeyHaven.exe",
            type = "stdio",
            allowed_origins = origins.ToArray()
        };

        var json = JsonSerializer.Serialize(manifestData, s_jsonOptions);
        File.WriteAllText(manifestPath, json, new System.Text.UTF8Encoding(false));

        // Also write a copy to ConfigurationDirectory and portable base directory
        try
        {
            _paths.EnsureDirectories();
            var configManifest = Path.Combine(_paths.ConfigurationDirectory, $"{HostName}.json");
            File.WriteAllText(configManifest, json, new System.Text.UTF8Encoding(false));

            var portableManifest = Path.Combine(baseDir, $"{HostName}.json");
            File.WriteAllText(portableManifest, json, new System.Text.UTF8Encoding(false));
        }
        catch { }

        // Register in Windows Registry for Chrome, Edge, and Brave (User-level HKCU, no admin rights required!)
        RegisterRegistryKey($@"Software\Google\Chrome\NativeMessagingHosts\{HostName}", manifestPath);
        RegisterRegistryKey($@"Software\Microsoft\Edge\NativeMessagingHosts\{HostName}", manifestPath);
        RegisterRegistryKey($@"Software\BraveSoftware\Brave-Browser\NativeMessagingHosts\{HostName}", manifestPath);
    }

    private static void CopyDirectory(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (var file in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDir, file);
            var destPath = Path.Combine(targetDir, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            try { File.Copy(file, destPath, overwrite: true); } catch { }
        }
    }

    public static void UnregisterHost()
    {
        UnregisterRegistryKey($@"Software\Google\Chrome\NativeMessagingHosts\{HostName}");
        UnregisterRegistryKey($@"Software\Microsoft\Edge\NativeMessagingHosts\{HostName}");
        UnregisterRegistryKey($@"Software\BraveSoftware\Brave-Browser\NativeMessagingHosts\{HostName}");

        var manifestPath = GetManifestFilePath();
        if (File.Exists(manifestPath))
        {
            File.Delete(manifestPath);
        }
    }

    private static void RegisterRegistryKey(string subKeyPath, string manifestPath)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(subKeyPath);
            key?.SetValue(null, manifestPath); // Default string value
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to write registry key {subKeyPath}: {ex.Message}");
        }
    }

    private static void UnregisterRegistryKey(string subKeyPath)
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(subKeyPath, throwOnMissingSubKey: false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to delete registry key {subKeyPath}: {ex.Message}");
        }
    }
}
