using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.ImportExport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.ImportExport.Tests;

[TestClass]
public sealed class ImportAdaptersTests
{
    private string _sampleRoot = null!;

    [TestInitialize]
    public void CreateSyntheticSamples()
    {
        _sampleRoot = Path.Combine(Path.GetTempPath(), "KeyHavenImportFixtures", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_sampleRoot);
        for (int i = 1; i <= 35; i++)
            File.WriteAllText(Path.Combine(_sampleRoot, $"Synthetic Product {i}.ini"),
                $"[Synthetic Product {i}]\nDEMO-{i:D4}-0001-0001\nDEMO-{i:D4}-0002-0002\nDEMO-{i:D4}-0003-0003");
        var csv = "name,url,username,password\n" + string.Join("\n", Enumerable.Range(1, 121)
            .Select(i => $"Example Portal,https://example.test,user{i},SyntheticPassword{i}!"));
        File.WriteAllText(Path.Combine(_sampleRoot, "Microsoft Edge Passwords.csv"), csv);
        File.WriteAllText(Path.Combine(_sampleRoot, "Synthetic Websites.txt"),
            "Website name: Steganos\nWebsite URL: https://steganos.example.test\nUsername: first@example.test\nPassword: SyntheticFirst!\n---\nWebsite name: Steganos\nWebsite URL: https://steganos.example.test\nUsername: second@example.test\nPassword: SyntheticSecond!");
        File.WriteAllText(Path.Combine(_sampleRoot, "SoftOrbits Digital Photo Suite 2026 keys(1).ini"),
            "[SoftOrbits Recorder\nAAAA-BBBB-CCCC\nDDDD-EEEE-FFFF");
        File.WriteAllText(Path.Combine(_sampleRoot, "FliFlik Voice Changer KEYS.INI"),
            "first@example.test\nsecond@example.test\nRegistration code: AAAA-BBBB-CCCC");
        File.WriteAllText(Path.Combine(_sampleRoot, "SideNote Pro - AI Assistant for Windows 11.txt"),
            "SideNote Pro\nSNP1-AAAA-BBBB-CCCC");
    }

    [TestCleanup]
    public void RemoveSyntheticSamples()
    {
        if (Directory.Exists(_sampleRoot)) Directory.Delete(_sampleRoot, true);
    }

    private string GetSamplesDirectory() => _sampleRoot;

    [TestMethod]
    public async Task EdgeCsvAdapterParsesAndGroupsAccounts()
    {
        string samplesDir = GetSamplesDirectory();
        string edgeCsvPath = Path.Combine(samplesDir, "Microsoft Edge Passwords.csv");
        if (!File.Exists(edgeCsvPath)) Assert.Fail("Sample file not found");

        var detection = await ImportDetector.DetectAsync(edgeCsvPath);
        Assert.AreEqual("edge_csv", detection.DetectedAdapterId);
        Assert.AreEqual(ConfidenceLevel.High, detection.Confidence);

        var adapter = new EdgeCsvAdapter();
        var result = await adapter.ParseAsync(edgeCsvPath, detection);

        Assert.IsTrue(result.Items.Count > 100);
        Assert.IsTrue(result.Items.Any(i => i.ItemType == ImportItemType.Website));
        Assert.IsTrue(result.Items.Any(i => i.ItemType == ImportItemType.WebsiteLogin));

        var logins = result.Items.Where(i => i.ItemType == ImportItemType.WebsiteLogin).ToList();
        Assert.IsTrue(logins.TrueForAll(l => l.ParentTempId.HasValue));
    }

