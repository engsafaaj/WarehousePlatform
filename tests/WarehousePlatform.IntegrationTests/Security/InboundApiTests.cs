using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.IntegrationTests.Security;

public class InboundApiTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private HttpClient Client(IEnumerable<string> permissions, IEnumerable<Guid>? warehouses = null) =>
        Client(TestAuth.Token("user-a", factory.OrgAId, permissions: permissions, warehouseIds: warehouses));

    private HttpClient Client(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Receiving_into_an_unscoped_warehouse_is_forbidden()
    {
        var response = await Client([Permissions.InboundReceive]).PostAsJsonAsync("/api/v1/inbound/receipts", new
        {
            warehouseId = Guid.NewGuid(),
            receivingLocationId = Guid.NewGuid(),
            lines = new[] { new { itemId = Guid.NewGuid(), quantity = 5m, toInspection = false } },
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Over_tolerance_needs_the_override_permission()
    {
        var admin = Client(Permissions.All);
        var uomId = (await (await admin.PostAsJsonAsync("/api/v1/uoms", new { code = "TOL", name = "ea" })).Content.ReadFromJsonAsync<IdCode>())!.Id;
        var itemId = (await (await admin.PostAsJsonAsync("/api/v1/items", new { sku = "TOL-ITEM", nameEn = "x", nameAr = (string?)null, baseUomId = uomId, categoryId = (Guid?)null })).Content.ReadFromJsonAsync<IdOnly>())!.Id;
        var whId = (await (await admin.PostAsJsonAsync("/api/v1/warehouses", new { code = "TOL-WH", name = "wh" })).Content.ReadFromJsonAsync<IdOnly>())!.Id;

        await admin.PostAsJsonAsync("/api/v1/inbound/expected-receipts", new
        {
            warehouseId = whId,
            supplierRef = (string?)null,
            lines = new[] { new { itemId, expectedQty = 10m, underTolerance = 0.1m, overTolerance = 0.1m } },
        });
        var expected = (await admin.GetFromJsonAsync<ExpectedReceiptDto[]>("/api/v1/inbound/expected-receipts"))!.First(e => e.WarehouseId == whId);
        var expectedLineId = expected.Lines[0].Id;

        var scoped = Client([Permissions.WarehouseTopologyWrite], [whId]);
        var locId = (await (await scoped.PostAsJsonAsync($"/api/v1/warehouses/{whId}/locations", new { code = "DK", type = "Receiving", zoneId = (Guid?)null })).Content.ReadFromJsonAsync<IdOnly>())!.Id;

        object ReceiptBody() => new
        {
            warehouseId = whId,
            expectedReceiptId = expected.Id,
            receivingLocationId = locId,
            lines = new[] { new { itemId, quantity = 12m, toInspection = false, expectedReceiptLineId = expectedLineId } },
        };

        // 12 is above the +10% tolerance (max 11). Without override → rejected.
        var noOverride = await Client([Permissions.InboundReceive], [whId]).PostAsJsonAsync("/api/v1/inbound/receipts", ReceiptBody());
        Assert.Equal(HttpStatusCode.BadRequest, noOverride.StatusCode);

        // With the override permission → accepted.
        var withOverride = await Client([Permissions.InboundReceive, Permissions.InboundReceiveToleranceOverride], [whId])
            .PostAsJsonAsync("/api/v1/inbound/receipts", ReceiptBody());
        Assert.Equal(HttpStatusCode.Created, withOverride.StatusCode);
    }

    private sealed record IdOnly(Guid Id);
    private sealed record IdCode(Guid Id, string Code, string Name);
    private sealed record ExpectedReceiptDto(Guid Id, Guid WarehouseId, string? SupplierRef, string Status, ExpectedLineDto[] Lines);
    private sealed record ExpectedLineDto(Guid Id, Guid ItemId, decimal ExpectedQty, decimal ReceivedQty, bool IsClosed);
}
