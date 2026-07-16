using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Quality.Domain;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.Persistence.Quality;

/// <summary>
/// Quality inspection (sampling plan → inspect → accept/reject), quarantine release, rework, and
/// traceability. Acceptance releases quarantined stock to Available through the engine; rejection keeps it
/// quarantined. Backward/forward trace, recall simulation and expiry controls are read-only computations over
/// the immutable ledger (no denormalized trace store). See ADR-0012.
/// </summary>
public sealed class QualityService(WarehouseDbContext db, MovementEngine engine, IClock clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    // ---- Quality order lifecycle ----

    public async Task<Result> SampleAsync(Guid orderId, Guid samplingPlanId, CancellationToken ct)
    {
        var order = await db.Set<QualityOrder>().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return Result.Failure(OrderNotFound());
        }

        var plan = await db.Set<SamplingPlan>().FirstOrDefaultAsync(p => p.Id == samplingPlanId, ct);
        if (plan is null)
        {
            return Result.Failure(new Error("quality.sampling_plan_not_found", "Sampling plan not found."));
        }

        var sampled = order.Sample(plan.Id, plan.SampleSize, plan.AcceptanceNumber);
        if (sampled.IsFailure)
        {
            return sampled;
        }

        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> InspectAsync(Guid orderId, int defectsFound, CancellationToken ct)
    {
        var order = await db.Set<QualityOrder>().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return Result.Failure(OrderNotFound());
        }

        var inspected = order.Inspect(defectsFound);
        if (inspected.IsFailure)
        {
            return inspected;
        }

        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> AcceptAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.Set<QualityOrder>().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return Result.Failure(OrderNotFound());
        }

        var accept = order.Accept();
        if (accept.IsFailure)
        {
            return accept;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var release = await engine.PostMovementAsync(new PostMovementCommand(
            order.WarehouseId, order.ItemId, MovementType.ReleaseQuarantine, null, order.LocationId,
            order.LotNumber, null, null, order.Quantity, null, null,
            "Quality", order.Id, $"quality:{order.Id}:accept"), ct);
        if (release.IsFailure)
        {
            return Result.Failure(release.Error);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    public async Task<Result> RejectAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.Set<QualityOrder>().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return Result.Failure(OrderNotFound());
        }

        // Rejected stock stays Quarantined (it was quarantined pending inspection).
        var reject = order.Reject();
        if (reject.IsFailure)
        {
            return reject;
        }

        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ---- Quarantine release & rework ----

    public async Task<Result> ReleaseQuarantineAsync(Guid warehouseId, Guid itemId, Guid locationId, string? lotNumber, decimal quantity, string? idempotencyKey, CancellationToken ct)
    {
        var release = await engine.PostMovementAsync(new PostMovementCommand(
            warehouseId, itemId, MovementType.ReleaseQuarantine, null, locationId,
            lotNumber, null, null, quantity, null, null,
            "QuarantineRelease", null, idempotencyKey), ct);
        return release.IsSuccess ? Result.Success() : Result.Failure(release.Error);
    }

    public async Task<Result> CompleteReworkAsync(Guid reworkId, CancellationToken ct)
    {
        var rework = await db.Set<ReworkOrder>().FirstOrDefaultAsync(r => r.Id == reworkId, ct);
        if (rework is null)
        {
            return Result.Failure(new Error("quality.rework_not_found", "Rework order not found."));
        }

        var complete = rework.Complete();
        if (complete.IsFailure)
        {
            return complete;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Reworked stock is released back to Available for re-inspection/use.
        var release = await engine.PostMovementAsync(new PostMovementCommand(
            rework.WarehouseId, rework.ItemId, MovementType.ReleaseQuarantine, null, rework.LocationId,
            rework.LotNumber, null, null, rework.Quantity, null, null,
            "Rework", rework.Id, $"rework:{rework.Id}:complete"), ct);
        if (release.IsFailure)
        {
            return Result.Failure(release.Error);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    // ---- Traceability (read-only over the ledger) ----

    public async Task<IReadOnlyList<TraceEntry>> BackwardTraceAsync(string? lotNumber, string? serialNumber, CancellationToken ct)
    {
        var entries = await TraceQuery(lotNumber, serialNumber).ToListAsync(ct);
        // Backward = where the stock came from: receipts (and returns), oldest first.
        return entries.Where(t => t.MovementType == MovementType.Receipt)
            .OrderBy(t => t.OccurredAtUtc).Select(Map).ToList();
    }

    public async Task<IReadOnlyList<TraceEntry>> ForwardTraceAsync(string? lotNumber, string? serialNumber, CancellationToken ct)
    {
        var entries = await TraceQuery(lotNumber, serialNumber).ToListAsync(ct);
        // Forward = where the stock went: issues (dispatches, scrap, return-to-supplier), oldest first.
        return entries.Where(t => t.MovementType == MovementType.Issue)
            .OrderBy(t => t.OccurredAtUtc).Select(Map).ToList();
    }

    public async Task<RecallReport> SimulateRecallAsync(string? lotNumber, string? serialNumber, CancellationToken ct)
    {
        var shipments = (await TraceQuery(lotNumber, serialNumber).ToListAsync(ct))
            .Where(t => t.MovementType == MovementType.Issue && t.DocumentType == "Dispatch")
            .Select(Map).ToList();

        var lotId = await ResolveLotAsync(lotNumber, ct);
        var serialId = await ResolveSerialAsync(serialNumber, ct);
        var remaining = await db.StockBalances
            .Where(b => (lotId != null && b.LotId == lotId) || (serialId != null && b.SerialId == serialId))
            .SumAsync(b => (decimal?)b.OnHand, ct) ?? 0m;

        return new RecallReport(lotNumber, serialNumber, shipments.Count, remaining, shipments);
    }

    public async Task<IReadOnlyList<ExpiryRow>> ExpiryAsync(int windowDays, CancellationToken ct)
    {
        var today = Today;
        var until = today.AddDays(windowDays);
        var raw = await (
            from b in db.StockBalances
            where b.OnHand > 0 && b.LotId != null
            join lot in db.Lots on b.LotId equals lot.Id
            where lot.ExpiryDate != null
            select new { lot.LotNumber, lot.ExpiryDate, b.ItemId, b.OnHand }).ToListAsync(ct);

        return raw
            .Where(r => r.ExpiryDate!.Value <= until)
            .GroupBy(r => new { r.LotNumber, r.ExpiryDate, r.ItemId })
            .Select(g => new ExpiryRow(g.Key.ItemId, g.Key.LotNumber, g.Key.ExpiryDate!.Value, g.Sum(x => x.OnHand),
                g.Key.ExpiryDate!.Value < today ? "Expired" : "NearExpiry"))
            .OrderBy(r => r.ExpiryDate)
            .ToList();
    }

    private IQueryable<InventoryTransaction> TraceQuery(string? lotNumber, string? serialNumber)
    {
        if (!string.IsNullOrWhiteSpace(lotNumber))
        {
            var lot = lotNumber.Trim();
            return from t in db.InventoryTransactions
                   join l in db.Lots on t.LotId equals l.Id
                   where l.LotNumber == lot
                   select t;
        }

        if (!string.IsNullOrWhiteSpace(serialNumber))
        {
            var serial = serialNumber.Trim();
            return from t in db.InventoryTransactions
                   join s in db.SerialUnits on t.SerialId equals s.Id
                   where s.SerialNumber == serial
                   select t;
        }

        return db.InventoryTransactions.Where(_ => false);
    }

    private Task<Guid?> ResolveLotAsync(string? lotNumber, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(lotNumber)
            ? Task.FromResult<Guid?>(null)
            : db.Lots.Where(l => l.LotNumber == lotNumber.Trim()).Select(l => (Guid?)l.Id).FirstOrDefaultAsync(ct);

    private Task<Guid?> ResolveSerialAsync(string? serialNumber, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(serialNumber)
            ? Task.FromResult<Guid?>(null)
            : db.SerialUnits.Where(s => s.SerialNumber == serialNumber.Trim()).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);

    private static TraceEntry Map(InventoryTransaction t) =>
        new(t.Id, t.MovementType.ToString(), t.FromLocationId, t.ToLocationId, t.Quantity,
            t.DocumentType, t.DocumentId, t.ReversesTransactionId, t.OccurredAtUtc);

    private static Error OrderNotFound() => new("quality.order_not_found", "Quality order not found.");
}

public sealed record TraceEntry(
    Guid TransactionId, string MovementType, Guid? FromLocationId, Guid? ToLocationId, decimal Quantity,
    string? DocumentType, Guid? DocumentId, Guid? ReversesTransactionId, DateTimeOffset OccurredAtUtc);

public sealed record RecallReport(string? LotNumber, string? SerialNumber, int ShipmentCount, decimal RemainingOnHand, IReadOnlyList<TraceEntry> Shipments);

public sealed record ExpiryRow(Guid ItemId, string LotNumber, DateOnly ExpiryDate, decimal OnHand, string Status);
