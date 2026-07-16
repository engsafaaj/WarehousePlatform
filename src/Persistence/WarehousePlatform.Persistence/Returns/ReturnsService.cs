using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Quality.Domain;
using WarehousePlatform.Modules.Returns.Domain;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.Persistence.Returns;

/// <summary>
/// Orchestrates returns: receiving returned stock (Receipt then Quarantine, so it lands Quarantined pending
/// inspection) and dispositioning it (restock / quarantine / scrap / return-to-supplier / rework). Every
/// stock change posts through the <see cref="MovementEngine"/>; reversal appends compensating movements that
/// preserve the trace chain. See ADR-0012.
/// </summary>
public sealed class ReturnsService(WarehouseDbContext db, MovementEngine engine)
{
    public async Task<Result> ReceiveAsync(Guid returnId, CancellationToken ct)
    {
        var order = await db.Set<ReturnOrder>().Include(r => r.Lines).FirstOrDefaultAsync(r => r.Id == returnId, ct);
        if (order is null)
        {
            return Result.Failure(NotFound());
        }

        if (order.Status == ReturnStatus.Received)
        {
            return Result.Success(); // idempotent
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var line in order.Lines)
        {
            var receipt = await engine.PostMovementAsync(new PostMovementCommand(
                order.WarehouseId, line.ItemId, MovementType.Receipt, null, order.ReturnLocationId,
                line.LotNumber, line.LotExpiry, line.SerialNumber, line.Quantity, null, null,
                "Return", returnId, $"return:{returnId}:line:{line.Id}"), ct);
            if (receipt.IsFailure)
            {
                return Result.Failure(receipt.Error);
            }

            // Returned stock is held Quarantined pending inspection/disposition.
            var quarantine = await engine.PostMovementAsync(new PostMovementCommand(
                order.WarehouseId, line.ItemId, MovementType.Quarantine, null, order.ReturnLocationId,
                line.LotNumber, line.LotExpiry, line.SerialNumber, line.Quantity, null, null,
                "Return", returnId, $"return:{returnId}:line:{line.Id}:qtn"), ct);
            if (quarantine.IsFailure)
            {
                return Result.Failure(quarantine.Error);
            }
        }

        var received = order.MarkReceived();
        if (received.IsFailure)
        {
            return received;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DispositionLineAsync(Guid returnId, Guid lineId, DispositionType disposition, CancellationToken ct)
    {
        var order = await db.Set<ReturnOrder>().Include(r => r.Lines).FirstOrDefaultAsync(r => r.Id == returnId, ct);
        if (order is null)
        {
            return Result.Failure(NotFound());
        }

        var line = order.Lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null)
        {
            return Result.Failure(new Error("returns.line_not_found", "Return line not found."));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var applied = await ApplyDispositionAsync(order, line, disposition, ct);
        if (applied.IsFailure)
        {
            return applied;
        }

        line.SetDisposition(disposition);
        if (order.Lines.All(l => l.Disposition is not null))
        {
            var done = order.MarkDispositioned();
            if (done.IsFailure)
            {
                return done;
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private async Task<Result> ApplyDispositionAsync(ReturnOrder order, ReturnLine line, DispositionType disposition, CancellationToken ct)
    {
        var key = $"disposition:{order.Id}:line:{line.Id}";
        switch (disposition)
        {
            case DispositionType.Quarantine:
                return Result.Success(); // already Quarantined from receipt — nothing to post

            case DispositionType.Restock:
                return await ReleaseAsync(order, line, $"{key}:restock", ct);

            case DispositionType.Rework:
                db.Set<ReworkOrder>().Add(ReworkOrder.Create(order.OrganizationId, order.WarehouseId, line.ItemId, order.ReturnLocationId, line.LotNumber, line.Quantity));
                return Result.Success(); // stock stays Quarantined until the rework order completes

            case DispositionType.Scrap:
            case DispositionType.ReturnToSupplier:
            {
                // Release from Quarantined back to Available, then issue it out (to scrap / back to supplier).
                var release = await ReleaseAsync(order, line, $"{key}:release", ct);
                if (release.IsFailure)
                {
                    return release;
                }

                var issue = await engine.PostMovementAsync(new PostMovementCommand(
                    order.WarehouseId, line.ItemId, MovementType.Issue, order.ReturnLocationId, null,
                    line.LotNumber, null, line.SerialNumber, line.Quantity, null, null,
                    "Disposition", order.Id, $"{key}:issue"), ct);
                return issue.IsSuccess ? Result.Success() : Result.Failure(issue.Error);
            }

            default:
                return Result.Failure(new Error("returns.disposition_unsupported", $"Disposition {disposition} is not supported."));
        }
    }

    private async Task<Result> ReleaseAsync(ReturnOrder order, ReturnLine line, string key, CancellationToken ct)
    {
        var release = await engine.PostMovementAsync(new PostMovementCommand(
            order.WarehouseId, line.ItemId, MovementType.ReleaseQuarantine, null, order.ReturnLocationId,
            line.LotNumber, null, line.SerialNumber, line.Quantity, null, null,
            "Disposition", order.Id, key), ct);
        return release.IsSuccess ? Result.Success() : Result.Failure(release.Error);
    }

    public async Task<Result> ReverseAsync(Guid returnId, Guid? reasonCodeId, CancellationToken ct)
    {
        var order = await db.Set<ReturnOrder>().FirstOrDefaultAsync(r => r.Id == returnId, ct);
        if (order is null)
        {
            return Result.Failure(NotFound());
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Reverse in reverse-chronological order so each undo is valid (dispositions before the receipt/quarantine).
        var transactions = await db.InventoryTransactions
            .Where(t => (t.DocumentType == "Return" || t.DocumentType == "Disposition") && t.DocumentId == returnId && t.MovementType != MovementType.Reversal)
            .OrderByDescending(t => t.PostedAtUtc)
            .ToListAsync(ct);
        foreach (var original in transactions)
        {
            var reverse = await engine.ReverseAsync(original.Id, reasonCodeId, $"reverse:return:{original.Id}", ct);
            if (reverse.IsFailure)
            {
                return Result.Failure(reverse.Error);
            }
        }

        var reversed = order.MarkReversed();
        if (reversed.IsFailure)
        {
            return reversed;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private static Error NotFound() => new("returns.not_found", "Return order not found.");
}
