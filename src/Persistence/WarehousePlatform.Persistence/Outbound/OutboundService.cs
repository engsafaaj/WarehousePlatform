using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Modules.Catalog.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Outbound.Domain;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.Persistence.Outbound;

/// <summary>
/// Orchestrates the outbound flow — allocation (FIFO/FEFO removal strategy, excluding expired/quarantined/
/// blocked stock), picking (full/partial/short + backorders), substitution, packing, dispatch (release the
/// reservation then issue through the engine) and reversal. Every stock change goes through the
/// <see cref="MovementEngine"/>; dispatch is atomic and idempotent. See ADR-0011.
/// </summary>
public sealed class OutboundService(WarehouseDbContext db, MovementEngine engine, ICurrentUser currentUser, IClock clock)
{
    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    // ---- Allocation ----

    public async Task<Result> AllocateAsync(Guid orderId, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure(NoOrg());
        }

        var order = await db.Set<IssueOrder>().Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return Result.Failure(OrderNotFound());
        }

        var canAllocate = order.EnsureCanAllocate();
        if (canAllocate.IsFailure)
        {
            return canAllocate;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var line in order.Lines)
        {
            var item = await db.Items.FirstOrDefaultAsync(i => i.Id == line.ItemId, ct);
            if (item is null)
            {
                return Result.Failure(new Error("outbound.item_not_found", "Order line item not found."));
            }

            var allocated = item.SerialTracked
                ? await AllocateSerialAsync(org, order, line, ct)
                : await AllocateBulkAsync(org, order, line, ct);
            if (allocated.IsFailure)
            {
                return allocated;
            }

            var shortfall = line.Quantity - line.AllocatedQty;
            if (shortfall > 0)
            {
                db.Set<Backorder>().Add(Backorder.Create(org, order.WarehouseId, order.Id, line.Id, line.ItemId, shortfall));
            }
        }

        order.MarkStatus(IssueOrderStatus.Allocated);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private async Task<Result> AllocateBulkAsync(Guid org, IssueOrder order, IssueOrderLine line, CancellationToken ct)
    {
        var chunks = await SelectRemovalAsync(order.WarehouseId, line.ItemId, line.Quantity, line.RemovalStrategy, ct);
        var i = 0;
        foreach (var chunk in chunks)
        {
            var reserve = await engine.ReserveAsync(new ReserveCommand(
                order.WarehouseId, line.ItemId, chunk.LocationId, chunk.LotNumber, null, chunk.Quantity,
                $"issue-order:{order.Id}", $"alloc:{order.Id}:{line.Id}:{i++}"), ct);
            if (reserve.IsFailure)
            {
                return Result.Failure(reserve.Error);
            }

            db.Set<Allocation>().Add(Allocation.CreateReserved(org, order.WarehouseId, order.Id, line.Id,
                line.ItemId, chunk.LocationId, chunk.LotId, chunk.LotNumber, chunk.Quantity, reserve.Value.ReservationId));
            line.RecordAllocated(chunk.Quantity);
        }

        return Result.Success();
    }

    private async Task<Result> AllocateSerialAsync(Guid org, IssueOrder order, IssueOrderLine line, CancellationToken ct)
    {
        // How many units of this serial-tracked item are Available in this warehouse? Cap the allocation to that.
        var warehouseLocations = await db.Locations.Where(l => l.WarehouseId == order.WarehouseId).Select(l => l.Id).ToListAsync(ct);
        var available = await db.SerialUnits.CountAsync(s =>
            s.ItemId == line.ItemId && s.Status == StockStatus.Available
            && s.CurrentLocationId != null && warehouseLocations.Contains(s.CurrentLocationId.Value), ct);

        var toAllocate = (int)Math.Min(line.Quantity, available);
        for (var i = 0; i < toAllocate; i++)
        {
            db.Set<Allocation>().Add(Allocation.CreateSerialPlaceholder(org, order.WarehouseId, order.Id, line.Id, line.ItemId));
            line.RecordAllocated(1m);
        }

        return Result.Success();
    }

    /// <summary>
    /// Selects Available (non-serial) stock to satisfy a quantity, honouring the removal strategy and never
    /// selecting expired stock. Quarantined/blocked stock is already excluded (it is not in the Available bucket).
    /// Computed over candidate balances in memory — fine for current scale; index by item+expiry/receipt later.
    /// </summary>
    private async Task<IReadOnlyList<(Guid LocationId, Guid? LotId, string? LotNumber, decimal Quantity)>> SelectRemovalAsync(
        Guid warehouseId, Guid itemId, decimal requiredQuantity, RemovalStrategy strategy, CancellationToken ct)
    {
        var today = Today;
        var candidates = await (
            from b in db.StockBalances
            where b.WarehouseId == warehouseId && b.ItemId == itemId && b.Available > 0 && b.SerialId == null
            join lot in db.Lots on b.LotId equals lot.Id into lj
            from lot in lj.DefaultIfEmpty()
            select new
            {
                b.LocationId,
                b.LotId,
                LotNumber = lot != null ? lot.LotNumber : null,
                Expiry = lot != null ? lot.ExpiryDate : (DateOnly?)null,
                b.Available,
            }).ToListAsync(ct);

        var live = candidates.Where(c => c.Expiry is null || c.Expiry >= today).ToList();

        if (strategy == RemovalStrategy.Fefo)
        {
            live = [.. live.OrderBy(c => c.Expiry is null).ThenBy(c => c.Expiry)]; // earliest expiry first, nulls last
        }
        else
        {
            var receipts = await db.InventoryTransactions
                .Where(t => t.WarehouseId == warehouseId && t.ItemId == itemId && t.MovementType == MovementType.Receipt)
                .Select(t => new { t.ToLocationId, t.LotId, t.OccurredAtUtc })
                .ToListAsync(ct);
            var earliest = receipts
                .GroupBy(r => (r.ToLocationId, r.LotId))
                .ToDictionary(g => g.Key, g => g.Min(x => x.OccurredAtUtc));
            live = [.. live.OrderBy(c => earliest.TryGetValue(((Guid?)c.LocationId, c.LotId), out var t) ? t : DateTimeOffset.MaxValue)];
        }

        var result = new List<(Guid, Guid?, string?, decimal)>();
        var remaining = requiredQuantity;
        foreach (var c in live)
        {
            if (remaining <= 0)
            {
                break;
            }

            var take = Math.Min(remaining, c.Available);
            result.Add((c.LocationId, c.LotId, c.LotNumber, take));
            remaining -= take;
        }

        return result;
    }

    // ---- Picking ----

    public async Task<Result> PickAsync(Guid allocationId, decimal pickedQty, string? serialNumber, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure(NoOrg());
        }

        var allocation = await db.Set<Allocation>().FirstOrDefaultAsync(a => a.Id == allocationId, ct);
        if (allocation is null)
        {
            return Result.Failure(new Error("outbound.allocation_not_found", "Allocation not found."));
        }

        Guid? location = allocation.LocationId;
        if (allocation.SerialTracked)
        {
            var serial = await db.SerialUnits.FirstOrDefaultAsync(s => s.ItemId == allocation.ItemId && s.SerialNumber == serialNumber, ct);
            if (serial is null || serial.Status != StockStatus.Available || serial.CurrentLocationId is null)
            {
                return Result.Failure(new Error("outbound.serial_unavailable", "The serial is not available for picking."));
            }

            location = serial.CurrentLocationId;
        }

        var pick = allocation.Pick(pickedQty, serialNumber, location);
        if (pick.IsFailure)
        {
            return pick;
        }

        var line = await db.Set<IssueOrderLine>().FirstOrDefaultAsync(l => l.Id == allocation.IssueOrderLineId, ct);
        line?.RecordPicked(pickedQty);

        var shortfall = allocation.Quantity - pickedQty;
        if (shortfall > 0)
        {
            db.Set<Backorder>().Add(Backorder.Create(org, allocation.WarehouseId, allocation.IssueOrderId, allocation.IssueOrderLineId, allocation.ItemId, shortfall));
        }

        // Move the order to Picked once no allocation remains un-picked.
        var order = await db.Set<IssueOrder>().FirstOrDefaultAsync(o => o.Id == allocation.IssueOrderId, ct);
        var anyUnpicked = await db.Set<Allocation>().AnyAsync(a => a.IssueOrderId == allocation.IssueOrderId && a.Id != allocationId && a.Status == AllocationStatus.Allocated, ct);
        if (order is not null && !anyUnpicked && order.Status == IssueOrderStatus.Allocated)
        {
            order.MarkStatus(IssueOrderStatus.Picked);
        }

        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ---- Substitution (policy + permission; permission enforced at the endpoint) ----

    public async Task<Result> SubstituteAsync(Guid orderLineId, Guid substituteItemId, string reason, CancellationToken ct)
    {
        var line = await db.Set<IssueOrderLine>().FirstOrDefaultAsync(l => l.Id == orderLineId, ct);
        if (line is null)
        {
            return Result.Failure(new Error("outbound.order_line_not_found", "Order line not found."));
        }

        var substitute = await db.Items.FirstOrDefaultAsync(i => i.Id == substituteItemId, ct);
        if (substitute is null || substitute.Status != ItemStatus.Active)
        {
            return Result.Failure(new Error("outbound.substitute_not_allowed", "The substitute item does not exist or is not active."));
        }

        var result = line.Substitute(substituteItemId, reason, currentUser.Subject ?? "system");
        if (result.IsFailure)
        {
            return result;
        }

        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ---- Packing / staging ----

    public async Task<Result<Package>> PackAsync(Guid orderId, string code, IReadOnlyList<(Guid ItemId, decimal Quantity, string? SerialNumber)> contents, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure<Package>(NoOrg());
        }

        var package = Package.Create(org, orderId, code);
        foreach (var content in contents)
        {
            package.AddContent(content.ItemId, content.Quantity, content.SerialNumber);
        }

        var packed = package.Pack();
        if (packed.IsFailure)
        {
            return Result.Failure<Package>(packed.Error);
        }

        db.Set<Package>().Add(package);
        var order = await db.Set<IssueOrder>().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is not null && order.Status == IssueOrderStatus.Picked)
        {
            order.MarkStatus(IssueOrderStatus.Packed);
        }

        await db.SaveChangesAsync(ct);
        return Result.Success(package);
    }

    public async Task<Result> StageAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.Set<IssueOrder>().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return Result.Failure(OrderNotFound());
        }

        order.MarkStatus(IssueOrderStatus.Staged);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ---- Dispatch ----

    public async Task<Result<Dispatch>> DispatchAsync(Guid orderId, string? carrier, string? trackingReference, CancellationToken ct)
    {
        var order = await db.Set<IssueOrder>().Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null)
        {
            return Result.Failure<Dispatch>(OrderNotFound());
        }

        if (order.Status == IssueOrderStatus.Dispatched)
        {
            var existing = await db.Set<Dispatch>().FirstOrDefaultAsync(d => d.IssueOrderId == orderId, ct);
            return existing is null ? Result.Failure<Dispatch>(OrderNotFound()) : Result.Success(existing); // idempotent
        }

        if (order.Status is IssueOrderStatus.Cancelled or IssueOrderStatus.Reversed)
        {
            return Result.Failure<Dispatch>(new Error("outbound.order_not_dispatchable", "This order cannot be dispatched."));
        }

        var allocations = await db.Set<Allocation>().Where(a => a.IssueOrderId == orderId).ToListAsync(ct);

        var guard = await GuardDispatchAsync(allocations, ct);
        if (guard.IsFailure)
        {
            return Result.Failure<Dispatch>(guard.Error);
        }

        var dispatch = Dispatch.Create(order.OrganizationId, order.WarehouseId, order.Id, carrier, trackingReference);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var allocation in allocations)
        {
            // A transfer-shipment order's stock was already issued by the PHASE-06 transfer — never double-issue.
            if (!order.IsTransferShipment)
            {
                var posted = await IssueAllocationAsync(dispatch.Id, allocation, ct);
                if (posted.IsFailure)
                {
                    return Result.Failure<Dispatch>(posted.Error);
                }
            }

            if (allocation.PickedQty > 0)
            {
                dispatch.AddLine(allocation.ItemId, allocation.PickedQty, allocation.SerialNumber);
                order.Lines.FirstOrDefault(l => l.Id == allocation.IssueOrderLineId)?.RecordShipped(allocation.PickedQty);
            }
        }

        db.Set<Dispatch>().Add(dispatch);
        order.MarkStatus(IssueOrderStatus.Dispatched);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success(dispatch);
    }

    private async Task<Result> IssueAllocationAsync(Guid dispatchId, Allocation allocation, CancellationToken ct)
    {
        if (allocation.SerialTracked)
        {
            if (allocation.PickedQty <= 0 || allocation.LocationId is null)
            {
                return Result.Success(); // nothing picked on this serial slot
            }

            var issue = await engine.PostMovementAsync(new PostMovementCommand(
                allocation.WarehouseId, allocation.ItemId, MovementType.Issue, allocation.LocationId, null,
                null, null, allocation.SerialNumber, 1m, null, null,
                "Dispatch", dispatchId, $"dispatch:{dispatchId}:alloc:{allocation.Id}"), ct);
            return issue.IsSuccess ? Result.Success() : Result.Failure(issue.Error);
        }

        // Release the whole reservation (returns it to Available), then issue only what was picked; the
        // remainder returns to Available and is covered by the backorder created at pick.
        if (allocation.ReservationId is { } reservationId)
        {
            var release = await engine.ReleaseReservationAsync(reservationId, ct);
            if (release.IsFailure)
            {
                return Result.Failure(release.Error);
            }
        }

        if (allocation.PickedQty <= 0 || allocation.LocationId is null)
        {
            return Result.Success();
        }

        var result = await engine.PostMovementAsync(new PostMovementCommand(
            allocation.WarehouseId, allocation.ItemId, MovementType.Issue, allocation.LocationId, null,
            allocation.LotNumber, null, null, allocation.PickedQty, null, null,
            "Dispatch", dispatchId, $"dispatch:{dispatchId}:alloc:{allocation.Id}"), ct);
        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    /// <summary>Blocks shipping of expired stock and enforces serial completeness before dispatch.</summary>
    private async Task<Result> GuardDispatchAsync(IReadOnlyList<Allocation> allocations, CancellationToken ct)
    {
        // Serial completeness: every serial-tracked allocation must be picked with a valid serial before ship.
        if (allocations.Any(a => a.SerialTracked && (a.Status != AllocationStatus.Picked || string.IsNullOrWhiteSpace(a.SerialNumber))))
        {
            return Result.Failure(new Error("outbound.serial_incomplete", "A serial-tracked line cannot ship until a serial is captured for every allocated unit."));
        }

        // Expiry block: an allocated lot that has since expired must not ship.
        foreach (var allocation in allocations.Where(a => a.PickedQty > 0 && a.LotId is not null))
        {
            var expiry = await db.Lots.Where(l => l.Id == allocation.LotId).Select(l => l.ExpiryDate).FirstOrDefaultAsync(ct);
            if (expiry is { } e && e < Today)
            {
                return Result.Failure(new Error("outbound.expired_stock", "Expired stock cannot be shipped."));
            }
        }

        return Result.Success();
    }

    public async Task<Result> CaptureProofOfDeliveryAsync(Guid dispatchId, string receivedBy, DateTimeOffset signedAtUtc, string? notes, CancellationToken ct)
    {
        var dispatch = await db.Set<Dispatch>().FirstOrDefaultAsync(d => d.Id == dispatchId, ct);
        if (dispatch is null)
        {
            return Result.Failure(new Error("outbound.dispatch_not_found", "Dispatch not found."));
        }

        var captured = dispatch.CaptureProofOfDelivery(receivedBy, signedAtUtc, notes);
        if (captured.IsFailure)
        {
            return captured;
        }

        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ReverseDispatchAsync(Guid dispatchId, Guid? reasonCodeId, CancellationToken ct)
    {
        var dispatch = await db.Set<Dispatch>().FirstOrDefaultAsync(d => d.Id == dispatchId, ct);
        if (dispatch is null)
        {
            return Result.Failure(new Error("outbound.dispatch_not_found", "Dispatch not found."));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var issues = await db.InventoryTransactions
            .Where(t => t.DocumentType == "Dispatch" && t.DocumentId == dispatchId && t.MovementType == MovementType.Issue)
            .ToListAsync(ct);
        foreach (var original in issues)
        {
            var reverse = await engine.ReverseAsync(original.Id, reasonCodeId, $"reverse:dispatch:{original.Id}", ct);
            if (reverse.IsFailure)
            {
                return Result.Failure(reverse.Error);
            }
        }

        var reversed = dispatch.MarkReversed();
        if (reversed.IsFailure)
        {
            return reversed;
        }

        var order = await db.Set<IssueOrder>().FirstOrDefaultAsync(o => o.Id == dispatch.IssueOrderId, ct);
        order?.MarkStatus(IssueOrderStatus.Reversed);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    // ---- Backorders ----

    public async Task<Result> ReleaseBackorderAsync(Guid backorderId, CancellationToken ct)
    {
        if (currentUser.OrganizationId is not { } org)
        {
            return Result.Failure(NoOrg());
        }

        var backorder = await db.Set<Backorder>().FirstOrDefaultAsync(b => b.Id == backorderId, ct);
        if (backorder is null)
        {
            return Result.Failure(new Error("outbound.backorder_not_found", "Backorder not found."));
        }

        var line = await db.Set<IssueOrderLine>().FirstOrDefaultAsync(l => l.Id == backorder.IssueOrderLineId, ct);
        var strategy = line?.RemovalStrategy ?? RemovalStrategy.Fefo;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var chunks = await SelectRemovalAsync(backorder.WarehouseId, backorder.ItemId, backorder.Quantity, strategy, ct);
        if (chunks.Count == 0)
        {
            return Result.Failure(new Error("outbound.backorder_no_stock", "No stock is available to release this backorder."));
        }

        var i = 0;
        foreach (var chunk in chunks)
        {
            var reserve = await engine.ReserveAsync(new ReserveCommand(
                backorder.WarehouseId, backorder.ItemId, chunk.LocationId, chunk.LotNumber, null, chunk.Quantity,
                $"backorder:{backorder.Id}", $"backorder:{backorder.Id}:{i++}"), ct);
            if (reserve.IsFailure)
            {
                return Result.Failure(reserve.Error);
            }

            db.Set<Allocation>().Add(Allocation.CreateReserved(org, backorder.WarehouseId, backorder.IssueOrderId,
                backorder.IssueOrderLineId, backorder.ItemId, chunk.LocationId, chunk.LotId, chunk.LotNumber, chunk.Quantity, reserve.Value.ReservationId));
            line?.RecordAllocated(chunk.Quantity);
        }

        var released = backorder.Release();
        if (released.IsFailure)
        {
            return released;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Result.Success();
    }

    private static Error NoOrg() => new("no_organization_context", "No organization context.");
    private static Error OrderNotFound() => new("outbound.order_not_found", "Issue order not found.");
}
