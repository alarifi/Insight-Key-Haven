using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class KeePassCsvAdapter : IImportAdapter
{
    public string AdapterId => "keepass_csv";
    public string DisplayNameAr => "تصدير KeePass (CSV)";

    public bool CanHandle(FileDetectionResult detection)
    {
        ArgumentNullException.ThrowIfNull(detection);
        return string.Equals(detection.DetectedAdapterId, AdapterId, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(detection);

        var result = new AdapterParseResult
        {
            AdapterId = AdapterId,
            SourceFile = Path.GetFileName(filePath)
        };

        var encoding = detection.Encoding ?? FileEncodingDetector.DetectEncoding(filePath);
        string text = await File.ReadAllTextAsync(filePath, encoding, ct);

        var rows = CsvReaderService.ParseCsvText(text, trimCells: false);
        if (rows.Count <= 1) return result;

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int groupIdx = header.IndexOf("group");
        int titleIdx = header.IndexOf("title");
        int userIdx = header.IndexOf("username");
        if (userIdx == -1) userIdx = header.IndexOf("user name");
        int passIdx = header.IndexOf("password");
        int urlIdx = header.IndexOf("url");
        int notesIdx = header.IndexOf("notes");
        if (notesIdx == -1) notesIdx = header.IndexOf("comment");

        for (int i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.Count == 0 || row.All(string.IsNullOrWhiteSpace)) continue;

            string group = groupIdx >= 0 && groupIdx < row.Count ? row[groupIdx].Trim() : string.Empty;
            string title = titleIdx >= 0 && titleIdx < row.Count ? row[titleIdx].Trim() : string.Empty;
            string username = userIdx >= 0 && userIdx < row.Count ? row[userIdx].Trim() : string.Empty;
            string password = passIdx >= 0 && passIdx < row.Count ? row[passIdx] : string.Empty;
            string url = urlIdx >= 0 && urlIdx < row.Count ? row[urlIdx].Trim() : string.Empty;
            string notes = notesIdx >= 0 && notesIdx < row.Count ? row[notesIdx].Trim() : string.Empty;

            if (string.IsNullOrEmpty(title)) title = !string.IsNullOrEmpty(url) ? url : "حساب KeePass";

            var item = new ImportItem
            {
                ItemType = ImportItemType.WebsiteLogin,
                DisplayTitle = title,
                ParentName = !string.IsNullOrEmpty(group) ? $"{group} - {title}" : title,
                Url = url,
                UsernameOrEmail = username,
                PrimarySecret = password,
                Subtitle = !string.IsNullOrEmpty(username) ? username : url,
                Notes = notes,
                SourceFile = Path.GetFileName(filePath),
                IsValid = true
            };
            result.Items.Add(item);
        }

        return result;
    }
}
