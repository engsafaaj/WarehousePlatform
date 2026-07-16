using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Outbound.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// Outbound flow (PHASE-07): allocation (FIFO/FEFO), picking/short-pick/backorders, substitution, dispatch
/// (issue via the engine) and reversal — all through the movement engine.
/// </summary>
public class OutboundServiceTests
{
    private static async Task<(Guid OrderId, Guid LineId)> CreateOrderAsync(
        InventoryEngineHarness h, Guid org, Guid warehouse, Guid item, decimal qty, RemovalStrategy strategy,
        IssueOrderType type = IssueOrderType.InternalConsumption, Guid? transferId = null)
    {
        await using var c = h.NewContext(org);
        var order = IssueOrder.Create(org, warehouse, type, "REF", transferId);
        var line = order.AddLine(item, qty, strategy);
        c.IssueOrders.Add(order);
        await c.SaveChangesAsync();
        return (order.Id, line.Id);
    }

    [Fact]
    public async Task Allocation_uses_fefo_earliest_expiry_first()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "FEFO", lotTracked: true);
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m, "FAR", new DateOnly(2028, 1, 1));
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m, "NEAR", new DateOnly(2026, 8, 1));
        var (orderId, _) = await CreateOrderAsync(h, h.OrgA, wh, item, 3m, RemovalStrategy.Fefo);

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        var alloc = await check.Allocations.SingleAsync(a => a.IssueOrderId == orderId);
        Assert.Equal("NEAR", alloc.LotNumber); // earliest expiry chosen first
        Assert.Equal(3m, alloc.Quantity);
    }

    [Fact]
    public async Task Allocation_uses_fifo_earliest_receipt_first()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc1) = await h.SeedAsync(h.OrgA, "FIFO");
        var loc2 = await h.AddLocationAsync(h.OrgA, wh, "FIFO-2", LocationType.Storage);
        await h.ReceiveAsync(h.OrgA, wh, item, loc1, 5m); // received first
        await h.ReceiveAsync(h.OrgA, wh, item, loc2, 5m); // received later
        var (orderId, _) = await CreateOrderAsync(h, h.OrgA, wh, item, 3m, RemovalStrategy.Fifo);

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        var alloc = await check.Allocations.SingleAsync(a => a.IssueOrderId == orderId);
        Assert.Equal(loc1, alloc.LocationId); // earliest receipt chosen first
    }

    [Fact]
    public async Task Allocation_excludes_expired_stock_and_backorders_the_shortfall()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "EXP", lotTracked: true);
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m, "OLD", new DateOnly(2020, 1, 1)); // expired
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m, "GOOD", new DateOnly(2028, 1, 1));
        var (orderId, lineId) = await CreateOrderAsync(h, h.OrgA, wh, item, 8m, RemovalStrategy.Fefo);

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.False(await check.Allocations.AnyAsync(a => a.IssueOrderId == orderId && a.LotNumber == "OLD"));
        Assert.Equal(5m, (await check.Set<IssueOrderLine>().SingleAsync(l => l.Id == lineId)).AllocatedQty);
        Assert.Equal(3m, (await check.Backorders.SingleAsync(b => b.IssueOrderId == orderId)).Quantity);
    }

    [Fact]
    public async Task Short_pick_generates_a_backorder()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "SHORT");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m);
        var (orderId, lineId) = await CreateOrderAsync(h, h.OrgA, wh, item, 10m, RemovalStrategy.Fifo);

        Guid allocationId;
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default);
            allocationId = await c.Allocations.Where(a => a.IssueOrderId == orderId).Select(a => a.Id).SingleAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Outbound(c, h.OrgA).PickAsync(allocationId, 7m, null, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        var alloc = await check.Allocations.SingleAsync(a => a.Id == allocationId);
        Assert.Equal(AllocationStatus.ShortPicked, alloc.Status);
        Assert.Equal(7m, alloc.PickedQty);
        Assert.Equal(7m, (await check.Set<IssueOrderLine>().SingleAsync(l => l.Id == lineId)).PickedQty);
        Assert.Equal(3m, (await check.Backorders.SingleAsync(b => b.IssueOrderId == orderId)).Quantity);
    }

    [Fact]
    public async Task Dispatch_issues_stock_idempotently_and_reversal_recredits()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "DISP");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m);
        var (orderId, _) = await CreateOrderAsync(h, h.OrgA, wh, item, 5m, RemovalStrategy.Fifo);

        Guid allocationId, dispatchId;
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default);
            allocationId = await c.Allocations.Where(a => a.IssueOrderId == orderId).Select(a => a.Id).SingleAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).PickAsync(allocationId, 5m, null, default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            dispatchId = (await h.Outbound(c, h.OrgA).DispatchAsync(orderId, "DHL", "TRK1", default)).Value.Id;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.Equal(5m, (await c.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        }

        // Dispatch again → idempotent (order already dispatched, no second issue).
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.Equal(dispatchId, (await h.Outbound(c, h.OrgA).DispatchAsync(orderId, "DHL", "TRK1", default)).Value.Id);
            Assert.Equal(5m, (await c.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        }

        // Reverse → stock re-credited.
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Outbound(c, h.OrgA).ReverseDispatchAsync(dispatchId, null, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(10m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        Assert.Equal(DispatchStatus.Reversed, (await check.Dispatches.FindAsync(dispatchId))!.Status);
    }

    [Fact]
    public async Task Serial_completeness_blocks_dispatch_until_all_serials_picked()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "SER", serialTracked: true);
        await h.ReceiveSerialAsync(h.OrgA, wh, item, loc, "S1");
        await h.ReceiveSerialAsync(h.OrgA, wh, item, loc, "S2");
        var (orderId, _) = await CreateOrderAsync(h, h.OrgA, wh, item, 2m, RemovalStrategy.Fifo);

        List<Guid> allocationIds;
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default);
            allocationIds = await c.Allocations.Where(a => a.IssueOrderId == orderId).Select(a => a.Id).ToListAsync();
        }

        Assert.Equal(2, allocationIds.Count);

        // Pick only the first serial, then attempt dispatch → blocked (second serial not captured).
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).PickAsync(allocationIds[0], 1m, "S1", default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            var blocked = await h.Outbound(c, h.OrgA).DispatchAsync(orderId, null, null, default);
            Assert.Equal("outbound.serial_incomplete", blocked.Error.Code);
        }

        // Pick the second serial, then dispatch → succeeds and both serials are issued.
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).PickAsync(allocationIds[1], 1m, "S2", default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Outbound(c, h.OrgA).DispatchAsync(orderId, null, null, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(StockStatus.Issued, (await check.SerialUnits.SingleAsync(s => s.SerialNumber == "S1")).Status);
        Assert.Equal(StockStatus.Issued, (await check.SerialUnits.SingleAsync(s => s.SerialNumber == "S2")).Status);
    }

    [Fact]
    public void Substitution_is_blocked_after_allocation()
    {
        var itemA = Guid.NewGuid();
        var itemB = Guid.NewGuid();
        var order = IssueOrder.Create(Guid.NewGuid(), Guid.NewGuid(), IssueOrderType.InternalConsumption, null, null);
        var line = order.AddLine(itemA, 5m, RemovalStrategy.Fefo);

        Assert.True(line.Substitute(itemB, "out of stock", "user-a").IsSuccess);
        Assert.Equal(itemB, line.ItemId);
        Assert.Equal(itemA, line.SubstitutedFromItemId);

        line.RecordAllocated(1m);
        Assert.Equal("outbound.substitute_after_allocation", line.Substitute(itemA, "revert", "user-a").Error.Code);
    }

    [Fact]
    public async Task Backorder_release_allocates_when_stock_becomes_available()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "BO");
        var (orderId, lineId) = await CreateOrderAsync(h, h.OrgA, wh, item, 5m, RemovalStrategy.Fifo);

        Guid backorderId;
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default); // no stock → full backorder
            backorderId = await c.Backorders.Where(b => b.IssueOrderId == orderId).Select(b => b.Id).SingleAsync();
        }

        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m); // stock arrives

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Outbound(c, h.OrgA).ReleaseBackorderAsync(backorderId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(BackorderStatus.Released, (await check.Backorders.FindAsync(backorderId))!.Status);
        Assert.Equal(5m, (await check.Set<IssueOrderLine>().SingleAsync(l => l.Id == lineId)).AllocatedQty);
        Assert.True(await check.Allocations.AnyAsync(a => a.IssueOrderId == orderId));
    }

    [Fact]
    public async Task Transfer_shipment_dispatch_does_not_issue_stock()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "XFER");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m);
        var (orderId, _) = await CreateOrderAsync(h, h.OrgA, wh, item, 5m, RemovalStrategy.Fifo, IssueOrderType.TransferShipment, Guid.NewGuid());

        Guid allocationId;
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default);
            allocationId = await c.Allocations.Where(a => a.IssueOrderId == orderId).Select(a => a.Id).SingleAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).PickAsync(allocationId, 5m, null, default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Outbound(c, h.OrgA).DispatchAsync(orderId, null, null, default)).IsSuccess);
        }

        // The PHASE-06 transfer owns the stock issue — the outbound dispatch must not post a Dispatch issue.
        await using var check = h.NewContext(h.OrgA);
        Assert.False(await check.InventoryTransactions.AnyAsync(t => t.DocumentType == "Dispatch"));
    }

    [Fact]
    public async Task Cannot_allocate_another_orgs_order()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "ISO");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m);
        var (orderId, _) = await CreateOrderAsync(h, h.OrgA, wh, item, 5m, RemovalStrategy.Fifo);

        await using var other = h.NewContext(h.OrgB);
        var result = await h.Outbound(other, h.OrgB).AllocateAsync(orderId, default);
        Assert.Equal("outbound.order_not_found", result.Error.Code);
    }
}
