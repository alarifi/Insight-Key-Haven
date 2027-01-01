using System;

namespace InsightKeyHaven.Core.Models;

public sealed record AppSecret(
    string Id,
    string ApplicationId,
    string Label,
    string SecretType,
    string SecretValue,
    string Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);
