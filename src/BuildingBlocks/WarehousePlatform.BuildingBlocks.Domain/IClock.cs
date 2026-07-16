namespace WarehousePlatform.BuildingBlocks.Domain;

/// <summary>
/// Abstracts "now" so the domain never reads local machine time. Implementations MUST return UTC.
/// Injected everywhere a timestamp is needed (ledger entries, audit, documents).
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
