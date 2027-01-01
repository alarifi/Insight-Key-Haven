using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using InsightKeyHaven.Core;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Storage;
using InsightKeyHaven.Security.Cryptography;

namespace InsightKeyHaven.App.Wpf.Services;

public class VaultService
{
    private readonly VaultCoordinator _coordinator;
    private readonly VaultRepository _repository;
    private readonly AppPaths _paths;
    private readonly object _operationGate = new();
    private int _activeOperations;
    private bool _restorePending;
    private TaskCompletionSource? _operationsDrained;

    public VaultService(VaultCoordinator coordinator, VaultRepository repository, AppPaths paths)
    {
        _coordinator = coordinator;
        _repository = repository;
        _paths = paths;
    }

    public string ConfigurationDirectory => _paths.ConfigurationDirectory;
    public AppPaths Paths => _paths;

    private void EnsureUnlocked()
    {
        if (!_coordinator.IsUnlocked)
            throw new InvalidOperationException("Vault is locked.");
    }

    private byte[] EnterOperation()
    {
        lock (_operationGate)
        {
            if (_restorePending) throw new InvalidOperationException("Vault restoration is in progress.");
            EnsureUnlocked();
            var key = _coordinator.CopyVaultKey();
            _activeOperations++;
            return key;
        }
    }

    private void ExitOperation(byte[] key)
    {
        CryptographicOperations.ZeroMemory(key);
        lock (_operationGate)
        {
            _activeOperations--;
            if (_activeOperations == 0) _operationsDrained?.TrySetResult();
        }
    }

    private async Task<TResult> RunWithKeyAsync<TResult>(Func<byte[], Task<TResult>> action)
    {
        var key = EnterOperation();
        try
        {
            return await action(key).ConfigureAwait(false);
        }
        finally
        {
            ExitOperation(key);
        }
    }

    private async Task RunWithKeyAsync(Func<byte[], Task> action)
    {
        var key = EnterOperation();
        try
        {
            await action(key).ConfigureAwait(false);
        }
        finally
        {
            ExitOperation(key);
        }
    }

    /// <summary>Reject new repository calls, drain admitted calls, and end the old session before replacing files.
    /// The callback runs on the caller's context so the UI can clear its unlocked views.
    /// Authentication remains excluded until both file replacement and admission reset have completed.</summary>
    public async Task RestoreBackupAsync(VaultBackupService backupService, string backupPath, byte[] backupPassword,
        Action onLocked, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(backupService);
        ArgumentNullException.ThrowIfNull(onLocked);
        Task drained;
        lock (_operationGate)
        {
            if (_restorePending) throw new InvalidOperationException("Vault restoration is already in progress.");
            _restorePending = true;
            _operationsDrained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (_activeOperations == 0) _operationsDrained.SetResult();
            drained = _operationsDrained.Task;
        }
        IDisposable? maintenance = null;
        try
        {
            await drained.WaitAsync(cancellationToken);
            maintenance = await _coordinator.AcquireMaintenanceAsync(cancellationToken);
            _coordinator.Lock();
            onLocked();
            await backupService.RestoreBackupAsync(backupPath, _paths.DatabasePath, backupPassword, cancellationToken);
        }
        finally
        {
            if (maintenance is not null) _coordinator.Lock();
            lock (_operationGate)
            {
                _restorePending = false;
                _operationsDrained = null;
            }
            maintenance?.Dispose();
        }
    }

    public Task<string> SaveWebsiteAsync(Website website, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveWebsiteAsync(website, key, ct));

