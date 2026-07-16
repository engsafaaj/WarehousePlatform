namespace WarehousePlatform.BuildingBlocks.Domain;

/// <summary>
/// Mutable aggregates expose a provider-neutral optimistic-concurrency token. The persistence
/// layer marks <see cref="Version"/> as a concurrency token and increments it on each update.
/// (Row-version semantics on the inventory ledger are hardened in PHASE-04.)
/// </summary>
public interface IConcurrencyVersioned
{
    int Version { get; }
}
