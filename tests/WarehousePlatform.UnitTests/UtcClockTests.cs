using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.BuildingBlocks.Infrastructure;

namespace WarehousePlatform.UnitTests;

public class UtcClockTests
{
    [Fact]
    public void UtcNow_is_in_utc()
    {
        IClock clock = new UtcClock();

        Assert.Equal(TimeSpan.Zero, clock.UtcNow.Offset);
    }
}
