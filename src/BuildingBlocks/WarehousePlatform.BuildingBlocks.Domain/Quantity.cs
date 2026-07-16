namespace WarehousePlatform.BuildingBlocks.Domain;

/// <summary>
/// A stock quantity. Always <see cref="decimal"/> (never double/float), constrained to the
/// documented scale (numeric(18,4) — see docs/DATA_ARCHITECTURE.md).
/// </summary>
public sealed class Quantity : ValueObject
{
    public const int MaxScale = 4;

    private Quantity(decimal value) => Value = value;

    public decimal Value { get; }

    /// <summary>Creates a quantity, allowing negatives (e.g. reversal/adjustment lines).</summary>
    public static Result<Quantity> Create(decimal value)
    {
        if (GetScale(value) > MaxScale)
        {
            return Result.Failure<Quantity>(new Error(
                "quantity.scale_exceeded", $"Quantity scale must not exceed {MaxScale} decimal places."));
        }

        return Result.Success(new Quantity(value));
    }

    /// <summary>Creates a quantity that must be zero or positive (on-hand, received, picked...).</summary>
    public static Result<Quantity> CreateNonNegative(decimal value)
    {
        if (value < 0)
        {
            return Result.Failure<Quantity>(new Error(
                "quantity.negative", "Quantity must be zero or positive."));
        }

        return Create(value);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    private static int GetScale(decimal value) => value.Scale;
}
