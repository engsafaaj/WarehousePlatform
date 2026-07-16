using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.UnitTests;

public class QuantityTests
{
    [Fact]
    public void Create_accepts_value_within_scale()
    {
        var result = Quantity.Create(12.3456m);

        Assert.True(result.IsSuccess);
        Assert.Equal(12.3456m, result.Value.Value);
    }

    [Fact]
    public void Create_rejects_scale_beyond_four_places()
    {
        var result = Quantity.Create(1.23456m);

        Assert.True(result.IsFailure);
        Assert.Equal("quantity.scale_exceeded", result.Error.Code);
    }

    [Fact]
    public void CreateNonNegative_rejects_negative()
    {
        var result = Quantity.CreateNonNegative(-1m);

        Assert.True(result.IsFailure);
        Assert.Equal("quantity.negative", result.Error.Code);
    }

    [Fact]
    public void CreateNonNegative_allows_zero()
    {
        var result = Quantity.CreateNonNegative(0m);

        Assert.True(result.IsSuccess);
    }
}
