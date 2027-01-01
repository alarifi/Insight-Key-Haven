namespace InsightKeyHaven.ImportExport;

public static class CanonicalCsvSchema
{
    public static IReadOnlyList<string> Headers { get; } = new[]
    {
        "Record_Type", "Group_ID", "Parent_ID", "Label",
        "Website_Name", "Website_URL", "Additional_URL", "Login_Label",
        "Username", "Email", "Password", "Account_ID", "TOTP_Secret", "Recovery_Codes",
        "App_Name", "Vendor", "Product_Code", "Version", "Edition", "Category", "Download_URL", "Executable_Path", "Install_Path",
        "Serial", "Activation_Code", "License_Type", "License_Status", "Assigned_Device", "Assigned_User", "Customer_ID",
        "Order_Number", "Invoice_Number", "Seats", "Activation_Count", "Activation_Limit", "Purchase_Date", "Activation_Date", "Expiry_Date",
        "Secret_Type", "Secret_Value", "Environment",
        "Document_Title", "Document_Path", "Document_Type", "Reference_Number",
        "Notes", "Tags", "Favorite", "Source", "Source_File", "Source_Record", "Custom_Fields_JSON"
    };
}
