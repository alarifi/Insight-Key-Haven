using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Storage;

namespace InsightKeyHaven.Storage.Tests;

[TestClass]
public class VaultRepositoryTests
{
    private string _tempDb = default!;
    private VaultDatabaseInitializer _db = default!;
    private EncryptedItemRepository _encRepo = default!;
    private VaultRepository _repo = default!;
    private byte[] _vaultKey = default!;
    private AesGcmCipher _cipher = default!;

    [TestInitialize]
    public async Task Setup()
    {
        _tempDb = Path.Combine(Path.GetTempPath(), $"test_vault_{Guid.NewGuid():N}.db");
        _db = new VaultDatabaseInitializer(_tempDb);
        await _db.InitializeAsync(); // creates v1 then v2 meta

        _cipher = new AesGcmCipher();
        _encRepo = new EncryptedItemRepository(_tempDb, _cipher);
        _repo = new VaultRepository(_db, _encRepo);

        _vaultKey = new byte[32];
        Random.Shared.NextBytes(_vaultKey);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (File.Exists(_tempDb))
        {
            try { File.Delete(_tempDb); } catch { }
        }
        if (File.Exists(_tempDb + "-wal"))
        {
            try { File.Delete(_tempDb + "-wal"); } catch { }
        }
        if (File.Exists(_tempDb + "-shm"))
        {
            try { File.Delete(_tempDb + "-shm"); } catch { }
        }
    }

