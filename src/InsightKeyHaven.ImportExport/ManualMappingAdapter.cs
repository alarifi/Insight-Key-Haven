namespace InsightKeyHaven.ImportExport;

public sealed class ManualMappingAdapter : IImportAdapter
{
    public string AdapterId => "manual_mapping";
    public string DisplayNameAr => "تعيين الحقول ومراجعة المحتوى";
    public bool CanHandle(FileDetectionResult detection)
    {
        ArgumentNullException.ThrowIfNull(detection);
        return string.Equals(detection.DetectedAdapterId, AdapterId, StringComparison.OrdinalIgnoreCase);
    }
    public async Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext is not (".csv" or ".tsv" or ".xlsx"))
            return await TextImportParser.ParseAsync(filePath, detection, AdapterId, ct);
        var result = new AdapterParseResult { AdapterId = AdapterId, SourceFile = Path.GetFullPath(filePath) };
        var tables = await TabularImportReader.ReadAsync(filePath, ct);
        if (tables.Any(t => t.Sheet == "00_Export_Info") && tables.Any(t => t.Sheet == "02_Applications"))
            return CleanupWorkbookImportAdapter.Parse(filePath);
        foreach (var table in tables) result.Items.AddRange(TabularImportReader.Parse(table).Items);
        return result;
    }
}
