using System.Net;
using System.Net.Http.Headers;

namespace WarehousePlatform.IntegrationTests.Security;

public class WarehouseScopeTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private readonly Guid _assigned = Guid.NewGuid();
    private readonly Guid _other = Guid.NewGuid();

    private HttpClient Client()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [], warehouseIds: [_assigned]);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Assigned_warehouse_is_accessible() =>
        Assert.Equal(HttpStatusCode.OK,
            (await Client().GetAsync($"/api/v1/warehouses/{_assigned}/access-check")).StatusCode);

    [Fact]
    public async Task Unassigned_warehouse_is_forbidden() =>
        Assert.Equal(HttpStatusCode.Forbidden,
            (await Client().GetAsync($"/api/v1/warehouses/{_other}/access-check")).StatusCode);
}
