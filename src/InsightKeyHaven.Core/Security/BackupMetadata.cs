using System;

namespace InsightKeyHaven.Core.Security;

public sealed record BackupMetadata(
    string AppVersion,
    int SchemaVersion,
    DateTimeOffset CreatedAt,
    long DatabaseSizeBytes,
    string Magic = "IKHVAULT"
);
