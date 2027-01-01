namespace InsightKeyHaven.Core.Models;

public sealed record Website(
    string Id,
    string Name,
    string PrimaryUrl,
    IReadOnlyList<string> AdditionalUrls,
    string Notes,
    IReadOnlyList<string> Tags,
    bool IsFavorite,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt
);
