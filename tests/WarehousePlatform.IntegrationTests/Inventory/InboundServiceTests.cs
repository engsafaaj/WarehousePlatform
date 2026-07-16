using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Modules.Inbound.Domain;
using WarehousePlatform.Modules.Inventory.Domain;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// Inbound receiving and putaway, driven through the service (which posts via the movement engine).
/// </summary>
public class InboundServiceTests
{
    private static async Task<Guid> CreateReceiptAsync(
        InventoryEngineHarness h, Guid org, Guid warehouse, Guid item, Guid receiving, decimal qty,
        bool toInspection = false, string? lot = null, DateOnly? expiry = null, string? serial = null,
        Guid? expectedLineId = null)
    {
        await using var c = h.NewContext(org);
        var receipt = GoodsReceipt.Create(org, warehouse, expectedLineId is null ? null : Guid.NewGuid(), receiving);
        receipt.AddLine(item, qty, lot, expiry, serial, toInspection, expectedLineId, null);
        c.GoodsReceipts.Add(receipt);
        await c.SaveChangesAsync();
        return receipt.Id;
    }

    [Fact]
    public async Task Full_receipt_posts_to_ledger_and_creates_putaway_task()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, receiving, _) = await h.SeedInboundAsync(h.OrgA, "FR");
        var receiptId = await CreateReceiptAsync(h, h.OrgA, wh, item, receiving, 8m);

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Inbound(c, h.OrgA).PostReceiptAsync(receiptId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        var balance = await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == receiving);
        Assert.Equal(8m, balance.OnHand);
        Assert.Equal(8m, balance.Available);
        Assert.Equal(GoodsReceiptStatus.Posted, (await check.GoodsReceipts.FindAsync(receiptId))!.Status);
        Assert.True(await check.PutawayTasks.AnyAsync(t => t.ItemId == item));
    }

    [Fact]
    public async Task Posting_twice_is_idempotent()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, receiving, _) = await h.SeedInboundAsync(h.OrgA, "ID");
        var receiptId = await CreateReceiptAsync(h, h.OrgA, wh, item, receiving, 5m);

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Inbound(c, h.OrgA).PostReceiptAsync(receiptId, default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Inbound(c, h.OrgA).PostReceiptAsync(receiptId, default); // replay
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(5m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        Assert.Equal(1, await check.InventoryTransactions.CountAsync(t => t.MovementType == MovementType.Receipt));
    }

    [Fact]
    public async Task Inspection_routed_stock_is_quarantined_not_available()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, receiving, _) = await h.SeedInboundAsync(h.OrgA, "QTN");
        var receiptId = await CreateReceiptAsync(h, h.OrgA, wh, item, receiving, 6m, toInspection: true);

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Inbound(c, h.OrgA).PostReceiptAsync(receiptId, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        var balance = await check.StockBalances.SingleAsync(b => b.ItemId == item);
        Assert.Equal(6m, balance.OnHand);
        Assert.Equal(0m, balance.Available);
        Assert.Equal(6m, balance.Quarantined);
        Assert.False(await check.PutawayTasks.AnyAsync(t => t.ItemId == item)); // no putaway for quarantined stock
    }

    [Fact]
    public async Task Blind_receipt_posts_correctly()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, receiving, _) = await h.SeedInboundAsync(h.OrgA, "BL");
        var receiptId = await CreateReceiptAsync(h, h.OrgA, wh, item, receiving, 3m); // no expected line = blind

        await using var c = h.NewContext(h.OrgA);
        Assert.True((await h.Inbound(c, h.OrgA).PostReceiptAsync(receiptId, default)).IsSuccess);
        Assert.Equal(3m, (await c.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
    }

    [Fact]
    public async Task Lot_and_serial_are_captured()
    {
        using var h = new InventoryEngineHarness();
        var (lotItem, wh, receiving, _) = await h.SeedInboundAsync(h.OrgA, "LT", lotTracked: true);
        var lotReceipt = await CreateReceiptAsync(h, h.OrgA, wh, lotItem, receiving, 4m, lot: "LOT9", expiry: new DateOnly(2027, 5, 1));
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Inbound(c, h.OrgA).PostReceiptAsync(lotReceipt, default)).IsSuccess);
            Assert.True(await c.Lots.AnyAsync(l => l.LotNumber == "LOT9"));
            Assert.NotNull((await c.StockBalances.SingleAsync(b => b.ItemId == lotItem)).LotId);
        }

        var (serialItem, wh2, receiving2, _) = await h.SeedInboundAsync(h.OrgA, "SR", serialTracked: true);
        var serialReceipt = await CreateReceiptAsync(h, h.OrgA, wh2, serialItem, receiving2, 1m, serial: "SN9");
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Inbound(c, h.OrgA).PostReceiptAsync(serialReceipt, default)).IsSuccess);
            Assert.True(await c.SerialUnits.AnyAsync(s => s.SerialNumber == "SN9"));
        }
    }

    [Fact]
    public async Task Reverse_restores_balance_and_marks_reversed()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, receiving, _) = await h.SeedInboundAsync(h.OrgA, "RV");
        var receiptId = await CreateReceiptAsync(h, h.OrgA, wh, item, receiving, 7m, toInspection: true);
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Inbound(c, h.OrgA).PostReceiptAsync(receiptId, default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Inbound(c, h.OrgA).ReverseReceiptAsync(receiptId, null, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(0m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        Assert.Equal(GoodsReceiptStatus.Reversed, (await check.GoodsReceipts.FindAsync(receiptId))!.Status);
    }

    [Fact]
    public async Task Putaway_suggests_a_location_and_moves_stock()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, receiving, storage) = await h.SeedInboundAsync(h.OrgA, "PA");
        var receiptId = await CreateReceiptAsync(h, h.OrgA, wh, item, receiving, 5m);
        Guid taskId;
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Inbound(c, h.OrgA).PostReceiptAsync(receiptId, default);
            taskId = await c.PutawayTasks.Where(t => t.ItemId == item).Select(t => t.Id).SingleAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            var suggestion = await h.Inbound(c, h.OrgA).SuggestPutawayLocationAsync(taskId, default);
            Assert.Equal(storage, suggestion);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Inbound(c, h.OrgA).CompletePutawayAsync(taskId, storage, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(0m, (await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == receiving)).OnHand);
        Assert.Equal(5m, (await check.StockBalances.SingleAsync(b => b.ItemId == item && b.LocationId == storage)).OnHand);
    }

    [Fact]
    public async Task Cannot_post_another_orgs_receipt()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, receiving, _) = await h.SeedInboundAsync(h.OrgA, "IS");
        var receiptId = await CreateReceiptAsync(h, h.OrgA, wh, item, receiving, 5m);

        await using var b = h.NewContext(h.OrgB);
        var result = await h.Inbound(b, h.OrgB).PostReceiptAsync(receiptId, default);
        Assert.True(result.IsFailure);
        Assert.Equal("inbound.receipt_not_found", result.Error.Code);
    }

    [Theory]
    [InlineData(10, 0.1, 0.1, 11, true)]
    [InlineData(10, 0.1, 0.1, 12, false)]
    [InlineData(10, 0.1, 0.1, 9, true)]
    [InlineData(10, 0.1, 0.1, 8, false)]
    public void Tolerance_band_is_enforced(decimal expected, decimal under, decimal over, decimal received, bool withinBand)
    {
        var receipt = ExpectedReceipt.Create(Guid.NewGuid(), Guid.NewGuid(), null);
        var line = receipt.AddLine(Guid.NewGuid(), expected, under, over);
        Assert.Equal(withinBand, line.IsWithinTolerance(received));
    }
}
