using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InsightKeyHaven.Core.Models;
using InsightKeyHaven.ImportExport;

namespace InsightKeyHaven.ImportExport.Tests;

[TestClass]
public sealed class CasesAndRoundTripTests
{
    private static readonly string[] EmptyTags = Array.Empty<string>();
    private static readonly string[] CreativeTags = new[] { "creative" };
    private static readonly string[] Tag1 = new[] { "tag1" };
    private static readonly string[] RecoveryCodes = new[] { "rec1", "rec2" };

    private string _tempDir = default!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"cases_roundtrip_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); } catch { }
    }

    [TestMethod]
    public void CanonicalCsvBuildsExactly52ColumnsPerRecordType()
    {
        var now = DateTimeOffset.UtcNow;
        var website = new Website("web1", "Example Site", "https://example.com", Tag1, "notes", EmptyTags, false, now, now, null);
        var login = new WebsiteLogin("log1", "web1", "Default Login", "user@example.com", "userexample", "SecretPassword123", "ACC-1", "TOTP123", EmptyTags, "login notes", false, now, now);
        var app = new AppRecord("app1", "Photoshop", "Adobe", "PS-2024", "Graphics", "https://adobe.com/dl", "", "", "app notes", CreativeTags, false, now, now, null);
        var account = new AppAccount("acc1", "app1", "Adobe ID", "user@adobe.com", "adobestaff", "AdobePass456", "CUST-1", "DEV-1", "account notes", now, now, "TOTP456", RecoveryCodes);
        var license = new LicenseEntry("lic1", "app1", "ADBE-1234-5678-A7X9", "ACT-999", "Serial", LicenseStatus.Assigned, "", "", "", "", "", 1, 0, 1, now, null, null, "lic notes", now, now, "user@adobe.com", EmailRequirement.Specific, "2024", "Pro");
        var secret = new AppSecret("sec1", "app1", "API Key", "Bearer", "secret-key-value", "secret notes", now, now);
        var note = new SecureNote("note1", "Master Recovery", "Secret", "recovery-content", "", "", EmptyTags, false, now, now, null);
        var doc = new VaultDocument("doc1", "Contract", "contract.pdf", ".pdf", 1024, "Legal", "Signed agreement", EmptyTags, false, now, now, null);

        var exportData = new VaultExportData(
            new[] { website },
            new[] { login },
            new[] { app },
            new[] { account },
            Array.Empty<AppVersion>(),
            new[] { license },
            new[] { note },
            new[] { doc },
            new[] { secret });

        var csv = VaultExportService.BuildCanonicalCsv(exportData, true);
        Assert.IsNotNull(csv);

        using var reader = new StringReader(csv);
        string? headerLine = reader.ReadLine();
        Assert.IsNotNull(headerLine);
        var headers = headerLine.Split(',');
        Assert.AreEqual(52, headers.Length);

        string? line;
        int rowCount = 0;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            rowCount++;
            var fields = ParseCsvLine(line);
            Assert.AreEqual(52, fields.Count, $"Row {rowCount} ({fields[2]}) does not have 52 columns: got {fields.Count}");
        }

        // 8 items: 1 website, 1 login, 1 app, 1 account, 1 license, 1 secret, 1 note, 1 doc
        Assert.AreEqual(8, rowCount);
    }

    [TestMethod]
    public async Task SoftwareKeyListIniAdapterCaseAEmailAndSerialCreatesOnlyLicense()
    {
        var iniContent = @"
[AnyDesk]
support@anydesk.com
ANY-1234-5678
";
        var filePath = Path.Combine(_tempDir, "keys_case_a.ini");
        await File.WriteAllTextAsync(filePath, iniContent);

        var detection = await ImportDetector.DetectAsync(filePath);
        var adapter = new SoftwareKeyListIniAdapter();
        Assert.IsTrue(adapter.CanHandle(detection));

        var result = await adapter.ParseAsync(filePath, detection);

        var appItems = result.Items.Where(i => i.ItemType == ImportItemType.Application).ToList();
        var licItems = result.Items.Where(i => i.ItemType == ImportItemType.LicenseEntry).ToList();
        var accItems = result.Items.Where(i => i.ItemType == ImportItemType.AppAccount).ToList();

        Assert.AreEqual(1, appItems.Count);
        Assert.AreEqual(1, licItems.Count);
        Assert.AreEqual(0, accItems.Count, "Case A should NOT create an AppAccount when password is empty");

        var license = licItems[0];
        Assert.AreEqual("ANY-1234-5678", license.PrimarySecret);
        Assert.AreEqual("support@anydesk.com", license.RegisteredEmail);
        Assert.AreEqual(EmailRequirement.Specific, license.EmailRequirement);
    }

    [TestMethod]
    public async Task SoftwareKeyListIniAdapterCaseCEmailPasswordAndSerialCreatesBothAccountAndLicense()
    {
        var iniContent = @"
[dev@company.com
Customer ID: CUST-999
Password: SuperSecretPass!

JetBrains IntelliJ
JB-AAAA-BBBB-CCCC
";
        var filePath = Path.Combine(_tempDir, "keys_case_c.ini");
        await File.WriteAllTextAsync(filePath, iniContent);

        var detection = await ImportDetector.DetectAsync(filePath);
        var adapter = new SoftwareKeyListIniAdapter();
        Assert.IsTrue(adapter.CanHandle(detection));

        var result = await adapter.ParseAsync(filePath, detection);

        var appItems = result.Items.Where(i => i.ItemType == ImportItemType.Application).ToList();
        var licItems = result.Items.Where(i => i.ItemType == ImportItemType.LicenseEntry).ToList();
        var accItems = result.Items.Where(i => i.ItemType == ImportItemType.AppAccount).ToList();

        Assert.AreEqual(1, appItems.Count);
        Assert.AreEqual(1, licItems.Count);
        Assert.AreEqual(1, accItems.Count, "Case C should create both AppAccount and License under the same app");

        var app = appItems[0];
        var account = accItems[0];
        var license = licItems[0];

        Assert.AreEqual(app.TempId, account.ParentTempId);
        Assert.AreEqual(app.TempId, license.ParentTempId);
        Assert.AreEqual("SuperSecretPass!", account.PrimarySecret);
        Assert.AreEqual("JB-AAAA-BBBB-CCCC", license.PrimarySecret);
        Assert.AreEqual("dev@company.com", license.RegisteredEmail);
    }

    [TestMethod]
    public async Task EmailRegistrationPairAdapterDetectsAnyEmailRequirement()
    {
        var content = @"
Reg code: ADBE-9999-8888
Email: Any Email

Reg code: ILST-1111-2222
Email: Any Email Address

Reg code: INDS-3333-4444
Email: أي بريد
";
        var filePath = Path.Combine(_tempDir, "sample_key_pool.txt");
        await File.WriteAllTextAsync(filePath, content);

        var detection = await ImportDetector.DetectAsync(filePath);
        var adapter = new EmailRegistrationPairAdapter();
        Assert.IsTrue(adapter.CanHandle(detection));

        var result = await adapter.ParseAsync(filePath, detection);
        var licenses = result.Items.Where(i => i.ItemType == ImportItemType.LicenseEntry).ToList();

        Assert.IsTrue(licenses.Count >= 3);
        foreach (var lic in licenses)
        {
            Assert.AreEqual(EmailRequirement.AnyEmail, lic.EmailRequirement);
        }
    }

    [TestMethod]
    public async Task CanonicalCsvAdapterParsesAppSecretAndLicenseProperly()
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", CanonicalCsvSchema.Headers));
        var row = new string[52];
        for (int i = 0; i < 52; i++) row[i] = string.Empty;
        row[0] = "APPSECRET"; // Col 0: Record_Type
        row[2] = "app1";      // Col 2: Parent_ID
        row[3] = "GitHub Personal Token"; // Col 3: Label
        row[38] = "Bearer";   // Col 38: Secret_Type
        row[39] = "ghp_xxxxxxxxxxxx"; // Col 39: Secret_Value
        row[45] = "Production deployment token"; // Col 45: Notes
        sb.AppendLine(string.Join(",", row));

        var filePath = Path.Combine(_tempDir, "canonical_test.csv");
        await File.WriteAllTextAsync(filePath, sb.ToString());

        var detection = await ImportDetector.DetectAsync(filePath);
        var adapter = new CanonicalCsvAdapter();
        Assert.IsTrue(adapter.CanHandle(detection));

        var result = await adapter.ParseAsync(filePath, detection);

        // Creates parent app + AppSecret
        var secretItem = result.Items.FirstOrDefault(i => i.ItemType == ImportItemType.AppSecret);
        Assert.IsNotNull(secretItem);
        Assert.AreEqual("ghp_xxxxxxxxxxxx", secretItem.PrimarySecret);
        Assert.AreEqual("GitHub Personal Token", secretItem.DisplayTitle);
    }

    [TestMethod]
    public async Task SyntheticDatasetRoundTripMaintainsReferentialIntegrityZeroOrphans()
    {
        var now = DateTimeOffset.UtcNow;
        var site = new Website("web-001", "GitHub", "https://github.com", Tag1, "Developer platform", EmptyTags, false, now, now, null);
        var login1 = new WebsiteLogin("log-001", "web-001", "Work Account", "octocat@github.com", "octocat", "PassWork123!", "ACC-1", "", EmptyTags, "", false, now, now);
        var login2 = new WebsiteLogin("log-002", "web-001", "Personal Account", "dev@me.com", "devme", "PassPersonal456!", "ACC-2", "", EmptyTags, "", false, now, now);

        var app = new AppRecord("app-001", "Visual Studio", "Microsoft", "VS-2024", "Development", "https://visualstudio.microsoft.com", "", "", "IDE", Tag1, false, now, now, null);
        var acc = new AppAccount("acc-001", "app-001", "MS Account", "dev@ms.com", "devms", "MsPass789!", "CUST-MS", "DEV-MS", "notes", now, now, "", RecoveryCodes);
        var lic = new LicenseEntry("lic-001", "app-001", "AAAA-BBBB-CCCC-DDDD", "ACT-VS", "Subscription", LicenseStatus.Assigned, "PC-01", "Developer", "CUST-MS", "ORD-1", "INV-1", 5, 1, 5, now, now, null, "lic notes", now, now, "dev@ms.com", EmailRequirement.Specific, "2024", "Enterprise");

        var exportData = new VaultExportData(
            new[] { site },
            new[] { login1, login2 },
            new[] { app },
            new[] { acc },
            Array.Empty<AppVersion>(),
            new[] { lic },
            Array.Empty<SecureNote>(),
            Array.Empty<VaultDocument>(),
            Array.Empty<AppSecret>());

        var csv = VaultExportService.BuildCanonicalCsv(exportData, true);
        var filePath = Path.Combine(_tempDir, "synthetic_clean_export.csv");
        await File.WriteAllTextAsync(filePath, csv);

        var detection = await ImportDetector.DetectAsync(filePath);
        var adapter = new CanonicalCsvAdapter();
        var result = await adapter.ParseAsync(filePath, detection);

        Assert.AreEqual(6, result.Items.Count);
        Assert.AreEqual(0, result.Items.Count(i => i.NeedsReview), "Synthetic clean dataset must have 0 orphans");
        Assert.AreEqual(0, result.Items.Count(i => !i.IsValid), "All items must be valid");

        var logins = result.Items.Where(i => i.ItemType == ImportItemType.WebsiteLogin).ToList();
        Assert.AreEqual(2, logins.Count);
        foreach (var l in logins)
        {
            Assert.IsNotNull(l.ParentTempId, "Each login must have a parent");
            Assert.AreEqual("GitHub", l.ParentName);
        }

        var accounts = result.Items.Where(i => i.ItemType == ImportItemType.AppAccount).ToList();
        Assert.AreEqual(1, accounts.Count);
        Assert.IsNotNull(accounts[0].ParentTempId);
        Assert.AreEqual("Visual Studio", accounts[0].ParentName);

        var licenses = result.Items.Where(i => i.ItemType == ImportItemType.LicenseEntry).ToList();
        Assert.AreEqual(1, licenses.Count);
        Assert.IsNotNull(licenses[0].ParentTempId);
        Assert.AreEqual("Visual Studio", licenses[0].ParentName);
    }

    [TestMethod]
    public async Task OrphanChildrenRouteToNeedsReviewWithoutFabricatingParents()
    {
        var now = DateTimeOffset.UtcNow;
        var orphanLogin = new WebsiteLogin("log-orphan", "non-existent-web-id", "Ghost Login", "ghost@example.com", "ghost", "SecretGhost!", "", "", EmptyTags, "", false, now, now);
        var orphanAccount = new AppAccount("acc-orphan", "non-existent-app-id", "Ghost Account", "ghostapp@example.com", "ghostapp", "SecretApp!", "", "", "", now, now, "", RecoveryCodes);
        var orphanLic = new LicenseEntry("lic-orphan", "non-existent-app-id", "ORPHAN-KEY-1234", "", "Lifetime", LicenseStatus.Available, "", "", "", "", "", 1, 0, 1, now, null, null, "", now, now, "", EmailRequirement.NotRequired, "", "");

        var exportData = new VaultExportData(
            Array.Empty<Website>(),
            new[] { orphanLogin },
            Array.Empty<AppRecord>(),
            new[] { orphanAccount },
            Array.Empty<AppVersion>(),
            new[] { orphanLic },
            Array.Empty<SecureNote>(),
            Array.Empty<VaultDocument>(),
            Array.Empty<AppSecret>());

        var csv = VaultExportService.BuildCanonicalCsv(exportData, true);
        var filePath = Path.Combine(_tempDir, "orphans_export.csv");
        await File.WriteAllTextAsync(filePath, csv);

        var detection = await ImportDetector.DetectAsync(filePath);
        var adapter = new CanonicalCsvAdapter();
        var result = await adapter.ParseAsync(filePath, detection);

        Assert.AreEqual(3, result.Items.Count);
        Assert.AreEqual(0, result.Items.Count(i => i.ItemType == ImportItemType.Website), "Must NEVER fabricate dummy Website parents");
        Assert.AreEqual(0, result.Items.Count(i => i.ItemType == ImportItemType.Application), "Must NEVER fabricate dummy Application parents");

        foreach (var item in result.Items)
        {
            Assert.IsTrue(item.NeedsReview, $"Item {item.DisplayTitle} must be routed to NeedsReview");
            Assert.IsFalse(item.IsValid, $"Item {item.DisplayTitle} must not be valid until parent resolved");
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.ReviewReason));
        }

        var xlsxBytes = CleanupWorkbookBuilder.BuildWorkbook(
            exportData.Websites,
            exportData.Logins,
            exportData.Apps,
            exportData.AppAccounts,
            exportData.AppVersions,
            exportData.Licenses,
            exportData.Notes,
            exportData.Documents,
            null,
            true,
            exportData.AppSecrets);
        Assert.IsTrue(xlsxBytes.Length > 0, "XLSX must generate successfully with orphan review sheet");
    }

    [TestMethod]
    public async Task VerifyRealVaultExportIntegrityAndGenerateArtifacts()
    {
        string realExportCsv = @"C:\Users\hamou\Documents\KeyHaven_Vault_Export_20260927_0117.csv";
        if (!File.Exists(realExportCsv)) return;

        string csvText = await File.ReadAllTextAsync(realExportCsv, Encoding.UTF8);
        var rawRows = CsvReaderService.ParseCsvText(csvText);
        Assert.IsTrue(rawRows.Count > 1);

        var headerRow = rawRows[0];
        var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int c = 0; c < headerRow.Count; c++)
        {
            var clean = headerRow[c].Trim().Replace(" ", "_", StringComparison.Ordinal);
            headerMap[clean] = c;
        }

        string GetVal(List<string> row, string col)
        {
            if (headerMap.TryGetValue(col, out int idx) && idx < row.Count) return row[idx].Trim();
            return string.Empty;
        }

        var websites = new List<Website>();
        var logins = new List<WebsiteLogin>();
        var apps = new List<AppRecord>();
        var accounts = new List<AppAccount>();
        var licenses = new List<LicenseEntry>();
        var notes = new List<SecureNote>();
        var now = DateTimeOffset.UtcNow;

        for (int r = 1; r < rawRows.Count; r++)
        {
            var row = rawRows[r];
            if (row.TrueForAll(string.IsNullOrWhiteSpace)) continue;

            string rtype = GetVal(row, "Record_Type");
            string id = GetVal(row, "Source_Record");
            if (string.IsNullOrEmpty(id)) id = Guid.NewGuid().ToString("N");
            string notesVal = GetVal(row, "Notes");
            bool isFav = string.Equals(GetVal(row, "Favorite"), "true", StringComparison.OrdinalIgnoreCase);

            switch (rtype)
            {
                case "Website":
                    websites.Add(new Website(
                        id,
                        GetVal(row, "Website_Name"),
                        GetVal(row, "Website_URL"),
                        Array.Empty<string>(),
                        notesVal,
                        Array.Empty<string>(),
                        isFav,
                        now,
                        now,
                        null
                    ));
                    break;

                case "WebsiteLogin":
                    logins.Add(new WebsiteLogin(
                        id,
                        GetVal(row, "Parent_ID"),
                        GetVal(row, "Login_Label"),
                        GetVal(row, "Email"),
                        GetVal(row, "Username"),
                        GetVal(row, "Password"),
                        GetVal(row, "Account_ID"),
                        GetVal(row, "TOTP_Secret"),
                        Array.Empty<string>(),
                        notesVal,
                        isFav,
                        now,
                        now
                    ));
                    break;

                case "Application":
                    apps.Add(new AppRecord(
                        id,
                        GetVal(row, "App_Name"),
                        GetVal(row, "Vendor"),
                        GetVal(row, "Product_Code"),
                        GetVal(row, "Category"),
                        GetVal(row, "Download_URL"),
                        GetVal(row, "Executable_Path"),
                        GetVal(row, "Install_Path"),
                        notesVal,
                        Array.Empty<string>(),
                        isFav,
                        now,
                        now,
                        null
                    ));
                    break;

                case "AppAccount":
                    accounts.Add(new AppAccount(
                        id,
                        GetVal(row, "Parent_ID"),
                        GetVal(row, "Login_Label"),
                        GetVal(row, "Email"),
                        GetVal(row, "Username"),
                        GetVal(row, "Password"),
                        GetVal(row, "Customer_ID"),
                        string.Empty,
                        notesVal,
                        now,
                        now,
                        GetVal(row, "TOTP_Secret"),
                        Array.Empty<string>()
                    ));
                    break;

                case "License":
                    Enum.TryParse<LicenseStatus>(GetVal(row, "License_Status"), true, out var licStatus);
                    int.TryParse(GetVal(row, "Seats"), CultureInfo.InvariantCulture, out int seats);
                    int.TryParse(GetVal(row, "Activation_Count"), CultureInfo.InvariantCulture, out int actCount);
                    int.TryParse(GetVal(row, "Activation_Limit"), CultureInfo.InvariantCulture, out int actLimit);
                    DateTimeOffset? purchase = DateTimeOffset.TryParse(GetVal(row, "Purchase_Date"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var pd) ? pd : null;
                    DateTimeOffset? activation = DateTimeOffset.TryParse(GetVal(row, "Activation_Date"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var ad) ? ad : null;
                    DateTimeOffset? expiry = DateTimeOffset.TryParse(GetVal(row, "Expiry_Date"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var ed) ? ed : null;

                    licenses.Add(new LicenseEntry(
                        id,
                        GetVal(row, "Parent_ID"),
                        GetVal(row, "Serial"),
                        GetVal(row, "Activation_Code"),
                        GetVal(row, "License_Type"),
                        licStatus,
                        GetVal(row, "Assigned_Device"),
                        GetVal(row, "Assigned_User"),
                        GetVal(row, "Customer_ID"),
                        GetVal(row, "Order_Number"),
                        GetVal(row, "Invoice_Number"),
                        seats,
                        actCount,
                        actLimit,
                        purchase,
                        activation,
                        expiry,
                        notesVal,
                        now,
                        now,
                        GetVal(row, "Email"),
                        EmailRequirement.NotRequired,
                        GetVal(row, "Version"),
                        GetVal(row, "Edition")
                    ));
                    break;

                case "SecureNote":
                    notes.Add(new SecureNote(
                        id,
                        GetVal(row, "Label"),
                        GetVal(row, "Secret_Type"),
                        GetVal(row, "Secret_Value"),
                        GetVal(row, "Environment"),
                        notesVal,
                        Array.Empty<string>(),
                        isFav,
                        now,
                        now,
                        null
                    ));
                    break;
            }
        }

        Assert.AreEqual(576, websites.Count);
        Assert.AreEqual(639, apps.Count);
        Assert.AreEqual(6576, logins.Count);
        Assert.AreEqual(11, accounts.Count);
        Assert.AreEqual(10744, licenses.Count);
        Assert.AreEqual(3910, notes.Count);
        Assert.AreEqual(22456, websites.Count + apps.Count + logins.Count + accounts.Count + licenses.Count + notes.Count);

        var exportData = new VaultExportData(
            websites,
            logins,
            apps,
            accounts,
            Array.Empty<AppVersion>(),
            licenses,
            notes,
            Array.Empty<VaultDocument>(),
            Array.Empty<AppSecret>()
        );

        // 1. Export Fixed Canonical CSV
        string fixedCsv = VaultExportService.BuildCanonicalCsv(exportData, true);
        string fixedCsvPath = @"C:\Users\hamou\Documents\KeyHaven_Vault_Export_20260927_Fixed.csv";
        await File.WriteAllTextAsync(fixedCsvPath, fixedCsv, Encoding.UTF8);

        // 2. Export Fixed XLSX
        byte[] fixedXlsxBytes = CleanupWorkbookBuilder.BuildWorkbook(
            websites,
            logins,
            apps,
            accounts,
            Array.Empty<AppVersion>(),
            licenses,
            notes,
            Array.Empty<VaultDocument>(),
            null,
            true,
            Array.Empty<AppSecret>()
        );
        string fixedXlsxPath = @"C:\Users\hamou\Documents\KeyHaven_Vault_Export_20260927_Fixed.xlsx";
        await File.WriteAllBytesAsync(fixedXlsxPath, fixedXlsxBytes);

        // 3. Verify CSV Integrity
        var csvRows = CsvReaderService.ParseCsvText(fixedCsv);
        var csvHeader = csvRows[0];
        Assert.AreEqual(52, csvHeader.Count);

        var exportedWebIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var exportedAppIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int validLogins = 0, orphanLogins = 0;
        int validAccs = 0, orphanAccs = 0;
        int validLics = 0, orphanLics = 0;
        int totalNeedsReview = 0;

        for (int r = 1; r < csvRows.Count; r++)
        {
            var rData = csvRows[r];
            string rtype = rData[0];
            string pid = rData[2];
            string sid = rData[50];

            if (rtype == "Website") exportedWebIds.Add(sid);
            else if (rtype == "Application") exportedAppIds.Add(sid);
        }

        Assert.AreEqual(576, exportedWebIds.Count);
        Assert.AreEqual(639, exportedAppIds.Count);

        for (int r = 1; r < csvRows.Count; r++)
        {
            var rData = csvRows[r];
            string rtype = rData[0];
            string pid = rData[2];
            string sid = rData[50];
            string notesField = rData[45];

            if (rtype == "WebsiteLogin")
            {
                validLogins++;
                Assert.IsTrue(exportedWebIds.Contains(pid), $"WebsiteLogin {sid} must have valid parent website: {pid}");
            }
            else if (rtype == "AppAccount")
            {
                validAccs++;
                Assert.IsTrue(exportedAppIds.Contains(pid), $"AppAccount {sid} must have valid parent app: {pid}");
            }
            else if (rtype == "License")
            {
                validLics++;
                Assert.IsTrue(exportedAppIds.Contains(pid), $"License {sid} must have valid parent app: {pid}");
            }
            else if (rtype == "NeedsReview")
            {
                totalNeedsReview++;
                if (notesField == "Missing Website Parent") orphanLogins++;
                else if (notesField == "Missing Application Parent")
                {
                    if (rData[51].Contains("AppAccount", StringComparison.OrdinalIgnoreCase)) orphanAccs++;
                    else orphanLics++;
                }
            }
        }

        Assert.AreEqual(1561, validLogins);
        Assert.AreEqual(5015, orphanLogins);
        Assert.AreEqual(6576, validLogins + orphanLogins);

        Assert.AreEqual(6, validAccs);
        Assert.AreEqual(5, orphanAccs);
        Assert.AreEqual(11, validAccs + orphanAccs);

        Assert.AreEqual(10690, validLics);
        Assert.AreEqual(54, orphanLics);
        Assert.AreEqual(10744, validLics + orphanLics);

        Assert.AreEqual(5074, totalNeedsReview);

        // 4. Verify XLSX Integrity with ClosedXML
        using var stream = new MemoryStream(fixedXlsxBytes);
        using var workbook = new XLWorkbook(stream);

        var wsInfo = workbook.Worksheet("00_Export_Info");
        Assert.IsNotNull(wsInfo);

        var wsApps = workbook.Worksheet("02_Applications");
        Assert.AreEqual(639, wsApps.RowsUsed().Count() - 1);

        var wsAppAccounts = workbook.Worksheet("03_App_Accounts");
        Assert.AreEqual(6, wsAppAccounts.RowsUsed().Count() - 1);

        var wsLicenses = workbook.Worksheet("05_Licenses");
        Assert.AreEqual(10690, wsLicenses.RowsUsed().Count() - 1);

        var wsWebsites = workbook.Worksheet("06_Websites");
        Assert.AreEqual(576, wsWebsites.RowsUsed().Count() - 1);

        var wsWebsiteLogins = workbook.Worksheet("07_Website_Logins");
        Assert.AreEqual(1561, wsWebsiteLogins.RowsUsed().Count() - 1);

        var wsReview = workbook.Worksheet("11_Needs_Review");
        Assert.AreEqual(5074, wsReview.RowsUsed().Count() - 1);

        var wsRejected = workbook.Worksheet("12_Rejected_Rows");
        Assert.AreEqual(0, wsRejected.RowsUsed().Count() - 1);
    }

    private static List<string> ParseCsvLine(string line)
    {
        var list = new List<string>();
        bool inQuotes = false;
        var sb = new StringBuilder();
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                list.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }
        list.Add(sb.ToString());
        return list;
    }
}
