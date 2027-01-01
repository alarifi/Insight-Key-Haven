using System.Security.Cryptography;
using System.Text;
using InsightKeyHaven.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace InsightKeyHaven.Storage;

public sealed class EncryptedItemRepository
{
    private readonly string _databasePath;
    private readonly AesGcmCipher _cipher;

    public EncryptedItemRepository(string databasePath, AesGcmCipher cipher)
    {
        _databasePath = Path.GetFullPath(databasePath);
        _cipher = cipher;
    }

    public async Task<string> UpsertAsync(
        string itemType,
        string? parentId,
        ReadOnlyMemory<byte> plaintextPayload,
        byte[] vaultDataKey,
        string? id = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(itemType)) throw new ArgumentException("Item type is required.", nameof(itemType));
        ArgumentNullException.ThrowIfNull(vaultDataKey);
        id ??= Guid.NewGuid().ToString("N");
        var aad = Encoding.UTF8.GetBytes($"InsightKeyHaven:Item:{id}:{itemType}:v1");
        var envelope = _cipher.Encrypt(vaultDataKey, plaintextPayload.Span, aad);
        var now = DateTimeOffset.UtcNow.ToString("O");

        try
        {
            await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = """
INSERT INTO Items (Id, ItemType, ParentId, CreatedUtc, UpdatedUtc, EncryptedPayload, Nonce, Tag)
VALUES ($id, $type, $parent, $created, $updated, $payload, $nonce, $tag)
ON CONFLICT(Id) DO UPDATE SET
    ItemType = excluded.ItemType,
    ParentId = excluded.ParentId,
    UpdatedUtc = excluded.UpdatedUtc,
    EncryptedPayload = excluded.EncryptedPayload,
    Nonce = excluded.Nonce,
    Tag = excluded.Tag;
""";
            command.Parameters.AddWithValue("$id", id);
            command.Parameters.AddWithValue("$type", itemType);
            command.Parameters.AddWithValue("$parent", (object?)parentId ?? DBNull.Value);
            command.Parameters.AddWithValue("$created", now);
            command.Parameters.AddWithValue("$updated", now);
            command.Parameters.Add("$payload", SqliteType.Blob).Value = envelope.Ciphertext;
            command.Parameters.Add("$nonce", SqliteType.Blob).Value = envelope.Nonce;
            command.Parameters.Add("$tag", SqliteType.Blob).Value = envelope.Tag;
            await command.ExecuteNonQueryAsync(cancellationToken);
            return id;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(aad);
        }
    }

    public async Task<byte[]?> GetPayloadAsync(string id, byte[] vaultDataKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(vaultDataKey);
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT ItemType, EncryptedPayload, Nonce, Tag FROM Items WHERE Id=$id LIMIT 1;";
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;

        var itemType = reader.GetString(0);
        var envelope = new AesGcmEnvelope
        {
            Ciphertext = (byte[])reader[1],
            Nonce = (byte[])reader[2],
            Tag = (byte[])reader[3]
        };
        var aad = Encoding.UTF8.GetBytes($"InsightKeyHaven:Item:{id}:{itemType}:v1");
        try
        {
            return _cipher.Decrypt(vaultDataKey, envelope, aad);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(aad);
        }
    }

    public async Task<IReadOnlyList<(string Id, byte[] Payload)>> ListByTypeAsync(string itemType, byte[] vaultDataKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemType);
        ArgumentNullException.ThrowIfNull(vaultDataKey);
        
        var envelopes = new List<(string Id, byte[] Ciphertext, byte[] Nonce, byte[] Tag)>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, EncryptedPayload, Nonce, Tag FROM Items WHERE ItemType=$type;";
        command.Parameters.AddWithValue("$type", itemType);
        
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            envelopes.Add((reader.GetString(0), (byte[])reader[1], (byte[])reader[2], (byte[])reader[3]));
        }

        if (envelopes.Count == 0) return Array.Empty<(string Id, byte[] Payload)>();

        var result = new (string Id, byte[] Payload)[envelopes.Count];
        Parallel.For(0, envelopes.Count, i =>
        {
            var env = envelopes[i];
            var envelope = new AesGcmEnvelope
            {
                Ciphertext = env.Ciphertext,
                Nonce = env.Nonce,
                Tag = env.Tag
            };
            var aad = Encoding.UTF8.GetBytes($"InsightKeyHaven:Item:{env.Id}:{itemType}:v1");
            try
            {
                var payload = _cipher.Decrypt(vaultDataKey, envelope, aad);
                result[i] = (env.Id, payload);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(aad);
            }
        });

        return result.Where(x => x.Payload != null).ToList();
    }

    public async Task<IReadOnlyList<(string Id, byte[] Payload)>> ListByParentAsync(string parentId, string itemType, byte[] vaultDataKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemType);
        ArgumentNullException.ThrowIfNull(vaultDataKey);
        
        var envelopes = new List<(string Id, byte[] Ciphertext, byte[] Nonce, byte[] Tag)>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, EncryptedPayload, Nonce, Tag FROM Items WHERE ParentId=$parent AND ItemType=$type;";
        command.Parameters.AddWithValue("$parent", parentId);
        command.Parameters.AddWithValue("$type", itemType);
        
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            envelopes.Add((reader.GetString(0), (byte[])reader[1], (byte[])reader[2], (byte[])reader[3]));
        }

        if (envelopes.Count == 0) return Array.Empty<(string Id, byte[] Payload)>();

        var result = new (string Id, byte[] Payload)[envelopes.Count];
        Parallel.For(0, envelopes.Count, i =>
        {
            var env = envelopes[i];
            var envelope = new AesGcmEnvelope
            {
                Ciphertext = env.Ciphertext,
                Nonce = env.Nonce,
                Tag = env.Tag
            };
            var aad = Encoding.UTF8.GetBytes($"InsightKeyHaven:Item:{env.Id}:{itemType}:v1");
            try
            {
                var payload = _cipher.Decrypt(vaultDataKey, envelope, aad);
                result[i] = (env.Id, payload);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(aad);
            }
        });

        return result.Where(x => x.Payload != null).ToList();
    }

    public async Task<IReadOnlyList<string>> GetIdsByTypeAsync(string itemType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemType);
        var result = new List<string>();
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadOnly;Cache=Private;Pooling=False");
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id FROM Items WHERE ItemType=$type;";
        command.Parameters.AddWithValue("$type", itemType);
        
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(reader.GetString(0));
        }
        return result;
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Items WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", id);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DeleteBatchAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return;

        await using var connection = new SqliteConnection($"Data Source={_databasePath};Mode=ReadWrite;Cache=Private;Pooling=False");
        await connection.OpenAsync(cancellationToken);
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
            command.CommandText = $"DELETE FROM Items WHERE Id IN ({string.Join(",", paramNames)});";
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
