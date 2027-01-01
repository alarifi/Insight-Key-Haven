using System;
using System.Collections.Generic;

namespace InsightKeyHaven.Core.Security;

public sealed record SecurityAuditReport(
    SecurityScoreSummary Summary,
    IReadOnlyList<PasswordHealthItem> Items,
    DateTimeOffset GeneratedAt
);
