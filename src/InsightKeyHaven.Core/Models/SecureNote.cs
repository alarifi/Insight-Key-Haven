namespace InsightKeyHaven.Core.Models;

public sealed record SecureNote(
    string Id,
    string Title,
    string SecretType,
    string SecretValue,
    string Environment,
    string Notes,
    IReadOnlyList<string> Tags,
    bool IsFavorite,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt
);
