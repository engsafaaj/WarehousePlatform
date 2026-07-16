namespace WarehousePlatform.BuildingBlocks.Infrastructure;

/// <summary>
/// Baseline platform metadata row. Its only job in PHASE-01 is to prove the EF Core + Npgsql
/// wiring end to end: snake_case mapping, <c>timestamptz</c>, and xmin-based concurrency.
/// Real domain tables arrive from PHASE-03 onward.
/// </summary>
public sealed class PlatformMeta
{
    public required string Key { get; set; }
    public required string Value { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    // Optimistic concurrency uses PostgreSQL's system xmin column, configured as a shadow
    // concurrency token in the DbContext (no real column is added). See OnModelCreating.
}
