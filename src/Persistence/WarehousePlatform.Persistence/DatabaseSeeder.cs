using Microsoft.EntityFrameworkCore;
using WarehousePlatform.BuildingBlocks.Application;
using WarehousePlatform.Modules.IdentityAccess.Domain;

namespace WarehousePlatform.Persistence;

/// <summary>Idempotent seeding of the global permission catalog. Safe to run on every startup.</summary>
public static class DatabaseSeeder
{
    public static async Task SeedPermissionCatalogAsync(WarehouseDbContext db, CancellationToken cancellationToken = default)
    {
        var existing = await db.Permissions.Select(p => p.Code).ToListAsync(cancellationToken);
        var missing = Permissions.All
            .Where(code => !existing.Contains(code))
            .Select(code => new Permission(code, code))
            .ToList();

        if (missing.Count == 0)
        {
            return;
        }

        db.Permissions.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
    }
}
