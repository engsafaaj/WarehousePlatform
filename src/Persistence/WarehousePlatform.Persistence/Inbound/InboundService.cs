using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Inbound.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.Persistence.Inbound;

/// <summary>
/// Orchestrates receiving and putaway. Every stock change goes through the <see cref="MovementEngine"/>;
/// posting is atomic (one DB transaction wrapping the per-line engine calls) and idempotent
/// (document status + per-line idempotency keys). See ADR-0009.
/// </summary>
public sealed class InboundService(WarehouseDbContext db, MovementEngine engine)
{
    public async Task<Result<GoodsReceipt>> PostReceiptAsync(Guid receiptId, CancellationToken ct)
    {
        var receipt = await db.GoodsReceipts.Include(r => r.Lines).FirstOrDefaultAsync(r => r.Id == receiptId, ct);
        if (receipt is null)
        {
            return Result.Failure<GoodsReceipt>(new Error("inbound.receipt_not_found", "Goods receipt not found."));
        }

        if (receipt.Status == GoodsReceiptStatus.Posted)
        {
            return Result.Success(receipt); // idempotent: already posted
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        foreach (var line in receipt.Lines)
        {
            var receive = await engine.PostMovementAsync(new PostMovementCommand(
                receipt.WarehouseId, line.ItemId, MovementType.Receipt, null, receipt.ReceivingLocationId,
                line.LotNumber, line.LotExpiry, line.SerialNumber, line.Quantity, null, line.ReasonCodeId,
                "GoodsReceipt", receiptId, $"receipt:{receiptId}:line:{line.Id}"), ct);
            if (receive.IsFailure)
            {
                return Result.Failure<GoodsReceipt>(receive.Error);
            }

            if (line.ToInspection)
            {
                // Route to inspection: move the received quantity into Quarantined (not Available).
                var quarantine = await engine.PostMovementAsync(new PostMovementCommand(
                    receipt.WarehouseId, line.ItemId, MovementType.Quarantine, null, receipt.ReceivingLocationId,
                    line.LotNumber, line.LotExpiry, line.SerialNumber, line.Quantity, null, null,
                    "GoodsReceipt", receiptId, $"receipt:{receiptId}:line:{line.Id}:qtn"), ct);
                if (quarantine.IsFailure)
                {
                    return Result.Failure<GoodsReceipt>(quarantine.Error);
                }
            }
            else
            {
                db.PutawayTasks.Add(PutawayTask.Create(receipt.OrganizationId, receipt.WarehouseId, line.ItemId,
                    line.Quantity, line.LotNumber, line.SerialNumber, receipt.ReceivingLocationId, line.Id));
            }

            if (line.ExpectedReceiptLineId is { } expectedLineId)
            {
                var expectedLine = await db.Set<ExpectedReceiptLine>().FirstOrDefaultAsync(l => l.Id == expectedLineId, ct);
                expectedLine?.RecordReceived(line.Quantity);
            }
        }

        var posted = receipt.MarkPosted();
        if (posted.IsFailure)
        {
            return Result.Failure<GoodsReceipt>(posted.Error);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success(receipt);
    }

    public async Task<Result> ReverseReceiptAsync(Guid receiptId, Guid? reasonCodeId, CancellationToken ct)
    {
        var receipt = await db.GoodsReceipts.FirstOrDefaultAsync(r => r.Id == receiptId, ct);
        if (receipt is null)
        {
            return Result.Failure(new Error("inbound.receipt_not_found", "Goods receipt not found."));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Reverse status shifts (Quarantine) before the underlying Receipt so balances stay valid.
        var transactions = (await db.InventoryTransactions
                .Where(t => t.DocumentType == "GoodsReceipt" && t.DocumentId == receiptId
                    && (t.MovementType == MovementType.Receipt || t.MovementType == MovementType.Quarantine))
                .ToListAsync(ct))
            .OrderBy(t => t.MovementType == MovementType.Receipt ? 1 : 0)
            .ToList();

        foreach (var original in transactions)
        {
            var reverse = await engine.ReverseAsync(original.Id, reasonCodeId, $"reverse:{receiptId}:{original.Id}", ct);
            if (reverse.IsFailure)
            {
                return reverse.Error == Error.None ? Result.Failure(new Error("inbound.reverse_failed", "Reversal failed.")) : Result.Failure(reverse.Error);
            }
        }

        var reversed = receipt.MarkReversed();
        if (reversed.IsFailure)
        {
            return reversed;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    public async Task<Guid?> SuggestPutawayLocationAsync(Guid taskId, CancellationToken ct)
    {
        var task = await db.PutawayTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            return null;
        }

        // Rule-based (pluggable): first active, receivable storage/pick location other than the source.
        var suggestion = await db.Locations
            .Where(l => l.WarehouseId == task.WarehouseId && l.IsActive && l.IsReceivable && l.Id != task.FromLocationId
                && (l.Type == LocationType.Storage || l.Type == LocationType.Pick || l.Type == LocationType.Bulk))
            .OrderBy(l => l.Code)
            .Select(l => (Guid?)l.Id)
            .FirstOrDefaultAsync(ct);

        if (suggestion is { } locationId)
        {
            task.Suggest(locationId);
            await db.SaveChangesAsync(ct);
        }

        return suggestion;
    }

    public async Task<Result> CompletePutawayAsync(Guid taskId, Guid toLocationId, CancellationToken ct)
    {
        var task = await db.PutawayTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            return Result.Failure(new Error("inbound.putaway_not_found", "Putaway task not found."));
        }

        if (task.Status == PutawayStatus.Completed)
        {
            return Result.Success(); // idempotent
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var move = await engine.PostMovementAsync(new PostMovementCommand(
            task.WarehouseId, task.ItemId, MovementType.Move, task.FromLocationId, toLocationId,
            task.LotNumber, null, task.SerialNumber, task.Quantity, null, null,
            "Putaway", task.Id, $"putaway:{task.Id}"), ct);
        if (move.IsFailure)
        {
            return move.Error == Error.None ? Result.Failure(new Error("inbound.putaway_failed", "Putaway move failed.")) : Result.Failure(move.Error);
        }

        var completed = task.Complete(toLocationId);
        if (completed.IsFailure)
        {
            return completed;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }
}
