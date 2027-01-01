using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.ImportExport;

public static class CleanupWorkbookBuilder
{
    /// <summary>
    /// Prevents spreadsheet formula injection by sanitizing text starting with =, +, -, @.
    /// </summary>
    public static string SanitizeForSpreadsheet(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (value.StartsWith('=') || value.StartsWith('+') || value.StartsWith('-') || value.StartsWith('@'))
        {
            return "'" + value;
        }
        return value;
    }

    public static byte[] BuildWorkbook(
        IReadOnlyList<Website> websites,
        IReadOnlyList<WebsiteLogin> logins,
        IReadOnlyList<AppRecord> apps,
        IReadOnlyList<AppAccount> appAccounts,
        IReadOnlyList<AppVersion> appVersions,
        IReadOnlyList<LicenseEntry> licenses,
        IReadOnlyList<SecureNote> notes,
        IReadOnlyList<VaultDocument> documents,
        IReadOnlyList<RejectedRecord>? rejectedRecords = null,
        bool includeSensitive = true,
        IReadOnlyList<AppSecret>? appSecrets = null)
    {
        using var workbook = new XLWorkbook();

        // Build Application and Website parent ID mappings
        var appIdMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int aIdx = 1;
        foreach (var app in apps)
        {
            string humanAppId = $"A{aIdx:D3}";
            appIdMap[app.Id] = humanAppId;
            aIdx++;
        }

        var webIdMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int wIdx = 1;
        foreach (var site in websites)
        {
            string humanWebId = $"W{wIdx:D3}";
            webIdMap[site.Id] = humanWebId;
            wIdx++;
        }

        // Categorize children into linked vs orphan
        var linkedAppAccounts = new List<(AppAccount Account, string ParentHuman)>();
        var orphanAppAccounts = new List<AppAccount>();
        foreach (var acc in appAccounts)
        {
            if (!string.IsNullOrWhiteSpace(acc.ApplicationId) && appIdMap.TryGetValue(acc.ApplicationId, out var humanId))
            {
                linkedAppAccounts.Add((acc, humanId));
            }
            else
            {
                orphanAppAccounts.Add(acc);
            }
        }

        var linkedAppVersions = new List<(AppVersion Version, string ParentHuman)>();
        var orphanAppVersions = new List<AppVersion>();
        foreach (var v in appVersions)
        {
            if (!string.IsNullOrWhiteSpace(v.ApplicationId) && appIdMap.TryGetValue(v.ApplicationId, out var humanId))
            {
                linkedAppVersions.Add((v, humanId));
            }
            else
            {
                orphanAppVersions.Add(v);
            }
        }

        var linkedLicenses = new List<(LicenseEntry License, string ParentHuman)>();
        var orphanLicenses = new List<LicenseEntry>();
        foreach (var lic in licenses)
        {
            if (!string.IsNullOrWhiteSpace(lic.ApplicationId) && appIdMap.TryGetValue(lic.ApplicationId, out var humanId))
            {
                linkedLicenses.Add((lic, humanId));
            }
            else
            {
                orphanLicenses.Add(lic);
            }
        }

        var linkedLogins = new List<(WebsiteLogin Login, string ParentHuman)>();
        var orphanLogins = new List<WebsiteLogin>();
        foreach (var login in logins)
        {
            if (!string.IsNullOrWhiteSpace(login.WebsiteId) && webIdMap.TryGetValue(login.WebsiteId, out var humanId))
            {
                linkedLogins.Add((login, humanId));
            }
            else
            {
                orphanLogins.Add(login);
            }
        }

        // 00_Export_Info
        var infoSheet = workbook.Worksheets.Add("00_Export_Info");
        infoSheet.Cell(1, 1).Value = "Insight KeyHaven — Vault Cleanup & Review Workbook";
        infoSheet.Cell(1, 1).Style.Font.Bold = true;
        infoSheet.Cell(1, 1).Style.Font.FontSize = 14;

        infoSheet.Cell(3, 1).Value = "تاريخ التصدير (Export Date):";
        infoSheet.Cell(3, 2).Value = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss UTC", CultureInfo.InvariantCulture);
        infoSheet.Cell(4, 1).Value = "تضمين البيانات الحساسة (Include Sensitive):";
        infoSheet.Cell(4, 2).Value = includeSensitive ? "نعم (Yes - Decrypted Plaintext)" : "لا (No - Masked)";
        infoSheet.Cell(5, 1).Value = "إجمالي المواقع (Websites):";
        infoSheet.Cell(5, 2).Value = websites.Count;
        infoSheet.Cell(6, 1).Value = "حسابات المواقع المرتبطة (Linked Logins):";
        infoSheet.Cell(6, 2).Value = linkedLogins.Count;
        infoSheet.Cell(7, 1).Value = "حسابات مواقع بحاجة لمراجعة (Orphan Logins):";
        infoSheet.Cell(7, 2).Value = orphanLogins.Count;
        infoSheet.Cell(8, 1).Value = "إجمالي التطبيقات (Applications):";
        infoSheet.Cell(8, 2).Value = apps.Count;
        infoSheet.Cell(9, 1).Value = "حسابات التطبيقات المرتبطة (Linked App Accounts):";
        infoSheet.Cell(9, 2).Value = linkedAppAccounts.Count;
        infoSheet.Cell(10, 1).Value = "حسابات تطبيقات بحاجة لمراجعة (Orphan App Accounts):";
        infoSheet.Cell(10, 2).Value = orphanAppAccounts.Count;
        infoSheet.Cell(11, 1).Value = "التراخيص المرتبطة (Linked Licenses):";
        infoSheet.Cell(11, 2).Value = linkedLicenses.Count;
        infoSheet.Cell(12, 1).Value = "تراخيص بحاجة لمراجعة (Orphan Licenses):";
        infoSheet.Cell(12, 2).Value = orphanLicenses.Count;
        infoSheet.Cell(13, 1).Value = "إجمالي سجلات المراجعة (Needs Review Total):";
        infoSheet.Cell(13, 2).Value = orphanLogins.Count + orphanAppAccounts.Count + orphanLicenses.Count + orphanAppVersions.Count;

        // 01_Brands_Summary
        var brandsSheet = workbook.Worksheets.Add("01_Brands_Summary");
        brandsSheet.Cell(1, 1).Value = "Brand / Vendor Name";
        brandsSheet.Cell(1, 2).Value = "Applications Count";
        brandsSheet.Row(1).Style.Font.Bold = true;

        var vendorGroups = apps
            .GroupBy(a => string.IsNullOrWhiteSpace(a.Vendor) ? "غير محدد (Unspecified)" : a.Vendor.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count());

        int bRow = 2;
        foreach (var group in vendorGroups)
        {
            brandsSheet.Cell(bRow, 1).Value = SanitizeForSpreadsheet(group.Key);
            brandsSheet.Cell(bRow, 2).Value = group.Count();
            bRow++;
        }

        // 02_Applications
        var appSheet = workbook.Worksheets.Add("02_Applications");
        string[] appHeaders = { "Record_ID", "Application_ID", "Vendor_Name", "Application_Name", "Category", "Product_Code", "Download_Url", "Notes" };
        for (int c = 0; c < appHeaders.Length; c++) appSheet.Cell(1, c + 1).Value = appHeaders[c];
        appSheet.Row(1).Style.Font.Bold = true;

        int aRow = 2;
        foreach (var app in apps)
        {
            string humanAppId = appIdMap[app.Id];
            appSheet.Cell(aRow, 1).Value = app.Id;
            appSheet.Cell(aRow, 2).Value = humanAppId;
            appSheet.Cell(aRow, 3).Value = SanitizeForSpreadsheet(app.Vendor);
            appSheet.Cell(aRow, 4).Value = SanitizeForSpreadsheet(app.Name);
            appSheet.Cell(aRow, 5).Value = SanitizeForSpreadsheet(app.Category);
            appSheet.Cell(aRow, 6).Value = SanitizeForSpreadsheet(app.ProductCode);
            appSheet.Cell(aRow, 7).Value = SanitizeForSpreadsheet(app.DownloadUrl);
            appSheet.Cell(aRow, 8).Value = SanitizeForSpreadsheet(app.Notes);
            aRow++;
        }

        // 03_App_Accounts (Only linked rows!)
        var appAccSheet = workbook.Worksheets.Add("03_App_Accounts");
        string[] appAccHeaders = { "Record_ID", "Parent_Application_ID", "Account_Label", "Email", "Username", "Password", "Customer_ID", "TOTP_Secret", "Recovery_Codes", "Notes" };
        for (int c = 0; c < appAccHeaders.Length; c++) appAccSheet.Cell(1, c + 1).Value = appAccHeaders[c];
        appAccSheet.Row(1).Style.Font.Bold = true;

        int aaRow = 2;
        foreach (var item in linkedAppAccounts)
        {
            var acc = item.Account;
            string pass = includeSensitive ? acc.Password : StrictImportValidator.MaskSecret(acc.Password);
            string totp = includeSensitive ? (acc.TotpSecret ?? string.Empty) : StrictImportValidator.MaskSecret(acc.TotpSecret);

            appAccSheet.Cell(aaRow, 1).Value = acc.Id;
            appAccSheet.Cell(aaRow, 2).Value = item.ParentHuman;
            appAccSheet.Cell(aaRow, 3).Value = SanitizeForSpreadsheet(acc.Label);
            appAccSheet.Cell(aaRow, 4).Value = SanitizeForSpreadsheet(acc.Email);
            appAccSheet.Cell(aaRow, 5).Value = SanitizeForSpreadsheet(acc.Username);
            appAccSheet.Cell(aaRow, 6).Value = SanitizeForSpreadsheet(pass);
            appAccSheet.Cell(aaRow, 7).Value = SanitizeForSpreadsheet(acc.CustomerId);
            appAccSheet.Cell(aaRow, 8).Value = SanitizeForSpreadsheet(totp);
            appAccSheet.Cell(aaRow, 9).Value = SanitizeForSpreadsheet(string.Join(";", acc.RecoveryCodes ?? Array.Empty<string>()));
            appAccSheet.Cell(aaRow, 10).Value = SanitizeForSpreadsheet(acc.Notes);
            aaRow++;
        }

        // 04_App_Versions (Only linked rows!)
        var verSheet = workbook.Worksheets.Add("04_App_Versions");
        string[] verHeaders = { "Record_ID", "Parent_Application_ID", "Version", "Edition", "Architecture", "Notes" };
        for (int c = 0; c < verHeaders.Length; c++) verSheet.Cell(1, c + 1).Value = verHeaders[c];
        verSheet.Row(1).Style.Font.Bold = true;

        int vRow = 2;
        foreach (var item in linkedAppVersions)
        {
            var v = item.Version;
            verSheet.Cell(vRow, 1).Value = v.Id;
            verSheet.Cell(vRow, 2).Value = item.ParentHuman;
            verSheet.Cell(vRow, 3).Value = SanitizeForSpreadsheet(v.Version);
            verSheet.Cell(vRow, 4).Value = SanitizeForSpreadsheet(v.Edition);
            verSheet.Cell(vRow, 5).Value = SanitizeForSpreadsheet(v.Architecture);
            verSheet.Cell(vRow, 6).Value = SanitizeForSpreadsheet(v.Notes);
            vRow++;
        }

        // 05_Licenses (Only linked rows!)
        var licSheet = workbook.Worksheets.Add("05_Licenses");
        string[] licHeaders = { "Record_ID", "Parent_Application_ID", "Serial", "Activation_Code", "License_Type", "Status", "Assigned_User", "Customer_ID", "Registered_Email", "Email_Requirement", "Version", "Edition", "Notes" };
        for (int c = 0; c < licHeaders.Length; c++) licSheet.Cell(1, c + 1).Value = licHeaders[c];
        licSheet.Row(1).Style.Font.Bold = true;

        int lRow = 2;
        foreach (var item in linkedLicenses)
        {
            var lic = item.License;
            string serial = includeSensitive ? lic.Serial : StrictImportValidator.MaskSecret(lic.Serial);
            string act = includeSensitive ? lic.ActivationCode : StrictImportValidator.MaskSecret(lic.ActivationCode);

            licSheet.Cell(lRow, 1).Value = lic.Id;
            licSheet.Cell(lRow, 2).Value = item.ParentHuman;
            licSheet.Cell(lRow, 3).Value = SanitizeForSpreadsheet(serial);
            licSheet.Cell(lRow, 4).Value = SanitizeForSpreadsheet(act);
            licSheet.Cell(lRow, 5).Value = SanitizeForSpreadsheet(lic.LicenseType);
            licSheet.Cell(lRow, 6).Value = lic.Status.ToString();
            licSheet.Cell(lRow, 7).Value = SanitizeForSpreadsheet(lic.AssignedUser);
            licSheet.Cell(lRow, 8).Value = SanitizeForSpreadsheet(lic.CustomerId);
            licSheet.Cell(lRow, 9).Value = SanitizeForSpreadsheet(lic.RegisteredEmail);
            licSheet.Cell(lRow, 10).Value = lic.EmailRequirement.ToString();
            licSheet.Cell(lRow, 11).Value = SanitizeForSpreadsheet(lic.Version);
            licSheet.Cell(lRow, 12).Value = SanitizeForSpreadsheet(lic.Edition);
            licSheet.Cell(lRow, 13).Value = SanitizeForSpreadsheet(lic.Notes);
            lRow++;
        }

        // 06_Websites
        var webSheet = workbook.Worksheets.Add("06_Websites");
        string[] webHeaders = { "Record_ID", "Website_ID", "Website_Name", "Website_URL", "Notes", "Tags" };
        for (int c = 0; c < webHeaders.Length; c++) webSheet.Cell(1, c + 1).Value = webHeaders[c];
        webSheet.Row(1).Style.Font.Bold = true;

        int wRow = 2;
        foreach (var site in websites)
        {
            string humanWebId = webIdMap[site.Id];
            webSheet.Cell(wRow, 1).Value = site.Id;
            webSheet.Cell(wRow, 2).Value = humanWebId;
            webSheet.Cell(wRow, 3).Value = SanitizeForSpreadsheet(site.Name);
            webSheet.Cell(wRow, 4).Value = SanitizeForSpreadsheet(site.PrimaryUrl);
            webSheet.Cell(wRow, 5).Value = SanitizeForSpreadsheet(site.Notes);
            webSheet.Cell(wRow, 6).Value = SanitizeForSpreadsheet(string.Join(", ", site.Tags ?? Array.Empty<string>()));
            wRow++;
        }

        // 07_Website_Logins (Only linked rows!)
        var logSheet = workbook.Worksheets.Add("07_Website_Logins");
        string[] logHeaders = { "Record_ID", "Parent_Website_ID", "Login_Label", "Email", "Username", "Password", "Account_ID", "TOTP_Secret", "Notes" };
        for (int c = 0; c < logHeaders.Length; c++) logSheet.Cell(1, c + 1).Value = logHeaders[c];
        logSheet.Row(1).Style.Font.Bold = true;

        int lgRow = 2;
        foreach (var item in linkedLogins)
        {
            var login = item.Login;
            string pass = includeSensitive ? login.Password : StrictImportValidator.MaskSecret(login.Password);
            string totp = includeSensitive ? login.TotpSecret : StrictImportValidator.MaskSecret(login.TotpSecret);

            logSheet.Cell(lgRow, 1).Value = login.Id;
            logSheet.Cell(lgRow, 2).Value = item.ParentHuman;
            logSheet.Cell(lgRow, 3).Value = SanitizeForSpreadsheet(login.Label);
            logSheet.Cell(lgRow, 4).Value = SanitizeForSpreadsheet(login.Email);
            logSheet.Cell(lgRow, 5).Value = SanitizeForSpreadsheet(login.Username);
            logSheet.Cell(lgRow, 6).Value = SanitizeForSpreadsheet(pass);
            logSheet.Cell(lgRow, 7).Value = SanitizeForSpreadsheet(login.AccountId);
            logSheet.Cell(lgRow, 8).Value = SanitizeForSpreadsheet(totp);
            logSheet.Cell(lgRow, 9).Value = SanitizeForSpreadsheet(login.Notes);
            lgRow++;
        }

        // 08_Secure_Notes
        var notesSheet = workbook.Worksheets.Add("08_Secure_Notes");
        string[] noteHeaders = { "Record_ID", "Title", "Category", "Content", "Notes", "Tags" };
        for (int c = 0; c < noteHeaders.Length; c++) notesSheet.Cell(1, c + 1).Value = noteHeaders[c];
        notesSheet.Row(1).Style.Font.Bold = true;

        int nRow = 2;
        foreach (var note in notes)
        {
            string content = includeSensitive ? note.SecretValue : StrictImportValidator.MaskSecret(note.SecretValue);
            notesSheet.Cell(nRow, 1).Value = note.Id;
            notesSheet.Cell(nRow, 2).Value = SanitizeForSpreadsheet(note.Title);
            notesSheet.Cell(nRow, 3).Value = SanitizeForSpreadsheet(note.SecretType);
            notesSheet.Cell(nRow, 4).Value = SanitizeForSpreadsheet(content);
            notesSheet.Cell(nRow, 5).Value = SanitizeForSpreadsheet(note.Notes);
            notesSheet.Cell(nRow, 6).Value = SanitizeForSpreadsheet(string.Join(", ", note.Tags ?? Array.Empty<string>()));
            nRow++;
        }

        // 09_Documents
        var docSheet = workbook.Worksheets.Add("09_Documents");
        string[] docHeaders = { "Record_ID", "Title", "FileName", "FileExtension", "FileSizeBytes", "Category", "Notes" };
        for (int c = 0; c < docHeaders.Length; c++) docSheet.Cell(1, c + 1).Value = docHeaders[c];
        docSheet.Row(1).Style.Font.Bold = true;

        int dRow = 2;
        foreach (var doc in documents)
        {
            docSheet.Cell(dRow, 1).Value = doc.Id;
            docSheet.Cell(dRow, 2).Value = SanitizeForSpreadsheet(doc.Title);
            docSheet.Cell(dRow, 3).Value = SanitizeForSpreadsheet(doc.FileName);
            docSheet.Cell(dRow, 4).Value = SanitizeForSpreadsheet(doc.FileExtension);
            docSheet.Cell(dRow, 5).Value = doc.FileSizeBytes;
            docSheet.Cell(dRow, 6).Value = SanitizeForSpreadsheet(doc.Category);
            docSheet.Cell(dRow, 7).Value = SanitizeForSpreadsheet(doc.Notes);
            dRow++;
        }

        // 10_Duplicate_Conflicts
        var dupsSheet = workbook.Worksheets.Add("10_Duplicate_Conflicts");
        string[] dupHeaders = { "Record_ID", "Item_Type", "Title", "Parent_Entity", "Identifier", "Conflict_Reason", "Old_Value", "New_Value" };
        for (int c = 0; c < dupHeaders.Length; c++) dupsSheet.Cell(1, c + 1).Value = dupHeaders[c];
        dupsSheet.Row(1).Style.Font.Bold = true;

        // 11_Needs_Review (Displays all actual orphan records!)
        var revSheet = workbook.Worksheets.Add("11_Needs_Review");
        string[] revHeaders = { "Record_ID", "Item_Type", "Current_Parent_ID", "Title_Or_Identifier", "Source", "Reason", "Suggested_Action" };
        for (int c = 0; c < revHeaders.Length; c++) revSheet.Cell(1, c + 1).Value = revHeaders[c];
        revSheet.Row(1).Style.Font.Bold = true;

        int rvRow = 2;
        foreach (var login in orphanLogins)
        {
            string ident = !string.IsNullOrEmpty(login.Username) ? login.Username : (!string.IsNullOrEmpty(login.Email) ? login.Email : login.Label);
            revSheet.Cell(rvRow, 1).Value = login.Id;
            revSheet.Cell(rvRow, 2).Value = "WebsiteLogin";
            revSheet.Cell(rvRow, 3).Value = SanitizeForSpreadsheet(login.WebsiteId);
            revSheet.Cell(rvRow, 4).Value = SanitizeForSpreadsheet(StrictImportValidator.MaskSecret(ident));
            revSheet.Cell(rvRow, 5).Value = "Vault";
            revSheet.Cell(rvRow, 6).Value = "Missing Website Parent";
            revSheet.Cell(rvRow, 7).Value = "Assign Website Parent";
            rvRow++;
        }

        foreach (var acc in orphanAppAccounts)
        {
            string ident = !string.IsNullOrEmpty(acc.Username) ? acc.Username : (!string.IsNullOrEmpty(acc.Email) ? acc.Email : acc.Label);
            revSheet.Cell(rvRow, 1).Value = acc.Id;
            revSheet.Cell(rvRow, 2).Value = "AppAccount";
            revSheet.Cell(rvRow, 3).Value = SanitizeForSpreadsheet(acc.ApplicationId);
            revSheet.Cell(rvRow, 4).Value = SanitizeForSpreadsheet(StrictImportValidator.MaskSecret(ident));
            revSheet.Cell(rvRow, 5).Value = "Vault";
            revSheet.Cell(rvRow, 6).Value = "Missing Application Parent";
            revSheet.Cell(rvRow, 7).Value = "Assign Application";
            rvRow++;
        }

        foreach (var lic in orphanLicenses)
        {
            string ident = !string.IsNullOrEmpty(lic.RegisteredEmail) ? lic.RegisteredEmail : lic.Serial;
            revSheet.Cell(rvRow, 1).Value = lic.Id;
            revSheet.Cell(rvRow, 2).Value = "License";
            revSheet.Cell(rvRow, 3).Value = SanitizeForSpreadsheet(lic.ApplicationId);
            revSheet.Cell(rvRow, 4).Value = SanitizeForSpreadsheet(StrictImportValidator.MaskSecret(ident));
            revSheet.Cell(rvRow, 5).Value = "Vault";
            revSheet.Cell(rvRow, 6).Value = "Missing Application Parent";
            revSheet.Cell(rvRow, 7).Value = "Assign Application";
            rvRow++;
        }

        foreach (var v in orphanAppVersions)
        {
            revSheet.Cell(rvRow, 1).Value = v.Id;
            revSheet.Cell(rvRow, 2).Value = "AppVersion";
            revSheet.Cell(rvRow, 3).Value = SanitizeForSpreadsheet(v.ApplicationId);
            revSheet.Cell(rvRow, 4).Value = SanitizeForSpreadsheet(v.Version);
            revSheet.Cell(rvRow, 5).Value = "Vault";
            revSheet.Cell(rvRow, 6).Value = "Missing Application Parent";
            revSheet.Cell(rvRow, 7).Value = "Assign Application";
            rvRow++;
        }

        // 12_Rejected_Rows (Always created to maintain 13 sheets structure)
        var rejSheet = workbook.Worksheets.Add("12_Rejected_Rows");
        string[] rejHeaders = { "Record_Index", "Source_File", "Type", "Title", "Masked_Identifier", "Reason", "Suggested_Action" };
        for (int c = 0; c < rejHeaders.Length; c++) rejSheet.Cell(1, c + 1).Value = rejHeaders[c];
        rejSheet.Row(1).Style.Font.Bold = true;

        if (rejectedRecords != null && rejectedRecords.Count > 0)
        {
            int rRow = 2;
            foreach (var r in rejectedRecords)
            {
                rejSheet.Cell(rRow, 1).Value = r.SourceRecordIndex;
                rejSheet.Cell(rRow, 2).Value = SanitizeForSpreadsheet(r.SourceFile);
                rejSheet.Cell(rRow, 3).Value = r.RecordType.ToString();
                rejSheet.Cell(rRow, 4).Value = SanitizeForSpreadsheet(r.DisplayTitle);
                rejSheet.Cell(rRow, 5).Value = SanitizeForSpreadsheet(r.MaskedIdentifier);
                rejSheet.Cell(rRow, 6).Value = SanitizeForSpreadsheet(r.RejectionReason);
                rejSheet.Cell(rRow, 7).Value = SanitizeForSpreadsheet(r.SuggestedAction);
                rRow++;
            }
        }

        // Auto-fit columns for readability
        foreach (var ws in workbook.Worksheets)
        {
            ws.Columns().AdjustToContents(1, 50);
        }

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}