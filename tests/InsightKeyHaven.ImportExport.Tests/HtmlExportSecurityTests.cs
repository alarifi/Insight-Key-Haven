using System.Net;
using System.Text.RegularExpressions;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.ImportExport.Tests;

[TestClass]
public sealed class HtmlExportSecurityTests
{
    [TestMethod]
    public void RevealKeepsApostrophesAndScriptPayloadAsAttributeData()
    {
        const string secret = "O'Reilly\");alert('payload');//</script><img src=x onerror=alert(1)>\n&";
        var now = DateTimeOffset.UtcNow;
        var site = new Website("site", "Site", "https://example.test", [], "", [], false, now, now, null);
        var login = new WebsiteLogin("login", site.Id, "Login", "user", "", secret, "", "", [], "", false, now, now);
        var app = new AppRecord("app", "App", "Vendor", "", "", "", "", "", "", [], false, now, now, null);
        var account = new AppAccount("account", app.Id, "Account", "user", "", secret, "", "", "", now, now);
        var data = new VaultExportData([site], [login], [app], [account], [], [], [], []);

        var html = VaultExportService.BuildOfflineHtmlReport(data, includeSensitive: true);
        Assert.IsFalse(html.Contains("onclick=", StringComparison.OrdinalIgnoreCase), "Secrets must never enter executable inline handlers.");
        var attributes = Regex.Matches(html, "data-secret=\"([^\"]*)\"");
        Assert.AreEqual(2, attributes.Count);
        foreach (Match attribute in attributes)
            Assert.AreEqual(secret, WebUtility.HtmlDecode(attribute.Groups[1].Value));
        StringAssert.Contains(html, "textContent");
        StringAssert.Contains(html, "dataset.secret");
        Assert.IsFalse(html.Contains("<img src=x", StringComparison.Ordinal));

        var maskedHtml = VaultExportService.BuildOfflineHtmlReport(data, includeSensitive: false);
        Assert.IsFalse(maskedHtml.Contains("data-secret=", StringComparison.Ordinal));
        Assert.IsFalse(maskedHtml.Contains("O'Reilly", StringComparison.Ordinal));
    }
}
