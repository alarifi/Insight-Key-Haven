namespace InsightKeyHaven.ImportExport;

// Bridges the existing round-trip reader into the existing Import Center preview.
public static class CleanupWorkbookImportAdapter
{
    public static AdapterParseResult Parse(string path)
    {
        var tables = TabularImportReader.ReadAsync(path).GetAwaiter().GetResult();
        var info = tables.FirstOrDefault(t => t.Sheet == "00_Export_Info");
        bool plaintext = info != null && info.Rows.Any(r => r.Count > 1 && r[0].Contains("Include Sensitive", StringComparison.Ordinal) && r[1].Contains("Yes - Decrypted Plaintext", StringComparison.Ordinal));
        if (!plaintext) throw new InvalidDataException("المصنف يحتوي أسراراً مخفية أو لا يحدد نوع التصدير. أعد تصديره مع تضمين البيانات الحساسة قبل الاستيراد.");
        var parsed = RoundTripImporter.ParseCleanupWorkbook(path, ImportMode.CleanImport);
        var result = new AdapterParseResult { AdapterId = "cleanup_workbook", SourceFile = Path.GetFullPath(path), RejectedRecords = parsed.RejectedRecords };
        var apps = new Dictionary<string, ImportItem>(StringComparer.Ordinal);
        var sites = new Dictionary<string, ImportItem>(StringComparer.Ordinal);
        foreach (var app in parsed.AppsToCreate)
        {
            var item = new ImportItem { ItemType = ImportItemType.Application, DisplayTitle = app.Name, Vendor = app.Vendor,
                Url = app.DownloadUrl, Notes = app.Notes, SourceFile = result.SourceFile };
            apps[app.Id] = item; result.Items.Add(item);
        }
        foreach (var site in parsed.WebsitesToCreate)
        {
            var item = new ImportItem { ItemType = ImportItemType.Website, DisplayTitle = site.Name, Url = site.PrimaryUrl,
                Notes = site.Notes, SourceFile = result.SourceFile };
            sites[site.Id] = item; result.Items.Add(item);
        }
        void Child(ImportItem item, string parentId, bool website)
        {
            var parents = website ? sites : apps;
            if (parents.TryGetValue(parentId, out var parent))
            { item.ParentTempId = parent.TempId; item.ParentName = parent.DisplayTitle; item.Vendor = parent.Vendor; item.Url = parent.Url; }
            else { item.NeedsReview = true; item.ReviewReason = "السجل الأب غير موجود في المصنف"; item.IsSelectedForImport = false; }
            item.SourceFile = result.SourceFile; result.Items.Add(item);
        }
        foreach (var license in parsed.LicensesToCreate)
            Child(new ImportItem { ItemType = ImportItemType.LicenseEntry, DisplayTitle = "ترخيص تطبيق", PrimarySecret = string.IsNullOrEmpty(license.Serial) ? license.ActivationCode : license.Serial,
                Serial = license.Serial, ActivationCode = license.ActivationCode, Version = license.Version, Edition = license.Edition, Notes = license.Notes, LicenseType = license.LicenseType,
                RegisteredEmail = license.RegisteredEmail, EmailRequirement = license.EmailRequirement }, license.ApplicationId, false);
        foreach (var login in parsed.LoginsToCreate)
            Child(new ImportItem { ItemType = ImportItemType.WebsiteLogin, DisplayTitle = login.Label, PrimarySecret = login.Password,
                Email = login.Email, Username = login.Username, AccountId = login.AccountId, TotpSecret = login.TotpSecret, RecoveryCodes = login.RecoveryCodes,
                UsernameOrEmail = string.IsNullOrEmpty(login.Username) ? login.Email : login.Username, Notes = login.Notes }, login.WebsiteId, true);
        foreach (var account in parsed.AccountsToCreate)
            Child(new ImportItem { ItemType = ImportItemType.AppAccount, DisplayTitle = account.Label, PrimarySecret = account.Password,
                Email = account.Email, Username = account.Username, AccountId = account.AccountId, CustomerId = account.CustomerId, TotpSecret = account.TotpSecret ?? "", RecoveryCodes = account.RecoveryCodes ?? [],
                UsernameOrEmail = string.IsNullOrEmpty(account.Username) ? account.Email : account.Username, Notes = account.Notes }, account.ApplicationId, false);
        foreach (var note in parsed.NotesToCreate)
            result.Items.Add(new ImportItem { ItemType = ImportItemType.SecureNote, DisplayTitle = note.Title, PrimarySecret = note.SecretValue,
                Subtitle = note.SecretType, Notes = note.Notes, SourceFile = result.SourceFile });
        if (parsed.VersionsToCreate.Count > 0) result.Warnings.Add("تمت قراءة البرامج والتراخيص؛ راجع بيانات الإصدارات المستقلة في المصنف قبل إضافتها يدوياً.");
        result.Warnings.Add("تم استخدام قارئ مصنف المراجعة الحالي. أوراق الملخص والمستندات والتعارضات لا تُضاف كسجلات جديدة.");
        return result;
    }
}
