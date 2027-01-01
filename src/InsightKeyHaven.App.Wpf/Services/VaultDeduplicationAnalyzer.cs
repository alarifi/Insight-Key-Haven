using System;
using System.Collections.Generic;
using System.Linq;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.Services;

public enum DuplicateCategory
{
    License,
    WebsiteLogin,
    Website,
    Application
}

public record DuplicateCandidate(
    string Id,
    string ItemType,
    string Title,
    string Details,
    string ParentId,
    DateTimeOffset CreatedAt,
    bool IsKeptOriginal
);

public record DuplicateGroup(
    DuplicateCategory Category,
    string Key,
    string Title,
    string Subtitle,
    IReadOnlyList<DuplicateCandidate> Items
)
{
    public int DuplicateCount => Items.Count(i => !i.IsKeptOriginal);
    public IEnumerable<string> DuplicateIds => Items.Where(i => !i.IsKeptOriginal).Select(i => i.Id);
}

public record DeduplicationReport(
    IReadOnlyList<DuplicateGroup> Groups,
    int TotalDuplicates,
    int LicenseDuplicates,
    int LoginDuplicates,
    int WebsiteDuplicates,
    int AppDuplicates
);

public static class VaultDeduplicationAnalyzer
{
    public static DeduplicationReport Analyze(
        IReadOnlyList<LicenseEntry> licenses,
        IReadOnlyList<WebsiteLogin> logins,
        IReadOnlyList<Website> websites,
        IReadOnlyList<AppRecord> apps,
        IReadOnlyDictionary<string, string>? appNamesById = null,
        IReadOnlyDictionary<string, string>? websiteNamesById = null)
    {
        var groups = new List<DuplicateGroup>();

        // 1. Licenses: group by normalized Serial or ActivationCode
        var licenseGroups = licenses
            .Where(l => !string.IsNullOrWhiteSpace(l.Serial) || !string.IsNullOrWhiteSpace(l.ActivationCode))
            .GroupBy(l => NormalizeKey(string.IsNullOrWhiteSpace(l.Serial) ? l.ActivationCode : l.Serial))
            .Where(g => g.Count() > 1);

        foreach (var lg in licenseGroups)
        {
            var sorted = lg.OrderBy(l => l.CreatedAt).ToList();
            var candidates = new List<DuplicateCandidate>();
            for (int i = 0; i < sorted.Count; i++)
            {
                var item = sorted[i];
                var appName = appNamesById != null && appNamesById.TryGetValue(item.ApplicationId ?? "", out var name)
                    ? name
                    : "تطبيق غير معروف";

                candidates.Add(new DuplicateCandidate(
                    item.Id,
                    "license_entry",
                    $"{appName} — {item.LicenseType}",
                    $"السيريال: {item.Serial} | الرمز: {item.ActivationCode}",
                    item.ApplicationId ?? "",
                    item.CreatedAt,
                    IsKeptOriginal: i == 0
                ));
            }

            groups.Add(new DuplicateGroup(
                DuplicateCategory.License,
                lg.Key,
                $"ترخيص متكرر ({lg.Count()} مرات)",
                lg.Key,
                candidates
            ));
        }

        // 2. Website Logins: group by WebsiteId + normalized (Username/Email) + Password
        var loginGroups = logins
            .Where(l => !string.IsNullOrWhiteSpace(l.WebsiteId) && (!string.IsNullOrWhiteSpace(l.Username) || !string.IsNullOrWhiteSpace(l.Email)))
            .GroupBy(l => $"{l.WebsiteId.Trim().ToLowerInvariant()}|{NormalizeKey(l.Username ?? l.Email)}|{l.Password}")
            .Where(g => g.Count() > 1);

        foreach (var lg in loginGroups)
        {
            var sorted = lg.OrderBy(l => l.CreatedAt).ToList();
            var candidates = new List<DuplicateCandidate>();
            for (int i = 0; i < sorted.Count; i++)
            {
                var item = sorted[i];
                var siteName = websiteNamesById != null && websiteNamesById.TryGetValue(item.WebsiteId, out var sName)
                    ? sName
                    : "موقع غير معروف";

                candidates.Add(new DuplicateCandidate(
                    item.Id,
                    "website_login",
                    $"{siteName} — {item.Label}",
                    $"المستخدم: {item.Username} | البريد: {item.Email}",
                    item.WebsiteId,
                    item.CreatedAt,
                    IsKeptOriginal: i == 0
                ));
            }

            groups.Add(new DuplicateGroup(
                DuplicateCategory.WebsiteLogin,
                lg.Key,
                $"بيانات دخول متكررة ({lg.Count()} حسابات)",
                sorted[0].Username ?? sorted[0].Email ?? "",
                candidates
            ));
        }

        // 3. Websites: group by normalized URL
        var websiteGroups = websites
            .Where(w => !string.IsNullOrWhiteSpace(w.PrimaryUrl))
            .GroupBy(w => NormalizeUrl(w.PrimaryUrl))
            .Where(g => g.Count() > 1);

        foreach (var wg in websiteGroups)
        {
            var sorted = wg.OrderBy(w => w.CreatedAt).ToList();
            var candidates = new List<DuplicateCandidate>();
            for (int i = 0; i < sorted.Count; i++)
            {
                var item = sorted[i];
                candidates.Add(new DuplicateCandidate(
                    item.Id,
                    "website",
                    item.Name,
                    item.PrimaryUrl ?? "",
                    "",
                    item.CreatedAt,
                    IsKeptOriginal: i == 0
                ));
            }

            groups.Add(new DuplicateGroup(
                DuplicateCategory.Website,
                wg.Key,
                $"موقع متكرر ({wg.Count()} مرات)",
                wg.Key,
                candidates
            ));
        }

        // 4. Applications: group by normalized Name + Vendor
        var appGroups = apps
            .Where(a => !string.IsNullOrWhiteSpace(a.Name))
            .GroupBy(a => $"{NormalizeKey(a.Name)}|{NormalizeKey(a.Vendor ?? "")}")
            .Where(g => g.Count() > 1);

        foreach (var ag in appGroups)
        {
            var sorted = ag.OrderBy(a => a.CreatedAt).ToList();
            var candidates = new List<DuplicateCandidate>();
            for (int i = 0; i < sorted.Count; i++)
            {
                var item = sorted[i];
                candidates.Add(new DuplicateCandidate(
                    item.Id,
                    "application",
                    item.Name,
                    item.Vendor ?? "",
                    "",
                    item.CreatedAt,
                    IsKeptOriginal: i == 0
                ));
            }

            groups.Add(new DuplicateGroup(
                DuplicateCategory.Application,
                ag.Key,
                $"تطبيق متكرر ({ag.Count()} مرات)",
                sorted[0].Name,
                candidates
            ));
        }

        var totalDups = groups.Sum(g => g.DuplicateCount);
        var licDups = groups.Where(g => g.Category == DuplicateCategory.License).Sum(g => g.DuplicateCount);
        var loginDups = groups.Where(g => g.Category == DuplicateCategory.WebsiteLogin).Sum(g => g.DuplicateCount);
        var webDups = groups.Where(g => g.Category == DuplicateCategory.Website).Sum(g => g.DuplicateCount);
        var appDups = groups.Where(g => g.Category == DuplicateCategory.Application).Sum(g => g.DuplicateCount);

        return new DeduplicationReport(groups, totalDups, licDups, loginDups, webDups, appDups);
    }

    private static string NormalizeKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return value.Trim().ToUpperInvariant();
    }

    private static string NormalizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        var trimmed = url.Trim().ToLowerInvariant();
        if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) trimmed = trimmed.Substring(8);
        else if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) trimmed = trimmed.Substring(7);
        if (trimmed.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) trimmed = trimmed.Substring(4);
        return trimmed.TrimEnd('/');
    }
}
