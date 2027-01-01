using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.ImportExport;

public enum ExportFormat
{
    Xlsx,
    CanonicalCsv,
    Json,
    Xml,
    Html,
    Txt
}

public sealed record VaultExportData(
    IReadOnlyList<Website> Websites,
    IReadOnlyList<WebsiteLogin> Logins,
    IReadOnlyList<AppRecord> Apps,
    IReadOnlyList<AppAccount> AppAccounts,
    IReadOnlyList<AppVersion> AppVersions,
    IReadOnlyList<LicenseEntry> Licenses,
    IReadOnlyList<SecureNote> Notes,
    IReadOnlyList<VaultDocument> Documents,
    IReadOnlyList<AppSecret>? AppSecrets = null
);

public static class VaultExportService
{
    private static readonly JsonSerializerOptions JsonIndentedOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static Task<byte[]> ExportAsync(
        VaultExportData data,
        ExportFormat format,
        bool includeSensitive = false,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        ct.ThrowIfCancellationRequested();

        byte[] result = format switch
        {
            ExportFormat.Xlsx => CleanupWorkbookBuilder.BuildWorkbook(
                data.Websites, data.Logins, data.Apps, data.AppAccounts,
                data.AppVersions, data.Licenses, data.Notes, data.Documents,
                null, includeSensitive, data.AppSecrets),
            ExportFormat.CanonicalCsv => Encoding.UTF8.GetBytes(BuildCanonicalCsv(data, includeSensitive)),
            ExportFormat.Json => Encoding.UTF8.GetBytes(BuildHierarchicalJson(data, includeSensitive)),
            ExportFormat.Xml => Encoding.UTF8.GetBytes(BuildHierarchicalXml(data, includeSensitive)),
            ExportFormat.Html => Encoding.UTF8.GetBytes(BuildOfflineHtmlReport(data, includeSensitive)),
            ExportFormat.Txt => Encoding.UTF8.GetBytes(BuildFormattedText(data, includeSensitive)),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "صيغة التصدير غير مدعومة.")
        };

