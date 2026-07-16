using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.BuildingBlocks.Domain;

namespace WarehousePlatform.Persistence;

/// <summary>
/// Design-time factory for the EF Core CLI (migrations). No live connection is opened when adding a
/// migration; tenant/user contexts are unscoped stubs — they do not affect the generated schema.
/// This is the single factory (avoids the EF multi-factory ambiguity); the provider is chosen by the
/// <c>Database__Provider</c> environment variable so one command set targets either provider:
///   Postgres (default): migrations live in this assembly.
///   SqlServer (<c>Database__Provider=SqlServer</c>): migrations live in WarehousePlatform.Persistence.SqlServer.
/// See ADR-0015.
/// </summary>
public sealed class WarehouseDbContextFactory : IDesignTimeDbContextFactory<WarehouseDbContext>
{
    private const string SqlServerMigrationsAssembly = "WarehousePlatform.Persistence.SqlServer";

    public WarehouseDbContext CreateDbContext(string[] args)
    {
        var provider = Environment.GetEnvironmentVariable("Database__Provider") ?? "Postgres";
        var builder = new DbContextOptionsBuilder<WarehouseDbContext>();

        if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase)
            || provider.Equals("mssql", StringComparison.OrdinalIgnoreCase))
        {
            builder.UseSqlServer("Server=localhost;Database=warehouse;Trusted_Connection=True;TrustServerCertificate=True",
                sql => sql.MigrationsAssembly(SqlServerMigrationsAssembly));
        }
        else
        {
            builder.UseNpgsql("Host=localhost;Database=warehouse;Username=postgres",
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"));
        }

        return new WarehouseDbContext(builder.Options, DesignTimeStubs.Tenant, DesignTimeStubs.User, DesignTimeStubs.Clock);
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
