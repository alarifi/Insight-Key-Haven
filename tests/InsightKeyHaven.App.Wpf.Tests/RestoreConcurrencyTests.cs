using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;
using InsightKeyHaven.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InsightKeyHaven.App.Wpf.Tests;

[TestClass]
public sealed class RestoreConcurrencyTests
{
    private string _root = null!;
    private readonly List<VaultCoordinator> _coordinators = [];
    private static readonly byte[] Password = "temporary master password"u8.ToArray();
    private static readonly byte[] BackupPassword = "temporary backup password"u8.ToArray();

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "ikh-restore-concurrency-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var coordinator in _coordinators) coordinator.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    private async Task<(AppPaths Paths, VaultCoordinator Coordinator, VaultService Service)> CreateVaultAsync(string name, byte[]? password = null)
    {
        var paths = new AppPaths(Path.Combine(_root, name));
        paths.EnsureDirectories();
        var session = new VaultSession();
        var cipher = new AesGcmCipher();
        var bootstrap = new VaultBootstrapService(new Argon2idKeyDeriver(), cipher, new JsonVaultMetadataStore(paths.MetadataPath), session);
        await bootstrap.CreateVaultAsync(password ?? Password, Argon2Parameters.TestProfile);
        var database = new VaultDatabaseInitializer(paths.DatabasePath);
        await database.InitializeAsync();
        var coordinator = new VaultCoordinator(paths, bootstrap, database, session);
        _coordinators.Add(coordinator);
        var service = new VaultService(coordinator, new VaultRepository(database, new EncryptedItemRepository(paths.DatabasePath, cipher)), paths);
        return (paths, coordinator, service);
    }

    private static SecureNote Note(string id) => new(id, id, "Password", "synthetic secret", "", "", [], false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);
    private static VaultBackupService BackupService() => new(new Argon2idKeyDeriver(), new AesGcmCipher());

    private static Task RestoreViaBoundaryAsync(VaultService service, string backup, byte[] password, Action onLocked)
        => service.RestoreBackupAsync(BackupService(), backup, password, onLocked);

