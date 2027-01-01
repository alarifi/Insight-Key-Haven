namespace InsightKeyHaven.Core.Models;

public sealed record AppRecord(
    string Id,
    string Name,
    string Vendor,
    string ProductCode,
    string Category,
    string DownloadUrl,
    string ExecutablePath,
    string InstallPath,
    string Notes,
    IReadOnlyList<string> Tags,
    bool IsFavorite,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt,
    string? IconKey = null
);
