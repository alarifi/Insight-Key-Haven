using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.ImportExport;

public enum ImportMode
{
    CleanImport,
    UpdateExisting
}

public sealed record FieldChange(
    string EntityType,
    string RecordId,
    string DisplayTitle,
    string PropertyName,
    string OldValue,
    string NewValue
);

public sealed record RoundTripParseResult(
    List<Website> WebsitesToCreate,
    List<WebsiteLogin> LoginsToCreate,
    List<AppRecord> AppsToCreate,
    List<AppAccount> AccountsToCreate,
    List<AppVersion> VersionsToCreate,
    List<LicenseEntry> LicensesToCreate,
    List<SecureNote> NotesToCreate,
    List<FieldChange> DetectedChanges,
    List<RejectedRecord> RejectedRecords
);

public static class RoundTripImporter
{
    /// <summary>
    /// Reads a Cleanup Workbook (.xlsx) and parses it either for Clean Import or Update with ChangePreview.
    /// Implements Mandatory Correction 4: Never auto-updates without ChangePreview.
    /// </summary>
    public static RoundTripParseResult ParseCleanupWorkbook(
        string xlsxFilePath,
        ImportMode mode,
        IReadOnlyList<Website>? existingWebsites = null,
        IReadOnlyList<WebsiteLogin>? existingLogins = null,
        IReadOnlyList<AppRecord>? existingApps = null,
        IReadOnlyList<LicenseEntry>? existingLicenses = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(xlsxFilePath);
        if (!File.Exists(xlsxFilePath)) throw new FileNotFoundException("Workbook file not found.", xlsxFilePath);

        var result = new RoundTripParseResult(
            new List<Website>(), new List<WebsiteLogin>(), new List<AppRecord>(),
            new List<AppAccount>(), new List<AppVersion>(), new List<LicenseEntry>(),
            new List<SecureNote>(), new List<FieldChange>(), new List<RejectedRecord>());

        var existingWebMap = existingWebsites?.ToDictionary(w => w.Id, StringComparer.OrdinalIgnoreCase) ?? new();
        var existingLoginMap = existingLogins?.ToDictionary(l => l.Id, StringComparer.OrdinalIgnoreCase) ?? new();
        var existingAppMap = existingApps?.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase) ?? new();
        var existingLicMap = existingLicenses?.ToDictionary(lic => lic.Id, StringComparer.OrdinalIgnoreCase) ?? new();

        using var workbook = new XLWorkbook(xlsxFilePath);