        return Task.FromResult(result);
    }

    public static async Task ExportToFileAsync(
        string destinationFilePath,
        ExportFormat format,
        VaultExportData data,
        bool includeSensitive = false,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFilePath);
        ArgumentNullException.ThrowIfNull(data);

        string dir = Path.GetDirectoryName(destinationFilePath)!;
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        byte[] bytes = await ExportAsync(data, format, includeSensitive, ct);
        await File.WriteAllBytesAsync(destinationFilePath, bytes, ct);
    }

    private static string[] CreateEmptyRow()
    {
        var row = new string[CanonicalCsvSchema.Headers.Count];
        for (int i = 0; i < row.Length; i++) row[i] = string.Empty;
        return row;
    }

    public static string BuildCanonicalCsv(VaultExportData data, bool includeSensitive)
    {
        var sb = new StringBuilder();
        // 52 canonical headers
        sb.AppendLine(string.Join(",", CanonicalCsvSchema.Headers));

        // 1. Websites (Parent rows)
        var webMap = new Dictionary<string, Website>(StringComparer.OrdinalIgnoreCase);
        foreach (var w in data.Websites)
        {
            webMap[w.Id] = w;
            var row = CreateEmptyRow();
            row[0] = "Website";
            row[1] = string.Empty;
            row[2] = string.Empty;
            row[3] = w.Name ?? string.Empty;
            row[4] = w.Name ?? string.Empty;
            row[5] = w.PrimaryUrl ?? string.Empty;
            row[6] = string.Join(";", w.AdditionalUrls ?? Array.Empty<string>());
            row[45] = w.Notes ?? string.Empty;
            row[46] = string.Join(";", w.Tags ?? Array.Empty<string>());
            row[47] = w.IsFavorite ? "true" : "false";
            row[48] = "InsightKeyHaven";
            row[50] = w.Id;
            sb.AppendLine(FormatCsvRow(row));
        }

        // 2. Applications (Parent rows)
        var appMap = new Dictionary<string, AppRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in data.Apps)
        {
            appMap[a.Id] = a;
            var row = CreateEmptyRow();
            row[0] = "Application";
            row[1] = string.Empty;
            row[2] = string.Empty;
            row[3] = a.Name ?? string.Empty;
            row[14] = a.Name ?? string.Empty;
            row[15] = a.Vendor ?? string.Empty;
            row[16] = a.ProductCode ?? string.Empty;
            row[19] = a.Category ?? string.Empty;
            row[20] = a.DownloadUrl ?? string.Empty;
            row[21] = a.ExecutablePath ?? string.Empty;
            row[22] = a.InstallPath ?? string.Empty;
            row[45] = a.Notes ?? string.Empty;
            row[46] = string.Join(";", a.Tags ?? Array.Empty<string>());
            row[47] = a.IsFavorite ? "true" : "false";
            row[48] = "InsightKeyHaven";
            row[50] = a.Id;
            sb.AppendLine(FormatCsvRow(row));
        }

        // 3. Website Logins (Child rows - Linked vs NeedsReview)
        foreach (var login in data.Logins)
        {
            Website? site = null;
            bool hasParent = !string.IsNullOrWhiteSpace(login.WebsiteId) && webMap.TryGetValue(login.WebsiteId, out site);
            string pass = includeSensitive ? (login.Password ?? string.Empty) : StrictImportValidator.MaskSecret(login.Password);
            string totp = includeSensitive ? (login.TotpSecret ?? string.Empty) : StrictImportValidator.MaskSecret(login.TotpSecret);

            var row = CreateEmptyRow();
            if (hasParent && site != null)
            {
                row[0] = "WebsiteLogin";
                row[1] = string.Empty;
                row[2] = site.Id; // Strictly references exported Website
                row[3] = login.Label ?? string.Empty;
                row[4] = site.Name ?? string.Empty;
                row[5] = site.PrimaryUrl ?? string.Empty;
                row[7] = login.Label ?? string.Empty;
                row[8] = login.Username ?? string.Empty;
                row[9] = login.Email ?? string.Empty;
                row[10] = pass;
                row[11] = login.AccountId ?? string.Empty;
                row[12] = totp;
                row[13] = string.Join(";", login.RecoveryCodes ?? Array.Empty<string>());
                row[45] = login.Notes ?? string.Empty;
                row[47] = login.IsFavorite ? "true" : "false";
                row[48] = "InsightKeyHaven";
                row[50] = login.Id;
            }
            else
            {
                // Orphan record: routed to NeedsReview without fabricating a fake parent!
                row[0] = "NeedsReview";
                row[1] = string.Empty;
                row[2] = login.WebsiteId ?? string.Empty; // Preserve unresolved parent ID
                row[3] = !string.IsNullOrWhiteSpace(login.Label) ? login.Label : (login.Username ?? login.Email ?? "حساب موقع غير مرتبط");
                row[4] = string.Empty;
                row[5] = string.Empty;
                row[7] = login.Label ?? string.Empty;
                row[8] = login.Username ?? string.Empty;
                row[9] = login.Email ?? string.Empty;
                row[10] = pass;
                row[11] = login.AccountId ?? string.Empty;
                row[12] = totp;
                row[13] = string.Join(";", login.RecoveryCodes ?? Array.Empty<string>());
                row[45] = "Missing Website Parent";
                row[47] = login.IsFavorite ? "true" : "false";
                row[48] = "InsightKeyHaven";
                row[50] = login.Id;
                row[51] = JsonSerializer.Serialize(new { Reason = "Missing Website Parent", OriginalType = "WebsiteLogin", UnresolvedParentId = login.WebsiteId });
            }
            sb.AppendLine(FormatCsvRow(row));
        }

        // 4. App Accounts (Child rows - Linked vs NeedsReview)
        foreach (var acc in data.AppAccounts)
        {
            AppRecord? app = null;
            bool hasParent = !string.IsNullOrWhiteSpace(acc.ApplicationId) && appMap.TryGetValue(acc.ApplicationId, out app);
            string pass = includeSensitive ? (acc.Password ?? string.Empty) : StrictImportValidator.MaskSecret(acc.Password);
            string totp = includeSensitive ? (acc.TotpSecret ?? string.Empty) : StrictImportValidator.MaskSecret(acc.TotpSecret);

            var row = CreateEmptyRow();
            if (hasParent && app != null)
            {
                row[0] = "AppAccount";
                row[1] = string.Empty;
                row[2] = app.Id; // Strictly references exported Application
                row[3] = acc.Label ?? string.Empty;
                row[7] = acc.Label ?? string.Empty;
                row[8] = acc.Username ?? string.Empty;
                row[9] = acc.Email ?? string.Empty;
                row[10] = pass;
                row[11] = acc.AccountId ?? string.Empty;
                row[12] = totp;
                row[13] = string.Join(";", acc.RecoveryCodes ?? Array.Empty<string>());
                row[14] = app.Name ?? string.Empty;
                row[15] = app.Vendor ?? string.Empty;
                row[29] = acc.CustomerId ?? string.Empty;
                row[45] = acc.Notes ?? string.Empty;
                row[48] = "InsightKeyHaven";
                row[50] = acc.Id;
            }
            else
            {
                // Orphan record: routed to NeedsReview without fabricating a fake parent!
                row[0] = "NeedsReview";
                row[1] = string.Empty;
                row[2] = acc.ApplicationId ?? string.Empty;
                row[3] = !string.IsNullOrWhiteSpace(acc.Label) ? acc.Label : (acc.Username ?? acc.Email ?? "حساب تطبيق غير مرتبط");
                row[7] = acc.Label ?? string.Empty;
                row[8] = acc.Username ?? string.Empty;
                row[9] = acc.Email ?? string.Empty;
                row[10] = pass;
                row[11] = acc.AccountId ?? string.Empty;
                row[12] = totp;
                row[13] = string.Join(";", acc.RecoveryCodes ?? Array.Empty<string>());
                row[14] = string.Empty;
                row[29] = acc.CustomerId ?? string.Empty;
                row[45] = "Missing Application Parent";
                row[48] = "InsightKeyHaven";
                row[50] = acc.Id;
                row[51] = JsonSerializer.Serialize(new { Reason = "Missing Application Parent", OriginalType = "AppAccount", UnresolvedParentId = acc.ApplicationId });
            }
            sb.AppendLine(FormatCsvRow(row));
        }

        // 5. Licenses (Child rows - Linked vs NeedsReview)
        foreach (var lic in data.Licenses)
        {
            AppRecord? app = null;
            bool hasParent = !string.IsNullOrWhiteSpace(lic.ApplicationId) && appMap.TryGetValue(lic.ApplicationId, out app);
            string serial = includeSensitive ? (lic.Serial ?? string.Empty) : StrictImportValidator.MaskSecret(lic.Serial);
            string act = includeSensitive ? (lic.ActivationCode ?? string.Empty) : StrictImportValidator.MaskSecret(lic.ActivationCode);

            var row = CreateEmptyRow();
            if (hasParent && app != null)
            {
                row[0] = "License";
                row[1] = string.Empty;
                row[2] = app.Id; // Strictly references exported Application
                row[3] = lic.LicenseType ?? "License";
                row[9] = lic.RegisteredEmail ?? string.Empty;
                row[14] = app.Name ?? string.Empty;
                row[15] = app.Vendor ?? string.Empty;
                row[16] = app.ProductCode ?? string.Empty;
                row[17] = lic.Version ?? string.Empty;
                row[18] = lic.Edition ?? string.Empty;
                row[19] = app.Category ?? string.Empty;
                row[20] = app.DownloadUrl ?? string.Empty;
                row[21] = app.ExecutablePath ?? string.Empty;
                row[22] = app.InstallPath ?? string.Empty;
                row[23] = serial;
                row[24] = act;
                row[25] = lic.LicenseType ?? string.Empty;
                row[26] = lic.Status.ToString();
                row[27] = lic.AssignedDevice ?? string.Empty;
                row[28] = lic.AssignedUser ?? string.Empty;
                row[29] = lic.CustomerId ?? string.Empty;
                row[30] = lic.OrderNumber ?? string.Empty;
                row[31] = lic.InvoiceNumber ?? string.Empty;
                row[32] = lic.Seats.ToString(CultureInfo.InvariantCulture);
                row[33] = lic.ActivationCount.ToString(CultureInfo.InvariantCulture);
                row[34] = lic.ActivationLimit.ToString(CultureInfo.InvariantCulture);
                row[35] = lic.PurchaseDate?.ToString("O") ?? string.Empty;
                row[36] = lic.ActivationDate?.ToString("O") ?? string.Empty;
                row[37] = lic.ExpiryDate?.ToString("O") ?? string.Empty;
                row[45] = lic.Notes ?? string.Empty;
                row[46] = string.Join(";", app.Tags ?? Array.Empty<string>());
                row[47] = "false";
                row[48] = "InsightKeyHaven";
                row[50] = lic.Id;
            }
            else
            {
                // Orphan record: routed to NeedsReview without fabricating a fake parent!
                row[0] = "NeedsReview";
                row[1] = string.Empty;
                row[2] = lic.ApplicationId ?? string.Empty;
                row[3] = !string.IsNullOrWhiteSpace(lic.LicenseType) ? lic.LicenseType : "ترخيص غير مرتبط";
                row[9] = lic.RegisteredEmail ?? string.Empty;
                row[14] = string.Empty;
                row[15] = string.Empty;
                row[17] = lic.Version ?? string.Empty;
                row[18] = lic.Edition ?? string.Empty;
                row[23] = serial;
                row[24] = act;
                row[25] = lic.LicenseType ?? string.Empty;
                row[26] = lic.Status.ToString();
                row[27] = lic.AssignedDevice ?? string.Empty;
                row[28] = lic.AssignedUser ?? string.Empty;
                row[29] = lic.CustomerId ?? string.Empty;
                row[30] = lic.OrderNumber ?? string.Empty;
                row[31] = lic.InvoiceNumber ?? string.Empty;
                row[32] = lic.Seats.ToString(CultureInfo.InvariantCulture);
                row[33] = lic.ActivationCount.ToString(CultureInfo.InvariantCulture);
                row[34] = lic.ActivationLimit.ToString(CultureInfo.InvariantCulture);
                row[35] = lic.PurchaseDate?.ToString("O") ?? string.Empty;
                row[36] = lic.ActivationDate?.ToString("O") ?? string.Empty;
                row[37] = lic.ExpiryDate?.ToString("O") ?? string.Empty;
                row[45] = "Missing Application Parent";
                row[48] = "InsightKeyHaven";
                row[50] = lic.Id;
                row[51] = JsonSerializer.Serialize(new { Reason = "Missing Application Parent", OriginalType = "License", UnresolvedParentId = lic.ApplicationId });
            }
            sb.AppendLine(FormatCsvRow(row));
        }

        // 6. App Secrets (Child rows - Linked vs NeedsReview)
        if (data.AppSecrets != null)
        {
            foreach (var sec in data.AppSecrets)
            {
                AppRecord? app = null;
                bool hasParent = !string.IsNullOrWhiteSpace(sec.ApplicationId) && appMap.TryGetValue(sec.ApplicationId, out app);
                string secVal = includeSensitive ? (sec.SecretValue ?? string.Empty) : StrictImportValidator.MaskSecret(sec.SecretValue);

                var row = CreateEmptyRow();
                if (hasParent && app != null)
                {
                    row[0] = "AppSecret";
                    row[1] = string.Empty;
                    row[2] = app.Id;
                    row[3] = sec.Label ?? string.Empty;
                    row[14] = app.Name ?? string.Empty;
                    row[15] = app.Vendor ?? string.Empty;
                    row[38] = sec.SecretType ?? "AppSecret";
                    row[39] = secVal;
                    row[45] = sec.Notes ?? string.Empty;
                    row[48] = "InsightKeyHaven";
                    row[50] = sec.Id;
                }
                else
                {
                    row[0] = "NeedsReview";
                    row[1] = string.Empty;
                    row[2] = sec.ApplicationId ?? string.Empty;
                    row[3] = sec.Label ?? "سر تطبيق غير مرتبط";
                    row[38] = sec.SecretType ?? "AppSecret";
                    row[39] = secVal;
                    row[45] = "Missing Application Parent";
                    row[48] = "InsightKeyHaven";
                    row[50] = sec.Id;
                    row[51] = JsonSerializer.Serialize(new { Reason = "Missing Application Parent", OriginalType = "AppSecret", UnresolvedParentId = sec.ApplicationId });
                }
                sb.AppendLine(FormatCsvRow(row));
            }
        }

        // 7. Secure Notes
        foreach (var note in data.Notes)
        {
            string content = includeSensitive ? (note.SecretValue ?? string.Empty) : StrictImportValidator.MaskSecret(note.SecretValue);
            var row = CreateEmptyRow();
            row[0] = "SecureNote";
            row[1] = string.Empty;
            row[2] = string.Empty;
            row[3] = note.Title ?? string.Empty;
            row[38] = note.SecretType ?? "Note";
            row[39] = content;
            row[40] = note.Environment ?? string.Empty;
            row[45] = note.Notes ?? string.Empty;
            row[46] = string.Join(";", note.Tags ?? Array.Empty<string>());
            row[47] = note.IsFavorite ? "true" : "false";
            row[48] = "InsightKeyHaven";
            row[50] = note.Id;
            sb.AppendLine(FormatCsvRow(row));
        }

        // 8. Documents
        foreach (var doc in data.Documents)
        {
            var row = CreateEmptyRow();
            row[0] = "Document";
            row[1] = string.Empty;
            row[2] = string.Empty;
            row[3] = doc.Title ?? string.Empty;
            row[41] = doc.Title ?? string.Empty;
            row[42] = doc.FileName ?? string.Empty;
            row[43] = doc.FileExtension ?? string.Empty;
            row[45] = doc.Notes ?? string.Empty;
            row[47] = doc.IsFavorite ? "true" : "false";
            row[48] = "InsightKeyHaven";
            row[50] = doc.Id;
            sb.AppendLine(FormatCsvRow(row));
        }

        return sb.ToString();
    }

    private static string FormatCsvRow(string[] columns)
    {
        var escaped = new string[columns.Length];
        for (int i = 0; i < columns.Length; i++)
        {
            string val = columns[i] ?? string.Empty;
            // Formula injection defense (Mandatory Correction 11)
            val = CleanupWorkbookBuilder.SanitizeForSpreadsheet(val);
            if (val.Contains(',') || val.Contains('"') || val.Contains('\n') || val.Contains('\r'))
            {
                val = "\"" + val.Replace("\"", "\"\"") + "\"";
            }
            escaped[i] = val;
        }
        return string.Join(",", escaped);
    }

    public static string BuildHierarchicalJson(VaultExportData data, bool includeSensitive)
    {
        var webTree = new List<object>();
        foreach (var site in data.Websites)
        {
            var siteLogins = new List<object>();
            foreach (var l in data.Logins)
            {
                if (l.WebsiteId == site.Id)
                {
                    siteLogins.Add(new
                    {
                        l.Id,
                        l.Label,
                        l.Username,
                        l.Email,
                        Password = includeSensitive ? l.Password : StrictImportValidator.MaskSecret(l.Password),
                        l.AccountId,
                        TotpSecret = includeSensitive ? l.TotpSecret : StrictImportValidator.MaskSecret(l.TotpSecret),
                        l.RecoveryCodes,
                        l.Notes,
                        l.IsFavorite
                    });
                }
            }

            webTree.Add(new
            {
                site.Id,
                site.Name,
                site.PrimaryUrl,
                site.AdditionalUrls,
                site.Notes,
                site.Tags,
                site.IsFavorite,
                Logins = siteLogins
            });
        }

        var appTree = new List<object>();
        foreach (var app in data.Apps)
        {
            var accounts = new List<object>();
            foreach (var a in data.AppAccounts)
            {
                if (a.ApplicationId == app.Id)
                {
                    accounts.Add(new
                    {
                        a.Id,
                        a.Label,
                        a.Email,
                        a.Username,
                        Password = includeSensitive ? a.Password : StrictImportValidator.MaskSecret(a.Password),
                        a.CustomerId,
                        a.Notes
                    });
                }
            }

            var versions = new List<object>();
            foreach (var v in data.AppVersions)
            {
                if (v.ApplicationId == app.Id)
                {
                    versions.Add(new
                    {
                        v.Id,
                        v.Version,
                        v.Edition,
                        v.Architecture,
                        v.Notes
                    });
                }
            }

            var lics = new List<object>();
            foreach (var lic in data.Licenses)
            {
                if (lic.ApplicationId == app.Id)
                {
                    lics.Add(new
                    {
                        lic.Id,
                        Serial = includeSensitive ? lic.Serial : StrictImportValidator.MaskSecret(lic.Serial),
                        ActivationCode = includeSensitive ? lic.ActivationCode : StrictImportValidator.MaskSecret(lic.ActivationCode),
                        lic.LicenseType,
                        Status = lic.Status.ToString(),
                        lic.RegisteredEmail,
                        EmailRequirement = lic.EmailRequirement.ToString(),
                        lic.Version,
                        lic.Edition,
                        lic.AssignedUser,
                        lic.AssignedDevice,
                        lic.CustomerId,
                        lic.Seats,
                        lic.Notes
                    });
                }
            }

            var secrets = new List<object>();
            if (data.AppSecrets != null)
            {
                foreach (var sec in data.AppSecrets)
                {
                    if (sec.ApplicationId == app.Id)
                    {
                        secrets.Add(new
                        {
                            sec.Id,
                            sec.Label,
                            sec.SecretType,
                            SecretValue = includeSensitive ? sec.SecretValue : StrictImportValidator.MaskSecret(sec.SecretValue),
                            sec.Notes
                        });
                    }
                }
            }

            appTree.Add(new
            {
                app.Id,
                app.Vendor,
                app.Name,
                app.ProductCode,
                app.Category,
                app.DownloadUrl,
                app.Notes,
                app.Tags,
                app.IsFavorite,
                Accounts = accounts,
                Versions = versions,
                Licenses = lics,
                Secrets = secrets
            });
        }

        var root = new
        {
            ExportedUtc = DateTimeOffset.UtcNow,
            IncludeSensitive = includeSensitive,
            Websites = webTree,
            Applications = appTree,
            Notes = data.Notes,
            Documents = data.Documents
        };

        return JsonSerializer.Serialize(root, JsonIndentedOptions);
    }

    public static string BuildHierarchicalXml(VaultExportData data, bool includeSensitive)
    {
        var root = new XElement("KeyHavenVault",
            new XAttribute("ExportedUtc", DateTimeOffset.UtcNow.ToString("O")),
            new XAttribute("IncludeSensitive", includeSensitive));

        var webElem = new XElement("Websites");
        foreach (var site in data.Websites)
        {
            var sElem = new XElement("Website",
                new XAttribute("Id", site.Id),
                new XElement("Name", site.Name ?? string.Empty),
                new XElement("PrimaryUrl", site.PrimaryUrl ?? string.Empty),
                new XElement("Notes", site.Notes ?? string.Empty));

            var logElem = new XElement("Logins");
            foreach (var l in data.Logins)
            {
                if (l.WebsiteId == site.Id)
                {
                    string pass = includeSensitive ? l.Password : StrictImportValidator.MaskSecret(l.Password);
                    logElem.Add(new XElement("Login",
                        new XAttribute("Id", l.Id),
                        new XElement("Label", l.Label ?? string.Empty),
                        new XElement("Email", l.Email ?? string.Empty),
                        new XElement("Username", l.Username ?? string.Empty),
                        new XElement("Password", pass),
                        new XElement("AccountId", l.AccountId ?? string.Empty),
                        new XElement("Notes", l.Notes ?? string.Empty)));
                }
            }
            sElem.Add(logElem);
            webElem.Add(sElem);
        }
        root.Add(webElem);

        var appElem = new XElement("Applications");
        foreach (var app in data.Apps)
        {
            var aElem = new XElement("Application",
                new XAttribute("Id", app.Id),
                new XElement("Vendor", app.Vendor ?? string.Empty),
                new XElement("Name", app.Name ?? string.Empty),
                new XElement("Category", app.Category ?? string.Empty),
                new XElement("Notes", app.Notes ?? string.Empty));

            var accElem = new XElement("Accounts");
            foreach (var a in data.AppAccounts)
            {
                if (a.ApplicationId == app.Id)
                {
                    string pass = includeSensitive ? a.Password : StrictImportValidator.MaskSecret(a.Password);
                    accElem.Add(new XElement("Account",
                        new XAttribute("Id", a.Id),
                        new XElement("Label", a.Label ?? string.Empty),
                        new XElement("Email", a.Email ?? string.Empty),
                        new XElement("Username", a.Username ?? string.Empty),
                        new XElement("Password", pass),
                        new XElement("CustomerId", a.CustomerId ?? string.Empty),
                        new XElement("Notes", a.Notes ?? string.Empty)));
                }
            }
            aElem.Add(accElem);

            var licElem = new XElement("Licenses");
            foreach (var lic in data.Licenses)
            {
                if (lic.ApplicationId == app.Id)
                {
                    string ser = includeSensitive ? lic.Serial : StrictImportValidator.MaskSecret(lic.Serial);
                    string act = includeSensitive ? lic.ActivationCode : StrictImportValidator.MaskSecret(lic.ActivationCode);
                    licElem.Add(new XElement("License",
                        new XAttribute("Id", lic.Id),
                        new XElement("Serial", ser),
                        new XElement("ActivationCode", act),
                        new XElement("LicenseType", lic.LicenseType ?? string.Empty),
                        new XElement("Status", lic.Status.ToString()),
                        new XElement("RegisteredEmail", lic.RegisteredEmail ?? string.Empty),
                        new XElement("EmailRequirement", lic.EmailRequirement.ToString()),
                        new XElement("Version", lic.Version ?? string.Empty),
                        new XElement("Edition", lic.Edition ?? string.Empty),
                        new XElement("AssignedUser", lic.AssignedUser ?? string.Empty),
                        new XElement("Notes", lic.Notes ?? string.Empty)));
                }
            }
            aElem.Add(licElem);

            if (data.AppSecrets != null)
            {
                var secElem = new XElement("Secrets");
                foreach (var sec in data.AppSecrets)
                {
                    if (sec.ApplicationId == app.Id)
                    {
                        string sVal = includeSensitive ? sec.SecretValue : StrictImportValidator.MaskSecret(sec.SecretValue);
                        secElem.Add(new XElement("Secret",
                            new XAttribute("Id", sec.Id),
                            new XElement("Label", sec.Label ?? string.Empty),
                            new XElement("SecretType", sec.SecretType ?? string.Empty),
                            new XElement("SecretValue", sVal),
                            new XElement("Notes", sec.Notes ?? string.Empty)));
                    }
                }
                aElem.Add(secElem);
            }

            appElem.Add(aElem);
        }
        root.Add(appElem);

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", "yes"), root);
        return doc.ToString();
    }

    public static string BuildOfflineHtmlReport(VaultExportData data, bool includeSensitive)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"ar\" dir=\"rtl\">");
        sb.AppendLine("<head>");
        sb.AppendLine("<meta charset=\"utf-8\">");
        sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        sb.AppendLine("<title>Insight KeyHaven — Offline Vault Report</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body { font-family: Segoe UI, Tahoma, sans-serif; background: #070D1E; color: #E2E8F0; margin: 0; padding: 24px; }");
        sb.AppendLine(".container { max-width: 1100px; margin: 0 auto; }");
        sb.AppendLine(".header { border-bottom: 2px solid #1E3A70; padding-bottom: 16px; margin-bottom: 24px; }");
        sb.AppendLine(".title { font-size: 24px; font-weight: bold; color: #60A5FA; }");
        sb.AppendLine(".warning { background: #261A0C; border: 1px solid #B45309; color: #FDE68A; padding: 12px; border-radius: 8px; margin-bottom: 20px; font-size: 13px; }");
        sb.AppendLine(".card { background: #0C1832; border: 1px solid #1E3156; border-radius: 10px; padding: 18px; margin-bottom: 16px; }");
        sb.AppendLine(".card-title { font-size: 17px; font-weight: bold; color: white; margin-bottom: 10px; }");
        sb.AppendLine("table { width: 100%; border-collapse: collapse; margin-top: 10px; }");
        sb.AppendLine("th, td { text-align: right; padding: 8px 12px; border-bottom: 1px solid #1A2E50; font-size: 13px; }");
        sb.AppendLine("th { background: #102244; color: #93C5FD; }");
        sb.AppendLine(".btn-reveal { background: #1E3A70; color: #93C5FD; border: none; padding: 4px 8px; border-radius: 4px; cursor: pointer; font-size: 11px; }");
        sb.AppendLine(".secret { font-family: Consolas, monospace; direction: ltr; display: inline-block; }");
        sb.AppendLine("@media print { body { background: white; color: black; } .warning, .btn-reveal { display: none; } th { background: #f0f0f0; color: black; } .card { border: 1px solid #ccc; background: white; color: black; } }");
        sb.AppendLine("</style>");
        sb.AppendLine("<script>");
        sb.AppendLine("document.addEventListener('click', function(event) { const button = event.target.closest('button.btn-reveal'); if (!button) return; const revealed = button.dataset.revealed === 'true'; button.previousElementSibling.textContent = revealed ? '••••••••' : button.dataset.secret; button.textContent = revealed ? 'عرض' : 'إخفاء'; button.dataset.revealed = String(!revealed); });");
        sb.AppendLine("</script>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("<div class=\"container\">");
        sb.AppendLine("<div class=\"header\">");
        sb.AppendLine("<div class=\"title\">Insight KeyHaven — التقرير الرقمي المنسق للخزنة</div>");
        sb.AppendLine(CultureInfo.InvariantCulture, $"<div style=\"color: #94A3B8; font-size: 12px; margin-top: 6px;\">تاريخ الإنشاء: {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss UTC} | أوفلاين 100%</div>");
        sb.AppendLine("</div>");

        if (includeSensitive)
        {
            sb.AppendLine("<div class=\"warning\">⚠️ تنبيه أمني هام: هذا الملف يحتوي على كلمات مرور ومفاتيح صريحة (Plaintext). إخفاء كلمات المرور بالزر أدناه هو مظهر واجهة فقط؛ الملف ذاته يحتوي على النصوص الصريحة. احفظه في مكان آمن ولا تشاركه.</div>");
        }

        // Websites section
        sb.AppendLine("<div class=\"card\">");
        sb.AppendLine("<div class=\"card-title\">🌐 المواقع وبيانات الدخول المرتبطة</div>");
        sb.AppendLine("<table><tr><th>الموقع</th><th>الرابط</th><th>الحساب</th><th>البريد / المستخدم</th><th>كلمة المرور</th></tr>");
        foreach (var site in data.Websites)
        {
            var logins = data.Logins.Where(l => l.WebsiteId == site.Id).ToList();
            if (logins.Count == 0)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"<tr><td>{WebUtility.HtmlEncode(site.Name)}</td><td dir=\"ltr\">{WebUtility.HtmlEncode(site.PrimaryUrl)}</td><td colspan=\"3\" style=\"color:#64748B;\">لا توجد حسابات مسجلة</td></tr>");
            }
            else
            {
                foreach (var log in logins)
                {
                    string pass = includeSensitive ? log.Password : StrictImportValidator.MaskSecret(log.Password);
                    string passCell = includeSensitive
                        ? $"<span class=\"secret\">••••••••</span> <button class=\"btn-reveal\" data-secret=\"{WebUtility.HtmlEncode(pass)}\">عرض</button>"
                        : $"<span class=\"secret\">{WebUtility.HtmlEncode(pass)}</span>";

                    sb.AppendLine(CultureInfo.InvariantCulture, $"<tr><td>{WebUtility.HtmlEncode(site.Name)}</td><td dir=\"ltr\">{WebUtility.HtmlEncode(site.PrimaryUrl)}</td><td>{WebUtility.HtmlEncode(log.Label)}</td><td dir=\"ltr\">{WebUtility.HtmlEncode(log.Username ?? log.Email)}</td><td>{passCell}</td></tr>");
                }
            }
        }
        sb.AppendLine("</table></div>");

        // Applications section
        sb.AppendLine("<div class=\"card\">");
        sb.AppendLine("<div class=\"card-title\">💻 التطبيقات والتراخيص والمفاتيح</div>");
        foreach (var app in data.Apps)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"<div style=\"margin-top: 14px; font-weight: bold; color: #93C5FD;\">🔹 {WebUtility.HtmlEncode(app.Vendor)} — {WebUtility.HtmlEncode(app.Name)}</div>");

            // Accounts table
            var accs = data.AppAccounts.Where(a => a.ApplicationId == app.Id).ToList();
            if (accs.Count > 0)
            {
                sb.AppendLine("<div style=\"font-size: 12px; color: #60A5FA; margin-top: 6px;\">حسابات التطبيق:</div>");
                sb.AppendLine("<table><tr><th>الحساب</th><th>البريد / المستخدم</th><th>كلمة المرور</th><th>ملاحظات</th></tr>");
                foreach (var acc in accs)
                {
                    string pass = includeSensitive ? acc.Password : StrictImportValidator.MaskSecret(acc.Password);
                    string passCell = includeSensitive
                        ? $"<span class=\"secret\">••••••••</span> <button class=\"btn-reveal\" data-secret=\"{WebUtility.HtmlEncode(pass)}\">عرض</button>"
                        : $"<span class=\"secret\">{WebUtility.HtmlEncode(pass)}</span>";
                    sb.AppendLine(CultureInfo.InvariantCulture, $"<tr><td>{WebUtility.HtmlEncode(acc.Label)}</td><td dir=\"ltr\">{WebUtility.HtmlEncode(acc.Username ?? acc.Email)}</td><td>{passCell}</td><td>{WebUtility.HtmlEncode(acc.Notes)}</td></tr>");
                }
                sb.AppendLine("</table>");
            }

            // Licenses table
            var lics = data.Licenses.Where(l => l.ApplicationId == app.Id).ToList();
            if (lics.Count > 0)
            {
                sb.AppendLine("<div style=\"font-size: 12px; color: #34D399; margin-top: 6px;\">التراخيص والمفاتيح:</div>");
                sb.AppendLine("<table><tr><th>النوع</th><th>السيريال / المفتاح</th><th>كود التفعيل</th><th>البريد المسجل</th><th>الحالة</th><th>المستخدم</th></tr>");
                foreach (var lic in lics)
                {
                    string s = includeSensitive ? lic.Serial : StrictImportValidator.MaskSecret(lic.Serial);
                    string act = includeSensitive ? lic.ActivationCode : StrictImportValidator.MaskSecret(lic.ActivationCode);
                    sb.AppendLine(CultureInfo.InvariantCulture, $"<tr><td>{WebUtility.HtmlEncode(lic.LicenseType)}</td><td dir=\"ltr\" class=\"secret\">{WebUtility.HtmlEncode(s)}</td><td dir=\"ltr\" class=\"secret\">{WebUtility.HtmlEncode(act)}</td><td dir=\"ltr\">{WebUtility.HtmlEncode(lic.RegisteredEmail)}</td><td>{WebUtility.HtmlEncode(lic.Status.ToString())}</td><td>{WebUtility.HtmlEncode(lic.AssignedUser)}</td></tr>");
                }
                sb.AppendLine("</table>");
            }

            if (accs.Count == 0 && lics.Count == 0)
            {
                sb.AppendLine("<div style=\"color: #64748B; font-size: 12px; margin-top: 4px;\">لا توجد حسابات أو تراخيص مسجلة</div>");
            }
        }
        sb.AppendLine("</div>");

        sb.AppendLine("</div></body></html>");
        return sb.ToString();
    }

    public static string BuildFormattedText(VaultExportData data, bool includeSensitive)
    {
        var sb = new StringBuilder();
        sb.AppendLine("================================================================================");
        sb.AppendLine("INSIGHT KEYHAVEN — VAULT EXPORT REPORT");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Exported: {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss UTC}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Sensitive Values: {(includeSensitive ? "INCLUDED (PLAINTEXT)" : "MASKED")}");
        sb.AppendLine("================================================================================");
        sb.AppendLine();

        sb.AppendLine("--- WEBSITES & LOGINS ---");
        foreach (var site in data.Websites)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"Website: {site.Name}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"URL: {site.PrimaryUrl}");
            var logins = data.Logins.Where(l => l.WebsiteId == site.Id).ToList();
            sb.AppendLine(CultureInfo.InvariantCulture, $"Logins ({logins.Count}):");
            foreach (var log in logins)
            {
                string pass = includeSensitive ? log.Password : StrictImportValidator.MaskSecret(log.Password);
                sb.AppendLine(CultureInfo.InvariantCulture, $"  - Label: {log.Label}");
                sb.AppendLine(CultureInfo.InvariantCulture, $"    Email/User: {log.Username ?? log.Email}");
                sb.AppendLine(CultureInfo.InvariantCulture, $"    Password: {pass}");
                if (!string.IsNullOrEmpty(log.Notes)) sb.AppendLine(CultureInfo.InvariantCulture, $"    Notes: {log.Notes}");
            }
            sb.AppendLine();
        }

        sb.AppendLine("--- APPLICATIONS & LICENSES ---");
        foreach (var app in data.Apps)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"Vendor: {app.Vendor}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"Application: {app.Name}");

            var accs = data.AppAccounts.Where(a => a.ApplicationId == app.Id).ToList();
            if (accs.Count > 0)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"  Accounts ({accs.Count}):");
                foreach (var a in accs)
                {
                    string pass = includeSensitive ? a.Password : StrictImportValidator.MaskSecret(a.Password);
                    sb.AppendLine(CultureInfo.InvariantCulture, $"    - Label: {a.Label} | User: {a.Username ?? a.Email} | Pass: {pass}");
                }
            }

            var lics = data.Licenses.Where(l => l.ApplicationId == app.Id).ToList();
            if (lics.Count > 0)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"  Licenses ({lics.Count}):");
                foreach (var lic in lics)
                {
                    string s = includeSensitive ? lic.Serial : StrictImportValidator.MaskSecret(lic.Serial);
                    string act = includeSensitive ? lic.ActivationCode : StrictImportValidator.MaskSecret(lic.ActivationCode);
                    sb.AppendLine(CultureInfo.InvariantCulture, $"    - Type: {lic.LicenseType} | Status: {lic.Status} | Serial: {s}");
                    if (!string.IsNullOrEmpty(act)) sb.AppendLine(CultureInfo.InvariantCulture, $"      Activation: {act}");
                    if (!string.IsNullOrEmpty(lic.RegisteredEmail)) sb.AppendLine(CultureInfo.InvariantCulture, $"      Registered Email: {lic.RegisteredEmail}");
                    if (!string.IsNullOrEmpty(lic.AssignedUser)) sb.AppendLine(CultureInfo.InvariantCulture, $"      Assigned To: {lic.AssignedUser}");
                }
            }

            if (data.AppSecrets != null)
            {
                var secs = data.AppSecrets.Where(s => s.ApplicationId == app.Id).ToList();
                if (secs.Count > 0)
                {
                    sb.AppendLine(CultureInfo.InvariantCulture, $"  Secrets ({secs.Count}):");
                    foreach (var s in secs)
                    {
                        string sVal = includeSensitive ? s.SecretValue : StrictImportValidator.MaskSecret(s.SecretValue);
                        sb.AppendLine(CultureInfo.InvariantCulture, $"    - {s.Label} ({s.SecretType}): {sVal}");
                    }
                }
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }
}
