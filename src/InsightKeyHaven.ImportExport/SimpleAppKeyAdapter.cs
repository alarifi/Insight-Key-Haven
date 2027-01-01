namespace InsightKeyHaven.ImportExport;

public sealed class SimpleAppKeyAdapter : IImportAdapter
{
    public string AdapterId => "simple_app_key";
    public string DisplayNameAr => "تطبيق ومفاتيح مباشرة";
    public bool CanHandle(FileDetectionResult detection)
    {
        ArgumentNullException.ThrowIfNull(detection);
        return string.Equals(detection.DetectedAdapterId, AdapterId, StringComparison.OrdinalIgnoreCase);
    }
    public Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default)
        => TextImportParser.ParseAsync(filePath, detection, AdapterId, ct);
}
