using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.InternalOperations.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.Persistence.InternalOperations;

/// <summary>
/// Orchestrates internal warehouse operations — relocation, multi-step transfer, adjustment, scrap,
/// counts, status changes and basic replenishment. Every stock change goes through the
/// <see cref="MovementEngine"/>; multi-step postings run in one DB transaction with per-line idempotency
/// keys. Approvals enforce segregation of duties; the per-warehouse negative-stock policy is honoured.
/// See ADR-0010.
/// </summary>
public sealed class InternalOperationsService(WarehouseDbContext db, MovementEngine engine, ICurrentUser currentUser)
{
    private string Subject => currentUser.Subject ?? "system";

    // ---- Relocation (same-warehouse move) ----

    public async Task<Result<RelocationTask>> RelocateAsync(
        Guid warehouseId, Guid itemId, decimal quantity, string? lotNumber, string? serialNumber,
        Guid fromLocationId, Guid toLocationId, string? idempotencyKey, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure<RelocationTask>(NoOrg());
        }

        var task = RelocationTask.Create(org, warehouseId, itemId, quantity, lotNumber, serialNumber, fromLocationId, toLocationId);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var move = await engine.PostMovementAsync(new PostMovementCommand(
            warehouseId, itemId, MovementType.Move, fromLocationId, toLocationId, lotNumber, null, serialNumber,
            quantity, null, null, "Relocation", task.Id, idempotencyKey ?? $"relocation:{task.Id}"), ct);
        if (move.IsFailure)
        {
            return Result.Failure<RelocationTask>(move.Error);
        }

