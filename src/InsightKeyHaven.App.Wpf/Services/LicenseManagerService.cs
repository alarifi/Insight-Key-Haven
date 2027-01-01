using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class LocalLicenseState
{
    public bool IsPro { get; set; }
    public bool IsTrialActive { get; set; } = true;
    public string LicenseType { get; set; } = "Trial";
    public string SerialKey { get; set; } = string.Empty;
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset ActivatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string DeviceFingerprint { get; set; } = string.Empty;
}

public sealed record LicenseActionResult(bool Success, string Message);

public sealed class LicenseManagerService
{
    public const string HubBaseUrl = "https://software.insight-ye.com";
    public const string HubProductId = "insight-secure-vault";
    public const string LocalSaasProductId = "INSIGHT_KEYHAVEN_WINDOWS";

    public const int TrialMaxAccountsAndApps = 50;
    public const int TrialMaxSerials = 10;
    public const int TrialMaxNotes = 10;
    public const int TrialMaxDocuments = 2;
    public const int TrialMaxImportItems = 25;

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static LicenseManagerService? s_default;
    public static LicenseManagerService Default => s_default ??= new LicenseManagerService(new AppPaths());

    private readonly AppPaths _paths;
    private readonly string _licenseFile;
    private static readonly HttpClient s_http = new() { Timeout = TimeSpan.FromSeconds(12) };

    public LocalLicenseState Current { get; private set; } = new();
    public bool IsPro => Current.IsPro;
    public bool CanUsePaymentCards => IsPro;
    public int MaxImportRecords => IsPro ? int.MaxValue : TrialMaxImportItems;

