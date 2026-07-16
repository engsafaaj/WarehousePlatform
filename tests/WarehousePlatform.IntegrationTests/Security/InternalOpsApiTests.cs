using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.IntegrationTests.Security;

public class InternalOpsApiTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private HttpClient Client(string subject, IEnumerable<string> permissions, IEnumerable<Guid>? warehouses = null)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestAuth.Token(subject, factory.OrgAId, permissions: permissions, warehouseIds: warehouses));
        return client;
    }

    [Fact]
    public async Task Relocating_into_an_unscoped_warehouse_is_forbidden()
    {
        var response = await Client("user-a", [Permissions.InternalRelocate]).PostAsJsonAsync("/api/v1/internal/relocations", new
        {
            warehouseId = Guid.NewGuid(),
            itemId = Guid.NewGuid(),
            quantity = 5m,
            fromLocationId = Guid.NewGuid(),
            toLocationId = Guid.NewGuid(),
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Requester_cannot_approve_their_own_adjustment_but_another_approver_can()
    {
        var whId = Guid.NewGuid();
        var create = await Client("req", [Permissions.InternalAdjustmentCreate], [whId]).PostAsJsonAsync("/api/v1/internal/adjustments", new
        {
            warehouseId = whId,
            reasonCodeId = (Guid?)null,
            lines = new[] { new { itemId = Guid.NewGuid(), locationId = Guid.NewGuid(), delta = 3m } },
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var id = (await create.Content.ReadFromJsonAsync<IdOnly>())!.Id;

        // Same subject approving their own request → segregation-of-duties violation (403).
        var selfApprove = await Client("req", [Permissions.InternalAdjustmentApprove], [whId])
            .PostAsync($"/api/v1/internal/adjustments/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, selfApprove.StatusCode);

        // A distinct approver succeeds.
        var otherApprove = await Client("mgr", [Permissions.InternalAdjustmentApprove], [whId])
            .PostAsync($"/api/v1/internal/adjustments/{id}/approve", null);
        Assert.Equal(HttpStatusCode.NoContent, otherApprove.StatusCode);
    }

    private sealed record IdOnly(Guid Id);
}
