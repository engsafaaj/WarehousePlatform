using Microsoft.EntityFrameworkCore;

namespace WarehousePlatform.BuildingBlocks.Infrastructure;

/// <summary>
/// The shared platform DbContext. In PHASE-01 it holds only the baseline <see cref="PlatformMeta"/>
/// table. Module-specific contexts/configurations are layered on in later phases.
/// </summary>
public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options) : DbContext(options)
{
    public DbSet<PlatformMeta> PlatformMeta => Set<PlatformMeta>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PlatformMeta>(entity =>
        {
            entity.ToTable("platform_meta");
            entity.HasKey(x => x.Key);
            entity.Property(x => x.Key).HasColumnName("key").HasMaxLength(128);
            entity.Property(x => x.Value).HasColumnName("value");
            entity.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at_utc");
        });
        // Optimistic-concurrency tokens are defined and tested on real aggregates in PHASE-04
        // (the inventory ledger). The baseline table only proves EF Core + Npgsql + migrations wiring.
    }
}
