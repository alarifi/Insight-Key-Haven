using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using InsightKeyHaven.ImportExport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.ImportExport.Tests;

[TestClass]
public sealed class NewAdaptersTests
{
    private string _tempDir = default!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"new_adapters_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); } catch { }
    }

    [TestMethod]
    public async Task BitwardenJsonDetectAndParseExtractsLoginsAndNotes()
    {
        var jsonContent = @"{
  ""encrypted"": false,
  ""folders"": [],
  ""items"": [
    {
      ""id"": ""item-1"",
      ""type"": 1,
      ""name"": ""GitHub Account"",
      ""notes"": ""Personal dev account"",
      ""login"": {
        ""uris"": [{ ""uri"": ""https://github.com"" }],
        ""username"": ""octocat"",
        ""password"": ""super_secret_pw"",
        ""totp"": ""JBSWY3DPEHPK3PXP""
      }
    },
    {
      ""id"": ""item-2"",
      ""type"": 2,
      ""name"": ""Secret Recovery Key"",
      ""notes"": ""Word1 Word2 Word3 Word4""
    }
  ]
}";
        var filePath = Path.Combine(_tempDir, "bitwarden_export.json");
        await File.WriteAllTextAsync(filePath, jsonContent);

        var detection = await ImportDetector.DetectAsync(filePath);
        Assert.AreEqual("bitwarden_json", detection.DetectedAdapterId);
        Assert.AreEqual(ConfidenceLevel.High, detection.Confidence);

        var adapter = new BitwardenJsonAdapter();
        Assert.IsTrue(adapter.CanHandle(detection));

        var result = await adapter.ParseAsync(filePath, detection);
        Assert.AreEqual(2, result.Items.Count);

        var login = result.Items.FirstOrDefault(i => i.ItemType == ImportItemType.WebsiteLogin);
        Assert.IsNotNull(login);
        Assert.AreEqual("GitHub Account", login.DisplayTitle);
        Assert.AreEqual("octocat", login.UsernameOrEmail);
        Assert.AreEqual("super_secret_pw", login.PrimarySecret);
        Assert.IsTrue(login.Notes.Contains("TOTP: JBSWY3DPEHPK3PXP"));

        var note = result.Items.FirstOrDefault(i => i.ItemType == ImportItemType.SecureNote);
        Assert.IsNotNull(note);
        Assert.AreEqual("Secret Recovery Key", note.DisplayTitle);
        Assert.AreEqual("Word1 Word2 Word3 Word4", note.PrimarySecret);
    }

    [TestMethod]
    public async Task BitwardenCsvDetectAndParseExtractsLogins()
    {
        var csvContent = "folder,favorite,type,name,notes,fields,reprompt,login_uri,login_username,login_password,login_totp\n" +
                         ",0,login,Discord,Voice chat,,0,https://discord.com,gamer#1234,pass987,TOTP123\n";
        var filePath = Path.Combine(_tempDir, "bitwarden_export.csv");
        await File.WriteAllTextAsync(filePath, csvContent);

        var detection = await ImportDetector.DetectAsync(filePath);
        Assert.AreEqual("bitwarden_csv", detection.DetectedAdapterId);

        var adapter = new BitwardenCsvAdapter();
        Assert.IsTrue(adapter.CanHandle(detection));

        var result = await adapter.ParseAsync(filePath, detection);
        Assert.AreEqual(1, result.Items.Count);
        Assert.AreEqual("Discord", result.Items[0].DisplayTitle);
        Assert.AreEqual("gamer#1234", result.Items[0].UsernameOrEmail);
        Assert.AreEqual("pass987", result.Items[0].PrimarySecret);
    }

    [TestMethod]
    public async Task OnePasswordCsvDetectAndParseExtractsLogins()
    {
        var csvContent = "\"Title\",\"URL\",\"Username\",\"Password\",\"Notes\",\"OTP\"\n" +
                         "\"AWS Console\",\"https://aws.amazon.com\",\"cloud_admin\",\"P@ssw0rd123\",\"Root AWS\",\"otpauth://...\"\n";
        var filePath = Path.Combine(_tempDir, "1password_export.csv");
        await File.WriteAllTextAsync(filePath, csvContent);

        var detection = await ImportDetector.DetectAsync(filePath);
        Assert.AreEqual("onepassword_csv", detection.DetectedAdapterId);

        var adapter = new OnePasswordCsvAdapter();
        Assert.IsTrue(adapter.CanHandle(detection));

        var result = await adapter.ParseAsync(filePath, detection);
        Assert.AreEqual(1, result.Items.Count);
        Assert.AreEqual("AWS Console", result.Items[0].DisplayTitle);
        Assert.AreEqual("cloud_admin", result.Items[0].UsernameOrEmail);
        Assert.AreEqual("P@ssw0rd123", result.Items[0].PrimarySecret);
    }

    [TestMethod]
    public async Task KeePassCsvDetectAndParseExtractsLogins()
    {
        var csvContent = "\"Group\",\"Title\",\"Username\",\"Password\",\"URL\",\"Notes\"\n" +
                         "\"General\",\"Router Admin\",\"admin\",\"admin1234\",\"http://192.168.1.1\",\"Home router\"\n";
        var filePath = Path.Combine(_tempDir, "keepass_export.csv");
        await File.WriteAllTextAsync(filePath, csvContent);

        var detection = await ImportDetector.DetectAsync(filePath);
        Assert.AreEqual("keepass_csv", detection.DetectedAdapterId);

        var adapter = new KeePassCsvAdapter();
        Assert.IsTrue(adapter.CanHandle(detection));

        var result = await adapter.ParseAsync(filePath, detection);
        Assert.AreEqual(1, result.Items.Count);
        Assert.AreEqual("Router Admin", result.Items[0].DisplayTitle);
        Assert.AreEqual("admin", result.Items[0].UsernameOrEmail);
        Assert.AreEqual("admin1234", result.Items[0].PrimarySecret);
    }
}
