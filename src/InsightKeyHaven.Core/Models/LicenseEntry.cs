namespace InsightKeyHaven.Core.Models;

public sealed record LicenseEntry(
    string Id,
    string ApplicationId,
    string Serial,
    string ActivationCode,
    string LicenseType,
    LicenseStatus Status,
    string AssignedDevice,
    string AssignedUser,
    string CustomerId,
    string OrderNumber,
    string InvoiceNumber,
    int Seats,
    int ActivationCount,
    int ActivationLimit,
    DateTimeOffset? PurchaseDate,
    DateTimeOffset? ActivationDate,
    DateTimeOffset? ExpiryDate,
    string Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? RegisteredEmail = null,
    EmailRequirement EmailRequirement = EmailRequirement.NotRequired,
    string? Version = null,
    string? Edition = null,
    string? KeyType = null
);
