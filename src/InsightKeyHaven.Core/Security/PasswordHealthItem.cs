using System.Collections.Generic;

namespace InsightKeyHaven.Core.Security;

public sealed record PasswordHealthItem(
    string TargetId,
    VaultItemType ItemType,
    string Title,
    string AccountIdentifier,
    PasswordStrength Strength,
    IReadOnlyList<PasswordHealthIssue> Issues,
    int CharacterLength,
    double Entropy
);
