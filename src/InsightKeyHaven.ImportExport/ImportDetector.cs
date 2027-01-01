using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public static class ImportDetector
{
    public static async Task<FileDetectionResult> DetectAsync(string filePath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var result = new FileDetectionResult
        {
            FilePath = filePath,
            FileName = Path.GetFileName(filePath)
        };

        if (!File.Exists(filePath))
        {
            result.SummaryAr = "الملف غير موجود";
            result.Confidence = ConfidenceLevel.Low;
            return result;
        }

        if (Path.GetExtension(filePath).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            result.DetectedAdapterId = "manual_mapping";
            result.DetectedFormatName = "Excel — تعيين الأعمدة";
            result.SummaryAr = "تحديد معنى الأعمدة ومعاينة التصنيف قبل الحفظ";
            return result;
        }
        result.Encoding = FileEncodingDetector.DetectEncoding(filePath);

        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        string fileName = Path.GetFileName(filePath).ToLowerInvariant();

        if (ext == ".zip")
        {
            result.DetectedAdapterId = "archive_zip";
            result.DetectedFormatName = "أرشيف ملفات مضغوط (ZIP Archive)";
            result.SummaryAr = "أرشيف يحتوي على ملفات متعددة يتم فحصها بشكل آمن ومحمي";
            result.Confidence = ConfidenceLevel.High;
            result.EstimatedItemCount = 1;
            return result;
        }

        var lines = new List<string>();
        using (var reader = new StreamReader(filePath, result.Encoding))
        {
            for (int i = 0; i < 100; i++)
            {
                var line = await reader.ReadLineAsync(ct);
                if (line == null) break;
                lines.Add(line);
            }
        }

        var nonBlankLines = lines.Select(l => l.Trim()).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (nonBlankLines.Count == 0)
        {
            result.DetectedAdapterId = "manual_mapping";
            result.DetectedFormatName = "ملف فارغ";
            result.SummaryAr = "الملف فارغ";
            result.Confidence = ConfidenceLevel.Low;
            result.EstimatedItemCount = 0;
            return result;
        }

        // 0. Check JSON formats
        if (ext == ".json" || (nonBlankLines.Count > 0 && nonBlankLines[0].TrimStart().StartsWith('{')))
        {
            var sample = string.Join(" ", nonBlankLines.Take(15));
            if (sample.Contains("\"items\"", StringComparison.OrdinalIgnoreCase) &&
                (sample.Contains("\"login\"", StringComparison.OrdinalIgnoreCase) || sample.Contains("\"folders\"", StringComparison.OrdinalIgnoreCase) || sample.Contains("\"password\"", StringComparison.OrdinalIgnoreCase)))
            {
                result.DetectedAdapterId = "bitwarden_json";
                result.DetectedFormatName = "تصدير Bitwarden (JSON)";
                result.SummaryAr = "بيانات اعتماد وملاحظات مستخرجة من Bitwarden";
                result.Confidence = ConfidenceLevel.High;
                result.EstimatedItemCount = 10;
                return result;
            }
        }

        // 1. Check CSV formats
        if (ext == ".csv" || (lines.Count > 0 && lines[0].Contains(',', StringComparison.Ordinal)))
        {
            string header = lines[0].ToLowerInvariant();

            if (header.Contains("record_type", StringComparison.OrdinalIgnoreCase) ||
                (header.Contains("website_name", StringComparison.OrdinalIgnoreCase) && header.Contains("app_name", StringComparison.OrdinalIgnoreCase)))
            {
                result.DetectedAdapterId = "canonical_csv";
                result.DetectedFormatName = "CSV قياسي (Insight KeyHaven)";
                result.SummaryAr = "ملف تصدير قياسي يحتوي على مواقع وتطبيقات وتراخيص وملاحظات";
                result.Confidence = ConfidenceLevel.High;
                result.EstimatedItemCount = CountCsvRows(filePath, result.Encoding);
                return result;
            }

            if (header.Contains("login_uri", StringComparison.OrdinalIgnoreCase) || header.Contains("login_username", StringComparison.OrdinalIgnoreCase))
            {
                result.DetectedAdapterId = "bitwarden_csv";
                result.DetectedFormatName = "Bitwarden Passwords (CSV)";
                result.SummaryAr = "بيانات اعتماد وحسابات مستخرجة من تطبيق Bitwarden";
                result.Confidence = ConfidenceLevel.High;
                result.EstimatedItemCount = CountCsvRows(filePath, result.Encoding);
                return result;
            }

            if (header.Contains("group", StringComparison.OrdinalIgnoreCase) && header.Contains("title", StringComparison.OrdinalIgnoreCase) && header.Contains("password", StringComparison.OrdinalIgnoreCase))
            {
                result.DetectedAdapterId = "keepass_csv";
                result.DetectedFormatName = "KeePass Database (CSV)";
                result.SummaryAr = "قاعدة بيانات حسابات ومجموعات مستخرجة من KeePass";
                result.Confidence = ConfidenceLevel.High;
                result.EstimatedItemCount = CountCsvRows(filePath, result.Encoding);
                return result;
            }

            if ((header.Contains("otp", StringComparison.OrdinalIgnoreCase) || header.Contains("one-time password", StringComparison.OrdinalIgnoreCase)) &&
                (header.Contains("username", StringComparison.OrdinalIgnoreCase) || header.Contains("password", StringComparison.OrdinalIgnoreCase)))
            {
                result.DetectedAdapterId = "onepassword_csv";
                result.DetectedFormatName = "1Password Passwords (CSV)";
                result.SummaryAr = "بيانات اعتماد وحسابات مستخرجة من 1Password";
                result.Confidence = ConfidenceLevel.High;
                result.EstimatedItemCount = CountCsvRows(filePath, result.Encoding);
                return result;
            }

            if (header.Contains("url", StringComparison.OrdinalIgnoreCase) &&
                header.Contains("password", StringComparison.OrdinalIgnoreCase) &&
                (header.Contains("username", StringComparison.OrdinalIgnoreCase) || header.Contains("name", StringComparison.OrdinalIgnoreCase)))
            {
                if (fileName.Contains("edge", StringComparison.OrdinalIgnoreCase))
                {
                    result.DetectedAdapterId = "edge_csv";
                    result.DetectedFormatName = "Microsoft Edge Passwords (CSV)";
                    result.SummaryAr = "كلمات مرور ومواقع مستخرجة من متصفح مايكروسوفت إيدج";
                    result.Confidence = ConfidenceLevel.High;
                }
                else if (fileName.Contains("chrome", StringComparison.OrdinalIgnoreCase))
                {
                    result.DetectedAdapterId = "chrome_csv";
                    result.DetectedFormatName = "Google Chrome Passwords (CSV)";
                    result.SummaryAr = "كلمات مرور ومواقع مستخرجة من متصفح جوجل كروم";
                    result.Confidence = ConfidenceLevel.High;
                }
                else
                {
                    result.DetectedAdapterId = "edge_csv";
                    result.DetectedFormatName = "Browser Passwords (CSV)";
                    result.SummaryAr = "بيانات اعتماد وكلمات مرور متصفح ويب";
                    result.Confidence = ConfidenceLevel.Medium;
                }
                result.EstimatedItemCount = CountCsvRows(filePath, result.Encoding);
                return result;
            }
        }

        if (ext is ".csv" or ".tsv")
        {
            result.DetectedAdapterId = "manual_mapping";
            result.DetectedFormatName = "جدول مخصص — تعيين الأعمدة";
            result.SummaryAr = "راجع معنى الأعمدة لتصنيف الصفوف وربطها";
            return result;
        }

        // 2. Check Structured Website TXT format
        bool hasWebsiteLabels = nonBlankLines.Any(l => l.StartsWith("Website name:", StringComparison.OrdinalIgnoreCase) ||
                                                       l.StartsWith("Website URL:", StringComparison.OrdinalIgnoreCase));
        if (hasWebsiteLabels)
        {
            result.DetectedAdapterId = "structured_website_txt";
            result.DetectedFormatName = "قوائم مواقع منظمة (Structured TXT)";
            result.SummaryAr = "بيانات مواقع وحسابات مهيكلة ومفصولة بنماذج";
            result.Confidence = ConfidenceLevel.High;
            result.EstimatedItemCount = nonBlankLines.Count(l => l.StartsWith("Website name:", StringComparison.OrdinalIgnoreCase));
            if (result.EstimatedItemCount == 0) result.EstimatedItemCount = 1;
            return result;
        }

        // 3. Check Email + Registration Code Pairs
        bool hasRegCodeLabels = nonBlankLines.Any(l => l.StartsWith("Registration code:", StringComparison.OrdinalIgnoreCase) ||
                                                       l.StartsWith("Reg code:", StringComparison.OrdinalIgnoreCase));
        bool hasAlternatingEmails = nonBlankLines.Count >= 2 &&
                                    nonBlankLines[0].Contains('@', StringComparison.Ordinal) &&
                                    nonBlankLines[0].Contains('.', StringComparison.Ordinal) &&
                                    IsLikelyLicenseKey(nonBlankLines[1]);

        if (hasRegCodeLabels || hasAlternatingEmails)
        {
            result.DetectedAdapterId = "email_reg_pair";
            result.DetectedFormatName = "أزواج تسجيل البريد والرمز (Email + Code)";
            result.SummaryAr = "قائمة حسابات بريد إلكتروني مقترنة بمفاتيح ترخيص البرامج";
            result.Confidence = ConfidenceLevel.High;
            result.EstimatedItemCount = nonBlankLines.Count(l => l.Contains('@', StringComparison.Ordinal) || l.StartsWith("Registration code:", StringComparison.OrdinalIgnoreCase));
            return result;
        }

        // 4. Check Multi-Section or INI Key Lists
        int sectionCount = nonBlankLines.Count(l => l.StartsWith('[') || l.StartsWith('【'));
        if (sectionCount >= 2 || (sectionCount == 1 && (ext == ".ini" || nonBlankLines.Any(IsLikelyLicenseKey))))
        {
            result.DetectedAdapterId = "software_key_list_ini";
            result.DetectedFormatName = sectionCount > 1 ? "ملف أقسام مفاتيح البرامج (Multi-App INI)" : "قائمة مفاتيح التطبيق (Software Keys INI)";
            result.SummaryAr = $"ملف يحتوي على أقسام ومفاتيح لـ {Math.Max(1, sectionCount)} تطبيق";
            result.Confidence = ConfidenceLevel.High;
            result.EstimatedItemCount = Math.Max(1, sectionCount);
            return result;
        }

        // 5. Check Simple 1-3 line App + Key file
        if (nonBlankLines.Count <= 3 && (ext == ".txt" || ext == ".ini"))
        {
            result.DetectedAdapterId = "simple_app_key";
            result.DetectedFormatName = "تطبيق ومفتاح مباشر (Single App Key)";
            result.SummaryAr = "تطبيق فردي مع رمز التفعيل أو الملاحظات المرفقة";
            result.Confidence = ConfidenceLevel.High;
            result.EstimatedItemCount = 1;
            return result;
        }

        // 6. Check Multi-Code single app
        bool hasManyKeys = nonBlankLines.Skip(1).Any(l => IsLikelyLicenseKey(l));
        if (hasManyKeys)
        {
            result.DetectedAdapterId = "multi_code_app";
            result.DetectedFormatName = "قائمة مفاتيح متعددة للتطبيق (App Key Pool)";
            result.SummaryAr = "مجموعة مفاتيح وتراخيص لتطبيق محدد";
            result.Confidence = ConfidenceLevel.High;
            result.EstimatedItemCount = nonBlankLines.Count(l => IsLikelyLicenseKey(l));
            return result;
        }

        // 7. Fallback to Manual Mapping / Generic
        result.DetectedAdapterId = "manual_mapping";
        result.DetectedFormatName = "تنسيق مخصص / غير معروف";
        result.SummaryAr = "يتطلب مراجعة أو تخصيص يدوي للمطابقة";
        result.Confidence = ConfidenceLevel.Low;
        result.EstimatedItemCount = nonBlankLines.Count;
        return result;
    }

    private static bool IsLikelyLicenseKey(string line)
    {
        line = line.Trim();
        if (line.Length >= 24 && Regex.IsMatch(line, @"^[0-9a-fA-F]+$")) return true;
        if (Regex.IsMatch(line, @"^[A-Z0-9]{4,6}-[A-Z0-9]{4,6}-[A-Z0-9]{4,6}")) return true;
        if (line.Contains('-', StringComparison.Ordinal) && line.Length >= 15 && !line.Contains(' ', StringComparison.Ordinal)) return true;
        return false;
    }

    private static int CountCsvRows(string filePath, System.Text.Encoding encoding)
    {
        try
        {
            int count = 0;
            using var reader = new StreamReader(filePath, encoding);
            while (reader.ReadLine() != null) count++;
            return Math.Max(0, count - 1);
        }
        catch
        {
            return 1;
        }
    }
}
