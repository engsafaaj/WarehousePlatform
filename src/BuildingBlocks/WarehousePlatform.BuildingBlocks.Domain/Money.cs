namespace WarehousePlatform.BuildingBlocks.Domain;

/// <summary>
/// A monetary amount in a currency. Always <see cref="decimal"/>, constrained to the documented
/// cost scale (numeric(18,6) — see docs/DATA_ARCHITECTURE.md). Negatives are allowed (corrections).
/// </summary>
public sealed class Money : ValueObject
{
    public const int MaxScale = 6;

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    /// <summary>ISO 4217 currency code, upper-cased.</summary>
    public string Currency { get; }

    public static Result<Money> Create(decimal amount, string currency)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
        {
            return Result.Failure<Money>(new Error(
                "money.currency_invalid", "Currency must be a 3-letter ISO 4217 code."));
        }

        if (amount.Scale > MaxScale)
        {
            return Result.Failure<Money>(new Error(
                "money.scale_exceeded", $"Money scale must not exceed {MaxScale} decimal places."));
        }

        return Result.Success(new Money(amount, currency.Trim().ToUpperInvariant()));
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }
}
