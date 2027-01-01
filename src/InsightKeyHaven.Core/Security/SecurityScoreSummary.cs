namespace InsightKeyHaven.Core.Security;

public sealed record SecurityScoreSummary(
    int TotalAccounts,
    int StrongCount,
    int WeakCount,
    int ReusedCount,
    int MissingCount,
    int OldCount,
    int OverallScore,
    string RatingText
);
