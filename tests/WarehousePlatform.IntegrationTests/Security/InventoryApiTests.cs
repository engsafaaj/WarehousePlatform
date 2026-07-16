using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.IntegrationTests.Security;

public class InventoryApiTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private HttpClient Client(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Posting_to_an_unscoped_warehouse_is_forbidden()
    {
        // Has the permission, but no access to this warehouse → 403 before any stock is touched.
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.InventoryMovementPost]);
        var response = await Client(token).PostAsJsonAsync("/api/v1/inventory/movements", new
        {
            warehouseId = Guid.NewGuid(),
            itemId = Guid.NewGuid(),
            movementType = "Receipt",
            toLocationId = Guid.NewGuid(),
            quantity = 5m,
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Balance_read_requires_permission()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.CatalogRead]);
        var response = await Client(token).GetAsync("/api/v1/inventory/balances");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Rebuild_requires_the_admin_permission()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.InventoryBalanceRead]);
        var response = await Client(token).PostAsync("/api/v1/inventory/rebuild", null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
