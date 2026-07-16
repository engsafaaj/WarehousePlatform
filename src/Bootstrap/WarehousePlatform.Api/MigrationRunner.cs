using Microsoft.EntityFrameworkCore;
using WarehousePlatform.Persistence;

namespace WarehousePlatform.Api;

/// <summary>
/// The controlled migration deploy step (ADR-0015). Applies the configured provider's migration set
/// from whatever state the target DB is in (including empty) and seeds the permission catalog, then
/// exits. Idempotent: re-running with no pending migrations is a no-op. Returns 0 on success, 1 on
/// failure so a CI/CD job or WebDeploy pre-step can gate the app rollout on it.
/// </summary>
internal static class MigrationRunner
{
    public static async Task<int> RunAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WarehouseDbContext>();

        try
        {
            logger.LogInformation("Migrate: applying the configured provider's migration set…");
            await db.Database.MigrateAsync();            // idempotent: no-op when nothing is pending
            await DatabaseSeeder.SeedPermissionCatalogAsync(db);
            logger.LogInformation("Migrate: applied and seeded successfully.");
            return 0;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Migrate: FAILED. The app must not roll out.");
            return 1;
        }
    }
}