    [TestMethod]
    public async Task RestoreDrainsActualBlockedSaveAndRejectsNewOperationsBeforeReplacingFiles()
    {
        var source = await CreateVaultAsync("source");
        await source.Service.SaveSecureNoteAsync(Note("source-note"));
        var backup = Path.Combine(_root, "source.ikhvault");
        await BackupService().CreateBackupAsync(source.Paths.DatabasePath, backup, BackupPassword);
        var target = await CreateVaultAsync("target");
        var originalMetadata = await File.ReadAllBytesAsync(target.Paths.MetadataPath);
        using var blocker = new SqliteConnection($"Data Source={target.Paths.DatabasePath};Pooling=False");
        await blocker.OpenAsync();
        using var transaction = blocker.BeginTransaction();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var save = Task.Run(async () => { started.SetResult(); await target.Service.SaveSecureNoteAsync(Note("in-flight")); });
        Task? restore = null;
        var callbackCalled = false;
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            // SQLite holds the write until the independent transaction is released.
            await Task.Delay(150);
            Assert.IsFalse(save.IsCompleted, "The real repository save must still be blocked on SQLite.");
            restore = RestoreViaBoundaryAsync(target.Service, backup, BackupPassword, () =>
            {
                Assert.IsFalse(target.Coordinator.IsUnlocked);
                CollectionAssert.AreEqual(originalMetadata, File.ReadAllBytes(target.Paths.MetadataPath), "UI lock happens before metadata replacement.");
                callbackCalled = true;
            });
            await Task.Delay(100);
            Assert.IsFalse(restore.IsCompleted, "Restore must await the in-flight save, without replacing files or failing early.");
            Assert.IsFalse(callbackCalled);
            await Assert.ThrowsAsync<InvalidOperationException>(() => target.Service.SaveSecureNoteAsync(Note("late-save")));
            await Assert.ThrowsAsync<InvalidOperationException>(() => target.Service.HardDeleteAsync("in-flight"));
        }
        finally
        {
            transaction.Rollback();
            blocker.Close();
            await save.WaitAsync(TimeSpan.FromSeconds(10));
        }
        await restore!.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsTrue(callbackCalled);
        Assert.IsFalse(target.Coordinator.IsUnlocked);
        Assert.IsTrue(await target.Coordinator.TryUnlockAsync(Password));
        Assert.IsNotNull(await target.Service.GetSecureNoteAsync("source-note"));
        Assert.IsNull(await target.Service.GetSecureNoteAsync("in-flight"));
        Assert.IsNull(await target.Service.GetSecureNoteAsync("late-save"));
    }

    [TestMethod]
    public async Task WrongBackupPasswordLocksSessionButPreservesFiles()
    {
        var vault = await CreateVaultAsync("target");
        await vault.Service.SaveSecureNoteAsync(Note("original"));
        var backup = Path.Combine(_root, "backup.ikhvault");
        await BackupService().CreateBackupAsync(vault.Paths.DatabasePath, backup, BackupPassword);
        var originalDb = await File.ReadAllBytesAsync(vault.Paths.DatabasePath);
        var originalMetadata = await File.ReadAllBytesAsync(vault.Paths.MetadataPath);
        var callbackCalled = false;
        await Assert.ThrowsAsync<CryptographicException>(() => RestoreViaBoundaryAsync(vault.Service, backup, "wrong backup password"u8.ToArray(), () => callbackCalled = true));
        Assert.IsTrue(callbackCalled);
        Assert.IsFalse(vault.Coordinator.IsUnlocked);
        CollectionAssert.AreEqual(originalDb, await File.ReadAllBytesAsync(vault.Paths.DatabasePath));
        CollectionAssert.AreEqual(originalMetadata, await File.ReadAllBytesAsync(vault.Paths.MetadataPath));
        Assert.IsTrue(await vault.Coordinator.TryUnlockAsync(Password));
        Assert.IsNotNull(await vault.Service.GetSecureNoteAsync("original"));
    }
    [TestMethod]
    public async Task UnlockQueuedDuringRestoreWaitsAndLoadsRestoredMetadata()
    {
        var sourcePassword = "different source master password"u8.ToArray();
        var source = await CreateVaultAsync("source", sourcePassword);
        await source.Service.SaveSecureNoteAsync(Note("source-note"));
        var backup = Path.Combine(_root, "source.ikhvault");
        await BackupService().CreateBackupAsync(source.Paths.DatabasePath, backup, BackupPassword);
        var target = await CreateVaultAsync("target");
        Task<bool>? queuedUnlock = null;
        await RestoreViaBoundaryAsync(target.Service, backup, BackupPassword, () =>
        {
            queuedUnlock = target.Coordinator.TryUnlockAsync(sourcePassword);
            Assert.IsFalse(queuedUnlock.IsCompleted, "Authentication must wait while restoration holds maintenance exclusion.");
        });
        Assert.IsNotNull(queuedUnlock);
        Assert.IsTrue(await queuedUnlock.WaitAsync(TimeSpan.FromSeconds(10)), "Queued unlock must read the restored wrapped key rather than old metadata.");
        Assert.IsNotNull(await target.Service.GetSecureNoteAsync("source-note"));
    }

    [TestMethod]
    public async Task BackupCenterLocksBeforeReplacementClearsPasswordsAndOnlyInvalidatesSelectedAuth()
    {
        var source = await CreateVaultAsync("source");
        await source.Service.SaveSecureNoteAsync(Note("source-note"));
        var backup = Path.Combine(_root, "source.ikhvault");
        await BackupService().CreateBackupAsync(source.Paths.DatabasePath, backup, BackupPassword);
        var target = await CreateVaultAsync("target");
        var originalMetadata = await File.ReadAllBytesAsync(target.Paths.MetadataPath);
        var auth = Path.Combine(target.Paths.RootDirectory, "auth");
        Assert.IsTrue(FastUnlockStorage.TrySaveCredential("temporary credential", auth));
        var callbackCalled = false;
        var vm = new InsightKeyHaven.App.Wpf.ViewModels.BackupCenterViewModel(BackupService(), target.Paths, () =>
        {
            callbackCalled = true;
            Assert.IsFalse(target.Coordinator.IsUnlocked);
            CollectionAssert.AreEqual(originalMetadata, File.ReadAllBytes(target.Paths.MetadataPath));
        }, target.Service)
        {
            RestoreSourcePath = backup,
            RestorePassword = System.Text.Encoding.UTF8.GetString(BackupPassword),
            BackupPassword = "temporary secret",
            BackupPasswordConfirm = "temporary secret",
            FastUnlockPassword = "temporary secret"
        };
        // Await the actual command body; avoid an async-void command hiding assertion failures.
        var method = typeof(InsightKeyHaven.App.Wpf.ViewModels.BackupCenterViewModel).GetMethod("RestoreBackupAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        await ((Task)method.Invoke(vm, null)!).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsTrue(callbackCalled);
        Assert.IsFalse(target.Coordinator.IsUnlocked);
        Assert.AreEqual(string.Empty, vm.RestorePassword);
        Assert.AreEqual(string.Empty, vm.BackupPassword);
        Assert.AreEqual(string.Empty, vm.BackupPasswordConfirm);
        Assert.AreEqual(string.Empty, vm.FastUnlockPassword);
        Assert.IsFalse(FastUnlockStorage.IsFastUnlockConfigured(auth));
        Assert.IsTrue(await target.Coordinator.TryUnlockAsync(Password));
        Assert.IsNotNull(await target.Service.GetSecureNoteAsync("source-note"));
    }}

