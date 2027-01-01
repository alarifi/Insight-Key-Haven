namespace InsightKeyHaven.Core.Security;

public sealed record PasswordGeneratorOptions(
    int Length = 16,
    bool IncludeUppercase = true,
    bool IncludeLowercase = true,
    bool IncludeNumbers = true,
    bool IncludeSymbols = true,
    bool ExcludeAmbiguous = false
);
