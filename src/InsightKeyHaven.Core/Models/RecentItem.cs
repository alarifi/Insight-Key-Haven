namespace InsightKeyHaven.Core.Models;

public sealed record RecentItem(
    string Id,
    VaultItemType ItemType,
    string DisplayName,
    DateTimeOffset AccessedAt
);