    public Task<Website?> GetWebsiteAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.GetWebsiteAsync(id, key, ct));

    public Task<IReadOnlyList<Website>> ListWebsitesAsync(bool includeTrashed = false, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListWebsitesAsync(key, includeTrashed, ct));

    public Task<string> SaveWebsiteLoginAsync(WebsiteLogin login, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveWebsiteLoginAsync(login, key, ct));

    public Task<IReadOnlyList<WebsiteLogin>> ListWebsiteLoginsAsync(string websiteId, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListWebsiteLoginsAsync(websiteId, key, ct));

    public Task<IReadOnlyList<WebsiteLogin>> ListAllWebsiteLoginsAsync(CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListAllWebsiteLoginsAsync(key, ct));

    public Task<string> SaveAppRecordAsync(AppRecord app, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveAppRecordAsync(app, key, ct));

    public Task<IReadOnlyList<AppRecord>> ListAppRecordsAsync(bool includeTrashed = false, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListAppRecordsAsync(key, includeTrashed, ct));

    public Task<AppRecord?> GetAppRecordAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.GetAppRecordAsync(id, key, ct));

    public Task<string> SaveAppVersionAsync(AppVersion version, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveAppVersionAsync(version, key, ct));

    public Task<IReadOnlyList<AppVersion>> ListAppVersionsAsync(string applicationId, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListAppVersionsAsync(applicationId, key, ct));

    public Task<string> SaveAppAccountAsync(AppAccount account, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveAppAccountAsync(account, key, ct));

    public Task<IReadOnlyList<AppAccount>> ListAppAccountsAsync(string applicationId, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListAppAccountsAsync(applicationId, key, ct));

    public Task<IReadOnlyList<AppAccount>> ListAllAppAccountsAsync(CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListAllAppAccountsAsync(key, ct));

    public Task DeleteAppAccountAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(_ => _repository.DeleteAppAccountAsync(id, ct));

    public Task<string> SaveLicenseEntryAsync(LicenseEntry entry, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveLicenseEntryAsync(entry, key, ct));

    public Task<IReadOnlyList<LicenseEntry>> ListLicenseEntriesAsync(string applicationId, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListLicenseEntriesAsync(applicationId, key, ct));

    public Task<IReadOnlyList<LicenseEntry>> ListAllLicensesAsync(CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListAllLicensesAsync(key, ct));

    public Task DeleteLicenseEntryAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(_ => _repository.DeleteLicenseEntryAsync(id, ct));

    public Task<string> SaveAppSecretAsync(AppSecret secret, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveAppSecretAsync(secret, key, ct));

    public Task<AppSecret?> GetAppSecretAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.GetAppSecretAsync(id, key, ct));

    public Task<IReadOnlyList<AppSecret>> ListAppSecretsAsync(string applicationId, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListAppSecretsAsync(applicationId, key, ct));

    public Task<IReadOnlyList<AppSecret>> ListAllAppSecretsAsync(CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListAllAppSecretsAsync(key, ct));

    public Task DeleteAppSecretAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(_ => _repository.DeleteAppSecretAsync(id, ct));

    public Task<string> SaveSecureNoteAsync(SecureNote note, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveSecureNoteAsync(note, key, ct));

    public Task<SecureNote?> GetSecureNoteAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.GetSecureNoteAsync(id, key, ct));

    public Task<IReadOnlyList<SecureNote>> ListSecureNotesAsync(bool includeTrashed = false, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListSecureNotesAsync(key, includeTrashed, ct));

    public Task<string> SavePaymentCardAsync(PaymentCard card, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SavePaymentCardAsync(card, key, ct));

    public Task<PaymentCard?> GetPaymentCardAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.GetPaymentCardAsync(id, key, ct));

    public Task<IReadOnlyList<PaymentCard>> ListPaymentCardsAsync(bool includeTrashed = false, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListPaymentCardsAsync(key, includeTrashed, ct));

    public Task SoftDeleteAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SoftDeleteAsync(id, key, ct));

    public Task RestoreFromTrashAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.RestoreFromTrashAsync(id, key, ct));

    public Task HardDeleteAsync(string id, CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.HardDeleteAsync(id, ct));
    }

    public Task HardDeleteBatchAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.HardDeleteBatchAsync(ids, ct));
    }

    public Task SoftDeleteBatchAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.SoftDeleteBatchAsync(ids, ct));
    }

    public Task RestoreBatchFromTrashAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.RestoreBatchFromTrashAsync(ids, ct));
    }

    public Task EmptyTrashAsync(CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.EmptyTrashAsync(ct));
    }

    public Task<IReadOnlyDictionary<string, int>> GetChildCountsByParentAsync(string itemType, CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.GetChildCountsByParentAsync(itemType, ct));
    }

    public Task SetFavoriteAsync(string id, bool isFavorite, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SetFavoriteAsync(id, isFavorite, key, ct));

    public Task<IReadOnlyList<(string Id, string ItemType, string DisplayName)>> ListFavoritesAsync(CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.ListFavoritesAsync(ct));
    }

    public Task<IReadOnlyList<(string Id, string ItemType, string DisplayName)>> ListTrashedAsync(CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.ListTrashedAsync(ct));
    }

    public Task<IReadOnlyList<(string Id, string ItemType, string DisplayName)>> SearchByNameAsync(string query, CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.SearchByNameAsync(query, ct));
    }

    public Task<DashboardSummary> GetDashboardSummaryAsync(CancellationToken ct = default)
    {
        return RunWithKeyAsync(_ => _repository.GetDashboardSummaryAsync(ct));
    }

    public Task<string> SaveDocumentAsync(VaultDocument doc, byte[] fileContent, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.SaveDocumentAsync(doc, fileContent, key, ct));

    public Task<VaultDocument?> GetDocumentAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.GetDocumentAsync(id, key, ct));

    public Task<byte[]?> GetDocumentContentAsync(string id, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.GetDocumentContentAsync(id, key, ct));

    public Task<IReadOnlyList<VaultDocument>> ListDocumentsAsync(bool includeTrashed = false, CancellationToken ct = default)
        => RunWithKeyAsync(key => _repository.ListDocumentsAsync(key, includeTrashed, ct));

    public static bool IsFastUnlockConfigured()
        => InsightKeyHaven.Security.Vault.FastUnlockStorage.IsFastUnlockConfigured();

    public static bool TrySaveFastUnlockCredential(string masterPassword)
        => InsightKeyHaven.Security.Vault.FastUnlockStorage.TrySaveCredential(masterPassword);

    public static bool TryRetrieveFastUnlockCredential(out string masterPassword)
        => InsightKeyHaven.Security.Vault.FastUnlockStorage.TryRetrieveCredential(out masterPassword);

    public static void DisableFastUnlock()
        => InsightKeyHaven.Security.Vault.FastUnlockStorage.DisableFastUnlock();
}

