using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.BuildingBlocks.Infrastructure;

/// <summary>Default <see cref="IClock"/>: always UTC.</summary>
public sealed class UtcClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
