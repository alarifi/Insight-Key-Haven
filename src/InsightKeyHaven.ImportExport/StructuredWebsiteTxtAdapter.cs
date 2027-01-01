using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class StructuredWebsiteTxtAdapter : IImportAdapter
{
    public string AdapterId => "structured_website_txt";
    public string DisplayNameAr => "مواقع ونماذج نصية مهيكلة (TXT)";

    public bool CanHandle(FileDetectionResult detection)
    {
        ArgumentNullException.ThrowIfNull(detection);
        return string.Equals(detection.DetectedAdapterId, AdapterId, StringComparison.OrdinalIgnoreCase);
    }

    private static readonly string[] LineSeparators = ["\r\n", "\r", "\n"];

    public async Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(detection);

        var result = new AdapterParseResult
        {
            AdapterId = AdapterId,
            SourceFile = Path.GetFileName(filePath)
        };

        var encoding = detection.Encoding ?? FileEncodingDetector.DetectEncoding(filePath);
        string text = await File.ReadAllTextAsync(filePath, encoding, ct);
        string[] lines = text.Split(LineSeparators, StringSplitOptions.None);

        var websiteCache = new Dictionary<string, ImportItem>(StringComparer.OrdinalIgnoreCase);

        // Process blocks
        var currentBlock = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.StartsWith("---", StringComparison.Ordinal) ||
               (string.IsNullOrWhiteSpace(line) && currentBlock.Count > 0 && currentBlock.Any(l => l.Contains(':'))))
            {
                ProcessBlock(currentBlock, result, websiteCache);
                currentBlock.Clear();
            }
            else if (!string.IsNullOrWhiteSpace(line))
            {
                if (line.Equals("Websites", StringComparison.OrdinalIgnoreCase) ||
                    line.Equals("My Web Accounts", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                currentBlock.Add(line);
            }
        }

        if (currentBlock.Count > 0)
        {
            ProcessBlock(currentBlock, result, websiteCache);
        }

        return result;
    }

    private static void ProcessBlock(List<string> block, AdapterParseResult result, Dictionary<string, ImportItem> websiteCache)
    {
        if (block.Count == 0) return;

        var rawDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var subLogins = new List<(string User, string Pass, string Desc)>();

        string currentSiteName = string.Empty;
        string currentSiteUrl = string.Empty;
        string currentComments = string.Empty;
        string currentPendingUser = string.Empty;
        string currentPendingPass = string.Empty;
        string currentPendingDesc = string.Empty;

        bool isHierarchicalMultiLogin = block.Any(l => l.StartsWith("Logins:", StringComparison.OrdinalIgnoreCase));

        foreach (var rawLine in block)
        {
            int colonIdx = rawLine.IndexOf(':');
            if (colonIdx < 0) continue;

            string key = rawLine[..colonIdx].Trim();
            string val = rawLine[(colonIdx + 1)..].Trim();

            if (isHierarchicalMultiLogin)
            {
                if (key.Equals("Account name", StringComparison.OrdinalIgnoreCase) || key.Equals("Website name", StringComparison.OrdinalIgnoreCase))
                {
                    // Clean off index prefixes like "(2) X" -> "X"
                    currentSiteName = Regex.Replace(val, @"^\(\d+\)\s*", string.Empty).Trim();
                }
                else if (key.Equals("Link", StringComparison.OrdinalIgnoreCase) || key.Equals("Website URL", StringComparison.OrdinalIgnoreCase))
                {
                    currentSiteUrl = val;
                }
                else if (key.Equals("Login", StringComparison.OrdinalIgnoreCase) || key.Equals("Username", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(currentPendingUser))
                    {
                        subLogins.Add((currentPendingUser, currentPendingPass, currentPendingDesc));
                        currentPendingPass = string.Empty;
                        currentPendingDesc = string.Empty;
                    }
                    currentPendingUser = val;
                }
                else if (key.Equals("Password", StringComparison.OrdinalIgnoreCase))
                {
                    currentPendingPass = val;
                }
                else if (key.Equals("Description", StringComparison.OrdinalIgnoreCase))
                {
                    currentPendingDesc = val;
                }
                else if (key.Equals("Comments", StringComparison.OrdinalIgnoreCase))
                {
                    currentComments = val;
                }
            }
            else
            {
                rawDict[key] = val;
            }
        }

        if (isHierarchicalMultiLogin)
        {
            if (!string.IsNullOrEmpty(currentPendingUser))
            {
                subLogins.Add((currentPendingUser, currentPendingPass, currentPendingDesc));
            }

            if (string.IsNullOrWhiteSpace(currentSiteName) && string.IsNullOrWhiteSpace(currentSiteUrl)) return;

            string siteKey = !string.IsNullOrWhiteSpace(currentSiteName) ? currentSiteName : currentSiteUrl;
            if (!websiteCache.TryGetValue(siteKey, out var parentSite))
            {
                parentSite = new ImportItem
                {
                    ItemType = ImportItemType.Website,
                    DisplayTitle = siteKey,
                    Url = currentSiteUrl,
                    Subtitle = currentSiteUrl,
                    SourceFile = result.SourceFile,
                    IsValid = true
                };
                websiteCache[siteKey] = parentSite;
                result.Items.Add(parentSite);
            }

            foreach (var sub in subLogins)
            {
                var valRes = StrictImportValidator.ValidateWebsiteLogin(parentSite.DisplayTitle, sub.User, sub.Pass);
                var loginItem = new ImportItem
                {
                    ItemType = ImportItemType.WebsiteLogin,
                    ParentTempId = parentSite.TempId,
                    ParentName = parentSite.DisplayTitle,
                    DisplayTitle = !string.IsNullOrWhiteSpace(sub.Desc) ? sub.Desc : sub.User,
                    UsernameOrEmail = sub.User,
                    PrimarySecret = sub.Pass,
                    Subtitle = sub.User,
                    Url = currentSiteUrl,
                    Notes = currentComments,
                    SourceFile = result.SourceFile,
                    IsValid = valRes.Status == ImportStatus.Valid,
                    NeedsReview = valRes.Status == ImportStatus.NeedsReview,
                    ReviewReason = valRes.Reason
                };
                result.Items.Add(loginItem);
            }
            return;
        }

        // Single / Standard block: Apply SemanticClassifier to realign shifted fields (Type C)
        var realigned = SemanticClassifier.RealignShiftedFields(rawDict);

        realigned.TryGetValue("Website name", out var siteName);
        realigned.TryGetValue("Website URL", out var siteUrl);
        realigned.TryGetValue("Login", out var loginUser);
        realigned.TryGetValue("Login name", out var loginName);
        realigned.TryGetValue("Password", out var password);
        realigned.TryGetValue("Comment", out var comment);

        if (string.IsNullOrWhiteSpace(siteName) && string.IsNullOrWhiteSpace(siteUrl) &&
            string.IsNullOrWhiteSpace(loginUser) && string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        string domainKey = !string.IsNullOrWhiteSpace(siteName) ? siteName : (!string.IsNullOrWhiteSpace(siteUrl) ? siteUrl : "موقع غير محدد");

        if (!websiteCache.TryGetValue(domainKey, out var websiteParent))
        {
            websiteParent = new ImportItem
            {
                ItemType = ImportItemType.Website,
                DisplayTitle = domainKey,
                Url = siteUrl ?? string.Empty,
                Subtitle = siteUrl ?? string.Empty,
                SourceFile = result.SourceFile,
                IsValid = true
            };
            websiteCache[domainKey] = websiteParent;
            result.Items.Add(websiteParent);
        }

        string userIdentifier = !string.IsNullOrWhiteSpace(loginUser) ? loginUser : (loginName ?? string.Empty);
        var validation = StrictImportValidator.ValidateWebsiteLogin(websiteParent.DisplayTitle, userIdentifier, password ?? string.Empty);

        var item = new ImportItem
        {
            ItemType = ImportItemType.WebsiteLogin,
            ParentTempId = websiteParent.TempId,
            ParentName = websiteParent.DisplayTitle,
            DisplayTitle = !string.IsNullOrWhiteSpace(loginName) ? loginName : (!string.IsNullOrWhiteSpace(userIdentifier) ? userIdentifier : $"حساب {websiteParent.DisplayTitle}"),
            UsernameOrEmail = userIdentifier,
            PrimarySecret = password ?? string.Empty,
            Subtitle = userIdentifier,
            Url = siteUrl ?? string.Empty,
            Notes = comment ?? string.Empty,
            SourceFile = result.SourceFile,
            IsValid = validation.Status == ImportStatus.Valid,
            NeedsReview = validation.Status == ImportStatus.NeedsReview,
            ReviewReason = validation.Reason
        };

        result.Items.Add(item);
    }
}
