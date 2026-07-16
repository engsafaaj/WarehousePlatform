using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WarehousePlatform.BuildingBlocks.Infrastructure;

/// <summary>
/// Design-time factory used only by the EF Core CLI to add/generate migrations.
/// No live connection is opened when adding a migration; the connection string is a placeholder.
/// Runtime configuration comes from the API host (connection string via config/user-secrets).
/// </summary>
public sealed class PlatformDbContextFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PlatformDbContext>()
            .UseNpgsql("Host=localhost;Database=warehouse;Username=postgres;Password=postgres",
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .Options;

        return new PlatformDbContext(options);
    }
}
