using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.ImportExport;

public static class DuplicateDetector
{
    public static string NormalizeUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return string.Empty;
        string norm = url.Trim().ToLowerInvariant();
        if (norm.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            norm = norm["https://".Length..];
        else if (norm.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            norm = norm["http://".Length..];

        if (norm.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            norm = norm["www.".Length..];
        norm = norm.TrimEnd('/');
        return norm;
    }

    public static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        string norm = name.Trim().ToLowerInvariant();
        norm = Regex.Replace(norm, @"\s+", " ");
        return norm;
    }

    public static string NormalizeKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        return Regex.Replace(key, @"[\s\-]+", "").ToUpperInvariant();
    }

    public static void DetectDuplicates(
        List<ImportItem> items,
        IReadOnlyList<Website>? existingWebsites = null,
        IReadOnlyList<WebsiteLogin>? existingLogins = null,
        IReadOnlyList<AppRecord>? existingApps = null,
        IReadOnlyList<LicenseEntry>? existingLicenses = null,
        IReadOnlyList<AppAccount>? existingAccounts = null,
        IReadOnlyList<AppSecret>? existingSecrets = null,
        IReadOnlyList<SecureNote>? existingNotes = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        existingWebsites ??= [];
        existingApps ??= [];
        var parents = items.Where(i => i.ItemType is ImportItemType.Website or ImportItemType.Application).ToList();
        var byId = parents.GroupBy(i => i.TempId).ToDictionary(g => g.Key, g => g.First());
        var batchParents = new Dictionary<string, ImportItem>(StringComparer.Ordinal);
        foreach (var parent in parents)
        {
            var ids = parent.ItemType == ImportItemType.Website
                ? existingWebsites.Where(w => (!string.IsNullOrWhiteSpace(parent.Url) && WebsiteIdentity(w.PrimaryUrl) == WebsiteIdentity(parent.Url)) ||
                    (NormalizeName(w.Name) == NormalizeName(parent.DisplayTitle) && (string.IsNullOrWhiteSpace(parent.Url) || string.IsNullOrWhiteSpace(w.PrimaryUrl))))
                    .Select(w => w.Id).Distinct().ToList()
                : existingApps.Where(a => NormalizeName(a.Name) == NormalizeName(parent.DisplayTitle) &&
                    (string.IsNullOrWhiteSpace(parent.Vendor) || NormalizeName(a.Vendor) == NormalizeName(parent.Vendor)))
                    .Select(a => a.Id).Distinct().ToList();
            if (ids.Count > 1) Review(parent, "أكثر من سجل موجود يطابق الاسم؛ يلزم تحديد الربط");
            else if (ids.Count == 1)
            {
                parent.ExistingItemId = ids[0];
                Duplicate(parent, "السجل الأب موجود في الخزنة وسيعاد استخدامه");
            }
            string identity = ParentIdentity(parent);
            if (batchParents.TryGetValue(identity, out var original))
            {
                parent.DuplicateOfTempId = original.DuplicateOfTempId ?? original.TempId;
                parent.ExistingItemId = original.ExistingItemId;
                Duplicate(parent, "السجل الأب مكرر ضمن الدفعة وسيعاد استخدامه");
            }
            else batchParents[identity] = parent;
        }

        string ResolveParent(ImportItem item)
        {
            bool website = item.ItemType == ImportItemType.WebsiteLogin;
            ImportItem? parent = item.ParentTempId.HasValue ? byId.GetValueOrDefault(item.ParentTempId.Value) : null;
            if (parent == null)
            {
                var matches = parents.Where(p => p.ItemType == (website ? ImportItemType.Website : ImportItemType.Application) &&
                    NormalizeName(p.DisplayTitle) == NormalizeName(item.ParentName) &&
                    (string.IsNullOrWhiteSpace(item.Vendor) || NormalizeName(p.Vendor) == NormalizeName(item.Vendor))).ToList();
                parent = matches.FirstOrDefault();
                if (matches.Select(ParentIdentity).Distinct().Count() > 1)
                {
                    Review(item, "اسم المنتج مرتبط بأكثر من علامة؛ يلزم تحديد المنتج");
                    return "ambiguous:" + item.TempId;
                }
            }
            if (parent != null)
            {
                if (parent.NeedsReview || !parent.IsValid) Review(item, "السجل الأب يحتاج مراجعة قبل الربط");
                item.ParentTempId = parent.DuplicateOfTempId ?? parent.TempId;
                item.ExistingParentId = parent.ExistingItemId;
                return parent.ExistingItemId ?? (parent.DuplicateOfTempId ?? parent.TempId).ToString();
            }
            var ids = website
                ? existingWebsites.Where(w => NormalizeName(w.Name) == NormalizeName(item.ParentName) ||
                    (!string.IsNullOrWhiteSpace(item.Url) && NormalizeUrl(w.PrimaryUrl) == NormalizeUrl(item.Url))).Select(w => w.Id).ToList()
                : existingApps.Where(a => NormalizeName(a.Name) == NormalizeName(item.ParentName) &&
                    (string.IsNullOrWhiteSpace(item.Vendor) || NormalizeName(a.Vendor) == NormalizeName(item.Vendor))).Select(a => a.Id).ToList();
            if (ids.Count == 1) item.ExistingParentId = ids[0];
            else if (ids.Count > 1) Review(item, "أكثر من سجل أب يطابق البيانات");
            return item.ExistingParentId ?? (website ? "web:" : "app:") + NormalizeName(item.ParentName);
        }

        var credentials = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        void AddCredential(string kind, string parent, string user, string secret)
        {
            string key = kind + ":" + parent + ":" + NormalizeName(user);
            if (!credentials.TryGetValue(key, out var secrets)) credentials[key] = secrets = [];
            secrets.Add(secret);
        }
        foreach (var login in existingLogins ?? [])
        {
            AddCredential("web", login.WebsiteId, string.IsNullOrWhiteSpace(login.Username) ? login.Email : login.Username, login.Password);
            if (!string.IsNullOrWhiteSpace(login.Email)) AddCredential("web", login.WebsiteId, login.Email, login.Password);
        }
        foreach (var account in existingAccounts ?? [])
        {
            AddCredential("app", account.ApplicationId, string.IsNullOrWhiteSpace(account.Username) ? account.Email : account.Username, account.Password);
            if (!string.IsNullOrWhiteSpace(account.Email)) AddCredential("app", account.ApplicationId, account.Email, account.Password);
        }
        var licenses = new HashSet<string>(StringComparer.Ordinal);
        foreach (var license in existingLicenses ?? [])
        {
            if (!string.IsNullOrWhiteSpace(license.Serial)) licenses.Add(license.ApplicationId + ":" + NormalizeKey(license.Serial));
            if (!string.IsNullOrWhiteSpace(license.ActivationCode)) licenses.Add(license.ApplicationId + ":" + NormalizeKey(license.ActivationCode));
        }
        var secretsSeen = new HashSet<(string Parent, string Value)>((existingSecrets ?? []).Select(s => (s.ApplicationId, s.SecretValue)));
        var notesSeen = new HashSet<(string Title, string Value)>((existingNotes ?? []).Select(n => (NormalizeName(n.Title), n.SecretValue)));
        foreach (var item in items.Where(i => i.ItemType is not (ImportItemType.Website or ImportItemType.Application)))
        {
            string parent = item.ItemType == ImportItemType.SecureNote ? string.Empty : ResolveParent(item);
            switch (item.ItemType)
            {
                case ImportItemType.WebsiteLogin:
                case ImportItemType.AppAccount:
                    string kind = item.ItemType == ImportItemType.WebsiteLogin ? "web" : "app";
                    string identity = kind + ":" + parent + ":" + NormalizeName(item.UsernameOrEmail);
                    if (credentials.TryGetValue(identity, out var passwords))
                    {
                        // Reuse the existing conflict policy; credentials are compared case-sensitively.
                        var assessment = DuplicateConflictEngine.AssessLogin(parent, item.UsernameOrEmail, item.PrimarySecret, parent, item.UsernameOrEmail,
                            passwords.Contains(item.PrimarySecret, StringComparer.Ordinal) ? item.PrimarySecret : passwords[0]);
                        if (assessment.Category == DuplicateCategory.ExactDuplicate) Duplicate(item, "حساب مطابق موجود في الخزنة أو الدفعة");
                        else Review(item, assessment.Message ?? "تعارض بيانات الاعتماد");
                    }
                    AddCredential(kind, parent, item.UsernameOrEmail, item.PrimarySecret);
                    break;
                case ImportItemType.LicenseEntry:
                    var values = new[] { item.Serial, item.ActivationCode, item.PrimarySecret }.Where(v => !string.IsNullOrWhiteSpace(v))
                        .Select(v => parent + ":" + NormalizeKey(v)).Distinct(StringComparer.Ordinal).ToList();
                    bool anyKnown = values.Any(licenses.Contains);
                    if (values.Count > 0 && values.All(licenses.Contains)) Duplicate(item, "رمز ترخيص مطابق لنفس البرنامج موجود في الخزنة أو الدفعة");
                    else if (anyKnown) Review(item, "ترخيص موجود مع سيريال أو رمز تفعيل مختلف؛ يلزم مراجعة التعارض");
                    foreach (string value in values) licenses.Add(value);
                    break;
                case ImportItemType.AppSecret:
                    if (!secretsSeen.Add((parent, item.PrimarySecret))) Duplicate(item, "سر تطبيق مطابق موجود مسبقاً");
                    break;
                case ImportItemType.SecureNote:
                    if (!notesSeen.Add((NormalizeName(item.DisplayTitle), item.PrimarySecret))) Duplicate(item, "ملاحظة مطابقة موجودة مسبقاً");
                    break;
            }
        }
    }

    private static string WebsiteIdentity(string url) => Regex.Replace(NormalizeUrl(url), @"/(?:login|signin|sign-in)$", "", RegexOptions.IgnoreCase);

    private static string ParentIdentity(ImportItem item) => item.ItemType + ":" +
        (item.ItemType == ImportItemType.Website && !string.IsNullOrWhiteSpace(item.Url)
            ? NormalizeUrl(item.Url) : NormalizeName(item.DisplayTitle) + ":" + NormalizeName(item.Vendor));

    private static void Duplicate(ImportItem item, string reason)
    {
        item.IsDuplicate = true;
        item.DuplicateReason = reason;
        item.ActionOnDuplicate = DuplicateResolution.Skip;
        item.IsSelectedForImport = false;
    }

    private static void Review(ImportItem item, string reason)
    {
        item.NeedsReview = true;
        item.ReviewReason = reason;
        item.IsSelectedForImport = false;
    }
}
