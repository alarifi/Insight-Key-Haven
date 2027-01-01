namespace InsightKeyHaven.Core.Models;

public sealed record PaymentCard(
    string Id,
    string Label,
    string CardholderName,
    string CardNumber,
    string ExpiryMonth,
    string ExpiryYear,
    string Cvv,
    string Brand,
    string BankName,
    string Notes,
    bool IsFavorite,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? DeletedAt = null
);
