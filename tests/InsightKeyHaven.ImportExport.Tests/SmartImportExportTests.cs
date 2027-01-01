using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using ClosedXML.Excel;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.ImportExport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.ImportExport.Tests;

[TestClass]
public sealed class SmartImportExportTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly string[] EmptyStrings = Array.Empty<string>();

    [TestMethod]
    public void StrictValidatorRejectsMissingPasswordForLogin()
    {
        var outcome = StrictImportValidator.ValidateWebsiteLogin("https://example.com", "admin@example.com", string.Empty, false);
        Assert.AreEqual(ImportStatus.Rejected, outcome.Status);
        Assert.IsTrue(outcome.Reason!.Contains("فارغة", StringComparison.Ordinal));
    }

    [TestMethod]
    public void StrictValidatorAllowsPasskeyOrSsoWhenProven()
    {
        var outcome = StrictImportValidator.ValidateWebsiteLogin("https://example.com", "admin@example.com", string.Empty, isExplicitSsoOrPasskey: true);
        Assert.AreEqual(ImportStatus.NeedsReview, outcome.Status);
        Assert.IsTrue(outcome.Reason!.Contains("Passkey", StringComparison.Ordinal));
    }

    [TestMethod]
    public void StrictValidatorValidatesValidLogin()
    {
        var outcome = StrictImportValidator.ValidateWebsiteLogin("https://example.com", "admin@example.com", "P@ssw0rd123!", false);
        Assert.AreEqual(ImportStatus.Valid, outcome.Status);
    }

    [TestMethod]
    public void StrictValidatorRejectsEmptyLicenseKey()
    {
        var outcome = StrictImportValidator.ValidateLicense("Photoshop", string.Empty);
        Assert.AreEqual(ImportStatus.Rejected, outcome.Status);
    }

    [TestMethod]
    public void StrictValidatorValidatesLicenseKey()
    {
        var outcome = StrictImportValidator.ValidateLicense("Photoshop", "1234-5678-9012-3456");
        Assert.AreEqual(ImportStatus.Valid, outcome.Status);
    }

    [TestMethod]
    public void StrictValidatorMasksSecretsSafely()
    {
        string secret = "SecretPassword123";
        string masked = StrictImportValidator.MaskSecret(secret);
        Assert.AreNotEqual(secret, masked);
        Assert.IsTrue(masked.Contains('*', StringComparison.Ordinal));
    }

    [TestMethod]
    public void ProductTitleNormalizerCleansVendorAndExtractsVersion()
    {
        var norm = ProductTitleNormalizer.Normalize("Ashampoo WinOptimizer 26 Pro.ini");
        Assert.AreEqual("Ashampoo", norm.Vendor);
        Assert.AreEqual("WinOptimizer", norm.ApplicationName);
        Assert.AreEqual("26", norm.Version);
        Assert.AreEqual("Pro", norm.Edition);
    }

    [TestMethod]
    public void ProductTitleNormalizerExtractsKeyPrefixVersion()
    {
        var norm = ProductTitleNormalizer.Normalize("BKG9-XXXX-YYYY");
        Assert.AreEqual("9", norm.Version);
    }

    [TestMethod]
    public void DuplicateConflictEngineIdentifiesExactAndConflictingDuplicates()
    {
        var exact = DuplicateConflictEngine.AssessLogin(
            "https://example.com", "user@example.com", "pass123",
            "https://example.com", "user@example.com", "pass123");
        Assert.AreEqual(DuplicateCategory.ExactDuplicate, exact.Category);

        var conflict = DuplicateConflictEngine.AssessLogin(
            "https://example.com", "user@example.com", "newPass999",
            "https://example.com", "user@example.com", "pass123");
        Assert.AreEqual(DuplicateCategory.ConflictingDuplicate, conflict.Category);
    }

    [TestMethod]
    public async Task ArchiveProcessorExtractsEntriesSafely()
    {
        string tempZip = Path.Combine(Path.GetTempPath(), $"test_archive_{Guid.NewGuid():N}.zip");
        try
        {
            using (var zipStream = new FileStream(tempZip, FileMode.Create))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("Adobe Photoshop Keys.txt");
                using var writer = new StreamWriter(entry.Open());
                writer.WriteLine("Adobe Photoshop 2024");
                writer.WriteLine("1234-5678-9012-3456");
            }

            var entries = await ArchiveImportProcessor.ReadZipEntriesSafelyAsync(tempZip);
            Assert.AreEqual(1, entries.Count);
            Assert.AreEqual("Adobe Photoshop Keys.txt", entries[0].FileName);
            Assert.IsTrue(entries[0].Content.Contains("1234-5678-9012-3456", StringComparison.Ordinal));
        }
        finally
        {
            if (File.Exists(tempZip)) File.Delete(tempZip);
        }
    }

    [TestMethod]
    public async Task ArchiveProcessorRejectsZipSlipPathTraversal()
    {
        string tempZip = Path.Combine(Path.GetTempPath(), $"test_zipslip_{Guid.NewGuid():N}.zip");
        try
        {
            using (var zipStream = new FileStream(tempZip, FileMode.Create))
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("../../windows/system32/calc.exe");
                using var writer = new StreamWriter(entry.Open());
                writer.WriteLine("malicious");
            }

            bool exceptionThrown = false;
            try
            {
                await ArchiveImportProcessor.ReadZipEntriesSafelyAsync(tempZip);
            }
            catch (InvalidOperationException)
            {
                exceptionThrown = true;
            }

            Assert.IsTrue(exceptionThrown, "ZipSlip attempt must throw InvalidOperationException.");
        }
        finally
        {
            if (File.Exists(tempZip)) File.Delete(tempZip);
        }
    }

    [TestMethod]
    public void CleanupWorkbookGeneratesThirteenSheetsAndSanitizesFormulas()
    {
        var websites = new List<Website>
        {
            new("site-1", "=SUM(A1:B1)", "https://example.com", EmptyStrings, "notes", EmptyStrings, false, Now, Now, null)
        };
        var logins = new List<WebsiteLogin>
        {
            new("login-1", "site-1", "Admin @Portal", "admin@example.com", "admin", "+Secret123", "", "", EmptyStrings, "notes", false, Now, Now)
        };
        var apps = new List<AppRecord>
        {
            new("app-1", "-Malicious App", "Vendor", "PROD1", "Category", "", "", "", "notes", EmptyStrings, false, Now, Now, null)
        };

        byte[] workbookBytes = CleanupWorkbookBuilder.BuildWorkbook(
            websites, logins, apps,
            Array.Empty<AppAccount>(), Array.Empty<AppVersion>(), Array.Empty<LicenseEntry>(),
            Array.Empty<SecureNote>(), Array.Empty<VaultDocument>(),
            null, includeSensitive: true);

        Assert.IsNotNull(workbookBytes);
        Assert.IsTrue(workbookBytes.Length > 0);

        using var ms = new MemoryStream(workbookBytes);
        using var workbook = new XLWorkbook(ms);

        Assert.AreEqual(13, workbook.Worksheets.Count);

        // Formula injection sanitization check:
        Assert.AreEqual("'=SUM(A1:B1)", CleanupWorkbookBuilder.SanitizeForSpreadsheet("=SUM(A1:B1)"));
        Assert.AreEqual("'+Secret", CleanupWorkbookBuilder.SanitizeForSpreadsheet("+Secret"));
        Assert.AreEqual("'-Malicious", CleanupWorkbookBuilder.SanitizeForSpreadsheet("-Malicious"));
        Assert.AreEqual("'@Command", CleanupWorkbookBuilder.SanitizeForSpreadsheet("@Command"));
        Assert.AreEqual("NormalText", CleanupWorkbookBuilder.SanitizeForSpreadsheet("NormalText"));

        var siteSheet = workbook.Worksheet("06_Websites");
        Assert.IsFalse(siteSheet.Cell(2, 3).HasFormula, "Cell with sanitized formula must not be treated as executable formula.");
    }

    [TestMethod]
    public async Task VaultExportServiceExportsAllSixFormatsSuccessfully()
    {
        var websites = new List<Website>
        {
            new("w1", "GitHub", "https://github.com", EmptyStrings, "notes", EmptyStrings, false, Now, Now, null)
        };
        var logins = new List<WebsiteLogin>
        {
            new("l1", "w1", "Work", "dev@github.com", "dev", "superSecret", "", "", EmptyStrings, "notes", false, Now, Now)
        };
        var apps = new List<AppRecord>
        {
            new("a1", "Visual Studio", "Microsoft", "VS2022", "IDE", "", "", "", "notes", EmptyStrings, false, Now, Now, null)
        };
        var data = new VaultExportData(websites, logins, apps, Array.Empty<AppAccount>(), Array.Empty<AppVersion>(), Array.Empty<LicenseEntry>(), Array.Empty<SecureNote>(), Array.Empty<VaultDocument>());

        var xlsx = await VaultExportService.ExportAsync(data, ExportFormat.Xlsx, false);
        Assert.IsTrue(xlsx.Length > 0);

        var csv = await VaultExportService.ExportAsync(data, ExportFormat.CanonicalCsv, false);
        string csvText = Encoding.UTF8.GetString(csv);
        Assert.IsTrue(csvText.Contains("GitHub", StringComparison.Ordinal));
        Assert.IsFalse(csvText.Contains("superSecret", StringComparison.Ordinal));

        var json = await VaultExportService.ExportAsync(data, ExportFormat.Json, true);
        string jsonText = Encoding.UTF8.GetString(json);
        Assert.IsTrue(jsonText.Contains("superSecret", StringComparison.Ordinal));

        var xml = await VaultExportService.ExportAsync(data, ExportFormat.Xml, false);
        string xmlText = Encoding.UTF8.GetString(xml);
        Assert.IsTrue(xmlText.Contains("<KeyHavenVault", StringComparison.Ordinal));

        var html = await VaultExportService.ExportAsync(data, ExportFormat.Html, false);
        string htmlText = Encoding.UTF8.GetString(html);
        Assert.IsTrue(htmlText.Contains("<!DOCTYPE html>", StringComparison.Ordinal));

        var txt = await VaultExportService.ExportAsync(data, ExportFormat.Txt, false);
        string txtText = Encoding.UTF8.GetString(txt);
        Assert.IsTrue(txtText.Contains("GitHub", StringComparison.Ordinal));
    }

    [TestMethod]
    public void SemanticClassifierRealignsShiftedFieldsCorrectly()
    {
        var rawFields = new Dictionary<string, string>
        {
            ["Website name"] = "user@example.com",
            ["Website URL"] = "SecretPassword123!",
            ["Login"] = "Portal Name",
            ["Password"] = "https://portal.example.com"
        };

        var realigned = SemanticClassifier.RealignShiftedFields(rawFields);
        Assert.AreEqual("https://portal.example.com", realigned["Website URL"]);
        Assert.AreEqual("Portal Name", realigned["Website name"]);
        Assert.AreEqual("user@example.com", realigned["Login"]);
        Assert.AreEqual("SecretPassword123!", realigned["Password"]);
    }
}
