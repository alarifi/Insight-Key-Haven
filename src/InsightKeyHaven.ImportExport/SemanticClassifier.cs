using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace InsightKeyHaven.ImportExport;

public enum SemanticType
{
    Unknown,
    Url,
    Domain,
    Email,
    Username,
    AccountId,
    Password,
    Secret,
    Vendor,
    ApplicationName,
    Serial,
    LicenseKey,
    ActivationCode,
    RegistrationCode,
    Note
}

public sealed record SemanticClassification(
    SemanticType DetectedType,
    double Confidence,
    string Value,
    string? SuggestedTarget = null
);

public static class SemanticClassifier
{
    private static readonly Regex EmailRegex = new(
        @"^[a-zA-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex DomainRegex = new(
        @"^(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,}$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex DashedSerialRegex = new(
        @"^[A-Z0-9]{4,6}(-[A-Z0-9]{4,6}){2,6}$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex HexRegistrationCodeRegex = new(
        @"^[0-9a-fA-F]{32,64}$",
        RegexOptions.Compiled);

    public static SemanticClassification Classify(string rawValue, string? sourceLabel = null, string? sectionContext = null)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return new SemanticClassification(SemanticType.Unknown, 0.0, string.Empty);
        }

        string val = rawValue.Trim();
        string label = sourceLabel?.Trim().ToLowerInvariant() ?? string.Empty;
        string context = sectionContext?.Trim().ToLowerInvariant() ?? string.Empty;

        // 1. URL Detection (highest confidence)
        if (val.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            val.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            val.StartsWith("android://", StringComparison.OrdinalIgnoreCase) ||
            val.StartsWith("chrome://", StringComparison.OrdinalIgnoreCase))
        {
            return new SemanticClassification(SemanticType.Url, 0.99, val, "WebsiteUrl");
        }

        // 2. Email Detection
        if (EmailRegex.IsMatch(val))
        {
            double conf = label.Contains("email", StringComparison.OrdinalIgnoreCase) ? 0.98 : 0.90;
            return new SemanticClassification(SemanticType.Email, conf, val, "Email");
        }

        // 3. Domain Detection (e.g. www.google.com, example.org)
        if (DomainRegex.IsMatch(val) || (val.StartsWith("www.", StringComparison.OrdinalIgnoreCase) && val.Length > 6))
        {
            return new SemanticClassification(SemanticType.Domain, 0.92, val, "WebsiteUrl");
        }

        // 4. Hexadecimal Registration Code (e.g. 64-char Aiseesoft / 4Easysoft keys)
        if (HexRegistrationCodeRegex.IsMatch(val))
        {
            double conf = 0.95;
            return new SemanticClassification(SemanticType.RegistrationCode, conf, val, "ActivationCode");
        }

        // 5. Dashed Serial / Product Key (e.g. DUP1-GNETJ-APQVB-HMQSU or XXXX-XXXX-XXXX)
        if (DashedSerialRegex.IsMatch(val))
        {
            return new SemanticClassification(SemanticType.Serial, 0.95, val, "Serial");
        }

        // 6. Explicit Label Context
        if (!string.IsNullOrEmpty(label))
        {
            if (label.Contains("password", StringComparison.OrdinalIgnoreCase) || label == "pass" || label == "pwd")
            {
                // Verify it's not actually a URL or Email
                if (!val.Contains('@', StringComparison.Ordinal) && !val.Contains("://", StringComparison.Ordinal))
                {
                    return new SemanticClassification(SemanticType.Password, 0.90, val, "Password");
                }
            }

            if (label.Contains("serial", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("registration code", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("license key", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("reg code", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("product key", StringComparison.OrdinalIgnoreCase))
            {
                return new SemanticClassification(SemanticType.LicenseKey, 0.90, val, "Serial");
            }

            if (label.Contains("customer id", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("account id", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("user id", StringComparison.OrdinalIgnoreCase))
            {
                return new SemanticClassification(SemanticType.AccountId, 0.90, val, "CustomerId");
            }

            if (label.Contains("username", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("login", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("user", StringComparison.OrdinalIgnoreCase))
            {
                return new SemanticClassification(SemanticType.Username, 0.85, val, "Username");
            }

            if (label.Contains("website name", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("account name", StringComparison.OrdinalIgnoreCase) ||
                label == "website")
            {
                return new SemanticClassification(SemanticType.ApplicationName, 0.80, val, "WebsiteName");
            }
        }

        // 7. Numeric IDs (Customer ID vs Serial)
        if (Regex.IsMatch(val, @"^\d{6,14}$"))
        {
            if (label.Contains("customer", StringComparison.OrdinalIgnoreCase) ||
                label.Contains("account", StringComparison.OrdinalIgnoreCase))
            {
                return new SemanticClassification(SemanticType.AccountId, 0.92, val, "CustomerId");
            }
            return new SemanticClassification(SemanticType.AccountId, 0.70, val, "AccountId");
        }

        // 8. License key pattern fallback (contains hyphens and length > 12)
        if (val.Contains('-', StringComparison.Ordinal) && val.Length >= 12 && !val.Contains(' ', StringComparison.Ordinal))
        {
            return new SemanticClassification(SemanticType.LicenseKey, 0.80, val, "Serial");
        }

        return new SemanticClassification(SemanticType.Unknown, 0.30, val);
    }

    /// <summary>
    /// Realigns shifted blocks (Type C) where labels in source file are shifted or swapped.
    /// Example: Website Name contains Email, Website URL contains Password, Login contains Domain, Password contains URL.
    /// </summary>
    public static IDictionary<string, string> RealignShiftedFields(IDictionary<string, string> rawFields)
    {
        var result = new Dictionary<string, string>(rawFields, StringComparer.OrdinalIgnoreCase);

        rawFields.TryGetValue("Website name", out var rawName);
        rawFields.TryGetValue("Website URL", out var rawUrl);
        rawFields.TryGetValue("Login", out var rawLogin);
        rawFields.TryGetValue("Password", out var rawPass);

        // Check for Type C signature:
        // rawPass is URL, rawName is Email, rawLogin is Domain/Name, rawUrl is Password
        bool passIsUrl = rawPass != null && (rawPass.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                            rawPass.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                                            rawPass.StartsWith("android://", StringComparison.OrdinalIgnoreCase));

        bool nameIsEmail = rawName != null && EmailRegex.IsMatch(rawName.Split(' ')[0]);

        if (passIsUrl && nameIsEmail)
        {
            // Realign shifted fields
            result["Website URL"] = rawPass!;
            result["Website name"] = !string.IsNullOrWhiteSpace(rawLogin) ? rawLogin! : "Website";
            result["Login"] = rawName!;
            result["Password"] = rawUrl ?? string.Empty;
        }

        return result;
    }
}
