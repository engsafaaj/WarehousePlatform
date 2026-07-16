using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WarehousePlatform.Modules.IdentityAccess.Domain;
using WarehousePlatform.Modules.Organizations.Domain;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.IntegrationTests.Security;

/// <summary>
/// Hosts the API against a real (SQLite in-memory) database and the test JWT scheme, and seeds two
/// organizations with users and an admin role so tenant-isolation can be exercised without Docker.
/// </summary>
public sealed class SecurityWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public Guid OrgAId { get; private set; }
    public Guid OrgBId { get; private set; }
    public Guid OrgAUserId { get; private set; }
    public Guid OrgBUserId { get; private set; }
    public Guid OrgAAdminRoleId { get; private set; }

    public async ValueTask InitializeAsync()
    {
        _connection.Open();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();
        await db.Database.EnsureCreatedAsync();
        await DatabaseSeeder.SeedPermissionCatalogAsync(db);

        var orgA = Organization.Create("ORG-A", "Organization A");
        var orgB = Organization.Create("ORG-B", "Organization B");
        db.Organizations.AddRange(orgA, orgB);

        var adminRoleA = Role.CreateSystem(orgA.Id, "Administrator", BuildingBlocks.Application.Permissions.All);
        db.Roles.Add(adminRoleA);

        var userA = User.Provision(orgA.Id, TestAuth.Issuer, "user-a", "User A", "a@example.com");
        var userB = User.Provision(orgB.Id, TestAuth.Issuer, "user-b", "User B", "b@example.com");
        db.Users.AddRange(userA, userB);

        await db.SaveChangesAsync();

        OrgAId = orgA.Id;
        OrgBId = orgB.Id;
        OrgAUserId = userA.Id;
        OrgBUserId = userB.Id;
        OrgAAdminRoleId = adminRoleA.Id;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // not Development → startup migrate/seed is skipped
        builder.ConfigureTestServices(services =>
        {
            // Remove every Npgsql-context registration (options, options-configuration, the context)
            // so only the SQLite provider remains — EF rejects two providers on one context.
            var toRemove = services.Where(d =>
                (d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(WarehouseDbContext)))
                || d.ServiceType == typeof(WarehouseDbContext)
                || d.ServiceType == typeof(DbContextOptions)).ToList();
            foreach (var descriptor in toRemove)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<WarehouseDbContext>(options => options.UseSqlite(_connection));

            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Authority = null;
                options.MapInboundClaims = false;
                options.RequireHttpsMetadata = false;
                options.TokenValidationParameters = TestAuth.ValidationParameters;
            });
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        await base.DisposeAsync();
    }
}
