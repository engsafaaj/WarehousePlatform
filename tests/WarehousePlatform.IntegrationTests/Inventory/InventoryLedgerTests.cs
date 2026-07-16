using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// The mandatory ledger tests from PHASE-04 section 14, driven against the movement engine.
/// Real-parallel concurrency and DB-trigger immutability are additionally covered by Docker-gated tests.
/// </summary>
public class InventoryLedgerTests
{
    private static PostMovementCommand Receipt(Guid wh, Guid item, Guid loc, decimal qty, string? key = null, string? lot = null, DateOnly? expiry = null, string? serial = null) =>
        new(wh, item, MovementType.Receipt, null, loc, lot, expiry, serial, qty, null, null, null, null, key);

    [Fact]
    public async Task Double_idempotent_receipt_posts_once()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "IDEM");

        await using (var c1 = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Engine(c1, h.OrgA).PostMovementAsync(Receipt(wh, item, loc, 5m, "key-1"), default)).IsSuccess);
        }

        await using (var c2 = h.NewContext(h.OrgA))
        {
            var replay = await h.Engine(c2, h.OrgA).PostMovementAsync(Receipt(wh, item, loc, 5m, "key-1"), default);
            Assert.True(replay.IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(1, await check.InventoryTransactions.CountAsync(t => t.MovementType == MovementType.Receipt));
        var balance = await check.StockBalances.SingleAsync(b => b.ItemId == item);
        Assert.Equal(5m, balance.OnHand);
        Assert.True(balance.InvariantHolds());
    }

    [Fact]
    public async Task Negative_stock_is_blocked()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "NEG");
        await using var c = h.NewContext(h.OrgA);
        var engine = h.Engine(c, h.OrgA);
        await engine.PostMovementAsync(Receipt(wh, item, loc, 5m), default);

        var issue = await engine.PostMovementAsync(
            new PostMovementCommand(wh, item, MovementType.Issue, loc, null, null, null, null, 10m, null, null, null, null, null), default);

        Assert.True(issue.IsFailure);
        Assert.Equal("inventory.insufficient_stock", issue.Error.Code);
        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(5m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        Assert.Equal(1, await check.InventoryTransactions.CountAsync());
    }

    [Fact]
    public async Task Reverse_restores_balance_and_keeps_original()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "REV");
        Guid receiptId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var r = await h.Engine(c, h.OrgA).PostMovementAsync(Receipt(wh, item, loc, 7m), default);
            receiptId = r.Value.TransactionIds[0];
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Engine(c, h.OrgA).ReverseAsync(receiptId, null, null, default)).IsSuccess);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(0m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
        Assert.NotNull(await check.InventoryTransactions.FindAsync(receiptId)); // original remains
        Assert.True(await check.InventoryTransactions.AnyAsync(t => t.ReversesTransactionId == receiptId));
    }

    [Fact]
    public async Task Ledger_entries_are_immutable()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "IMMUT");
        await using var c = h.NewContext(h.OrgA);
        await h.Engine(c, h.OrgA).PostMovementAsync(Receipt(wh, item, loc, 3m), default);

        var txn = await c.InventoryTransactions.FirstAsync();
        c.Entry(txn).State = EntityState.Modified;
        await Assert.ThrowsAsync<InvalidOperationException>(() => c.SaveChangesAsync());
    }

    [Fact]
    public async Task Reserve_last_unit_is_protected_by_optimistic_concurrency()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "LAST");
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Engine(c, h.OrgA).PostMovementAsync(Receipt(wh, item, loc, 1m), default);
        }

        // Two workers both read the balance at the same version, then both try to reserve the last unit.
        await using var ctxA = h.NewContext(h.OrgA);
        await using var ctxB = h.NewContext(h.OrgA);
        var balanceA = await ctxA.StockBalances.SingleAsync(b => b.ItemId == item);
        var balanceB = await ctxB.StockBalances.SingleAsync(b => b.ItemId == item);

        Assert.True(balanceA.Reserve(1m).IsSuccess);
        await ctxA.SaveChangesAsync();

        Assert.True(balanceB.Reserve(1m).IsSuccess); // succeeds in memory (stale version)
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ctxB.SaveChangesAsync());

        await using var check = h.NewContext(h.OrgA);
        var final = await check.StockBalances.SingleAsync(b => b.ItemId == item);
        Assert.Equal(0m, final.Available);
        Assert.Equal(1m, final.Reserved);
        Assert.True(final.InvariantHolds());
    }

    [Fact]
    public async Task Serial_confirm_is_protected_and_issued_once()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "SER", serialTracked: true);
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Engine(c, h.OrgA).PostMovementAsync(Receipt(wh, item, loc, 1m, serial: "S1"), default)).IsSuccess);
        }

        // Two workers both try to issue the same serial from a stale read → one wins, one conflicts.
        await using var ctxA = h.NewContext(h.OrgA);
        await using var ctxB = h.NewContext(h.OrgA);
        var serialA = await ctxA.SerialUnits.SingleAsync(s => s.ItemId == item);
        var serialB = await ctxB.SerialUnits.SingleAsync(s => s.ItemId == item);
        Assert.True(serialA.Issue().IsSuccess);
        await ctxA.SaveChangesAsync();
        Assert.True(serialB.Issue().IsSuccess);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ctxB.SaveChangesAsync());

        await using var check = h.NewContext(h.OrgA);
        Assert.Equal(StockStatus.Issued, (await check.SerialUnits.SingleAsync(s => s.ItemId == item)).Status);
    }

    [Fact]
    public async Task Serial_receipt_requires_single_unit_and_rejects_double_receive()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "SER2", serialTracked: true);
        await using var c = h.NewContext(h.OrgA);
        var engine = h.Engine(c, h.OrgA);

        var qtyTwo = await engine.PostMovementAsync(Receipt(wh, item, loc, 2m, serial: "SN"), default);
        Assert.Equal("inventory.serial_quantity", qtyTwo.Error.Code);

        Assert.True((await engine.PostMovementAsync(Receipt(wh, item, loc, 1m, serial: "SN"), default)).IsSuccess);
        var again = await engine.PostMovementAsync(Receipt(wh, item, loc, 1m, serial: "SN"), default);
        Assert.Equal("inventory.serial_already_on_hand", again.Error.Code);
    }

    [Fact]
    public async Task Lot_tracked_item_requires_a_lot()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "LOT", lotTracked: true);
        await using var c = h.NewContext(h.OrgA);
        var engine = h.Engine(c, h.OrgA);

        var noLot = await engine.PostMovementAsync(Receipt(wh, item, loc, 5m), default);
        Assert.Equal("inventory.lot_required", noLot.Error.Code);

        Assert.True((await engine.PostMovementAsync(Receipt(wh, item, loc, 5m, lot: "L1", expiry: new DateOnly(2027, 1, 1)), default)).IsSuccess);
        var balance = await c.StockBalances.SingleAsync(b => b.ItemId == item);
        Assert.NotNull(balance.LotId);
    }

    [Fact]
    public async Task Fefo_selects_earliest_expiry_first()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "FEFO", lotTracked: true);
        await using var c = h.NewContext(h.OrgA);
        var engine = h.Engine(c, h.OrgA);
        // Lot LATE expires 2028; lot EARLY expires 2026 — receive EARLY second to prove ordering, not insertion.
        await engine.PostMovementAsync(Receipt(wh, item, loc, 5m, lot: "LATE", expiry: new DateOnly(2028, 1, 1)), default);
        await engine.PostMovementAsync(Receipt(wh, item, loc, 5m, lot: "EARLY", expiry: new DateOnly(2026, 1, 1)), default);

        var allocations = await engine.SelectFefoAsync(wh, item, 3m, default);
        var earlyLotId = await c.Lots.Where(l => l.LotNumber == "EARLY").Select(l => l.Id).SingleAsync();
        Assert.Equal(earlyLotId, allocations[0].LotId);
    }

    [Fact]
    public async Task Rebuild_matches_projection_and_reconcile_detects_drift()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "RECON");
        await using (var c = h.NewContext(h.OrgA))
        {
            var engine = h.Engine(c, h.OrgA);
            await engine.PostMovementAsync(Receipt(wh, item, loc, 10m), default);
            await engine.PostMovementAsync(new PostMovementCommand(wh, item, MovementType.Block, null, loc, null, null, null, 3m, null, null, null, null, null), default);
        }

        // Clean system reconciles to zero drift.
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Reconciliation(c).ReconcileAsync(h.OrgA, default)).IsClean);
        }

        // Inject drift directly into the projection.
        await using (var c = h.NewContext(h.OrgA))
        {
            var balance = await c.StockBalances.SingleAsync(b => b.ItemId == item);
            balance.OverwriteFromRebuild(999m, 999m, 0m, 0m, 0m);
            await c.SaveChangesAsync();
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.False((await h.Reconciliation(c).ReconcileAsync(h.OrgA, default)).IsClean);
        }

        // Rebuild restores truth from the ledger.
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Reconciliation(c).RebuildAsync(h.OrgA, default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.True((await h.Reconciliation(c).ReconcileAsync(h.OrgA, default)).IsClean);
            var balance = await c.StockBalances.SingleAsync(b => b.ItemId == item);
            Assert.Equal(10m, balance.OnHand);
            Assert.Equal(7m, balance.Available);
            Assert.Equal(3m, balance.Blocked);
            Assert.True(balance.InvariantHolds());
        }
    }

    [Fact]
    public async Task Stock_is_org_isolated()
    {
        using var h = new InventoryEngineHarness();
        var (itemA, whA, locA) = await h.SeedAsync(h.OrgA, "ISOA");
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Engine(c, h.OrgA).PostMovementAsync(Receipt(whA, itemA, locA, 5m), default);
        }

        // Org B sees no balances and cannot resolve Org A's item.
        await using var b = h.NewContext(h.OrgB);
        Assert.Empty(await b.StockBalances.ToListAsync());
        var cross = await h.Engine(b, h.OrgB).PostMovementAsync(Receipt(whA, itemA, locA, 1m), default);
        Assert.Equal("inventory.item_not_found", cross.Error.Code);
    }
}
