using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.IntegrationTests.Security;

public class AuditTests(SecurityWebAppFactory factory) : IClassFixture<SecurityWebAppFactory>
{
    [Fact]
    public async Task Role_creation_writes_an_immutable_audit_entry()
    {
        var token = TestAuth.Token("user-a", factory.OrgAId, permissions: [Permissions.RolesWrite, Permissions.AuditRead]);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var create = await client.PostAsJsonAsync("/api/v1/roles",
            new { name = "Audited Role", description = (string?)null, permissionCodes = new[] { Permissions.AuditRead } });
        create.EnsureSuccessStatusCode();

        var entries = await client.GetFromJsonAsync<AuditDto[]>("/api/v1/audit");
        Assert.Contains(entries!, e => e is { EntityType: "Role", Action: "Created" });
    }

    [Fact]
    public async Task Audit_entries_cannot_be_modified()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        var entry = await db.AuditLog.FirstAsync();

        db.Entry(entry).State = EntityState.Modified;

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private sealed record AuditDto(Guid Id, Guid? OrganizationId, string ActorSubject, string Action, string EntityType, string EntityId, string? CorrelationId, DateTimeOffset OccurredAtUtc);
}
