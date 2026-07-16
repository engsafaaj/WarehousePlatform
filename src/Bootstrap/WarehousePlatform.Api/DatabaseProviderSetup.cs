using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.Api;

/// <summary>
/// Registers <see cref="WarehouseDbContext"/> against the configured database provider.
/// PostgreSQL 18 is the primary/dev provider (ADR-0002); SQL Server is the PHASE-12 deployment
/// target (MonsterASP.NET only offers SQL Server — see docs/DEPLOYMENT_TARGET.md, ADR-0015).
/// EF usage is provider-neutral, so the only provider-specific concerns are the migration set
/// (each provider has its own) and the append-only ledger trigger (per-provider SQL).
/// </summary>
internal static class DatabaseProviderSetup
{
    /// <summary>The SQL Server migration set lives in its own assembly (EF multi-provider pattern).</summary>
    private const string SqlServerMigrationsAssembly = "WarehousePlatform.Persistence.SqlServer";

    public static string ConfiguredProvider(this IConfiguration config) =>
        config["Database:Provider"] ?? "Postgres";

    public static void AddWarehouseDatabase(this IServiceCollection services, IConfiguration config)
    {
        var provider = config.ConfiguredProvider();
        var connectionString = config.GetConnectionString("warehouse")
            ?? "Host=localhost;Database=warehouse;Username=postgres";

        services.AddDbContext<WarehouseDbContext>(options =>
        {
            switch (provider.ToLowerInvariant())
            {
                case "postgres":
                case "postgresql":
                case "npgsql":
                    options.UseNpgsql(connectionString,
                        npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"));
                    break;

                case "sqlserver":
                case "mssql":
                    options.UseSqlServer(connectionString,
                        sql => sql.MigrationsAssembly(SqlServerMigrationsAssembly));
                    break;

                default:
                    throw new InvalidOperationException(
                        $"Unknown Database:Provider '{provider}'. Use 'Postgres' or 'SqlServer'.");
            }
        });
    }
}
