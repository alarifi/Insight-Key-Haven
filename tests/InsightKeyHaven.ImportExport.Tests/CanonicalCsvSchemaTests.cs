using InsightKeyHaven.ImportExport;

namespace InsightKeyHaven.ImportExport.Tests;

[TestClass]
public sealed class CanonicalCsvSchemaTests
{
    [TestMethod]
    public void HeadersContainWebsiteApplicationSerialAndSourceFields()
    {
        CollectionAssert.Contains(CanonicalCsvSchema.Headers.ToArray(), "Record_Type");
        CollectionAssert.Contains(CanonicalCsvSchema.Headers.ToArray(), "Website_URL");
        CollectionAssert.Contains(CanonicalCsvSchema.Headers.ToArray(), "App_Name");
        CollectionAssert.Contains(CanonicalCsvSchema.Headers.ToArray(), "Serial");
        CollectionAssert.Contains(CanonicalCsvSchema.Headers.ToArray(), "Activation_Code");
        CollectionAssert.Contains(CanonicalCsvSchema.Headers.ToArray(), "Source_File");
    }

    [TestMethod]
    public void RecordAllowsFieldsToRemainBlank()
    {
        var record = new CanonicalImportRecord { RecordType = CanonicalRecordType.WebsiteLogin };

        Assert.AreEqual(string.Empty, record.WebsiteName);
        Assert.AreEqual(string.Empty, record.Password);
        Assert.AreEqual(string.Empty, record.Serial);
    }

    [TestMethod]
    public void ParseCsvTextHandlesQuotesAndCommas()
    {
        var csv = "Name,Description\n\"Test, Inc.\",\"Simple description\"";
        var rows = CsvReaderService.ParseCsvText(csv);

        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual("Test, Inc.", rows[1][0]);
        Assert.AreEqual("Simple description", rows[1][1]);
    }

    [TestMethod]
    public void ParseAndValidateCanonicalCsvValidatesAndMasksSecrets()
    {
        var header = string.Join(",", CanonicalCsvSchema.Headers);

        string MakeRow(Dictionary<string, string> values)
        {
            var cells = new string[CanonicalCsvSchema.Headers.Count];
            Array.Fill(cells, string.Empty);
            for (int i = 0; i < CanonicalCsvSchema.Headers.Count; i++)
            {
                if (values.TryGetValue(CanonicalCsvSchema.Headers[i], out var val))
                {
                    cells[i] = val;
                }
            }
            return string.Join(",", cells);
        }

        var rowWebsite = MakeRow(new() { ["Record_Type"] = "Website", ["Website_Name"] = "Google", ["Website_URL"] = "https://google.com" });
        var rowLogin = MakeRow(new() { ["Record_Type"] = "WebsiteLogin", ["Website_Name"] = "Google", ["Login_Label"] = "Personal", ["Email"] = "user@gmail.com", ["Password"] = "SecretPassword123" });
        var rowApp = MakeRow(new() { ["Record_Type"] = "Application", ["App_Name"] = "Docker", ["Vendor"] = "Docker Inc" });
        var rowLicense = MakeRow(new() { ["Record_Type"] = "License", ["App_Name"] = "Docker", ["Serial"] = "LIC-12345-XXXXX" });
        var rowNote = MakeRow(new() { ["Record_Type"] = "SecureNote", ["Secret_Type"] = "API Key", ["Secret_Value"] = "MY-SECRET-TOKEN-999", ["Environment"] = "Production" });

        var csv = $"{header}\n{rowWebsite}\n{rowLogin}\n{rowApp}\n{rowLicense}\n{rowNote}";
        var parsed = CsvReaderService.ParseAndValidateCanonicalCsv(csv);

        Assert.AreEqual(5, parsed.Count);
        Assert.IsTrue(parsed.TrueForAll(r => r.IsValid));

        // Row 2 (Login) has secret
        Assert.AreEqual("••••••••", parsed[1].MaskedSecret);
        // Row 4 (License) has secret
        Assert.AreEqual("••••••••", parsed[3].MaskedSecret);
        // Row 5 (Note) has secret
        Assert.AreEqual("••••••••", parsed[4].MaskedSecret);
    }
}
