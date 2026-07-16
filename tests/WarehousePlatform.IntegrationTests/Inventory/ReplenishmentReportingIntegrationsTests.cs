using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.Modules.Integrations.Domain;
using WarehousePlatform.Modules.Inventory.Domain;
using WarehousePlatform.Modules.Warehouses.Domain;

namespace WarehousePlatform.IntegrationTests.Inventory;

/// <summary>
/// Replenishment suggestions, reporting (reconciling with the ledger), and the outbox/webhook integration
/// path (PHASE-09). Suggestions are read-only recommendations — they never move stock.
/// </summary>
public class ReplenishmentReportingIntegrationsTests
{
    // ---- Replenishment ----

    [Fact]
    public async Task Reorder_suggestion_fires_only_at_or_below_the_reorder_point()
    {
        using var h = new InventoryEngineHarness();
        var (low, wh, lowLoc) = await h.SeedAsync(h.OrgA, "LOW");
        var (high, _, highLoc) = await h.SeedAsync(h.OrgA, "HIGH");
        await h.ReceiveAsync(h.OrgA, wh, low, lowLoc, 3m);   // below ROP 5
        await h.ReceiveAsync(h.OrgA, wh, high, highLoc, 10m); // above ROP 5

        await using (var c = h.NewContext(h.OrgA))
        {
            var r = h.Replenishment(c, h.OrgA);
            await r.UpsertRuleAsync(wh, low, 5m, 20m, 2m, 5m, 10m, 3, default);
            await r.UpsertRuleAsync(wh, high, 5m, 20m, 2m, 5m, 10m, 3, default);
        }

        await using var check = h.NewContext(h.OrgA);
        var suggestions = await h.Replenishment(check, h.OrgA).ReplenishmentSuggestionsAsync(default);
        Assert.Contains(suggestions, s => s.ItemId == low && s.SuggestedQty == 10m);
        Assert.DoesNotContain(suggestions, s => s.ItemId == high);

        // Read-only: no stock moved.
        Assert.Equal(3m, (await check.StockBalances.SingleAsync(b => b.ItemId == low)).Available);
    }

    [Fact]
    public async Task Transfer_suggestion_recommends_moving_surplus_to_a_deficit_warehouse()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh1, loc1) = await h.SeedAsync(h.OrgA, "XFERSUG");
        var wh2 = await h.AddWarehouseAsync(h.OrgA, "WH2");
        var loc2 = await h.AddLocationAsync(h.OrgA, wh2, "L2", LocationType.Storage);
        await h.ReceiveAsync(h.OrgA, wh1, item, loc1, 30m); // surplus (max 20 → excess 10)
        await h.ReceiveAsync(h.OrgA, wh2, item, loc2, 1m);  // deficit (min 5 → need 4)

        await using (var c = h.NewContext(h.OrgA))
        {
            var r = h.Replenishment(c, h.OrgA);
            await r.UpsertRuleAsync(wh1, item, 5m, 20m, 2m, 5m, 10m, 3, default);
            await r.UpsertRuleAsync(wh2, item, 5m, 20m, 2m, 5m, 10m, 3, default);
        }

        await using var check = h.NewContext(h.OrgA);
        var transfers = await h.Replenishment(check, h.OrgA).TransferSuggestionsAsync(default);
        var t = Assert.Single(transfers);
        Assert.Equal(wh1, t.FromWarehouseId);
        Assert.Equal(wh2, t.ToWarehouseId);
        Assert.Equal(4m, t.SuggestedQty);
    }

    [Fact]
    public async Task Suggestions_are_tenant_isolated()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "ISOR");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 1m);
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Replenishment(c, h.OrgA).UpsertRuleAsync(wh, item, 5m, 20m, 2m, 5m, 10m, 3, default);
        }

        await using var other = h.NewContext(h.OrgB);
        Assert.Empty(await h.Replenishment(other, h.OrgB).ReplenishmentSuggestionsAsync(default));
    }

    // ---- Reporting ----

    [Fact]
    public async Task Stock_card_reconciles_with_the_ledger()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "SCARD");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 10m);
        await h.IssueAsync(h.OrgA, wh, item, loc, 3m);

        await using var c = h.NewContext(h.OrgA);
        var card = await h.Reporting(c).StockCardAsync(item, default);

        var net = card.Entries.Where(e => e.MovementType == "Receipt").Sum(e => e.Quantity)
                - card.Entries.Where(e => e.MovementType == "Issue").Sum(e => e.Quantity);
        Assert.Equal(card.CurrentOnHand, net); // ledger net == projection on-hand
        Assert.Equal(7m, card.CurrentOnHand);
    }

    [Fact]
    public async Task Below_min_report_lists_items_under_their_minimum()
    {
        using var h = new InventoryEngineHarness();
        var (item, wh, loc) = await h.SeedAsync(h.OrgA, "BMIN");
        await h.ReceiveAsync(h.OrgA, wh, item, loc, 2m);
        await using (var c = h.NewContext(h.OrgA))
        {
            await h.Replenishment(c, h.OrgA).UpsertRuleAsync(wh, item, 5m, 20m, 2m, 5m, 10m, 3, default);
        }

        await using var check = h.NewContext(h.OrgA);
        var rows = await h.Reporting(check).BelowMinAsync(default);
        var row = Assert.Single(rows);
        Assert.Equal(item, row.ItemId);
        Assert.Equal(2m, row.Available);
        Assert.Equal(5m, row.MinQty);
    }

    // ---- Outbox / webhooks ----

    [Fact]
    public async Task Outbox_dispatch_produces_one_signed_delivery_and_is_idempotent()
    {
        using var h = new InventoryEngineHarness();
        const string payload = "{\"event\":\"stock.received\",\"qty\":5}";

        await using (var c = h.NewContext(h.OrgA))
        {
            var i = h.Integrations(c, h.OrgA);
            Assert.True((await i.CreateWebhookAsync("https://hooks.example.com/wh", "sekret", "*", default)).IsSuccess);
            await i.EnqueueEventAsync("stock.received", payload, default);
        }

        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.Equal(1, await h.Integrations(c, h.OrgA).DispatchPendingAsync(default));
        }

        // Re-dispatch: the message is already Dispatched → no duplicate delivery (at-least-once, idempotent).
        await using (var c = h.NewContext(h.OrgA))
        {
            Assert.Equal(0, await h.Integrations(c, h.OrgA).DispatchPendingAsync(default));
        }

        await using var check = h.NewContext(h.OrgA);
        var message = await check.OutboxMessages.SingleAsync();
        var delivery = Assert.Single(await check.WebhookDeliveries.ToListAsync());
        Assert.Equal(OutboxStatus.Dispatched, message.Status);
        // The stored signature verifies against the payload + secret + message timestamp.
        Assert.True(WebhookSigner.Verify(payload, "sekret", message.OccurredAtUtc.ToUnixTimeSeconds(),
            delivery.Signature, message.OccurredAtUtc.ToUnixTimeSeconds()));
    }

    [Fact]
    public async Task Webhook_with_a_private_url_is_rejected()
    {
        using var h = new InventoryEngineHarness();
        await using var c = h.NewContext(h.OrgA);
        var result = await h.Integrations(c, h.OrgA).CreateWebhookAsync("http://169.254.169.254/meta", "s", "*", default);
        Assert.Equal("integrations.url_not_allowed", result.Error.Code);
    }
}
