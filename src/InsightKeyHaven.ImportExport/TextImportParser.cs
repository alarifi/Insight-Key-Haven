using System.Text.RegularExpressions;

namespace InsightKeyHaven.ImportExport;

// Shared block reader behind the existing text adapters, not a separate import workflow.
internal static class TextImportParser
{
    internal static bool IsKey(string value) => Regex.IsMatch(value, @"^[A-Za-z0-9]{2,8}(?:-[A-Za-z0-9]{3,8}){2,8}$") ||
        Regex.IsMatch(value, @"^[0-9a-fA-F]{24,}$");

    public static async Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, string adapterId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(detection);
        var result = new AdapterParseResult { AdapterId = adapterId, SourceFile = Path.GetFullPath(filePath) };
        string[] lines = await File.ReadAllLinesAsync(filePath, detection.Encoding, ct);
        string fileTitle = CleanTitle(Path.GetFileNameWithoutExtension(filePath));
        bool recovery = Regex.IsMatch(fileTitle, @"recovery|backup.?codes?|bitlocker|استرداد", RegexOptions.IgnoreCase);
        if (recovery)
        {
            result.Items.Add(new ImportItem { ItemType = ImportItemType.SecureNote, DisplayTitle = fileTitle,
                PrimarySecret = string.Join(Environment.NewLine, lines), Subtitle = "رموز استرداد / مفتاح استرداد",
                SourceFile = result.SourceFile, SourceLine = 1, NeedsReview = true, IsSelectedForImport = false,
                ReviewReason = "رموز استرداد؛ راجع الجهة المرتبطة بها قبل الحفظ" });
            return result;
        }

        bool recoverySection = false;
        ImportItem? current = null;
        string email = "", password = "", customer = "";
        var apps = new Dictionary<string, ImportItem>(StringComparer.OrdinalIgnoreCase);