        db.Set<RelocationTask>().Add(task);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success(task);
    }

    public Task<Result> ReverseRelocationAsync(Guid relocationId, Guid? reasonCodeId, CancellationToken ct) =>
        ReverseDocumentAsync<RelocationTask>(relocationId, "Relocation", reasonCodeId,
            t => t.MarkReversed(), ct);

    // ---- Warehouse transfer (multi-step) ----

    public async Task<Result> PostTransferAsync(Guid transferId, CancellationToken ct)
    {
        var transfer = await db.Set<WarehouseTransfer>().Include(t => t.Lines).FirstOrDefaultAsync(t => t.Id == transferId, ct);
        if (transfer is null)
        {
            return Result.Failure(TransferNotFound());
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var line in transfer.Lines)
        {
            var issue = await engine.PostMovementAsync(new PostMovementCommand(
                transfer.SourceWarehouseId, line.ItemId, MovementType.Issue, transfer.SourceLocationId, null,
                line.LotNumber, null, line.SerialNumber, line.Quantity, null, null,
                "Transfer", transfer.Id, $"transfer:{transfer.Id}:ship:line:{line.Id}"), ct);
            if (issue.IsFailure)
            {
                return Result.Failure(issue.Error);
            }

            line.RecordShipped();
        }

        var shipped = transfer.MarkShipped();
        if (shipped.IsFailure)
        {
            return shipped;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    /// <summary>Receives some or all in-transit lines at the destination. Partial receive is allowed.</summary>
    public async Task<Result> ReceiveTransferAsync(
        Guid transferId, IReadOnlyDictionary<Guid, decimal> receiptsByLine, bool close, Guid? transitLossReasonCodeId, CancellationToken ct)
    {
        var transfer = await db.Set<WarehouseTransfer>().Include(t => t.Lines).FirstOrDefaultAsync(t => t.Id == transferId, ct);
        if (transfer is null)
        {
            return Result.Failure(TransferNotFound());
        }

        if (transfer.Status != TransferStatus.InTransit)
        {
            return Result.Failure(new Error("internal.transfer_not_in_transit", "Only an in-transit transfer can be received."));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var (lineId, quantity) in receiptsByLine)
        {
            var line = transfer.Lines.FirstOrDefault(l => l.Id == lineId);
            if (line is null)
            {
                return Result.Failure(new Error("internal.transfer_line_not_found", "Transfer line not found."));
            }

            var before = line.ReceivedQty;
            var record = line.RecordReceived(quantity);
            if (record.IsFailure)
            {
                return record;
            }

            var receipt = await engine.PostMovementAsync(new PostMovementCommand(
                transfer.DestinationWarehouseId, line.ItemId, MovementType.Receipt, null, transfer.DestinationLocationId,
                line.LotNumber, null, line.SerialNumber, quantity, null, null,
                "Transfer", transfer.Id, $"transfer:{transfer.Id}:recv:line:{line.Id}:{before}"), ct);
            if (receipt.IsFailure)
            {
                return Result.Failure(receipt.Error);
            }
        }

        if (close)
        {
            // Any line still showing InTransit here is a transit loss (issued from source, never received).
            var received = transfer.MarkReceived(transitLossReasonCodeId);
            if (received.IsFailure)
            {
                return received;
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    // ---- Adjustment (approval + SoD + negative-stock policy) ----

    public async Task<Result> PostAdjustmentAsync(Guid adjustmentId, CancellationToken ct)
    {
        var adjustment = await db.Set<StockAdjustment>().Include(a => a.Lines).FirstOrDefaultAsync(a => a.Id == adjustmentId, ct);
        if (adjustment is null)
        {
            return Result.Failure(new Error("internal.adjustment_not_found", "Adjustment not found."));
        }

        var warehouse = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == adjustment.WarehouseId, ct);
        if (warehouse is null)
        {
            return Result.Failure(new Error("internal.warehouse_not_found", "Warehouse not found."));
        }

        var approvalRequired = adjustment.TotalAbsoluteQuantity > warehouse.ApprovalThresholdQty;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var line in adjustment.Lines.Where(l => l.Delta != 0))
        {
            var post = await PostSignedDeltaAsync(adjustment.WarehouseId, line.ItemId, line.LocationId,
                line.LotNumber, line.SerialNumber, line.Delta, adjustment.ReasonCodeId, "Adjustment", adjustment.Id,
                $"adjustment:{adjustment.Id}:line:{line.Id}", warehouse.AllowNegativeStock, ct);
            if (post.IsFailure)
            {
                return post;
            }
        }

        var posted = adjustment.MarkPosted(approvalRequired);
        if (posted.IsFailure)
        {
            return posted;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    public Task<Result> ReverseAdjustmentAsync(Guid adjustmentId, Guid? reasonCodeId, CancellationToken ct) =>
        ReverseDocumentAsync<StockAdjustment>(adjustmentId, "Adjustment", reasonCodeId, a => a.MarkReversed(), ct);

    // ---- Scrap (approval + SoD) ----

    public async Task<Result> PostScrapAsync(Guid scrapId, CancellationToken ct)
    {
        var scrap = await db.Set<ScrapOrder>().FirstOrDefaultAsync(s => s.Id == scrapId, ct);
        if (scrap is null)
        {
            return Result.Failure(new Error("internal.scrap_not_found", "Scrap order not found."));
        }

        if (scrap.Status == ApprovalStatus.Posted)
        {
            return Result.Success(); // idempotent
        }

        var warehouse = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == scrap.WarehouseId, ct);
        if (warehouse is null)
        {
            return Result.Failure(new Error("internal.warehouse_not_found", "Warehouse not found."));
        }

        var approvalRequired = scrap.Quantity > warehouse.ApprovalThresholdQty;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var issue = await engine.PostMovementAsync(new PostMovementCommand(
            scrap.WarehouseId, scrap.ItemId, MovementType.Issue, scrap.LocationId, null,
            scrap.LotNumber, null, scrap.SerialNumber, scrap.Quantity, null, scrap.ReasonCodeId,
            "Scrap", scrap.Id, $"scrap:{scrap.Id}", warehouse.AllowNegativeStock), ct);
        if (issue.IsFailure)
        {
            return Result.Failure(issue.Error);
        }

        var posted = scrap.MarkPosted(approvalRequired);
        if (posted.IsFailure)
        {
            return posted;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    public Task<Result> ReverseScrapAsync(Guid scrapId, Guid? reasonCodeId, CancellationToken ct) =>
        ReverseDocumentAsync<ScrapOrder>(scrapId, "Scrap", reasonCodeId, s => s.MarkReversed(), ct);

    // ---- Counts (cycle & physical) ----

    /// <summary>Snapshots the current system quantity per balance in scope so variance can be computed.</summary>
    public async Task<StockCount> CreateCountAsync(Guid warehouseId, CountKind kind, bool blind, Guid? locationId, CancellationToken ct)
    {
        var org = currentUser.OrganizationId ?? Guid.Empty;
        var count = StockCount.Create(org, warehouseId, kind, blind);

        var balances = await db.StockBalances
            .Where(b => b.WarehouseId == warehouseId && (locationId == null || b.LocationId == locationId))
            .Select(b => new { b.ItemId, b.LocationId, b.LotId, b.SerialId, b.OnHand })
            .ToListAsync(ct);
        foreach (var b in balances)
        {
            count.AddLine(b.ItemId, b.LocationId, b.LotId, b.SerialId, b.OnHand);
        }

        db.Set<StockCount>().Add(count);
        await db.SaveChangesAsync(ct);
        return count;
    }

    public async Task<Result> PostCountAsync(Guid countId, CancellationToken ct)
    {
        var count = await db.Set<StockCount>().Include(c => c.Lines).FirstOrDefaultAsync(c => c.Id == countId, ct);
        if (count is null)
        {
            return Result.Failure(new Error("internal.count_not_found", "Count not found."));
        }

        var warehouse = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == count.WarehouseId, ct);
        var allowNegative = warehouse?.AllowNegativeStock ?? false;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var line in count.Lines)
        {
            if (line.Variance is not { } variance || variance == 0)
            {
                continue;
            }

            var lotNumber = await LotNumberAsync(line.LotId, ct);
            var post = await PostSignedDeltaAsync(count.WarehouseId, line.ItemId, line.LocationId,
                lotNumber, null, variance, null, "Count", count.Id, $"count:{count.Id}:line:{line.Id}", allowNegative, ct);
            if (post.IsFailure)
            {
                return post;
            }
        }

        var posted = count.MarkPosted();
        if (posted.IsFailure)
        {
            return posted;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    // ---- Status changes (block / unblock / quarantine release) ----

    public async Task<Result> ChangeStatusAsync(
        Guid warehouseId, Guid itemId, Guid locationId, string? lotNumber, string? serialNumber,
        StockStatus fromStatus, StockStatus toStatus, decimal quantity, string? idempotencyKey, CancellationToken ct)
    {
        var movementType = (fromStatus, toStatus) switch
        {
            (StockStatus.Available, StockStatus.Blocked) => MovementType.Block,
            (StockStatus.Blocked, StockStatus.Available) => MovementType.Unblock,
            (StockStatus.Available, StockStatus.Quarantined) => MovementType.Quarantine,
            (StockStatus.Quarantined, StockStatus.Available) => MovementType.ReleaseQuarantine,
            _ => (MovementType?)null,
        };
        if (movementType is not { } type)
        {
            return Result.Failure(new Error("internal.status_change_unsupported", $"Status change {fromStatus}→{toStatus} is not supported."));
        }

        var result = await engine.PostMovementAsync(new PostMovementCommand(
            warehouseId, itemId, type, locationId, locationId, lotNumber, null, serialNumber,
            quantity, null, null, "StatusChange", null, idempotencyKey), ct);
        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    // ---- Basic replenishment (min threshold) ----

    /// <summary>Creates a task for each pick-location balance below <paramref name="minQty"/>, sourced from
    /// the first bulk/storage location with available stock of that item. Basic seed; full engine in PHASE-09.</summary>
    public async Task<IReadOnlyList<ReplenishmentTask>> GenerateReplenishmentAsync(Guid warehouseId, decimal minQty, CancellationToken ct)
    {
        var org = currentUser.OrganizationId ?? Guid.Empty;
        var pickLocations = await db.Locations
            .Where(l => l.WarehouseId == warehouseId && l.IsActive && l.Type == LocationType.Pick)
            .Select(l => l.Id).ToListAsync(ct);
        var bulkLocations = await db.Locations
            .Where(l => l.WarehouseId == warehouseId && l.IsActive && (l.Type == LocationType.Bulk || l.Type == LocationType.Storage))
            .Select(l => l.Id).ToListAsync(ct);

        var shortages = await db.StockBalances
            .Where(b => b.WarehouseId == warehouseId && pickLocations.Contains(b.LocationId) && b.Available < minQty)
            .ToListAsync(ct);

        var created = new List<ReplenishmentTask>();
        foreach (var shortage in shortages)
        {
            var need = minQty - shortage.Available;
            var source = await db.StockBalances.FirstOrDefaultAsync(b =>
                b.WarehouseId == warehouseId && bulkLocations.Contains(b.LocationId)
                && b.ItemId == shortage.ItemId && b.Available > 0, ct);
            if (source is null)
            {
                continue;
            }

            var qty = Math.Min(need, source.Available);
            var task = ReplenishmentTask.Create(org, warehouseId, shortage.ItemId, qty, source.LocationId, shortage.LocationId);
            db.Set<ReplenishmentTask>().Add(task);
            created.Add(task);
        }

        if (created.Count > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        return created;
    }

    public async Task<Result> CompleteReplenishmentAsync(Guid taskId, CancellationToken ct)
    {
        var task = await db.Set<ReplenishmentTask>().FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            return Result.Failure(new Error("internal.replenishment_not_found", "Replenishment task not found."));
        }

        if (task.Status == ReplenishmentStatus.Completed)
        {
            return Result.Success(); // idempotent
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var move = await engine.PostMovementAsync(new PostMovementCommand(
            task.WarehouseId, task.ItemId, MovementType.Move, task.FromLocationId, task.ToLocationId,
            null, null, null, task.Quantity, null, null, "Replenishment", task.Id, $"replenishment:{task.Id}"), ct);
        if (move.IsFailure)
        {
            return Result.Failure(move.Error);
        }

        var completed = task.Complete();
        if (completed.IsFailure)
        {
            return completed;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    // ---- Helpers ----

    /// <summary>
    /// Posts a signed quantity change through the engine. The engine only accepts positive quantities, so an
    /// increase becomes an <c>Adjust</c> at the location and a decrease becomes an <c>Issue</c> from it — the
    /// latter honours the negative-stock policy. Reversal handles both movement types.
    /// </summary>
    private async Task<Result> PostSignedDeltaAsync(
        Guid warehouseId, Guid itemId, Guid locationId, string? lotNumber, string? serialNumber, decimal delta,
        Guid? reasonCodeId, string documentType, Guid documentId, string idempotencyKey, bool allowNegative, CancellationToken ct)
    {
        var command = delta > 0
            ? new PostMovementCommand(warehouseId, itemId, MovementType.Adjust, null, locationId,
                lotNumber, null, serialNumber, delta, null, reasonCodeId, documentType, documentId, idempotencyKey, allowNegative)
            : new PostMovementCommand(warehouseId, itemId, MovementType.Issue, locationId, null,
                lotNumber, null, serialNumber, -delta, null, reasonCodeId, documentType, documentId, idempotencyKey, allowNegative);

        var result = await engine.PostMovementAsync(command, ct);
        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    /// <summary>Reverses every forward ledger entry of a document, then applies the document's own state change.</summary>
    private async Task<Result> ReverseDocumentAsync<TDoc>(Guid documentId, string documentType, Guid? reasonCodeId, Func<TDoc, Result> markReversed, CancellationToken ct)
        where TDoc : Entity<Guid>
    {
        // Query via the DbSet (not Find) so the tenant query filter applies — no cross-org reversal.
        var document = await db.Set<TDoc>().FirstOrDefaultAsync(d => d.Id == documentId, ct);
        if (document is null)
        {
            return Result.Failure(new Error("internal.document_not_found", "Document not found."));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var transactions = await db.InventoryTransactions
            .Where(t => t.DocumentType == documentType && t.DocumentId == documentId && t.MovementType != MovementType.Reversal)
            .ToListAsync(ct);
        foreach (var original in transactions)
        {
            var reverse = await engine.ReverseAsync(original.Id, reasonCodeId, $"reverse:{documentType}:{original.Id}", ct);
            if (reverse.IsFailure)
            {
                return Result.Failure(reverse.Error);
            }
        }

        var marked = markReversed(document);
        if (marked.IsFailure)
        {
            return marked;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private Task<string?> LotNumberAsync(Guid? lotId, CancellationToken ct) =>
        lotId is { } id
            ? db.Lots.Where(l => l.Id == id).Select(l => l.LotNumber).FirstOrDefaultAsync(ct)!
            : Task.FromResult<string?>(null);

    private static Error NoOrg() => new("no_organization_context", "No organization context.");
    private static Error TransferNotFound() => new("internal.transfer_not_found", "Transfer not found.");
}
