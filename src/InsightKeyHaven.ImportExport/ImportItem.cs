using System;
using System.Collections.Generic;

namespace InsightKeyHaven.ImportExport;

public sealed class ImportItem
{
    public Guid TempId { get; set; } = Guid.NewGuid();
    public Guid? ParentTempId { get; set; }
    public ImportItemType ItemType { get; set; }
    public string ParentName { get; set; } = string.Empty;
    public string DisplayTitle { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string Serial { get; set; } = string.Empty;
    public string ActivationCode { get; set; } = string.Empty;
    public string PrimarySecret { get; set; } = string.Empty;
    public string MaskedSecret => !string.IsNullOrEmpty(PrimarySecret) ? (IsSecretRevealed ? PrimarySecret : "••••••••") : "—";
    public bool IsSecretRevealed { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string AccountId { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string TotpSecret { get; set; } = string.Empty;
    public IReadOnlyList<string> RecoveryCodes { get; set; } = Array.Empty<string>();
    public string UsernameOrEmail { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string LicenseType { get; set; } = "Giveaway";
    public string? RegisteredEmail { get; set; }
    public InsightKeyHaven.Core.Models.EmailRequirement EmailRequirement { get; set; } = InsightKeyHaven.Core.Models.EmailRequirement.NotRequired;
    public string? Version { get; set; }
    public string? Edition { get; set; }
    public string SourceFile { get; set; } = string.Empty;
    public int SourceLine { get; set; }
    public string Vendor { get; set; } = string.Empty;
    public string? ExistingItemId { get; set; }
    public string? ExistingParentId { get; set; }
    public Guid? DuplicateOfTempId { get; set; }
    public Dictionary<string, string> ExtraFields { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsValid { get; set; } = true;
    public string? ValidationError { get; set; }

    public bool NeedsReview { get; set; }
    public string? ReviewReason { get; set; }

    public bool IsDuplicate { get; set; }
    public string? DuplicateReason { get; set; }
    public DuplicateResolution ActionOnDuplicate { get; set; } = DuplicateResolution.Skip;

    public bool IsSelectedForImport { get; set; } = true;
}
