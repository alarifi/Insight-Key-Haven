using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.Vault;
using InsightKeyHaven.Storage;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class VaultCoordinator : IDisposable
{
    private readonly AppPaths _paths;
    private readonly VaultBootstrapService _bootstrap;
    private readonly VaultDatabaseInitializer _database;
    private readonly VaultSession _session;
    private readonly SemaphoreSlim _maintenanceGate = new(1, 1);

    public VaultCoordinator(AppPaths paths, VaultBootstrapService bootstrap, VaultDatabaseInitializer database, VaultSession session)
    {
        _paths = paths;
        _bootstrap = bootstrap;
        _database = database;
        _session = session;
    }

    public bool VaultExists => _bootstrap.VaultExists;
    public bool IsUnlocked => _session.IsUnlocked;
    public string VaultLocation => _paths.VaultDirectory;

    public void InitializeFileSystem() => _paths.EnsureDirectories();

    public async Task CreateVaultAsync(byte[] masterPassword, CancellationToken cancellationToken = default)
    {
        using var maintenance = await AcquireMaintenanceAsync(cancellationToken);
        InitializeFileSystem();
        await _bootstrap.CreateVaultAsync(masterPassword, Argon2Parameters.Default, cancellationToken);
        await _database.InitializeAsync(cancellationToken);
    }

    public async Task<bool> TryUnlockAsync(byte[] masterPassword, CancellationToken cancellationToken = default)
    {
        using var maintenance = await AcquireMaintenanceAsync(cancellationToken);
        InitializeFileSystem();
        var unlocked = await _bootstrap.TryUnlockAsync(masterPassword, cancellationToken);
        if (unlocked)
        {
            await _database.InitializeAsync(cancellationToken);
        }

        return unlocked;
    }

    public void Lock() => _session.Lock();
    public byte[] CopyVaultKey() => _session.CopyKey();
    public async Task<bool> ChangeMasterPasswordAsync(byte[] currentPassword, byte[] newPassword, CancellationToken cancellationToken = default)
    {
        using var maintenance = await AcquireMaintenanceAsync(cancellationToken);
        return await _bootstrap.ChangeMasterPasswordAsync(currentPassword, newPassword, cancellationToken);
    }

    public async Task<IDisposable> AcquireMaintenanceAsync(CancellationToken cancellationToken = default)
    {
        await _maintenanceGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new MaintenanceLease(_maintenanceGate);
    }

    private sealed class MaintenanceLease(SemaphoreSlim gate) : IDisposable
    {
        private SemaphoreSlim? _gate = gate;
        public void Dispose() => Interlocked.Exchange(ref _gate, null)?.Release();
    }

    public void Dispose()
    {
        _session.Dispose();
        _maintenanceGate.Dispose();
    }
}
