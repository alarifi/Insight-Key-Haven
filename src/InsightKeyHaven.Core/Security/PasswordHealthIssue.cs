namespace InsightKeyHaven.Core.Security;

public enum PasswordHealthIssue
{
    None = 0,
    Missing = 1,
    VeryShort = 2,
    Weak = 3,
    Reused = 4,
    ObviousIdentifier = 5,
    Old = 6
}
