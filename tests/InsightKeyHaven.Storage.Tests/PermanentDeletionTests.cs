using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace InsightKeyHaven.Storage.Tests;

[TestClass]
public sealed class PermanentDeletionTests
{
    private static readonly string[] RetainedLoginIds = ["retained_login"];
    private string _directory = null!;
    private VaultDatabaseInitializer _db = null!;
    private EncryptedItemRepository _encrypted = null!;
    private VaultRepository _repository = null!;
    private readonly byte[] _key = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);

    [TestInitialize]
    public async Task Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "ikh_delete_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _db = new VaultDatabaseInitializer(Path.Combine(_directory, "vault.db"));
        await _db.InitializeAsync();
        _encrypted = new EncryptedItemRepository(_db.DatabasePath, new AesGcmCipher());
        _repository = new VaultRepository(_db, _encrypted);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_directory, recursive: true);

    private async Task AddWebsiteAsync(string id)
    {
        var now = DateTimeOffset.UtcNow;
        await _repository.SaveWebsiteAsync(new Website(id, id, "https://example.test", [], "", [], false, now, now, null), _key);
        await _repository.SaveWebsiteLoginAsync(new WebsiteLogin(id + "_login", id, "Login", "user", "", "synthetic", "", "", [], "", false, now, now), _key);
    }

    [TestMethod]
    public async Task HardDeleteRemovesWebsiteLoginsButPreservesUnrelatedWebsite()
    {
        await AddWebsiteAsync("removed");
        await AddWebsiteAsync("retained");
        await _repository.HardDeleteAsync("removed");
        var logins = await _repository.ListAllWebsiteLoginsAsync(_key);
        CollectionAssert.AreEqual(RetainedLoginIds, logins.Select(l => l.Id).ToArray());
        Assert.IsNull(await _db.GetItemMetaAsync("removed_login"));
    }

    [TestMethod]
    public async Task BatchDeleteRemovesActualDescendantsIncludingUnindexedDocumentPayload()
    {
        var now = DateTimeOffset.UtcNow;
        await _repository.SaveDocumentAsync(new VaultDocument("document", "Doc", "doc.txt", ".txt", 3, "", "", [], false, now, now, null), [1, 2, 3], _key);
        await _encrypted.UpsertAsync("app_version", "application", "{}"u8.ToArray(), _key, "version");
        await _encrypted.UpsertAsync("application", null, "{}"u8.ToArray(), _key, "application");
        await _encrypted.UpsertAsync("app_secret", "version", "{}"u8.ToArray(), _key, "nested_secret");
        await _encrypted.UpsertAsync("secure_note", null, "{}"u8.ToArray(), _key, "application_unrelated");
        await _repository.HardDeleteBatchAsync(["document", "application", "missing"]);
        foreach (var id in new[] { "document", "document_payload", "application", "version", "nested_secret" })
            Assert.IsNull(await _encrypted.GetPayloadAsync(id, _key), id);
        Assert.IsNotNull(await _encrypted.GetPayloadAsync("application_unrelated", _key));
    }

    [TestMethod]
    public async Task EmptyTrashRemovesChildrenAndPreservesActiveRecords()
    {
        await AddWebsiteAsync("removed");
        await AddWebsiteAsync("retained");
        await _repository.SoftDeleteAsync("removed", _key);
        await _repository.EmptyTrashAsync();
        var logins = await _repository.ListAllWebsiteLoginsAsync(_key);
        CollectionAssert.AreEqual(RetainedLoginIds, logins.Select(l => l.Id).ToArray());
    }

    [TestMethod]
    public async Task FailedDeletionRollsBackPayloadAndMetadataTogether()
    {
        await AddWebsiteAsync("removed");
        await using (var connection = new SqliteConnection($"Data Source={_db.DatabasePath};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TRIGGER prevent_delete BEFORE DELETE ON Items BEGIN SELECT RAISE(ABORT, 'synthetic failure'); END;";
            await command.ExecuteNonQueryAsync();
        }
        await Assert.ThrowsAsync<SqliteException>(() => _repository.HardDeleteAsync("removed"));
        Assert.IsNotNull(await _repository.GetWebsiteAsync("removed", _key));
        Assert.IsNotNull(await _db.GetItemMetaAsync("removed"));
        Assert.IsNotNull(await _db.GetItemMetaAsync("removed_login"));
    }
}
