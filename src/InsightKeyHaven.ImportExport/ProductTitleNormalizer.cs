using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace InsightKeyHaven.ImportExport;

public sealed record NormalizedProductInfo(
    string RawTitle,
    string Vendor,
    string ApplicationName,
    string Version,
    string Edition,
    double Confidence
);

public static class ProductTitleNormalizer
{
    private static readonly HashSet<string> KnownVendors = new(StringComparer.OrdinalIgnoreCase)
    {
        "Adobe", "Microsoft", "SoftOrbits", "Aiseesoft", "Ascomp", "4Easysoft", "JetBrains",
        "Autodesk", "Apple", "Google", "Kaspersky", "Bitdefender", "IObit", "Ashampoo",
        "Franzis", "Aomei", "Audials", "EaseUS", "Wondershare", "Tenorshare", "PassFab",
        "Acronis", "Malwarebytes", "Avast", "AVG", "Norton", "Symantec", "Corel", "CyberLink",
        "MAGIX", "Movavi", "Nero", "TechSmith", "WinZip", "WinRAR", "IDM", "VMware", "Oracle",
        "AnyDesk", "TeamViewer", "NordVPN", "ExpressVPN", "CCleaner", "Piriform", "Abelssoft",
        "Glarysoft", "Macrorit", "MiniTool", "DoYourData", "Hasleo", "Vovsoft", "WonderFox", "Leawo"
    };

    private static readonly Regex VersionRegex = new(
        @"\b(?:v|ver|version)?\s*(\d+(?:\.\d+)+|\b20\d\d\b|\b\d{1,2}\b(?=\s*(?:pro|plus|key|keys|$)))",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex EditionRegex = new(
        @"\b(Professional|Pro|Ultimate|Enterprise|Home|Premium|Standard|Plus|Platinum|Suite)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex KeySuffixRegex = new(
        @"\s+(?:keys?|serials?|codes?|lic(?:ense)?)\s*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static NormalizedProductInfo Normalize(string rawTitle, string? containerVendorHint = null)
    {
        if (string.IsNullOrWhiteSpace(rawTitle))
        {
            return new NormalizedProductInfo(string.Empty, containerVendorHint ?? string.Empty, string.Empty, string.Empty, string.Empty, 0.0);
        }

        string raw = rawTitle.Trim();
        // Remove trailing bracket e.g. "[SoftOrbits Photo Background Remover"
        if (raw.StartsWith('[') || raw.StartsWith('【')) raw = raw.TrimStart('[', '【').Trim();
        if (raw.EndsWith(']') || raw.EndsWith('】')) raw = raw.TrimEnd(']', '】').Trim();

        string working = raw;

        // Strip file extensions like .ini, .txt, .csv, .cfg
        if (working.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) ||
            working.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
            working.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ||
            working.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
        {
            working = Path.GetFileNameWithoutExtension(working);
        }

        // Clean off trailing "key" or "keys"
        working = KeySuffixRegex.Replace(working, string.Empty).Trim();

        string detectedVendor = string.Empty;
        string detectedVersion = string.Empty;
        string detectedEdition = string.Empty;

        // 1. Detect Vendor
        foreach (var vendor in KnownVendors)
        {
            if (working.StartsWith(vendor, StringComparison.OrdinalIgnoreCase))
            {
                detectedVendor = vendor;
                working = working[vendor.Length..].Trim().TrimStart('-', ':', '.');
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(detectedVendor) && !string.IsNullOrWhiteSpace(containerVendorHint))
        {
            detectedVendor = containerVendorHint.Trim();
        }

        // 2. Detect Edition
        var editionMatch = EditionRegex.Match(working);
        if (editionMatch.Success)
        {
            detectedEdition = editionMatch.Value;
            working = working.Remove(editionMatch.Index, editionMatch.Length).Trim();
        }

        // 3. Detect Version
        var verMatch = VersionRegex.Match(working);
        if (verMatch.Success)
        {
            detectedVersion = verMatch.Groups[1].Value;
            // Remove the version string from working name
            working = working.Remove(verMatch.Index, verMatch.Length).Trim();
        }
        else
        {
            // Detect version in key prefix e.g. BKG9-XXXX-YYYY
            var keyPrefixMatch = Regex.Match(working, @"^[A-Za-z]{2,5}(\d+)-");
            if (keyPrefixMatch.Success)
            {
                detectedVersion = keyPrefixMatch.Groups[1].Value;
            }
        }

        // Clean up redundant punctuation and whitespace in app name
        working = Regex.Replace(working, @"\s+", " ").Trim(' ', '-', '.', '_');

        if (string.IsNullOrWhiteSpace(working))
        {
            working = raw;
        }

        double confidence = 0.70;
        if (!string.IsNullOrWhiteSpace(detectedVendor)) confidence += 0.15;
        if (!string.IsNullOrWhiteSpace(detectedVersion)) confidence += 0.10;

        return new NormalizedProductInfo(raw, detectedVendor, working, detectedVersion, detectedEdition, Math.Min(0.99, confidence));
    }

    /// <summary>
    /// Extracts version number hint from license key prefix.
    /// E.g. "BKG9-UGMZZ-..." -> "9", "BKG10-ZGVJL-..." -> "10", "MUP5-..." -> "5".
    /// </summary>
    public static string ExtractVersionFromKeyPrefix(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        var match = Regex.Match(key.Trim(), @"^[A-Z]+(\d{1,2})-", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return match.Groups[1].Value;
        }
        return string.Empty;
    }
}
