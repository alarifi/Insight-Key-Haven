using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public interface IImportAdapter
{
    string AdapterId { get; }
    string DisplayNameAr { get; }
    bool CanHandle(FileDetectionResult detection);
    Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default);
}
