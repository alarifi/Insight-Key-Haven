using System;
using System.Collections.Generic;

namespace InsightKeyHaven.Core.Models;

public sealed record VaultDocument(
    string Id,
    string Title,
    string FileName,
    string FileExtension,
    long FileSizeBytes,
    string Category,
    string Notes,
    IReadOnlyList<string> Tags,
    bool IsFavorite,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt
);
