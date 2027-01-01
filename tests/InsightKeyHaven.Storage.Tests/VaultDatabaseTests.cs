using System.Text;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Storage;

namespace InsightKeyHaven.Storage.Tests;

[TestClass]
public sealed class VaultDatabaseTests
{
    private string _tempDirectory = null!;
    private string _databasePath = null!;

    [TestInitialize]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "ikh-storage-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        _databasePath = Path.Combine(_tempDirectory, "vault.db");
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_tempDirectory)) Directory.Delete(_tempDirectory, recursive: true);
    }

    [TestMethod]
    public async Task InitializeAsyncCreatesRequiredSchema()
    {
        var initializer = new VaultDatabaseInitializer(_databasePath);
        await initializer.InitializeAsync();

        var tables = await initializer.GetTableNamesAsync();

        CollectionAssert.Contains(tables.ToArray(), "Items");
        CollectionAssert.Contains(tables.ToArray(), "SchemaInfo");
    }

    [TestMethod]
    public async Task RepositoryPersistsAndDecryptsPayloadWithoutPlaintextAtRest()
    {
        var initializer = new VaultDatabaseInitializer(_databasePath);
        await initializer.InitializeAsync();
        var key = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
        var repository = new EncryptedItemRepository(_databasePath, new AesGcmCipher());
        const string plaintext = "THIS-IS-A-PLAINTEXT-SECRET-MARKER-IKH";

        var id = await repository.UpsertAsync("SecureNote", null, Encoding.UTF8.GetBytes(plaintext), key);
        var restored = await repository.GetPayloadAsync(id, key);

        Assert.AreEqual(plaintext, Encoding.UTF8.GetString(restored!));
        var rawDb = await File.ReadAllBytesAsync(_databasePath);
        var rawText = Encoding.UTF8.GetString(rawDb);
        Assert.IsFalse(rawText.Contains(plaintext, StringComparison.Ordinal));
    }
}
