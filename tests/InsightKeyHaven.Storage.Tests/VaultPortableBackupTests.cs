using System.Security.Cryptography;
using System.Text.Json;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;
using Microsoft.Data.Sqlite;

namespace InsightKeyHaven.Storage.Tests;

[TestClass]
public sealed class VaultPortableBackupTests
{
    private string _root = null!;
    private readonly AesGcmCipher _cipher = new();
    private readonly Argon2idKeyDeriver _deriver = new();
    private static readonly byte[] MasterPassword = "portable master password"u8.ToArray();
    private static readonly byte[] BackupPassword = "separate backup password"u8.ToArray();

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "ikh-portable-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_root, recursive: true);

    private VaultBootstrapService Bootstrap(string directory, VaultSession session) =>
        new(_deriver, _cipher, new JsonVaultMetadataStore(Path.Combine(directory, "vault.meta.json")), session);

    private async Task<string> CreateVaultAsync(string name, byte[] password, string secret)
    {
        var directory = Path.Combine(_root, name);
        Directory.CreateDirectory(directory);
        using var session = new VaultSession();
        await Bootstrap(directory, session).CreateVaultAsync(password, Argon2Parameters.TestProfile);
        var database = Path.Combine(directory, "vault.db");
        await new VaultDatabaseInitializer(database).InitializeAsync();
        var key = session.CopyKey();
        try
        {
            await new EncryptedItemRepository(database, _cipher).UpsertAsync("Note", null,
                System.Text.Encoding.UTF8.GetBytes(secret), key, "item-1");
            Directory.CreateDirectory(Path.Combine(directory, "attachments"));
            var encrypted = _cipher.Encrypt(key, "encrypted attachment secret"u8);
            await File.WriteAllBytesAsync(Path.Combine(directory, "attachments", "attachment.bin"), JsonSerializer.SerializeToUtf8Bytes(encrypted));
        }
        finally { CryptographicOperations.ZeroMemory(key); }
        return directory;
    }

    [TestMethod]
    public async Task PortableBackupRestoresRealEncryptedRowsAndAttachmentsIntoAnotherVault()
    {
        var source = await CreateVaultAsync("source", MasterPassword, "recover this secret");
        var target = await CreateVaultAsync("target", "different master password"u8.ToArray(), "old target secret");
        var backup = Path.Combine(_root, "portable.ikhvault");
        var service = new VaultBackupService(_deriver, _cipher);
        await service.CreateBackupAsync(Path.Combine(source, "vault.db"), backup, BackupPassword);
        // Recovery is independent of all original files and the original in-memory vault key.
        Directory.Delete(source, recursive: true);
        await service.RestoreBackupAsync(backup, Path.Combine(target, "vault.db"), BackupPassword);
        using var restoredSession = new VaultSession();
        Assert.IsTrue(await Bootstrap(target, restoredSession).TryUnlockAsync(MasterPassword));
        var restoredKey = restoredSession.CopyKey();
        try
        {
            var payload = await new EncryptedItemRepository(Path.Combine(target, "vault.db"), _cipher).GetPayloadAsync("item-1", restoredKey);
            CollectionAssert.AreEqual("recover this secret"u8.ToArray(), payload);
            var envelope = JsonSerializer.Deserialize<AesGcmEnvelope>(await File.ReadAllBytesAsync(Path.Combine(target, "attachments", "attachment.bin")))!;
            CollectionAssert.AreEqual("encrypted attachment secret"u8.ToArray(), _cipher.Decrypt(restoredKey, envelope));
        }
        finally { CryptographicOperations.ZeroMemory(restoredKey); }
        Assert.IsFalse(await Bootstrap(target, restoredSession).TryUnlockAsync("different master password"u8.ToArray()));
    }

    [TestMethod]
    public async Task WrongPasswordAndTamperingLeaveEntireDestinationUnchanged()
    {
        var source = await CreateVaultAsync("source", MasterPassword, "source");
        var target = await CreateVaultAsync("target", MasterPassword, "target");
        var before = Snapshot(target);
        var backup = Path.Combine(_root, "portable.ikhvault");
        var service = new VaultBackupService(_deriver, _cipher);
        await service.CreateBackupAsync(Path.Combine(source, "vault.db"), backup, BackupPassword);
        await Assert.ThrowsAsync<CryptographicException>(() => service.RestoreBackupAsync(backup, Path.Combine(target, "vault.db"), "wrong password"u8.ToArray()));
        AssertSnapshot(before, target);
        var bytes = await File.ReadAllBytesAsync(backup);
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(backup, bytes);
        await Assert.ThrowsAsync<CryptographicException>(() => service.RestoreBackupAsync(backup, Path.Combine(target, "vault.db"), BackupPassword));
        AssertSnapshot(before, target);
    }

    [TestMethod]
    public async Task LockedDestinationMetadataRollsBackAlreadyMovedDatabase()
    {
        var source = await CreateVaultAsync("source", MasterPassword, "source");
        var target = await CreateVaultAsync("target", MasterPassword, "target");
        var before = Snapshot(target);
        var backup = Path.Combine(_root, "portable.ikhvault");
        var service = new VaultBackupService(_deriver, _cipher);
        await service.CreateBackupAsync(Path.Combine(source, "vault.db"), backup, BackupPassword);
        using (var lockedMetadata = new FileStream(Path.Combine(target, "vault.meta.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            await Assert.ThrowsAsync<IOException>(() => service.RestoreBackupAsync(backup, Path.Combine(target, "vault.db"), BackupPassword));
        AssertSnapshot(before, target);
    }

    [TestMethod]
    public async Task ActiveWalDatabaseIsRefusedInsteadOfCreatingIncompleteBackup()
    {
        var source = await CreateVaultAsync("source", MasterPassword, "source");
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(source, "vault.db")};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_autocheckpoint=0; UPDATE Items SET UpdatedUtc='pending checkpoint';";
        await command.ExecuteNonQueryAsync();
        var backup = Path.Combine(_root, "active.ikhvault");
        await Assert.ThrowsAsync<IOException>(() => new VaultBackupService(_deriver, _cipher).CreateBackupAsync(Path.Combine(source, "vault.db"), backup, BackupPassword));
        Assert.IsFalse(File.Exists(backup));
    }

    private static Dictionary<string, byte[]> Snapshot(string directory) => Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
        .ToDictionary(path => Path.GetRelativePath(directory, path), File.ReadAllBytes);

    private static void AssertSnapshot(Dictionary<string, byte[]> expected, string directory)
    {
        var actual = Snapshot(directory);
        CollectionAssert.AreEquivalent(expected.Keys.ToArray(), actual.Keys.ToArray());
        foreach (var (name, bytes) in expected) CollectionAssert.AreEqual(bytes, actual[name], name);
    }
}
