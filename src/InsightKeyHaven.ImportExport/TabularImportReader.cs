using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace InsightKeyHaven.ImportExport;

public sealed record ImportTable(string SourceFile, string Sheet, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows, IReadOnlyList<int>? RowNumbers = null)
{
    public string HeaderSignature => JsonSerializer.Serialize(Headers);
}

public static class TabularImportReader
{
    public static async Task<List<ImportTable>> ReadAsync(string path, CancellationToken ct = default)
    {
        if (new FileInfo(path).Length > 50 * 1024 * 1024) throw new InvalidDataException("حجم الملف أكبر من حد الاستيراد البالغ 50 ميجابايت.");
        var result = new List<ImportTable>();
        if (Path.GetExtension(path).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            using var book = SpreadsheetDocument.Open(path, false, new OpenSettings { MaxCharactersInPart = 64 * 1024 * 1024 });
            var part = book.WorkbookPart ?? throw new InvalidDataException("مصنف Excel غير صالح.");
            var shared = part.SharedStringTablePart?.SharedStringTable.Elements<SharedStringItem>().Select(v => v.InnerText).ToArray() ?? [];
            foreach (var sheet in part.Workbook.Sheets?.Elements<Sheet>() ?? [])
            {
                ct.ThrowIfCancellationRequested();
                if (sheet.Id?.Value == null || part.GetPartById(sheet.Id.Value) is not WorksheetPart worksheet) continue;
                var rows = new List<IReadOnlyList<string>>();
                var rowNumbers = new List<int>();
                foreach (var row in worksheet.Worksheet.GetFirstChild<SheetData>()?.Elements<Row>() ?? [])
                {
                    ct.ThrowIfCancellationRequested();
                    int number = checked((int)(row.RowIndex?.Value ?? (uint)(rows.Count + 1)));
                    if (number > 100001 || rows.Count > 100000) throw new InvalidDataException("الورقة تتجاوز حد الصفوف.");
                    var cells = new Dictionary<int, string>();
                    int fallback = 0;
                    foreach (var cell in row.Elements<Cell>())
                    {
                        int column = 0;
                        foreach (char c in cell.CellReference?.Value ?? "")
                        {
                            if (!char.IsAsciiLetter(c)) break;
                            column = checked(column * 26 + char.ToUpperInvariant(c) - 'A' + 1);
                        }
                        if (column == 0) column = fallback + 1;
                        fallback = column;
                        if (column > 200) throw new InvalidDataException("الورقة تتجاوز حد الأعمدة.");
                        string value = cell.CellValue?.InnerText ?? "";
                        if (cell.CellFormula != null) value = "=" + cell.CellFormula.InnerText;
                        else if (cell.DataType?.Value == CellValues.SharedString && int.TryParse(value, out int index) && index >= 0 && index < shared.Length) value = shared[index];
                        else if (cell.DataType?.Value == CellValues.InlineString) value = cell.InlineString?.InnerText ?? "";
                        cells[column] = value;
                    }
                    if (cells.Count == 0) continue;
                    rows.Add(Enumerable.Range(1, cells.Keys.Max()).Select(c => cells.GetValueOrDefault(c) ?? "").ToArray());
                    rowNumbers.Add(number);
                }
                if (rows.Count > 0)
                {
                    int columns = rows.Max(r => r.Count);
                    rows = rows.Select(r => (IReadOnlyList<string>)Enumerable.Range(0, columns).Select(i => i < r.Count ? r[i] : "").ToArray()).ToList();
                }
                AddTable(result, path, sheet.Name?.Value ?? "Excel", rows, rowNumbers);
            }
        }
        else
        {
            string text = await File.ReadAllTextAsync(path, FileEncodingDetector.DetectEncoding(path), ct);
            string first = text.Split('\n')[0];
            char delimiter = Path.GetExtension(path).Equals(".tsv", StringComparison.OrdinalIgnoreCase) ? '\t' :
                first.Count(c => c == ';') > first.Count(c => c == ',') ? ';' : ',';
            AddTable(result, path, "CSV", CsvReaderService.ParseCsvText(text, trimCells: false, delimiter: delimiter).Select(r => (IReadOnlyList<string>)r).ToList());
        }
        return result;
    }

