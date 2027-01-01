using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using InsightKeyHaven.Core.Security;
using InsightKeyHaven.Security.Vault;

namespace InsightKeyHaven.Security.Cryptography;

/// <summary>Portable, authenticated backups of the database, wrapped vault key and encrypted attachments.
/// Callers must stop vault writes during backup/restore and lock their session after restoration.
/// The original vault master password is still required after restore.</summary>
public sealed class VaultBackupService
{
    private static readonly byte[] MagicBytes = "IKHVAULT"u8.ToArray();
    private const uint CurrentFormatVersion = 2;
    private const int HeaderLength = 40;
    private const int MaxPayloadBytes = 256 * 1024 * 1024;
    private static readonly JsonSerializerOptions MetadataOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly Argon2idKeyDeriver _keyDeriver;
    private readonly AesGcmCipher _cipher;

    public VaultBackupService(Argon2idKeyDeriver keyDeriver, AesGcmCipher cipher)
    {
        _keyDeriver = keyDeriver ?? throw new ArgumentNullException(nameof(keyDeriver));
        _cipher = cipher ?? throw new ArgumentNullException(nameof(cipher));
    }

    private sealed record PortablePayload(BackupMetadata Metadata, Dictionary<string, byte[]> Files);

    public async Task CreateBackupAsync(string databasePath, string destinationFilePath, byte[] backupPassword,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFilePath);
        ArgumentNullException.ThrowIfNull(backupPassword);
        databasePath = Path.GetFullPath(databasePath);
        destinationFilePath = Path.GetFullPath(destinationFilePath);
        var root = Path.GetDirectoryName(databasePath)!;
        var metadataPath = Path.Combine(root, "vault.meta.json");
        var attachments = Path.Combine(root, "attachments");
        if (destinationFilePath.Equals(databasePath, StringComparison.OrdinalIgnoreCase) ||
            destinationFilePath.Equals(metadataPath, StringComparison.OrdinalIgnoreCase) ||
            destinationFilePath.StartsWith(attachments + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            destinationFilePath.StartsWith(databasePath + "-", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The backup destination must not replace vault files.", nameof(destinationFilePath));

        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        byte[]? payload = null;
        byte[]? key = null;
        var temp = destinationFilePath + ".tmp_" + Guid.NewGuid().ToString("N");
        try
        {
            // An exclusive read prevents a partial copy. Refuse uncheckpointed WAL rather than lose committed rows.
            await using (var database = new FileStream(databasePath, FileMode.Open, FileAccess.Read, FileShare.None))
            await using (var metadata = new FileStream(metadataPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                if (File.Exists(databasePath + "-wal") && new FileInfo(databasePath + "-wal").Length > 0 ||
                    File.Exists(databasePath + "-journal"))
                    throw new IOException("Close other vault operations so SQLite can checkpoint before creating a backup.");
                files.Add("vault.db", await ReadBoundedAsync(database, cancellationToken));
                files.Add("vault.meta.json", await ReadBoundedAsync(metadata, cancellationToken));
                if (Directory.Exists(attachments))
                    await ReadAttachmentsAsync(attachments, "attachments", files, cancellationToken);
            }
            ValidateFiles(files);
            var info = new BackupMetadata("0.3.0", 2, DateTimeOffset.UtcNow, files["vault.db"].Length);
            payload = JsonSerializer.SerializeToUtf8Bytes(new PortablePayload(info, files));
            if (payload.Length > MaxPayloadBytes) throw new InvalidDataException("Backup exceeds the supported 256 MiB payload limit.");
            var salt = RandomNumberGenerator.GetBytes(16);
            var parameters = Argon2Parameters.Default;
            using var headerStream = new MemoryStream();
            using (var header = new BinaryWriter(headerStream, Encoding.UTF8, leaveOpen: true))
            {
                header.Write(MagicBytes);
                header.Write(CurrentFormatVersion);
                header.Write(salt);
                header.Write(parameters.MemorySizeKiB);
                header.Write(parameters.Iterations);
                header.Write(parameters.DegreeOfParallelism);
            }
            var headerBytes = headerStream.ToArray();
            key = await Task.Run(() => _keyDeriver.DeriveKey(backupPassword, salt, parameters), cancellationToken);
            var encrypted = _cipher.Encrypt(key, payload, headerBytes);
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
                writer.Write(headerBytes);
                writer.Write(encrypted.Nonce);
                writer.Write(encrypted.Tag);
                writer.Write(encrypted.Ciphertext.Length);
                writer.Write(encrypted.Ciphertext);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temp, destinationFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
            if (payload is not null) CryptographicOperations.ZeroMemory(payload);
            if (key is not null) CryptographicOperations.ZeroMemory(key);
            ClearFiles(files);
        }
    }

    public async Task<BackupMetadata> ReadBackupMetadataAsync(string backupFilePath, byte[] backupPassword,
        CancellationToken cancellationToken = default)
    {
        var payload = await DecryptBackupAsync(backupFilePath, backupPassword, cancellationToken);
        try { return payload.Metadata; }
        finally { ClearFiles(payload.Files); }
    }

    public async Task RestoreBackupAsync(string backupFilePath, string targetDatabasePath, byte[] backupPassword,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDatabasePath);
        targetDatabasePath = Path.GetFullPath(targetDatabasePath);
        // Authenticate and validate every component before creating or changing destination files.
        var payload = await DecryptBackupAsync(backupFilePath, backupPassword, cancellationToken);
        var root = Path.GetDirectoryName(targetDatabasePath)!;
        var stage = Path.Combine(root, ".restore_" + Guid.NewGuid().ToString("N"));
        var rollback = Path.Combine(stage, "previous");
        var moved = new List<(string Original, string Saved, bool Directory)>();
        var installed = new List<(string Path, bool Directory)>();
        var rollbackSucceeded = false;
        try
        {
            Directory.CreateDirectory(stage);
            Directory.CreateDirectory(rollback);
            Directory.CreateDirectory(Path.Combine(stage, "attachments"));
            foreach (var (name, bytes) in payload.Files)
            {
                var path = Path.Combine(stage, name.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllBytesAsync(path, bytes, cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            // No cancellation/await after the first move: roll back the complete set on any ordinary I/O failure.
            var targets = new[] { targetDatabasePath, Path.Combine(root, "vault.meta.json"), Path.Combine(root, "attachments"),
                targetDatabasePath + "-wal", targetDatabasePath + "-shm", targetDatabasePath + "-journal" };
            foreach (var target in targets)
            {
                bool isDirectory = Directory.Exists(target);
                if (!isDirectory && !File.Exists(target)) continue;
                var saved = Path.Combine(rollback, moved.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (isDirectory) Directory.Move(target, saved); else File.Move(target, saved);
                moved.Add((target, saved, isDirectory));
            }
            foreach (var (name, target, isDirectory) in new[] {
                ("vault.db", targetDatabasePath, false), ("vault.meta.json", Path.Combine(root, "vault.meta.json"), false),
                ("attachments", Path.Combine(root, "attachments"), true) })
            {
                var staged = Path.Combine(stage, name);
                if (isDirectory) Directory.Move(staged, target); else File.Move(staged, target);
                installed.Add((target, isDirectory));
            }
            rollbackSucceeded = true;
        }
        catch (Exception restoreError)
        {
            try
            {
                foreach (var entry in installed.AsEnumerable().Reverse())
                    if (entry.Directory) Directory.Delete(entry.Path, recursive: true); else File.Delete(entry.Path);
                foreach (var entry in moved.AsEnumerable().Reverse())
                    if (entry.Directory) Directory.Move(entry.Saved, entry.Original); else File.Move(entry.Saved, entry.Original);
                rollbackSucceeded = true;
            }
            catch (Exception rollbackError)
            {
                throw new IOException($"Restore failed; rollback could not complete. Original files are preserved in {rollback}.",
                    new AggregateException(restoreError, rollbackError));
            }
            throw;
        }
        finally
        {
            ClearFiles(payload.Files);
            // Never erase saved originals when rollback fails. Cleanup failure does not invalidate a committed restore.
            if (rollbackSucceeded && Directory.Exists(stage))
                try { Directory.Delete(stage, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private async Task<PortablePayload> DecryptBackupAsync(string backupFilePath, byte[] backupPassword, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupFilePath);
        ArgumentNullException.ThrowIfNull(backupPassword);
        await using var stream = File.OpenRead(backupFilePath);
        var fileBytes = await ReadBoundedAsync(stream, cancellationToken);
        byte[]? key = null;
        byte[]? plaintext = null;
        PortablePayload? payload = null;
        try
        {
            if (fileBytes.Length < 72) throw new InvalidDataException("Backup file is truncated.");
            using var reader = new BinaryReader(new MemoryStream(fileBytes), Encoding.UTF8);
            if (!reader.ReadBytes(8).AsSpan().SequenceEqual(MagicBytes)) throw new InvalidDataException("Not a KeyHaven backup.");
            var version = reader.ReadUInt32();
            if (version == 1) throw new NotSupportedException("Legacy database-only backups lack the wrapped vault key and attachments; portable recovery is unsupported. Keep the original vault metadata.");
            if (version != CurrentFormatVersion) throw new NotSupportedException($"Unsupported backup format version {version}.");
            var salt = reader.ReadBytes(16);
            var memory = reader.ReadInt32();
            var iterations = reader.ReadInt32();
            var parallelism = reader.ReadInt32();
            if (memory < 8192 || memory > VaultMetadataValidator.MaxMemorySizeKiB || iterations < 1 ||
                iterations > VaultMetadataValidator.MaxIterations || parallelism < 1 || parallelism > VaultMetadataValidator.MaxParallelism)
                throw new InvalidDataException("Backup KDF parameters are outside the supported range.");
            var nonce = reader.ReadBytes(12);
            var tag = reader.ReadBytes(16);
            var length = reader.ReadInt32();
            if (length <= 0 || length != fileBytes.Length - 72) throw new InvalidDataException("Invalid backup payload length.");
            key = await Task.Run(() => _keyDeriver.DeriveKey(backupPassword, salt, new Argon2Parameters(memory, iterations, parallelism, 32)), cancellationToken);
            plaintext = _cipher.Decrypt(key, new AesGcmEnvelope { Nonce = nonce, Tag = tag, Ciphertext = reader.ReadBytes(length) }, fileBytes.AsSpan(0, HeaderLength));
            payload = JsonSerializer.Deserialize<PortablePayload>(plaintext) ?? throw new InvalidDataException("Backup payload is missing.");
            ValidateFiles(payload.Files);
            if (payload.Metadata is null || payload.Metadata.DatabaseSizeBytes != payload.Files["vault.db"].Length)
                throw new InvalidDataException("Backup database length does not match its metadata.");
            return payload;
        }
        catch
        {
            if (payload is not null) ClearFiles(payload.Files);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fileBytes);
            if (plaintext is not null) CryptographicOperations.ZeroMemory(plaintext);
            if (key is not null) CryptographicOperations.ZeroMemory(key);
        }
    }

    private static void ValidateFiles(Dictionary<string, byte[]> files)
    {
        if (files is null || !files.TryGetValue("vault.db", out var database) || database is null || database.Length < 16 ||
            !database.AsSpan(0, 16).SequenceEqual("SQLite format 3\0"u8) ||
            !files.TryGetValue("vault.meta.json", out var metadata) || metadata is null)
            throw new InvalidDataException("Backup must contain a SQLite database and wrapped vault key metadata.");
        var vaultMetadata = JsonSerializer.Deserialize<VaultMetadata>(metadata, MetadataOptions) ?? throw new InvalidDataException("Missing vault metadata.");
        VaultMetadataValidator.Validate(vaultMetadata);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, bytes) in files)
        {
            if (bytes is null || !names.Add(name)) throw new InvalidDataException("Duplicate or empty backup entry.");
            if (name is "vault.db" or "vault.meta.json") continue;
            if (!name.StartsWith("attachments/", StringComparison.Ordinal) || name.Split('/').Any(part =>
                string.IsNullOrWhiteSpace(part) || part is "." or ".." || part.Contains('\\') || part.Contains(':') || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.EndsWith('.') || part.EndsWith(' ')))
                throw new InvalidDataException("Invalid attachment path in backup.");
        }
    }

    private static async Task ReadAttachmentsAsync(string directory, string relative, Dictionary<string, byte[]> files, CancellationToken cancellationToken)
    {
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Attachment links are unsupported.");
        foreach (var path in Directory.EnumerateFileSystemEntries(directory))
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Attachment links are unsupported.");
            var name = relative + "/" + Path.GetFileName(path);
            if (Directory.Exists(path)) await ReadAttachmentsAsync(path, name, files, cancellationToken);
            else
            {
                await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                files.Add(name, await ReadBoundedAsync(stream, cancellationToken));
                if (files.Values.Sum(bytes => (long)bytes.Length) > MaxPayloadBytes / 2)
                    throw new InvalidDataException("Vault exceeds the supported backup size limit.");
            }
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (stream.Length > MaxPayloadBytes) throw new InvalidDataException("Backup component exceeds the supported size limit.");
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private static void ClearFiles(Dictionary<string, byte[]>? files)
    {
        if (files is null) return;
        foreach (var bytes in files.Values)
            if (bytes is not null) CryptographicOperations.ZeroMemory(bytes);
    }
}
