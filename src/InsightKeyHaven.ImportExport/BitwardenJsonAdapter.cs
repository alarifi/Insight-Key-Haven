using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class BitwardenJsonAdapter : IImportAdapter
{
    public string AdapterId => "bitwarden_json";
    public string DisplayNameAr => "تصدير Bitwarden (JSON)";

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

        try
        {
            using var stream = File.OpenRead(filePath);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            var root = doc.RootElement;

            if (!root.TryGetProperty("items", out var itemsElement) || itemsElement.ValueKind != JsonValueKind.Array)
            {
                result.Errors.Add("ملف Bitwarden JSON غير متوافق: مصفوفة items مفقودة.");
                return result;
            }

            int index = 0;
            foreach (var itemElem in itemsElement.EnumerateArray())
            {
                index++;
                string name = itemElem.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? string.Empty : string.Empty;
                string notes = itemElem.TryGetProperty("notes", out var notesProp) ? notesProp.GetString() ?? string.Empty : string.Empty;
                int type = itemElem.TryGetProperty("type", out var typeProp) ? typeProp.GetInt32() : 1;

                if (type == 1) // Login
                {
                    string username = string.Empty;
                    string password = string.Empty;
                    string totp = string.Empty;
                    string uri = string.Empty;

                    if (itemElem.TryGetProperty("login", out var loginElem))
                    {
                        if (loginElem.TryGetProperty("username", out var uProp)) username = uProp.GetString() ?? string.Empty;
                        if (loginElem.TryGetProperty("password", out var pProp)) password = pProp.GetString() ?? string.Empty;
                        if (loginElem.TryGetProperty("totp", out var tProp)) totp = tProp.GetString() ?? string.Empty;

                        if (loginElem.TryGetProperty("uris", out var urisElem) && urisElem.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var u in urisElem.EnumerateArray())
                            {
                                if (u.TryGetProperty("uri", out var uriProp))
                                {
                                    uri = uriProp.GetString() ?? string.Empty;
                                    if (!string.IsNullOrEmpty(uri)) break;
                                }
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(name)) name = !string.IsNullOrEmpty(uri) ? uri : "حساب Bitwarden";

                    var importItem = new ImportItem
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
                    result.Items.Add(importItem);
                }
                else // Secure Note or Card/Identity
                {
                    var importItem = new ImportItem
                    {
                        ItemType = ImportItemType.SecureNote,
                        DisplayTitle = !string.IsNullOrEmpty(name) ? name : "ملاحظة Bitwarden",
                        PrimarySecret = notes,
                        Subtitle = "ملاحظة آمنة",
                        Notes = notes,
                        SourceFile = Path.GetFileName(filePath),
                        IsValid = true
                    };
                    result.Items.Add(importItem);
                }
            }
        }
        catch (Exception ex)
        {
            result.Errors.Add($"فشل في قراءة ملف Bitwarden JSON: {ex.Message}");
        }

        return result;
    }
}