    private static void AddTable(List<ImportTable> result, string path, string sheet, List<IReadOnlyList<string>> rows, List<int>? rowNumbers = null)
    {
        if (rows.Count < 1) return;
        var headers = rows[0].Select((h, i) => string.IsNullOrWhiteSpace(h) ? "Column_" + (i + 1) : h.Trim()).ToArray();
        if (headers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headers.Length)
            throw new InvalidDataException("توجد أسماء أعمدة متكررة؛ اجعل أسماء الأعمدة مختلفة قبل الاستيراد.");
        result.Add(new ImportTable(Path.GetFullPath(path), sheet, headers, rows.Skip(1).ToList(), rowNumbers?.Skip(1).ToList()));
    }

    public static Dictionary<string, string> SuggestMappings(IReadOnlyList<string> headers)
    {
        string Normalize(string value) => Regex.Replace(value.ToLowerInvariant(), @"[\s_-]", "");
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["company"] = "Vendor", ["brand"] = "Vendor", ["الشركة"] = "Vendor", ["العلامة"] = "Vendor",
            ["software"] = "App_Name", ["program"] = "App_Name", ["product"] = "App_Name", ["application"] = "App_Name", ["البرنامج"] = "App_Name", ["المنتج"] = "App_Name",
            ["licensekey"] = "Serial", ["productkey"] = "Serial", ["key"] = "Serial", ["serialnumber"] = "Serial", ["السيريال"] = "Serial",
            ["registrationcode"] = "Activation_Code", ["url"] = "Website_URL", ["website"] = "Website_Name", ["name"] = "Label",
            ["user"] = "Username", ["login"] = "Username", ["pass"] = "Password", ["pwd"] = "Password", ["كلمةالمرور"] = "Password",
            ["البريد"] = "Email", ["ملاحظات"] = "Notes"
        };
        var canonical = CanonicalCsvSchema.Headers.ToDictionary(Normalize, h => h, StringComparer.OrdinalIgnoreCase);
        return headers.ToDictionary(h => h, h => canonical.GetValueOrDefault(Normalize(h)) ?? aliases.GetValueOrDefault(Normalize(h)) ?? "", StringComparer.OrdinalIgnoreCase);
    }

    public static AdapterParseResult Parse(ImportTable table, IReadOnlyDictionary<string, string>? mappings = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (table.Headers.Contains("Record_Type", StringComparer.OrdinalIgnoreCase))
        {
            string Quote(string value) => "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
            string csv = string.Join(",", table.Headers.Select(Quote)) + "\n" +
                string.Join("\n", table.Rows.Select(row => string.Join(",", row.Select(Quote))));
            return CanonicalCsvAdapter.ParseText(csv, table.SourceFile + " [" + table.Sheet + "]");
        }
        mappings ??= SuggestMappings(table.Headers);
        var result = new AdapterParseResult { AdapterId = "manual_mapping", SourceFile = table.SourceFile };
        var parents = new Dictionary<string, ImportItem>(StringComparer.OrdinalIgnoreCase);
        int rowIndex = 1;
        int sourceRowIndex = 0;
        foreach (var row in table.Rows)
        {
            rowIndex = table.RowNumbers != null ? table.RowNumbers[sourceRowIndex] : sourceRowIndex + 2;
            sourceRowIndex++;
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var extra = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < table.Headers.Count; i++)
            {
                string value = i < row.Count ? row[i] : "";
                string target = mappings.GetValueOrDefault(table.Headers[i]) ?? "";
                if (string.IsNullOrEmpty(target)) extra[table.Headers[i]] = value;
                else if (!fields.TryAdd(target, value)) throw new InvalidDataException("أكثر من عمود مرتبط بالحقل " + target);
            }
            string F(string name) => fields.GetValueOrDefault(name) ?? "";
            bool license = !string.IsNullOrWhiteSpace(F("Serial")) || !string.IsNullOrWhiteSpace(F("Activation_Code"));
            bool appAccount = !string.IsNullOrWhiteSpace(F("App_Name")) && !license && !string.IsNullOrEmpty(F("Password"));
            bool login = !appAccount && !license && (!string.IsNullOrEmpty(F("Password")) || !string.IsNullOrEmpty(F("Username")) || !string.IsNullOrEmpty(F("Email")));
            string parentName = license || appAccount ? F("App_Name") : F("Website_Name");
            string url = F("Website_URL");
            if (login && string.IsNullOrWhiteSpace(parentName) && Uri.TryCreate(url, UriKind.Absolute, out var uri)) parentName = uri.Host;
            var item = new ImportItem { SourceFile = table.SourceFile + " [" + table.Sheet + "]", SourceLine = rowIndex,
                Serial = F("Serial"), ActivationCode = F("Activation_Code"), Vendor = F("Vendor"), Version = F("Version"), Edition = F("Edition"), Notes = F("Notes"), ExtraFields = extra,
                Url = url, ParentName = parentName, UsernameOrEmail = string.IsNullOrEmpty(F("Username")) ? F("Email") : F("Username"),
                ItemType = license ? ImportItemType.LicenseEntry : appAccount ? ImportItemType.AppAccount : login ? ImportItemType.WebsiteLogin : ImportItemType.SecureNote,
                PrimarySecret = license ? (string.IsNullOrEmpty(F("Serial")) ? F("Activation_Code") : F("Serial")) : login || appAccount ? F("Password") : F("Secret_Value"),
                DisplayTitle = license ? "ترخيص " + parentName : login || appAccount ? "حساب " + parentName : string.IsNullOrEmpty(F("Label")) ? "محتوى غير مصنف" : F("Label"),
                Email = F("Email"), Username = F("Username"), AccountId = F("Account_ID"), CustomerId = F("Customer_ID"),
                TotpSecret = F("TOTP_Secret"), RecoveryCodes = F("Recovery_Codes").Split(['\n', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                RegisteredEmail = F("Email"), Subtitle = license ? "مفتاح ترخيص" : F("Secret_Type") };
            if (license || login || appAccount)
            {
                if (string.IsNullOrWhiteSpace(parentName)) item.ReviewReason = "اسم المنتج أو الموقع غير محدد؛ راجع تعيين الأعمدة";
                else
                {
                    string parentKey = (login ? "web:" + DuplicateDetector.NormalizeUrl(url) : "app:" + F("Vendor")) + ":" + parentName;
                    if (!parents.TryGetValue(parentKey, out var parent))
                    {
                        parent = new ImportItem { ItemType = login ? ImportItemType.Website : ImportItemType.Application,
                            DisplayTitle = parentName, Vendor = F("Vendor"), Url = url, SourceFile = item.SourceFile, SourceLine = rowIndex };
                        parents[parentKey] = parent; result.Items.Add(parent);
                    }
                    item.ParentTempId = parent.TempId;
                }
                if ((login || appAccount) && (string.IsNullOrWhiteSpace(item.UsernameOrEmail) || string.IsNullOrEmpty(item.PrimarySecret)))
                    item.ReviewReason = "بيانات الحساب ناقصة";
            }
            else if (string.IsNullOrWhiteSpace(item.PrimarySecret))
            {
                item.PrimarySecret = JsonSerializer.Serialize(fields.Concat(extra).ToDictionary(k => k.Key, v => v.Value));
                item.ReviewReason = "لم يتضح نوع السجل؛ راجع تعيين الأعمدة";
            }
            if (row.Any(v => v.StartsWith('='))) item.ReviewReason = "تحتوي الخلايا على صيغة؛ استوردت كنص ولم يتم تنفيذها";
            foreach (var field in fields) item.ExtraFields["Mapped:" + field.Key] = field.Value;
            item.NeedsReview = !string.IsNullOrEmpty(item.ReviewReason);
            item.IsSelectedForImport = !item.NeedsReview;
            result.Items.Add(item);
        }
        DuplicateDetector.DetectDuplicates(result.Items);
        return result;
    }
}
