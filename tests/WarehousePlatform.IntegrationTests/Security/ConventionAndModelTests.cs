using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.IntegrationTests.Security;

public class ConventionAndModelTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    [Fact]
    public void Every_endpoint_requires_authorization_or_is_explicitly_anonymous()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

        var unguarded = endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAuthorizeData>() is null
                        && e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(e => e.RoutePattern.RawText)
            .ToList();

        Assert.True(unguarded.Count == 0, $"Endpoints without an authorization policy: {string.Join(", ", unguarded)}");
    }

    [Fact]
    public void Every_entity_with_an_organization_id_is_tenant_owned()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();

        var offenders = db.Model.GetEntityTypes()
            .Where(e => e.FindProperty("OrganizationId") is not null)
            .Where(e => e.ClrType.Name != "AuditLogEntry") // nullable org, scoped explicitly
            .Where(e => !typeof(ITenantOwned).IsAssignableFrom(e.ClrType))
            .Select(e => e.ClrType.Name)
            .ToList();

        Assert.True(offenders.Count == 0, $"Entities with OrganizationId but not ITenantOwned: {string.Join(", ", offenders)}");
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/ping");
        Assert.True(response.Headers.Contains("X-Content-Type-Options"));
        Assert.True(response.Headers.Contains("X-Frame-Options"));
    }

    [Fact]
    public async Task Permission_catalog_matches_the_code_catalog()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.RolesRead]);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var permissions = await System.Net.Http.Json.HttpClientJsonExtensions
            .GetFromJsonAsync<PermissionDto[]>(client, "/api/v1/permissions");

        Assert.Equal(Permissions.All.Count, permissions!.Length);
    }

    private sealed record PermissionDto(string Code, string Description);
}
