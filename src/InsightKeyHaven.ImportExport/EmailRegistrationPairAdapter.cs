using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed class EmailRegistrationPairAdapter : IImportAdapter
{
    public string AdapterId => "email_reg_pair";
    public string DisplayNameAr => "أزواج البريد الإلكتروني ورمز التفعيل (Email + Code)";

    public bool CanHandle(FileDetectionResult detection)
    {
        ArgumentNullException.ThrowIfNull(detection);
        return string.Equals(detection.DetectedAdapterId, AdapterId, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<AdapterParseResult> ParseAsync(string filePath, FileDetectionResult detection, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(detection);

        var result = new AdapterParseResult
        {
            AdapterId = AdapterId,
            SourceFile = Path.GetFileName(filePath)
        };

        var encoding = detection.Encoding ?? FileEncodingDetector.DetectEncoding(filePath);
        string[] rawLines = await File.ReadAllLinesAsync(filePath, encoding, ct);

        string appName = ExtractAppNameFromFileName(Path.GetFileNameWithoutExtension(filePath));

        var appParent = new ImportItem
        {
            ItemType = ImportItemType.Application,
            DisplayTitle = appName,
            Subtitle = string.Empty,
            SourceFile = result.SourceFile,
            IsValid = true
        };
        result.Items.Add(appParent);

        string? pendingEmail = null;
        string? pendingCode = null;
        int consecutiveEmails = 0;

        void ProcessEmail(string emailVal)
        {
            if (!string.IsNullOrEmpty(pendingCode))
            {
                AddLicenseItem(result, appParent, emailVal, pendingCode, consecutiveEmails > 0);
                pendingCode = null;
                pendingEmail = null;
                consecutiveEmails = 0;
            }
            else
            {
                if (!string.IsNullOrEmpty(pendingEmail))
                {
                    consecutiveEmails++;
                }
                pendingEmail = emailVal;
            }
        }

        void ProcessCode(string codeVal)
        {
            if (!string.IsNullOrEmpty(pendingEmail))
            {
                AddLicenseItem(result, appParent, pendingEmail, codeVal, consecutiveEmails > 0);
                pendingEmail = null;
                pendingCode = null;
                consecutiveEmails = 0;
            }
            else if (!string.IsNullOrEmpty(pendingCode))
            {
                AddLicenseItem(result, appParent, null, pendingCode, false);
                pendingCode = codeVal;
            }
            else
            {
                pendingCode = codeVal;
            }
        }

        foreach (var rawLine in rawLines)
        {
            string line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith(';') || line.StartsWith('#') || line.StartsWith("//", StringComparison.Ordinal)) continue;
            if (line.StartsWith('[') && line.EndsWith(']')) continue;

            // Check labeled email lines
            if (line.StartsWith("Email:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Reg email:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("User:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Username:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("البريد:", StringComparison.OrdinalIgnoreCase))
            {
                string emailVal = line[(line.IndexOf(':') + 1)..].Trim();
                ProcessEmail(emailVal);
                continue;
            }

            // Check labeled code lines
            if (line.StartsWith("Registration code:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Reg code:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Serial:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Code:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Key:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("المفتاح:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("السيريال:", StringComparison.OrdinalIgnoreCase))
            {
                string codeVal = line[(line.IndexOf(':') + 1)..].Trim();
                ProcessCode(codeVal);
                continue;
            }

            // Check unlabeled lines
            if ((line.Contains('@', StringComparison.Ordinal) && line.Contains('.', StringComparison.Ordinal) && !line.Contains(' ', StringComparison.Ordinal)) ||
                line.Contains("any email", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("any mail", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("أي بريد", StringComparison.OrdinalIgnoreCase))
            {
                ProcessEmail(line);
            }
            else
            {
                // Likely a license code line
                ProcessCode(line);
            }
        }

        if (!string.IsNullOrEmpty(pendingCode))
        {
            AddLicenseItem(result, appParent, pendingEmail, pendingCode, consecutiveEmails > 0);
            pendingEmail = null;
            pendingCode = null;
        }

        if (!string.IsNullOrEmpty(pendingEmail))
        {
            var incompleteItem = new ImportItem
            {
                ItemType = ImportItemType.AppAccount,
                ParentTempId = appParent.TempId,
                ParentName = appParent.DisplayTitle,
                DisplayTitle = pendingEmail,
                UsernameOrEmail = pendingEmail,
                Subtitle = "بريد بدون رمز تفعيل",
                SourceFile = result.SourceFile,
                IsValid = false,
                ValidationError = "رمز التفعيل مفقود",
                NeedsReview = true,
                ReviewReason = "بريد إلكتروني مسجل دون رمز تفعيل مطابق"
            };
            result.Items.Add(incompleteItem);
        }

        return result;
    }

    private static void AddLicenseItem(AdapterParseResult result, ImportItem appParent, string? email, string code, bool hadDuplicateEmail)
    {
        var emailReq = InsightKeyHaven.Core.Models.EmailRequirement.NotRequired;
        string? regEmail = email;
        if (!string.IsNullOrEmpty(email))
        {
            if (email.Contains("any email", StringComparison.OrdinalIgnoreCase) ||
                email.Contains("any mail", StringComparison.OrdinalIgnoreCase) ||
                email.Contains("أي بريد", StringComparison.OrdinalIgnoreCase))
            {
                emailReq = InsightKeyHaven.Core.Models.EmailRequirement.AnyEmail;
                regEmail = null;
            }
            else
            {
                emailReq = InsightKeyHaven.Core.Models.EmailRequirement.Specific;
            }
        }

        var lic = new ImportItem
        {
            ItemType = ImportItemType.LicenseEntry,
            ParentTempId = appParent.TempId,
            ParentName = appParent.DisplayTitle,
            DisplayTitle = $"ترخيص {appParent.DisplayTitle}",
            PrimarySecret = code,
            Subtitle = !string.IsNullOrEmpty(email) ? email : code,
            UsernameOrEmail = email ?? string.Empty,
            RegisteredEmail = regEmail,
            EmailRequirement = emailReq,
            Notes = !string.IsNullOrEmpty(email) ? $"Email: {email}" : string.Empty,
            SourceFile = result.SourceFile,
            IsValid = !string.IsNullOrWhiteSpace(code)
        };

        if (string.IsNullOrWhiteSpace(email))
        {
            lic.NeedsReview = true;
            lic.ReviewReason = "مفتاح بدون بريد إلكتروني مسجل";
        }
        else if (hadDuplicateEmail)
        {
            lic.NeedsReview = true;
            lic.ReviewReason = "تم رصد تكرار بريد إلكتروني قبل رمز التسجيل";
        }

        result.Items.Add(lic);
    }

    private static string ExtractAppNameFromFileName(string nameWithoutExt)
    {
        string cleaned = Regex.Replace(nameWithoutExt, @"\s+KEYS?", "", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\s+All\s+Products", "", RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"\s*\(\d+\)", "");
        return cleaned.Trim();
    }
}