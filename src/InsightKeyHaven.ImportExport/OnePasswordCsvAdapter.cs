using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class OnePasswordCsvAdapter : IImportAdapter
{
    public string AdapterId => "onepassword_csv";
    public string DisplayNameAr => "تصدير 1Password (CSV)";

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
        int titleIdx = header.IndexOf("title");
        if (titleIdx == -1) titleIdx = header.IndexOf("name");
        int urlIdx = header.IndexOf("url");
        if (urlIdx == -1) urlIdx = header.IndexOf("website");
        int userIdx = header.IndexOf("username");
        if (userIdx == -1) userIdx = header.IndexOf("user");
        int passIdx = header.IndexOf("password");
        int notesIdx = header.IndexOf("notes");
        if (notesIdx == -1) notesIdx = header.IndexOf("notesplain");
        int otpIdx = header.IndexOf("otp");
        if (otpIdx == -1) otpIdx = header.IndexOf("one-time password");

        for (int i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.Count == 0 || row.All(string.IsNullOrWhiteSpace)) continue;

            string title = titleIdx >= 0 && titleIdx < row.Count ? row[titleIdx].Trim() : string.Empty;
            string url = urlIdx >= 0 && urlIdx < row.Count ? row[urlIdx].Trim() : string.Empty;
            string username = userIdx >= 0 && userIdx < row.Count ? row[userIdx].Trim() : string.Empty;
            string password = passIdx >= 0 && passIdx < row.Count ? row[passIdx] : string.Empty;
            string notes = notesIdx >= 0 && notesIdx < row.Count ? row[notesIdx].Trim() : string.Empty;
            string otp = otpIdx >= 0 && otpIdx < row.Count ? row[otpIdx].Trim() : string.Empty;

            if (string.IsNullOrEmpty(title)) title = !string.IsNullOrEmpty(url) ? url : "حساب 1Password";

            var item = new ImportItem
            {
                ItemType = ImportItemType.WebsiteLogin,
                DisplayTitle = title,
                ParentName = title,
                Url = url,
                UsernameOrEmail = username,
                PrimarySecret = password,
                Subtitle = !string.IsNullOrEmpty(username) ? username : url,
                Notes = string.IsNullOrEmpty(otp) ? notes : $"{notes}\nOTP: {otp}".Trim(),
                SourceFile = Path.GetFileName(filePath),
                IsValid = true
            };
            result.Items.Add(item);
        }

        return result;
    }
}
