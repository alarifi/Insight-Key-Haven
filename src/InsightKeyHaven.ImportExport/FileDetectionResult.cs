using System.Text;

namespace InsightKeyHaven.ImportExport;

public sealed class FileDetectionResult
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string DetectedAdapterId { get; set; } = string.Empty;
    public string DetectedFormatName { get; set; } = string.Empty;
    public string SummaryAr { get; set; } = string.Empty;
    public ConfidenceLevel Confidence { get; set; } = ConfidenceLevel.Low;
    public Encoding Encoding { get; set; } = Encoding.UTF8;
    public int EstimatedItemCount { get; set; }
}
