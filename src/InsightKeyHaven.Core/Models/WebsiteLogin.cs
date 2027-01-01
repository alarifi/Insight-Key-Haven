namespace InsightKeyHaven.Core.Models;

public sealed record WebsiteLogin(
    string Id,
    string WebsiteId,
    string Label,
    string Email,
    string Username,
    string Password,
    string AccountId,
    string TotpSecret,
    IReadOnlyList<string> RecoveryCodes,
    string Notes,
    bool IsFavorite,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);
