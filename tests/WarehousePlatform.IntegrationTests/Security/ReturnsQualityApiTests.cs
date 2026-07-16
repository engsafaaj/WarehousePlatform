using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.IntegrationTests.Security;

public class ReturnsQualityApiTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private HttpClient Client(string subject, IEnumerable<string> permissions, IEnumerable<Guid>? warehouses = null)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestAuth.Token(subject, factory.OrgAId, permissions: permissions, warehouseIds: warehouses));
        return client;
    }

    [Fact]
    public async Task Receiving_a_return_in_an_unscoped_warehouse_is_forbidden()
    {
        var whId = Guid.NewGuid();
        var create = await Client("user-a", [Permissions.ReturnsCreate], [whId]).PostAsJsonAsync("/api/v1/returns", new
        {
            warehouseId = whId,
            type = "Customer",
            returnLocationId = Guid.NewGuid(),
            lines = new[] { new { itemId = Guid.NewGuid(), quantity = 5m } },
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var returnId = (await create.Content.ReadFromJsonAsync<IdOnly>())!.Id;

        // A receiver without access to the return's warehouse is forbidden.
        var response = await Client("user-a", [Permissions.ReturnsReceive]).PostAsync($"/api/v1/returns/{returnId}/receive", null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Recall_simulation_requires_its_permission()
    {
        var response = await Client("user-a", [Permissions.QualityTraceRead])
            .PostAsJsonAsync("/api/v1/quality/recall-simulations", new { lot = "LOT-X", serial = (string?)null });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private sealed record IdOnly(Guid Id);
}
