using System;
using System.Collections.Generic;
using System.Linq;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public class VaultDeduplicationTests
{
    private static LicenseEntry CreateLicense(string id, string appId, string serial, string activationCode, DateTimeOffset created)
    {
        return new LicenseEntry(
            id, appId, serial, activationCode, "Retail", LicenseStatus.Available,
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty,
            1, 0, 1, null, null, null, string.Empty, created, created
        );
    }

    private static AppRecord CreateApp(string id, string name, string vendor, DateTimeOffset created)
    {
        return new AppRecord(
            id, name, vendor, string.Empty, "Tools", string.Empty, string.Empty, string.Empty, string.Empty,
            Array.Empty<string>(), false, created, created, null
        );
    }

    [TestMethod]
    public void Analyze_WhenNoDuplicates_ReturnsZeroDuplicates()
    {
        var now = DateTimeOffset.UtcNow;
        var licenses = new List<LicenseEntry>
        {
            CreateLicense("lic1", "app1", "KEY-1111", string.Empty, now),
            CreateLicense("lic2", "app1", "KEY-2222", string.Empty, now)
        };
        var logins = new List<WebsiteLogin>
        {
            new("log1", "web1", "Main", "user1@test.com", "user1", "Pass1!", string.Empty, string.Empty, Array.Empty<string>(), string.Empty, false, now, now),
            new("log2", "web1", "Alt", "user2@test.com", "user2", "Pass2!", string.Empty, string.Empty, Array.Empty<string>(), string.Empty, false, now, now)
        };
        var websites = new List<Website>
        {
            new("web1", "Google", "https://google.com", Array.Empty<string>(), string.Empty, Array.Empty<string>(), false, now, now, null),
            new("web2", "GitHub", "https://github.com", Array.Empty<string>(), string.Empty, Array.Empty<string>(), false, now, now, null)
        };
        var apps = new List<AppRecord>
        {
            CreateApp("app1", "Photoshop", "Adobe", now),
            CreateApp("app2", "Illustrator", "Adobe", now)
        };

        var report = VaultDeduplicationAnalyzer.Analyze(licenses, logins, websites, apps);

        Assert.AreEqual(0, report.TotalDuplicates);
        Assert.AreEqual(0, report.Groups.Count);
    }

    [TestMethod]
    public void Analyze_DuplicateLicenses_GroupsCorrectlyAndKeepsOriginal()
    {
        var older = DateTimeOffset.UtcNow.AddDays(-10);
        var newer1 = DateTimeOffset.UtcNow.AddDays(-5);
        var newer2 = DateTimeOffset.UtcNow;

        var licenses = new List<LicenseEntry>
        {
            CreateLicense("lic_orig", "app1", "XXXX-YYYY-ZZZZ", string.Empty, older),
            CreateLicense("lic_dup1", "app1", "xxxx-yyyy-zzzz", string.Empty, newer1),
            CreateLicense("lic_dup2", "app2", "  XXXX-YYYY-ZZZZ  ", string.Empty, newer2),
            CreateLicense("lic_unique", "app1", "UNIQUE-KEY", string.Empty, older)
        };

        var report = VaultDeduplicationAnalyzer.Analyze(licenses, Array.Empty<WebsiteLogin>(), Array.Empty<Website>(), Array.Empty<AppRecord>());

        Assert.AreEqual(2, report.TotalDuplicates);
        Assert.AreEqual(1, report.Groups.Count);
        Assert.AreEqual(2, report.LicenseDuplicates);

        var group = report.Groups[0];
        Assert.AreEqual(3, group.Items.Count);
        Assert.AreEqual(2, group.DuplicateCount);

        // First item should be the original (lic_orig)
        Assert.IsTrue(group.Items[0].IsKeptOriginal);
        Assert.AreEqual("lic_orig", group.Items[0].Id);

        // Next items are marked for deletion
        Assert.IsFalse(group.Items[1].IsKeptOriginal);
        Assert.IsFalse(group.Items[2].IsKeptOriginal);

        var dupIds = group.DuplicateIds.ToList();
        CollectionAssert.Contains(dupIds, "lic_dup1");
        CollectionAssert.Contains(dupIds, "lic_dup2");
    }

    [TestMethod]
    public void Analyze_DuplicateWebsiteLogins_GroupsCorrectly()
    {
        var older = DateTimeOffset.UtcNow.AddDays(-2);
        var newer = DateTimeOffset.UtcNow;

        var logins = new List<WebsiteLogin>
        {
            new("l1", "web1", "Main", "admin@site.com", "admin", "SecretPassword123", string.Empty, string.Empty, Array.Empty<string>(), string.Empty, false, older, older),
            new("l2", "web1", "Duplicate Login", "admin@site.com", "admin", "SecretPassword123", string.Empty, string.Empty, Array.Empty<string>(), string.Empty, false, newer, newer),
            new("l3", "web1", "Other User", "other@site.com", "other", "SecretPassword123", string.Empty, string.Empty, Array.Empty<string>(), string.Empty, false, older, older)
        };

        var report = VaultDeduplicationAnalyzer.Analyze(Array.Empty<LicenseEntry>(), logins, Array.Empty<Website>(), Array.Empty<AppRecord>());

        Assert.AreEqual(1, report.TotalDuplicates);
        Assert.AreEqual(1, report.LoginDuplicates);
        Assert.AreEqual("l1", report.Groups[0].Items[0].Id);
        Assert.IsTrue(report.Groups[0].Items[0].IsKeptOriginal);
        Assert.AreEqual("l2", report.Groups[0].Items[1].Id);
        Assert.IsFalse(report.Groups[0].Items[1].IsKeptOriginal);
    }

    [TestMethod]
    public void Analyze_DuplicateWebsitesWithDifferentUrlFormats_NormalizesAndGroups()
    {
        var older = DateTimeOffset.UtcNow.AddDays(-5);
        var newer = DateTimeOffset.UtcNow;

        var websites = new List<Website>
        {
            new("w1", "GitHub", "https://github.com/", Array.Empty<string>(), string.Empty, Array.Empty<string>(), false, older, older, null),
            new("w2", "GitHub Alt", "http://www.github.com", Array.Empty<string>(), string.Empty, Array.Empty<string>(), false, newer, newer, null)
        };

        var report = VaultDeduplicationAnalyzer.Analyze(Array.Empty<LicenseEntry>(), Array.Empty<WebsiteLogin>(), websites, Array.Empty<AppRecord>());

        Assert.AreEqual(1, report.TotalDuplicates);
        Assert.AreEqual(1, report.WebsiteDuplicates);
        Assert.AreEqual("w1", report.Groups[0].Items[0].Id);
        Assert.AreEqual("w2", report.Groups[0].Items[1].Id);
    }
}
