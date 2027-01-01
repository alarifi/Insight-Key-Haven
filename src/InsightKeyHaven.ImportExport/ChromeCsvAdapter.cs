using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class ChromeCsvAdapter : IImportAdapter
{
    public string AdapterId => "chrome_csv";
    public string DisplayNameAr => "متصفح Google Chrome (CSV)";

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
        int urlIdx = header.IndexOf("url");
        if (urlIdx == -1) urlIdx = header.IndexOf("origin");
        int userIdx = header.IndexOf("username");
        if (userIdx == -1) userIdx = header.IndexOf("user");
        int passIdx = header.IndexOf("password");
        int noteIdx = header.IndexOf("note");

        if (urlIdx == -1 || passIdx == -1)
        {
            result.Errors.Add("ملف غير متوافق: أعمدة url أو password مفقودة");
            return result;
        }

        var websiteCache = new Dictionary<string, ImportItem>(StringComparer.OrdinalIgnoreCase);

        for (int i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.Count == 0 || row.All(string.IsNullOrWhiteSpace)) continue;

            string name = nameIdx >= 0 && nameIdx < row.Count ? row[nameIdx].Trim() : string.Empty;
            string url = urlIdx >= 0 && urlIdx < row.Count ? row[urlIdx].Trim() : string.Empty;
            string user = userIdx >= 0 && userIdx < row.Count ? row[userIdx].Trim() : string.Empty;
            string pass = passIdx >= 0 && passIdx < row.Count ? row[passIdx] : string.Empty;
            string note = noteIdx >= 0 && noteIdx < row.Count ? row[noteIdx].Trim() : string.Empty;

            string domainKey = !string.IsNullOrWhiteSpace(name) ? name : ExtractDomain(url);
            if (string.IsNullOrWhiteSpace(domainKey))
            {
                domainKey = "موقع غير معروف";
            }

            if (!websiteCache.TryGetValue(domainKey, out var websiteParent))
            {
                websiteParent = new ImportItem
                {
                    ItemType = ImportItemType.Website,
                    DisplayTitle = domainKey,
                    Url = !string.IsNullOrWhiteSpace(url) ? url : string.Empty,
                    Subtitle = url,
                    SourceFile = result.SourceFile,
                    IsValid = true
                };
                websiteCache[domainKey] = websiteParent;
                result.Items.Add(websiteParent);
            }

            var loginItem = new ImportItem
            {
                ItemType = ImportItemType.WebsiteLogin,
                ParentTempId = websiteParent.TempId,
                ParentName = websiteParent.DisplayTitle,
                DisplayTitle = !string.IsNullOrWhiteSpace(user) ? user : $"حساب {websiteParent.DisplayTitle}",
                UsernameOrEmail = user,
                PrimarySecret = pass,
                Subtitle = user,
                Url = url,
                Notes = note,
                SourceFile = result.SourceFile,
                IsValid = true
            };

            if (string.IsNullOrWhiteSpace(user) && string.IsNullOrWhiteSpace(pass))
            {
                loginItem.NeedsReview = true;
                loginItem.ReviewReason = "سجل بدون اسم مستخدم أو كلمة مرور";
            }

            result.Items.Add(loginItem);
        }

        return result;
    }

    private static string ExtractDomain(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        try
        {
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }
            var uri = new Uri(url);
            return uri.Host;
        }
        catch
        {
            return url;
        }
    }
}
