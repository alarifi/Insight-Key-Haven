namespace InsightKeyHaven.Core;

public sealed record DashboardSummary(
    int Websites,
    int Applications,
    int SerialsAndLicenses,
    int SecureNotes,
    int ExpiringLicenses,
    int ReusedPasswords,
    int UnassignedSerials,
    int Favorites,
    int TrashCount);
