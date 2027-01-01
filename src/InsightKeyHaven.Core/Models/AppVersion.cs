namespace InsightKeyHaven.Core.Models;

public sealed record AppVersion(
    string Id,
    string ApplicationId,
    string Version,
    string Edition,
    string Architecture,
    string Notes,
    DateTimeOffset CreatedAt
);
