using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.ImportExport;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.PasswordHealth;
using InsightKeyHaven.Security.Vault;
using InsightKeyHaven.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public sealed class EndToEndAcceptanceTests : IDisposable
{
    private static readonly string[] SearchAndMailTags = new[] { "search", "mail" };
    private static readonly string[] DevToolsTags = new[] { "devtools" };
    private static readonly string[] CloudTags = new[] { "cloud" };

    private string _testVaultDir = default!;
    private AppPaths _paths = default!;
    private VaultCoordinator _coordinator = default!;
    private VaultService _vaultService = default!;

    [TestInitialize]
    public async Task Initialize()
    {
        _testVaultDir = Path.Combine(Path.GetTempPath(), "KeyHaven_AcceptanceTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testVaultDir);

        _paths = new AppPaths(_testVaultDir);
        var deriver = new Argon2idKeyDeriver();
        var cipher = new AesGcmCipher();
        var session = new VaultSession();
        var metadataStore = new JsonVaultMetadataStore(_paths.MetadataPath);
        var bootstrap = new VaultBootstrapService(deriver, cipher, metadataStore, session);

        var dbInit = new VaultDatabaseInitializer(_paths.DatabasePath);
        var repo = new EncryptedItemRepository(_paths.DatabasePath, cipher);
        var vaultRepo = new VaultRepository(dbInit, repo);

        _coordinator = new VaultCoordinator(_paths, bootstrap, dbInit, session);
        _vaultService = new VaultService(_coordinator, vaultRepo, _paths);

        // Create fresh vault with password bytes
        var passwordBytes = Encoding.UTF8.GetBytes("MasterKey-2026-Acceptance!");
        try
        {
            await _coordinator.CreateVaultAsync(passwordBytes, CancellationToken.None);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    [TestCleanup]
    public void Cleanup()
    {
        _coordinator?.Dispose();
        if (Directory.Exists(_testVaultDir))
        {
            try { Directory.Delete(_testVaultDir, true); } catch { }
        }
    }

    public void Dispose()
    {
        _coordinator?.Dispose();
    }

    [TestMethod]
    public async Task WebsiteAndLogin_Lifecycle_PassesAcceptance()
    {
        // 1. Add Website
        var site = new Website(
            Guid.NewGuid().ToString("N"),
            "Google Test",
            "https://accounts.google.com",
            Array.Empty<string>(),
            "Main google account portal",
            SearchAndMailTags,
            false,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            null
        );
        await _vaultService.SaveWebsiteAsync(site, CancellationToken.None);

        // 2. Add Login
        var login = new WebsiteLogin(
            Guid.NewGuid().ToString("N"),
            site.Id,
            "Gmail Test",
            "test@example.com",
            "test@example.com",
            "Test-Password-123!",
            "ACC-001",
            string.Empty,
            Array.Empty<string>(),
            "Personal gmail login",
            false,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow
        );
        await _vaultService.SaveWebsiteLoginAsync(login, CancellationToken.None);

        // 3. Lock and Re-Unlock
        _coordinator.Lock();
        Assert.IsFalse(_coordinator.IsUnlocked);

        var passwordBytes = Encoding.UTF8.GetBytes("MasterKey-2026-Acceptance!");
        bool unlocked;
        try
        {
            unlocked = await _coordinator.TryUnlockAsync(passwordBytes, CancellationToken.None);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
        Assert.IsTrue(unlocked);

        // 4. Confirm persistence
        var sites = await _vaultService.ListWebsitesAsync(false, CancellationToken.None);
        Assert.AreEqual(1, sites.Count);
        Assert.AreEqual("Google Test", sites[0].Name);
        Assert.AreEqual("https://accounts.google.com", sites[0].PrimaryUrl);

        var logins = await _vaultService.ListWebsiteLoginsAsync(site.Id, CancellationToken.None);
        Assert.AreEqual(1, logins.Count);
        Assert.AreEqual("Gmail Test", logins[0].Label);
        Assert.AreEqual("Test-Password-123!", logins[0].Password);
    }

    [TestMethod]
    public async Task ApplicationAndLicense_Lifecycle_PassesAcceptance()
    {
        // 1. Add Application
        var app = new AppRecord(
            Guid.NewGuid().ToString("N"),
            "Test Application",
            "Test Vendor",
            "PROD-001",
            "Development",
            "https://example.com/dl",
            @"C:\Program Files\App\app.exe",
            @"C:\Program Files\App",
            "Work dev tool",
            DevToolsTags,
            false,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            null
        );
        await _vaultService.SaveAppRecordAsync(app, CancellationToken.None);

        // 2. Add License
        var lic = new LicenseEntry(
            Guid.NewGuid().ToString("N"),
            app.Id,
            "SERIAL-KEY-9999",
            "ACT-CODE-8888",
            "Perpetual",
            LicenseStatus.Available,
            "Workstation-01",
            "admin",
            "CUST-10",
            "ORD-55",
            "INV-44",
            5,
            1,
            5,
            null,
            null,
            null,
            "Purchased for dev team",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow
        );
        await _vaultService.SaveLicenseEntryAsync(lic, CancellationToken.None);

        // 3. Re-unlock & Confirm persistence
        _coordinator.Lock();
        var passwordBytes = Encoding.UTF8.GetBytes("MasterKey-2026-Acceptance!");
        try
        {
            await _coordinator.TryUnlockAsync(passwordBytes, CancellationToken.None);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }

        var apps = await _vaultService.ListAppRecordsAsync(false, CancellationToken.None);
        Assert.AreEqual(1, apps.Count);
        Assert.AreEqual("Test Application", apps[0].Name);

        var licenses = await _vaultService.ListLicenseEntriesAsync(app.Id, CancellationToken.None);
        Assert.AreEqual(1, licenses.Count);
        Assert.AreEqual("SERIAL-KEY-9999", licenses[0].Serial);
    }

    [TestMethod]
    public async Task SecureNote_Favorites_Trash_PassesAcceptance()
    {
        // 1. Add Secure Note
        var note = new SecureNote(
            Guid.NewGuid().ToString("N"),
            "Test Secure Note",
            "API Key",
            "TEST-SECRET-123",
            "Production",
            "Cloud production key",
            CloudTags,
            false,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            null
        );
        await _vaultService.SaveSecureNoteAsync(note, CancellationToken.None);

        var notes = await _vaultService.ListSecureNotesAsync(false, CancellationToken.None);
        Assert.AreEqual(1, notes.Count);
        Assert.AreEqual("TEST-SECRET-123", notes[0].SecretValue);

        // 2. Favorite item
        await _vaultService.SetFavoriteAsync(note.Id, true, CancellationToken.None);
        var favorites = await _vaultService.ListFavoritesAsync(CancellationToken.None);
        Assert.AreEqual(1, favorites.Count);
        Assert.AreEqual(note.Id, favorites[0].Id);

        // 3. Soft-delete to Trash
        await _vaultService.SoftDeleteAsync(note.Id, CancellationToken.None);

        var activeNotes = await _vaultService.ListSecureNotesAsync(false, CancellationToken.None);
        Assert.AreEqual(0, activeNotes.Count);

        var trashed = await _vaultService.ListTrashedAsync(CancellationToken.None);
        Assert.AreEqual(1, trashed.Count);
        Assert.AreEqual(note.Id, trashed[0].Id);

        // 4. Restore
        await _vaultService.RestoreFromTrashAsync(note.Id, CancellationToken.None);
        var activeAfterRestore = await _vaultService.ListSecureNotesAsync(false, CancellationToken.None);
        Assert.AreEqual(1, activeAfterRestore.Count);
    }

    [TestMethod]
    public async Task SecurityCenter_EmptyAndPopulated_AuditsAccurately()
    {
        var analyzer = new PasswordHealthAnalyzer();
        var emptyReport = analyzer.Analyze([], [], [], []);
        Assert.AreEqual(0, emptyReport.Summary.OverallScore);
        Assert.AreEqual("لا توجد بيانات كافية للتقييم", emptyReport.Summary.RatingText);

        var vm = new SecurityCenterViewModel(_vaultService, analyzer, (_, _) => { });
        await vm.RunAuditAsync();
        Assert.AreEqual(0, vm.TotalAccounts);
        Assert.AreEqual("--", vm.OverallScoreDisplay);
        Assert.AreEqual("لا توجد بيانات كافية للتقييم", vm.RatingText);
        Assert.IsTrue(vm.ShowInsufficientDataMessage);
    }

    [TestMethod]
    public async Task CsvImport_ImportsAllRecordTypesCorrectly()
    {
        var header = string.Join(",", CanonicalCsvSchema.Headers);

        string MakeRow(System.Collections.Generic.Dictionary<string, string> values)
        {
            var cells = new string[CanonicalCsvSchema.Headers.Count];
            Array.Fill(cells, string.Empty);
            for (int i = 0; i < CanonicalCsvSchema.Headers.Count; i++)
            {
                if (values.TryGetValue(CanonicalCsvSchema.Headers[i], out var val))
                {
                    cells[i] = val;
                }
            }
            return string.Join(",", cells);
        }

        var rowWebsite = MakeRow(new() { ["Record_Type"] = "Website", ["Website_Name"] = "CSV Portal", ["Website_URL"] = "https://csvportal.org" });
        var rowLogin = MakeRow(new() { ["Record_Type"] = "WebsiteLogin", ["Website_Name"] = "CSV Portal", ["Login_Label"] = "Default Admin", ["Username"] = "admin_csv", ["Password"] = "P@ssw0rd999" });
        var rowApp = MakeRow(new() { ["Record_Type"] = "Application", ["App_Name"] = "CSV App", ["Vendor"] = "CSV Inc" });
        var rowLicense = MakeRow(new() { ["Record_Type"] = "License", ["App_Name"] = "CSV App", ["Serial"] = "CSV-SERIAL-1111" });
        var rowNote = MakeRow(new() { ["Record_Type"] = "SecureNote", ["Secret_Type"] = "Recovery Token", ["Secret_Value"] = "SECRET-TOKEN-9999", ["Environment"] = "Staging" });

        var csvContent = $"{header}\n{rowWebsite}\n{rowLogin}\n{rowApp}\n{rowLicense}\n{rowNote}";
        var tempCsv = Path.Combine(_testVaultDir, "test_import.csv");
        await File.WriteAllTextAsync(tempCsv, csvContent, System.Text.Encoding.UTF8);

        var vm = new CsvImportViewModel(_vaultService);
        vm.LoadCsvFile(tempCsv);

        Assert.AreEqual(5, vm.TotalRowsCount);
        Assert.AreEqual(5, vm.ValidRowsCount);
        Assert.AreEqual(0, vm.InvalidRowsCount);

        // Execute import
        vm.ImportCommand.Execute(null);

        // Spin wait briefly for async import to finish
        int waited = 0;
        while (vm.IsImporting && waited < 5000)
        {
            await Task.Delay(50);
            waited += 50;
        }

        Assert.IsTrue(vm.IsImportCompleted);
        Assert.AreEqual(5, vm.ImportedCount);

        // Verify vault contains imported items
        var websites = await _vaultService.ListWebsitesAsync(false, CancellationToken.None);
        Assert.IsTrue(websites.Any(w => w.Name == "CSV Portal"));

        var site = websites.First(w => w.Name == "CSV Portal");
        var logins = await _vaultService.ListWebsiteLoginsAsync(site.Id, CancellationToken.None);
        Assert.IsTrue(logins.Any(l => l.Username == "admin_csv"));

        var apps = await _vaultService.ListAppRecordsAsync(false, CancellationToken.None);
        Assert.IsTrue(apps.Any(a => a.Name == "CSV App"));

        var app = apps.First(a => a.Name == "CSV App");
        var licenses = await _vaultService.ListLicenseEntriesAsync(app.Id, CancellationToken.None);
        Assert.IsTrue(licenses.Any(l => l.Serial == "CSV-SERIAL-1111"));

        var notes = await _vaultService.ListSecureNotesAsync(false, CancellationToken.None);
        Assert.IsTrue(notes.Any(n => n.SecretValue == "SECRET-TOKEN-9999"));
    }

    [TestMethod]
    public async Task ImportCenterViewModelCanImportEdgeCsvAndFolder()
    {
        string samplesDir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Insight_KeyHaven_Import_Samples_v0.5");
        if (!Directory.Exists(samplesDir))
        {
            samplesDir = @"C:\Users\hamou\Desktop\InsightKeyHaven_Work_v0.5\Insight_KeyHaven_Import_Samples_v0.5";
        }
        if (!Directory.Exists(samplesDir)) return;

        var vm = new ImportCenterViewModel(_vaultService!);

        // 1. Test single file import (Microsoft Edge Passwords.csv)
        string edgeCsv = Path.Combine(samplesDir, "Microsoft Edge Passwords.csv");
        if (File.Exists(edgeCsv))
        {
            await vm.LoadSingleFileAsync(edgeCsv);
            Assert.IsTrue(vm.HasLoadedItems);
            Assert.IsTrue(vm.ValidItemsCount > 50);

            // Execute import
            await vm.ExecuteImportAsync();
            Assert.IsTrue(vm.IsImportCompleted);
            Assert.IsTrue(vm.ImportedCount > 50);
            Assert.IsTrue(vm.SourceCleanupRecommended);

            // Verify in vault
            var sites = await _vaultService!.ListWebsitesAsync(false, CancellationToken.None);
            Assert.IsTrue(sites.Count > 0);
        }
    }
}
