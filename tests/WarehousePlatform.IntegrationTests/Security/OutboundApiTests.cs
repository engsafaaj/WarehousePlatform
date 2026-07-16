using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.IntegrationTests.Security;

public class OutboundApiTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private HttpClient Client(string subject, IEnumerable<string> permissions, IEnumerable<Guid>? warehouses = null)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestAuth.Token(subject, factory.OrgAId, permissions: permissions, warehouseIds: warehouses));
        return client;
    }

    [Fact]
    public async Task Dispatching_an_order_in_an_unscoped_warehouse_is_forbidden()
    {
        var whId = Guid.NewGuid();
        var create = await Client("user-a", [Permissions.OutboundIssueOrderWrite], [whId]).PostAsJsonAsync("/api/v1/outbound/issue-orders", new
        {
            warehouseId = whId,
            type = "InternalConsumption",
            lines = new[] { new { itemId = Guid.NewGuid(), quantity = 5m, removalStrategy = "Fefo" } },
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var orderId = (await create.Content.ReadFromJsonAsync<IdOnly>())!.Id;

        // A dispatcher without access to the order's warehouse is forbidden.
        var response = await Client("user-a", [Permissions.OutboundDispatch]).PostAsync($"/api/v1/outbound/issue-orders/{orderId}/dispatch", null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Substitution_requires_the_elevated_permission()
    {
        var response = await Client("user-a", [Permissions.OutboundIssueOrderWrite])
            .PostAsJsonAsync($"/api/v1/outbound/issue-orders/{Guid.NewGuid()}/lines/{Guid.NewGuid()}/substitute",
                new { substituteItemId = Guid.NewGuid(), reason = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private sealed record IdOnly(Guid Id);
}
