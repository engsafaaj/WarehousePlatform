using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Replenishment.Domain;

namespace WarehousePlatform.Persistence.Replenishment;

/// <summary>
/// Reorder rules and the suggestion engine. Suggestions are <b>recommendations only</b> — they never create a
/// purchase order or move stock. Replenishment suggestions fire when available stock is at/below the reorder
/// point; transfer suggestions recommend moving surplus (&gt; max) to a deficit (&lt; min). See ADR-0013.
/// </summary>
public sealed class ReplenishmentService(WarehouseDbContext db, ICurrentUser currentUser)
{
    public async Task<Result> UpsertRuleAsync(Guid warehouseId, Guid itemId, decimal minQty, decimal maxQty,
        decimal safetyStock, decimal reorderPoint, decimal reorderQty, int leadTimeDays, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure(new Error("no_organization_context", "No organization context."));
        }

        var rule = await db.Set<ReorderRule>().FirstOrDefaultAsync(r => r.WarehouseId == warehouseId && r.ItemId == itemId, ct);
        if (rule is null)
        {
            db.Set<ReorderRule>().Add(ReorderRule.Create(org, warehouseId, itemId, minQty, maxQty, safetyStock, reorderPoint, reorderQty, leadTimeDays));
        }
        else
        {
            rule.Update(minQty, maxQty, safetyStock, reorderPoint, reorderQty, leadTimeDays);
        }

        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<ReplenishmentSuggestion>> ReplenishmentSuggestionsAsync(CancellationToken ct)
    {
        var rules = await db.Set<ReorderRule>().ToListAsync(ct);
        var suggestions = new List<ReplenishmentSuggestion>();
        foreach (var rule in rules)
        {
            var available = await AvailableAsync(rule.WarehouseId, rule.ItemId, ct);
            if (available > rule.ReorderPoint)
            {
                continue;
            }

            var qty = rule.ReorderQty;
            if (rule.MaxQty > 0 && available + qty > rule.MaxQty)
            {
                qty = rule.MaxQty - available;
            }

            if (qty > 0)
            {
                suggestions.Add(new ReplenishmentSuggestion(rule.WarehouseId, rule.ItemId, available, rule.ReorderPoint, qty));
            }
        }

        return suggestions;
    }

    public async Task<IReadOnlyList<TransferSuggestion>> TransferSuggestionsAsync(CancellationToken ct)
    {
        var rules = await db.Set<ReorderRule>().ToListAsync(ct);
        var suggestions = new List<TransferSuggestion>();
        foreach (var byItem in rules.GroupBy(r => r.ItemId).Where(g => g.Count() >= 2))
        {
            var deficits = new List<(ReorderRule Rule, decimal Need)>();
            var surpluses = new List<(ReorderRule Rule, decimal Excess)>();
            foreach (var rule in byItem)
            {
                var available = await AvailableAsync(rule.WarehouseId, rule.ItemId, ct);
                if (available < rule.MinQty)
                {
                    deficits.Add((rule, rule.MinQty - available));
                }
                else if (rule.MaxQty > 0 && available > rule.MaxQty)
                {
                    surpluses.Add((rule, available - rule.MaxQty));
                }
            }

            foreach (var deficit in deficits)
            {
                var surplus = surpluses.FirstOrDefault(s => s.Excess > 0);
                if (surplus.Rule is null)
                {
                    continue;
                }

                var qty = Math.Min(deficit.Need, surplus.Excess);
                suggestions.Add(new TransferSuggestion(byItem.Key, surplus.Rule.WarehouseId, deficit.Rule.WarehouseId, qty));
                surpluses.Remove(surplus);
                surpluses.Add((surplus.Rule, surplus.Excess - qty));
            }
        }

        return suggestions;
    }

    private async Task<decimal> AvailableAsync(Guid warehouseId, Guid itemId, CancellationToken ct) =>
        await db.StockBalances.Where(b => b.WarehouseId == warehouseId && b.ItemId == itemId)
            .SumAsync(b => (decimal?)b.Available, ct) ?? 0m;
}

public sealed record ReplenishmentSuggestion(Guid WarehouseId, Guid ItemId, decimal Available, decimal ReorderPoint, decimal SuggestedQty);

public sealed record TransferSuggestion(Guid ItemId, Guid FromWarehouseId, Guid ToWarehouseId, decimal SuggestedQty);
