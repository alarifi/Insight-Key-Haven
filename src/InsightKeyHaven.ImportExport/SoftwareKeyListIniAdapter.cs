namespace InsightKeyHaven.ImportExport;

public sealed class SoftwareKeyListIniAdapter : IImportAdapter
{
    public string AdapterId => "software_key_list_ini";
    public string DisplayNameAr => "قوائم برامج ومفاتيح متعددة";
    public bool CanHandle(FileDetectionResult detection)
    {
        ArgumentNullException.ThrowIfNull(detection);
        return string.Equals(detection.DetectedAdapterId, AdapterId, StringComparison.OrdinalIgnoreCase);
    }
    public Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default)
        => TextImportParser.ParseAsync(filePath, detection, AdapterId, ct);
}
