using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public sealed class VaultBootstrapServiceTests
{
    private string _tempDirectory = null!;

    [TestInitialize]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "ikh-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_tempDirectory)) Directory.Delete(_tempDirectory, recursive: true);
    }

    [TestMethod]
    public async Task CreateThenUnlockWithCorrectPasswordStartsSession()
    {
        using var session = new VaultSession();
        var store = new JsonVaultMetadataStore(Path.Combine(_tempDirectory, "vault.meta.json"));
        var service = CreateService(store, session);
        var password = "my strong master password"u8.ToArray();

        await service.CreateVaultAsync(password, Argon2Parameters.TestProfile);
        session.Lock();
        var result = await service.TryUnlockAsync(password);

        Assert.IsTrue(result);
        Assert.IsTrue(session.IsUnlocked);
        Assert.IsTrue(File.Exists(store.MetadataPath));
    }

    [TestMethod]
    public async Task UnlockWithWrongPasswordReturnsFalseAndKeepsSessionLocked()
    {
        using var session = new VaultSession();
        var store = new JsonVaultMetadataStore(Path.Combine(_tempDirectory, "vault.meta.json"));
        var service = CreateService(store, session);

        await service.CreateVaultAsync("correct password"u8.ToArray(), Argon2Parameters.TestProfile);
        session.Lock();
        var result = await service.TryUnlockAsync("wrong password"u8.ToArray());

        Assert.IsFalse(result);
        Assert.IsFalse(session.IsUnlocked);
    }

    [TestMethod]
    public async Task UnlockWithTamperedWrappedKeyReturnsFalse()
    {
        using var session = new VaultSession();
        var path = Path.Combine(_tempDirectory, "vault.meta.json");
        var store = new JsonVaultMetadataStore(path);
        var service = CreateService(store, session);
        var password = "correct password"u8.ToArray();

        await service.CreateVaultAsync(password, Argon2Parameters.TestProfile);
        session.Lock();
        var metadata = await store.LoadAsync();
        metadata.WrappedVaultKey.Ciphertext[0] ^= 0x01;
        await store.SaveAtomicAsync(metadata);

        var result = await service.TryUnlockAsync(password);

        Assert.IsFalse(result);
        Assert.IsFalse(session.IsUnlocked);
    }

    [TestMethod]
    public async Task CreateVaultDoesNotPersistMasterPassword()
    {
        using var session = new VaultSession();
        var path = Path.Combine(_tempDirectory, "vault.meta.json");
        var store = new JsonVaultMetadataStore(path);
        var service = CreateService(store, session);
        const string password = "never-write-this-master-password";

        await service.CreateVaultAsync(System.Text.Encoding.UTF8.GetBytes(password), Argon2Parameters.TestProfile);
        var persisted = await File.ReadAllTextAsync(path);

        Assert.IsFalse(persisted.Contains(password, StringComparison.Ordinal));
    }

    private static VaultBootstrapService CreateService(JsonVaultMetadataStore store, VaultSession session) =>
        new(new Argon2idKeyDeriver(), new AesGcmCipher(), store, session);
}
