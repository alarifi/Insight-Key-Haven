using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.ImportExport;

public sealed class ParsedCsvRow
{
    public int RowIndex { get; set; }
    public string RecordType { get; set; } = string.Empty;
    public string GroupId { get; set; } = string.Empty;
    public string ParentId { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string WebsiteName { get; set; } = string.Empty;
    public string WebsiteUrl { get; set; } = string.Empty;
    public string AdditionalUrl { get; set; } = string.Empty;
    public string LoginLabel { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string AccountId { get; set; } = string.Empty;
    public string TotpSecret { get; set; } = string.Empty;
    public string RecoveryCodes { get; set; } = string.Empty;
    public string AppName { get; set; } = string.Empty;
    public string Vendor { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Edition { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public string InstallPath { get; set; } = string.Empty;
    public string Serial { get; set; } = string.Empty;
    public string ActivationCode { get; set; } = string.Empty;
    public string LicenseType { get; set; } = string.Empty;
    public string LicenseStatus { get; set; } = string.Empty;
    public string AssignedDevice { get; set; } = string.Empty;
    public string AssignedUser { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public string Seats { get; set; } = string.Empty;
    public string ActivationCount { get; set; } = string.Empty;
    public string ActivationLimit { get; set; } = string.Empty;
    public string PurchaseDate { get; set; } = string.Empty;
    public string ActivationDate { get; set; } = string.Empty;
    public string ExpiryDate { get; set; } = string.Empty;
    public string SecretType { get; set; } = string.Empty;
    public string SecretValue { get; set; } = string.Empty;
    public string Environment { get; set; } = string.Empty;
    public string DocumentTitle { get; set; } = string.Empty;
    public string DocumentPath { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public string ReferenceNumber { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string Favorite { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public string SourceRecord { get; set; } = string.Empty;
    public string CustomFieldsJson { get; set; } = string.Empty;

    public bool IsValid { get; set; }
    public string? ValidationError { get; set; }
    public string PreviewSummary { get; set; } = string.Empty;
    public string MaskedSecret { get; set; } = string.Empty;
}

public static class CsvReaderService
{
    public static List<List<string>> ParseCsvText(string csvText, bool trimCells = true, char delimiter = ',')
    {
        ArgumentNullException.ThrowIfNull(csvText);

        var rows = new List<List<string>>();
        if (csvText.Length == 0) return rows;

        // Strip UTF-8 BOM if present
        if (csvText.StartsWith('\uFEFF'))
        {
            csvText = csvText[1..];
        }

        var currentRow = new List<string>();
        var cellBuilder = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < csvText.Length; i++)
        {
            char c = csvText[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    // Lookahead for double quote ""
                    if (i + 1 < csvText.Length && csvText[i + 1] == '"')
                    {
                        cellBuilder.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    cellBuilder.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == delimiter)
                {
                    currentRow.Add(trimCells ? cellBuilder.ToString().Trim() : cellBuilder.ToString());
                    cellBuilder.Clear();
                }
                else if (c == '\r')
                {
                    if (i + 1 < csvText.Length && csvText[i + 1] == '\n')
                    {
                        i++;
                    }
                    currentRow.Add(trimCells ? cellBuilder.ToString().Trim() : cellBuilder.ToString());
                    cellBuilder.Clear();
                    if (currentRow.Count > 0 && !(currentRow.Count == 1 && string.IsNullOrWhiteSpace(currentRow[0])))
                    {
                        rows.Add(currentRow);
                    }
                    currentRow = new List<string>();
                }
                else if (c == '\n')
                {
                    currentRow.Add(trimCells ? cellBuilder.ToString().Trim() : cellBuilder.ToString());
                    cellBuilder.Clear();
                    if (currentRow.Count > 0 && !(currentRow.Count == 1 && string.IsNullOrWhiteSpace(currentRow[0])))
                    {
                        rows.Add(currentRow);
                    }
                    currentRow = new List<string>();
                }
                else
                {
                    cellBuilder.Append(c);
                }
            }
        }

        if (cellBuilder.Length > 0 || currentRow.Count > 0)
        {
            currentRow.Add(trimCells ? cellBuilder.ToString().Trim() : cellBuilder.ToString());
            if (currentRow.Count > 0 && !(currentRow.Count == 1 && string.IsNullOrWhiteSpace(currentRow[0])))
            {
                rows.Add(currentRow);
            }
        }

        return rows;
    }

    public static List<ParsedCsvRow> ParseAndValidateCanonicalCsv(string csvText)
    {
        var rawRows = ParseCsvText(csvText, trimCells: false);
        var result = new List<ParsedCsvRow>();
        if (rawRows.Count == 0) return result;

        var headerRow = rawRows[0];
        var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int c = 0; c < headerRow.Count; c++)
        {
            var clean = headerRow[c].Trim().Replace(" ", "_", StringComparison.Ordinal);
            headerMap[clean] = c;
        }

        string GetCol(List<string> row, string colName)
        {
            if (headerMap.TryGetValue(colName, out int idx) && idx < row.Count)
            {
                return colName is "Password" or "Secret_Value" or "TOTP_Secret" or "Recovery_Codes" or "Serial" or "Activation_Code" ? row[idx] : row[idx].Trim();
            }
            return string.Empty;
        }

        for (int r = 1; r < rawRows.Count; r++)
        {
            var row = rawRows[r];
            if (row.TrueForAll(string.IsNullOrWhiteSpace)) continue;

            var item = new ParsedCsvRow
            {
                RowIndex = r,
                RecordType = GetCol(row, "Record_Type"),
                GroupId = GetCol(row, "Group_ID"),
                ParentId = GetCol(row, "Parent_ID"),
                Label = GetCol(row, "Label"),
                WebsiteName = GetCol(row, "Website_Name"),
                WebsiteUrl = GetCol(row, "Website_URL"),
                AdditionalUrl = GetCol(row, "Additional_URL"),
                LoginLabel = GetCol(row, "Login_Label"),
                Username = GetCol(row, "Username"),
                Email = GetCol(row, "Email"),
                Password = GetCol(row, "Password"),
                AccountId = GetCol(row, "Account_ID"),
                TotpSecret = GetCol(row, "TOTP_Secret"),
                RecoveryCodes = GetCol(row, "Recovery_Codes"),
                AppName = GetCol(row, "App_Name"),
                Vendor = GetCol(row, "Vendor"),
                ProductCode = GetCol(row, "Product_Code"),
                Version = GetCol(row, "Version"),
                Edition = GetCol(row, "Edition"),
                Category = GetCol(row, "Category"),
                DownloadUrl = GetCol(row, "Download_URL"),
                ExecutablePath = GetCol(row, "Executable_Path"),
                InstallPath = GetCol(row, "Install_Path"),
                Serial = GetCol(row, "Serial"),
                ActivationCode = GetCol(row, "Activation_Code"),
                LicenseType = GetCol(row, "License_Type"),
                LicenseStatus = GetCol(row, "License_Status"),
                AssignedDevice = GetCol(row, "Assigned_Device"),
                AssignedUser = GetCol(row, "Assigned_User"),
                CustomerId = GetCol(row, "Customer_ID"),
                OrderNumber = GetCol(row, "Order_Number"),
                InvoiceNumber = GetCol(row, "Invoice_Number"),
                Seats = GetCol(row, "Seats"),
                ActivationCount = GetCol(row, "Activation_Count"),
                ActivationLimit = GetCol(row, "Activation_Limit"),
                PurchaseDate = GetCol(row, "Purchase_Date"),
                ActivationDate = GetCol(row, "Activation_Date"),
                ExpiryDate = GetCol(row, "Expiry_Date"),
                SecretType = GetCol(row, "Secret_Type"),
                SecretValue = GetCol(row, "Secret_Value"),
                Environment = GetCol(row, "Environment"),
                DocumentTitle = GetCol(row, "Document_Title"),
                DocumentPath = GetCol(row, "Document_Path"),
                DocumentType = GetCol(row, "Document_Type"),
                ReferenceNumber = GetCol(row, "Reference_Number"),
                Notes = GetCol(row, "Notes"),
                Tags = GetCol(row, "Tags"),
                Favorite = GetCol(row, "Favorite"),
                Source = GetCol(row, "Source"),
                SourceFile = GetCol(row, "Source_File"),
                SourceRecord = GetCol(row, "Source_Record"),
                CustomFieldsJson = GetCol(row, "Custom_Fields_JSON")
            };

            ValidateRow(item);
            result.Add(item);
        }

        return result;
    }

    private static void ValidateRow(ParsedCsvRow item)
    {
        var type = item.RecordType;
        if (string.IsNullOrWhiteSpace(type))
        {
            // Guess type from populated fields
            if (!string.IsNullOrEmpty(item.WebsiteName) || !string.IsNullOrEmpty(item.WebsiteUrl))
            {
                type = string.IsNullOrEmpty(item.Password) && string.IsNullOrEmpty(item.Username) ? "Website" : "WebsiteLogin";
            }
            else if (!string.IsNullOrEmpty(item.AppName))
            {
                if (!string.IsNullOrEmpty(item.Serial) || !string.IsNullOrEmpty(item.ActivationCode))
                    type = "License";
                else if (!string.IsNullOrEmpty(item.Password) || !string.IsNullOrEmpty(item.Username))
                    type = "AppAccount";
                else
                    type = "Application";
            }
            else if (!string.IsNullOrEmpty(item.SecretValue) || !string.IsNullOrEmpty(item.SecretType) || !string.IsNullOrEmpty(item.DocumentTitle))
            {
                type = "SecureNote";
            }
            else
            {
                type = "Generic";
            }
            item.RecordType = type;
        }

        // Mask secrets for UI preview
        bool hasSecret = !string.IsNullOrEmpty(item.Password) || !string.IsNullOrEmpty(item.SecretValue) || !string.IsNullOrEmpty(item.Serial) || !string.IsNullOrEmpty(item.TotpSecret);
        item.MaskedSecret = hasSecret ? "••••••••" : "—";

        switch (type.ToUpperInvariant())
        {
            case "WEBSITE":
                if (string.IsNullOrWhiteSpace(item.WebsiteName) && string.IsNullOrWhiteSpace(item.Label))
                {
                    item.IsValid = false;
                    item.ValidationError = "اسم الموقع مطلوب";
                }
                else
                {
                    item.IsValid = true;
                    item.PreviewSummary = $"موقع: {(!string.IsNullOrEmpty(item.WebsiteName) ? item.WebsiteName : item.Label)}";
                }
                break;

            case "WEBSITELOGIN":
                if (string.IsNullOrWhiteSpace(item.WebsiteName) && string.IsNullOrWhiteSpace(item.ParentId) && string.IsNullOrWhiteSpace(item.GroupId))
                {
                    item.IsValid = false;
                    item.ValidationError = "اسم الموقع الأساسي أو المعرف مطلوب لربط الحساب";
                }
                else
                {
                    item.IsValid = true;
                    var site = !string.IsNullOrEmpty(item.WebsiteName) ? item.WebsiteName : item.ParentId;
                    var ident = !string.IsNullOrEmpty(item.Username) ? item.Username : (!string.IsNullOrEmpty(item.Email) ? item.Email : item.LoginLabel);
                    item.PreviewSummary = $"حساب موقع: {site} ({ident})";
                }
                break;

            case "APPLICATION":
                if (string.IsNullOrWhiteSpace(item.AppName) && string.IsNullOrWhiteSpace(item.Label))
                {
                    item.IsValid = false;
                    item.ValidationError = "اسم التطبيق مطلوب";
                }
                else
                {
                    item.IsValid = true;
                    item.PreviewSummary = $"تطبيق: {(!string.IsNullOrEmpty(item.AppName) ? item.AppName : item.Label)}";
                }
                break;

            case "APPACCOUNT":
                if (string.IsNullOrWhiteSpace(item.AppName) && string.IsNullOrWhiteSpace(item.ParentId) && string.IsNullOrWhiteSpace(item.GroupId))
                {
                    item.IsValid = false;
                    item.ValidationError = "اسم التطبيق أو المعرف مطلوب لربط الحساب";
                }
                else
                {
                    item.IsValid = true;
                    var app = !string.IsNullOrEmpty(item.AppName) ? item.AppName : item.ParentId;
                    var ident = !string.IsNullOrEmpty(item.Username) ? item.Username : (!string.IsNullOrEmpty(item.Email) ? item.Email : item.LoginLabel);
                    item.PreviewSummary = $"حساب تطبيق: {app} ({ident})";
                }
                break;

            case "LICENSE":
            case "APPSERIAL":
                if (string.IsNullOrWhiteSpace(item.AppName) && string.IsNullOrWhiteSpace(item.ParentId) && string.IsNullOrWhiteSpace(item.GroupId))
                {
                    item.IsValid = false;
                    item.ValidationError = "اسم التطبيق أو المعرف مطلوب لربط الترخيص";
                }
                else
                {
                    item.IsValid = true;
                    var app = !string.IsNullOrEmpty(item.AppName) ? item.AppName : item.ParentId;
                    item.PreviewSummary = $"ترخيص تطبيق: {app} ({item.LicenseType})";
                }
                break;

            case "SECURENOTE":
            case "SECRET":
            case "DOCUMENT":
                var title = !string.IsNullOrWhiteSpace(item.DocumentTitle) ? item.DocumentTitle : (!string.IsNullOrWhiteSpace(item.Label) ? item.Label : (!string.IsNullOrWhiteSpace(item.SecretType) ? item.SecretType : item.Notes));
                if (string.IsNullOrWhiteSpace(title))
                {
                    item.IsValid = false;
                    item.ValidationError = "عنوان الملاحظة أو السر مطلوب";
                }
                else
                {
                    item.IsValid = true;
                    item.PreviewSummary = $"ملاحظة آمنة: {title}";
                }
                break;

            default:
                item.IsValid = false;
                item.ValidationError = $"نوع السجل غير مدعوم ({item.RecordType})";
                break;
        }
    }
}
