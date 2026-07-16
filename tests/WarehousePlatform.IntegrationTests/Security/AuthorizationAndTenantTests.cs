using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using WarehousePlatform.BuildingBlocks.Application;

namespace WarehousePlatform.IntegrationTests.Security;

public class AuthorizationAndTenantTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    private HttpClient Client(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Missing_permission_is_forbidden()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.RolesRead]);
        var response = await Client(token).PostAsJsonAsync("/api/v1/roles",
            new { name = "Nope", description = (string?)null, permissionCodes = new[] { Permissions.UsersRead } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Correct_permission_is_allowed()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.RolesWrite]);
        var response = await Client(token).PostAsJsonAsync("/api/v1/roles",
            new { name = "Auditors", description = "read only", permissionCodes = new[] { Permissions.AuditRead } });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Users_list_is_scoped_to_the_callers_organization()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.UsersRead]);
        var users = await Client(token).GetFromJsonAsync<UserDto[]>("/api/v1/users");

        Assert.NotNull(users);
        Assert.All(users!, u => Assert.Equal(factory.OrgAId, u.OrganizationId));
        Assert.Contains(users!, u => u.Subject == "user-a");
        Assert.DoesNotContain(users!, u => u.Subject == "user-b");
    }

    [Fact]
    public async Task Cannot_read_another_organizations_user_by_id()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.UsersRead]);
        var response = await Client(token).GetAsync($"/api/v1/users/{factory.OrgBUserId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Created_entity_takes_organization_from_token_not_body()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.UsersWrite]);
        // The request contains a forged organizationId; it must be ignored (mass-assignment protection).
        var response = await Client(token).PostAsJsonAsync("/api/v1/users",
            new { issuer = TestAuth.Issuer, subject = "brand-new", displayName = "New User", email = (string?)null, organizationId = factory.OrgBId, id = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<UserDto>();
        Assert.Equal(factory.OrgAId, created!.OrganizationId);
    }

    private sealed record UserDto(Guid Id, Guid OrganizationId, string Issuer, string Subject, string DisplayName, string? Email, bool IsActive);
}
