using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using InsightKeyHaven.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.Security.Tests;

[TestClass]
public class VaultBackupTests
{
    private Argon2idKeyDeriver _keyDeriver = default!;
    private AesGcmCipher _cipher = default!;
    private VaultBackupService _backupService = default!;
    private string _tempDir = default!;

    [TestInitialize]
    public async Task Setup()
    {
        _keyDeriver = new Argon2idKeyDeriver();
        _cipher = new AesGcmCipher();
        _backupService = new VaultBackupService(_keyDeriver, _cipher);
        _tempDir = Path.Combine(Path.GetTempPath(), "ikh_backup_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        using var session = new InsightKeyHaven.Security.Vault.VaultSession();
        var bootstrap = new InsightKeyHaven.Security.Vault.VaultBootstrapService(_keyDeriver, _cipher, new InsightKeyHaven.Security.Vault.JsonVaultMetadataStore(Path.Combine(_tempDir, "vault.meta.json")), session);
        await bootstrap.CreateVaultAsync("portable master password"u8.ToArray(), Argon2Parameters.TestProfile);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, recursive: true); } catch { }
        }
    }

    private static byte[] CreateFakeSqliteDatabase()
    {
        // Valid SQLite format 3 header
        byte[] bytes = new byte[512];
        var header = System.Text.Encoding.ASCII.GetBytes("SQLite format 3\0");
        Array.Copy(header, bytes, header.Length);
        Random.Shared.NextBytes(bytes.AsSpan(16));
        return bytes;
    }

    [TestMethod]
    public async Task BackupAndRestoreCycleSucceeds()
    {
        string originalDb = Path.Combine(_tempDir, "vault.db");
        string backupFile = Path.Combine(_tempDir, "vault.ikhvault");
        string restoredDb = Path.Combine(_tempDir, "restored.db");

        byte[] fakeData = CreateFakeSqliteDatabase();
        await File.WriteAllBytesAsync(originalDb, fakeData);

        byte[] password = System.Text.Encoding.UTF8.GetBytes("SuperBackupPass123!");

        await _backupService.CreateBackupAsync(originalDb, backupFile, password);
        Assert.IsTrue(File.Exists(backupFile));

        var meta = await _backupService.ReadBackupMetadataAsync(backupFile, password);
        Assert.IsNotNull(meta);
        Assert.AreEqual(2, meta.SchemaVersion);
        Assert.AreEqual(fakeData.Length, meta.DatabaseSizeBytes);

        await _backupService.RestoreBackupAsync(backupFile, restoredDb, password);
        Assert.IsTrue(File.Exists(restoredDb));

        byte[] restoredBytes = await File.ReadAllBytesAsync(restoredDb);
        CollectionAssert.AreEqual(fakeData, restoredBytes);
    }

    [TestMethod]
    public async Task WrongBackupPasswordThrowsCryptographicException()
    {
        string originalDb = Path.Combine(_tempDir, "vault.db");
        string backupFile = Path.Combine(_tempDir, "vault.ikhvault");

        byte[] fakeData = CreateFakeSqliteDatabase();
        await File.WriteAllBytesAsync(originalDb, fakeData);

        byte[] password = System.Text.Encoding.UTF8.GetBytes("CorrectPassword123!");
        byte[] wrongPassword = System.Text.Encoding.UTF8.GetBytes("WrongPassword999!");

        await _backupService.CreateBackupAsync(originalDb, backupFile, password);

        await Assert.ThrowsAsync<CryptographicException>(async () =>
        {
            await _backupService.ReadBackupMetadataAsync(backupFile, wrongPassword);
        });
    }

    [TestMethod]
    public async Task CorruptedCiphertextThrowsCryptographicException()
    {
        string originalDb = Path.Combine(_tempDir, "vault.db");
        string backupFile = Path.Combine(_tempDir, "vault.ikhvault");

        byte[] fakeData = CreateFakeSqliteDatabase();
        await File.WriteAllBytesAsync(originalDb, fakeData);

        byte[] password = System.Text.Encoding.UTF8.GetBytes("SecretBackupPassword!");
        await _backupService.CreateBackupAsync(originalDb, backupFile, password);

        byte[] backupBytes = await File.ReadAllBytesAsync(backupFile);
        // Flip bits in ciphertext
        backupBytes[^5] ^= 0xFF;
        await File.WriteAllBytesAsync(backupFile, backupBytes);

        await Assert.ThrowsAsync<CryptographicException>(async () =>
        {
            await _backupService.ReadBackupMetadataAsync(backupFile, password);
        });
    }

    [TestMethod]
    public async Task TamperedAuthenticationTagThrowsCryptographicException()
    {
        string originalDb = Path.Combine(_tempDir, "vault.db");
        string backupFile = Path.Combine(_tempDir, "vault.ikhvault");

        byte[] fakeData = CreateFakeSqliteDatabase();
        await File.WriteAllBytesAsync(originalDb, fakeData);

        byte[] password = System.Text.Encoding.UTF8.GetBytes("SecretBackupPassword!");
        await _backupService.CreateBackupAsync(originalDb, backupFile, password);

        byte[] backupBytes = await File.ReadAllBytesAsync(backupFile);
        // Tag is located before ciphertext length
        int tagOffset = 8 + 4 + 16 + 12 + 12; // Magic(8)+Version(4)+Salt(16)+Argon(12)+Nonce(12) = 52
        backupBytes[tagOffset] ^= 0x55;
        await File.WriteAllBytesAsync(backupFile, backupBytes);

        await Assert.ThrowsAsync<CryptographicException>(async () =>
        {
            await _backupService.ReadBackupMetadataAsync(backupFile, password);
        });
    }

    [TestMethod]
    public async Task UniqueSaltsAndNoncesForEachBackup()
    {
        string originalDb = Path.Combine(_tempDir, "vault.db");
        string backup1 = Path.Combine(_tempDir, "backup1.ikhvault");
        string backup2 = Path.Combine(_tempDir, "backup2.ikhvault");

        byte[] fakeData = CreateFakeSqliteDatabase();
        await File.WriteAllBytesAsync(originalDb, fakeData);

        byte[] password = System.Text.Encoding.UTF8.GetBytes("SamePassword123!");
        await _backupService.CreateBackupAsync(originalDb, backup1, password);
        await _backupService.CreateBackupAsync(originalDb, backup2, password);

        byte[] b1 = await File.ReadAllBytesAsync(backup1);
        byte[] b2 = await File.ReadAllBytesAsync(backup2);

        // Extract salt (offset 12, length 16)
        var salt1 = b1.AsSpan(12, 16);
        var salt2 = b2.AsSpan(12, 16);
        Assert.IsFalse(salt1.SequenceEqual(salt2));

        // Extract nonce (offset 40, length 12)
        var nonce1 = b1.AsSpan(40, 12);
        var nonce2 = b2.AsSpan(40, 12);
        Assert.IsFalse(nonce1.SequenceEqual(nonce2));
    }

    [TestMethod]
    public async Task RestoreAtomicSafetyLeavesOriginalIntactOnFailure()
    {
        string targetDb = Path.Combine(_tempDir, "original_vault.db");
        string backupFile = Path.Combine(_tempDir, "corrupt.ikhvault");

        byte[] originalContent = CreateFakeSqliteDatabase();
        await File.WriteAllBytesAsync(targetDb, originalContent);

        // Write an invalid backup file
        await File.WriteAllBytesAsync(backupFile, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });

        byte[] password = System.Text.Encoding.UTF8.GetBytes("Pass123!");

        try
        {
            await _backupService.RestoreBackupAsync(backupFile, targetDb, password);
            Assert.Fail("Restore should have thrown.");
        }
        catch (InvalidDataException)
        {
            // Expected
        }

        // Original database must remain completely intact
        Assert.IsTrue(File.Exists(targetDb));
        byte[] remainingBytes = await File.ReadAllBytesAsync(targetDb);
        CollectionAssert.AreEqual(originalContent, remainingBytes);
    }
    [TestMethod]
    public async Task PortableRestoreReplacesMetadataAndAttachments()
    {
        var source = Path.Combine(_tempDir, "vault.db");
        await File.WriteAllBytesAsync(source, CreateFakeSqliteDatabase());
        Directory.CreateDirectory(Path.Combine(_tempDir, "attachments", "nested"));
        await File.WriteAllBytesAsync(Path.Combine(_tempDir, "attachments", "nested", "encrypted.bin"), [4, 3, 2, 1]);
        var backup = Path.Combine(_tempDir, "portable.ikhvault");
        var password = "backup-password"u8.ToArray();
        await _backupService.CreateBackupAsync(source, backup, password);
        var targetDir = Path.Combine(_tempDir, "destination");
        Directory.CreateDirectory(Path.Combine(targetDir, "attachments"));
        await File.WriteAllTextAsync(Path.Combine(targetDir, "attachments", "stale.bin"), "stale");
        await _backupService.RestoreBackupAsync(backup, Path.Combine(targetDir, "vault.db"), password);
        CollectionAssert.AreEqual(await File.ReadAllBytesAsync(Path.Combine(_tempDir, "vault.meta.json")), await File.ReadAllBytesAsync(Path.Combine(targetDir, "vault.meta.json")));
        CollectionAssert.AreEqual(new byte[] { 4, 3, 2, 1 }, await File.ReadAllBytesAsync(Path.Combine(targetDir, "attachments", "nested", "encrypted.bin")));
        Assert.IsFalse(File.Exists(Path.Combine(targetDir, "attachments", "stale.bin")));
    }

    [TestMethod]
    public async Task MissingWrappedKeyMetadataCannotCreatePortableBackup()
    {
        var source = Path.Combine(_tempDir, "vault.db");
        await File.WriteAllBytesAsync(source, CreateFakeSqliteDatabase());
        File.Delete(Path.Combine(_tempDir, "vault.meta.json"));
        await Assert.ThrowsAsync<FileNotFoundException>(() => _backupService.CreateBackupAsync(source, Path.Combine(_tempDir, "backup.ikhvault"), "backup-password"u8.ToArray()));
    }

    [TestMethod]
    public async Task LegacyDatabaseOnlyBackupIsRejectedWithoutReplacingTarget()
    {
        var source = Path.Combine(_tempDir, "vault.db");
        var original = CreateFakeSqliteDatabase();
        await File.WriteAllBytesAsync(source, original);
        var backup = Path.Combine(_tempDir, "legacy.ikhvault");
        var password = "backup-password"u8.ToArray();
        await _backupService.CreateBackupAsync(source, backup, password);
        var bytes = await File.ReadAllBytesAsync(backup);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8, 4), 1);
        await File.WriteAllBytesAsync(backup, bytes);
        await Assert.ThrowsAsync<NotSupportedException>(() => _backupService.RestoreBackupAsync(backup, source, password));
        CollectionAssert.AreEqual(original, await File.ReadAllBytesAsync(source));
    }}

