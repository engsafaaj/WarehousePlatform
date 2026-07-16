using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Outbound.Domain;
using WarehousePlatform.Modules.Quality.Domain;
using WarehousePlatform.Modules.Returns.Domain;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// Returns, quality inspection/disposition and traceability (PHASE-08) — all posting through the engine,
/// with trace computed over the immutable ledger.
/// </summary>
public class ReturnsQualityServiceTests
{
    private static async Task<Guid> CreateReturnAsync(InventoryEngineHarness h, Guid org, Guid wh, Guid loc, Guid item, decimal qty, string? serial = null)
    {
        await using var c = h.NewContext(org);
        var order = ReturnOrder.Create(org, wh, ReturnType.Customer, loc, null, null, "damaged");
        order.AddLine(item, qty, null, null, serial);
        c.ReturnOrders.Add(order);
        await c.SaveChangesAsync();
        return order.Id;
    }

    // ---- Returns ----

    [Fact]
    public async Task Customer_return_enters_quarantined_then_restock_disposition_releases_to_available()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "RET");
        var returnId = await CreateReturnAsync(h, h.OrgA, wh, loc, item, 5m);
        var lineId = await FirstLineAsync(h, returnId);

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Returns(c, h.OrgA).ReceiveAsync(returnId, default)).IsSuccess);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            var b = await c.StockBalances.SingleAsync(x => x.ItemId == item);
            Assert.Equal(5m, b.OnHand);
            Assert.Equal(5m, b.Quarantined);
            Assert.Equal(0m, b.Available);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Returns(c, h.OrgA).DispositionLineAsync(returnId, lineId, DispositionType.Restock, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        var balance = await check.StockBalances.SingleAsync(x => x.ItemId == item);
        Assert.Equal(5m, balance.Available);
        Assert.Equal(0m, balance.Quarantined);
        Assert.Equal(ReturnStatus.Dispositioned, (await check.ReturnOrders.FindAsync(returnId))!.Status);
    }

    [Fact]
    public async Task Scrap_disposition_issues_returned_stock_out()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "RSC");
        var returnId = await CreateReturnAsync(h, h.OrgA, wh, loc, item, 4m);
        var lineId = await FirstLineAsync(h, returnId);

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Returns(c, h.OrgA).ReceiveAsync(returnId, default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Returns(c, h.OrgA).DispositionLineAsync(returnId, lineId, DispositionType.Scrap, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(0m, (await check.StockBalances.SingleAsync(x => x.ItemId == item)).OnHand);
    }

    [Fact]
    public async Task Reversal_of_a_return_preserves_the_trace_chain()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "RREV");
        var returnId = await CreateReturnAsync(h, h.OrgA, wh, loc, item, 6m);

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Returns(c, h.OrgA).ReceiveAsync(returnId, default);
        }

        Guid receiptTxnId;
        await using (var c = h.NewContext(h.OrgA))
        {
            receiptTxnId = await c.InventoryTransactions
                .Where(t => t.DocumentType == "Return" && t.MovementType == MovementType.Receipt)
                .Select(t => t.Id).SingleAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Returns(c, h.OrgA).ReverseAsync(returnId, null, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(0m, (await check.StockBalances.SingleAsync(x => x.ItemId == item)).OnHand);
        // The original receipt is immutable and still present, and a reversal entry references it (no orphan).
        Assert.True(await check.InventoryTransactions.AnyAsync(t => t.Id == receiptTxnId));
        Assert.True(await check.InventoryTransactions.AnyAsync(t => t.ReversesTransactionId == receiptTxnId));
        Assert.Equal(ReturnStatus.Reversed, (await check.ReturnOrders.FindAsync(returnId))!.Status);
    }

    [Fact]
    public async Task Serial_return_re_enters_and_a_never_shipped_serial_cannot_be_restocked()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "RSER", serialTracked: true);
        await h.ReceiveSerialAsync(h.OrgA, wh, item, loc, "SN1");

        // SN1 is on hand (never shipped) — returning it must fail.
        var neverShipped = await CreateReturnAsync(h, h.OrgA, wh, loc, item, 1m, serial: "SN1");
        await using (var c = h.NewContext(h.OrgA))
        {
            var result = await h.Returns(c, h.OrgA).ReceiveAsync(neverShipped, default);
            Assert.Equal("inventory.serial_already_on_hand", result.Error.Code);
        }

        // Ship SN1, then return it — it re-enters stock.
        await h.IssueSerialAsync(h.OrgA, wh, item, loc, "SN1");
        var shippedReturn = await CreateReturnAsync(h, h.OrgA, wh, loc, item, 1m, serial: "SN1");
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Returns(c, h.OrgA).ReceiveAsync(shippedReturn, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.NotEqual(StockStatus.Issued, (await check.SerialUnits.SingleAsync(s => s.SerialNumber == "SN1")).Status);
    }

    // ---- Quality ----

    [Fact]
    public async Task Quality_accept_releases_stock_to_available()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "QA");
        await h.QuarantineStockAsync(h.OrgA, wh, item, loc, 5m);
        var (orderId, planId) = await CreateQualityOrderAsync(h, wh, item, loc, 5m, sampleSize: 5, acceptance: 1);

        await using (var c = h.NewContext(h.OrgA))
        {
            var q = h.Quality(c, h.OrgA);
            Assert.True((await q.SampleAsync(orderId, planId, default)).IsSuccess);
            Assert.True((await q.InspectAsync(orderId, 0, default)).IsSuccess);
            Assert.True((await q.AcceptAsync(orderId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        var b = await check.StockBalances.SingleAsync(x => x.ItemId == item);
        Assert.Equal(5m, b.Available);
        Assert.Equal(0m, b.Quarantined);
        Assert.Equal(QualityOrderStatus.Accepted, (await check.QualityOrders.FindAsync(orderId))!.Status);
    }

    [Fact]
    public async Task Quality_accept_is_blocked_over_acceptance_and_reject_keeps_stock_quarantined()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "QR");
        await h.QuarantineStockAsync(h.OrgA, wh, item, loc, 5m);
        var (orderId, planId) = await CreateQualityOrderAsync(h, wh, item, loc, 5m, sampleSize: 5, acceptance: 1);

        await using (var c = h.NewContext(h.OrgA))
        {
            var q = h.Quality(c, h.OrgA);
            await q.SampleAsync(orderId, planId, default);
            await q.InspectAsync(orderId, 3, default); // 3 defects > acceptance 1
            Assert.Equal("quality.acceptance_exceeded", (await q.AcceptAsync(orderId, default)).Error.Code);
            Assert.True((await q.RejectAsync(orderId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(5m, (await check.StockBalances.SingleAsync(x => x.ItemId == item)).Quarantined);
        Assert.Equal(QualityOrderStatus.Rejected, (await check.QualityOrders.FindAsync(orderId))!.Status);
    }

    [Fact]
    public async Task Rework_completion_releases_quarantined_stock_to_available()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "RWK");
        await h.QuarantineStockAsync(h.OrgA, wh, item, loc, 3m);

        Guid reworkId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var rework = ReworkOrder.Create(h.OrgA, wh, item, loc, null, 3m);
            c.ReworkOrders.Add(rework);
            await c.SaveChangesAsync();
            reworkId = rework.Id;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Quality(c, h.OrgA).CompleteReworkAsync(reworkId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(3m, (await check.StockBalances.SingleAsync(x => x.ItemId == item)).Available);
        Assert.Equal(ReworkStatus.Completed, (await check.ReworkOrders.FindAsync(reworkId))!.Status);
    }

    // ---- Traceability ----

    [Fact]
    public async Task Backward_trace_returns_the_receipt_origin_of_a_lot()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "TRB", lotTracked: true);
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m, "LOT-A");

        await using var c = h.NewContext(h.OrgA);
        var trace = await h.Quality(c, h.OrgA).BackwardTraceAsync("LOT-A", null, default);
        Assert.NotEmpty(trace);
        Assert.All(trace, e => Assert.Equal("Receipt", e.MovementType));
    }

    [Fact]
    public async Task Forward_trace_and_recall_simulation_report_dispatches_without_changing_state()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "TRF", lotTracked: true);
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m, "LOT-B");

        // Dispatch 4 of the lot through the outbound flow.
        Guid orderId, allocationId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var order = IssueOrder.Create(h.OrgA, wh, IssueOrderType.InternalConsumption, "REF", null);
            order.AddLine(item, 4m, RemovalStrategy.Fefo);
            c.IssueOrders.Add(order);
            await c.SaveChangesAsync();
            orderId = order.Id;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).AllocateAsync(orderId, default);
            allocationId = await c.Allocations.Where(a => a.IssueOrderId == orderId).Select(a => a.Id).SingleAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).PickAsync(allocationId, 4m, null, default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Outbound(c, h.OrgA).DispatchAsync(orderId, "DHL", "T1", default);
        }

        var txnCountBefore = 0;
        await using (var c = h.NewContext(h.OrgA))
        {
            txnCountBefore = await c.InventoryTransactions.CountAsync();

            var q = h.Quality(c, h.OrgA);
            var forward = await q.ForwardTraceAsync("LOT-B", null, default);
            Assert.Contains(forward, e => e.MovementType == "Issue" && e.DocumentType == "Dispatch");

            var recall = await q.SimulateRecallAsync("LOT-B", null, default);
            Assert.Equal(1, recall.ShipmentCount);
            Assert.Equal(6m, recall.RemainingOnHand); // 10 received − 4 dispatched
        }

        // Trace/recall are read-only — no new ledger entries.
        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(txnCountBefore, await check.InventoryTransactions.CountAsync());
    }

    [Fact]
    public async Task Expiry_query_flags_near_expiry_and_expired_lots_within_the_window()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "EXPQ", lotTracked: true);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m, "NEAR", today.AddDays(10));
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m, "FAR", today.AddDays(400));
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 5m, "OLD", today.AddDays(-5));

        await using var c = h.NewContext(h.OrgA);
        var rows = await h.Quality(c, h.OrgA).ExpiryAsync(30, default);
        Assert.Equal("NearExpiry", rows.Single(r => r.LotNumber == "NEAR").Status);
        Assert.Equal("Expired", rows.Single(r => r.LotNumber == "OLD").Status);
        Assert.DoesNotContain(rows, r => r.LotNumber == "FAR");
    }

    // ---- Isolation ----

    [Fact]
    public async Task Cannot_receive_another_orgs_return()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "RISO");
        var returnId = await CreateReturnAsync(h, h.OrgA, wh, loc, item, 5m);

        await using var other = h.NewContext(h.OrgB);
        var result = await h.Returns(other, h.OrgB).ReceiveAsync(returnId, default);
        Assert.Equal("returns.not_found", result.Error.Code);
    }

    private static async Task<Guid> FirstLineAsync(InventoryEngineHarness h, Guid returnId)
    {
        await using var c = h.NewContext(h.OrgA);
        return await c.Set<ReturnLine>().Where(l => l.ReturnOrderId == returnId).Select(l => l.Id).FirstAsync();
    }

    private static async Task<(Guid OrderId, Guid PlanId)> CreateQualityOrderAsync(
        InventoryEngineHarness h, Guid wh, Guid item, Guid loc, decimal qty, int sampleSize, int acceptance)
    {
        await using var c = h.NewContext(h.OrgA);
        var order = QualityOrder.Create(h.OrgA, wh, item, loc, null, qty);
        var plan = SamplingPlan.Create(h.OrgA, $"SP{sampleSize}{acceptance}", "plan", sampleSize, acceptance);
        c.QualityOrders.Add(order);
        c.SamplingPlans.Add(plan);
        await c.SaveChangesAsync();
        return (order.Id, plan.Id);
    }
}
