using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class LocalIconService
{
    private readonly AppPaths _appPaths;
    private static readonly ConcurrentDictionary<string, ImageSource?> s_iconCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly System.Text.Json.JsonSerializerOptions s_jsonOptions = new() { WriteIndented = true };
    private static LocalIconService? s_default;
    public static LocalIconService Default => s_default ??= new LocalIconService(new AppPaths());

    private readonly ConcurrentDictionary<string, string> _brandIcons = new(StringComparer.OrdinalIgnoreCase);

    public LocalIconService(AppPaths appPaths)
    {
        _appPaths = appPaths ?? throw new ArgumentNullException(nameof(appPaths));
        _appPaths.EnsureDirectories();
        s_default = this;
        LoadBrandIcons();
    }

    public static string GetVendorIconUri(string? vendor)
    {
        if (string.IsNullOrWhiteSpace(vendor))
        {
            return "/Assets/Icons/application.png";
        }

        string v = vendor.Trim();
        if (v.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) || v.Contains("Office", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/31_office_logo.png";
        if (v.Contains("Adobe", StringComparison.OrdinalIgnoreCase) || v.Contains("Photoshop", StringComparison.OrdinalIgnoreCase) || v.Contains("Illustrator", StringComparison.OrdinalIgnoreCase) || v.Contains("Acrobat", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/32_photoshop.png";
        if (v.Contains("Chrome", StringComparison.OrdinalIgnoreCase) || v.Contains("Google", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/29_chrome_browser.png";
        if (v.Contains("Edge", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/28_edge_browser.png";
        if (v.Contains("Windows", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/30_windows_monitor.png";
        if (v.Contains("SoftOrbits", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/09_cube_tools.png";
        if (v.Contains("Aiseesoft", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/43_hierarchy.png";
        if (v.Contains("Ascomp", StringComparison.OrdinalIgnoreCase) || v.Contains("4Easysoft", StringComparison.OrdinalIgnoreCase) || v.Contains("EaseUS", StringComparison.OrdinalIgnoreCase) || v.Contains("JetBrains", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/23_package_cube.png";
        if (v.Contains("Kaspersky", StringComparison.OrdinalIgnoreCase) || v.Contains("Bitdefender", StringComparison.OrdinalIgnoreCase) || v.Contains("Malwarebytes", StringComparison.OrdinalIgnoreCase) || v.Contains("Avast", StringComparison.OrdinalIgnoreCase))
            return "/Assets/Icons/07_verified_shield.png";

        return "/Assets/Icons/application.png";
    }

    public static ImageSource? GetCachedImage(string? uriString, int decodePixelWidth = 48)
    {
        if (string.IsNullOrWhiteSpace(uriString)) return null;

        return s_iconCache.GetOrAdd(uriString, uri =>
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                if (uri.StartsWith("/Assets/", StringComparison.OrdinalIgnoreCase))
                {
                    bitmap.UriSource = new Uri($"pack://application:,,,{uri}", UriKind.Absolute);
                }
                else if (File.Exists(uri))
                {
                    bitmap.UriSource = new Uri(uri, UriKind.Absolute);
                }
                else
                {
                    return null;
                }
                bitmap.DecodePixelWidth = decodePixelWidth;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bitmap.EndInit();
                if (bitmap.CanFreeze) bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        });
    }

    public async Task<string> SaveCustomIconAsync(byte[] imageBytes, string extension, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(imageBytes);
        if (imageBytes.Length == 0) throw new ArgumentException("بيانات الصورة فارغة", nameof(imageBytes));

        byte[] hash = SHA256.HashData(imageBytes);
        string hashHex = Convert.ToHexString(hash).ToLowerInvariant();
        string ext = string.IsNullOrWhiteSpace(extension) ? ".png" : extension.Trim();
        if (!ext.StartsWith('.')) ext = "." + ext;

        string targetFileName = $"{hashHex}{ext}";
        string fullPath = Path.Combine(_appPaths.IconsDirectory, targetFileName);

        if (!File.Exists(fullPath))
        {
            await File.WriteAllBytesAsync(fullPath, imageBytes, ct);
        }

        return targetFileName;
    }

    public string? ResolveIconFilePath(string? iconKey)
    {
        if (string.IsNullOrWhiteSpace(iconKey)) return null;
        if (iconKey.StartsWith("/Assets/", StringComparison.OrdinalIgnoreCase)) return iconKey;

        string fullPath = Path.Combine(_appPaths.IconsDirectory, iconKey);
        return File.Exists(fullPath) ? fullPath : null;
    }

    private void LoadBrandIcons()
    {
        try
        {
            string file = Path.Combine(_appPaths.ConfigurationDirectory, "brand_icons.json");
            if (File.Exists(file))
            {
                string json = File.ReadAllText(file);
                var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (dict != null)
                {
                    foreach (var kvp in dict) _brandIcons[kvp.Key] = kvp.Value;
                }
            }
        }
        catch
        {
        }
    }

    private void SaveBrandIcons()
    {
        try
        {
            string file = Path.Combine(_appPaths.ConfigurationDirectory, "brand_icons.json");
            string json = System.Text.Json.JsonSerializer.Serialize(_brandIcons, s_jsonOptions);
            File.WriteAllText(file, json);
        }
        catch
        {
        }
    }

    public string? GetBrandIconPath(string? brandName)
    {
        if (string.IsNullOrWhiteSpace(brandName)) return null;
        if (_brandIcons.TryGetValue(brandName.Trim(), out var iconKey))
        {
            return ResolveIconFilePath(iconKey);
        }
        return null;
    }

    public async Task<string> SetBrandCustomIconFromFileAsync(string brandName, string sourceFilePath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(brandName);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);

        byte[] bytes = await File.ReadAllBytesAsync(sourceFilePath, ct);
        string ext = Path.GetExtension(sourceFilePath);
        string iconFileName = await SaveCustomIconAsync(bytes, ext, ct);

        _brandIcons[brandName.Trim()] = iconFileName;
        SaveBrandIcons();
        return iconFileName;
    }

    public void RemoveBrandCustomIcon(string brandName)
    {
        if (string.IsNullOrWhiteSpace(brandName)) return;
        if (_brandIcons.TryRemove(brandName.Trim(), out _))
        {
            SaveBrandIcons();
        }
    }

    public async Task<string> SaveCustomIconFromFileAsync(string sourceFilePath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        byte[] bytes = await File.ReadAllBytesAsync(sourceFilePath, ct);
        string ext = Path.GetExtension(sourceFilePath);
        return await SaveCustomIconAsync(bytes, ext, ct);
    }

    public static (string ProductName, string CompanyName, string InstallDir) ReadExeMetadata(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            return (string.Empty, string.Empty, string.Empty);
        }

        string installDir = Path.GetDirectoryName(exePath) ?? string.Empty;
        string fallbackName = Path.GetFileNameWithoutExtension(exePath);

        try
        {
            var info = FileVersionInfo.GetVersionInfo(exePath);
            string productName = !string.IsNullOrWhiteSpace(info.ProductName)
                ? info.ProductName.Trim()
                : (!string.IsNullOrWhiteSpace(info.FileDescription) ? info.FileDescription.Trim() : fallbackName);
            string companyName = info.CompanyName?.Trim() ?? string.Empty;
            return (productName, companyName, installDir);
        }
        catch
        {
            return (fallbackName, string.Empty, installDir);
        }
    }

    public async Task<string?> ExtractAndSaveExeIconAsync(string exePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return null;

        IntPtr[] largeIcons = new IntPtr[1];
        IntPtr[] smallIcons = new IntPtr[1];
        uint extracted = ExtractIconExW(exePath, 0, largeIcons, smallIcons, 1);

        IntPtr hIcon = largeIcons[0] != IntPtr.Zero ? largeIcons[0] : smallIcons[0];
        if (extracted == 0 || hIcon == IntPtr.Zero)
            return null;

        try
        {
            byte[] pngBytes = Array.Empty<byte>();
            var dispatcher = Application.Current?.Dispatcher;

            void ConvertToPng()
            {
                var bitmapSource = Imaging.CreateBitmapSourceFromHIcon(
                    hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                using var ms = new MemoryStream();
                encoder.Save(ms);
                pngBytes = ms.ToArray();
            }

            if (dispatcher != null && !dispatcher.CheckAccess())
                dispatcher.Invoke(ConvertToPng);
            else
                ConvertToPng();

            if (pngBytes.Length == 0)
                return null;

            return await SaveCustomIconAsync(pngBytes, ".png", ct).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
        finally
        {
            if (largeIcons[0] != IntPtr.Zero) _ = DestroyIcon(largeIcons[0]);
            if (smallIcons[0] != IntPtr.Zero) _ = DestroyIcon(smallIcons[0]);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint ExtractIconExW(string lpszFile, int nIconIndex, IntPtr[] phiconLarge, IntPtr[] phiconSmall, uint nIcons);

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
