using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed record ArchiveEntryData(
    string EntryPath,
    string FileName,
    string Content,
    string? SuggestedVendor,
    string? SuggestedApp
);

public static class ArchiveImportProcessor
{
    public const int DefaultMaxEntryCount = 1000;
    public const long DefaultMaxUncompressedBytes = 100 * 1024 * 1024; // 100 MB

    private static readonly HashSet<string> DisallowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".scr", ".com", ".msi", ".jar", ".vbe", ".wsf"
    };

    public static async Task<IReadOnlyList<ArchiveEntryData>> ReadZipEntriesSafelyAsync(
        string zipFilePath,
        int maxEntries = DefaultMaxEntryCount,
        long maxBytes = DefaultMaxUncompressedBytes,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(zipFilePath);
        if (!File.Exists(zipFilePath)) throw new FileNotFoundException("ZIP archive not found.", zipFilePath);

        var result = new List<ArchiveEntryData>();
        string archiveName = Path.GetFileNameWithoutExtension(zipFilePath);
        var archiveVendorHint = ProductTitleNormalizer.Normalize(archiveName).Vendor;

        long totalBytesRead = 0;
        int entryCount = 0;

        using var archive = ZipFile.OpenRead(zipFilePath);

        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();

            // Skip directories
            if (string.IsNullOrEmpty(entry.Name)) continue;

            entryCount++;
            if (entryCount > maxEntries)
            {
                throw new InvalidOperationException($"تجاوز الأرشيف الحد الأقصى للملفات المسموح بها ({maxEntries}).");
            }

            // 1. Zip Slip / Path Traversal Protection
            string normalizedFullName = entry.FullName.Replace('\\', '/');
            if (normalizedFullName.Contains("../", StringComparison.Ordinal) ||
                normalizedFullName.StartsWith('/') ||
                normalizedFullName.Contains("..\\", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"تم اكتشاف مسار مشبوه في الأرشيف (Zip Slip Attempt): {entry.FullName}");
            }

            // 2. Reject Executable / Script Extensions
            string ext = Path.GetExtension(entry.Name);
            if (DisallowedExtensions.Contains(ext))
            {
                continue; // Skip dangerous binary/script files safely
            }

            // 3. Uncompressed Size Limit Protection
            totalBytesRead += entry.Length;
            if (totalBytesRead > maxBytes)
            {
                throw new InvalidOperationException($"تجاوز الحجم الإجمالي غير المضغوط للأرشيف الحد الأقصى ({maxBytes / (1024 * 1024)} ميجابايت).");
            }

            // 4. Stream entry into memory safely without permanent disk extraction
            await using var entryStream = entry.Open();
            using var memoryStream = new MemoryStream();
            await entryStream.CopyToAsync(memoryStream, ct);
            var entryBytes = memoryStream.ToArray();

            // Detect encoding
            var encoding = FileEncodingDetector.DetectFromBytes(entryBytes);
            string content = encoding.GetString(entryBytes);

            // Infer app name from entry file name
            string entryFileWithoutExt = Path.GetFileNameWithoutExtension(entry.Name);
            var normalizedEntry = ProductTitleNormalizer.Normalize(entryFileWithoutExt, archiveVendorHint);

            result.Add(new ArchiveEntryData(
                EntryPath: entry.FullName,
                FileName: entry.Name,
                Content: content,
                SuggestedVendor: !string.IsNullOrWhiteSpace(normalizedEntry.Vendor) ? normalizedEntry.Vendor : archiveVendorHint,
                SuggestedApp: normalizedEntry.ApplicationName
            ));
        }

        return result;
    }

    public static async Task<List<ImportItem>> ProcessArchiveAsync(
        string zipFilePath,
        IReadOnlyList<IImportAdapter>? adapters = null,
        CancellationToken ct = default)
    {
        var entries = await ReadZipEntriesSafelyAsync(zipFilePath, ct: ct);
        var items = new List<ImportItem>();

        string tempDir = Path.Combine(Path.GetTempPath(), "KeyHaven_Zip_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var adapterList = adapters ?? new List<IImportAdapter>
            {
                new CanonicalCsvAdapter(),
                new BitwardenJsonAdapter(),
                new BitwardenCsvAdapter(),
                new OnePasswordCsvAdapter(),
                new KeePassCsvAdapter(),
                new EdgeCsvAdapter(),
                new ChromeCsvAdapter(),
                new StructuredWebsiteTxtAdapter(),
                new SoftwareKeyListIniAdapter(),
                new EmailRegistrationPairAdapter(),
                new SimpleAppKeyAdapter(),
                new MultiCodeAppAdapter(),
                new ManualMappingAdapter()
            };

            foreach (var entry in entries)
            {
                ct.ThrowIfCancellationRequested();
                string tempFilePath = Path.Combine(tempDir, Path.GetFileName(entry.FileName));
                await File.WriteAllTextAsync(tempFilePath, entry.Content, Encoding.UTF8, ct);

                var detection = await ImportDetector.DetectAsync(tempFilePath, ct);
                var adapter = adapterList.FirstOrDefault(a => a.CanHandle(detection))
                              ?? adapterList.OfType<ManualMappingAdapter>().FirstOrDefault();

                if (adapter != null)
                {
                    var result = await adapter.ParseAsync(tempFilePath, detection, ct);
                    if (result?.Items != null)
                    {
                        items.AddRange(result.Items);
                    }
                }

                try { File.Delete(tempFilePath); } catch { }
            }
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }

        return items;
    }
}
