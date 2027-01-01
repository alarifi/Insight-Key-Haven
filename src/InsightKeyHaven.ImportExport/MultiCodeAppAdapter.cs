namespace InsightKeyHaven.ImportExport;

public sealed class MultiCodeAppAdapter : IImportAdapter
{
    public string AdapterId => "multi_code_app";
    public string DisplayNameAr => "مجموعة مفاتيح البرامج";
    public bool CanHandle(FileDetectionResult detection)
    {
        ArgumentNullException.ThrowIfNull(detection);
        return string.Equals(detection.DetectedAdapterId, AdapterId, StringComparison.OrdinalIgnoreCase);
    }
    public Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default)
        => TextImportParser.ParseAsync(filePath, detection, AdapterId, ct);
}