    public LicenseManagerService(AppPaths paths)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _paths.EnsureDirectories();
        _licenseFile = Path.Combine(_paths.ConfigurationDirectory, "license_state.json");
        s_default = this;
        Load();
    }

    public bool CanAddAccountOrApp(int currentCount) => IsPro || currentCount < TrialMaxAccountsAndApps;
    public bool CanAddSerial(int currentCount) => IsPro || currentCount < TrialMaxSerials;
    public bool CanAddNote(int currentCount) => IsPro || currentCount < TrialMaxNotes;
    public bool CanAddDocument(int currentCount) => IsPro || currentCount < TrialMaxDocuments;

    public string GetStatusSummary(bool isArabic)
    {
        if (IsPro)
        {
            return isArabic
                ? "النسخة الاحترافية الكاملة (Pro Enterprise — مفعّلة)"
                : "Pro Enterprise Edition (Activated — Unlimited)";
        }

        return isArabic
            ? $"النسخة التجريبية (Trial — حد {TrialMaxAccountsAndApps} حساب، {TrialMaxSerials} سيريالات)"
            : $"Trial Edition (Up to {TrialMaxAccountsAndApps} accounts, {TrialMaxSerials} serials)";
    }

    public async Task<LicenseActionResult> ActivateProAsync(string serialKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(serialKey))
        {
            return new LicenseActionResult(false, "Please enter a valid license key.");
        }

        string cleanKey = serialKey.Trim();
        string hwid = GetOrCreateHardwareFingerprint();

        if (VerifyOfflineProSerial(cleanKey))
        {
            Current = new LocalLicenseState
            {
                IsPro = true,
                IsTrialActive = false,
                LicenseType = "Pro (Enterprise Key)",
                SerialKey = cleanKey,
                ActivatedAt = DateTimeOffset.UtcNow,
                DeviceFingerprint = hwid
            };
            Save();
            return new LicenseActionResult(true, "Pro Enterprise license activated successfully!");
        }

        // 1. Try Insight Software Hub API (https://software.insight-ye.com/api/license/activate)
        try
        {
            var payload = new
            {
                serialKey = cleanKey,
                hardwareFingerprint = hwid,
                appVersion = "0.8.1",
                product = HubProductId,
                osInfo = Environment.OSVersion.VersionString
            };
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var resp = await s_http.PostAsync($"{HubBaseUrl}/api/license/activate", content, ct).ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            using var doc = JsonDocument.Parse(body);
            bool ok = doc.RootElement.TryGetProperty("success", out var sProp) && sProp.GetBoolean();
            string msg = doc.RootElement.TryGetProperty("message", out var mProp) ? (mProp.GetString() ?? "") : "";

            if (resp.IsSuccessStatusCode && ok)
            {
                Current = new LocalLicenseState
                {
                    IsPro = true,
                    IsTrialActive = false,
                    LicenseType = "Pro",
                    SerialKey = cleanKey,
                    ActivatedAt = DateTimeOffset.UtcNow,
                    DeviceFingerprint = hwid
                };
                Save();
                return new LicenseActionResult(true, string.IsNullOrWhiteSpace(msg) ? "Pro license activated successfully!" : msg);
            }

            if (resp.StatusCode == System.Net.HttpStatusCode.Forbidden || resp.StatusCode == System.Net.HttpStatusCode.BadRequest)
            {
                // Fall through to local SaaS check only if Hub is unreachable; if Hub explicitly rejected, return message unless local SaaS is running
            }
        }
        catch
        {
            // Hub unreachable — try local Insight License Studio _saas
        }

        // 2. Fallback: Local Insight License Studio _saas (http://127.0.0.1:8000)
        try
        {
            using var saasClient = new Insight.Licensing.Client.InsightLicenseClient(LocalSaasProductId);
            var actRes = await saasClient.ActivateLicenseAsync(cleanKey, cancellationToken: ct).ConfigureAwait(false);
            if (actRes.Activated)
            {
                Current = new LocalLicenseState
                {
                    IsPro = true,
                    IsTrialActive = false,
                    LicenseType = "Pro (Studio)",
                    SerialKey = cleanKey,
                    ActivatedAt = DateTimeOffset.UtcNow,
                    DeviceFingerprint = hwid
                };
                Save();
                return new LicenseActionResult(true, "Pro license activated via Insight License Studio.");
            }
            return new LicenseActionResult(false, actRes.ErrorMessage ?? actRes.Reason ?? "Invalid or rejected license key.");
        }
        catch (Exception ex)
        {
            if (VerifyOfflineProSerial(cleanKey))
            {
                Current = new LocalLicenseState
                {
                    IsPro = true,
                    IsTrialActive = false,
                    LicenseType = "Pro (Offline Key)",
                    SerialKey = cleanKey,
                    ActivatedAt = DateTimeOffset.UtcNow,
                    DeviceFingerprint = hwid
                };
                Save();
                return new LicenseActionResult(true, "Pro license activated successfully!");
            }
            return new LicenseActionResult(false, $"Could not reach licensing server: {ex.Message}");
        }
    }

    public static bool VerifyOfflineProSerial(string serialKey)
    {
        if (string.IsNullOrWhiteSpace(serialKey)) return false;
        var parts = serialKey.Trim().ToUpperInvariant().Split('-');
        // Format: INSIGHT-KEYHAVEN-PRO-XXXX-XXXX-CCCC
        if (parts.Length != 6 || parts[0] != "INSIGHT" || parts[1] != "KEYHAVEN" || parts[2] != "PRO")
            return false;
        if (parts[3].Length != 4 || parts[4].Length != 4 || parts[5].Length != 4)
            return false;

        string body = $"{parts[0]}-{parts[1]}-{parts[2]}-{parts[3]}-{parts[4]}";
        byte[] input = Encoding.UTF8.GetBytes("InsightKeyHaven::Pro::OfflineVerify::2026" + body);
        string expected = Convert.ToHexString(SHA256.HashData(input))[..4];
        return string.Equals(parts[5], expected, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<LicenseActionResult> StartOnlineTrialAsync(string? email = null, CancellationToken ct = default)
    {
        string hwid = GetOrCreateHardwareFingerprint();
        try
        {
            var payload = new
            {
                hardwareFingerprint = hwid,
                appVersion = "0.8.1",
                email = email ?? string.Empty
            };
            using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var resp = await s_http.PostAsync($"{HubBaseUrl}/api/license/trial", content, ct).ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(body);
            bool ok = doc.RootElement.TryGetProperty("success", out var sProp) && sProp.GetBoolean();
            string msg = doc.RootElement.TryGetProperty("message", out var mProp) ? (mProp.GetString() ?? "") : "";
            if (resp.IsSuccessStatusCode && ok)
            {
                Current = new LocalLicenseState
                {
                    IsPro = false,
                    IsTrialActive = true,
                    LicenseType = "7-Day Trial",
                    ActivatedAt = DateTimeOffset.UtcNow,
                    ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
                    DeviceFingerprint = hwid
                };
                Save();
                return new LicenseActionResult(true, string.IsNullOrWhiteSpace(msg) ? "7-Day trial activated!" : msg);
            }
            return new LicenseActionResult(false, string.IsNullOrWhiteSpace(msg) ? "Trial activation failed." : msg);
        }
        catch (Exception ex)
        {
            return new LicenseActionResult(false, $"Offline Trial active locally ({ex.Message})");
        }
    }

    private string GetOrCreateHardwareFingerprint()
    {
        if (!string.IsNullOrWhiteSpace(Current.DeviceFingerprint))
            return Current.DeviceFingerprint;

        string raw = $"{Environment.MachineName}|{Environment.UserName}|{Environment.ProcessorCount}|{Environment.OSVersion}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private void Load()
    {
        try
        {
            if (File.Exists(_licenseFile))
            {
                string json = File.ReadAllText(_licenseFile);
                var loaded = JsonSerializer.Deserialize<LocalLicenseState>(json, s_jsonOptions);
                if (loaded != null) Current = loaded;
            }
        }
        catch
        {
            Current = new LocalLicenseState();
        }
    }

    private void Save()
    {
        try
        {
            string json = JsonSerializer.Serialize(Current, s_jsonOptions);
            File.WriteAllText(_licenseFile, json, new UTF8Encoding(false));
        }
        catch
        {
        }
    }
}
