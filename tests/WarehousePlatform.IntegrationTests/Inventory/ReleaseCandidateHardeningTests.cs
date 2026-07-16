using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;
using WarehousePlatform.Persistence.Inventory;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// PHASE-10 (RC hardening): the core ledger invariants must hold after a mix of operations from every phase.
/// The immutable ledger is the source of truth; the balance projection must reconcile with it (zero drift)
/// and a rebuild must reproduce it exactly.
/// </summary>
public class ReleaseCandidateHardeningTests
{
    [Fact]
    public async Task Projection_reconciles_with_the_ledger_after_a_cross_phase_batch()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, storage) = await h.SeedAsync(h.OrgA, "RC");
        var pick = await h.AddLocationAsync(h.OrgA, wh, "RC-PICK", LocationType.Pick);

        await h.ReceiveAsync(h.OrgA, wh, item, storage, 20m);                                     // inbound

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.InternalOps(c, h.OrgA).RelocateAsync(wh, item, 8m, null, null, storage, pick, "rc-move", default); // internal ops
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.InternalOps(c, h.OrgA).ChangeStatusAsync(wh, item, storage, null, null, StockStatus.Available, StockStatus.Blocked, 3m, "rc-block", default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.InternalOps(c, h.OrgA).ChangeStatusAsync(wh, item, pick, null, null, StockStatus.Available, StockStatus.Quarantined, 2m, "rc-qtn", default);
        }

        await h.IssueAsync(h.OrgA, wh, item, storage, 4m);                                        // outbound-style issue

        Guid reservationId;
        await using (var c = h.NewContext(h.OrgA))
        {
            var reserve = await h.Engine(c, h.OrgA).ReserveAsync(new ReserveCommand(wh, item, storage, null, null, 5m, "rc", "rc-res"), default);
            reservationId = reserve.Value.ReservationId;
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Engine(c, h.OrgA).ReleaseReservationAsync(reservationId, default);
        }

        await using var check = h.NewContext(h.OrgA);
        var report = await h.Reconciliation(check).ReconcileAsync(h.OrgA, default);
        Assert.True(report.IsClean, $"projection drifted from the ledger on {report.Drift.Count} key(s)");
        Assert.All(await check.StockBalances.ToListAsync(), b => Assert.True(b.InvariantHolds(), "a balance broke its bucket invariant"));
    }

    [Fact]
    public async Task Rebuild_from_the_ledger_reproduces_the_projection_with_zero_residual_drift()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "RCB");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 15m);
        await h.IssueAsync(h.OrgA, wh, item, loc, 6m);

        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Reconciliation(c).RebuildAsync(h.OrgA, default);
        }

        await using var check = h.NewContext(h.OrgA);
        Assert.True((await h.Reconciliation(check).ReconcileAsync(h.OrgA, default)).IsClean);
        Assert.Equal(9m, (await check.StockBalances.SingleAsync(b => b.ItemId == item)).OnHand);
    }
}
