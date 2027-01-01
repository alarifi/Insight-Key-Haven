using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using InsightKeyHaven.Core;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Core.Security;

namespace InsightKeyHaven.Security.PasswordHealth;

public sealed class PasswordHealthAnalyzer
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "This instance method is an intentional dependency injection service seam.")]
    public SecurityAuditReport Analyze(
        IEnumerable<WebsiteLogin> websiteLogins,
        IEnumerable<Website> websites,
        IEnumerable<AppAccount> appAccounts,
        IEnumerable<AppRecord> appRecords)
    {
        ArgumentNullException.ThrowIfNull(websiteLogins);
        ArgumentNullException.ThrowIfNull(websites);
        ArgumentNullException.ThrowIfNull(appAccounts);
        ArgumentNullException.ThrowIfNull(appRecords);

        var websiteMap = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var w in websites)
        {
            websiteMap[w.Id] = w.Name;
        }

        var appMap = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var a in appRecords)
        {
            appMap[a.Id] = a.Name;
        }

        var items = new List<PasswordHealthItem>();
        var passwordHashCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var entries = new List<(string TargetId, VaultItemType Type, string Title, string Identifier, string? Password, DateTimeOffset UpdatedAt, string? SecretHash)>();

        // 1. First pass: Collect fingerprints (SHA256 in memory) to identify reuse without persisting secrets
        foreach (var login in websiteLogins)
        {
            var title = websiteMap.TryGetValue(login.WebsiteId, out var siteName) ? siteName : login.Label;
            var identifier = !string.IsNullOrWhiteSpace(login.Username) ? login.Username : (login.Email ?? string.Empty);
            string? hash = null;
            if (!string.IsNullOrEmpty(login.Password))
            {
                hash = ComputeFingerprint(login.Password);
                passwordHashCounts[hash] = passwordHashCounts.GetValueOrDefault(hash, 0) + 1;
            }

            entries.Add((login.Id, VaultItemType.WebsiteLogin, title, identifier, login.Password, login.UpdatedAt, hash));
        }

        foreach (var acc in appAccounts)
        {
            var title = appMap.TryGetValue(acc.ApplicationId, out var appName) ? appName : acc.Label;
            var identifier = !string.IsNullOrWhiteSpace(acc.Username) ? acc.Username : (acc.Email ?? string.Empty);
            string? hash = null;
            if (!string.IsNullOrEmpty(acc.Password))
            {
                hash = ComputeFingerprint(acc.Password);
                passwordHashCounts[hash] = passwordHashCounts.GetValueOrDefault(hash, 0) + 1;
            }

            entries.Add((acc.Id, VaultItemType.AppAccount, title, identifier, acc.Password, acc.UpdatedAt, hash));
        }

        // 2. Second pass: Evaluate each entry
        int totalAccounts = entries.Count;
        int strongCount = 0;
        int weakCount = 0;
        int reusedCount = 0;
        int missingCount = 0;
        int oldCount = 0;

        var now = DateTimeOffset.UtcNow;
        var oldThreshold = TimeSpan.FromDays(180);

        foreach (var entry in entries)
        {
            var issues = new List<PasswordHealthIssue>();
            var pw = entry.Password;
            var strength = PasswordEntropyCalculator.EvaluateStrength(pw);
            double entropy = PasswordEntropyCalculator.CalculateEntropy(pw);
            int len = pw?.Length ?? 0;

            if (string.IsNullOrEmpty(pw))
            {
                issues.Add(PasswordHealthIssue.Missing);
                missingCount++;
            }
            else
            {
                if (len < 8)
                {
                    issues.Add(PasswordHealthIssue.VeryShort);
                }

                if (strength == PasswordStrength.VeryWeak || strength == PasswordStrength.Weak)
                {
                    issues.Add(PasswordHealthIssue.Weak);
                    weakCount++;
                }
                else
                {
                    strongCount++;
                }

                if (entry.SecretHash != null && passwordHashCounts.TryGetValue(entry.SecretHash, out int c) && c > 1)
                {
                    issues.Add(PasswordHealthIssue.Reused);
                    reusedCount++;
                }

                if (!string.IsNullOrWhiteSpace(entry.Identifier) && entry.Identifier.Length >= 4)
                {
                    if (pw.Contains(entry.Identifier, StringComparison.OrdinalIgnoreCase))
                    {
                        issues.Add(PasswordHealthIssue.ObviousIdentifier);
                    }
                }

                if (now - entry.UpdatedAt > oldThreshold)
                {
                    issues.Add(PasswordHealthIssue.Old);
                    oldCount++;
                }
            }

            items.Add(new PasswordHealthItem(
                entry.TargetId,
                entry.Type,
                entry.Title,
                entry.Identifier,
                strength,
                issues,
                len,
                entropy
            ));
        }

        // 3. Compute hygiene score (0 to 100)
        int overallScore = 0;
        string ratingText = "لا توجد بيانات كافية للتقييم";

        if (totalAccounts > 0)
        {
            int deductions = (missingCount * 25) + (weakCount * 15) + (reusedCount * 15) + (oldCount * 5);
            overallScore = Math.Clamp(100 - (deductions * 100 / (totalAccounts * 30)), 0, 100);

            ratingText = overallScore switch
            {
                >= 90 => "ممتاز",
                >= 75 => "جيد جداً",
                >= 60 => "مقبول",
                >= 40 => "يحتاج إلى تحسين",
                _ => "حرج / غير آمن"
            };
        }

        var summary = new SecurityScoreSummary(
            totalAccounts,
            strongCount,
            weakCount,
            reusedCount,
            missingCount,
            oldCount,
            overallScore,
            ratingText
        );

        return new SecurityAuditReport(summary, items, DateTimeOffset.UtcNow);
    }

    private static string ComputeFingerprint(string secret)
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        var hash = SHA256.HashData(bytes);
        CryptographicOperations.ZeroMemory(bytes);
        return Convert.ToHexString(hash);
    }
}
