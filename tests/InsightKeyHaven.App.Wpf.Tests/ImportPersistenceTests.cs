using System.IO;
using System.Security.Cryptography;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.App.Wpf.ViewModels;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;
using InsightKeyHaven.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public sealed class ImportPersistenceTests : IDisposable
{
    [TestMethod]
    public async Task CleanupImportPreservesAccountAuthenticationFields()
    {
        var now = DateTimeOffset.UtcNow;
        var app = new AppRecord("app", "Recorder", "Example", "", "", "", "", "", "", [], false, now, now, null);
        var account = new AppAccount("account", "app", "Main", "alice@example.com", "alice", "  exact  ", "", "CUST-1", "", now, now, "TOTP-EXAMPLE", ["recovery-one", "recovery-two"]);
        var path = Path.Combine(_root, "cleanup.xlsx");
        await File.WriteAllBytesAsync(path, InsightKeyHaven.ImportExport.CleanupWorkbookBuilder.BuildWorkbook([], [], [app], [account], [], [], [], [], includeSensitive: true));
        var vm = new ImportCenterViewModel(_vault);
        await vm.LoadSingleFileAsync(path);
        await vm.ExecuteImportAsync();
        var stored = (await _vault.ListAllAppAccountsAsync()).Single();
        Assert.AreEqual("  exact  ", stored.Password);
        Assert.AreEqual("alice@example.com", stored.Email);
        Assert.AreEqual("TOTP-EXAMPLE", stored.TotpSecret);
        Assert.AreEqual(2, stored.RecoveryCodes!.Count);
    }
    [TestMethod]
    public async Task DeselectedParentsWithSameNameKeepDifferentVendorsSeparate()
    {
        var path = Path.Combine(_root, "products.csv");
        await File.WriteAllTextAsync(path, "Vendor,Software,Serial\nVendor A,Recorder,AAAA-BBBB-CCCC\nVendor B,Recorder,DDDD-EEEE-FFFF");
        var vm = new ImportCenterViewModel(_vault);
        await vm.LoadSingleFileAsync(path);
        foreach (var item in vm.DisplayedItems.Where(i => i.ItemType == InsightKeyHaven.ImportExport.ImportItemType.Application)) item.IsSelected = false;
        await vm.ExecuteImportAsync();
        var apps = await _vault.ListAppRecordsAsync();
        var licenses = await _vault.ListAllLicensesAsync();
        Assert.AreEqual(2, apps.Count);
        foreach (var license in licenses)
            Assert.AreEqual(license.Serial.StartsWith("AAAA", StringComparison.Ordinal) ? "Vendor A" : "Vendor B", apps.Single(a => a.Id == license.ApplicationId).Vendor);
    }

    [TestMethod]
    public async Task SerialAndActivationCodeAreBothPreserved()
    {
        var path = Path.Combine(_root, "products.csv");
        await File.WriteAllTextAsync(path, "Vendor,Software,Serial,Activation_Code\nExample,Recorder,AAAA-BBBB-CCCC,DDDD-EEEE-FFFF");
        var vm = new ImportCenterViewModel(_vault);
        await vm.LoadSingleFileAsync(path);
        await vm.ExecuteImportAsync();
        var license = (await _vault.ListAllLicensesAsync()).Single();
        Assert.AreEqual("AAAA-BBBB-CCCC", license.Serial);
        Assert.AreEqual("DDDD-EEEE-FFFF", license.ActivationCode);
    }
    private string _root = null!;
    private VaultSession _session = null!;
    private VaultService _vault = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        _root = Path.Combine(Path.GetTempPath(), "KeyHavenImportTests", Guid.NewGuid().ToString("N"));
        var paths = new AppPaths(_root);
        paths.EnsureDirectories();
        var db = new VaultDatabaseInitializer(paths.DatabasePath);
        await db.InitializeAsync();
        var cipher = new AesGcmCipher();
        _session = new VaultSession();
        _session.Unlock(RandomNumberGenerator.GetBytes(32));
        var bootstrap = new VaultBootstrapService(new Argon2idKeyDeriver(), cipher, new JsonVaultMetadataStore(paths.MetadataPath), _session);
        var coordinator = new VaultCoordinator(paths, bootstrap, db, _session);
        var repository = new VaultRepository(db, new EncryptedItemRepository(paths.DatabasePath, cipher));
        _vault = new VaultService(coordinator, repository, paths);
    }

    public void Dispose() => _session?.Dispose();

    [TestCleanup]
    public void Cleanup()
    {
        _session.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_root, true);
    }

    [TestMethod]
    public async Task ReimportAndSelectAllNeverDuplicateProductOrKeys()
    {
        var path = Path.Combine(_root, "Example Recorder keys.txt");
        await File.WriteAllTextAsync(path, "Example Recorder\nAAAA-BBBB-CCCC");
        var vm = new ImportCenterViewModel(_vault);
        await vm.LoadSingleFileAsync(path);
        await vm.ExecuteImportAsync();
        Assert.AreEqual(1, (await _vault.ListAppRecordsAsync()).Count);
        Assert.AreEqual(1, (await _vault.ListAllLicensesAsync()).Count);
        await File.WriteAllTextAsync(path, "Example Recorder\nDDDD-EEEE-FFFF");
        await vm.LoadSingleFileAsync(path);
        await vm.ExecuteImportAsync();
        var apps = await _vault.ListAppRecordsAsync();
        var licenses = await _vault.ListAllLicensesAsync();
        Assert.AreEqual(1, apps.Count, "New keys must reuse the existing parent.");
        Assert.AreEqual(2, licenses.Count);
        Assert.IsTrue(licenses.All(l => l.ApplicationId == apps[0].Id));
        await vm.LoadSingleFileAsync(path);
        vm.SelectAllCommand.Execute(null);
        await vm.ExecuteImportAsync();
        Assert.AreEqual(2, (await _vault.ListAllLicensesAsync()).Count);
    }

    [TestMethod]
    public async Task DuplicateAppearingAfterPreviewIsRecheckedBeforeSave()
    {
        var path = Path.Combine(_root, "Example Recorder keys.txt");
        await File.WriteAllTextAsync(path, "Example Recorder\nAAAA-BBBB-CCCC");
        var first = new ImportCenterViewModel(_vault);
        var second = new ImportCenterViewModel(_vault);
        await first.LoadSingleFileAsync(path);
        await second.LoadSingleFileAsync(path);
        await first.ExecuteImportAsync();
        await second.ExecuteImportAsync();
        Assert.AreEqual(1, (await _vault.ListAppRecordsAsync()).Count);
        Assert.AreEqual(1, (await _vault.ListAllLicensesAsync()).Count);
    }
}
