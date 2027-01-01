using System.Text.Json;
using InsightKeyHaven.Core;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.Storage;
using Microsoft.Data.Sqlite;

namespace InsightKeyHaven.Storage;

public class VaultRepository
{
    private readonly VaultDatabaseInitializer _db;
    private readonly EncryptedItemRepository _repo;

    public const string TypeWebsite = "website";
    public const string TypeWebsiteLogin = "website_login";
    public const string TypeAppRecord = "application";
    public const string TypeAppVersion = "app_version";
    public const string TypeAppAccount = "app_account";
    public const string TypeLicenseEntry = "license_entry";
    public const string TypeAppSecret = "app_secret";
    public const string TypeSecureNote = "secure_note";
    public const string TypePaymentCard = "payment_card";
    public const string TypeDocument = "document";
    public const string TypeDocumentPayload = "document_payload";
    public const string TypeVaultTag = "vault_tag";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public VaultRepository(VaultDatabaseInitializer db, EncryptedItemRepository repo)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _repo = repo ?? throw new ArgumentNullException(nameof(repo));
    }

    private static byte[] Serialize<T>(T obj) => JsonSerializer.SerializeToUtf8Bytes(obj, _jsonOptions);
    private static T? Deserialize<T>(byte[] data) => JsonSerializer.Deserialize<T>(data, _jsonOptions);

    // -- Websites --
    public async Task<string> SaveWebsiteAsync(Website website, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(website);
        var id = await _repo.UpsertAsync(TypeWebsite, null, bytes, key, website.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeWebsite, website.Name, website.IsFavorite, website.DeletedAt.HasValue, website.UpdatedAt, null, ct);
        return id;
    }

    public async Task<Website?> GetWebsiteAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return null;
        return Deserialize<Website>(payload);
    }

    public async Task<IReadOnlyList<Website>> ListWebsitesAsync(byte[] key, bool includeTrashed = false, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypeWebsite, key, ct);
        HashSet<string>? trashedIds = null;
        if (!includeTrashed)
        {
            var trashed = await _db.GetTrashedAsync(ct);
            trashedIds = trashed.Select(t => t.Id).ToHashSet();
        }

        var result = new List<Website>(items.Count);
        foreach (var item in items)
        {
            if (trashedIds != null && trashedIds.Contains(item.Id)) continue;
            var w = Deserialize<Website>(item.Payload);
            if (w != null && (includeTrashed || !w.DeletedAt.HasValue))
            {
                result.Add(w);
            }
        }
        return result;
    }

    // -- WebsiteLogins --
    public async Task<string> SaveWebsiteLoginAsync(WebsiteLogin login, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(login);
        var id = await _repo.UpsertAsync(TypeWebsiteLogin, login.WebsiteId, bytes, key, login.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeWebsiteLogin, login.Label, login.IsFavorite, false, login.UpdatedAt, login.WebsiteId, ct);
        return id;
    }

    public async Task<WebsiteLogin?> GetWebsiteLoginAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return null;
        return Deserialize<WebsiteLogin>(payload);
    }

    public async Task<IReadOnlyList<WebsiteLogin>> ListWebsiteLoginsAsync(string websiteId, byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByParentAsync(websiteId, TypeWebsiteLogin, key, ct);
        return items.Select(i => Deserialize<WebsiteLogin>(i.Payload)).Where(x => x != null).Cast<WebsiteLogin>().ToList();
    }

    public async Task<IReadOnlyList<WebsiteLogin>> ListAllWebsiteLoginsAsync(byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypeWebsiteLogin, key, ct);
        return items.Select(i => Deserialize<WebsiteLogin>(i.Payload)).Where(x => x != null).Cast<WebsiteLogin>().ToList();
    }

    // -- AppRecords --
    public async Task<string> SaveAppRecordAsync(AppRecord app, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(app);
        var id = await _repo.UpsertAsync(TypeAppRecord, null, bytes, key, app.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeAppRecord, app.Name, app.IsFavorite, app.DeletedAt.HasValue, app.UpdatedAt, null, ct);
        return id;
    }

    public async Task<AppRecord?> GetAppRecordAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return null;
        return Deserialize<AppRecord>(payload);
    }

    public async Task<IReadOnlyList<AppRecord>> ListAppRecordsAsync(byte[] key, bool includeTrashed = false, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypeAppRecord, key, ct);
        HashSet<string>? trashedIds = null;
        if (!includeTrashed)
        {
            var trashed = await _db.GetTrashedAsync(ct);
            trashedIds = trashed.Select(t => t.Id).ToHashSet();
        }

        var result = new List<AppRecord>(items.Count);
        foreach (var item in items)
        {
            if (trashedIds != null && trashedIds.Contains(item.Id)) continue;
            var a = Deserialize<AppRecord>(item.Payload);
            if (a != null && (includeTrashed || !a.DeletedAt.HasValue))
            {
                result.Add(a);
            }
        }
        return result;
    }

    // -- AppVersions --
    public async Task<string> SaveAppVersionAsync(AppVersion version, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(version);
        var id = await _repo.UpsertAsync(TypeAppVersion, version.ApplicationId, bytes, key, version.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeAppVersion, version.Version, false, false, version.CreatedAt, version.ApplicationId, ct);
        return id;
    }

    public async Task<IReadOnlyList<AppVersion>> ListAppVersionsAsync(string applicationId, byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByParentAsync(applicationId, TypeAppVersion, key, ct);
        return items.Select(i => Deserialize<AppVersion>(i.Payload)).Where(x => x != null).Cast<AppVersion>().ToList();
    }

    // -- AppAccounts --
    public async Task<string> SaveAppAccountAsync(AppAccount account, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(account);
        var id = await _repo.UpsertAsync(TypeAppAccount, account.ApplicationId, bytes, key, account.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeAppAccount, account.Label, false, false, account.UpdatedAt, account.ApplicationId, ct);
        return id;
    }

    public async Task<IReadOnlyList<AppAccount>> ListAppAccountsAsync(string applicationId, byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByParentAsync(applicationId, TypeAppAccount, key, ct);
        return items.Select(i => Deserialize<AppAccount>(i.Payload)).Where(x => x != null).Cast<AppAccount>().ToList();
    }

    public async Task<IReadOnlyList<AppAccount>> ListAllAppAccountsAsync(byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypeAppAccount, key, ct);
        return items.Select(i => Deserialize<AppAccount>(i.Payload)).Where(x => x != null).Cast<AppAccount>().ToList();
    }

    public async Task DeleteAppAccountAsync(string id, CancellationToken ct = default)
    {
        await HardDeleteAsync(id, ct);
    }

    // -- LicenseEntries --
    public async Task<string> SaveLicenseEntryAsync(LicenseEntry entry, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(entry);
        var id = await _repo.UpsertAsync(TypeLicenseEntry, entry.ApplicationId, bytes, key, entry.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeLicenseEntry, entry.LicenseType, false, false, entry.UpdatedAt, entry.ApplicationId, ct);
        return id;
    }

    public async Task<LicenseEntry?> GetLicenseEntryAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return null;
        return Deserialize<LicenseEntry>(payload);
    }

    public async Task<IReadOnlyList<LicenseEntry>> ListLicenseEntriesAsync(string applicationId, byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByParentAsync(applicationId, TypeLicenseEntry, key, ct);
        return items.Select(i => Deserialize<LicenseEntry>(i.Payload)).Where(x => x != null).Cast<LicenseEntry>().ToList();
    }

    public async Task<IReadOnlyList<LicenseEntry>> ListAllLicensesAsync(byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypeLicenseEntry, key, ct);
        return items.Select(i => Deserialize<LicenseEntry>(i.Payload)).Where(x => x != null).Cast<LicenseEntry>().ToList();
    }

    public async Task DeleteLicenseEntryAsync(string id, CancellationToken ct = default)
    {
        await HardDeleteAsync(id, ct);
    }

    // -- AppSecrets --
    public async Task<string> SaveAppSecretAsync(AppSecret secret, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(secret);
        var id = await _repo.UpsertAsync(TypeAppSecret, secret.ApplicationId, bytes, key, secret.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeAppSecret, secret.Label, false, false, secret.UpdatedAt, secret.ApplicationId, ct);
        return id;
    }

    public async Task<AppSecret?> GetAppSecretAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return null;
        return Deserialize<AppSecret>(payload);
    }

    public async Task<IReadOnlyList<AppSecret>> ListAppSecretsAsync(string applicationId, byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByParentAsync(applicationId, TypeAppSecret, key, ct);
        return items.Select(i => Deserialize<AppSecret>(i.Payload)).Where(x => x != null).Cast<AppSecret>().ToList();
    }

    public async Task<IReadOnlyList<AppSecret>> ListAllAppSecretsAsync(byte[] key, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypeAppSecret, key, ct);
        return items.Select(i => Deserialize<AppSecret>(i.Payload)).Where(x => x != null).Cast<AppSecret>().ToList();
    }

    public async Task DeleteAppSecretAsync(string id, CancellationToken ct = default)
    {
        await HardDeleteAsync(id, ct);
    }

    // -- SecureNotes --
    public async Task<string> SaveSecureNoteAsync(SecureNote note, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(note);
        var id = await _repo.UpsertAsync(TypeSecureNote, null, bytes, key, note.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeSecureNote, note.Title, note.IsFavorite, note.DeletedAt.HasValue, note.UpdatedAt, null, ct);
        return id;
    }

    public async Task<SecureNote?> GetSecureNoteAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return null;
        return Deserialize<SecureNote>(payload);
    }

    public async Task<IReadOnlyList<SecureNote>> ListSecureNotesAsync(byte[] key, bool includeTrashed = false, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypeSecureNote, key, ct);
        HashSet<string>? trashedIds = null;
        if (!includeTrashed)
        {
            var trashed = await _db.GetTrashedAsync(ct);
            trashedIds = trashed.Select(t => t.Id).ToHashSet();
        }

        var result = new List<SecureNote>(items.Count);
        foreach (var item in items)
        {
            if (trashedIds != null && trashedIds.Contains(item.Id)) continue;
            var n = Deserialize<SecureNote>(item.Payload);
            if (n != null && (includeTrashed || !n.DeletedAt.HasValue))
            {
                result.Add(n);
            }
        }
        return result;
    }

    // -- PaymentCards --
    public async Task<string> SavePaymentCardAsync(PaymentCard card, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(card);
        var id = await _repo.UpsertAsync(TypePaymentCard, null, bytes, key, card.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypePaymentCard, card.Label, card.IsFavorite, card.DeletedAt.HasValue, card.UpdatedAt, null, ct);
        return id;
    }

    public async Task<PaymentCard?> GetPaymentCardAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return null;
        return Deserialize<PaymentCard>(payload);
    }

    public async Task<IReadOnlyList<PaymentCard>> ListPaymentCardsAsync(byte[] key, bool includeTrashed = false, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypePaymentCard, key, ct);
        HashSet<string>? trashedIds = null;
        if (!includeTrashed)
        {
            var trashed = await _db.GetTrashedAsync(ct);
            trashedIds = trashed.Select(t => t.Id).ToHashSet();
        }

        var result = new List<PaymentCard>(items.Count);
        foreach (var item in items)
        {
            if (trashedIds != null && trashedIds.Contains(item.Id)) continue;
            var c = Deserialize<PaymentCard>(item.Payload);
            if (c != null && (includeTrashed || !c.DeletedAt.HasValue))
            {
                result.Add(c);
            }
        }
        return result;
    }

    // -- Documents --
    public async Task<string> SaveDocumentAsync(VaultDocument doc, byte[]? fileContent, byte[] key, CancellationToken ct = default)
    {
        var bytes = Serialize(doc);
        var id = await _repo.UpsertAsync(TypeDocument, null, bytes, key, doc.Id, ct);
        await _db.UpdateItemMetaAsync(id, TypeDocument, doc.Title, doc.IsFavorite, doc.DeletedAt.HasValue, doc.UpdatedAt, null, ct);
        if (fileContent != null && fileContent.Length > 0)
        {
            await _repo.UpsertAsync(TypeDocumentPayload, id, fileContent, key, $"{id}_payload", ct);
        }
        return id;
    }

    public async Task<VaultDocument?> GetDocumentAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return null;
        return Deserialize<VaultDocument>(payload);
    }

    public async Task<byte[]?> GetDocumentContentAsync(string id, byte[] key, CancellationToken ct = default)
    {
        return await _repo.GetPayloadAsync($"{id}_payload", key, ct);
    }

    public async Task<IReadOnlyList<VaultDocument>> ListDocumentsAsync(byte[] key, bool includeTrashed = false, CancellationToken ct = default)
    {
        var items = await _repo.ListByTypeAsync(TypeDocument, key, ct);
        HashSet<string>? trashedIds = null;
        if (!includeTrashed)
        {
            var trashed = await _db.GetTrashedAsync(ct);
            trashedIds = trashed.Select(t => t.Id).ToHashSet();
        }

        var result = new List<VaultDocument>(items.Count);
        foreach (var item in items)
        {
            if (trashedIds != null && trashedIds.Contains(item.Id)) continue;
            var doc = Deserialize<VaultDocument>(item.Payload);
            if (doc != null && (includeTrashed || !doc.DeletedAt.HasValue))
            {
                result.Add(doc);
            }
        }
        return result;
    }

    // -- Global Operations --

    public async Task SoftDeleteAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var meta = await _db.GetItemMetaAsync(id, ct);
        if (meta == null) return;
        
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return;

        byte[] newPayload = payload;
        if (meta.Value.ItemType == TypeWebsite)
        {
            var item = Deserialize<Website>(payload);
            if (item != null) newPayload = Serialize(item with { DeletedAt = DateTimeOffset.UtcNow });
        }
        else if (meta.Value.ItemType == TypeAppRecord)
        {
            var item = Deserialize<AppRecord>(payload);
            if (item != null) newPayload = Serialize(item with { DeletedAt = DateTimeOffset.UtcNow });
        }
        else if (meta.Value.ItemType == TypeSecureNote)
        {
            var item = Deserialize<SecureNote>(payload);
            if (item != null) newPayload = Serialize(item with { DeletedAt = DateTimeOffset.UtcNow });
        }
        else if (meta.Value.ItemType == TypeDocument)
        {
            var item = Deserialize<VaultDocument>(payload);
            if (item != null) newPayload = Serialize(item with { DeletedAt = DateTimeOffset.UtcNow });
        }
        
        await _repo.UpsertAsync(meta.Value.ItemType, meta.Value.ParentId, newPayload, key, id, ct);
        await _db.SetTrashedInMetaAsync(id, true, ct);
    }

    public async Task RestoreFromTrashAsync(string id, byte[] key, CancellationToken ct = default)
    {
        var meta = await _db.GetItemMetaAsync(id, ct);
        if (meta == null) return;
        
        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return;

        byte[] newPayload = payload;
        if (meta.Value.ItemType == TypeWebsite)
        {
            var item = Deserialize<Website>(payload);
            if (item != null) newPayload = Serialize(item with { DeletedAt = null });
        }
        else if (meta.Value.ItemType == TypeAppRecord)
        {
            var item = Deserialize<AppRecord>(payload);
            if (item != null) newPayload = Serialize(item with { DeletedAt = null });
        }
        else if (meta.Value.ItemType == TypeSecureNote)
        {
            var item = Deserialize<SecureNote>(payload);
            if (item != null) newPayload = Serialize(item with { DeletedAt = null });
        }
        else if (meta.Value.ItemType == TypeDocument)
        {
            var item = Deserialize<VaultDocument>(payload);
            if (item != null) newPayload = Serialize(item with { DeletedAt = null });
        }
        
        await _repo.UpsertAsync(meta.Value.ItemType, meta.Value.ParentId, newPayload, key, id, ct);
        await _db.SetTrashedInMetaAsync(id, false, ct);
    }

    public Task HardDeleteAsync(string id, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return HardDeleteBatchAsync([id], ct);
    }

    public async Task HardDeleteBatchAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var idList = ids.Distinct(StringComparer.Ordinal).ToList();
        if (idList.Count == 0) return;
        foreach (var id in idList) ArgumentException.ThrowIfNullOrWhiteSpace(id);

        // Resolve the actual encrypted row graph, including payload rows without ItemMeta.
        // Keep graph selection and both tables' deletions in one write transaction.
        await using var connection = new SqliteConnection($"Data Source={_db.DatabasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var transaction = connection.BeginTransaction();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "CREATE TEMP TABLE DeletionIds (Id TEXT PRIMARY KEY);";
        await command.ExecuteNonQueryAsync(ct);
        command.CommandText = """
            WITH RECURSIVE Descendants(Id) AS (
                SELECT Id FROM Items WHERE Id=$root
                UNION
                SELECT child.Id FROM Items child JOIN Descendants parent ON child.ParentId=parent.Id
            )
            INSERT OR IGNORE INTO DeletionIds SELECT Id FROM Descendants;
            """;
        var rootParameter = command.Parameters.Add("$root", SqliteType.Text);
        foreach (var id in idList)
        {
            rootParameter.Value = id;
            await command.ExecuteNonQueryAsync(ct);
        }
        command.Parameters.Clear();
        command.CommandText = """
            DELETE FROM ItemMeta WHERE Id IN (SELECT Id FROM DeletionIds);
            DELETE FROM Items WHERE Id IN (SELECT Id FROM DeletionIds);
            """;
        await command.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task SoftDeleteBatchAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return;
        await _db.SetTrashedBatchInMetaAsync(idList, true, ct);
    }

    public async Task RestoreBatchFromTrashAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return;
        await _db.SetTrashedBatchInMetaAsync(idList, false, ct);
    }

    public async Task EmptyTrashAsync(CancellationToken ct = default)
    {
        var trashed = await _db.GetTrashedAsync(ct);
        var idList = trashed.Select(t => t.Id).ToList();
        if (idList.Count > 0)
        {
            await HardDeleteBatchAsync(idList, ct);
        }
    }

    public Task<IReadOnlyDictionary<string, int>> GetChildCountsByParentAsync(string itemType, CancellationToken ct = default)
        => _db.GetChildCountsByParentAsync(itemType, ct);

    public async Task SetFavoriteAsync(string id, bool isFavorite, byte[] key, CancellationToken ct = default)
    {
        var meta = await _db.GetItemMetaAsync(id, ct);
        if (meta == null) return;

        var payload = await _repo.GetPayloadAsync(id, key, ct);
        if (payload == null) return;

        byte[] newPayload = payload;
        if (meta.Value.ItemType == TypeWebsite)
        {
            var item = Deserialize<Website>(payload);
            if (item != null) newPayload = Serialize(item with { IsFavorite = isFavorite });
        }
        else if (meta.Value.ItemType == TypeWebsiteLogin)
        {
            var item = Deserialize<WebsiteLogin>(payload);
            if (item != null) newPayload = Serialize(item with { IsFavorite = isFavorite });
        }
        else if (meta.Value.ItemType == TypeAppRecord)
        {
            var item = Deserialize<AppRecord>(payload);
            if (item != null) newPayload = Serialize(item with { IsFavorite = isFavorite });
        }
        else if (meta.Value.ItemType == TypeSecureNote)
        {
            var item = Deserialize<SecureNote>(payload);
            if (item != null) newPayload = Serialize(item with { IsFavorite = isFavorite });
        }
        else if (meta.Value.ItemType == TypeDocument)
        {
            var item = Deserialize<VaultDocument>(payload);
            if (item != null) newPayload = Serialize(item with { IsFavorite = isFavorite });
        }

        await _repo.UpsertAsync(meta.Value.ItemType, meta.Value.ParentId, newPayload, key, id, ct);
        await _db.SetFavoriteInMetaAsync(id, isFavorite, ct);
    }

    public async Task<IReadOnlyList<(string Id, string ItemType, string DisplayName)>> ListFavoritesAsync(CancellationToken ct = default)
    {
        var favorites = await _db.GetFavoritesAsync(ct);
        return favorites.Select(f => (f.Id, f.ItemType, f.SearchName)).ToList();
    }

    public async Task<IReadOnlyList<(string Id, string ItemType, string DisplayName)>> ListTrashedAsync(CancellationToken ct = default)
    {
        var trashed = await _db.GetTrashedAsync(ct);
        return trashed.Select(t => (t.Id, t.ItemType, t.SearchName)).ToList();
    }

    public async Task<IReadOnlyList<(string Id, string ItemType, string DisplayName)>> SearchByNameAsync(string query, CancellationToken ct = default)
    {
        var results = await _db.SearchItemMetaAsync(query, ct);
        return results.Select(r => (r.Id, r.ItemType, r.SearchName)).ToList();
    }

    public async Task<DashboardSummary> GetDashboardSummaryAsync(CancellationToken ct = default)
    {
        var websites = await _db.GetCountByTypeAsync(TypeWebsite, true, ct);
        var apps = await _db.GetCountByTypeAsync(TypeAppRecord, true, ct);
        var licenses = await _db.GetCountByTypeAsync(TypeLicenseEntry, true, ct);
        var notes = await _db.GetCountByTypeAsync(TypeSecureNote, true, ct);
        
        var favorites = await _db.GetFavoriteCountAsync(ct);
        var trash = await _db.GetTrashedCountAsync(ct);
        
        return new DashboardSummary(
            websites,
            apps,
            licenses,
            notes,
            0, // Expiring licenses stub
            0, // Reused passwords stub
            0, // Unassigned stub
            favorites,
            trash
        );
    }
}
