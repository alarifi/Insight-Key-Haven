using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.ImportExport.Tests;

[TestClass]
public sealed class UnifiedImportRegressionTests
{
    [TestMethod]
    public async Task BrowserAndCanonicalCsvPreserveExactSecrets()
    {
        var path = Path.Combine(Path.GetTempPath(), $"edge_{Guid.NewGuid():N}.csv");
        try
        {
            await File.WriteAllTextAsync(path, "name,url,username,password\nExample,https://example.com,alice,\"  secret  \"");
            var browser = await new EdgeCsvAdapter().ParseAsync(path, await ImportDetector.DetectAsync(path));
            Assert.AreEqual("  secret  ", browser.Items.Single(i => i.ItemType == ImportItemType.WebsiteLogin).PrimarySecret);
            string canonical = "Record_Type,Group_ID,Website_Name,Website_URL,Username,Password\nWebsite,W1,Example,https://example.com,,\nWebsiteLogin,W1,Example,https://example.com,alice,\"  secret  \"";
            Assert.AreEqual("  secret  ", CanonicalCsvAdapter.ParseText(canonical, "synthetic").Items.Single(i => i.ItemType == ImportItemType.WebsiteLogin).PrimarySecret);
        }
        finally { File.Delete(path); }
    }
    [TestMethod]
    public async Task RecoveryHeaderIsHeldEvenWhenFilenameIsOrdinary()
    {
        var path = Path.Combine(Path.GetTempPath(), $"Account_{Guid.NewGuid():N}.txt");
        try
        {
            await File.WriteAllTextAsync(path, "[Recovery codes]\nAAAA-BBBB-CCCC");
            var result = await new SoftwareKeyListIniAdapter().ParseAsync(path, await ImportDetector.DetectAsync(path));
            Assert.IsFalse(result.Items.Any(i => i.ItemType == ImportItemType.LicenseEntry));
            Assert.IsTrue(result.Items.All(i => i.NeedsReview && !i.IsSelectedForImport));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public async Task CleanupWorkbookKeepsNotesAndExactPasswordsAndRejectsMaskedExport()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cleanup_{Guid.NewGuid():N}.xlsx");
        var now = DateTimeOffset.UtcNow;
        var site = new Website("site", "Example", "https://example.com", [], "", [], false, now, now, null);
        var login = new WebsiteLogin("login", "site", "Main", "alice@example.com", "alice", "  secret  ", "", "TOTP-EXAMPLE", [], "", false, now, now);
        var note = new SecureNote("note", "Recovery", "Recovery Codes", "CODE-EXAMPLE", "", "", [], false, now, now, null);
        try
        {
            await File.WriteAllBytesAsync(path, CleanupWorkbookBuilder.BuildWorkbook([site], [login], [], [], [], [], [note], [], includeSensitive: true));
            var parsed = CleanupWorkbookImportAdapter.Parse(path);
            Assert.AreEqual("CODE-EXAMPLE", parsed.Items.Single(i => i.ItemType == ImportItemType.SecureNote).PrimarySecret);
            Assert.AreEqual("  secret  ", parsed.Items.Single(i => i.ItemType == ImportItemType.WebsiteLogin).PrimarySecret);
            await File.WriteAllBytesAsync(path, CleanupWorkbookBuilder.BuildWorkbook([site], [login], [], [], [], [], [note], [], includeSensitive: false));
            Assert.ThrowsExactly<InvalidDataException>(() => CleanupWorkbookImportAdapter.Parse(path));
        }
        finally { File.Delete(path); }
    }
    [TestMethod]
    public async Task WorkbookWithNonstandardPictureNameStillImportsCellData()
    {
        var path = Path.Combine(Path.GetTempPath(), $"table_{Guid.NewGuid():N}.xlsx");
        try
        {
            using (var book = new ClosedXML.Excel.XLWorkbook())
            {
                var sheet = book.AddWorksheet("Products");
                sheet.Cell(1, 1).Value = "Software"; sheet.Cell(1, 2).Value = "Serial";
                sheet.Cell(2, 1).Value = "Recorder"; sheet.Cell(2, 2).Value = "AAAA-BBBB-CCCC";
                using var image = new MemoryStream(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII="));
                sheet.AddPicture(image, "Test"); book.SaveAs(path);
            }
            using (var archive = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Update))
            {
                var entry = archive.GetEntry("xl/drawings/drawing1.xml")!;
                string xml;
                using (var reader = new StreamReader(entry.Open())) xml = reader.ReadToEnd();
                entry.Delete();
                using var writer = new StreamWriter(archive.CreateEntry("xl/drawings/drawing1.xml").Open());
                writer.Write(xml.Replace("name=\"Test\"", "name=\"" + new string('X', 60) + "\"", StringComparison.Ordinal));
            }
            var tables = await TabularImportReader.ReadAsync(path);
            Assert.AreEqual("AAAA-BBBB-CCCC", TabularImportReader.Parse(tables.Single()).Items.Single(i => i.ItemType == ImportItemType.LicenseEntry).PrimarySecret);
        }
        finally { File.Delete(path); }
    }
    [TestMethod]
    public async Task BareKeysFilenameRequiresProductAssignment()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "keys.txt");
            await File.WriteAllTextAsync(path, "AAAA-BBBB-CCCC");
            var result = await new SimpleAppKeyAdapter().ParseAsync(path, await ImportDetector.DetectAsync(path));
            Assert.IsTrue(result.Items.All(i => i.NeedsReview && !i.IsSelectedForImport));
        }
        finally { Directory.Delete(root, true); }
    }
    [TestMethod]
    public async Task SemicolonCsvKeepsLiteralCommasInPasswords()
    {
        var path = Path.Combine(Path.GetTempPath(), $"table_{Guid.NewGuid():N}.csv");
        try
        {
            await File.WriteAllTextAsync(path, "Website;URL;Username;Password\nExample;https://example.com;alice;secret,part");
            var table = (await TabularImportReader.ReadAsync(path)).Single();
            var result = TabularImportReader.Parse(table);
            Assert.AreEqual("secret,part", result.Items.Single(i => i.ItemType == ImportItemType.WebsiteLogin).PrimarySecret);
        }
        finally { File.Delete(path); }
    }
    [TestMethod]
    public async Task SpreadsheetSheetsAreMappedWithoutEvaluatingFormulas()
    {
        var path = Path.Combine(Path.GetTempPath(), $"table_{Guid.NewGuid():N}.xlsx");
        try
        {
            using (var book = new ClosedXML.Excel.XLWorkbook())
            {
                var sheet = book.AddWorksheet("Products");
                sheet.Cell(1, 1).Value = "Company"; sheet.Cell(1, 2).Value = "Software"; sheet.Cell(1, 3).Value = "License Key";
                sheet.Cell(2, 1).Value = "Example"; sheet.Cell(2, 2).Value = "Recorder"; sheet.Cell(2, 3).Value = "AAAA-BBBB-CCCC";
                sheet.Cell(3, 1).Value = "Example"; sheet.Cell(3, 2).Value = "Recorder"; sheet.Cell(3, 3).FormulaA1 = "1+1";
                book.SaveAs(path);
            }
            var tables = await TabularImportReader.ReadAsync(path);
            var result = TabularImportReader.Parse(tables.Single());
            Assert.AreEqual(1, result.Items.Count(i => i.ItemType == ImportItemType.Application));
            Assert.AreEqual(2, result.Items.Count(i => i.ItemType == ImportItemType.LicenseEntry));
            Assert.IsTrue(result.Items.Single(i => i.PrimarySecret == "=1+1").NeedsReview);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public async Task SavedMappingPreservesPasswordWhitespace()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "custom.csv");
            await File.WriteAllTextAsync(path, "Portal;Address;Identity;Credential\nExample;https://example.com;alice;\"  secret  \"");
            var table = (await TabularImportReader.ReadAsync(path)).Single();
            var mappings = new Dictionary<string, string> { ["Portal"] = "Website_Name", ["Address"] = "Website_URL", ["Identity"] = "Username", ["Credential"] = "Password" };
            await MappingProfileStore.SaveProfileAsync(root, new MappingProfile("test", "Test", table.HeaderSignature, mappings, DateTimeOffset.UtcNow));
            var profile = MappingProfileStore.FindBestMatch(await MappingProfileStore.LoadProfilesAsync(root), table.HeaderSignature);
            Assert.IsNotNull(profile);
            var result = TabularImportReader.Parse(table, profile.FieldMappings);
            Assert.AreEqual("  secret  ", result.Items.Single(i => i.ItemType == ImportItemType.WebsiteLogin).PrimarySecret);
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void AmbiguousExistingProductNameRequiresReview()
    {
        var now = DateTimeOffset.UtcNow;
        AppRecord App(string id, string vendor) => new(id, "Recorder", vendor, "", "", "", "", "", "", [], false, now, now, null);
        var parent = new ImportItem { ItemType = ImportItemType.Application, DisplayTitle = "Recorder" };
        var key = new ImportItem { ItemType = ImportItemType.LicenseEntry, ParentTempId = parent.TempId, ParentName = "Recorder", PrimarySecret = "AAAA-BBBB-CCCC" };
        DuplicateDetector.DetectDuplicates([parent, key], existingApps: [App("a", "Vendor A"), App("b", "Vendor B")]);
        Assert.IsTrue(parent.NeedsReview);
        Assert.IsTrue(key.NeedsReview);
        Assert.IsFalse(key.IsSelectedForImport);
    }
    [TestMethod]
    public async Task FolderImportIncludesNestedFilesAndExcludesSystemIni()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var nested = Path.Combine(root, "Example Keys");
        Directory.CreateDirectory(nested);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(nested, "Recorder keys.txt"), "AAAA-BBBB-CCCC");
            await File.WriteAllTextAsync(Path.Combine(root, "desktop.ini"), "[.ShellClassInfo]\nIconResource=example.ico");
            var (detections, items) = await new FolderScanner().ScanAndParseFolderAsync(root);
            Assert.AreEqual(1, detections.Count);
            Assert.AreEqual(1, items.Count(i => i.ItemType == ImportItemType.LicenseEntry));
        }
        finally { Directory.Delete(root, true); }
    }
    [TestMethod]
    public async Task UnknownContentIsHeldForReviewWithoutLeakingIntoTitle()
    {
        var path = Path.Combine(Path.GetTempPath(), $"unknown_{Guid.NewGuid():N}.txt");
        try
        {
            await File.WriteAllTextAsync(path, "private-ambiguous-value");
            var result = await new ManualMappingAdapter().ParseAsync(path, await ImportDetector.DetectAsync(path));
            Assert.IsTrue(result.Items.All(i => i.NeedsReview && !i.IsSelectedForImport));
            Assert.IsFalse(result.Items.Any(i => i.DisplayTitle.Contains("private-ambiguous-value", StringComparison.Ordinal)));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public async Task GenericCsvGroupsProductsInsteadOfCreatingOneNotePerLine()
    {
        var path = Path.Combine(Path.GetTempPath(), $"table_{Guid.NewGuid():N}.csv");
        try
        {
            await File.WriteAllTextAsync(path, "Company,Software,License Key\nExample,Recorder,AAAA-BBBB-CCCC\nExample,Recorder,DDDD-EEEE-FFFF");
            var result = await new ManualMappingAdapter().ParseAsync(path, await ImportDetector.DetectAsync(path));
            Assert.AreEqual(1, result.Items.Count(i => i.ItemType == ImportItemType.Application));
            Assert.AreEqual(2, result.Items.Count(i => i.ItemType == ImportItemType.LicenseEntry));
            Assert.IsTrue(result.Items.All(i => i.Vendor == "Example"));
        }
        finally { File.Delete(path); }
    }
    [TestMethod]
    public void ExistingLoginIsSkippedAndChangedPasswordRequiresReview()
    {
        var now = DateTimeOffset.UtcNow;
        var sites = new[] { new Website("site", "Portal", "https://example.com", [], "", [], false, now, now, null) };
        var logins = new[] { new WebsiteLogin("login", "site", "Main", "", "alice", "old-secret", "", "", [], "", false, now, now) };
        var same = new ImportItem { ItemType = ImportItemType.WebsiteLogin, ParentName = "Portal", UsernameOrEmail = "alice", PrimarySecret = "old-secret" };
        var changed = new ImportItem { ItemType = ImportItemType.WebsiteLogin, ParentName = "Portal", UsernameOrEmail = "alice", PrimarySecret = "new-secret" };
        DuplicateDetector.DetectDuplicates([same, changed], sites, logins);
        Assert.IsTrue(same.IsDuplicate);
        Assert.IsFalse(same.IsSelectedForImport);
        Assert.IsTrue(changed.NeedsReview);
        Assert.IsFalse(changed.IsSelectedForImport);
    }

    [TestMethod]
    public async Task KeyOnlyShortFileUsesFilenameAndPreservesEveryKey()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "Example Recorder keys.txt");
            await File.WriteAllTextAsync(path, "AAAA-BBBB-CCCC\nDDDD-EEEE-FFFF\nGGGG-HHHH-IIII");
            var detection = await ImportDetector.DetectAsync(path);
            var result = await new SimpleAppKeyAdapter().ParseAsync(path, detection);
            Assert.AreEqual("Example Recorder", result.Items.Single(i => i.ItemType == ImportItemType.Application).DisplayTitle);
            Assert.AreEqual(3, result.Items.Count(i => i.ItemType == ImportItemType.LicenseEntry));
        }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public async Task PlainProductHeadingsSplitIntoSeparateApplications()
    {
        var path = Path.Combine(Path.GetTempPath(), $"products_{Guid.NewGuid():N}.ini");
        try
        {
            await File.WriteAllTextAsync(path, "Example Recorder 5\nAAAA-BBBB-CCCC\nDDDD-EEEE-FFFF\n\nExample Converter 2\nGGGG-HHHH-IIII\n");
            var result = await new SoftwareKeyListIniAdapter().ParseAsync(path, await ImportDetector.DetectAsync(path));
            Assert.AreEqual(2, result.Items.Count(i => i.ItemType == ImportItemType.Application));
            Assert.AreEqual(3, result.Items.Count(i => i.ItemType == ImportItemType.LicenseEntry));
            Assert.AreEqual("Example Converter 2", result.Items.Last(i => i.ItemType == ImportItemType.LicenseEntry).ParentName);
        }
        finally { File.Delete(path); }
    }
}
