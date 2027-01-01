namespace InsightKeyHaven.Core.Models;

public sealed record AppAccount(
    string Id,
    string ApplicationId,
    string Label,
    string Email,
    string Username,
    string Password,
    string AccountId,
    string CustomerId,
    string Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? TotpSecret = null,
    IReadOnlyList<string>? RecoveryCodes = null
);