        // 1. Read Websites (Sheet 06_Websites)
        var webSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Contains("Website", StringComparison.OrdinalIgnoreCase));
        var webHumanIdToRealId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (webSheet != null)
        {
            var rows = webSheet.RowsUsed().Skip(1);
            int rowIdx = 1;
            foreach (var r in rows)
            {
                rowIdx++;
                string recordId = r.Cell(1).GetString().Trim();
                string humanId = r.Cell(2).GetString().Trim();
                string name = r.Cell(3).GetString().Trim();
                string url = r.Cell(4).GetString().Trim();
                string notes = r.Cell(5).GetString().Trim();
                string tagsStr = r.Cell(6).GetString().Trim();

                var valRes = StrictImportValidator.ValidateWebsite(name, url);
                if (valRes.Status == ImportStatus.Rejected)
                {
                    result.RejectedRecords.Add(new RejectedRecord(
                        rowIdx, Path.GetFileName(xlsxFilePath), CanonicalRecordType.WebsiteLogin,
                        name, url, valRes.Reason ?? "موقع غير صالح", valRes.SuggestedAction ?? "تصحيح بيانات الموقع"));
                    continue;
                }

                string siteId = !string.IsNullOrEmpty(recordId) && mode == ImportMode.UpdateExisting ? recordId : Guid.NewGuid().ToString("N");
                if (!string.IsNullOrEmpty(humanId)) webHumanIdToRealId[humanId] = siteId;
                webHumanIdToRealId[recordId] = siteId;

                if (mode == ImportMode.UpdateExisting && existingWebMap.TryGetValue(recordId, out var existingSite))
                {
                    // Check changes for ChangePreview
                    if (!string.Equals(existingSite.Name, name, StringComparison.Ordinal))
                        result.DetectedChanges.Add(new FieldChange("Website", recordId, name, "Name", existingSite.Name, name));
                    if (!string.Equals(existingSite.PrimaryUrl, url, StringComparison.Ordinal))
                        result.DetectedChanges.Add(new FieldChange("Website", recordId, name, "PrimaryUrl", existingSite.PrimaryUrl, url));
                }
                else
                {
                    var tags = tagsStr.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    result.WebsitesToCreate.Add(new Website(
                        siteId, name, url, Array.Empty<string>(), notes, tags, false,
                        DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null));
                }
            }
        }

        // 2. Read Applications (Sheet 02_Applications)
        var appSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Contains("Application", StringComparison.OrdinalIgnoreCase));
        var appHumanIdToRealId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (appSheet != null)
        {
            var rows = appSheet.RowsUsed().Skip(1);
            int rowIdx = 1;
            foreach (var r in rows)
            {
                rowIdx++;
                string recordId = r.Cell(1).GetString().Trim();
                string humanId = r.Cell(2).GetString().Trim();
                string vendor = r.Cell(3).GetString().Trim();
                string name = r.Cell(4).GetString().Trim();
                string category = r.Cell(5).GetString().Trim();
                string prodCode = r.Cell(6).GetString().Trim();
                string dlUrl = r.Cell(7).GetString().Trim();
                string notes = r.Cell(8).GetString().Trim();

                var valRes = StrictImportValidator.ValidateApplication(name, vendor);
                if (valRes.Status == ImportStatus.Rejected)
                {
                    result.RejectedRecords.Add(new RejectedRecord(
                        rowIdx, Path.GetFileName(xlsxFilePath), CanonicalRecordType.Application,
                        name, vendor, valRes.Reason ?? "تطبيق غير صالح", valRes.SuggestedAction ?? "تصحيح اسم التطبيق"));
                    continue;
                }

                string appId = !string.IsNullOrEmpty(recordId) && mode == ImportMode.UpdateExisting ? recordId : Guid.NewGuid().ToString("N");
                if (!string.IsNullOrEmpty(humanId)) appHumanIdToRealId[humanId] = appId;
                appHumanIdToRealId[recordId] = appId;

                if (mode == ImportMode.UpdateExisting && existingAppMap.TryGetValue(recordId, out var existingApp))
                {
                    if (!string.Equals(existingApp.Name, name, StringComparison.Ordinal))
                        result.DetectedChanges.Add(new FieldChange("Application", recordId, name, "Name", existingApp.Name, name));
                    if (!string.Equals(existingApp.Vendor, vendor, StringComparison.Ordinal))
                        result.DetectedChanges.Add(new FieldChange("Application", recordId, name, "Vendor", existingApp.Vendor, vendor));
                }
                else
                {
                    result.AppsToCreate.Add(new AppRecord(
                        appId, name, vendor, prodCode, category, dlUrl, string.Empty, string.Empty,
                        notes, Array.Empty<string>(), false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null));
                }
            }
        }

        // 3. Read App Accounts (Sheet 03_App_Accounts)
        var accSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Contains("App_Account", StringComparison.OrdinalIgnoreCase) || w.Name.Contains("Account", StringComparison.OrdinalIgnoreCase));
        if (accSheet != null)
        {
            var rows = accSheet.RowsUsed().Skip(1);
            int rowIdx = 1;
            foreach (var r in rows)
            {
                rowIdx++;
                string recordId = r.Cell(1).GetString().Trim();
                string parentAppRef = r.Cell(2).GetString().Trim();
                string label = r.Cell(3).GetString().Trim();
                string email = r.Cell(4).GetString().Trim();
                string user = r.Cell(5).GetString().Trim();
                string pass = r.Cell(6).GetString();
                string custId = r.Cell(7).GetString().Trim();
                string totp = r.Cell(8).GetString().Trim();
                string recCodesStr = r.Cell(9).GetString().Trim();
                string notes = r.Cell(10).GetString().Trim();

                string userIdent = !string.IsNullOrEmpty(user) ? user : email;
                var valRes = StrictImportValidator.ValidateAppAccount(parentAppRef, userIdent, pass);
                if (valRes.Status == ImportStatus.Rejected)
                {
                    result.RejectedRecords.Add(new RejectedRecord(
                        rowIdx, Path.GetFileName(xlsxFilePath), CanonicalRecordType.AppAccount,
                        label, userIdent, valRes.Reason ?? "بيانات اعتماد ناقصة", valRes.SuggestedAction ?? "توفير كلمة المرور والهوية"));
                    continue;
                }

                string? realAppId = appHumanIdToRealId.TryGetValue(parentAppRef, out var mappedId) ? mappedId : (existingAppMap.ContainsKey(parentAppRef) ? parentAppRef : null);
                if (string.IsNullOrEmpty(realAppId))
                {
                    result.RejectedRecords.Add(new RejectedRecord(
                        rowIdx, Path.GetFileName(xlsxFilePath), CanonicalRecordType.AppAccount,
                        label, userIdent, "Missing Application Parent", "Assign Application"));
                    continue;
                }

                string accId = !string.IsNullOrEmpty(recordId) && mode == ImportMode.UpdateExisting ? recordId : Guid.NewGuid().ToString("N");
                var recCodes = !string.IsNullOrEmpty(recCodesStr) ? recCodesStr.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : null;

                result.AccountsToCreate.Add(new AppAccount(
                    accId, realAppId, label, email, user, pass, string.Empty, custId, notes,
                    DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, totp, recCodes));
            }
        }

        // 4. Read Licenses (Sheet 05_Licenses)
        var licSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Contains("License", StringComparison.OrdinalIgnoreCase));
        if (licSheet != null)
        {
            var rows = licSheet.RowsUsed().Skip(1);
            int rowIdx = 1;
            int lastCol = licSheet.LastColumnUsed()?.ColumnNumber() ?? 9;

            foreach (var r in rows)
            {
                rowIdx++;
                string recordId = r.Cell(1).GetString().Trim();
                string parentAppRef = r.Cell(2).GetString().Trim();
                string serial = r.Cell(3).GetString().Trim();
                string act = r.Cell(4).GetString().Trim();
                string type = r.Cell(5).GetString().Trim();
                string user = r.Cell(7).GetString().Trim();
                string custId = r.Cell(8).GetString().Trim();

                string regEmail = string.Empty;
                var emailReq = EmailRequirement.NotRequired;
                string ver = string.Empty;
                string ed = string.Empty;
                string notes;

                if (lastCol >= 13)
                {
                    regEmail = r.Cell(9).GetString().Trim();
                    string reqStr = r.Cell(10).GetString().Trim();
                    if (Enum.TryParse<EmailRequirement>(reqStr, true, out var parsedReq)) emailReq = parsedReq;
                    ver = r.Cell(11).GetString().Trim();
                    ed = r.Cell(12).GetString().Trim();
                    notes = r.Cell(13).GetString().Trim();
                }
                else
                {
                    notes = r.Cell(9).GetString().Trim();
                }

                var valRes = StrictImportValidator.ValidateLicense(parentAppRef, serial, act);
                if (valRes.Status == ImportStatus.Rejected)
                {
                    result.RejectedRecords.Add(new RejectedRecord(
                        rowIdx, Path.GetFileName(xlsxFilePath), CanonicalRecordType.AppSerial,
                        type, serial, valRes.Reason ?? "ترخيص فارغ", valRes.SuggestedAction ?? "استبعاد السجل"));
                    continue;
                }

                // Resolve real parent App ID
                string? realAppId = appHumanIdToRealId.TryGetValue(parentAppRef, out var mappedId) ? mappedId : (existingAppMap.ContainsKey(parentAppRef) ? parentAppRef : null);
                if (string.IsNullOrEmpty(realAppId))
                {
                    result.RejectedRecords.Add(new RejectedRecord(
                        rowIdx, Path.GetFileName(xlsxFilePath), CanonicalRecordType.License,
                        type, serial, "Missing Application Parent", "Assign Application"));
                    continue;
                }

                string licId = !string.IsNullOrEmpty(recordId) && mode == ImportMode.UpdateExisting ? recordId : Guid.NewGuid().ToString("N");

                if (mode == ImportMode.UpdateExisting && existingLicMap.TryGetValue(recordId, out var existingLic))
                {
                    if (!string.Equals(existingLic.Serial, serial, StringComparison.Ordinal))
                        result.DetectedChanges.Add(new FieldChange("License", recordId, type, "Serial", StrictImportValidator.MaskSecret(existingLic.Serial), StrictImportValidator.MaskSecret(serial)));
                }
                else
                {
                    result.LicensesToCreate.Add(new LicenseEntry(
                        licId, realAppId, serial, act, type, LicenseStatus.Available, string.Empty,
                        user, custId, string.Empty, string.Empty, 1, 0, 1, null, null, null,
                        notes, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
                        string.IsNullOrEmpty(regEmail) ? null : regEmail, emailReq,
                        string.IsNullOrEmpty(ver) ? null : ver, string.IsNullOrEmpty(ed) ? null : ed));
                }
            }
        }

        // 4. Read Logins (Sheet 07_Website_Logins)
        var logSheet = workbook.Worksheets.FirstOrDefault(w => w.Name.Contains("Login", StringComparison.OrdinalIgnoreCase));
        if (logSheet != null)
        {
            var rows = logSheet.RowsUsed().Skip(1);
            int rowIdx = 1;
            foreach (var r in rows)
            {
                rowIdx++;
                string recordId = r.Cell(1).GetString().Trim();
                string parentWebRef = r.Cell(2).GetString().Trim();
                string label = r.Cell(3).GetString().Trim();
                string email = r.Cell(4).GetString().Trim();
                string user = r.Cell(5).GetString().Trim();
                string pass = r.Cell(6).GetString();
                string accId = r.Cell(7).GetString().Trim();
                string totp = r.Cell(8).GetString().Trim();
                string notes = r.Cell(9).GetString().Trim();

                string userIdent = !string.IsNullOrEmpty(user) ? user : email;
                var valRes = StrictImportValidator.ValidateWebsiteLogin(parentWebRef, userIdent, pass);
                if (valRes.Status == ImportStatus.Rejected)
                {
                    result.RejectedRecords.Add(new RejectedRecord(
                        rowIdx, Path.GetFileName(xlsxFilePath), CanonicalRecordType.WebsiteLogin,
                        label, userIdent, valRes.Reason ?? "بيانات اعتماد ناقصة", valRes.SuggestedAction ?? "توفير كلمة المرور والهوية"));
                    continue;
                }

                string? realWebId = webHumanIdToRealId.TryGetValue(parentWebRef, out var mappedId) ? mappedId : (existingWebMap.ContainsKey(parentWebRef) ? parentWebRef : null);
                if (string.IsNullOrEmpty(realWebId))
                {
                    result.RejectedRecords.Add(new RejectedRecord(
                        rowIdx, Path.GetFileName(xlsxFilePath), CanonicalRecordType.WebsiteLogin,
                        label, userIdent, "Missing Website Parent", "Assign Website Parent"));
                    continue;
                }

                string loginId = !string.IsNullOrEmpty(recordId) && mode == ImportMode.UpdateExisting ? recordId : Guid.NewGuid().ToString("N");

                if (mode == ImportMode.UpdateExisting && existingLoginMap.TryGetValue(recordId, out var existingLog))
                {
                    if (!string.Equals(existingLog.Password, pass, StringComparison.Ordinal))
                        result.DetectedChanges.Add(new FieldChange("WebsiteLogin", recordId, label, "Password", StrictImportValidator.MaskSecret(existingLog.Password), StrictImportValidator.MaskSecret(pass)));
                }
                else
                {
                    result.LoginsToCreate.Add(new WebsiteLogin(
                        loginId, realWebId, label, email, user, pass, accId, totp, Array.Empty<string>(),
                        notes, false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
                }
            }
        }

        var notesSheet = workbook.Worksheets.FirstOrDefault(w => w.Name == "08_Secure_Notes");
        if (notesSheet != null)
        {
            foreach (var row in notesSheet.RowsUsed().Skip(1))
            {
                string title = row.Cell(2).GetString();
                string value = row.Cell(4).GetString();
                if (string.IsNullOrWhiteSpace(title) && string.IsNullOrEmpty(value)) continue;
                result.NotesToCreate.Add(new SecureNote(Guid.NewGuid().ToString("N"), title, row.Cell(3).GetString(), value,
                    "", row.Cell(5).GetString(), row.Cell(6).GetString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                    false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null));
            }
        }

        return result;
    }
}