    [TestMethod]
    public async Task SaveAndRetrieveWebsite()
    {
        var website = new Website(Guid.NewGuid().ToString("N"), "My Site", "https://mysite.com", new List<string>(), "Notes", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        var id = await _repo.SaveWebsiteAsync(website, _vaultKey);
        
        var retrieved = await _repo.GetWebsiteAsync(id, _vaultKey);
        Assert.IsNotNull(retrieved);
        Assert.AreEqual("My Site", retrieved.Name);
    }

    [TestMethod]
    public async Task MultipleLoginsPerWebsite()
    {
        var websiteId = Guid.NewGuid().ToString("N");
        var l1 = new WebsiteLogin(Guid.NewGuid().ToString("N"), websiteId, "L1", "test@test.com", "u1", "p1", "", "", new List<string>(), "", false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var l2 = new WebsiteLogin(Guid.NewGuid().ToString("N"), websiteId, "L2", "test2@test.com", "u2", "p2", "", "", new List<string>(), "", false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        
        await _repo.SaveWebsiteLoginAsync(l1, _vaultKey);
        await _repo.SaveWebsiteLoginAsync(l2, _vaultKey);
        
        var logins = await _repo.ListWebsiteLoginsAsync(websiteId, _vaultKey);
        Assert.AreEqual(2, logins.Count);
        Assert.IsTrue(logins.Any(l => l.Username == "u1"));
        Assert.IsTrue(logins.Any(l => l.Username == "u2"));
    }

    [TestMethod]
    public async Task SoftDeleteWebsiteSetsDeletedAt()
    {
        var website = new Website(Guid.NewGuid().ToString("N"), "Del Site", "https://delsite.com", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        var id = await _repo.SaveWebsiteAsync(website, _vaultKey);
        
        await _repo.SoftDeleteAsync(id, _vaultKey);
        
        var retrieved = await _repo.GetWebsiteAsync(id, _vaultKey);
        Assert.IsNotNull(retrieved);
        Assert.IsNotNull(retrieved.DeletedAt);
    }

    [TestMethod]
    public async Task RestoreWebsiteClearsDeletedAt()
    {
        var website = new Website(Guid.NewGuid().ToString("N"), "Del Site", "https://delsite.com", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var id = await _repo.SaveWebsiteAsync(website, _vaultKey);
        
        await _repo.SoftDeleteAsync(id, _vaultKey);
        await _repo.RestoreFromTrashAsync(id, _vaultKey);
        
        var retrieved = await _repo.GetWebsiteAsync(id, _vaultKey);
        Assert.IsNotNull(retrieved);
        Assert.IsNull(retrieved.DeletedAt);
    }

    [TestMethod]
    public async Task ListWebsitesExcludesTrashed()
    {
        var w1 = new Website(Guid.NewGuid().ToString("N"), "W1", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        var w2 = new Website(Guid.NewGuid().ToString("N"), "W2", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w1, _vaultKey);
        await _repo.SaveWebsiteAsync(w2, _vaultKey);
        
        await _repo.SoftDeleteAsync(w2.Id, _vaultKey);
        
        var sites = await _repo.ListWebsitesAsync(_vaultKey, includeTrashed: false);
        Assert.AreEqual(1, sites.Count);
        Assert.AreEqual("W1", sites[0].Name);
    }

    [TestMethod]
    public async Task ListWebsitesIncludeTrashedWhenRequested()
    {
        var w1 = new Website(Guid.NewGuid().ToString("N"), "W1", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        var w2 = new Website(Guid.NewGuid().ToString("N"), "W2", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w1, _vaultKey);
        await _repo.SaveWebsiteAsync(w2, _vaultKey);
        
        await _repo.SoftDeleteAsync(w2.Id, _vaultKey);
        
        var sites = await _repo.ListWebsitesAsync(_vaultKey, includeTrashed: true);
        Assert.AreEqual(2, sites.Count);
    }

    [TestMethod]
    public async Task FavoriteWebsite()
    {
        var w1 = new Website(Guid.NewGuid().ToString("N"), "W1", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w1, _vaultKey);
        
        await _repo.SetFavoriteAsync(w1.Id, true, _vaultKey);
        
        var retrieved = await _repo.GetWebsiteAsync(w1.Id, _vaultKey);
        Assert.IsTrue(retrieved!.IsFavorite);
        
        var favs = await _repo.ListFavoritesAsync();
        Assert.AreEqual(1, favs.Count);
        Assert.AreEqual(w1.Id, favs[0].Id);
    }

    [TestMethod]
    public async Task SaveAndRetrieveApplication()
    {
        var app = new AppRecord(Guid.NewGuid().ToString("N"), "App1", "Vendor", "", "", "", "", "", "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        var id = await _repo.SaveAppRecordAsync(app, _vaultKey);
        
        var retrieved = await _repo.GetAppRecordAsync(id, _vaultKey);
        Assert.IsNotNull(retrieved);
        Assert.AreEqual("App1", retrieved.Name);
    }

    [TestMethod]
    public async Task MultipleVersionsPerApplication()
    {
        var appId = Guid.NewGuid().ToString("N");
        var v1 = new AppVersion(Guid.NewGuid().ToString("N"), appId, "1.0", "", "", "", DateTimeOffset.UtcNow);
        var v2 = new AppVersion(Guid.NewGuid().ToString("N"), appId, "2.0", "", "", "", DateTimeOffset.UtcNow);
        
        await _repo.SaveAppVersionAsync(v1, _vaultKey);
        await _repo.SaveAppVersionAsync(v2, _vaultKey);
        
        var versions = await _repo.ListAppVersionsAsync(appId, _vaultKey);
        Assert.AreEqual(2, versions.Count);
    }

    [TestMethod]
    public async Task MultipleAccountsPerApplication()
    {
        var appId = Guid.NewGuid().ToString("N");
        var a1 = new AppAccount(Guid.NewGuid().ToString("N"), appId, "A1", "", "", "", "", "", "", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var a2 = new AppAccount(Guid.NewGuid().ToString("N"), appId, "A2", "", "", "", "", "", "", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        
        await _repo.SaveAppAccountAsync(a1, _vaultKey);
        await _repo.SaveAppAccountAsync(a2, _vaultKey);
        
        var accounts = await _repo.ListAppAccountsAsync(appId, _vaultKey);
        Assert.AreEqual(2, accounts.Count);
    }

    [TestMethod]
    public async Task MultipleLicenseEntriesPerApplication()
    {
        var appId = Guid.NewGuid().ToString("N");
        var l1 = new LicenseEntry(Guid.NewGuid().ToString("N"), appId, "s1", "a1", "Pro", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, null, null, null, "", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var l2 = new LicenseEntry(Guid.NewGuid().ToString("N"), appId, "s2", "a2", "Basic", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, null, null, null, "", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        
        await _repo.SaveLicenseEntryAsync(l1, _vaultKey);
        await _repo.SaveLicenseEntryAsync(l2, _vaultKey);
        
        var licenses = await _repo.ListLicenseEntriesAsync(appId, _vaultKey);
        Assert.AreEqual(2, licenses.Count);
    }

    [TestMethod]
    public async Task SaveAndRetrieveLicenseEntry()
    {
        var l = new LicenseEntry(Guid.NewGuid().ToString("N"), "app", "s1", "a1", "Pro", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, null, null, null, "", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var id = await _repo.SaveLicenseEntryAsync(l, _vaultKey);
        
        var retrieved = await _repo.GetLicenseEntryAsync(id, _vaultKey);
        Assert.IsNotNull(retrieved);
        Assert.AreEqual("s1", retrieved.Serial);
    }

    [TestMethod]
    public async Task LicenseEntrySerialAndActivationCodeEncrypted()
    {
        var l = new LicenseEntry(Guid.NewGuid().ToString("N"), "app", "SECRET_SERIAL", "SECRET_CODE", "Pro", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, null, null, null, "", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var id = await _repo.SaveLicenseEntryAsync(l, _vaultKey);
        
        // Assert that the raw database does NOT contain "SECRET_SERIAL" in plaintext
        var meta = await _db.GetItemMetaAsync(id);
        Assert.IsNotNull(meta);
        
        var fileContent = await File.ReadAllTextAsync(_tempDb);
        Assert.IsFalse(fileContent.Contains("SECRET_SERIAL"));
        Assert.IsFalse(fileContent.Contains("SECRET_CODE"));
    }

    [TestMethod]
    public async Task SaveAndRetrieveSecureNote()
    {
        var note = new SecureNote(Guid.NewGuid().ToString("N"), "My Note", "Token", "SUPER_SECRET", "Dev", "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        var id = await _repo.SaveSecureNoteAsync(note, _vaultKey);
        
        var retrieved = await _repo.GetSecureNoteAsync(id, _vaultKey);
        Assert.IsNotNull(retrieved);
        Assert.AreEqual("SUPER_SECRET", retrieved.SecretValue);
    }

    [TestMethod]
    public async Task SecureNoteSecretValueEncrypted()
    {
        var note = new SecureNote(Guid.NewGuid().ToString("N"), "My Note", "Token", "SUPER_SECRET_NOTE", "Dev", "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveSecureNoteAsync(note, _vaultKey);
        
        var fileContent = await File.ReadAllTextAsync(_tempDb);
        Assert.IsFalse(fileContent.Contains("SUPER_SECRET_NOTE"));
    }

    [TestMethod]
    public async Task SoftDeleteSecureNote()
    {
        var note = new SecureNote(Guid.NewGuid().ToString("N"), "My Note", "Token", "s", "Dev", "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        var id = await _repo.SaveSecureNoteAsync(note, _vaultKey);
        
        await _repo.SoftDeleteAsync(id, _vaultKey);
        var retrieved = await _repo.GetSecureNoteAsync(id, _vaultKey);
        Assert.IsNotNull(retrieved!.DeletedAt);
    }

    [TestMethod]
    public async Task SearchByNameFindsWebsite()
    {
        var w = new Website(Guid.NewGuid().ToString("N"), "Github", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w, _vaultKey);
        
        var results = await _repo.SearchByNameAsync("git");
        Assert.AreEqual(1, results.Count);
        Assert.AreEqual("Github", results[0].DisplayName, true);
    }

    [TestMethod]
    public async Task SearchByNameDoesNotReturnTrashed()
    {
        var w = new Website(Guid.NewGuid().ToString("N"), "Github", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w, _vaultKey);
        await _repo.SoftDeleteAsync(w.Id, _vaultKey);
        
        var results = await _repo.SearchByNameAsync("git");
        Assert.AreEqual(0, results.Count);
    }

    [TestMethod]
    public async Task ListFavorites()
    {
        var w = new Website(Guid.NewGuid().ToString("N"), "W", "url", new List<string>(), "", new List<string>(), true, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w, _vaultKey);
        
        var app = new AppRecord(Guid.NewGuid().ToString("N"), "App", "V", "", "", "", "", "", "", new List<string>(), true, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveAppRecordAsync(app, _vaultKey);
        
        var favs = await _repo.ListFavoritesAsync();
        Assert.AreEqual(2, favs.Count);
    }

    [TestMethod]
    public async Task ListTrashed()
    {
        var w = new Website(Guid.NewGuid().ToString("N"), "W", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w, _vaultKey);
        await _repo.SoftDeleteAsync(w.Id, _vaultKey);
        
        var trashed = await _repo.ListTrashedAsync();
        Assert.AreEqual(1, trashed.Count);
        Assert.AreEqual(w.Id, trashed[0].Id);
    }

    [TestMethod]
    public async Task HardDeleteRemovesCompletely()
    {
        var w = new Website(Guid.NewGuid().ToString("N"), "W", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w, _vaultKey);
        
        await _repo.HardDeleteAsync(w.Id);
        
        var retrieved = await _repo.GetWebsiteAsync(w.Id, _vaultKey);
        Assert.IsNull(retrieved);
        
        var meta = await _db.GetItemMetaAsync(w.Id);
        Assert.IsNull(meta);
    }

    [TestMethod]
    public async Task GetDashboardSummaryReturnsCorrectCounts()
    {
        var w = new Website(Guid.NewGuid().ToString("N"), "W", "url", new List<string>(), "", new List<string>(), true, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w, _vaultKey);
        
        var w2 = new Website(Guid.NewGuid().ToString("N"), "W2", "url", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w2, _vaultKey);
        await _repo.SoftDeleteAsync(w2.Id, _vaultKey);
        
        var app = new AppRecord(Guid.NewGuid().ToString("N"), "App", "V", "", "", "", "", "", "", new List<string>(), true, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveAppRecordAsync(app, _vaultKey);
        
        var summary = await _repo.GetDashboardSummaryAsync();
        
        Assert.AreEqual(1, summary.Websites); // 1 active, 1 trashed
        Assert.AreEqual(1, summary.Applications);
        Assert.AreEqual(2, summary.Favorites);
        Assert.AreEqual(1, summary.TrashCount);
    }

    [TestMethod]
    public async Task SoftDeleteBatchAsyncMovesItemsToTrash()
    {
        var w1 = new Website(Guid.NewGuid().ToString("N"), "Site 1", "https://site1.com", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        var w2 = new Website(Guid.NewGuid().ToString("N"), "Site 2", "https://site2.com", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w1, _vaultKey);
        await _repo.SaveWebsiteAsync(w2, _vaultKey);

        await _repo.SoftDeleteBatchAsync(new[] { w1.Id, w2.Id });

        var trashed = await _repo.ListTrashedAsync();
        Assert.AreEqual(2, trashed.Count);
        Assert.IsTrue(trashed.Any(t => t.Id == w1.Id));
        Assert.IsTrue(trashed.Any(t => t.Id == w2.Id));

        var activeWebsites = await _repo.ListWebsitesAsync(_vaultKey, false);
        Assert.AreEqual(0, activeWebsites.Count);
    }

    [TestMethod]
    public async Task EmptyTrashAsyncClearsAllTrashedItems()
    {
        var w1 = new Website(Guid.NewGuid().ToString("N"), "Trash Site", "https://trash.com", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w1, _vaultKey);
        await _repo.SoftDeleteBatchAsync(new[] { w1.Id });

        var trashedBefore = await _repo.ListTrashedAsync();
        Assert.AreEqual(1, trashedBefore.Count);

        await _repo.EmptyTrashAsync();

        var trashedAfter = await _repo.ListTrashedAsync();
        Assert.AreEqual(0, trashedAfter.Count);

        var retrieved = await _repo.GetWebsiteAsync(w1.Id, _vaultKey);
        Assert.IsNull(retrieved);
    }

    [TestMethod]
    public async Task SearchByNameAsyncFindsMatchesCaseInsensitively()
    {
        var w = new Website(Guid.NewGuid().ToString("N"), "Aiseesoft Screen Recorder", "https://aiseesoft.com", new List<string>(), "", new List<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
        await _repo.SaveWebsiteAsync(w, _vaultKey);

        var results = await _repo.SearchByNameAsync("aiseesoft");
        Assert.AreEqual(1, results.Count);
        Assert.AreEqual("Aiseesoft Screen Recorder", results[0].DisplayName);

        var resultsUpper = await _repo.SearchByNameAsync("AISEESOFT");
        Assert.AreEqual(1, resultsUpper.Count);
    }
}
