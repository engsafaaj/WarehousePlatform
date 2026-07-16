using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.UnitTests;

public class MoneyTests
{
    [Fact]
    public void Create_normalizes_currency_to_upper()
    {
        var result = Money.Create(10.50m, "usd");

        Assert.True(result.IsSuccess);
        Assert.Equal("USD", result.Value.Currency);
    }

    [Theory]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("")]
    public void Create_rejects_invalid_currency(string currency)
    {
        var result = Money.Create(1m, currency);

        Assert.True(result.IsFailure);
        Assert.Equal("money.currency_invalid", result.Error.Code);
    }

    [Fact]
    public void Create_rejects_scale_beyond_six_places()
    {
        var result = Money.Create(1.2345678m, "USD");

        Assert.True(result.IsFailure);
        Assert.Equal("money.scale_exceeded", result.Error.Code);
    }

    [Fact]
    public void Values_are_equal_by_components()
    {
        var a = Money.Create(5m, "USD").Value;
        var b = Money.Create(5m, "usd").Value;

        Assert.Equal(a, b);
    }
}
