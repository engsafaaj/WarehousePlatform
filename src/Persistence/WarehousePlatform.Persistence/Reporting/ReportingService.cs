using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Replenishment.Domain;

namespace WarehousePlatform.Persistence.Reporting;

/// <summary>
/// Read-only operational reports and KPIs computed over the ledger and balance projection. Never mutates
/// stock; results reconcile with the ledger. All queries are org-scoped (tenant filter) and capped. Heavy
/// materialized read-models are deferred until history depth demands them (ADR-0013).
/// </summary>
public sealed class ReportingService(WarehouseDbContext db)
{
    private const int MaxRows = 500;

    /// <summary>An item's ledger (stock card) plus the current on-hand from the projection; the two reconcile.</summary>
    public async Task<StockCard> StockCardAsync(Guid itemId, CancellationToken ct)
    {
        var entries = await db.InventoryTransactions
            .Where(t => t.ItemId == itemId)
            .OrderBy(t => t.OccurredAtUtc).Take(MaxRows)
            .Select(t => new StockCardEntry(t.MovementType.ToString(), t.FromLocationId, t.ToLocationId, t.Quantity, t.DocumentType, t.OccurredAtUtc))
            .ToListAsync(ct);

        var onHand = await db.StockBalances.Where(b => b.ItemId == itemId).SumAsync(b => (decimal?)b.OnHand, ct) ?? 0m;
        return new StockCard(itemId, onHand, entries);
    }

    public Task<List<MovementRow>> MovementsAsync(Guid? itemId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var query = db.InventoryTransactions.AsQueryable();
        if (itemId is { } i)
        {
            query = query.Where(t => t.ItemId == i);
        }

        if (fromUtc is { } f)
        {
            query = query.Where(t => t.OccurredAtUtc >= f);
        }

        if (toUtc is { } to)
        {
            query = query.Where(t => t.OccurredAtUtc <= to);
        }

        return query.OrderByDescending(t => t.OccurredAtUtc).Take(MaxRows)
            .Select(t => new MovementRow(t.Id, t.ItemId, t.MovementType.ToString(), t.Quantity, t.DocumentType, t.OccurredAtUtc))
            .ToListAsync(ct);
    }

    public Task<List<MovementRow>> ByMovementTypeAsync(MovementType type, CancellationToken ct) =>
        db.InventoryTransactions.Where(t => t.MovementType == type)
            .OrderByDescending(t => t.OccurredAtUtc).Take(MaxRows)
            .Select(t => new MovementRow(t.Id, t.ItemId, t.MovementType.ToString(), t.Quantity, t.DocumentType, t.OccurredAtUtc))
            .ToListAsync(ct);

    /// <summary>Items whose available stock has fallen below their reorder-rule minimum.</summary>
    public async Task<IReadOnlyList<BelowMinRow>> BelowMinAsync(CancellationToken ct)
    {
        var rules = await db.Set<ReorderRule>().ToListAsync(ct);
        var rows = new List<BelowMinRow>();
        foreach (var rule in rules)
        {
            var available = await db.StockBalances.Where(b => b.WarehouseId == rule.WarehouseId && b.ItemId == rule.ItemId)
                .SumAsync(b => (decimal?)b.Available, ct) ?? 0m;
            if (available < rule.MinQty)
            {
                rows.Add(new BelowMinRow(rule.WarehouseId, rule.ItemId, available, rule.MinQty));
            }
        }

        return rows;
    }

    public async Task<DashboardSummary> DashboardSummaryAsync(CancellationToken ct)
    {
        var totalOnHand = await db.StockBalances.SumAsync(b => (decimal?)b.OnHand, ct) ?? 0m;
        var quarantined = await db.StockBalances.SumAsync(b => (decimal?)b.Quarantined, ct) ?? 0m;
        var blocked = await db.StockBalances.SumAsync(b => (decimal?)b.Blocked, ct) ?? 0m;
        var ledgerEntries = await db.InventoryTransactions.CountAsync(ct);
        var belowMin = (await BelowMinAsync(ct)).Count;
        return new DashboardSummary(totalOnHand, quarantined, blocked, ledgerEntries, belowMin);
    }
}

public sealed record StockCard(Guid ItemId, decimal CurrentOnHand, IReadOnlyList<StockCardEntry> Entries);
public sealed record StockCardEntry(string MovementType, Guid? FromLocationId, Guid? ToLocationId, decimal Quantity, string? DocumentType, DateTimeOffset OccurredAtUtc);
public sealed record MovementRow(Guid TransactionId, Guid ItemId, string MovementType, decimal Quantity, string? DocumentType, DateTimeOffset OccurredAtUtc);
public sealed record BelowMinRow(Guid WarehouseId, Guid ItemId, decimal Available, decimal MinQty);
public sealed record DashboardSummary(decimal TotalOnHand, decimal Quarantined, decimal Blocked, int LedgerEntries, int BelowMinItems);
