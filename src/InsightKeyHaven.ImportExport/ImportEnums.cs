namespace InsightKeyHaven.ImportExport;

public enum ConfidenceLevel
{
    Low,
    Medium,
    High
}

public enum ImportItemType
{
    Website,
    WebsiteLogin,
    Application,
    AppAccount,
    LicenseEntry,
    AppSecret,
    SecureNote
}

public enum DuplicateResolution
{
    Skip,
    Overwrite,
    ImportAsDuplicate
}
