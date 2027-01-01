using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.ImportExport;

public enum DuplicateCategory
{
    None,
    ExactDuplicate,
    NearDuplicate,
    ConflictingDuplicate
}

public sealed record DuplicateAssessment(
    DuplicateCategory Category,
    string? Message = null,
    string? ConflictingSecretOldMasked = null,
    string? ConflictingSecretNewMasked = null
);

public static class DuplicateConflictEngine
{
    public static string NormalizeUrl(string? url)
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

    public static string NormalizeText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        string norm = text.Trim().ToLowerInvariant();
        return Regex.Replace(norm, @"\s+", " ");
    }

    public static string NormalizeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        return Regex.Replace(key, @"[\s\-]+", "").ToUpperInvariant();
    }

    /// <summary>
    /// Evaluates duplicate status between an incoming login and an existing login.
    /// Implements Mandatory Correction 2:
    /// - Exact match -> ExactDuplicate
    /// - Near match (minor spacing/casing) -> NearDuplicate (Needs Review if entity identity differs)
    /// - Conflicting match (same parent and identity, but different password) -> ConflictingDuplicate (Needs Review, never overwrite)
    /// </summary>
    public static DuplicateAssessment AssessLogin(
        string newParentWebsite,
        string newUsername,
        string newPassword,
        string existingParentWebsite,
        string existingUsername,
        string existingPassword)
    {
        bool sameParent = string.Equals(NormalizeUrl(newParentWebsite), NormalizeUrl(existingParentWebsite), StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(NormalizeText(newParentWebsite), NormalizeText(existingParentWebsite), StringComparison.OrdinalIgnoreCase);

        if (!sameParent)
        {
            return new DuplicateAssessment(DuplicateCategory.None);
        }

        bool sameUserExact = string.Equals(newUsername?.Trim(), existingUsername?.Trim(), StringComparison.OrdinalIgnoreCase);
        bool sameUserNear = string.Equals(NormalizeText(newUsername), NormalizeText(existingUsername), StringComparison.OrdinalIgnoreCase);

        if (!sameUserExact && !sameUserNear)
        {
            return new DuplicateAssessment(DuplicateCategory.None);
        }

        bool samePass = string.Equals(newPassword, existingPassword, StringComparison.Ordinal);

        if (sameUserExact && samePass)
        {
            return new DuplicateAssessment(DuplicateCategory.ExactDuplicate, "سجل دخول مطابق تماماً موجود مسبقاً");
        }

        if (sameUserExact && !samePass)
        {
            // Mandatory Correction 2: Conflicting duplicate must NEVER overwrite silently!
            return new DuplicateAssessment(
                DuplicateCategory.ConflictingDuplicate,
                "تعارض في كلمة المرور لحساب موجود (اسم مستخدم مطابق مع كلمة مرور مختلفة)",
                StrictImportValidator.MaskSecret(existingPassword),
                StrictImportValidator.MaskSecret(newPassword));
        }

        // Near duplicate in user identity
        return new DuplicateAssessment(DuplicateCategory.NearDuplicate, "تطابق تقريبي في هوية المستخدم يتطلب مراجعة");
    }

    public static DuplicateAssessment AssessLicense(
        string newParentApp,
        string newKey,
        string existingParentApp,
        string existingKey)
    {
        bool sameApp = string.Equals(NormalizeText(newParentApp), NormalizeText(existingParentApp), StringComparison.OrdinalIgnoreCase);
        if (!sameApp)
        {
            return new DuplicateAssessment(DuplicateCategory.None);
        }

        string normNewKey = NormalizeKey(newKey);
        string normExistKey = NormalizeKey(existingKey);

        if (string.Equals(normNewKey, normExistKey, StringComparison.OrdinalIgnoreCase))
        {
            return new DuplicateAssessment(DuplicateCategory.ExactDuplicate, "مفتاح ترخيص مكرر لنفس التطبيق");
        }

        return new DuplicateAssessment(DuplicateCategory.None);
    }
}
