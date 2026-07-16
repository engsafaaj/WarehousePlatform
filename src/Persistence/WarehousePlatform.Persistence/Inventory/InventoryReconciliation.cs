using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Modules.Inventory.Domain;

namespace WarehousePlatform.Persistence.Inventory;

/// <summary>Identity of a stock-balance row for reconciliation/rebuild.</summary>
public readonly record struct StockKeyTuple(Guid WarehouseId, Guid ItemId, Guid LocationId, Guid? LotId, Guid? SerialId);

public sealed record Buckets(decimal OnHand, decimal Available, decimal Reserved, decimal Blocked, decimal Quarantined)
{
    public static readonly Buckets Zero = new(0, 0, 0, 0, 0);

    public Buckets Add(Buckets other) => new(
        OnHand + other.OnHand, Available + other.Available, Reserved + other.Reserved,
        Blocked + other.Blocked, Quarantined + other.Quarantined);

    public Buckets Negate() => new(-OnHand, -Available, -Reserved, -Blocked, -Quarantined);
}

public sealed record DriftRow(StockKeyTuple Key, Buckets Stored, Buckets Computed);
public sealed record ReconcileReport(int KeysChecked, IReadOnlyList<DriftRow> Drift)
{
    public bool IsClean => Drift.Count == 0;
}

/// <summary>
/// Rebuilds the stock-balance projection deterministically from the immutable ledger and reconciles the
/// stored projection against it. The ledger is the source of truth; the balance is a rebuildable cache.
/// </summary>
public sealed class InventoryReconciliation(WarehouseDbContext db)
{
    public async Task<IReadOnlyDictionary<StockKeyTuple, Buckets>> ComputeFromLedgerAsync(Guid org, CancellationToken ct)
    {
        var transactions = await db.InventoryTransactions
            .OrderBy(t => t.PostedAtUtc).ThenBy(t => t.Id)
            .ToListAsync(ct);

        var byId = transactions.ToDictionary(t => t.Id);
        var result = new Dictionary<StockKeyTuple, Buckets>();

        void Apply(StockKeyTuple key, Buckets delta) =>
            result[key] = result.TryGetValue(key, out var current) ? current.Add(delta) : Buckets.Zero.Add(delta);

        foreach (var txn in transactions)
        {
            foreach (var (key, delta) in DeltasOf(txn, byId))
            {
                Apply(key, delta);
            }
        }

        return result;
    }

    public async Task<ReconcileReport> ReconcileAsync(Guid org, CancellationToken ct)
    {
        var computed = await ComputeFromLedgerAsync(org, ct);
        var stored = await db.StockBalances.ToListAsync(ct);
        var storedByKey = stored.ToDictionary(
            b => new StockKeyTuple(b.WarehouseId, b.ItemId, b.LocationId, b.LotId, b.SerialId),
            b => new Buckets(b.OnHand, b.Available, b.Reserved, b.Blocked, b.Quarantined));

        var drift = new List<DriftRow>();
        foreach (var key in computed.Keys.Union(storedByKey.Keys))
        {
            var c = computed.GetValueOrDefault(key, Buckets.Zero);
            var s = storedByKey.GetValueOrDefault(key, Buckets.Zero);
            if (c != s)
            {
                drift.Add(new DriftRow(key, s, c));
            }
        }

        return new ReconcileReport(computed.Keys.Union(storedByKey.Keys).Count(), drift);
    }

    /// <summary>Overwrites the stored projection with the ledger-derived truth. Admin-guarded, idempotent.</summary>
    public async Task<ReconcileReport> RebuildAsync(Guid org, CancellationToken ct)
    {
        var report = await ReconcileAsync(org, ct);
        var computed = await ComputeFromLedgerAsync(org, ct);
        var stored = await db.StockBalances.ToListAsync(ct);
        var storedByKey = stored.ToDictionary(b => new StockKeyTuple(b.WarehouseId, b.ItemId, b.LocationId, b.LotId, b.SerialId));

        foreach (var (key, buckets) in computed)
        {
            if (storedByKey.TryGetValue(key, out var existing))
            {
                existing.OverwriteFromRebuild(buckets.OnHand, buckets.Available, buckets.Reserved, buckets.Blocked, buckets.Quarantined);
            }
            else
            {
                var fresh = StockBalance.CreateEmpty(org, key.WarehouseId, key.ItemId, key.LocationId, key.LotId, key.SerialId);
                fresh.OverwriteFromRebuild(buckets.OnHand, buckets.Available, buckets.Reserved, buckets.Blocked, buckets.Quarantined);
                db.StockBalances.Add(fresh);
            }
        }

        await db.SaveChangesAsync(ct);
        return report;
    }

    private static IEnumerable<(StockKeyTuple Key, Buckets Delta)> DeltasOf(
        InventoryTransaction txn, IReadOnlyDictionary<Guid, InventoryTransaction> byId)
    {
        var q = txn.Quantity;
        var location = txn.ToLocationId ?? txn.FromLocationId ?? Guid.Empty;
        StockKeyTuple Key(Guid loc) => new(txn.WarehouseId, txn.ItemId, loc, txn.LotId, txn.SerialId);

        switch (txn.MovementType)
        {
            case MovementType.Receipt:
            case MovementType.Adjust:
                yield return (Key(location), new Buckets(q, q, 0, 0, 0));
                break;
            case MovementType.Issue:
                yield return (Key(txn.FromLocationId ?? location), new Buckets(-q, -q, 0, 0, 0));
                break;
            case MovementType.Move:
                yield return (Key(txn.FromLocationId!.Value), new Buckets(-q, -q, 0, 0, 0));
                yield return (Key(txn.ToLocationId!.Value), new Buckets(q, q, 0, 0, 0));
                break;
            case MovementType.Reserve:
                yield return (Key(location), new Buckets(0, -q, q, 0, 0));
                break;
            case MovementType.ReleaseReservation:
                yield return (Key(location), new Buckets(0, q, -q, 0, 0));
                break;
            case MovementType.ConfirmReservation:
                yield return (Key(txn.FromLocationId ?? location), new Buckets(-q, 0, -q, 0, 0));
                break;
            case MovementType.Block:
                yield return (Key(location), new Buckets(0, -q, 0, q, 0));
                break;
            case MovementType.Unblock:
                yield return (Key(location), new Buckets(0, q, 0, -q, 0));
                break;
            case MovementType.Quarantine:
                yield return (Key(location), new Buckets(0, -q, 0, 0, q));
                break;
            case MovementType.ReleaseQuarantine:
                yield return (Key(location), new Buckets(0, q, 0, 0, -q));
                break;
            case MovementType.Reversal:
                if (txn.ReversesTransactionId is { } originalId && byId.TryGetValue(originalId, out var original))
                {
                    foreach (var (key, delta) in DeltasOf(original, byId))
                    {
                        yield return (key, delta.Negate());
                    }
                }

                break;
            default:
                break;
        }
    }
}
