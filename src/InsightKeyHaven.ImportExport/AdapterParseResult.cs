using System.Collections.Generic;

namespace InsightKeyHaven.ImportExport;

public sealed class AdapterParseResult
{
    public string AdapterId { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public List<ImportItem> Items { get; set; } = new();
    public List<RejectedRecord> RejectedRecords { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public List<string> Errors { get; set; } = new();
}
