using System;
using System.Collections.Generic;
using System.Linq;
using InsightKeyHaven.Core;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Core.Security;
using InsightKeyHaven.Security.PasswordHealth;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public class PasswordHealthTests
{
    private PasswordHealthAnalyzer _analyzer = default!;

    [TestInitialize]
    public void Setup()
    {
        _analyzer = new PasswordHealthAnalyzer();
    }

    [TestMethod]
    public void EvaluateStrengthClassifiesEntropyProperly()
    {
        Assert.AreEqual(PasswordStrength.VeryWeak, PasswordEntropyCalculator.EvaluateStrength("123"));
        Assert.AreEqual(PasswordStrength.Weak, PasswordEntropyCalculator.EvaluateStrength("password"));
        Assert.AreEqual(PasswordStrength.Fair, PasswordEntropyCalculator.EvaluateStrength("P@ssw0rd1"));
        Assert.AreEqual(PasswordStrength.Strong, PasswordEntropyCalculator.EvaluateStrength("K!9mQ#2xL$7v"));
        Assert.AreEqual(PasswordStrength.VeryStrong, PasswordEntropyCalculator.EvaluateStrength("V#9kP!2mX$7vL@4zQ8wR"));
    }

    [TestMethod]
    public void AnalyzeDetectsWeakAndShortPasswords()
    {
        var logins = new List<WebsiteLogin>
        {
            new("l1", "w1", "Admin", "admin@site.com", "admin", "123", "", "", [], "", false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow)
        };
        var websites = new List<Website>
        {
            new("w1", "MySite", "https://site.com", [], "", [], false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null)
        };

        var report = _analyzer.Analyze(logins, websites, [], []);

        Assert.AreEqual(1, report.Summary.TotalAccounts);
        Assert.AreEqual(1, report.Summary.WeakCount);
        Assert.AreEqual(0, report.Summary.StrongCount);

        var item = report.Items[0];
        Assert.IsTrue(item.Issues.Contains(PasswordHealthIssue.Weak));
        Assert.IsTrue(item.Issues.Contains(PasswordHealthIssue.VeryShort));
    }

    [TestMethod]
    public void AnalyzeDetectsReusedPasswordsWithoutPlaintextLeakage()
    {
        var logins = new List<WebsiteLogin>
        {
            new("l1", "w1", "Login 1", "user1@site.com", "user1", "SharedSecret99#", "", "", [], "", false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow),
            new("l2", "w2", "Login 2", "user2@site.com", "user2", "SharedSecret99#", "", "", [], "", false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow)
        };
        var websites = new List<Website>
        {
            new("w1", "Site A", "https://a.com", [], "", [], false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null),
            new("w2", "Site B", "https://b.com", [], "", [], false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null)
        };

        var report = _analyzer.Analyze(logins, websites, [], []);

        Assert.AreEqual(2, report.Summary.TotalAccounts);
        Assert.AreEqual(2, report.Summary.ReusedCount);
        Assert.IsTrue(report.Items.All(i => i.Issues.Contains(PasswordHealthIssue.Reused)));
    }

    [TestMethod]
    public void AnalyzeDetectsMissingPasswords()
    {
        var logins = new List<WebsiteLogin>
        {
            new("l1", "w1", "Empty Login", "user@site.com", "user", "", "", "", [], "", false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow)
        };
        var websites = new List<Website>
        {
            new("w1", "Site A", "https://a.com", [], "", [], false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null)
        };

        var report = _analyzer.Analyze(logins, websites, [], []);

        Assert.AreEqual(1, report.Summary.MissingCount);
        Assert.IsTrue(report.Items[0].Issues.Contains(PasswordHealthIssue.Missing));
    }

    [TestMethod]
    public void AnalyzeDetectsObviousIdentifierInPassword()
    {
        var logins = new List<WebsiteLogin>
        {
            new("l1", "w1", "Account", "johnsmith@test.com", "johnsmith", "johnsmith2026!", "", "", [], "", false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow)
        };
        var websites = new List<Website>
        {
            new("w1", "Test Site", "https://test.com", [], "", [], false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null)
        };

        var report = _analyzer.Analyze(logins, websites, [], []);

        Assert.IsTrue(report.Items[0].Issues.Contains(PasswordHealthIssue.ObviousIdentifier));
    }

    [TestMethod]
    public void AnalyzeReturnsZeroScoreAndInsufficientDataOnEmptyVault()
    {
        var report = _analyzer.Analyze([], [], [], []);

        Assert.AreEqual(0, report.Summary.TotalAccounts);
        Assert.AreEqual(0, report.Summary.OverallScore);
        Assert.AreEqual("لا توجد بيانات كافية للتقييم", report.Summary.RatingText);
        Assert.AreEqual(0, report.Items.Count);
    }
}
