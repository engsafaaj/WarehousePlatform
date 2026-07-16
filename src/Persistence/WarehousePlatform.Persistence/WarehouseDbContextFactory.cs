using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Persistence;

/// <summary>
/// Design-time factory for the EF Core CLI (migrations). No live connection is opened when adding
/// a migration; tenant/user contexts are unscoped stubs — they do not affect the generated schema.
/// </summary>
public sealed class WarehouseDbContextFactory : IDesignTimeDbContextFactory<WarehouseDbContext>
{
    public WarehouseDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<WarehouseDbContext>()
            .UseNpgsql("Host=localhost;Database=warehouse;Username=postgres",
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .Options;

        return new WarehouseDbContext(options, DesignTimeStubs.Tenant, DesignTimeStubs.User, DesignTimeStubs.Clock);
    }
}

internal static class DesignTimeStubs
{
    public static ITenantContext Tenant { get; } = new UnscopedTenant();
    public static ICurrentUser User { get; } = new SystemUser();
    public static IClock Clock { get; } = new SystemClock();

    private sealed class UnscopedTenant : ITenantContext
    {
        public Guid? OrganizationId => null;
        public bool HasTenant => false;
        public bool IsUnscoped => true;
    }

    private sealed class SystemUser : ICurrentUser
    {
        public bool IsAuthenticated => false;
        public string? Subject => "system";
        public string? Issuer => null;
        public Guid? OrganizationId => null;
        public bool IsPlatformAdmin => true;
        public IReadOnlySet<string> Permissions => new HashSet<string>();
        public IReadOnlySet<Guid> AccessibleWarehouseIds => new HashSet<Guid>();
        public string? CorrelationId => null;
        public bool HasPermission(string permission) => false;
        public bool CanAccessWarehouse(Guid warehouseId) => false;
    }

    private sealed class SystemClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }
}
