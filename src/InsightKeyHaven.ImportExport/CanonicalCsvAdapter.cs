using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class CanonicalCsvAdapter : IImportAdapter
{
    public string AdapterId => "canonical_csv";
    public string DisplayNameAr => "ملف CSV القياسي (Insight KeyHaven)";

    public bool CanHandle(FileDetectionResult detection)
    {
        ArgumentNullException.ThrowIfNull(detection);
        return string.Equals(detection.DetectedAdapterId, AdapterId, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(detection);

        var encoding = detection.Encoding ?? FileEncodingDetector.DetectEncoding(filePath);
        string text = await File.ReadAllTextAsync(filePath, encoding, ct);

        return ParseText(text, Path.GetFullPath(filePath));
    }

    public static AdapterParseResult ParseText(string text, string sourceFile)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new AdapterParseResult { AdapterId = "canonical_csv", SourceFile = sourceFile };
        var dataRows = CsvReaderService.ParseAndValidateCanonicalCsv(text);
        if (dataRows.Count == 0) return result;

        var websiteParents = new Dictionary<string, ImportItem>(StringComparer.OrdinalIgnoreCase);
        var appParents = new Dictionary<string, ImportItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in dataRows)
        {
            var item = new ImportItem
            {
                SourceFile = result.SourceFile,
                SourceLine = row.RowIndex,
                Email = row.Email ?? "", Username = row.Username ?? "", AccountId = row.AccountId ?? "", CustomerId = row.CustomerId ?? "",
                TotpSecret = row.TotpSecret ?? "", RecoveryCodes = (row.RecoveryCodes ?? "").Split(['\n', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                Serial = row.Serial ?? string.Empty, ActivationCode = row.ActivationCode ?? string.Empty,
                Vendor = row.Vendor ?? string.Empty
            };

            if (!string.IsNullOrWhiteSpace(row.SourceRecord) && Guid.TryParse(row.SourceRecord, out var parsedGuid))
            {
                item.TempId = parsedGuid;
            }

            var type = (row.RecordType ?? string.Empty).Trim().ToUpperInvariant();
            switch (type)
            {
                case "WEBSITE":
                    item.ItemType = ImportItemType.Website;
                    item.DisplayTitle = !string.IsNullOrWhiteSpace(row.WebsiteName) ? row.WebsiteName : row.Label;
                    item.Url = row.WebsiteUrl ?? string.Empty;
                    item.Notes = row.Notes ?? string.Empty;
                    item.Subtitle = item.Url;
                    item.IsValid = !string.IsNullOrWhiteSpace(item.DisplayTitle);
                    if (!item.IsValid) item.ValidationError = "اسم الموقع مطلوب";

                    if (!string.IsNullOrWhiteSpace(row.SourceRecord)) websiteParents[row.SourceRecord] = item;
                    if (!string.IsNullOrWhiteSpace(row.GroupId)) websiteParents[row.GroupId] = item;
                    if (!string.IsNullOrWhiteSpace(item.DisplayTitle)) websiteParents[item.DisplayTitle] = item;
                    if (!string.IsNullOrWhiteSpace(row.WebsiteName)) websiteParents[row.WebsiteName] = item;
                    result.Items.Add(item);
                    break;

                case "WEBSITELOGIN":
                    item.ItemType = ImportItemType.WebsiteLogin;
                    var parentKey = !string.IsNullOrWhiteSpace(row.ParentId) ? row.ParentId : (!string.IsNullOrWhiteSpace(row.GroupId) ? row.GroupId : row.WebsiteName);
                    item.ParentName = !string.IsNullOrWhiteSpace(row.WebsiteName) ? row.WebsiteName : parentKey;
                    item.DisplayTitle = !string.IsNullOrWhiteSpace(row.LoginLabel) ? row.LoginLabel : (row.Username ?? row.Email ?? "حساب موقع");
                    item.UsernameOrEmail = !string.IsNullOrWhiteSpace(row.Username) ? row.Username : (row.Email ?? string.Empty);
                    item.PrimarySecret = row.Password ?? string.Empty;
                    item.Subtitle = item.UsernameOrEmail;
                    item.Notes = row.Notes ?? string.Empty;
                    item.Url = row.WebsiteUrl ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(parentKey) && websiteParents.TryGetValue(parentKey, out var pSite))
                    {
                        item.ParentTempId = pSite.TempId;
                        item.ParentName = pSite.DisplayTitle;
                        item.IsValid = true;
                    }
                    else
                    {
                        // Orphan login: Never fabricate a fake Website! Route to NeedsReview.
                        item.ParentTempId = null;
                        item.NeedsReview = true;
                        item.ReviewReason = "Missing Website Parent";
                        item.IsValid = false;
                        item.ValidationError = "Missing Website Parent";
                    }
                    result.Items.Add(item);
                    break;

                case "APPLICATION":
                    item.ItemType = ImportItemType.Application;
                    item.DisplayTitle = !string.IsNullOrWhiteSpace(row.AppName) ? row.AppName : row.Label;
                    item.Subtitle = row.Vendor ?? string.Empty;
                    item.Url = row.DownloadUrl ?? string.Empty;
                    item.Notes = row.Notes ?? string.Empty;
                    item.IsValid = !string.IsNullOrWhiteSpace(item.DisplayTitle);
                    if (!item.IsValid) item.ValidationError = "اسم التطبيق مطلوب";

                    if (!string.IsNullOrWhiteSpace(row.SourceRecord)) appParents[row.SourceRecord] = item;
                    if (!string.IsNullOrWhiteSpace(row.GroupId)) appParents[row.GroupId] = item;
                    if (!string.IsNullOrWhiteSpace(item.DisplayTitle)) appParents[item.DisplayTitle] = item;
                    if (!string.IsNullOrWhiteSpace(row.AppName)) appParents[row.AppName] = item;
                    result.Items.Add(item);
                    break;

                case "APPACCOUNT":
                    item.ItemType = ImportItemType.AppAccount;
                    var appKey = !string.IsNullOrWhiteSpace(row.ParentId) ? row.ParentId : (!string.IsNullOrWhiteSpace(row.GroupId) ? row.GroupId : row.AppName);
                    item.ParentName = !string.IsNullOrWhiteSpace(row.AppName) ? row.AppName : appKey;
                    item.DisplayTitle = !string.IsNullOrWhiteSpace(row.LoginLabel) ? row.LoginLabel : (row.Username ?? row.Email ?? "حساب تطبيق");
                    item.UsernameOrEmail = !string.IsNullOrWhiteSpace(row.Username) ? row.Username : (row.Email ?? string.Empty);
                    item.PrimarySecret = row.Password ?? string.Empty;
                    item.Subtitle = item.UsernameOrEmail;
                    item.Notes = row.Notes ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(appKey) && appParents.TryGetValue(appKey, out var pApp))
                    {
                        item.ParentTempId = pApp.TempId;
                        item.ParentName = pApp.DisplayTitle;
                        item.IsValid = true;
                    }
                    else
                    {
                        // Orphan account: Never fabricate a fake App! Route to NeedsReview.
                        item.ParentTempId = null;
                        item.NeedsReview = true;
                        item.ReviewReason = "Missing Application Parent";
                        item.IsValid = false;
                        item.ValidationError = "Missing Application Parent";
                    }
                    result.Items.Add(item);
                    break;

                case "LICENSE":
                case "APPSERIAL":
                    item.ItemType = ImportItemType.LicenseEntry;
                    var licAppKey = !string.IsNullOrWhiteSpace(row.ParentId) ? row.ParentId : (!string.IsNullOrWhiteSpace(row.GroupId) ? row.GroupId : row.AppName);
                    item.ParentName = !string.IsNullOrWhiteSpace(row.AppName) ? row.AppName : licAppKey;
                    item.PrimarySecret = !string.IsNullOrWhiteSpace(row.Serial) ? row.Serial : (row.ActivationCode ?? string.Empty);
                    item.LicenseType = !string.IsNullOrWhiteSpace(row.LicenseType) ? row.LicenseType : "Giveaway";
                    item.RegisteredEmail = row.Email;
                    item.UsernameOrEmail = !string.IsNullOrWhiteSpace(row.Email) ? row.Email : (row.Username ?? string.Empty);
                    item.Version = row.Version;
                    item.Edition = row.Edition;
                    item.DisplayTitle = $"ترخيص {item.LicenseType}";
                    item.Subtitle = item.PrimarySecret;
                    item.Notes = row.Notes ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(licAppKey) && appParents.TryGetValue(licAppKey, out var pLicApp))
                    {
                        item.ParentTempId = pLicApp.TempId;
                        item.ParentName = pLicApp.DisplayTitle;
                        item.IsValid = true;
                    }
                    else
                    {
                        // Orphan license: Never fabricate a fake App! Route to NeedsReview.
                        item.ParentTempId = null;
                        item.NeedsReview = true;
                        item.ReviewReason = "Missing Application Parent";
                        item.IsValid = false;
                        item.ValidationError = "Missing Application Parent";
                    }
                    result.Items.Add(item);
                    break;

                case "APPSECRET":
                    item.ItemType = ImportItemType.AppSecret;
                    var secAppKey = !string.IsNullOrWhiteSpace(row.ParentId) ? row.ParentId : (!string.IsNullOrWhiteSpace(row.GroupId) ? row.GroupId : row.AppName);
                    item.ParentName = !string.IsNullOrWhiteSpace(row.AppName) ? row.AppName : secAppKey;
                    item.DisplayTitle = !string.IsNullOrWhiteSpace(row.Label) ? row.Label : "سر تطبيق";
                    item.PrimarySecret = !string.IsNullOrWhiteSpace(row.SecretValue) ? row.SecretValue : (row.Password ?? string.Empty);
                    item.Subtitle = !string.IsNullOrWhiteSpace(row.SecretType) ? row.SecretType : "AppSecret";
                    item.Notes = row.Notes ?? string.Empty;

                    if (!string.IsNullOrWhiteSpace(secAppKey) && appParents.TryGetValue(secAppKey, out var pSecApp))
                    {
                        item.ParentTempId = pSecApp.TempId;
                        item.ParentName = pSecApp.DisplayTitle;
                        item.IsValid = true;
                    }
                    else
                    {
                        item.ParentTempId = null;
                        item.NeedsReview = true;
                        item.ReviewReason = "Missing Application Parent";
                        item.IsValid = false;
                        item.ValidationError = "Missing Application Parent";
                    }
                    result.Items.Add(item);
                    break;

                case "NEEDSREVIEW":
                case "REVIEW":
                    item.NeedsReview = true;
                    item.IsValid = false;
                    item.DisplayTitle = !string.IsNullOrWhiteSpace(row.Label) ? row.Label : (!string.IsNullOrWhiteSpace(row.Username) ? row.Username : (!string.IsNullOrWhiteSpace(row.Email) ? row.Email : "سجل للمراجعة"));
                    item.ReviewReason = !string.IsNullOrWhiteSpace(row.Notes) ? row.Notes : "Unresolved Parent Relationship";
                    item.ValidationError = item.ReviewReason;
                    item.Notes = row.Notes ?? string.Empty;
                    item.PrimarySecret = !string.IsNullOrWhiteSpace(row.Password) ? row.Password : (!string.IsNullOrWhiteSpace(row.Serial) ? row.Serial : (row.SecretValue ?? string.Empty));
                    item.UsernameOrEmail = !string.IsNullOrWhiteSpace(row.Username) ? row.Username : (row.Email ?? string.Empty);

                    if (!string.IsNullOrEmpty(row.Serial) || !string.IsNullOrEmpty(row.ActivationCode) || (row.Notes != null && row.Notes.Contains("License", StringComparison.OrdinalIgnoreCase)))
                    {
                        item.ItemType = ImportItemType.LicenseEntry;
                    }
                    else if (!string.IsNullOrEmpty(row.Password) || !string.IsNullOrEmpty(row.Username) || !string.IsNullOrEmpty(row.Email))
                    {
                        item.ItemType = (row.Notes != null && row.Notes.Contains("Application", StringComparison.OrdinalIgnoreCase)) ? ImportItemType.AppAccount : ImportItemType.WebsiteLogin;
                    }
                    else
                    {
                        item.ItemType = ImportItemType.WebsiteLogin;
                    }
                    result.Items.Add(item);
                    break;

                case "SECURENOTE":
                    item.ItemType = ImportItemType.SecureNote;
                    item.DisplayTitle = !string.IsNullOrWhiteSpace(row.Label) ? row.Label : "ملاحظة آمنة";
                    item.PrimarySecret = row.SecretValue ?? string.Empty;
                    item.Subtitle = row.SecretType ?? "Note";
                    item.Notes = row.Notes ?? string.Empty;
                    item.IsValid = !string.IsNullOrWhiteSpace(item.DisplayTitle);
                    result.Items.Add(item);
                    break;

                case "DOCUMENT":
                    item.ItemType = ImportItemType.SecureNote;
                    item.DisplayTitle = !string.IsNullOrWhiteSpace(row.DocumentTitle) ? row.DocumentTitle : row.Label;
                    item.Subtitle = row.DocumentType ?? "Document";
                    item.Notes = row.Notes ?? string.Empty;
                    item.IsValid = !string.IsNullOrWhiteSpace(item.DisplayTitle);
                    result.Items.Add(item);
                    break;

                default:
                    item.ItemType = ImportItemType.WebsiteLogin;
                    item.DisplayTitle = row.Label;
                    item.IsValid = false;
                    item.ValidationError = "نوع سجل غير مدعوم";
                    result.Items.Add(item);
                    break;
            }
        }

        return result;
    }
}