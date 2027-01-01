using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace InsightKeyHaven.ImportExport;

public enum ImportStatus
{
    Valid,
    NeedsReview,
    Rejected,
    Duplicate,
    ConflictingDuplicate,
    Unsupported
}

public sealed record RejectedRecord(
    int SourceRecordIndex,
    string SourceFile,
    CanonicalRecordType RecordType,
    string DisplayTitle,
    string MaskedIdentifier,
    string RejectionReason,
    string SuggestedAction
);

public sealed record ValidationOutcome(
    ImportStatus Status,
    string? Reason = null,
    string? SuggestedAction = null
);

public static class StrictImportValidator
{
    private static readonly Regex GarbageNumberRegex = new(@"^\d{1,5}$", RegexOptions.Compiled);

    public static ValidationOutcome ValidateWebsite(string name, string url)
    {
        string cleanName = name?.Trim() ?? string.Empty;
        string cleanUrl = url?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(cleanName) && string.IsNullOrWhiteSpace(cleanUrl))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "سجل موقع فارغ تماماً بدون اسم أو رابط", "تأكد من توفر رابط أو اسم للموقع في الملف المصدر");
        }

        if (GarbageNumberRegex.IsMatch(cleanName) && string.IsNullOrWhiteSpace(cleanUrl))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "اسم الموقع مجرد أرقام عشوائية ولا يوجد رابط صالح", "أضف رابط النطاق أو صحح اسم الموقع");
        }

        if (string.IsNullOrWhiteSpace(cleanUrl))
        {
            return new ValidationOutcome(ImportStatus.NeedsReview, "الموقع يفتقر إلى رابط URL صالح", "أضف رابط الموقع أو تحقق من صحة النطاق");
        }

        return new ValidationOutcome(ImportStatus.Valid);
    }

    /// <summary>
    /// Validates WebsiteLogin enforcing Mandatory Correction 1:
    /// Missing password = REJECTED/SKIPPED unless explicitly proven SSO/Passkey/Passwordless.
    /// </summary>
    public static ValidationOutcome ValidateWebsiteLogin(
        string parentWebsite,
        string usernameOrEmail,
        string password,
        bool isExplicitSsoOrPasskey = false)
    {
        string user = usernameOrEmail?.Trim() ?? string.Empty;
        string pass = password?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(user) && string.IsNullOrWhiteSpace(pass))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "سجل دخول بدون هوية مستخدم وبدون كلمة مرور", "استبعاد السجل الفارغ");
        }

        if (string.IsNullOrWhiteSpace(user))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "حساب الدخول يفتقر إلى اسم مستخدم أو بريد إلكتروني صالح", "حدد اسم المستخدم أو البريد للحساب");
        }

        if (string.IsNullOrWhiteSpace(pass))
        {
            if (isExplicitSsoOrPasskey)
            {
                return new ValidationOutcome(ImportStatus.NeedsReview, "حساب مصادقة SSO أو مفتاح مرور (Passkey) بدون كلمة مرور تقليدية", "مراجعة نوع المصادقة واعتمادها");
            }

            // Mandatory Correction 1: STRICT MISSING-CREDENTIAL RULE
            return new ValidationOutcome(ImportStatus.Rejected, "كلمة المرور فارغة (حظر استيراد بيانات اعتماد ناقصة)", "توفير كلمة المرور أو تحديد نوع المصادقة البديلة");
        }

        return new ValidationOutcome(ImportStatus.Valid);
    }

    public static ValidationOutcome ValidateApplication(string appName, string? vendor = null)
    {
        string cleanApp = appName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(cleanApp))
        {
            if (!string.IsNullOrWhiteSpace(vendor))
            {
                // Mandatory Correction 14: Vendor-level context without Application -> Needs Review
                return new ValidationOutcome(ImportStatus.NeedsReview, "بيانات تابعة لشركة موردة دون تحديد اسم البرنامج", "تحديد اسم التطبيق التابع للشركة في ورقة المراجعة");
            }
            return new ValidationOutcome(ImportStatus.Rejected, "اسم التطبيق فارغ", "تحديد اسم التطبيق");
        }

        if (GarbageNumberRegex.IsMatch(cleanApp))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "اسم التطبيق مجرد أرقام عشوائية مجهولة", "تحديد اسم برنامج صالح");
        }

        return new ValidationOutcome(ImportStatus.Valid);
    }

    public static ValidationOutcome ValidateAppAccount(string parentApp, string userOrEmail, string password)
    {
        string user = userOrEmail?.Trim() ?? string.Empty;
        string pass = password?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(user) && string.IsNullOrWhiteSpace(pass))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "حساب تطبيق فارغ", "استبعاد السطر");
        }

        if (string.IsNullOrWhiteSpace(user))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "حساب التطبيق يفتقر إلى هوية الدخول", "تحديد اسم المستخدم أو البريد");
        }

        if (string.IsNullOrWhiteSpace(pass))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "كلمة مرور حساب التطبيق فارغة", "توفير كلمة المرور للحساب");
        }

        return new ValidationOutcome(ImportStatus.Valid);
    }

    public static ValidationOutcome ValidateLicense(string parentApp, string serial, string? activationCode = null)
    {
        string s = serial?.Trim() ?? string.Empty;
        string c = activationCode?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(s) && string.IsNullOrWhiteSpace(c))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "سجل ترخيص بدون رقم تسلسلي وبدون رمز تفعيل", "استبعاد السجل الفارغ");
        }

        return new ValidationOutcome(ImportStatus.Valid);
    }

    public static ValidationOutcome ValidateSecureNote(string title, string content)
    {
        string t = title?.Trim() ?? string.Empty;
        string c = content?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(t) && string.IsNullOrWhiteSpace(c))
        {
            return new ValidationOutcome(ImportStatus.Rejected, "ملاحظة آمنة فارغة تماماً", "استبعاد السجل");
        }

        if (string.IsNullOrWhiteSpace(t))
        {
            return new ValidationOutcome(ImportStatus.NeedsReview, "الملاحظة تفتقر لعنوان صريح", "تعيين عنوان معبر للملاحظة");
        }

        return new ValidationOutcome(ImportStatus.Valid);
    }

    /// <summary>
    /// Masks sensitive values for human-readable error reports and audit logs.
    /// Never reveals plaintext secrets in error outputs.
    /// </summary>
    public static string MaskSecret(string? secret)
    {
        if (string.IsNullOrEmpty(secret)) return string.Empty;
        string s = secret.Trim();
        if (s.Length <= 4) return "****";
        if (s.Length <= 8) return $"{s[..1]}****{s[^1..]}";
        return $"{s[..2]}******{s[^2..]}";
    }
}
