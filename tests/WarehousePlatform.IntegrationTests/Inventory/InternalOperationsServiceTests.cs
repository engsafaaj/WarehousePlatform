using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Modules.InternalOperations.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// Internal operations (PHASE-06), driven through the service so every stock change goes via the engine.
/// </summary>
public class InternalOperationsServiceTests
{
    // ---- Relocation ----

    [Fact]
    public async Task Relocation_moves_stock_between_locations()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, from) = await h.SeedAsync(h.OrgA, "REL");
        var to = await h.AddLocationAsync(h.OrgA, wh, "REL-B", LocationType.Storage);
        await h.ReceiveAsync(h.OrgA, wh, item, from, 10m);

        await using (var c = h.NewContext(h.OrgA))
        {
            var result = await h.InternalOps(c, h.OrgA).RelocateAsync(wh, item, 4m, null, null, from, to, "reloc-1", default);
            Assert.True(result.IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(6m, (await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == from)).Available);
        Assert.Equal(4m, (await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == to)).Available);
    }

    [Fact]
    public async Task Relocation_is_idempotent_on_a_repeated_key()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, from) = await h.SeedAsync(h.OrgA, "RELI");
        var to = await h.AddLocationAsync(h.OrgA, wh, "RELI-B", LocationType.Storage);
        await h.ReceiveAsync(h.OrgA, wh, item, from, 10m);

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.InternalOps(c, h.OrgA).RelocateAsync(wh, item, 3m, null, null, from, to, "same-key", default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.InternalOps(c, h.OrgA).RelocateAsync(wh, item, 3m, null, null, from, to, "same-key", default); // replay
        }

        await using var check = h.NewContext(h.OrgA);
        // Stock moved exactly once despite two calls with the same idempotency key.
        Assert.Equal(7m, (await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == from)).Available);
        Assert.Equal(3m, (await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == to)).Available);
    }

    [Fact]
    public async Task Relocation_reversal_restores_balances()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, from) = await h.SeedAsync(h.OrgA, "RELR");
        var to = await h.AddLocationAsync(h.OrgA, wh, "RELR-B", LocationType.Storage);
        await h.ReceiveAsync(h.OrgA, wh, item, from, 5m);

        Guid relocationId;
        await using (var c = h.NewContext(h.OrgA))
        {
            relocationId = (await h.InternalOps(c, h.OrgA).RelocateAsync(wh, item, 5m, null, null, from, to, "r", default)).Value.Id;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).ReverseRelocationAsync(relocationId, null, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(5m, (await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == from)).Available);
        Assert.Equal(0m, (await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == to)).Available);
    }

    // ---- Warehouse transfer (multi-step) ----

    [Fact]
    public async Task Transfer_ship_decrements_source_and_receive_credits_destination_with_partial_and_loss()
    {
        using var h = new InventoryEngineHarness();
        var (item, sourceWh, sourceLoc) = await h.SeedAsync(h.OrgA, "TRF");
        var destWh = await h.AddWarehouseAsync(h.OrgA, "TRF-DEST");
        var destLoc = await h.AddLocationAsync(h.OrgA, destWh, "TRF-DL", LocationType.Storage);
        await h.ReceiveAsync(h.OrgA, sourceWh, item, sourceLoc, 10m);

        Guid transferId, lineId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var transfer = WarehouseTransfer.Create(h.OrgA, sourceWh, sourceLoc, destWh, destLoc, "requester");
            var line = transfer.AddLine(item, 10m, null, null);
            Assert.True(transfer.Approve("approver").IsSuccess);
            c.WarehouseTransfers.Add(transfer);
            await c.SaveChangesAsync();
            transferId = transfer.Id;
            lineId = line.Id;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).PostTransferAsync(transferId, default)).IsSuccess);
        }

        // Source is decremented by the full shipped quantity; stock is in transit (in neither on-hand yet).
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.Equal(0m, (await c.StockBalances.SingleAsync(b => b.LocationId == sourceLoc)).Available);
            Assert.False(await c.StockBalances.AnyAsync(b => b.LocationId == destLoc));
        }

        // Partial receive of 7; 3 remain in transit.
        await using (var c = h.NewContext(h.OrgA))
        {
            var result = await h.InternalOps(c, h.OrgA).ReceiveTransferAsync(
                transferId, new Dictionary<Guid, decimal> { [lineId] = 7m }, close: false, null, default);
            Assert.True(result.IsSuccess);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.Equal(7m, (await c.StockBalances.SingleAsync(b => b.LocationId == destLoc)).Available);
            var line = await c.Set<WarehouseTransferLine>().SingleAsync(l => l.Id == lineId);
            Assert.Equal(3m, line.InTransitQty);
        }

        // Close with the 3-unit remainder written off as a transit loss.
        await using (var c = h.NewContext(h.OrgA))
        {
            var result = await h.InternalOps(c, h.OrgA).ReceiveTransferAsync(
                transferId, new Dictionary<Guid, decimal>(), close: true, null, default);
            Assert.True(result.IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(TransferStatus.Received, (await check.WarehouseTransfers.FindAsync(transferId))!.Status);
        Assert.Equal(7m, (await check.StockBalances.SingleAsync(b => b.LocationId == destLoc)).Available);
    }

    // ---- Adjustment (approval + SoD + negative-stock) ----

    [Fact]
    public void Adjustment_approval_by_the_requester_is_a_segregation_of_duties_violation()
    {
        var adjustment = StockAdjustment.Create(Guid.NewGuid(), Guid.NewGuid(), null, "requester");
        adjustment.AddLine(Guid.NewGuid(), Guid.NewGuid(), null, null, 5m);

        Assert.Equal("internal.sod_violation", adjustment.Approve("requester").Error.Code);
        Assert.True(adjustment.Approve("approver").IsSuccess);
    }

    [Fact]
    public async Task Adjustment_requires_approval_above_threshold_then_posts_the_variance()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "ADJ");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m);
        await h.SetWarehousePolicyAsync(h.OrgA, wh, allowNegative: false, approvalThreshold: 2m);

        Guid adjustmentId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var adjustment = StockAdjustment.Create(h.OrgA, wh, null, "requester");
            adjustment.AddLine(item, loc, null, null, 5m); // increase by 5 (> threshold ⇒ needs approval)
            c.StockAdjustments.Add(adjustment);
            await c.SaveChangesAsync();
            adjustmentId = adjustment.Id;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.Equal("internal.approval_required", (await h.InternalOps(c, h.OrgA).PostAdjustmentAsync(adjustmentId, default)).Error.Code);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            var adjustment = await c.StockAdjustments.FindAsync(adjustmentId);
            Assert.True(adjustment!.Approve("approver").IsSuccess);
            await c.SaveChangesAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).PostAdjustmentAsync(adjustmentId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(15m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
    }

    [Fact]
    public async Task Negative_stock_is_forbidden_by_default_and_still_blocked_by_the_db_floor_under_policy()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "NEG");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 3m);
        await h.SetWarehousePolicyAsync(h.OrgA, wh, allowNegative: false, approvalThreshold: 1000m);

        async Task<string?> PostDecreaseOf(decimal delta)
        {
            Guid id;
            await using (var c = h.NewContext(h.OrgA))
            {
                var adjustment = StockAdjustment.Create(h.OrgA, wh, null, "requester");
                adjustment.AddLine(item, loc, null, null, delta);
                c.StockAdjustments.Add(adjustment);
                await c.SaveChangesAsync();
                id = adjustment.Id;
            }

            await using var ctx = h.NewContext(h.OrgA);
            var result = await h.InternalOps(ctx, h.OrgA).PostAdjustmentAsync(id, default);
            return result.IsSuccess ? null : result.Error.Code;
        }

        // Default policy: the engine's balance logic rejects an over-decrease up front.
        Assert.Equal("inventory.insufficient_stock", await PostDecreaseOf(-5m));

        // Policy enabled: the balance logic now permits it, but the PHASE-04 DB non-negative floor still
        // blocks persistence (relaxing it is deferred — KI-005 / ADR-0010). The error is clean, not an exception.
        await h.SetWarehousePolicyAsync(h.OrgA, wh, allowNegative: true, approvalThreshold: 1000m);
        Assert.Equal("inventory.negative_stock_forbidden", await PostDecreaseOf(-5m));

        // Balance is unchanged in both cases.
        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(3m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
    }

    // ---- Scrap ----

    [Fact]
    public async Task Scrap_posts_an_issue_and_reversal_restores_the_balance()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "SCR");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 8m);
        await h.SetWarehousePolicyAsync(h.OrgA, wh, allowNegative: false, approvalThreshold: 1000m);

        Guid scrapId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var scrap = ScrapOrder.Create(h.OrgA, wh, item, loc, 3m, null, null, Guid.NewGuid(), "requester");
            c.ScrapOrders.Add(scrap);
            await c.SaveChangesAsync();
            scrapId = scrap.Id;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).PostScrapAsync(scrapId, default)).IsSuccess);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.Equal(5m, (await c.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).ReverseScrapAsync(scrapId, null, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(8m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        Assert.Equal(ApprovalStatus.Reversed, (await check.ScrapOrders.FindAsync(scrapId))!.Status);
    }

    // ---- Counts ----

    [Fact]
    public async Task Cycle_count_variance_posts_an_adjustment_movement()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "CNT");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m);

        Guid countId, lineId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var count = await h.InternalOps(c, h.OrgA).CreateCountAsync(wh, CountKind.Cycle, blind: false, loc, default);
            countId = count.Id;
            lineId = count.Lines.Single().Id;
            Assert.Equal(10m, count.Lines.Single().SystemQty);
        }

        // Counter finds 8 (a shrinkage of 2).
        await using (var c = h.NewContext(h.OrgA))
        {
            var count = await c.StockCounts.Include(x => x.Lines).SingleAsync(x => x.Id == countId);
            Assert.True(count.RecordCount(lineId, 8m).IsSuccess);
            await c.SaveChangesAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).PostCountAsync(countId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(8m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        Assert.Equal(CountStatus.Posted, (await check.StockCounts.FindAsync(countId))!.Status);
        // A shrinkage posts an Issue under the Count document (the engine's Adjust path is increase-only).
        Assert.True(await check.InventoryTransactions.AnyAsync(t => t.DocumentType == "Count" && t.MovementType == MovementType.Issue));
    }

    // ---- Status changes ----

    [Fact]
    public async Task Block_moves_stock_out_of_available_and_unblock_restores_it()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "BLK");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m);

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).ChangeStatusAsync(
                wh, item, loc, null, null, StockStatus.Available, StockStatus.Blocked, 4m, "blk", default)).IsSuccess);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            var b = await c.StockBalances.SingleAsync(x => x.ItemId == item);
            Assert.Equal(6m, b.Available);
            Assert.Equal(4m, b.Blocked);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).ChangeStatusAsync(
                wh, item, loc, null, null, StockStatus.Blocked, StockStatus.Available, 4m, "unblk", default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        var balance = await check.StockBalances.SingleAsync(x => x.ItemId == item);
        Assert.Equal(10m, balance.Available);
        Assert.Equal(0m, balance.Blocked);
    }

    // ---- Replenishment ----

    [Fact]
    public async Task Replenishment_task_generated_below_min_and_completion_moves_bulk_to_pick()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, _) = await h.SeedAsync(h.OrgA, "RPL"); // SeedAsync location is Storage; make a Pick + Bulk instead
        var pickLoc = await h.AddLocationAsync(h.OrgA, wh, "RPL-PICK", LocationType.Pick);
        var bulkLoc = await h.AddLocationAsync(h.OrgA, wh, "RPL-BULK", LocationType.Bulk);
        await h.ReceiveAsync(h.OrgA, wh, item, pickLoc, 2m);   // pick face low
        await h.ReceiveAsync(h.OrgA, wh, item, bulkLoc, 50m);  // bulk reserve

        Guid taskId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var tasks = await h.InternalOps(c, h.OrgA).GenerateReplenishmentAsync(wh, minQty: 10m, default);
            taskId = Assert.Single(tasks).Id;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.InternalOps(c, h.OrgA).CompleteReplenishmentAsync(taskId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(10m, (await check.StockBalances.SingleAsync(b => b.LocationId == pickLoc)).Available); // 2 + 8 topped up to min
        Assert.Equal(42m, (await check.StockBalances.SingleAsync(b => b.LocationId == bulkLoc)).Available);
    }

    // ---- Tenant isolation ----

    [Fact]
    public async Task Cannot_post_another_orgs_adjustment()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "ISO");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m);

        Guid adjustmentId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var adjustment = StockAdjustment.Create(h.OrgA, wh, null, "requester");
            adjustment.AddLine(item, loc, null, null, 1m);
            c.StockAdjustments.Add(adjustment);
            await c.SaveChangesAsync();
            adjustmentId = adjustment.Id;
        }

        await using var other = h.NewContext(h.OrgB);
        var result = await h.InternalOps(other, h.OrgB).PostAdjustmentAsync(adjustmentId, default);
        Assert.Equal("internal.adjustment_not_found", result.Error.Code);
    }
}