    [TestMethod]
    public async Task StructuredWebsiteTxtAdapterParsesMultiAccountBlocks()
    {
        string samplesDir = GetSamplesDirectory();
        if (string.IsNullOrEmpty(samplesDir) || !Directory.Exists(samplesDir)) Assert.Fail("Sample directory not found");
        var txtFiles = Directory.GetFiles(samplesDir, "*.txt").Where(f => !Path.GetFileName(f).Contains("SideNote", StringComparison.OrdinalIgnoreCase)).ToList();
        if (txtFiles.Count == 0) Assert.Fail("Sample txt file not found");
        string txtPath = txtFiles[0];

        var detection = await ImportDetector.DetectAsync(txtPath);
        Assert.AreEqual("structured_website_txt", detection.DetectedAdapterId);

        var adapter = new StructuredWebsiteTxtAdapter();
        var result = await adapter.ParseAsync(txtPath, detection);

        Assert.IsTrue(result.Items.Count > 0);
        var steganosLogins = result.Items.Where(i => i.ParentName.Contains("Steganos", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.IsTrue(steganosLogins.Count >= 2);
    }

    [TestMethod]
    public async Task SoftOrbitsIniAdapterParsesKeysAndToleratesUnclosedBrackets()
    {
        string samplesDir = GetSamplesDirectory();
        string iniPath = Path.Combine(samplesDir, "SoftOrbits Digital Photo Suite 2026 keys(1).ini");
        if (!File.Exists(iniPath)) Assert.Fail("SoftOrbits sample not found");

        var detection = await ImportDetector.DetectAsync(iniPath);
        Assert.AreEqual("software_key_list_ini", detection.DetectedAdapterId);

        var adapter = new SoftwareKeyListIniAdapter();
        var result = await adapter.ParseAsync(iniPath, detection);

        Assert.IsTrue(result.Items.Any(i => i.ItemType == ImportItemType.Application));
        Assert.IsTrue(result.Items.Any(i => i.ItemType == ImportItemType.LicenseEntry));
    }

    [TestMethod]
    public async Task EmailRegPairAdapterParsesFliFlikAndFlagsReview()
    {
        string samplesDir = GetSamplesDirectory();
        string fliFlikPath = Path.Combine(samplesDir, "FliFlik Voice Changer KEYS.INI");
        if (!File.Exists(fliFlikPath)) Assert.Fail("FliFlik sample not found");

        var detection = await ImportDetector.DetectAsync(fliFlikPath);
        Assert.AreEqual("email_reg_pair", detection.DetectedAdapterId);

        var adapter = new EmailRegistrationPairAdapter();
        var result = await adapter.ParseAsync(fliFlikPath, detection);

        Assert.IsTrue(result.Items.Count > 0);
        Assert.IsTrue(result.Items.Any(i => i.NeedsReview));
    }

    [TestMethod]
    public async Task SimpleAppKeyAdapterParsesSideNote()
    {
        string samplesDir = GetSamplesDirectory();
        string sideNotePath = Path.Combine(samplesDir, "SideNote Pro - AI Assistant for Windows 11.txt");
        if (!File.Exists(sideNotePath)) Assert.Fail("SideNote sample not found");

        var detection = await ImportDetector.DetectAsync(sideNotePath);
        Assert.AreEqual("simple_app_key", detection.DetectedAdapterId);

        var adapter = new SimpleAppKeyAdapter();
        var result = await adapter.ParseAsync(sideNotePath, detection);

        Assert.AreEqual(2, result.Items.Count);
        Assert.AreEqual(ImportItemType.Application, result.Items[0].ItemType);
        Assert.AreEqual(ImportItemType.LicenseEntry, result.Items[1].ItemType);
        Assert.IsTrue(result.Items[1].PrimarySecret.StartsWith("SNP1-", StringComparison.Ordinal));
    }

    [TestMethod]
    public void DuplicateDetectorFlagsDuplicatesCorrectly()
    {
        var existingSites = new List<Website>
        {
            new("site-1", "GitHub", "https://github.com/login", Array.Empty<string>(), "", Array.Empty<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null)
        };

        var items = new List<ImportItem>
        {
            new() { ItemType = ImportItemType.Website, DisplayTitle = "github", Url = "https://github.com", PrimarySecret = "" },
            new() { ItemType = ImportItemType.Website, DisplayTitle = "GitLab", Url = "https://gitlab.com", PrimarySecret = "" }
        };

        DuplicateDetector.DetectDuplicates(items, existingWebsites: existingSites);

        Assert.IsTrue(items[0].IsDuplicate);
        Assert.IsFalse(items[0].IsSelectedForImport);
        Assert.IsFalse(items[1].IsDuplicate);
        Assert.IsTrue(items[1].IsSelectedForImport);
    }

    [TestMethod]
    public async Task FolderScannerScansEntireSamplesDirectory()
    {
        string samplesDir = GetSamplesDirectory();
        if (!Directory.Exists(samplesDir)) Assert.Fail("Samples dir not found");

        var scanner = new FolderScanner();
        var (detections, allItems) = await scanner.ScanAndParseFolderAsync(samplesDir);

        Assert.IsTrue(detections.Count >= 40, $"Expected at least 40 detected files, found {detections.Count}");
        Assert.IsTrue(allItems.Count > 200, $"Expected >200 extracted items, found {allItems.Count}");
    }
}