        ImportItem App(string title, int line)
        {
            title = CleanTitle(title);
            if (!apps.TryGetValue(title, out var app))
            {
                var normalized = ProductTitleNormalizer.Normalize(title);
                string vendor = normalized.Vendor;
                // Only known vendor names from the container are used as a hint.
                if (string.IsNullOrWhiteSpace(vendor))
                    vendor = ProductTitleNormalizer.Normalize(Path.GetFileName(Path.GetDirectoryName(filePath)) ?? "").Vendor;
                app = new ImportItem { ItemType = ImportItemType.Application, DisplayTitle = title, Vendor = vendor,
                    Subtitle = vendor, Version = normalized.Version, Edition = normalized.Edition,
                    SourceFile = result.SourceFile, SourceLine = line };
                if (Regex.IsMatch(title, @"^(?:keys?\d*|licenses?|new.*|all.*|products?(?:_\w+)?|serial.*|note.*|ملف.*)$", RegexOptions.IgnoreCase))
                { app.NeedsReview = true; app.IsSelectedForImport = false; app.ReviewReason = "اسم ملف عام؛ حدد المنتج"; }
                apps[title] = app;
                result.Items.Add(app);
            }
            return app;
        }
        void Unknown(string value, int line)
        {
            result.Items.Add(new ImportItem { ItemType = ImportItemType.SecureNote, DisplayTitle = "محتوى غير مصنف",
                PrimarySecret = value, SourceFile = result.SourceFile, SourceLine = line,
                NeedsReview = true, IsSelectedForImport = false, ReviewReason = "لم يتضح نوع المحتوى؛ يلزم تصنيفه قبل الحفظ" });
        }
        void FlushAccount(int line)
        {
            if (current == null || string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) return;
            result.Items.Add(new ImportItem { ItemType = ImportItemType.AppAccount, DisplayTitle = "حساب التطبيق",
                ParentTempId = current.TempId, ParentName = current.DisplayTitle, Vendor = current.Vendor,
                UsernameOrEmail = email, PrimarySecret = password, Notes = string.IsNullOrEmpty(customer) ? "" : "Customer ID: " + customer,
                SourceFile = result.SourceFile, SourceLine = line });
            password = "";
        }
        for (int i = 0; i < lines.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            string line = lines[i].Trim();
            if (line.Length == 0 || Regex.IsMatch(line, @"^[-=_*]{3,}$")) continue;
            string next = lines.Skip(i + 1).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
            if (line.StartsWith('[') || line.StartsWith('【'))
            {
                string title = line.TrimStart('[', '【').TrimEnd(']', '】').Trim();
                recoverySection = Regex.IsMatch(title, @"recovery|backup.?codes?|bitlocker|استرداد", RegexOptions.IgnoreCase);
                if (recoverySection) { current = null; email = password = customer = ""; continue; }
                if (title.Contains('@', StringComparison.Ordinal)) { FlushAccount(i + 1); email = title; continue; }
                FlushAccount(i + 1);
                current = App(title, i + 1); email = password = customer = ""; continue;
            }
            if (Regex.IsMatch(line, @"^(?:recovery codes?|backup.?codes?|bitlocker recovery|رموز الاسترداد)\s*:?$", RegexOptions.IgnoreCase))
            { recoverySection = true; current = null; continue; }
            if (recoverySection)
            { Unknown(line, i + 1); result.Items[^1].DisplayTitle = "رمز استرداد"; result.Items[^1].ReviewReason = "رموز استرداد؛ راجع ربطها قبل الحفظ"; continue; }
            if (Uri.TryCreate(line, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            {
                if (current != null) current.Url = line;
                else Unknown(line, i + 1);
                continue;
            }
            var field = Regex.Match(line, @"^(?<label>[\p{L}][\p{L}\s_-]{0,36})\s*[:=]\s*(?<value>.*)$");
            bool explicitKey = false;
            if (field.Success)
            {
                string label = field.Groups["label"].Value.Trim().ToLowerInvariant();
                string value = field.Groups["value"].Value.Trim();
                if (Regex.IsMatch(label, @"^(?:app(?:lication)?|program|product|software|البرنامج|المنتج)(?: name)?$"))
                { FlushAccount(i + 1); current = App(value, i + 1); email = password = customer = ""; continue; }
                if (Regex.IsMatch(label, @"^(?:email|e-mail|username|user|login|البريد|المستخدم)$"))
                { FlushAccount(i + 1); email = value; continue; }
                if (label is "password" or "pass" or "pwd" or "كلمة المرور")
                { password = value; FlushAccount(i + 1); continue; }
                if (label is "customer id" or "account id") { customer = value; continue; }
                explicitKey = Regex.IsMatch(label, @"^(?:serial(?: number)?|license(?: key)?|registration(?: code)?|reg code|activation(?: code)?|product key|key|سيريال|مفتاح)$");
                if (explicitKey) line = value;
                else { Unknown(line, i + 1); continue; }
            }
            if (!explicitKey && Regex.IsMatch(line, @"^[^\s@]+@[^\s@]+\.[^\s@]+$"))
            { FlushAccount(i + 1); email = line; continue; }
            if (explicitKey || IsKey(line))
            {
                current ??= App(fileTitle, 1);
                bool valid = !string.IsNullOrWhiteSpace(line) && !Regex.IsMatch(line, @"^\d{1,5}$");
                result.Items.Add(new ImportItem { ItemType = ImportItemType.LicenseEntry, DisplayTitle = "ترخيص " + current.DisplayTitle,
                    ParentTempId = current.TempId, ParentName = current.DisplayTitle, Vendor = current.Vendor,
                    PrimarySecret = line, Subtitle = "مفتاح ترخيص", UsernameOrEmail = email,
                    RegisteredEmail = string.IsNullOrEmpty(email) ? null : email,
                    EmailRequirement = string.IsNullOrEmpty(email) ? Core.Models.EmailRequirement.NotRequired : Core.Models.EmailRequirement.Specific,
                    Version = current.Version, Edition = current.Edition, SourceFile = result.SourceFile, SourceLine = i + 1,
                    NeedsReview = !valid || current.NeedsReview, IsSelectedForImport = valid && !current.NeedsReview,
                    ReviewReason = !valid ? "القيمة ليست رمز ترخيص واضحاً" : current.ReviewReason });
                continue;
            }
            // Plain titles require a nearby key or explicit key label, avoiding arbitrary instructions as products.
            if (line.Length <= 120 && Regex.IsMatch(line, @"\p{L}{3}") && !line.Contains('@', StringComparison.Ordinal) &&
                (IsKey(next) || Regex.IsMatch(next, @"^(?:serial|license|registration|activation|key)\s*[:=]", RegexOptions.IgnoreCase)))
            {
                bool hadParent = current != null; FlushAccount(i + 1); current = App(line, i + 1);
                if (hadParent) email = password = customer = "";
                FlushAccount(i + 1);
            }
            else Unknown(line, i + 1);
        }
        FlushAccount(lines.Length);
        DuplicateDetector.DetectDuplicates(result.Items);
        return result;
    }

    private static string CleanTitle(string title) => Regex.Replace(title.Trim(), @"\s+keys?\b(?:\s*\(\d+\))?\s*$", "", RegexOptions.IgnoreCase).Trim();
}
