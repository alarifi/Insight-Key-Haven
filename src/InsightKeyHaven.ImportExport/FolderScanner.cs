using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class FolderScanner
{
    private readonly List<IImportAdapter> _adapters;
    public List<string> Warnings { get; } = [];
    public int SkippedFileCount { get; private set; }
    public Func<string, FileDetectionResult, CancellationToken, Task<AdapterParseResult>>? ParseFileAsync { get; set; }
    public static bool IsSupported(string path) => new[] { ".csv", ".tsv", ".ini", ".txt", ".cfg", ".json", ".xlsx", ".zip" }
        .Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase) &&
        !Path.GetFileName(path).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase);


    public FolderScanner(IEnumerable<IImportAdapter>? adapters = null)
    {
        _adapters = adapters?.ToList() ?? new List<IImportAdapter>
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
    }

    public async Task<(List<FileDetectionResult> Detections, List<ImportItem> AllItems)> ScanAndParseFolderAsync(
        string folderPath,
        bool recursive = true,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);

        var detections = new List<FileDetectionResult>();
        var allItems = new List<ImportItem>();

        if (!Directory.Exists(folderPath))
        {
            return (detections, allItems);
        }

        Warnings.Clear(); SkippedFileCount = 0;
        var options = new EnumerationOptions { RecurseSubdirectories = recursive, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var allFiles = Directory.EnumerateFiles(folderPath, "*", options).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        SkippedFileCount = allFiles.Count(f => !IsSupported(f));
        var files = allFiles.Where(IsSupported);

        foreach (var file in files)
        {
            if (ct.IsCancellationRequested) break;

            try
            {
                var detection = await ImportDetector.DetectAsync(file, ct);
                detections.Add(detection);
                AdapterParseResult? parsed = null;
                if (ParseFileAsync != null) parsed = await ParseFileAsync(file, detection, ct);
                else if (Path.GetExtension(file).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                    parsed = new AdapterParseResult { Items = await ArchiveImportProcessor.ProcessArchiveAsync(file, _adapters, ct) };
                else
                {
                    var adapter = _adapters.FirstOrDefault(a => a.CanHandle(detection)) ?? _adapters.OfType<ManualMappingAdapter>().FirstOrDefault();
                    if (adapter != null) parsed = await adapter.ParseAsync(file, detection, ct);
                }
                if (parsed != null)
                {
                    allItems.AddRange(parsed.Items);
                    Warnings.AddRange(parsed.Warnings);
                    Warnings.AddRange(parsed.Errors);
                    foreach (var rejected in parsed.RejectedRecords)
                        Warnings.Add($"{Path.GetFileName(file)} — السطر {rejected.SourceRecordIndex}: {rejected.RejectionReason}");
                }
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
            {
                Warnings.Add($"تعذرت قراءة ملف ({Path.GetFileName(file)})؛ راجع التنسيق والصلاحيات.");
            }
        }

        return (detections, allItems);
    }
}
