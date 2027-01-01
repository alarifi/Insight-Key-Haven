using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.Storage.Tests;

[TestClass]
public class VaultRepositoryDocumentTests
{
    private static readonly string[] SampleTags = new[] { "#شهادات", "#سيرفر" };

    private string _tempDb = default!;
    private VaultDatabaseInitializer _db = default!;
    private EncryptedItemRepository _encRepo = default!;
    private VaultRepository _repo = default!;
    private byte[] _vaultKey = default!;
    private AesGcmCipher _cipher = default!;

    [TestInitialize]
    public async Task Setup()
    {
        _tempDb = Path.Combine(Path.GetTempPath(), $"test_vault_docs_{Guid.NewGuid():N}.db");
        _db = new VaultDatabaseInitializer(_tempDb);
        await _db.InitializeAsync();

        _cipher = new AesGcmCipher();
        _encRepo = new EncryptedItemRepository(_tempDb, _cipher);
        _repo = new VaultRepository(_db, _encRepo);

        _vaultKey = new byte[32];
        Random.Shared.NextBytes(_vaultKey);
    }

    [TestCleanup]
    public void Cleanup()
    {
        try { if (File.Exists(_tempDb)) File.Delete(_tempDb); } catch { }
        try { if (File.Exists(_tempDb + "-wal")) File.Delete(_tempDb + "-wal"); } catch { }
        try { if (File.Exists(_tempDb + "-shm")) File.Delete(_tempDb + "-shm"); } catch { }
    }

    [TestMethod]
    public async Task SaveAndRetrieveDocumentPreservesMetadataAndPayload()
    {
        var rawContent = Encoding.UTF8.GetBytes("BEGIN CERTIFICATE-----\nSECRET_KEY_DATA\n-----END CERTIFICATE");
        var now = DateTimeOffset.UtcNow;
        var doc = new VaultDocument(
            Guid.NewGuid().ToString("N"),
            "شهادة السيرفر الرسمية",
            "server.crt",
            ".crt",
            rawContent.Length,
            "شهادة أمنية",
            "ملاحظات سرية",
            SampleTags,
            true,
            now,
            now,
            null);

        var savedId = await _repo.SaveDocumentAsync(doc, rawContent, _vaultKey);
        Assert.AreEqual(doc.Id, savedId);

        var retrievedMeta = await _repo.GetDocumentAsync(doc.Id, _vaultKey);
        Assert.IsNotNull(retrievedMeta);
        Assert.AreEqual("شهادة السيرفر الرسمية", retrievedMeta.Title);
        Assert.AreEqual("server.crt", retrievedMeta.FileName);
        Assert.AreEqual(".crt", retrievedMeta.FileExtension);
        Assert.AreEqual(rawContent.Length, retrievedMeta.FileSizeBytes);
        Assert.IsTrue(retrievedMeta.IsFavorite);

        var retrievedContent = await _repo.GetDocumentContentAsync(doc.Id, _vaultKey);
        Assert.IsNotNull(retrievedContent);
        CollectionAssert.AreEqual(rawContent, retrievedContent);
    }

    [TestMethod]
    public async Task ListDocumentsHandlesTrashedAndFavorites()
    {
        var now = DateTimeOffset.UtcNow;
        var content = Encoding.UTF8.GetBytes("test");

        var doc1 = new VaultDocument(Guid.NewGuid().ToString("N"), "وثيقة 1", "file1.pdf", ".pdf", content.Length, "وثائق", "", Array.Empty<string>(), true, now, now, null);
        var doc2 = new VaultDocument(Guid.NewGuid().ToString("N"), "وثيقة 2", "file2.pdf", ".pdf", content.Length, "وثائق", "", Array.Empty<string>(), false, now, now, null);

        await _repo.SaveDocumentAsync(doc1, content, _vaultKey);
        await _repo.SaveDocumentAsync(doc2, content, _vaultKey);

        var list = await _repo.ListDocumentsAsync(_vaultKey, includeTrashed: false);
        Assert.AreEqual(2, list.Count);

        // Soft delete doc1
        await _repo.SoftDeleteAsync(doc1.Id, _vaultKey);

        var activeList = await _repo.ListDocumentsAsync(_vaultKey, includeTrashed: false);
        Assert.AreEqual(1, activeList.Count);
        Assert.AreEqual(doc2.Id, activeList[0].Id);

        var allList = await _repo.ListDocumentsAsync(_vaultKey, includeTrashed: true);
        Assert.AreEqual(2, allList.Count);

        // Restore doc1
        await _repo.RestoreFromTrashAsync(doc1.Id, _vaultKey);
        var restoredList = await _repo.ListDocumentsAsync(_vaultKey, includeTrashed: false);
        Assert.AreEqual(2, restoredList.Count);
    }
}
