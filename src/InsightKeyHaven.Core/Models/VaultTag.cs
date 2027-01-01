namespace InsightKeyHaven.Core.Models;

public sealed record VaultTag(
    string Id,
    string Name,
    DateTimeOffset CreatedAt
);
