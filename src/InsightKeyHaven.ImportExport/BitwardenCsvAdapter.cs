using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class BitwardenCsvAdapter : IImportAdapter
{
    public string AdapterId => "bitwarden_csv";
    public string DisplayNameAr => "تصدير Bitwarden (CSV)";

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
        int nameIdx = header.IndexOf("name");
        int notesIdx = header.IndexOf("notes");
        int uriIdx = header.IndexOf("login_uri");
        if (uriIdx == -1) uriIdx = header.IndexOf("uri");
        int userIdx = header.IndexOf("login_username");
        if (userIdx == -1) userIdx = header.IndexOf("username");
        int passIdx = header.IndexOf("login_password");
        if (passIdx == -1) passIdx = header.IndexOf("password");
        int totpIdx = header.IndexOf("login_totp");
        if (totpIdx == -1) totpIdx = header.IndexOf("totp");

        for (int i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.Count == 0 || row.All(string.IsNullOrWhiteSpace)) continue;

            string name = nameIdx >= 0 && nameIdx < row.Count ? row[nameIdx].Trim() : string.Empty;
            string notes = notesIdx >= 0 && notesIdx < row.Count ? row[notesIdx].Trim() : string.Empty;
            string uri = uriIdx >= 0 && uriIdx < row.Count ? row[uriIdx].Trim() : string.Empty;
            string username = userIdx >= 0 && userIdx < row.Count ? row[userIdx].Trim() : string.Empty;
            string password = passIdx >= 0 && passIdx < row.Count ? row[passIdx] : string.Empty;
            string totp = totpIdx >= 0 && totpIdx < row.Count ? row[totpIdx].Trim() : string.Empty;

            if (string.IsNullOrEmpty(name)) name = !string.IsNullOrEmpty(uri) ? uri : "حساب Bitwarden";

            var item = new ImportItem
            {
                ItemType = ImportItemType.WebsiteLogin,
                DisplayTitle = name,
                ParentName = name,
                Url = uri,
                UsernameOrEmail = username,
                PrimarySecret = password,
                Subtitle = !string.IsNullOrEmpty(username) ? username : uri,
                Notes = string.IsNullOrEmpty(totp) ? notes : $"{notes}\nTOTP: {totp}".Trim(),
                SourceFile = Path.GetFileName(filePath),
                IsValid = true
            };
            result.Items.Add(item);
        }

        return result;
    }
}
