using System.Globalization;
using Microsoft.Data.Sqlite;

namespace InsightKeyHaven.Storage;

public sealed class VaultDatabaseInitializer
{
    private readonly string _databasePath;

    public VaultDatabaseInitializer(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath)) throw new ArgumentException("Database path is required.", nameof(databasePath));
        _databasePath = Path.GetFullPath(databasePath);
    }

    public string DatabasePath => _databasePath;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(_databasePath) ?? throw new InvalidOperationException("Database directory is unavailable.");
        Directory.CreateDirectory(directory);

        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWriteCreate;Cache=Private;Pooling=False");
        await connection.OpenAsync(cancellationToken);
        
        // Initial setup
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=NORMAL;
            PRAGMA temp_store=MEMORY;
            PRAGMA mmap_size=268435456;
            PRAGMA cache_size=-64000;
            PRAGMA foreign_keys=ON;
            CREATE TABLE IF NOT EXISTS SchemaInfo (
                Id INTEGER PRIMARY KEY CHECK (Id = 1),
                SchemaVersion INTEGER NOT NULL,
                CreatedUtc TEXT NOT NULL
            );
            INSERT OR IGNORE INTO SchemaInfo (Id, SchemaVersion, CreatedUtc)
            VALUES (1, 1, strftime('%Y-%m-%dT%H:%M:%fZ','now'));
            
            CREATE TABLE IF NOT EXISTS Items (
                Id TEXT PRIMARY KEY NOT NULL,
                ItemType TEXT NOT NULL,
                ParentId TEXT NULL,
                CreatedUtc TEXT NOT NULL,
                UpdatedUtc TEXT NOT NULL,
                EncryptedPayload BLOB NOT NULL,
                Nonce BLOB NOT NULL,
                Tag BLOB NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_Items_ItemType ON Items(ItemType);
            CREATE INDEX IF NOT EXISTS IX_Items_ParentId ON Items(ParentId);
            """;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        // Migration to v2
        await RunMigrationIfNeededAsync(connection, cancellationToken);

        // Ensure performance indexes exist on ItemMeta
        await using (var indexCmd = connection.CreateCommand())
        {
            indexCmd.CommandText = """
            CREATE INDEX IF NOT EXISTS IX_ItemMeta_IsTrashed ON ItemMeta(IsTrashed);
            CREATE INDEX IF NOT EXISTS IX_ItemMeta_Favorite ON ItemMeta(IsFavorite, IsTrashed);
            CREATE INDEX IF NOT EXISTS IX_ItemMeta_Search ON ItemMeta(IsTrashed, SearchName);
            """;
            try { await indexCmd.ExecuteNonQueryAsync(cancellationToken); } catch { }
        }
    }

    private static async Task RunMigrationIfNeededAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        int currentVersion = 1;
        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT SchemaVersion FROM SchemaInfo WHERE Id = 1;";
            var result = await cmd.ExecuteScalarAsync(cancellationToken);
            if (result != null) currentVersion = Convert.ToInt32(result, CultureInfo.InvariantCulture);
        }

        if (currentVersion < 2)
        {
            await using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS ItemMeta (
                    Id TEXT PRIMARY KEY,
                    ItemType TEXT NOT NULL,
                    SearchName TEXT NOT NULL,
                    IsFavorite INTEGER NOT NULL DEFAULT 0,
                    IsTrashed INTEGER NOT NULL DEFAULT 0,
                    UpdatedUtc TEXT NOT NULL,
                    ParentId TEXT NULL,
                    FOREIGN KEY(Id) REFERENCES Items(Id) ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS IX_ItemMeta_ItemType ON ItemMeta(ItemType);
                CREATE INDEX IF NOT EXISTS IX_ItemMeta_ParentId ON ItemMeta(ParentId);
                CREATE INDEX IF NOT EXISTS IX_ItemMeta_SearchName ON ItemMeta(SearchName);
                
                UPDATE SchemaInfo SET SchemaVersion = 2 WHERE Id = 1;
                """;
                await cmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }
    }

    public async Task<IReadOnlyList<string>> GetTableNamesAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<string>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWriteCreate;Cache=Private;Pooling=False");
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type='table' ORDER BY name;";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken)) result.Add(reader.GetString(0));
        return result;
    }

    public async Task UpdateItemMetaAsync(string id, string itemType, string searchName, bool isFavorite, bool isTrashed, DateTimeOffset updatedAt, string? parentId, CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
        INSERT INTO ItemMeta (Id, ItemType, SearchName, IsFavorite, IsTrashed, UpdatedUtc, ParentId)
        VALUES ($id, $type, $searchName, $isFavorite, $isTrashed, $updated, $parentId)
        ON CONFLICT(Id) DO UPDATE SET
            ItemType = excluded.ItemType,
            SearchName = excluded.SearchName,
            IsFavorite = excluded.IsFavorite,
            IsTrashed = excluded.IsTrashed,
            UpdatedUtc = excluded.UpdatedUtc,
            ParentId = excluded.ParentId;
        """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$type", itemType);
        command.Parameters.AddWithValue("$searchName", searchName);
        command.Parameters.AddWithValue("$isFavorite", isFavorite ? 1 : 0);
        command.Parameters.AddWithValue("$isTrashed", isTrashed ? 1 : 0);
        command.Parameters.AddWithValue("$updated", updatedAt.ToString("O"));
        command.Parameters.AddWithValue("$parentId", (object?)parentId ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<(string Id, string SearchName, bool IsFavorite, bool IsTrashed, string? ParentId)>> GetItemMetaByTypeAsync(string itemType, bool? isTrashed, CancellationToken ct = default)
    {
        var result = new List<(string Id, string SearchName, bool IsFavorite, bool IsTrashed, string? ParentId)>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        var sql = "SELECT Id, SearchName, IsFavorite, IsTrashed, ParentId FROM ItemMeta WHERE ItemType=$type";
        if (isTrashed.HasValue) sql += " AND IsTrashed=$isTrashed";
        command.CommandText = sql;
        command.Parameters.AddWithValue("$type", itemType);
        if (isTrashed.HasValue) command.Parameters.AddWithValue("$isTrashed", isTrashed.Value ? 1 : 0);

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add((
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt32(2) != 0,
                reader.GetInt32(3) != 0,
                reader.IsDBNull(4) ? null : reader.GetString(4)
            ));
        }
        return result;
    }

    public async Task<IReadOnlyList<(string Id, string ItemType, string SearchName)>> SearchItemMetaAsync(string query, CancellationToken ct = default)
    {
        var result = new List<(string Id, string ItemType, string SearchName)>();
        var cleanQuery = query?.Trim();
        if (string.IsNullOrWhiteSpace(cleanQuery)) return result;

        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, ItemType, SearchName FROM ItemMeta WHERE IsTrashed=0 AND (SearchName LIKE $query OR Id LIKE $query) LIMIT 150;";
        command.Parameters.AddWithValue("$query", $"%{cleanQuery}%");

        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add((
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2)
            ));
        }
        return result;
    }

    public async Task<(string ItemType, string SearchName, bool IsFavorite, bool IsTrashed, string? ParentId)?> GetItemMetaAsync(string id, CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT ItemType, SearchName, IsFavorite, IsTrashed, ParentId FROM ItemMeta WHERE Id=$id LIMIT 1;";
        command.Parameters.AddWithValue("$id", id);

        await using var reader = await command.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return (
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt32(2) == 1,
                reader.GetInt32(3) == 1,
                reader.IsDBNull(4) ? null : reader.GetString(4)
            );
        }
        return null;
    }

    public async Task SetFavoriteInMetaAsync(string id, bool isFavorite, CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE ItemMeta SET IsFavorite=$isFav, UpdatedUtc=$updated WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$isFav", isFavorite ? 1 : 0);
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task SetTrashedInMetaAsync(string id, bool isTrashed, CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE ItemMeta SET IsTrashed=$isTrashed, UpdatedUtc=$updated WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$isTrashed", isTrashed ? 1 : 0);
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task SetTrashedBatchInMetaAsync(IEnumerable<string> ids, bool isTrashed, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return;

        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var transaction = connection.BeginTransaction();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;

        var updatedStr = DateTimeOffset.UtcNow.ToString("O");
        const int chunkSize = 500;
        for (int i = 0; i < idList.Count; i += chunkSize)
        {
            var chunk = idList.Skip(i).Take(chunkSize).ToList();
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$isTrashed", isTrashed ? 1 : 0);
            command.Parameters.AddWithValue("$updated", updatedStr);
            var paramNames = new List<string>(chunk.Count);
            for (int j = 0; j < chunk.Count; j++)
            {
                var param = $"$id{j}";
                paramNames.Add(param);
                command.Parameters.AddWithValue(param, chunk[j]);
            }
            command.CommandText = $"UPDATE ItemMeta SET IsTrashed=$isTrashed, UpdatedUtc=$updated WHERE Id IN ({string.Join(",", paramNames)});";
            await command.ExecuteNonQueryAsync(ct);
        }

        await transaction.CommitAsync(ct);
    }

    public async Task EmptyTrashInMetaAsync(CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM ItemMeta WHERE IsTrashed=1;";
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task DeleteItemMetaAsync(string id, CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM ItemMeta WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<int> GetCountByTypeAsync(string itemType, bool excludeTrashed = true, CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        var sql = "SELECT COUNT(*) FROM ItemMeta WHERE ItemType=$type";
        if (excludeTrashed) sql += " AND IsTrashed=0";
        command.CommandText = sql;
        command.Parameters.AddWithValue("$type", itemType);
        
        var result = await command.ExecuteScalarAsync(ct);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    public async Task<IReadOnlyDictionary<string, int>> GetChildCountsByParentAsync(string itemType, CancellationToken ct = default)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT ParentId, COUNT(*) FROM ItemMeta WHERE ItemType=$type AND ParentId IS NOT NULL AND ParentId != '' AND IsTrashed=0 GROUP BY ParentId;";
        command.Parameters.AddWithValue("$type", itemType);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var parentId = reader.GetString(0);
            var count = reader.GetInt32(1);
            result[parentId] = count;
        }
        return result;
    }

    public async Task<IReadOnlyList<(string Id, string ItemType, string SearchName)>> GetFavoritesAsync(CancellationToken ct = default)
    {
        var result = new List<(string Id, string ItemType, string SearchName)>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, ItemType, SearchName FROM ItemMeta WHERE IsFavorite=1 AND IsTrashed=0;";
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            string id = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
            string type = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            string name = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
            if (!string.IsNullOrEmpty(id)) result.Add((id, type, name));
        }
        return result;
    }

    public async Task<IReadOnlyList<(string Id, string ItemType, string SearchName)>> GetTrashedAsync(CancellationToken ct = default)
    {
        var result = new List<(string Id, string ItemType, string SearchName)>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, ItemType, SearchName FROM ItemMeta WHERE IsTrashed=1;";
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            string id = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
            string type = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            string name = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
            if (!string.IsNullOrEmpty(id)) result.Add((id, type, name));
        }
        return result;
    }

    public async Task<int> GetFavoriteCountAsync(CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ItemMeta WHERE IsFavorite=1 AND IsTrashed=0;";
        var result = await command.ExecuteScalarAsync(ct);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    public async Task<int> GetTrashedCountAsync(CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM ItemMeta WHERE IsTrashed=1;";
        var result = await command.ExecuteScalarAsync(ct);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    public async Task DeleteItemMetaBatchAsync(IEnumerable<string> ids, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return;

        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(ct);
        await using var transaction = connection.BeginTransaction();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;

        const int chunkSize = 500;
        for (int i = 0; i < idList.Count; i += chunkSize)
        {
            var chunk = idList.Skip(i).Take(chunkSize).ToList();
            command.Parameters.Clear();
            var paramNames = new List<string>(chunk.Count);
            for (int j = 0; j < chunk.Count; j++)
            {
                var param = $"$id{j}";
                paramNames.Add(param);
                command.Parameters.AddWithValue(param, chunk[j]);
            }
            command.CommandText = $"DELETE FROM ItemMeta WHERE Id IN ({string.Join(",", paramNames)});";
            await command.ExecuteNonQueryAsync(ct);
        }

        await transaction.CommitAsync(ct);
    }
}
